using System.Collections.Generic;
using Horse.Core;

namespace Horse.Sim.Bots
{
    /// <summary>
    /// «Прикорм → слом»:
    /// В спокойной фазе и передышке (свободные развилки без прогноза Мимика) последовательно
    /// прикармливает привычкой правши (вправо / длинно); в фазе Мимика на развилках ломает
    /// привычку в противоположную сторону (влево / широко).
    /// </summary>
    public sealed class PhaseBaitBreakBot : IHorseBot
    {
        public string Id => "phase_bait_break";
        public string DisplayName => "Прикорм → слом";
        public string Description => "Прикармливает Мимика в спокойных фазах (вправо/длинно) и ломает привычку на развилках Мимика (влево/широко).";
        public double TargetAccuracyMinPct => 0.0;
        public double TargetAccuracyMaxPct => 100.0;
        public bool HasStrictAccuracyTarget => false;

        public void Reset(int seed) { }

        public JumpDir ChooseMove(BotContext context)
        {
            List<LegalMove> pool = BotMoveHelpers.GetMarkOrAllMoves(context.LegalMoves);
            if (pool.Count == 1)
            {
                return pool[0].Dir;
            }

            bool wantRight = !context.Window.IsMimic;
            bool wantLong = !context.Window.IsMimic;

            List<LegalMove> sidePool = BotMoveHelpers.FilterBySide(pool, wantRight);
            List<LegalMove> candidates = sidePool.Count > 0 ? sidePool : pool;

            List<LegalMove> stridePool = BotMoveHelpers.FilterByStride(candidates, wantLong);
            if (stridePool.Count > 0)
            {
                return stridePool[0].Dir;
            }

            return candidates[0].Dir;
        }
    }
}
