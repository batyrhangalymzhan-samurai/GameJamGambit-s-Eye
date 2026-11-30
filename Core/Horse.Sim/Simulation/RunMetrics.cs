using System;
using System.Collections.Generic;
using Horse.Core;
using Horse.Sim.Bots;

namespace Horse.Sim.Simulation
{
    public readonly struct MoveRecord
    {
        public int StepIndex { get; }
        public JumpDir Direction { get; }
        public MoveResult Result { get; }
        public bool IsSwitchPhase { get; }

        public MoveRecord(int stepIndex, JumpDir direction, MoveResult result, bool isSwitchPhase)
        {
            StepIndex = stepIndex;
            Direction = direction;
            Result = result;
            IsSwitchPhase = isSwitchPhase;
        }
    }

    public readonly struct StreakStats
    {
        public int MaxStreak { get; }
        public double AverageStreak { get; }
        public int StreakCount { get; }
        public int StreaksOfThreeOrMore { get; }

        public StreakStats(int maxStreak, double averageStreak, int streakCount, int streaksOfThreeOrMore)
        {
            MaxStreak = maxStreak;
            AverageStreak = averageStreak;
            StreakCount = streakCount;
            StreaksOfThreeOrMore = streaksOfThreeOrMore;
        }

        public static StreakStats Compute(IReadOnlyList<bool> isMissSequence)
        {
            int max = 0;
            int totalLength = 0;
            int count = 0;
            int count3Plus = 0;
            int current = 0;

            for (int i = 0; i < isMissSequence.Count; i++)
            {
                if (isMissSequence[i])
                {
                    current++;
                }
                else if (current > 0)
                {
                    if (current > max) max = current;
                    totalLength += current;
                    count++;
                    if (current >= 3) count3Plus++;
                    current = 0;
                }
            }

            if (current > 0)
            {
                if (current > max) max = current;
                totalLength += current;
                count++;
                if (current >= 3) count3Plus++;
            }

            double avg = count > 0 ? (double)totalLength / count : 0.0;
            return new StreakStats(max, avg, count, count3Plus);
        }
    }

    public sealed class CoreAnomaly
    {
        public string BotId { get; }
        public int Seed { get; }
        public int StepIndex { get; }
        public string Code { get; }
        public string Message { get; }

        public CoreAnomaly(string botId, int seed, int stepIndex, string code, string message)
        {
            BotId = botId;
            Seed = seed;
            StepIndex = stepIndex;
            Code = code;
            Message = message;
        }

        public override string ToString()
            => $"[{Code}] bot={BotId} seed={Seed} step={StepIndex}: {Message}";
    }

    public sealed class SingleRunMetrics
    {
        public string BotId { get; set; }
        public int Seed { get; set; }
        public int StartEnergy { get; set; }
        public bool EndedByGameOver { get; set; }
        public GameOverReason EndReason { get; set; }
        public int SpawnedRowCount { get; set; }
        public int FinalRow { get; set; }
        public int Score { get; set; }
        public long DurationMs { get; set; }
        public int CourageActivations { get; set; }
        public int MercyActivations { get; set; }
        public int BluffCount { get; set; }
        public int HighConfidenceForks { get; set; }
        public long ConfidenceSum { get; set; }
        public int MimicCrossForks { get; set; }
        public int MimicSameSideForks { get; set; }
        public long TotalReactionMs { get; set; }
        public int ReactionSamples { get; set; }
        public int ReactionTimeouts { get; set; }
        public RunSummary CoreSummary { get; set; }

        public List<MoveRecord> Moves { get; } = new List<MoveRecord>();
        public List<CoreAnomaly> Anomalies { get; } = new List<CoreAnomaly>();

        public int LandedMoves => Moves.Count;

        public int ResolvedMimicForks
        {
            get
            {
                int c = 0;
                for (int i = 0; i < Moves.Count; i++)
                {
                    MoveResult r = Moves[i].Result;
                    if (r.WasMimic && (r.Predicted || r.Fooled)) c++;
                }

                return c;
            }
        }

