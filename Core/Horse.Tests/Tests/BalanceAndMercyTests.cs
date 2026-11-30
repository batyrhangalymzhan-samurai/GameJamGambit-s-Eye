using System.Collections.Generic;
using Horse.Core;
using Horse.Sim.Bots;
using Horse.Sim.CoreApi;
using Horse.Sim.Simulation;
using NUnit.Framework;

namespace Horse.Tests.Tests
{
    [TestFixture]
    public sealed class BalanceAndMercyTests
    {
        [TestCase(1)]
        [TestCase(42)]
        [TestCase(1337)]
        [TestCase(2026)]
        public void MimicForks_CrossSideShare_IsBetween50And70Percent_AcrossTrack(int seed)
        {
            GameParams p = GameParams.CreateDefault();
            var director = new WaveDirector(seed, p);
            var track = new TrackGenerator(seed, p, director);

            const int rowsToScan = 2000;
            // Pre-generate rowsToScan + 2 rows
            _ = track.GetRow(rowsToScan + 2);

            int crossForks = 0;
            int sameSideForks = 0;

            for (int y = 0; y < rowsToScan; y++)
            {
                RowData row = track.GetRow(y);
                if (row.Phase != WavePhase.Mimic)
                {
                    continue;
                }

                RowData next1 = track.GetRow(y + 1);
                RowData next2 = track.GetRow(y + 2);

                for (int col = 0; col < p.Columns; col++)
                {
                    if (!row.HasMark(col))
                    {
                        continue;
                    }

                    // Find all legal forward knight moves from (col, y) that hit a mark
                    int hits = 0;
                    JumpDir first = default, second = default;
                    for (int d = 0; d < JumpDirs.Count; d++)
                    {
                        var dir = (JumpDir)d;
                        int nc = col + dir.DeltaCol();
                        if (nc < 0 || nc >= p.Columns) continue;

                        bool hasMark = dir.DeltaRow() == 1 ? next1.HasMark(nc) : next2.HasMark(nc);
                        if (!hasMark) continue;

                        if (hits == 0) first = dir;
                        else if (hits == 1) second = dir;
                        hits++;
                    }

                    if (hits == 2)
                    {
                        if (first.IsRight() != second.IsRight())
                            crossForks++;
                        else
                            sameSideForks++;
                    }
                }
            }

            int totalForks = crossForks + sameSideForks;
            Assert.That(totalForks, Is.GreaterThanOrEqualTo(200),
                $"Expected substantial Mimic fork sample over {rowsToScan} rows (seed={seed}).");

            double crossPct = 100.0 * crossForks / totalForks;
            Assert.That(crossPct, Is.InRange(50.0, 70.0),
                $"Seed {seed}: cross-side (L/R) Mimic fork share was {crossPct:F1}% ({crossForks}/{totalForks}), expected 50–70%.");

            // Also verify TrackGenerator's own counters report a share within 50–70%
            int genTotal = track.MimicCrossForks + track.MimicSameSideForks;
            Assert.That(genTotal, Is.GreaterThan(0));
            double genCrossPct = 100.0 * track.MimicCrossForks / genTotal;
            Assert.That(genCrossPct, Is.InRange(50.0, 70.0),
                $"Seed {seed}: TrackGenerator.MimicCrossForks share was {genCrossPct:F1}%, expected 50–70%.");
        }

        [Test]
        public void LiveGameSession_MimicForks_CrossSideShare_IsBetween50And70Percent()
        {
            var runner = new SessionRunner();
            var cfg = new SimulationConfig
            {
                SeedStart = 500,
                RunCount = 20,
                MaxMovesPerRun = 250,
                TickDeltaTime = 0.05f
            };

            BotAggregateReport report = runner.RunBot(new RandomBot(), cfg);
            int totalForks = report.TotalMimicCrossForks + report.TotalMimicSameSideForks;
            Assert.That(totalForks, Is.GreaterThanOrEqualTo(200));

            Assert.That(report.CrossForkPct, Is.InRange(50.0, 70.0),
                $"Live session L/R Mimic fork share was {report.CrossForkPct:F1}% ({report.TotalMimicCrossForks}/{totalForks}), expected 50–70%.");
        }

