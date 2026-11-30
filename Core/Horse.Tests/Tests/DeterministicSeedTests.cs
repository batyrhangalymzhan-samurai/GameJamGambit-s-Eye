using System;
using System.Collections.Generic;
using Horse.Core;
using Horse.Sim.CoreApi;
using Horse.Tests.Helpers;
using NUnit.Framework;

namespace Horse.Tests.Tests
{
    [TestFixture]
    public sealed class DeterministicSeedTests
    {
        [TestCase(0)]
        [TestCase(42)]
        [TestCase(123456)]
        [TestCase(-98765)]
        [TestCase(int.MinValue)]
        [TestCase(int.MaxValue)]
        public void SameSeed_ProducesIdenticalRowRibbonMoveResultsAndSummary(int seed)
        {
            const int maxSteps = 120;
            SessionTrace traceA = RunDeterministicScript(seed, inputSeed: 12345, maxSteps);
            SessionTrace traceB = RunDeterministicScript(seed, inputSeed: 12345, maxSteps);

            Assert.That(traceA.Rows.Count, Is.GreaterThan(0), "Expected OnRowSpawned to emit rows.");
            Assert.That(traceB.Rows.Count, Is.EqualTo(traceA.Rows.Count),
                $"Same seed ({seed}) emitted different row counts: {traceA.Rows.Count} vs {traceB.Rows.Count}.");

            for (int i = 0; i < traceA.Rows.Count; i++)
            {
                RowData a = traceA.Rows[i];
                RowData b = traceB.Rows[i];
                Assert.That(b.Index, Is.EqualTo(a.Index), $"Row index mismatch at {i}.");
                Assert.That(b.MarkMask, Is.EqualTo(a.MarkMask), $"MarkMask diverged at row {a.Index} (seed={seed}).");
                Assert.That(b.Phase, Is.EqualTo(a.Phase), $"WavePhase diverged at row {a.Index} (seed={seed}).");
                Assert.That(b.Block, Is.EqualTo(a.Block), $"Block diverged at row {a.Index} (seed={seed}).");
                Assert.That(b.Cycle, Is.EqualTo(a.Cycle), $"Cycle diverged at row {a.Index} (seed={seed}).");
            }

            Assert.That(traceB.Results.Count, Is.EqualTo(traceA.Results.Count));
            for (int i = 0; i < traceA.Results.Count; i++)
            {
                MoveResult a = traceA.Results[i];
                MoveResult b = traceB.Results[i];
                Assert.That(b.Landed, Is.EqualTo(a.Landed), $"Landed diverged at step {i}.");
                Assert.That(b.Hit, Is.EqualTo(a.Hit), $"Hit diverged at step {i}.");
                Assert.That(b.Predicted, Is.EqualTo(a.Predicted), $"Predicted diverged at step {i}.");
                Assert.That(b.Fooled, Is.EqualTo(a.Fooled), $"Fooled diverged at step {i}.");
                Assert.That(b.Energy, Is.EqualTo(a.Energy), $"Energy diverged at step {i}.");
                Assert.That(b.Outcome, Is.EqualTo(a.Outcome), $"Outcome diverged at step {i}.");
            }

            Assert.That(traceB.Summary.Distance, Is.EqualTo(traceA.Summary.Distance));
            Assert.That(traceB.Summary.Score, Is.EqualTo(traceA.Summary.Score));
            Assert.That(traceB.Summary.ReadCount, Is.EqualTo(traceA.Summary.ReadCount));
            Assert.That(traceB.Summary.FooledCount, Is.EqualTo(traceA.Summary.FooledCount));
        }

        [Test]
        public void SameSeed_WithDifferentPlayerInputs_StillProducesIdenticalRowRibbon()
        {
            const int seed = 2026;
            SessionTrace traceLefty = RunDeterministicScript(seed, inputSeed: 1, maxSteps: 80);
            SessionTrace traceRighty = RunDeterministicScript(seed, inputSeed: 9999, maxSteps: 80);

            int commonRows = Math.Min(traceLefty.Rows.Count, traceRighty.Rows.Count);
            Assert.That(commonRows, Is.GreaterThanOrEqualTo(30));

            for (int i = 0; i < commonRows; i++)
            {
                RowData a = traceLefty.Rows[i];
                RowData b = traceRighty.Rows[i];
                Assert.That(b.Index, Is.EqualTo(a.Index));
                Assert.That(b.MarkMask, Is.EqualTo(a.MarkMask),
                    $"Row {a.Index} MarkMask depended on player input for same seed {seed}!");
                Assert.That(b.Phase, Is.EqualTo(a.Phase));
            }
        }