        public int MimicReadCount
        {
            get
            {
                int c = 0;
                for (int i = 0; i < Moves.Count; i++)
                    if (Moves[i].Result.Predicted) c++;
                return c;
            }
        }

        public int MimicFooledCount
        {
            get
            {
                int c = 0;
                for (int i = 0; i < Moves.Count; i++)
                    if (Moves[i].Result.Fooled) c++;
                return c;
            }
        }

        public int HitCount
        {
            get
            {
                int c = 0;
                for (int i = 0; i < Moves.Count; i++)
                    if (Moves[i].Result.Hit) c++;
                return c;
            }
        }

        public int MissCount => LandedMoves - HitCount;

        /// <summary>Mimic accuracy on resolved Mimic forks: Read / (Read + Fooled) * 100.</summary>
        public double MimicGuessedPct => ResolvedMimicForks > 0 ? (100.0 * MimicReadCount / ResolvedMimicForks) : 0.0;

        public int FinalEnergy => Moves.Count > 0 ? Moves[Moves.Count - 1].Result.Energy : StartEnergy;

        public int MinEnergy
        {
            get
            {
                int min = StartEnergy;
                for (int i = 0; i < Moves.Count; i++)
                    if (Moves[i].Result.Energy < min) min = Moves[i].Result.Energy;
                return min;
            }
        }

        public int MaxEnergy
        {
            get
            {
                int max = StartEnergy;
                for (int i = 0; i < Moves.Count; i++)
                    if (Moves[i].Result.Energy > max) max = Moves[i].Result.Energy;
                return max;
            }
        }

        public double AverageEnergy
        {
            get
            {
                if (Moves.Count == 0) return StartEnergy;
                double sum = 0.0;
                for (int i = 0; i < Moves.Count; i++)
                    sum += Moves[i].Result.Energy;
                return sum / Moves.Count;
            }
        }

        /// <summary>Consecutive Mimic misses (Fooled) across resolved Mimic forks.</summary>
        public StreakStats ComputeMimicMissStreaks()
        {
            var misses = new List<bool>();
            for (int i = 0; i < Moves.Count; i++)
            {
                MoveResult r = Moves[i].Result;
                if (r.WasMimic && (r.Predicted || r.Fooled))
                {
                    misses.Add(!r.Predicted);
                }
            }

            return StreakStats.Compute(misses);
        }

        /// <summary>Consecutive player misses (!Hit) across all landed moves.</summary>
        public StreakStats ComputePlayerMarkMissStreaks()
        {
            var misses = new bool[Moves.Count];
            for (int i = 0; i < Moves.Count; i++)
            {
                misses[i] = !Moves[i].Result.Hit;
            }

            return StreakStats.Compute(misses);
        }
    }

    public sealed class BotAggregateReport
    {
        public IHorseBot Bot { get; }
        public IReadOnlyList<SingleRunMetrics> Runs { get; }

        public int TotalRuns => Runs.Count;
        public int TotalLandedMoves { get; }
        public int TotalMimicForksResolved { get; }
        public int TotalMimicRead { get; }
        public int TotalMimicFooled { get; }
        public int GameOverRuns { get; }
        public int ExhaustedRuns { get; }
        public int SweptRuns { get; }
        public int TotalCourageTriggers { get; }
        public int TotalMercyTriggers { get; }
        public int TotalBluffs { get; }
        public int TotalHighConfidenceForks { get; }
        public double AvgMimicConfidencePct { get; }
        public double HighConfidenceForkPct { get; }
        public double MedianMoves { get; }
        public int TotalMimicCrossForks { get; }
        public int TotalMimicSameSideForks { get; }
        public double CrossForkPct { get; }
        public double AvgScore { get; }
        public int MaxScore { get; }

        // Run length
        public double AvgMoves { get; }
        public int MinMoves { get; }
        public int MaxMoves { get; }
        public double AvgFinalRow { get; }
        public int MinFinalRow { get; }
        public int MaxFinalRow { get; }
        public double AvgMimicForksPerRun { get; }
        public double AvgDurationSec { get; }
        public double MimicForksPerMinute { get; }
        public double MimicForkShareOfMovesPct { get; }
        public double AvgReactionMs { get; }
        public int TotalReactionTimeouts { get; }