        [Test]
        public void MercyRule_DoesNotTriggerAt80Percent_AndTriggersAfterMoreThan80PercentReadsIn10Forks()
        {
            // Keep default MercyWindowForks=10, MercyReadPercent=80; disable energy drain and lengthen
            // first Mimic phase so we can test 8/10 boundary, 9/10 trigger, paused Mimic windows, and recovery.
            GameParams p = GameParams.CreateDefault();
            Assert.That(p.MercyWindowForks, Is.EqualTo(10));
            Assert.That(p.MercyReadPercent, Is.EqualTo(80));
            p.WindowCost = 0;
            p.ReadPenalty = 0;
            p.MissPenalty = 0;
            p.MimicBlocksStart = 6; // 48 rows -> plenty of forks in one Mimic phase
            p.MimicBlocksMax = 6;

            const int seed = 42;
            var session = new TrackedGameSession(seed, parameters: p);
            var mercyUntilRows = new List<int>();
            session.Session.OnMercy += untilRow => mercyUntilRows.Add(untilRow);
            session.Start();

            int mimicForksResolved = 0;
            bool sawMercyTrigger = false;
            int mercyUntilRow = -1;
            int pausedMimicForkWindowsSeen = 0;
            bool sawMimicResumeAfterMercy = false;

            // Pattern on Mimic forks: F, F, R, R, R, R, R, R, R, R (8/10 = 80% -> NO mercy),
            // then fork #11 = R (rolling window drops first F -> 9/10 = 90% > 80% -> MERCY!)
            for (int step = 0; step < 300 && session.IsRunning; step++)
            {
                WindowInfo win = session.CurrentWindow;
                IReadOnlyList<LegalMove> legal = session.GetLegalMoves();

                if (sawMercyTrigger && !sawMimicResumeAfterMercy)
                {
                    if (session.Horse.Row < mercyUntilRow && win.Phase == WavePhase.Mimic && win.IsFork)
                    {
                        Assert.That(session.Session.IsMercyActive, Is.True,
                            $"Expected IsMercyActive=true at row {session.Horse.Row} (< {mercyUntilRow}).");
                        Assert.That(win.MercyActive, Is.True);
                        Assert.That(win.IsMimic, Is.False,
                            "During mercy, Mimic must NOT predict on forks.");

                        int journalBefore = session.Journal.Count;
                        MoveResult pausedRes = session.TryMove(win.ForkA);
                        Assert.That(pausedRes.Landed, Is.True);
                        Assert.That(pausedRes.WasMimic, Is.False);
                        Assert.That(pausedRes.Predicted, Is.False);
                        Assert.That(pausedRes.Fooled, Is.False);
                        Assert.That(session.Journal.Count, Is.EqualTo(journalBefore),
                            "MimicJournal must not record new entries during mercy.");

                        pausedMimicForkWindowsSeen++;
                        session.Tick(session.Session.WindowTimeLeftSeconds + 0.001f);
                        continue;
                    }

                    if (session.Horse.Row >= mercyUntilRow && win.IsMimic)
                    {
                        Assert.That(session.Session.IsMercyActive, Is.False);
                        Assert.That(win.MercyActive, Is.False);
                        sawMimicResumeAfterMercy = true;
                        break;
                    }
                }

                JumpDir chosen;
                if (win.IsMimic && !sawMercyTrigger)
                {
                    JumpDir predictedDir = GetExpectedPrediction(session.Session, win.ForkA, win.ForkB, p);
                    JumpDir fooledDir = predictedDir == win.ForkA ? win.ForkB : win.ForkA;

                    // Forks 0 and 1 -> Fooled; Forks 2..10 -> Read
                    bool wantRead = mimicForksResolved >= 2;
                    chosen = wantRead ? predictedDir : fooledDir;

                    MoveResult res = session.TryMove(chosen);
                    Assert.That(res.Landed, Is.True);
                    Assert.That(res.Predicted, Is.EqualTo(wantRead),
                        $"Fork #{mimicForksResolved + 1}: expected Predicted={wantRead}.");

                    mimicForksResolved++;

                    if (mimicForksResolved <= 10)
                    {
                        // Up to 8/10 = 80% (not strictly > 80%): mercy MUST NOT trigger
                        Assert.That(res.MercyTriggered, Is.False,
                            $"Mercy triggered too early at fork #{mimicForksResolved} (<= 80% reads).");
                        Assert.That(mercyUntilRows.Count, Is.EqualTo(0));
                        Assert.That(session.Session.IsMercyActive, Is.False);
                    }
                    else if (mimicForksResolved == 11)
                    {
                        // Rolling window of last 10 forks now has 9/10 = 90% > 80% -> mercy MUST trigger!
                        Assert.That(res.MercyTriggered, Is.True,
                            "Expected MercyTriggered=true when rolling 10-fork read rate reached 9/10 (90% > 80%).");
                        Assert.That(mercyUntilRows.Count, Is.EqualTo(1),
                            "Expected OnMercy event to fire exactly once on 9/10 trigger.");
                        Assert.That(mercyUntilRows[0], Is.GreaterThan(res.From.Row));

                        sawMercyTrigger = true;
                        mercyUntilRow = mercyUntilRows[0];
                    }
                }
                else
                {
                    chosen = PickFirstMark(legal);
                    MoveResult res = session.TryMove(chosen);
                    Assert.That(res.Landed, Is.True);
                }

                if (session.IsRunning)
                {
                    session.Tick(session.Session.WindowTimeLeftSeconds + 0.001f);
                }
            }

            Assert.That(sawMercyTrigger, Is.True, "Mercy rule never triggered.");
            Assert.That(pausedMimicForkWindowsSeen, Is.GreaterThanOrEqualTo(1),
                "Expected at least one Mimic-phase fork window paused by mercy.");
            Assert.That(sawMimicResumeAfterMercy, Is.True,
                "Expected Mimic to resume making predictions in the next Mimic phase after mercy ended.");

            // Mercy must NOT mutate the generated row ribbon for the same seed
            var baseline = new TrackedGameSession(seed, parameters: p);
            baseline.Start();
            for (int i = 0; i < baseline.SpawnedRows.Count && i < session.SpawnedRows.Count; i++)
            {
                Assert.That(session.SpawnedRows[i].MarkMask, Is.EqualTo(baseline.SpawnedRows[i].MarkMask));
            }
        }

