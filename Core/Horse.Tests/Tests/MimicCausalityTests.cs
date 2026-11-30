using System.Collections.Generic;
using Horse.Core;
using Horse.Sim.CoreApi;
using Horse.Tests.Helpers;
using NUnit.Framework;

namespace Horse.Tests.Tests
{
    /// <summary>
    /// Verifies causal integrity of the Mimic predictor:
    /// «прогноз Мимика не зависит от ввода текущего окна».
    ///
    /// Tests:
    /// 1. Journal entry is committed at window open (CommittedAtMicros == OpenMicros), BEFORE TryMove,
    ///    and remains sealed (Prediction == null, ConfidencePercent == -1) until resolution.
    /// 2. Counterfactual 4-way branching from identical replayed prefixes:
    ///    trying ForkA, ForkB, an empty-cell miss, or letting the window time out ALL reveal the
    ///    EXACT SAME pre-committed Prediction and ConfidencePercent, and EXACTLY ONE of {ForkA, ForkB}
    ///    yields Predicted=true (Read) while the other yields Fooled=true (Fooled).
    /// 3. Direct MimicPredictor.Predict() is pure/side-effect-free before Observe().
    /// </summary>
    [TestFixture]
    public sealed class MimicCausalityTests
    {
        [TestCase(11)]
        [TestCase(42)]
        [TestCase(2026)]
        public void MimicForecast_IsCommittedBeforeInput_AndIdenticalAcrossAllCounterfactualInputsInSameWindow(int seed)
        {
            // Keep energy non-draining only so we can inspect many Mimic forks along a single run
            // (predictor & track generation are unaffected by energy penalties).
            GameParams p = GameParams.CreateDefault();
            p.WindowCost = 0;
            p.ReadPenalty = 0;
            p.MissPenalty = 0;

            var driver = new TrackedGameSession(seed, parameters: p);
            driver.Start();

            var prefix = new List<JumpDir>();
            int mimicForksChecked = 0;

            for (int step = 0; step < 65 && driver.IsRunning && mimicForksChecked < 12; step++)
            {
                WindowInfo win = driver.CurrentWindow;
                IReadOnlyList<LegalMove> legal = driver.GetLegalMoves();

                if (win.IsMimic)
                {
                    // 1. Pre-input commitment & sealing invariants BEFORE TryMove is called
                    MimicJournalEntry pending = driver.Journal.Last;
                    Assert.That(pending, Is.Not.Null, "Mimic window must commit a journal entry on open.");
                    Assert.That(pending.WindowIndex, Is.EqualTo(win.Index));
                    Assert.That(pending.CommittedAtMicros, Is.EqualTo(win.OpenMicros),
                        "Prediction must be committed at window open, before any input.");
                    Assert.That(pending.IsResolved, Is.False);
                    Assert.That(pending.Prediction, Is.Null,
                        "Prediction must remain sealed (null) before the window resolves.");
                    Assert.That(pending.ConfidencePercent, Is.EqualTo(-1));

                    // 2. Counterfactual branching across ForkA, ForkB, non-mark miss (if available), and Timeout
                    VerifyCounterfactualMimicWindow(seed, p, prefix, win, legal);
                    mimicForksChecked++;
                }

                // Advance driver along a habitual rightward pattern so Mimic history evolves non-trivially
                JumpDir nextMove = PickHabitualMarkMove(legal, step);
                MoveResult res = driver.TryMove(nextMove);
                Assert.That(res.Landed, Is.True);
                prefix.Add(nextMove);

                if (driver.IsRunning)
                {
                    driver.AdvanceToNextWindow();
                }
            }

            Assert.That(mimicForksChecked, Is.GreaterThanOrEqualTo(6),
                $"Expected to verify at least 6 Mimic forks (seed={seed}), verified {mimicForksChecked}.");
        }

        [Test]
        public void MimicPredictor_PredictIsPureAndIndependentOfSubsequentInput()
        {
            GameParams p = GameParams.CreateDefault();
            var predictor = new MimicPredictor(p);

            // Feed some history
            predictor.Observe(JumpDir.LongRight, true, JumpDir.LongLeft, JumpDir.LongRight);
            predictor.Observe(JumpDir.LongRight, true, JumpDir.WideLeft, JumpDir.LongRight);
            predictor.Observe(JumpDir.WideRight, false, default, default);

            // Repeated Predict calls before Observe must be identical and side-effect-free
            JumpDir pred1 = predictor.Predict(JumpDir.LongLeft, JumpDir.LongRight, out int conf1);
            JumpDir pred2 = predictor.Predict(JumpDir.LongLeft, JumpDir.LongRight, out int conf2);
            JumpDir pred3 = predictor.Predict(JumpDir.LongRight, JumpDir.LongLeft, out int conf3);

            Assert.That(pred2, Is.EqualTo(pred1));
            Assert.That(conf2, Is.EqualTo(conf1));
            Assert.That(pred3, Is.EqualTo(pred1), "Predict(a,b) must be symmetric in argument order.");
            Assert.That(conf3, Is.EqualTo(conf1));
        }