        // Predictor accuracy on Mimic forks overall & progression along the run
        public double OverallPredictedPct { get; }
        public double EarlyPredictedPct { get; }   // Mimic forks 1..10
        public double MidPredictedPct { get; }     // Mimic forks 11..25
        public double LatePredictedPct { get; }    // Mimic forks 26+
        public int EarlyForkSamples { get; }
        public int MidForkSamples { get; }
        public int LateForkSamples { get; }
        public double Q1PredictedPct { get; }
        public double Q2PredictedPct { get; }
        public double Q3PredictedPct { get; }
        public double Q4PredictedPct { get; }
        public double? BaitPhasePredictedPct { get; }
        public double? SwitchPhasePredictedPct { get; }

        // Energy & outcome balance
        public double AvgStartEnergy { get; }
        public double AvgFinalEnergy { get; }
        public double AvgMeanEnergy { get; }
        public int MinObservedEnergy { get; }
        public int MaxObservedEnergy { get; }
        public double NetEnergyDeltaPerMove { get; }
        public double OverallHitPct { get; }
        public double OverallFooledPct { get; }

        // Miss streaks: Mimic miss streaks (consecutive Fooled on Mimic forks) + Player mark-miss streaks
        public int MaxMimicMissStreak { get; }
        public double AvgMimicMissStreak { get; }
        public int MimicMissStreaks3Plus { get; }

        public int MaxMarkMissStreak { get; }
        public double AvgMarkMissStreak { get; }
        public int MarkMissStreaks3Plus { get; }

        public List<CoreAnomaly> AllAnomalies { get; } = new List<CoreAnomaly>();

        public bool MeetsAccuracyTarget
            => TotalMimicForksResolved > 0
            && OverallPredictedPct >= Bot.TargetAccuracyMinPct
            && OverallPredictedPct <= Bot.TargetAccuracyMaxPct;

