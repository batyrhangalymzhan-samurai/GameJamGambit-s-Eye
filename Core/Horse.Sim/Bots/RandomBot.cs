using System;
using System.Collections.Generic;
using Horse.Core;

namespace Horse.Sim.Bots
{
    /// <summary>
    /// «Случайный»:
    /// Целится в метки. На каждой развилке / многометочной позиции выбирает метку
    /// строго равновероятно (50/50 на развилке Мимика).
    /// Целевая точность предсказателя: ~50%.
    /// </summary>
    public sealed class RandomBot : IHorseBot
    {
        private Random _rng = new Random(0);

        public string Id => "random";
        public string DisplayName => "Случайный";
        public string Description => "Равновероятный (50/50) выбор среди доступных меток на каждой развилке.";
        public double TargetAccuracyMinPct => 45.0;
        public double TargetAccuracyMaxPct => 55.0;
        public bool HasStrictAccuracyTarget => true;

        public void Reset(int seed)
        {
            _rng = new Random(unchecked(seed * 7919 ^ 0x5EED1234));
        }

        public JumpDir ChooseMove(BotContext context)
        {
            List<LegalMove> pool = BotMoveHelpers.GetMarkOrAllMoves(context.LegalMoves);
            return pool[_rng.Next(pool.Count)].Dir;
        }
    }
}