        [Test]
        public void SameSeed_InterleavedWithOtherSeed_HasNoLeakedGlobalRngState()
        {
            const int targetSeed = 4242;
            SessionTrace first = RunDeterministicScript(targetSeed, inputSeed: 7, maxSteps: 80);
            _ = RunDeterministicScript(999999, inputSeed: 8, maxSteps: 80);
            SessionTrace second = RunDeterministicScript(targetSeed, inputSeed: 7, maxSteps: 80);

            Assert.That(second.Rows.Count, Is.EqualTo(first.Rows.Count));
            for (int i = 0; i < first.Rows.Count; i++)
            {
                Assert.That(second.Rows[i].MarkMask, Is.EqualTo(first.Rows[i].MarkMask),
                    $"Row {i} diverged after interleaving another seed.");
            }
        }

        [Test]
        public void DifferentSeeds_ProduceDistinctRowRibbons()
        {
            SessionTrace t1 = RunDeterministicScript(101, inputSeed: 1, maxSteps: 60);
            SessionTrace t2 = RunDeterministicScript(202, inputSeed: 1, maxSteps: 60);
            SessionTrace t3 = RunDeterministicScript(303, inputSeed: 1, maxSteps: 60);

            bool same12 = AreRibbonsIdentical(t1.Rows, t2.Rows);
            bool same13 = AreRibbonsIdentical(t1.Rows, t3.Rows);
            bool same23 = AreRibbonsIdentical(t2.Rows, t3.Rows);

            Assert.That(same12 && same13 && same23, Is.False,
                "Distinct seeds produced identical row ribbons.");
        }

        [Test]
        public void GameSessionReplay_ReproducesExactSummary()
        {
            const int seed = 777;
            var tracked = new TrackedGameSession(seed);
            tracked.Start();

            var rng = new Random(123);
            for (int step = 0; step < 60 && tracked.IsRunning; step++)
            {
                IReadOnlyList<LegalMove> legal = tracked.GetLegalMoves();
                var marks = new List<LegalMove>();
                for (int i = 0; i < legal.Count; i++)
                    if (legal[i].HasMark) marks.Add(legal[i]);

                LegalMove pick = marks.Count > 0 ? marks[rng.Next(marks.Count)] : legal[0];
                tracked.TryMove(pick.Dir);
                if (tracked.IsRunning)
                {
                    tracked.AdvanceToNextWindow();
                }
            }

            if (tracked.IsRunning)
            {
                tracked.Session.Quit();
            }

            RunSummary orig = tracked.FinalSummary;
            Assert.That(orig, Is.Not.Null);

            RunSummary replayed = GameSession.Replay(
                seed,
                tracked.Session.InputLog,
                tracked.Session.ClockMicros);

            Assert.That(replayed.Distance, Is.EqualTo(orig.Distance));
            Assert.That(replayed.Score, Is.EqualTo(orig.Score));
            Assert.That(replayed.Hits, Is.EqualTo(orig.Hits));
            Assert.That(replayed.ReadCount, Is.EqualTo(orig.ReadCount));
            Assert.That(replayed.FooledCount, Is.EqualTo(orig.FooledCount));
            Assert.That(replayed.FinalEnergy, Is.EqualTo(orig.FinalEnergy));
        }

        private static bool AreRibbonsIdentical(IReadOnlyList<RowData> a, IReadOnlyList<RowData> b)
        {
            int n = Math.Min(a.Count, b.Count);
            if (n == 0) return false;
            for (int i = 0; i < n; i++)
                if (a[i].MarkMask != b[i].MarkMask) return false;
            return true;
        }

        private static SessionTrace RunDeterministicScript(int seed, int inputSeed, int maxSteps)
        {
            var session = new TrackedGameSession(seed);
            session.Start();

            var rng = new Random(inputSeed);
            var results = new List<MoveResult>(maxSteps);

            for (int step = 0; step < maxSteps && session.IsRunning; step++)
            {
                IReadOnlyList<LegalMove> legal = session.GetLegalMoves();
                var marks = new List<LegalMove>();
                for (int i = 0; i < legal.Count; i++)
                    if (legal[i].HasMark) marks.Add(legal[i]);

                LegalMove pick = marks.Count > 0
                    ? marks[rng.Next(marks.Count)]
                    : legal[rng.Next(legal.Count)];

                MoveResult res = session.TryMove(pick.Dir);
                results.Add(res);

                if (session.IsRunning)
                {
                    session.AdvanceToNextWindow();
                }
            }

            if (session.IsRunning)
            {
                session.Session.Quit();
            }

            return new SessionTrace(
                new List<RowData>(session.SpawnedRows),
                results,
                session.FinalSummary);
        }

        private sealed class SessionTrace
        {
            public List<RowData> Rows { get; }
            public List<MoveResult> Results { get; }
            public RunSummary Summary { get; }

            public SessionTrace(List<RowData> rows, List<MoveResult> results, RunSummary summary)
            {
                Rows = rows;
                Results = results;
                Summary = summary;
            }
        }
    }
}
