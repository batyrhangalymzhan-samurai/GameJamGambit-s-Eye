using System;
using System.Collections.Generic;
using Horse.Core;
using Horse.Sim.Bots;
using Horse.Sim.CoreApi;

namespace Horse.Sim.Simulation
{
    /// <summary>
    /// Runs an IHorseBot against real Horse.Core.GameSession over one or more seeds,
    /// recording full telemetry and checking Core invariants without modifying Core code.
    /// Models human reaction latency (default 300 ms ± 100 ms) before each TryMove.
    /// </summary>
    public sealed class SessionRunner
    {
        public SingleRunMetrics RunSingle(
            IHorseBot bot,
            int seed,
            SimulationConfig config,
            PlayerProfile profile = null)
        {
            var tracked = new TrackedGameSession(seed, profile, config.CustomParams);
            var metrics = new SingleRunMetrics
            {
                BotId = bot.Id,
                Seed = seed,
                StartEnergy = tracked.Energy
            };

            var reactionRng = new Random(ComputeReactionSeed(seed, bot.Id));
            bot.Reset(seed);
            tracked.Start();

            BaitAndSwitchBot baitBot = bot as BaitAndSwitchBot;
            JumpDir? lastMove = null;
            MoveResult? lastResult = null;

            for (int step = 0; step < config.MaxMovesPerRun && tracked.IsRunning; step++)
            {
                if (!tracked.CanMove)
                {
                    tracked.FinishCurrentWindow();
                    if (!tracked.IsRunning) break;
                }

                IReadOnlyList<LegalMove> legal = tracked.GetLegalMoves();
                if (legal == null || legal.Count == 0)
                {
                    metrics.Anomalies.Add(new CoreAnomaly(
                        bot.Id, seed, step, "NO_LEGAL_MOVES",
                        $"GetLegalMoves() returned empty at {tracked.Horse} while CanMove=true."));
                    break;
                }

                // Audit 5-column forward knight geometry on every window
                if (!KnightGeometry.TryInferColumnFromLegalMoves(legal, out int inferredCol)
                    || inferredCol != tracked.Horse.Col)
                {
                    metrics.Anomalies.Add(new CoreAnomaly(
                        bot.Id, seed, step, "ILLEGAL_MOVE_SET",
                        $"GetLegalMoves() did not match expected 5-column knight moves for {tracked.Horse}."));
                }

                bool anyMark = false;
                for (int i = 0; i < legal.Count; i++)
                {
                    if (legal[i].HasMark) { anyMark = true; break; }
                }
                if (!anyMark)
                {
                    metrics.Anomalies.Add(new CoreAnomaly(
                        bot.Id, seed, step, "NO_REACHABLE_MARK",
                        $"Zero reachable marks from {tracked.Horse} (window #{tracked.CurrentWindow.Index})."));
                }

                var ctx = new BotContext(
                    tracked.Horse,
                    step,
                    tracked.CurrentWindow,
                    legal,
                    lastMove,
                    lastResult);

                WindowInfo currentWin = tracked.CurrentWindow;
                if (currentWin.IsFork && currentWin.Phase == WavePhase.Mimic)
                {
                    if (currentWin.ForkA.IsRight() != currentWin.ForkB.IsRight())
                        metrics.MimicCrossForks++;
                    else
                        metrics.MimicSameSideForks++;
                }

                JumpDir chosen = bot.ChooseMove(ctx);

                // Simulate human reaction time (e.g. 300 ms ± 100 ms) before sending TryMove
                int reactionMs = SampleReactionMs(reactionRng, config.ReactionMeanMs, config.ReactionJitterMs);
                metrics.TotalReactionMs += reactionMs;
                metrics.ReactionSamples++;

                if (reactionMs > 0)
                {
                    int winIdxBefore = currentWin.Index;
                    tracked.TickMicros(reactionMs * 1000L);
                    if (!tracked.IsRunning)
                    {
                        metrics.ReactionTimeouts++;
                        break;
                    }
                    if (tracked.CurrentWindow.Index != winIdxBefore)
                    {
                        // Bot reacted slower than the window deadline -> genuine timeout
                        metrics.ReactionTimeouts++;
                        continue;
                    }
                }

                Cell fromBefore = tracked.Horse;
                int prevMovedEvents = tracked.MovedEventCount;
                MoveResult result = tracked.TryMove(chosen);

                if (!result.Landed)
                {
                    metrics.Anomalies.Add(new CoreAnomaly(
                        bot.Id, seed, step, "LEGAL_MOVE_REJECTED",
                        $"Chosen legal move {chosen} was rejected: {result.Reject}."));
                    break;
                }

                // Verify exact knight delta and 5-column bounds
                int dx = result.To.Col - fromBefore.Col;
                int dy = result.To.Row - fromBefore.Row;
                if (!KnightGeometry.IsAllowedDelta(dx, dy) || !KnightGeometry.IsValidColumn(result.To.Col))
                {
                    metrics.Anomalies.Add(new CoreAnomaly(
                        bot.Id, seed, step, "INVALID_LANDING",
                        $"Invalid jump delta ({dx},{dy}) or column {result.To.Col} from {fromBefore}."));
                }

                if (result.Predicted && result.Fooled)
                {
                    metrics.Anomalies.Add(new CoreAnomaly(
                        bot.Id, seed, step, "PREDICTED_AND_FOOLED",
                        "MoveResult has both Predicted=true and Fooled=true."));
                }

                if (tracked.MovedEventCount != prevMovedEvents + 1)
                {
                    metrics.Anomalies.Add(new CoreAnomaly(
                        bot.Id, seed, step, "ON_MOVED_MISMATCH",
                        $"OnMoved count delta was {tracked.MovedEventCount - prevMovedEvents}, expected 1."));
                }

                if (result.CourageTriggered)
                {
                    metrics.CourageActivations++;
                }

                if (result.MercyTriggered)
                {
                    metrics.MercyActivations++;
                }

                if (result.IsBluff)
                {
                    metrics.BluffCount++;
                }

                if (result.WasMimic && (result.Predicted || result.Fooled))
                {
                    int conf = currentWin.MimicConfidencePercent;
                    metrics.ConfidenceSum += conf;
                    if (conf >= tracked.Session.Params.BluffConfidencePercent)
                    {
                        metrics.HighConfidenceForks++;
                    }
                }

                bool isSwitch = baitBot != null && baitBot.IsInSwitchPhase(step);
                metrics.Moves.Add(new MoveRecord(step, chosen, result, isSwitch));

                lastMove = chosen;
                lastResult = result;

                // Advance cleanly past the jump (JumpDurationMs) to the exact opening of the next window
                if (tracked.IsRunning)
                {
                    tracked.FinishCurrentWindow();
                }
            }

            if (tracked.IsRunning)
            {
                tracked.Session.Quit();
            }

            metrics.EndedByGameOver = tracked.IsGameOver;
            metrics.EndReason = tracked.FinalSummary != null ? tracked.FinalSummary.Reason : GameOverReason.None;
            metrics.SpawnedRowCount = tracked.SpawnedRows.Count;
            metrics.FinalRow = tracked.Horse.Row;
            metrics.Score = tracked.FinalSummary != null ? tracked.FinalSummary.Score : 0;
            metrics.DurationMs = tracked.FinalSummary != null
                ? tracked.FinalSummary.DurationMs
                : tracked.Session.ClockMicros / 1000;
            metrics.CoreSummary = tracked.FinalSummary;

            if (profile != null && tracked.IsGameOver)
            {
                profile.RecordRun(tracked.Session);
            }

            return metrics;
        }

