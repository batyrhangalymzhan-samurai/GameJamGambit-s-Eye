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
    /// короче, фаза Мимика длиннее. Всё привязано к номеру ряда/блока (а не ко времени),
    /// поэтому генератор может забегать вперёд, а результат зависит только от seed.
    /// </summary>
    public sealed class WaveDirector
    {
        private readonly GameParams _p;
        private readonly int _seed;
        private readonly List<BlockPlan> _plans = new List<BlockPlan>(64);
        private int _nextCycle;

        public WaveDirector(int seed, GameParams p)
        {
            _seed = seed;
            _p = p ?? throw new ArgumentNullException(nameof(p));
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
