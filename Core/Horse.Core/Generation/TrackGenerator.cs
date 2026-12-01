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
    /// Типы развилок в фазе Мимика: генератор держит долю «влево/вправо» около
    /// MimicCrossForkPercent (накопительно по ленте; остальное — «длинный/широкий в одну сторону»).
    /// С метки у края ленты обе цели всегда по одну сторону, поэтому такой метке разрешено иметь
    /// и одну цель (не развилка): генератор сам решает, нужна ли там развилка «в одну сторону».
    /// Свободные развилки спокойной фазы: доля меток с 2 целями вместо 1 держится около CalmForkPercent
    /// (там Мимик не предсказывает, но учится — игрок может «прикормить» его привычкой).
    /// Каждый блок использует собственный поток PCG32 = f(seed, номер блока).
    /// </summary>
    public sealed class TrackGenerator
    {
        private const int ExactPenalty = 10;
        private const int FuturePenalty = 4;
        private const int CountPenalty = 3;
        /// <summary>Вес отклонения доли типов развилок (на одну развилку «не того» типа ≈ ForkMixWeight × 0.4..0.6).</summary>
        private const int ForkMixWeight = 2;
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
        private readonly int[] _mixError;
        private readonly List<RowData> _rows = new List<RowData>(256);
        private int _base;
        private Pcg32 _rng;
        private int _rngBlock = -1;
        private int _crossForks, _sameForks;
        private int _calmForkMarks, _calmMarks;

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
            _mixError = new int[_patterns];
        }

        /// <summary>Сколько рядов уже сгенерировано: индексы [0, Count).</summary>
        public int Count => _base + _rows.Count;

        /// <summary>Самый старый ряд, который ещё хранится (более ранние отброшены PruneBelow).</summary>
        public int FirstIndex => _base;

        public WaveDirector Director => _director;

        /// <summary>Сколько развилок с меток в фазе Мимика сгенерировано: «влево/вправо» и «в одну сторону».</summary>
        public int MimicCrossForks => _crossForks;
        /// <summary>Меток в спокойной фазе: всего и сколько из них — свободная развилка (2 цели).</summary>
        public int CalmMarks => _calmMarks;
        public int CalmForkMarks => _calmForkMarks;
        public int MimicSameSideForks => _sameForks;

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
            _rows.Add(new RowData(r, mask, plan.Phase, plan.Block, plan.Cycle, _cols));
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
            // метки рядов r-2 / r-1 в фазе Мимика: у края допускается 1 цель, и их развилки идут в долю типов
            bool mimic2 = hasPrev2 && prev2.Phase == WavePhase.Mimic;
            bool mimic1 = prev1.Phase == WavePhase.Mimic;
            // метки спокойной фазы: допускается свободная развилка (на 1 цель больше), доля — CalmForkPercent
            bool calmFlex = _p.CalmForkPercent > 0;
            bool calm2 = calmFlex && hasPrev2 && prev2.Phase == WavePhase.Calm;
            bool calm1 = calmFlex && prev1.Phase == WavePhase.Calm;
            Flex flex2 = mimic2 ? Flex.Edge : calm2 ? Flex.Extra : Flex.None;
            Flex flex1 = mimic1 ? Flex.Edge : calm1 ? Flex.Extra : Flex.None;
            bool mix = mimic2 || mimic1 || calm2;
            MarksRange(plan.Phase, out int minMarks, out int maxMarks);

            // Обратные ходы: из каких колонок ряда r-2 можно попасть на метку.
            int allColumns = _patterns - 1;
            int coveredByNear = (m1 << 2) | (m1 >> 2);
            int best = int.MaxValue;
            for (int m = 0; m < _patterns; m++)
            {
                int pen = 0;
                int covered = coveredByNear | (m << 1) | (m >> 1);
                if (hasPrev2 && (covered & allColumns) != allColumns)
                {
                    _penalty[m] = int.MaxValue;
                    continue;
                }
                if (hasPrev2 && t2 > 0)
                {
                    for (int c = 0; c < _cols; c++)
                    {
                        int t = _pop[m1 & _near[c]] + _pop[m & _far[c]];
                        if (((m2 >> c) & 1) != 0 && !TargetsOk(t, t2, flex2, c)) pen += ExactPenalty;
                    }
                }
                if (!FutureFeasible(m1, t1, flex1, m)) pen += FuturePenalty;
                if (mix)
                {
                    int e = (mimic2 || mimic1 ? ForkMixError(mimic2 ? m2 : 0, mimic1 ? m1 : 0, m1, m) : 0)
                        + (calm2 ? CalmForkError(m2, m1, m, t2) : 0);
                    _mixError[m] = e;
                    pen += (int)(((long)ForkMixWeight * e + 50) / 100);
                }
                int k = _pop[m];
                if (k < minMarks) pen += CountPenalty * (minMarks - k);
                else if (k > maxMarks) pen += CountPenalty * (k - maxMarks);
                _penalty[m] = pen;
                if (pen < best) best = pen;
            }

            // Второй критерий — доля типов развилок среди равных по штрафу кандидатов.
            if (mix)
            {
                int bestMix = int.MaxValue;
                for (int m = 0; m < _patterns; m++)
                    if (_penalty[m] == best && _mixError[m] < bestMix) bestMix = _mixError[m];
                for (int m = 0; m < _patterns; m++)
                    if (_penalty[m] == best && _mixError[m] != bestMix) _penalty[m] = best + 1;
            }

            int total = 0;
            for (int m = 0; m < _patterns; m++)
                if (_penalty[m] == best) total += Weight(plan.Phase, m, m1);
            int roll = _rng.NextInt(total);
            for (int m = 0; m < _patterns; m++)
            {
                if (_penalty[m] != best) continue;
                roll -= Weight(plan.Phase, m, m1);
                if (roll >= 0) continue;
                if (calm2)
                {
                    CountCalm(m2, m1, m, t2, out int forkMarks, out int marks);
                    _calmForkMarks += forkMarks;
                    _calmMarks += marks;
                }
                if (mimic2)
                {
                    CountForks(m2, m1, m, out int cross, out int forks);
                    _crossForks += cross;
                    _sameForks += forks - cross;
                }
                return m;
            }
            throw new InvalidOperationException("unreachable");
        }

        /// <summary>
        /// Развилки (ровно 2 цели) с меток ряда r-2 при рядах r-1 = m1 и r = m: всего и сколько из них «влево/вправо».
        /// </summary>
        private void CountForks(int m2, int m1, int m, out int cross, out int forks)
        {
            cross = forks = 0;
            for (int c = 0; c < _cols; c++)
            {
                if (((m2 >> c) & 1) == 0) continue;
                int left = Has(m1, c - 2) + Has(m, c - 1);
                int right = Has(m1, c + 2) + Has(m, c + 1);
                if (left + right != 2) continue;
                forks++;
                if (left == 1) cross++;
            }
        }

        /// <summary>
        /// Отклонение доли развилок «влево/вправо» от MimicCrossForkPercent (в сотых долях развилки), если выбрать m для ряда r.
        /// Считаются уже сгенерированные развилки плюс те, чей тип выбор m решает окончательно:
        ///  • метки ряда r-2 (mark2): развилка завершается сейчас;
        ///  • метки ряда r-1 (mark1): широкие цели (±2) теперь известны; 0 или 2 широких — значит, будет
        ///    «влево/вправо» (две длинных или две широких).
        /// Остальные развилки ещё можно повернуть в любую сторону (или, у края, не делать развилкой) и не учитываются.
        /// </summary>
        private int ForkMixError(int mark2, int mark1, int m1, int m)
        {
            long cross = _crossForks, total = _crossForks + _sameForks;
            if (mark2 != 0)
            {
                CountForks(mark2, m1, m, out int c2, out int f2);
                cross += c2;
                total += f2;
            }
            for (int c = 0; c < _cols; c++)
            {
                if (((mark1 >> c) & 1) == 0 || IsEdge(c)) continue;
                int wide = Has(m, c - 2) + Has(m, c + 2);
                if (wide != 1) { cross++; total++; }
            }
            long dev = Math.Abs(100L * cross - (long)_p.MimicCrossForkPercent * total);
            return (int)Math.Min(int.MaxValue, dev);
        }

        /// <summary>С метки у края обе цели по одну сторону: развилка может быть только «в одну сторону».</summary>
        private bool IsEdge(int c) => c - 1 < 0 || c + 1 >= _cols;

        private int Has(int mask, int col) => col >= 0 && col < _cols ? (mask >> col) & 1 : 0;

        /// <summary>
        /// Существует ли ряд r+1, при котором все клетки ряда r-1 имеют цель,
        /// а метки ряда r-1 — ровно нужное число целей.
        /// </summary>
        private enum Flex : byte { None, Edge, Extra }

        /// <summary>Метки ряда r-2 спокойной фазы: сколько всего и сколько с t2 + 1 целями (свободная развилка).</summary>
        private void CountCalm(int m2, int m1, int m, int t2, out int forkMarks, out int marks)
        {
            forkMarks = marks = 0;
            for (int c = 0; c < _cols; c++)
            {
                if (((m2 >> c) & 1) == 0) continue;
                marks++;
                if (_pop[m1 & _near[c]] + _pop[m & _far[c]] == t2 + 1) forkMarks++;
            }
        }

        /// <summary>Отклонение доли свободных развилок спокойной фазы от CalmForkPercent (в сотых долях метки).</summary>
        private int CalmForkError(int m2, int m1, int m, int t2)
        {
            CountCalm(m2, m1, m, t2, out int f, out int n);
            long dev = Math.Abs(100L * (_calmForkMarks + f) - (long)_p.CalmForkPercent * (_calmMarks + n));
            return (int)Math.Min(int.MaxValue / 2, dev);
        }

        private bool FutureFeasible(int m1, int t1, Flex flex1, int m)
        {
            for (int q = 0; q < _patterns; q++)
            {
                bool ok = true;
                for (int c = 0; c < _cols; c++)
                {
                    int t = _pop[m & _near[c]] + _pop[q & _far[c]];
                    if (t == 0 || (t1 > 0 && ((m1 >> c) & 1) != 0 && !TargetsOk(t, t1, flex1, c))) { ok = false; break; }
                }
                if (ok) return true;
            }
            return false;
        }

        /// <summary>
        /// Число целей t с метки в колонке c подходит под требование need. В фазе Мимика (flex) метка у края
        /// может иметь меньше целей (1 — не развилка): развилка «влево/вправо» оттуда невозможна.
        /// </summary>
        private bool TargetsOk(int t, int need, Flex flex, int c)
        {
            if (t == need) return true;
            switch (flex)
            {
                case Flex.Edge: return t >= 1 && t < need && IsEdge(c);
                case Flex.Extra: return t == need + 1;
                default: return false;
            }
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
