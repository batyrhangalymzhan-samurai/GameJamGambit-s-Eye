using System;
using System.Collections.Generic;

namespace Horse.Core
{
    /// <summary>
    /// Генератор ленты блоками по seed.
    ///
    /// ГАРАНТИЯ (жёсткая): для любой клетки (c, y) хотя бы один легальный ход ведёт на метку
    /// в рядах y+1 / y+2. Значит, куда бы конь ни приземлился (даже после промаха или таймаута),
    /// метку можно взять в ближайшем окне — до того, как лента сдвинется.
    ///
    /// Ряд r подбирается перебором всех 2^Columns масок: когда известен ряд r, становятся
    /// окончательными цели всех клеток ряда r-2. Жёсткое условие всегда выполнимо (ряд, полностью
    /// заполненный метками, покрывает любую клетку двумя рядами ниже), поэтому тупиков нет.
    /// Мягкие условия (по фазе волны): сколько меток достижимо С МЕТКИ (Calm: 1 — одна тропа,
    /// Mimic: 2 — развилка) и сколько меток в ряду. Плюс просмотр на ряд вперёд: для ряда r-1
    /// должно существовать продолжение, удовлетворяющее его условиям.
    /// Каждый блок использует собственный поток PCG32 = f(seed, номер блока).
    /// </summary>
    public sealed class TrackGenerator
    {
        private const int HardPenalty = 1000;
        private const int ExactPenalty = 10;
        private const int FuturePenalty = 4;
        private const int CountPenalty = 3;
        private const int PruneBatch = 64;

        private readonly GameParams _p;
        private readonly WaveDirector _director;
        private readonly int _seed;
        private readonly int _cols;
        private readonly int _patterns;
        private readonly int[] _near; // цели на +1 ряд: колонки c±2
        private readonly int[] _far;  // цели на +2 ряда: колонки c±1
        private readonly int[] _pop;
        private readonly int[] _penalty;
        private readonly List<RowData> _rows = new List<RowData>(256);
        private int _base;
        private Pcg32 _rng;
        private int _rngBlock = -1;

        public TrackGenerator(int seed, GameParams p, WaveDirector director)
        {
            _seed = seed;
            _p = p ?? throw new ArgumentNullException(nameof(p));
            _director = director ?? throw new ArgumentNullException(nameof(director));
            _cols = p.Columns;
            _patterns = 1 << _cols;
            _near = new int[_cols];
            _far = new int[_cols];
            for (int c = 0; c < _cols; c++)
            {
                _near[c] = Bit(c - 2) | Bit(c + 2);
                _far[c] = Bit(c - 1) | Bit(c + 1);
            }
            _pop = new int[_patterns];
            for (int m = 0; m < _patterns; m++) _pop[m] = Bits.PopCount(m);
            _penalty = new int[_patterns];
        }

        /// <summary>Сколько рядов уже сгенерировано: индексы [0, Count).</summary>
        public int Count => _base + _rows.Count;

        /// <summary>Самый старый ряд, который ещё хранится (более ранние отброшены PruneBelow).</summary>
        public int FirstIndex => _base;

        public WaveDirector Director => _director;

        /// <summary>Ряд по номеру; при необходимости догенерирует ленту.</summary>
        public RowData GetRow(int index)
        {
            if (index < _base) throw new ArgumentOutOfRangeException(nameof(index), "Ряд " + index + " уже отброшен (первый доступный " + _base + ")");
            while (Count <= index) GenerateNext();
            return _rows[index - _base];
        }

        public bool TryGetRow(int index, out RowData row)
        {
            if (index < _base || index < 0) { row = default; return false; }
            row = GetRow(index);
            return true;
        }

        /// <summary>Освобождает память под рядами ниже index (ряды, нужные генератору, сохраняются).</summary>
        public void PruneBelow(int index)
        {
            int keepFrom = Math.Min(index, Count - 2);
            int remove = keepFrom - _base;
            if (remove < PruneBatch) return;
            _rows.RemoveRange(0, remove);
            _base += remove;
        }

        /// <summary>Сколько легальных ходов из клетки (col, row) ведут на метку.</summary>
        public int CountMarkTargets(int col, int row)
        {
            if (col < 0 || col >= _cols) throw new ArgumentOutOfRangeException(nameof(col));
            int m1 = GetRow(row + 1).MarkMask;
            int m2 = GetRow(row + 2).MarkMask;
            return _pop[m1 & _near[col]] + _pop[m2 & _far[col]];
        }

