using System;
using System.Collections.Generic;
using Horse.Core;

namespace Horse.Sim.Bots
{
    /// <summary>
    /// «Привычный правша»:
    /// Целится в метки. На развилках / при выборе из нескольких меток предпочитает правую сторону
    /// (LongRight / WideRight) с высокой вероятностью; если обе метки на одной стороне,
    /// слегка предпочитает длинный прыжок (+2 ряда) или выбирает равновероятно.
    /// </summary>
    public sealed class HabitualRightBot : IHorseBot
    {
        private readonly double _rightHabitProb;
        private readonly double _longHabitProb;
        private Random _rng = new Random(0);

        public string Id => "habitual_right";
        public string DisplayName => "Привычный правша";
        public string Description => "На развилках устойчиво тянется вправо (привычка правши); при равной стороне слегка предпочитает длинный прыжок.";
        public double TargetAccuracyMinPct => 60.0;
        public double TargetAccuracyMaxPct => 70.0;
        public bool HasStrictAccuracyTarget => true;

        public HabitualRightBot(double rightHabitProb = 0.85, double longHabitProb = 0.65)
        {
            _rightHabitProb = rightHabitProb;
            _longHabitProb = longHabitProb;
        }

        public void Reset(int seed)
        {
            _rng = new Random(unchecked(seed * 397 ^ 0x1A2B3C4D));
        }

        public JumpDir ChooseMove(BotContext context)
        {
            List<LegalMove> pool = BotMoveHelpers.GetMarkOrAllMoves(context.LegalMoves);
            if (pool.Count == 1)
            {
                return pool[0].Dir;
            }

            List<LegalMove> rightMoves = BotMoveHelpers.FilterBySide(pool, wantRight: true);
            List<LegalMove> leftMoves = BotMoveHelpers.FilterBySide(pool, wantRight: false);

            List<LegalMove> sidePool;
            if (rightMoves.Count > 0 && leftMoves.Count > 0)
            {
                sidePool = _rng.NextDouble() < _rightHabitProb ? rightMoves : leftMoves;
            }
            else
            {
                sidePool = pool;
            }

            if (sidePool.Count == 1)
            {
                return sidePool[0].Dir;
            }

            List<LegalMove> longMoves = BotMoveHelpers.FilterByStride(sidePool, wantLong: true);
            List<LegalMove> wideMoves = BotMoveHelpers.FilterByStride(sidePool, wantLong: false);
            if (longMoves.Count > 0 && wideMoves.Count > 0)
            {
                return _rng.NextDouble() < _longHabitProb ? longMoves[0].Dir : wideMoves[0].Dir;
            }

            return sidePool[_rng.Next(sidePool.Count)].Dir;
        }
    }
}