        [Test]
        public void MercyRule_TriggersWithUnmodifiedDefaultParams_On9Of10Reads()
        {
            // Verify with 100% unmodified GameParams.CreateDefault()
            GameParams p = GameParams.CreateDefault();
            var session = new TrackedGameSession(77);
            int onMercyCount = 0;
            session.Session.OnMercy += _ => onMercyCount++;
            session.Start();

            int forks = 0;
            bool triggeredAt11 = false;

            // Pattern: F, F, R, R, R, R, R, R, R, R, R -> survives default energy thanks to Calm+Breather recovery
            for (int step = 0; step < 250 && session.IsRunning && forks < 11; step++)
            {
                WindowInfo win = session.CurrentWindow;
                IReadOnlyList<LegalMove> legal = session.GetLegalMoves();

                JumpDir chosen;
                if (win.IsMimic)
                {
                    JumpDir pred = GetExpectedPrediction(session.Session, win.ForkA, win.ForkB, p);
                    JumpDir fool = pred == win.ForkA ? win.ForkB : win.ForkA;
                    bool wantRead = forks >= 2;
                    chosen = wantRead ? pred : fool;

                    MoveResult res = session.TryMove(chosen);
                    Assert.That(res.Landed, Is.True);
                    Assert.That(res.Predicted, Is.EqualTo(wantRead));
                    forks++;

                    if (forks <= 10)
                    {
                        Assert.That(res.MercyTriggered, Is.False);
                        Assert.That(onMercyCount, Is.EqualTo(0));
                    }
                    else
                    {
                        Assert.That(res.MercyTriggered, Is.True);
                        Assert.That(onMercyCount, Is.EqualTo(1));
                        triggeredAt11 = true;
                    }
                }
                else
                {
                    chosen = PickFirstMark(legal);
                    session.TryMove(chosen);
                }

                if (session.IsRunning)
                {
                    session.Tick(session.Session.WindowTimeLeftSeconds + 0.001f);
                }
            }

            Assert.That(triggeredAt11, Is.True,
                $"Expected Mercy trigger on 11th fork (9/10 reads) under default GameParams (reached {forks} forks, energy={session.Energy}).");
        }