        private int Bit(int col) => col >= 0 && col < _cols ? 1 << col : 0;

        private void GenerateNext()
        {
            int r = Count;
            BlockPlan plan = _director.GetBlockForRow(r);
            if (plan.Block != _rngBlock)
            {
                _rng = SeedMix.Create(_seed, RngStream.Track, plan.Block);
                _rngBlock = plan.Block;
            }
            int mask = r == 0 ? 0 : ChooseMask(r, plan); // ряд 0 — старт, конь стоит в центре
            _rows.Add(new RowData(r, mask, plan.Phase, plan.Block, plan.Cycle));
        }

        private int ChooseMask(int r, BlockPlan plan)
        {
            RowData prev1 = _rows[r - 1 - _base];
            bool hasPrev2 = r >= 2;
            RowData prev2 = hasPrev2 ? _rows[r - 2 - _base] : default;
            int m1 = prev1.MarkMask;
            int m2 = prev2.MarkMask;
            int t2 = hasPrev2 ? TargetsFromMark(prev2.Phase) : 0;
            int t1 = TargetsFromMark(prev1.Phase);
            MarksRange(plan.Phase, out int minMarks, out int maxMarks);

            int best = int.MaxValue;
            for (int m = 0; m < _patterns; m++)
            {
                int pen = 0;
                if (hasPrev2)
                {
                    for (int c = 0; c < _cols; c++)
                    {
                        int t = _pop[m1 & _near[c]] + _pop[m & _far[c]];
                        if (t == 0) pen += HardPenalty;
                        else if (t2 > 0 && ((m2 >> c) & 1) != 0 && t != t2) pen += ExactPenalty;
                    }
                }
                if (!FutureFeasible(m1, t1, m)) pen += FuturePenalty;
                int k = _pop[m];
                if (k < minMarks) pen += CountPenalty * (minMarks - k);
                else if (k > maxMarks) pen += CountPenalty * (k - maxMarks);
                _penalty[m] = pen;
                if (pen < best) best = pen;
            }

            int total = 0;
            for (int m = 0; m < _patterns; m++)
                if (_penalty[m] == best) total += Weight(plan.Phase, m, m1);
            int roll = _rng.NextInt(total);
            for (int m = 0; m < _patterns; m++)
            {
                if (_penalty[m] != best) continue;
                roll -= Weight(plan.Phase, m, m1);
                if (roll < 0) return m;
            }
            throw new InvalidOperationException("unreachable");
        }

        /// <summary>
        /// Существует ли ряд r+1, при котором все клетки ряда r-1 имеют цель,
        /// а метки ряда r-1 — ровно нужное число целей.
        /// </summary>
        private bool FutureFeasible(int m1, int t1, int m)
        {
            for (int q = 0; q < _patterns; q++)
            {
                bool ok = true;
                for (int c = 0; c < _cols; c++)
                {
                    int t = _pop[m & _near[c]] + _pop[q & _far[c]];
                    if (t == 0 || (t1 > 0 && ((m1 >> c) & 1) != 0 && t != t1)) { ok = false; break; }
                }
                if (ok) return true;
            }
            return false;
        }

        private int Weight(WavePhase phase, int m, int prevMask)
        {
            int w = m == prevMask ? 1 : 4;           // не повторять ряд подряд
            if (phase == WavePhase.Breather) w += 2 * _pop[m]; // передышка — щедрая
            return w;
        }

        private int TargetsFromMark(WavePhase phase)
        {
            switch (phase)
            {
                case WavePhase.Calm: return _p.CalmTargetsFromMark;
                case WavePhase.Mimic: return _p.MimicTargetsFromMark;
                default: return _p.BreatherTargetsFromMark;
            }
        }

        private void MarksRange(WavePhase phase, out int min, out int max)
        {
            switch (phase)
            {
                case WavePhase.Calm: min = _p.CalmMarksMin; max = _p.CalmMarksMax; break;
                case WavePhase.Mimic: min = _p.MimicMarksMin; max = _p.MimicMarksMax; break;
                default: min = _p.BreatherMarksMin; max = _p.BreatherMarksMax; break;
            }
        }
    }
}
