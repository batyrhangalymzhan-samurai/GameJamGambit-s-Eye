using System;
using System.Collections.Generic;

namespace Horse.Core
{
    /// <summary>План одного блока ленты.</summary>
    public readonly struct BlockPlan
    {
        public readonly int Block;
        public readonly WavePhase Phase;
        /// <summary>Номер цикла «спокойно → Мимик → передышка».</summary>
        public readonly int Cycle;
        /// <summary>Номер блока внутри фазы (0..PhaseBlocks-1).</summary>
        public readonly int IndexInPhase;
        public readonly int PhaseBlocks;

        public BlockPlan(int block, WavePhase phase, int cycle, int indexInPhase, int phaseBlocks)
        {
            Block = block;
            Phase = phase;
            Cycle = cycle;
            IndexInPhase = indexInPhase;
            PhaseBlocks = phaseBlocks;
        }

        public override string ToString() => "Block " + Block + " " + Phase + " c" + Cycle + " (" + (IndexInPhase + 1) + "/" + PhaseBlocks + ")";
    }

    /// <summary>
    /// Директор волн. Циклы: спокойно → развилки с Мимиком → передышка. С каждым циклом окна
    /// короче, фаза Мимика длиннее. План привязан к номеру ряда/блока (а не ко времени),
    /// поэтому генератор может забегать вперёд, а лента зависит только от seed.
    ///
    /// Правило пощады (единственная часть директора, зависящая от игрока): если среди последних
    /// MercyWindowForks развилок Мимик угадал строго больше MercyReadPercent %, Мимик отступает
    /// до конца текущей фазы Мимика — развилки остаются, но прогнозов нет; затем идёт обычная
    /// передышка. Ленту (метки, фазы рядов, темп) пощада не меняет: у всех игроков с одним seed
    /// лента одинакова.
    /// </summary>
    public sealed class WaveDirector
    {
        private readonly GameParams _p;
        private readonly int _seed;
        private readonly List<BlockPlan> _plans = new List<BlockPlan>(64);
        private int _nextCycle;

        // пощада: кольцо исходов последних развилок (true — «ПРОЧИТАН»)
        private readonly bool[] _mercyRing;
        private readonly int[] _mercyConf;
        private int _mercyHead, _mercyFill, _mercyReads, _mercyConfSum;
        private int _mercyUntilRow = int.MinValue;
        private int _mercyCount;

        public WaveDirector(int seed, GameParams p)
        {
            _seed = seed;
            _p = p ?? throw new ArgumentNullException(nameof(p));
            _mercyRing = new bool[Math.Max(0, p.MercyWindowForks)];
            _mercyConf = new int[_mercyRing.Length];
        }

        public BlockPlan GetBlock(int block)
        {
            if (block < 0) block = 0;
            while (_plans.Count <= block) AppendCycle();
            return _plans[block];
        }

        public BlockPlan GetBlockForRow(int row) => GetBlock(row < 0 ? 0 : row / _p.BlockRows);

        public WavePhase GetPhase(int row) => GetBlockForRow(row).Phase;

        /// <summary>Длительность окна решения для коня, стоящего в ряду row, мс.</summary>
        public int GetWindowMs(int row) => GetWindowMs(GetBlockForRow(row));

        public int GetWindowMs(BlockPlan plan)
        {
            long ms = (long)_p.BaseWindowMs - (long)plan.Cycle * _p.WindowStepMsPerCycle;
            if (ms < _p.MinWindowMs) ms = _p.MinWindowMs;
            if (plan.Phase == WavePhase.Mimic) ms += _p.MimicExtraMs;
            else if (plan.Phase == WavePhase.Breather) ms += _p.BreatherExtraMs;
            return (int)ms;
        }

