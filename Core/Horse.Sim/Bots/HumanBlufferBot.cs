using System;
using System.Collections.Generic;
using Horse.Core;

namespace Horse.Sim.Bots
{
    /// <summary>
    /// «Человекоподобный обманщик»:
    /// - В спокойной фазе и передышке (когда Мимик не предсказывает) прикармливает привычкой правши (вправо / длинно).
    /// - На развилке Мимика (IsMimic) смотрит ТОЛЬКО на публичный уровень уверенности MimicConfidencePercent:
    ///   * если уверенность ≥ 70% — ломает привычку (уходит влево / широко, срывая «Блеф»);
    ///   * иначе (< 70%) — продолжает играть как правша (докармливает Мимика).
    /// - С вероятностью 15% совершает «человеческую ошибку» (выбирает противоположную метку на развилке).
    /// </summary>
    public sealed class HumanBlufferBot : IHorseBot
    {
        public int BreakConfidenceThreshold { get; }
        public double ErrorNoiseProb { get; }

        private Random _rng = new Random(0);

        public string Id => "human_bluffer";
        public string DisplayName => "Человекоподобный обманщик";
        public string Description => $"Прикармливает правшой в спокойных фазах; на развилке ломает привычку при уверенности Мимика ≥ {BreakConfidenceThreshold}%, иначе играет правшой (шум {(int)Math.Round(ErrorNoiseProb * 100)}%).";
        public double TargetAccuracyMinPct => 0.0;
        public double TargetAccuracyMaxPct => 100.0;
        public bool HasStrictAccuracyTarget => false;

        public HumanBlufferBot(int breakConfidenceThreshold = 70, double errorNoiseProb = 0.15)
        {
            BreakConfidenceThreshold = breakConfidenceThreshold;
            ErrorNoiseProb = errorNoiseProb;
        }

        public void Reset(int seed)
        {
            _rng = new Random(unchecked(seed * 9137 ^ 0x4D5E6F70));
        }

        public JumpDir ChooseMove(BotContext context)
        {
            List<LegalMove> pool = BotMoveHelpers.GetMarkOrAllMoves(context.LegalMoves);
            if (pool.Count == 1)
            {
                return pool[0].Dir;
            }

            bool shouldBreak = context.Window.IsMimic
                && context.Window.MimicConfidencePercent >= BreakConfidenceThreshold;

            bool wantRight = !shouldBreak;
            bool wantLong = !shouldBreak;

            // Human-like 15% slip: flips intended choice to the opposite option
            if (ErrorNoiseProb > 0.0 && _rng.NextDouble() < ErrorNoiseProb)
            {
                wantRight = !wantRight;
                wantLong = !wantLong;
            }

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
