using System;
using System.Collections.Generic;
using Horse.Core;

namespace Horse.Sim.Bots
{
    /// <summary>
    /// «Умный (анти-привычка)» — верхняя теоретическая граница контр-игры без подглядывания:
    /// отслеживает только собственную недавнюю статистику ходов и биграмм, на развилках Мимика
    /// выбирает наименее «привычную» из доступных меток.
    /// </summary>
    public sealed class SelfAwareAntiHabitBot : IHorseBot
    {
        private readonly double[] _uni = new double[JumpDirs.Count];
        private readonly double[,] _bi = new double[JumpDirs.Count, JumpDirs.Count];
        private JumpDir? _last;
        private readonly double _decay;

        public string Id => "smart_antihabit";
        public string DisplayName => "Умный (анти-привычка)";
        public string Description => "Отслеживает собственную историю ходов/переходов и ломает свою недавнюю тенденцию на развилках Мимика.";
        public double TargetAccuracyMinPct => 0.0;
        public double TargetAccuracyMaxPct => 100.0;
        public bool HasStrictAccuracyTarget => false;

        public SelfAwareAntiHabitBot(double decay = 0.88)
        {
            _decay = decay;
        }

        public void Reset(int seed)
        {
            Array.Clear(_uni, 0, _uni.Length);
            Array.Clear(_bi, 0, _bi.Length);
            _last = null;

            _uni[(int)JumpDir.LongRight] = 1.5;
            _uni[(int)JumpDir.LongLeft] = 1.0;
            _uni[(int)JumpDir.WideRight] = 0.9;
            _uni[(int)JumpDir.WideLeft] = 0.6;
        }

        public JumpDir ChooseMove(BotContext context)
        {
            List<LegalMove> pool = BotMoveHelpers.GetMarkOrAllMoves(context.LegalMoves);

            JumpDir pick;
            if (pool.Count == 1)
            {
                pick = pool[0].Dir;
            }
            else if (context.Window.IsMimic)
            {
                pick = pool[0].Dir;
                double bestScore = double.MaxValue;
                for (int i = 0; i < pool.Count; i++)
                {
                    int d = (int)pool[i].Dir;
                    double s = _uni[d] + (_last.HasValue ? 1.5 * _bi[(int)_last.Value, d] : 0.0);
                    if (s < bestScore)
                    {
                        bestScore = s;
                        pick = pool[i].Dir;
                    }
                }
            }
            else
            {
                pick = pool[0].Dir;
                int bestRank = -1;
                for (int i = 0; i < pool.Count; i++)
                {
                    int rank = (pool[i].Dir.IsRight() ? 2 : 0) + (pool[i].Dir.IsLong() ? 1 : 0);
                    if (rank > bestRank)
                    {
                        bestRank = rank;
                        pick = pool[i].Dir;
                    }
                }
            }

            // Mirror only choice moves into own habit memory (forced moves don't reflect choice)
            for (int i = 0; i < JumpDirs.Count; i++)
            {
                _uni[i] *= _decay;
                for (int j = 0; j < JumpDirs.Count; j++)
                    _bi[i, j] *= _decay;
            }
            if (pool.Count >= 2)
            {
                _uni[(int)pick] += 1.0;
                if (_last.HasValue) _bi[(int)_last.Value, (int)pick] += 1.0;
            }
            _last = pick;

            return pick;
        }
    }
}