        /// <summary>Первый ряд после фазы Мимика, в которой лежит row (row, если это не Мимик).</summary>
        public int GetMimicPhaseEndRow(int row)
        {
            BlockPlan plan = GetBlockForRow(row);
            if (plan.Phase != WavePhase.Mimic) return row;
            return (plan.Block + plan.PhaseBlocks - plan.IndexInPhase) * _p.BlockRows;
        }

        // ------------------------------------------------------------------ пощада

        /// <summary>Мимик отступил и не делает прогнозов для коня в ряду row.</summary>
        public bool IsMercyActive(int row) => row < _mercyUntilRow;

        /// <summary>До какого ряда (не включая) действует последняя пощада; int.MinValue — не было.</summary>
        public int MercyUntilRow => _mercyUntilRow;

        /// <summary>Сколько раз за забег сработала пощада.</summary>
        public int MercyCount => _mercyCount;

        /// <summary>Сколько из последних учтённых развилок угадано / сколько учтено.</summary>
        public int RecentReads => _mercyReads;
        public int RecentForks => _mercyFill;

        /// <summary>
        /// Учесть исход развилки Мимика (только «ПРОЧИТАН»/«ОБМАНУЛ»; промахи и таймауты не считаются).
        /// confidencePercent — уверенность Мимика в этом прогнозе. row — ряд, откуда прыгал конь.
        /// Пощада: угадано строго больше MercyReadPercent % и средняя уверенность ≥ MercyMinAvgConfidencePercent.
        /// Возвращает true, если этим исходом включилась пощада.
        /// </summary>
        public bool RecordMimicVerdict(bool read, int confidencePercent, int row)
        {
            int n = _mercyRing.Length;
            if (n == 0) return false;
            if (_mercyFill == n)
            {
                if (_mercyRing[_mercyHead]) _mercyReads--;
                _mercyConfSum -= _mercyConf[_mercyHead];
            }
            else _mercyFill++;
            _mercyRing[_mercyHead] = read;
            _mercyConf[_mercyHead] = confidencePercent;
            _mercyConfSum += confidencePercent;
            if (read) _mercyReads++;
            _mercyHead = (_mercyHead + 1) % n;

            if (_mercyFill < n || (long)_mercyReads * 100 <= (long)_p.MercyReadPercent * n) return false;
            if ((long)_mercyConfSum < (long)_p.MercyMinAvgConfidencePercent * n) return false;

            // пощада: до конца текущей фазы Мимика; окно наблюдения начинается заново
            _mercyUntilRow = GetMimicPhaseEndRow(row);
            _mercyCount++;
            _mercyFill = _mercyReads = _mercyHead = _mercyConfSum = 0;
            return true;
        }

        /// <summary>Средняя уверенность Мимика по учтённым развилкам окна пощады, % (0 — пусто).</summary>
        public int RecentAvgConfidencePercent => _mercyFill == 0 ? 0 : (_mercyConfSum + _mercyFill / 2) / _mercyFill;

        private void AppendCycle()
        {
            int cycle = _nextCycle++;
            var rng = SeedMix.Create(_seed, RngStream.Waves, cycle);
            int calm = cycle == 0 ? _p.IntroCalmBlocks : rng.Range(_p.CalmBlocksMin, _p.CalmBlocksMax);
            int grow = _p.MimicGrowEveryCycles > 0 ? cycle / _p.MimicGrowEveryCycles : 0;
            int mimic = _p.MimicBlocksStart == 0 ? 0 : Math.Min(_p.MimicBlocksMax, _p.MimicBlocksStart + grow);
            int breather = _p.BreatherBlocks;
            Add(WavePhase.Calm, calm, cycle);
            Add(WavePhase.Mimic, mimic, cycle);
            Add(WavePhase.Breather, breather, cycle);
        }

        private void Add(WavePhase phase, int blocks, int cycle)
        {
            for (int i = 0; i < blocks; i++)
                _plans.Add(new BlockPlan(_plans.Count, phase, cycle, i, blocks));
        }
    }
}