        private BotAggregateReport(IHorseBot bot, IReadOnlyList<SingleRunMetrics> runs)
        {
            Bot = bot;
            Runs = runs;
            if (runs.Count == 0) return;

            int totalMoves = 0;
            int totalHit = 0;
            int totalMimicResolved = 0;
            int totalRead = 0;
            int totalFooled = 0;
            int gameOvers = 0, exhausted = 0, swept = 0, courageTotal = 0, mercyTotal = 0;
            int bluffsTotal = 0, highConfTotal = 0;
            long confSumTotal = 0;
            int crossForksTotal = 0, sameForksTotal = 0;
            var moveCounts = new List<int>(runs.Count);
            long sumScore = 0;
            long sumDurationMs = 0;
            long sumReactionMs = 0;
            int totalReactionSamples = 0;
            int totalReactionTimeouts = 0;
            int maxScore = 0;

            int minMoves = int.MaxValue, maxMoves = 0;
            int sumRows = 0, minRow = int.MaxValue, maxRow = 0;

            int earlyN = 0, earlyRead = 0;
            int midN = 0, midRead = 0;
            int lateN = 0, lateRead = 0;
            int[] qN = new int[4];
            int[] qRead = new int[4];

            int baitN = 0, baitRead = 0;
            int switchN = 0, switchRead = 0;

            double sumStartE = 0.0, sumFinalE = 0.0, sumMeanE = 0.0, sumNetDelta = 0.0;
            int minE = int.MaxValue, maxE = int.MinValue;

            int maxMimicStreak = 0, sumMimicStreakLen = 0, sumMimicStreakCnt = 0, mimic3Plus = 0;
            int maxMarkStreak = 0, sumMarkStreakLen = 0, sumMarkStreakCnt = 0, mark3Plus = 0;

            for (int r = 0; r < runs.Count; r++)
            {
                SingleRunMetrics run = runs[r];
                if (run.EndedByGameOver) gameOvers++;
                if (run.EndReason == GameOverReason.Exhausted) exhausted++;
                if (run.EndReason == GameOverReason.Swept) swept++;
                courageTotal += run.CourageActivations;
                mercyTotal += run.MercyActivations;
                bluffsTotal += run.BluffCount;
                highConfTotal += run.HighConfidenceForks;
                confSumTotal += run.ConfidenceSum;
                crossForksTotal += run.MimicCrossForks;
                sameForksTotal += run.MimicSameSideForks;
                sumScore += run.Score;
                sumDurationMs += run.DurationMs;
                sumReactionMs += run.TotalReactionMs;
                totalReactionSamples += run.ReactionSamples;
                totalReactionTimeouts += run.ReactionTimeouts;
                if (run.Score > maxScore) maxScore = run.Score;

                int n = run.LandedMoves;
                moveCounts.Add(n);
                totalMoves += n;
                if (n < minMoves) minMoves = n;
                if (n > maxMoves) maxMoves = n;

                sumRows += run.FinalRow;
                if (run.FinalRow < minRow) minRow = run.FinalRow;
                if (run.FinalRow > maxRow) maxRow = run.FinalRow;

                sumStartE += run.StartEnergy;
                sumFinalE += run.FinalEnergy;
                sumMeanE += run.AverageEnergy;
                if (run.MinEnergy < minE) minE = run.MinEnergy;
                if (run.MaxEnergy > maxE) maxE = run.MaxEnergy;
                sumNetDelta += (run.FinalEnergy - run.StartEnergy);

                // Collect resolved Mimic forks in order within this run
                var mimicForksInRun = new List<MoveRecord>();
                for (int i = 0; i < n; i++)
                {
                    MoveRecord rec = run.Moves[i];
                    if (rec.Result.Hit) totalHit++;
                    if (rec.Result.WasMimic && (rec.Result.Predicted || rec.Result.Fooled))
                    {
                        mimicForksInRun.Add(rec);
                    }
                }

                int mfCount = mimicForksInRun.Count;
                totalMimicResolved += mfCount;

                for (int f = 0; f < mfCount; f++)
                {
                    MoveRecord rec = mimicForksInRun[f];
                    bool read = rec.Result.Predicted;
                    if (read) totalRead++;
                    else totalFooled++;

                    if (f < 10)
                    {
                        earlyN++;
                        if (read) earlyRead++;
                    }
                    else if (f < 25)
                    {
                        midN++;
                        if (read) midRead++;
                    }
                    else
                    {
                        lateN++;
                        if (read) lateRead++;
                    }

                    int q = Math.Min(3, (f * 4) / Math.Max(1, mfCount));
                    qN[q]++;
                    if (read) qRead[q]++;

                    if (rec.IsSwitchPhase)
                    {
                        switchN++;
                        if (read) switchRead++;
                    }
                    else
                    {
                        baitN++;
                        if (read) baitRead++;
                    }
                }

                StreakStats mimicStreaks = run.ComputeMimicMissStreaks();
                if (mimicStreaks.MaxStreak > maxMimicStreak) maxMimicStreak = mimicStreaks.MaxStreak;
                sumMimicStreakLen += (int)Math.Round(mimicStreaks.AverageStreak * mimicStreaks.StreakCount);
                sumMimicStreakCnt += mimicStreaks.StreakCount;
                mimic3Plus += mimicStreaks.StreaksOfThreeOrMore;

                StreakStats markStreaks = run.ComputePlayerMarkMissStreaks();
                if (markStreaks.MaxStreak > maxMarkStreak) maxMarkStreak = markStreaks.MaxStreak;
                sumMarkStreakLen += (int)Math.Round(markStreaks.AverageStreak * markStreaks.StreakCount);
                sumMarkStreakCnt += markStreaks.StreakCount;
                mark3Plus += markStreaks.StreaksOfThreeOrMore;

                AllAnomalies.AddRange(run.Anomalies);
            }

            TotalLandedMoves = totalMoves;
            TotalMimicForksResolved = totalMimicResolved;
            TotalMimicRead = totalRead;
            TotalMimicFooled = totalFooled;
            GameOverRuns = gameOvers;
            ExhaustedRuns = exhausted;
            SweptRuns = swept;
            TotalCourageTriggers = courageTotal;
            TotalMercyTriggers = mercyTotal;
            TotalBluffs = bluffsTotal;
            TotalHighConfidenceForks = highConfTotal;
            AvgMimicConfidencePct = totalMimicResolved > 0 ? (double)confSumTotal / totalMimicResolved : 0.0;
            HighConfidenceForkPct = Pct(highConfTotal, totalMimicResolved);
            moveCounts.Sort();
            MedianMoves = moveCounts.Count % 2 == 1
                ? moveCounts[moveCounts.Count / 2]
                : 0.5 * (moveCounts[moveCounts.Count / 2 - 1] + moveCounts[moveCounts.Count / 2]);
            TotalMimicCrossForks = crossForksTotal;
            TotalMimicSameSideForks = sameForksTotal;
            CrossForkPct = Pct(crossForksTotal, crossForksTotal + sameForksTotal);
            AvgScore = (double)sumScore / runs.Count;
            MaxScore = maxScore;

            AvgMoves = (double)totalMoves / runs.Count;
            MinMoves = minMoves == int.MaxValue ? 0 : minMoves;
            MaxMoves = maxMoves;
            AvgFinalRow = (double)sumRows / runs.Count;
            MinFinalRow = minRow == int.MaxValue ? 0 : minRow;
            MaxFinalRow = maxRow;
            AvgMimicForksPerRun = (double)totalMimicResolved / runs.Count;
            AvgDurationSec = (sumDurationMs / 1000.0) / runs.Count;
            MimicForksPerMinute = sumDurationMs > 0 ? (totalMimicResolved / (sumDurationMs / 60_000.0)) : 0.0;
            MimicForkShareOfMovesPct = Pct(totalMimicResolved, totalMoves);
            AvgReactionMs = totalReactionSamples > 0 ? (double)sumReactionMs / totalReactionSamples : 0.0;
            TotalReactionTimeouts = totalReactionTimeouts;

            OverallPredictedPct = Pct(totalRead, totalMimicResolved);
            EarlyPredictedPct = Pct(earlyRead, earlyN);
            MidPredictedPct = Pct(midRead, midN);
            LatePredictedPct = Pct(lateRead, lateN);
            EarlyForkSamples = earlyN;
            MidForkSamples = midN;
            LateForkSamples = lateN;
            Q1PredictedPct = Pct(qRead[0], qN[0]);
            Q2PredictedPct = Pct(qRead[1], qN[1]);
            Q3PredictedPct = Pct(qRead[2], qN[2]);
            Q4PredictedPct = Pct(qRead[3], qN[3]);

            if (switchN > 0)
            {
                BaitPhasePredictedPct = Pct(baitRead, baitN);
                SwitchPhasePredictedPct = Pct(switchRead, switchN);
            }

            AvgStartEnergy = sumStartE / runs.Count;
            AvgFinalEnergy = sumFinalE / runs.Count;
            AvgMeanEnergy = sumMeanE / runs.Count;
            MinObservedEnergy = minE == int.MaxValue ? 0 : minE;
            MaxObservedEnergy = maxE == int.MinValue ? 0 : maxE;
            NetEnergyDeltaPerMove = totalMoves > 0 ? sumNetDelta / totalMoves : 0.0;
            OverallHitPct = Pct(totalHit, totalMoves);
            OverallFooledPct = Pct(totalFooled, totalMimicResolved);

            MaxMimicMissStreak = maxMimicStreak;
            AvgMimicMissStreak = sumMimicStreakCnt > 0 ? (double)sumMimicStreakLen / sumMimicStreakCnt : 0.0;
            MimicMissStreaks3Plus = mimic3Plus;

            MaxMarkMissStreak = maxMarkStreak;
            AvgMarkMissStreak = sumMarkStreakCnt > 0 ? (double)sumMarkStreakLen / sumMarkStreakCnt : 0.0;
            MarkMissStreaks3Plus = mark3Plus;
        }

        public static BotAggregateReport Aggregate(IHorseBot bot, IReadOnlyList<SingleRunMetrics> runs)
            => new BotAggregateReport(bot, runs);

        private static double Pct(int num, int den) => den > 0 ? (100.0 * num / den) : 0.0;
    }
}