        private static void VerifyCounterfactualMimicWindow(
            int seed,
            GameParams p,
            IReadOnlyList<JumpDir> prefix,
            WindowInfo win,
            IReadOnlyList<LegalMove> legal)
        {
            JumpDir forkA = win.ForkA;
            JumpDir forkB = win.ForkB;
            Assert.That(forkA, Is.Not.EqualTo(forkB), "Fork must have two distinct directions.");

            // Branch 1: player picks ForkA
            TrackedGameSession branchA = SessionTestHelpers.ReplayPrefix(seed, prefix, parameters: p);
            int journalIdx = branchA.Journal.Count - 1;
            MoveResult resA = branchA.TryMove(forkA);
            MimicJournalEntry entryA = branchA.Journal[journalIdx];

            // Branch 2: player picks ForkB
            TrackedGameSession branchB = SessionTestHelpers.ReplayPrefix(seed, prefix, parameters: p);
            MoveResult resB = branchB.TryMove(forkB);
            MimicJournalEntry entryB = branchB.Journal[journalIdx];

            // Branch 3: player lets window time out (no input at all!)
            TrackedGameSession branchTimeout = SessionTestHelpers.ReplayPrefix(seed, prefix, parameters: p);
            branchTimeout.Tick(branchTimeout.Session.WindowTimeLeftSeconds + 0.001f);
            MimicJournalEntry entryTimeout = branchTimeout.Journal[journalIdx];

            Assert.That(entryA.WindowIndex, Is.EqualTo(win.Index));
            Assert.That(entryB.WindowIndex, Is.EqualTo(win.Index));
            Assert.That(entryTimeout.WindowIndex, Is.EqualTo(win.Index));

            Assert.That(resA.Landed, Is.True);
            Assert.That(resB.Landed, Is.True);
            Assert.That(resA.WasMimic, Is.True);
            Assert.That(resB.WasMimic, Is.True);

            Assert.That(entryA.IsResolved, Is.True);
            Assert.That(entryB.IsResolved, Is.True);
            Assert.That(entryTimeout.IsResolved, Is.True);
            Assert.That(entryTimeout.Verdict, Is.EqualTo(MimicVerdict.Timeout));

            // Core causality invariant: revealed Prediction & Confidence MUST be identical regardless of input!
            Assert.That(entryA.Prediction, Is.Not.Null);
            Assert.That(entryB.Prediction, Is.EqualTo(entryA.Prediction),
                $"Mimic prediction changed between ForkA ({entryA.Prediction}) and ForkB ({entryB.Prediction}) at window #{win.Index}!");
            Assert.That(entryTimeout.Prediction, Is.EqualTo(entryA.Prediction),
                $"Mimic prediction changed on Timeout ({entryTimeout.Prediction}) vs ForkA ({entryA.Prediction}) at window #{win.Index}!");

            Assert.That(entryB.ConfidencePercent, Is.EqualTo(entryA.ConfidencePercent));
            Assert.That(entryTimeout.ConfidencePercent, Is.EqualTo(entryA.ConfidencePercent));

            // Prediction MUST be one of {ForkA, ForkB}
            JumpDir committed = entryA.Prediction.Value;
            Assert.That(committed == forkA || committed == forkB, Is.True,
                $"Committed prediction {committed} is not one of the fork candidates ({forkA}, {forkB}).");

            // Exactly one of {ForkA, ForkB} is Predicted (Read), and the other is Fooled!
            Assert.That(resA.Predicted, Is.EqualTo(forkA == committed));
            Assert.That(resA.Fooled, Is.EqualTo(forkA != committed));
            Assert.That(resB.Predicted, Is.EqualTo(forkB == committed));
            Assert.That(resB.Fooled, Is.EqualTo(forkB != committed));
            Assert.That(resA.Predicted && resA.Fooled, Is.False);
            Assert.That(resB.Predicted && resB.Fooled, Is.False);
            Assert.That(resA.Predicted != resB.Predicted, Is.True,
                $"At window #{win.Index}, both ForkA and ForkB had the same Predicted={resA.Predicted}!");

            // Branch 4 (when an empty non-mark cell is legal): jumping onto empty cell still reveals same prediction
            for (int i = 0; i < legal.Count; i++)
            {
                if (!legal[i].HasMark)
                {
                    TrackedGameSession branchMiss = SessionTestHelpers.ReplayPrefix(seed, prefix, parameters: p);
                    MoveResult resMiss = branchMiss.TryMove(legal[i].Dir);
                    MimicJournalEntry entryMiss = branchMiss.Journal[journalIdx];

                    Assert.That(resMiss.Landed, Is.True);
                    Assert.That(resMiss.Hit, Is.False);
                    Assert.That(resMiss.Predicted, Is.False);
                    Assert.That(resMiss.Fooled, Is.False);
                    Assert.That(entryMiss.Verdict, Is.EqualTo(MimicVerdict.Missed));
                    Assert.That(entryMiss.Prediction, Is.EqualTo(committed),
                        $"Mimic prediction changed on Miss ({entryMiss.Prediction}) vs committed ({committed}) at window #{win.Index}!");
                    break;
                }
            }
        }

        private static JumpDir PickHabitualMarkMove(IReadOnlyList<LegalMove> legal, int step)
        {
            // Habitual right for first 30 steps, then abrupt left to test both steady & reversal states
            bool preferRight = step < 30;
            LegalMove? best = null;

            for (int i = 0; i < legal.Count; i++)
            {
                if (!legal[i].HasMark) continue;
                if (!best.HasValue)
                {
                    best = legal[i];
                }
                else if (legal[i].Dir.IsRight() == preferRight && best.Value.Dir.IsRight() != preferRight)
                {
                    best = legal[i];
                }
            }

            return best.HasValue ? best.Value.Dir : legal[0].Dir;
        }
    }
}
