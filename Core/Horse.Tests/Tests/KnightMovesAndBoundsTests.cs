using System;
using System.Collections.Generic;
using Horse.Core;
using Horse.Sim.CoreApi;
using Horse.Tests.Helpers;
using NUnit.Framework;

namespace Horse.Tests.Tests
{
    [TestFixture]
    public sealed class KnightMovesAndBoundsTests
    {
        [Test]
        public void JumpDirs_ExposesExactlyFourForwardKnightVectors()
        {
            Assert.That(JumpDirs.Count, Is.EqualTo(4));
            Assert.That(JumpDirs.All.Count, Is.EqualTo(4));

            var actualDeltas = new HashSet<GridDelta>();
            for (int i = 0; i < JumpDirs.All.Count; i++)
            {
                JumpDir d = JumpDirs.All[i];
                var delta = new GridDelta(d.DeltaCol(), d.DeltaRow());
                Assert.That(KnightGeometry.IsAllowedDelta(delta), Is.True,
                    $"JumpDir.{d} has disallowed delta {delta}.");
                Assert.That(actualDeltas.Add(delta), Is.True,
                    $"Duplicate delta {delta} in JumpDirs.All.");
            }

            Assert.That(actualDeltas.SetEquals(KnightGeometry.AllowedDeltas), Is.True,
                "JumpDirs must match exactly {(-2,+1), (-1,+2), (+1,+2), (+2,+1)}.");
        }

        [TestCase(1)]
        [TestCase(42)]
        [TestCase(1337)]
        public void LegalMoves_AlwaysSubsetOfFourForwardKnightVectors_AndExactForEveryColumn0To4(int seed)
        {
            for (int targetCol = KnightGeometry.MinColumn; targetCol <= KnightGeometry.MaxColumn; targetCol++)
            {
                var session = new TrackedGameSession(seed + targetCol);
                session.Start();

                bool reached = SessionTestHelpers.NavigateToColumn(session, targetCol);
                Assert.That(reached, Is.True,
                    $"Failed to navigate knight to column {targetCol} (seed={seed + targetCol}).");

                IReadOnlyList<LegalMove> legal = session.GetLegalMoves();
                Assert.That(legal, Is.Not.Null);
                Assert.That(legal.Count, Is.InRange(2, 4),
                    $"Column {targetCol} must have between 2 and 4 legal forward knight moves.");

                List<JumpDir> expected = KnightGeometry.GetExpectedLegalDirs(targetCol);
                var seen = new HashSet<JumpDir>();

                for (int i = 0; i < legal.Count; i++)
                {
                    LegalMove move = legal[i];
                    int dx = move.Target.Col - session.Horse.Col;
                    int dy = move.Target.Row - session.Horse.Row;

                    Assert.That(KnightGeometry.IsAllowedDelta(dx, dy), Is.True,
                        $"Illegal knight vector ({dx},{dy}) returned by GetLegalMoves() at col={targetCol}.");
                    Assert.That(seen.Add(move.Dir), Is.True,
                        $"Duplicate move {move.Dir} returned by GetLegalMoves() at col={targetCol}.");
                    Assert.That(move.Target.Col, Is.InRange(KnightGeometry.MinColumn, KnightGeometry.MaxColumn),
                        $"Legal move {move.Dir} from col={targetCol} escapes 5-column board to col={move.Target.Col}.");
                }

                Assert.That(seen.SetEquals(expected), Is.True,
                    $"Column {targetCol}: expected [{string.Join(", ", expected)}], actual [{string.Join(", ", seen)}].");
            }
        }

        [Test]
        public void TryMove_FromCenterColumn_AllFourForwardMovesAreLegalAndApplyExactDeltas()
        {
            for (int i = 0; i < KnightGeometry.AllDirections.Length; i++)
            {
                JumpDir dir = KnightGeometry.AllDirections[i];
                GridDelta expectedDelta = KnightGeometry.ExpectedDelta(dir);

                var session = new TrackedGameSession(100 + i);
                session.Start();
                Assert.That(session.Horse.Col, Is.EqualTo(KnightGeometry.CenterColumn));

                Cell fromBefore = session.Horse;
                IReadOnlyList<LegalMove> legalBefore = session.GetLegalMoves();
                Assert.That(legalBefore.Count, Is.EqualTo(4),
                    "Center column (2) must expose all 4 forward knight moves: (-2,+1), (-1,+2), (+1,+2), (+2,+1).");

                MoveResult result = session.TryMove(dir);
                Assert.That(result.Landed, Is.True, $"Expected {dir} {expectedDelta} from center column to land.");
                Assert.That(result.From, Is.EqualTo(fromBefore));
                Assert.That(result.To.Col, Is.EqualTo(fromBefore.Col + expectedDelta.Dx));
                Assert.That(result.To.Row, Is.EqualTo(fromBefore.Row + expectedDelta.Dy));
                Assert.That(result.To.Col, Is.InRange(KnightGeometry.MinColumn, KnightGeometry.MaxColumn));
                Assert.That(session.Horse, Is.EqualTo(result.To));

                // Second move in the same window must be rejected
                MoveResult duplicate = session.TryMove(dir);
                Assert.That(duplicate.Landed, Is.False);
                Assert.That(duplicate.Reject, Is.EqualTo(MoveReject.AlreadyMoved));
            }
        }

