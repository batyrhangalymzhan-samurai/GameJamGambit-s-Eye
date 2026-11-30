using System;
using System.Collections.Generic;
using Horse.Core;

namespace Horse.Sim.Bots
{
    /// <summary>
    /// «Чередующий»:
    /// Целится в метки. При выборе из нескольких меток стремится чередовать сторону
    /// относительно предыдущего прыжка (L -> R -> L -> R); если обе метки на одной стороне,
    /// чередует длину прыжка (Long <-> Wide).
    /// </summary>
    public sealed class AlternatingBot : IHorseBot
    {
        private Random _rng = new Random(0);

        public string Id => "alternating";
        public string DisplayName => "Чередующий";
        public string Description => "Чередует сторону (влево <-> вправо) относительно прошлого хода; при совпадении сторон чередует длину прыжка.";
        public double TargetAccuracyMinPct => 60.0;
        public double TargetAccuracyMaxPct => 70.0;
        public bool HasStrictAccuracyTarget => true;

        public void Reset(int seed)
        {
            _rng = new Random(unchecked(seed * 6151 ^ 0x2B3C4D5E));
        }

        public JumpDir ChooseMove(BotContext context)
        {
            List<LegalMove> pool = BotMoveHelpers.GetMarkOrAllMoves(context.LegalMoves);
            if (pool.Count == 1)
            {
                return pool[0].Dir;
            }

            if (!context.LastMove.HasValue)
            {
                return pool[_rng.Next(pool.Count)].Dir;
            }

            JumpDir prev = context.LastMove.Value;
            bool wantRight = !prev.IsRight();
            List<LegalMove> oppositeSide = BotMoveHelpers.FilterBySide(pool, wantRight);
            if (oppositeSide.Count == 1)
            {
                return oppositeSide[0].Dir;
            }

            List<LegalMove> candidates = oppositeSide.Count > 0 ? oppositeSide : pool;

            // Tie-break by alternating stride (Long <-> Wide)
            bool wantLong = !prev.IsLong();
            List<LegalMove> oppositeStride = BotMoveHelpers.FilterByStride(candidates, wantLong);
            if (oppositeStride.Count > 0)
            {
                return oppositeStride[0].Dir;
            }

            return candidates[_rng.Next(candidates.Count)].Dir;
        }
    }
}
