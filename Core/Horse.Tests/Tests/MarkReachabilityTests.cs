using System.Collections.Generic;
using Horse.Core;
using Horse.Sim.CoreApi;
using Horse.Tests.Helpers;
using NUnit.Framework;

namespace Horse.Tests.Tests
{
    [TestFixture]
    public sealed class MarkReachabilityTests
    {
        private const int RequiredRows = 10_000;

        /// <summary>
        /// Checks 10,000 spawned rows via GameSession.OnRowSpawned:
        /// 1. For EVERY row y in [0..9,999] and EVERY possible landing column c in [0..4] (50,000 landing cells),
        ///    at least one legal forward knight move {(-2,+1),(-1,+2),(+1,+2),(+2,+1)} staying within 5 columns
        ///    lands directly on a mark in row y+1 or y+2 (reachable immediately in the next decision window — in time).
        /// 2. On EVERY decision window during the live 10,000-row run, GetLegalMoves() contains >= 1 mark move
        ///    and taking it lands with Hit == true before the window expires.
        /// 3. Spawned row masks match default-parameter GameSession(seed) identically.
        /// </summary>
        [TestCase(2026)]
        [TestCase(42)]
        [TestCase(1337)]
        public void TenThousandRows_FromEveryLandingPosition_MarkIsReachableInTime(int seed)
        {
            // Non-draining energy parameters ONLY (track/wave/column parameters remain 100% default
            // so TrackGenerator & WaveDirector emit the exact same 10,000-row ribbon as new GameSession(seed)).
            GameParams p = GameParams.CreateDefault();
            p.WindowCost = 0;
            p.ReadPenalty = 0;
            p.MissPenalty = 0;

            var session = new TrackedGameSession(seed, parameters: p);
            session.Start();

            int windowsPlayed = 0;
            int marksHit = 0;

            // Advance session until OnRowSpawned has emitted at least RequiredRows + 2 rows
            // (so we can verify rows 0..9,999 against y+1 and y+2).
            while (session.SpawnedRows.Count < RequiredRows + 2 && session.IsRunning)
            {
                IReadOnlyList<LegalMove> legal = session.GetLegalMoves();
                Assert.That(legal.Count, Is.InRange(2, 4),
                    $"Invalid legal move count at {session.Horse} (seed={seed}).");

                // Every landing position reached live MUST have >= 1 mark move in GetLegalMoves()
                LegalMove? markMove = null;
                for (int i = 0; i < legal.Count; i++)
                {
                    if (legal[i].HasMark)
                    {
                        markMove = legal[i];
                        break;
                    }
                }

                Assert.That(markMove.HasValue, Is.True,
                    $"Live session has NO reachable mark from {session.Horse} at window #{session.CurrentWindow.Index} (seed={seed}).");

                MoveResult res = session.TryMove(markMove.Value.Dir);
                Assert.That(res.Landed, Is.True,
                    $"Mark move {markMove.Value.Dir} failed to land at {session.Horse} (seed={seed}).");
                Assert.That(res.Hit, Is.True,
                    $"Mark move {markMove.Value.Dir} landed at {res.To} but Hit was false (seed={seed}).");

                windowsPlayed++;
                marksHit++;

                // Advance window cleanly in one tick (just past deadline) for fast 10,000-row traversal
                session.Tick(session.Session.WindowTimeLeftSeconds + 0.001f);
            }

            Assert.That(session.SpawnedRows.Count, Is.GreaterThanOrEqualTo(RequiredRows + 2),
                $"Expected >= {RequiredRows + 2} spawned rows, got {session.SpawnedRows.Count} (seed={seed}).");
            Assert.That(marksHit, Is.EqualTo(windowsPlayed));

            // Exhaustive check across ALL 10,000 rows × ALL 5 landing columns = 50,000 landing positions!
            IReadOnlyList<RowData> rows = session.SpawnedRows;
            for (int y = 0; y < RequiredRows; y++)
            {
                Assert.That(rows[y].Index, Is.EqualTo(y),
                    $"Non-contiguous row index at y={y}: got {rows[y].Index}.");

                // Verify MarkMask never sets bits outside 5 columns [0..4]
                Assert.That(rows[y].MarkMask & ~0b11111, Is.EqualTo(0),
                    $"Row {y} has mark bits outside 5 columns: mask=0x{rows[y].MarkMask:X} (seed={seed}).");

                RowData next1 = rows[y + 1];
                RowData next2 = rows[y + 2];

                for (int col = KnightGeometry.MinColumn; col <= KnightGeometry.MaxColumn; col++)
                {
                    int reachableMarks = KnightReachabilitySolver.CountImmediateReachableMarks(col, next1, next2);
                    Assert.That(reachableMarks, Is.GreaterThanOrEqualTo(1),
                        $"Unreachable mark trap at landing cell (col={col}, row={y}) [seed={seed}]: " +
                        $"row+1={next1.ToPattern(5)}, row+2={next2.ToPattern(5)}.");
                }
            }

            // Cross-check: confirm default new GameSession(seed) emits the exact same initial rows
            var defaultSession = new TrackedGameSession(seed);
            defaultSession.Start();
            for (int i = 0; i < defaultSession.SpawnedRows.Count; i++)
            {
                Assert.That(defaultSession.SpawnedRows[i].MarkMask, Is.EqualTo(rows[i].MarkMask),
                    $"Default GameSession(seed={seed}) row {i} mask differed from 10k-row test session.");
            }
        }

        /// <summary>
        /// Verifies that even after an intentional MISS (landing on an empty cell) or TIMEOUT,
        /// a mark is still immediately reachable on the very next decision window.
        /// </summary>
        [Test]
        public void AfterMissOrTimeout_MarkRemainsImmediatelyReachableInNextWindow()
        {
            var session = new TrackedGameSession(99);
            session.Start();

            int missesTested = 0;
            int timeoutsTested = 0;

            for (int step = 0; step < 30 && session.IsRunning; step++)
            {
                IReadOnlyList<LegalMove> legal = session.GetLegalMoves();

                // Verify >= 1 mark reachable right now
                int markCount = 0;
                LegalMove? emptyMove = null;
                LegalMove? markMove = null;
                for (int i = 0; i < legal.Count; i++)
                {
                    if (legal[i].HasMark)
                    {
                        markCount++;
                        if (!markMove.HasValue) markMove = legal[i];
                    }
                    else if (!emptyMove.HasValue)
                    {
                        emptyMove = legal[i];
                    }
                }

                Assert.That(markCount, Is.GreaterThanOrEqualTo(1),
                    $"Zero reachable marks at {session.Horse} on step {step}.");

                if (step == 3 && emptyMove.HasValue)
                {
                    // Deliberately land on an empty cell (miss)
                    MoveResult missRes = session.TryMove(emptyMove.Value.Dir);
                    Assert.That(missRes.Landed, Is.True);
                    Assert.That(missRes.Hit, Is.False);
                    missesTested++;
                }
                else if (step == 6)
                {
                    // Deliberately timeout (do not call TryMove before deadline)
                    timeoutsTested++;
                }
                else
                {
                    MoveResult hitRes = session.TryMove(markMove.Value.Dir);
                    Assert.That(hitRes.Landed, Is.True);
                    Assert.That(hitRes.Hit, Is.True);
                }

                session.Tick(session.Session.WindowTimeLeftSeconds + 0.001f);
            }

            Assert.That(missesTested, Is.GreaterThanOrEqualTo(1), "Expected to test at least one miss recovery.");
            Assert.That(timeoutsTested, Is.EqualTo(1), "Expected to test timeout recovery.");
        }
    }
}
