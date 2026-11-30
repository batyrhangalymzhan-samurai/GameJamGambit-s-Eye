using System;
using System.Collections.Generic;
using Horse.Core;

namespace Horse.Sim.Bots
{
    /// <summary>
    /// «Прикармливающий» (Bait-and-Switch):
    /// Долго и строго повторяет один паттерн (фаза «прикормки»: по умолчанию 18 ходов — вправо + длинно),
    /// обучая Мимика в глобальной и парной таблицах n-грамм,
    /// затем резко переключается на противоположный паттерн (фаза «подсечки»: 10 ходов — влево + широко).
    /// </summary>
    public sealed class BaitAndSwitchBot : IHorseBot
    {
        public int BaitMoves { get; }
        public int SwitchMoves { get; }

        public string Id => "bait_and_switch";
        public string DisplayName => "Прикармливающий";
        public string Description => $"Повторяет одну привычку {BaitMoves} ходов (прикормка), затем резко меняет на противоположную на {SwitchMoves} ходов.";
        public double TargetAccuracyMinPct => 40.0;
        public double TargetAccuracyMaxPct => 65.0;
        public bool HasStrictAccuracyTarget => false;

        private bool _initialRight;
        private Random _rng = new Random(0);

        public BaitAndSwitchBot(int baitMoves = 18, int switchMoves = 10)
        {
            BaitMoves = baitMoves > 0 ? baitMoves : 18;
            SwitchMoves = switchMoves > 0 ? switchMoves : 10;
        }

        public void Reset(int seed)
        {
            _initialRight = (seed & 1) == 0;
            _rng = new Random(unchecked(seed * 3571 ^ 0x3C4D5E6F));
        }

        public bool IsInSwitchPhase(int stepIndex)
        {
            int cycleLen = BaitMoves + SwitchMoves;
            return (stepIndex % cycleLen) >= BaitMoves;
        }

        public void GetPhasePreference(int stepIndex, out bool preferRight, out bool preferLong)
        {
            int cycleLen = BaitMoves + SwitchMoves;
            int cycle = stepIndex / cycleLen;
            bool inSwitch = IsInSwitchPhase(stepIndex);

            bool baitRight = (cycle % 2 == 0) ? _initialRight : !_initialRight;
            bool baitLong = (cycle % 2 == 0);

            preferRight = inSwitch ? !baitRight : baitRight;
            preferLong = inSwitch ? !baitLong : baitLong;
        }

        public JumpDir ChooseMove(BotContext context)
        {
            List<LegalMove> pool = BotMoveHelpers.GetMarkOrAllMoves(context.LegalMoves);
            if (pool.Count == 1)
            {
                return pool[0].Dir;
            }

            GetPhasePreference(context.StepIndex, out bool wantRight, out bool wantLong);

            List<LegalMove> sidePool = BotMoveHelpers.FilterBySide(pool, wantRight);
            List<LegalMove> candidates = sidePool.Count > 0 ? sidePool : pool;

            List<LegalMove> stridePool = BotMoveHelpers.FilterByStride(candidates, wantLong);
            if (stridePool.Count > 0)
            {
                return stridePool[0].Dir;
            }

            return candidates[_rng.Next(candidates.Count)].Dir;
        }
    }
}