        [Test]
        public void CarryProfile_AlternatingBot_Forks1To10_AccuracyDoesNotExceed80Percent()
        {
            var runner = new SessionRunner();
            var cfg = new SimulationConfig
            {
                SeedStart = 1000,
                RunCount = 30,
                MaxMovesPerRun = 400,
                TickDeltaTime = 0.05f,
                CarryProfileAcrossRuns = true
            };

            BotAggregateReport report = runner.RunBot(new AlternatingBot(), cfg);

            Assert.That(report.EarlyForkSamples, Is.GreaterThanOrEqualTo(200),
                "Expected >= 200 fork samples across forks 1–10.");
            Assert.That(report.EarlyPredictedPct, Is.LessThanOrEqualTo(80.0),
                $"With carry-profile (30%), AlternatingBot forks 1–10 accuracy was {report.EarlyPredictedPct:F1}%, exceeding 80% ceiling.");

            // Also verify steady-state warmed-up runs (runs #11..#30) stay <= 80% on forks 1–10
            int warmRead = 0, warmTotal = 0;
            for (int r = 10; r < report.Runs.Count; r++)
            {
                SingleRunMetrics run = report.Runs[r];
                int seen = 0;
                for (int i = 0; i < run.Moves.Count && seen < 10; i++)
                {
                    MoveResult res = run.Moves[i].Result;
                    if (res.WasMimic && (res.Predicted || res.Fooled))
                    {
                        if (res.Predicted) warmRead++;
                        warmTotal++;
                        seen++;
                    }
                }
            }

            Assert.That(warmTotal, Is.GreaterThanOrEqualTo(100));
            double warmEarlyPct = 100.0 * warmRead / warmTotal;
            Assert.That(warmEarlyPct, Is.LessThanOrEqualTo(80.0),
                $"Steady-state warmed carry-profile runs (11..30) had {warmEarlyPct:F1}% on forks 1–10 (> 80%).");
        }

        private static JumpDir GetExpectedPrediction(GameSession session, JumpDir a, JumpDir b, GameParams p)
        {
            long[] ppm = new long[JumpDirs.Count];
            session.DebugPredictorDistribution(a, b, ppm);
            long pa = ppm[(int)a];
            long pb = ppm[(int)b];
            if (pa != pb) return pa > pb ? a : b;

            long priorA = ComputePrior(a, p);
            long priorB = ComputePrior(b, p);
            if (priorA != priorB) return priorA > priorB ? a : b;
            return (byte)a < (byte)b ? a : b;
        }

        private static long ComputePrior(JumpDir d, GameParams p)
        {
            long r = p.PriorRightPercent;
            long l = p.PriorLongPercent;
            switch (d)
            {
                case JumpDir.LongRight: return r * l * 100;
                case JumpDir.LongLeft: return (100 - r) * l * 100;
                case JumpDir.WideRight: return r * (100 - l) * 100;
                default: return (100 - r) * (100 - l) * 100;
            }
        }

        private static JumpDir PickFirstMark(IReadOnlyList<LegalMove> legal)
        {
            for (int i = 0; i < legal.Count; i++)
                if (legal[i].HasMark) return legal[i].Dir;
            return legal[0].Dir;
        }
    }
}