        private static int SampleReactionMs(Random rng, int meanMs, int jitterMs)
        {
            if (meanMs <= 0 && jitterMs <= 0) return 0;
            int j = Math.Max(0, jitterMs);
            int delta = j > 0 ? rng.Next(-j, j + 1) : 0;
            return Math.Max(0, meanMs + delta);
        }

        private static int ComputeReactionSeed(int seed, string botId)
        {
            unchecked
            {
                uint hash = 2166136261u;
                if (botId != null)
                {
                    for (int i = 0; i < botId.Length; i++)
                    {
                        hash ^= botId[i];
                        hash *= 16777619u;
                    }
                }
                hash ^= (uint)seed * 2654435761u;
                hash ^= 0x51A7BEEFu;
                return (int)hash;
            }
        }

        public BotAggregateReport RunBot(IHorseBot bot, SimulationConfig config)
        {
            var runs = new List<SingleRunMetrics>(config.RunCount);
            PlayerProfile profile = config.CarryProfileAcrossRuns ? new PlayerProfile { PlayerId = bot.Id } : null;

            foreach (int seed in config.EnumerateSeeds())
            {
                runs.Add(RunSingle(bot, seed, config, profile));
            }

            return BotAggregateReport.Aggregate(bot, runs);
        }
    }
}