        [TestCase(0, JumpDir.WideLeft)]
        [TestCase(0, JumpDir.LongLeft)]
        [TestCase(1, JumpDir.WideLeft)]
        [TestCase(3, JumpDir.WideRight)]
        [TestCase(4, JumpDir.LongRight)]
        [TestCase(4, JumpDir.WideRight)]
        public void TryMove_OutOfBoundsMove_IsRejectedAndKnightStaysInsideFiveColumns(
            int startCol,
            JumpDir illegalDir)
        {
            var session = new TrackedGameSession(500 + startCol * 10 + (int)illegalDir);
            session.Start();

            Assert.That(SessionTestHelpers.NavigateToColumn(session, startCol), Is.True,
                $"Could not navigate knight to col={startCol}.");

            Cell posBefore = session.Horse;
            int movedEventsBefore = session.MovedEventCount;

            MoveResult result = session.TryMove(illegalDir);

            Assert.That(result.Landed, Is.False,
                $"Out-of-bounds move {illegalDir} from col={startCol} must NOT land.");
            Assert.That(result.Reject, Is.EqualTo(MoveReject.OffBoard));
            Assert.That(session.MovedEventCount, Is.EqualTo(movedEventsBefore),
                "OnMoved must not fire for a rejected out-of-bounds move.");
            Assert.That(session.Horse, Is.EqualTo(posBefore));
            Assert.That(session.Horse.Col, Is.InRange(KnightGeometry.MinColumn, KnightGeometry.MaxColumn));
        }

        [TestCase((byte)4)]
        [TestCase((byte)99)]
        [TestCase((byte)255)]
        public void TryMove_InvalidDirectionValue_IsRejected(byte rawDir)
        {
            var session = new TrackedGameSession(123);
            session.Start();

            MoveResult result = session.TryMove((JumpDir)rawDir);
            Assert.That(result.Landed, Is.False);
            Assert.That(result.Reject, Is.EqualTo(MoveReject.InvalidDirection));
            Assert.That(session.Horse.Col, Is.InRange(KnightGeometry.MinColumn, KnightGeometry.MaxColumn));
        }

        [TestCase(7)]
        [TestCase(77)]
        [TestCase(777)]
        public void GameplayWalk_TwoHundredMoves_NeverLeavesFiveColumnsOrUsesNonKnightVector(int seed)
        {
            // Keep energy non-zero so walk covers 200 full windows across all columns
            GameParams p = GameParams.CreateDefault();
            p.WindowCost = 0;
            p.ReadPenalty = 0;
            p.MissPenalty = 0;

            var session = new TrackedGameSession(seed, parameters: p);
            session.Start();
            var rng = new Random(seed);

            int landedCount = 0;
            for (int step = 0; step < 200 && session.IsRunning; step++)
            {
                IReadOnlyList<LegalMove> legal = session.GetLegalMoves();
                Assert.That(KnightGeometry.TryInferColumnFromLegalMoves(legal, out int inferredCol), Is.True,
                    $"Invalid legal move set at step {step}.");
                Assert.That(inferredCol, Is.EqualTo(session.Horse.Col),
                    $"Inferred column mismatch at step {step}.");

                Cell before = session.Horse;
                LegalMove pick = legal[rng.Next(legal.Count)];
                MoveResult result = session.TryMove(pick.Dir);

                Assert.That(result.Landed, Is.True);
                int dx = result.To.Col - before.Col;
                int dy = result.To.Row - before.Row;
                Assert.That(KnightGeometry.IsAllowedDelta(dx, dy), Is.True,
                    $"Step {step}: non-knight delta ({dx},{dy}).");
                Assert.That(result.To.Col, Is.InRange(KnightGeometry.MinColumn, KnightGeometry.MaxColumn),
                    $"Step {step}: column {result.To.Col} escaped 5 columns.");

                landedCount++;
                session.AdvanceToNextWindow();
            }

            Assert.That(landedCount, Is.EqualTo(200));
        }
    }
}
