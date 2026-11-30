using Horse.Sim.Bots;
using Horse.Sim.Simulation;
using NUnit.Framework;

namespace Horse.Tests.Tests
{
    /// <summary>
    /// Balance & strategy target tests (v0.3.0+):
    /// - Habitual bots (HabitualRightBot, AlternatingBot): Mimic accuracy in 60–70%.
    /// - RandomBot: Mimic accuracy ~50% (45–55%).
    /// - Deceptive/smart strategies (PhaseBaitBreakBot «прикорм → слом» and
    ///   HumanBlufferBot «человекоподобный обманщик»): live >= 1.5x longer than RandomBot.
    /// </summary>
    [TestFixture]
    public sealed class StrategyBalanceTargetTests
    {
        private const int StudyRuns = 100;
        private const int StudyMaxMoves = 2000;
        private const int StudySeedStart = 2000;

        private static SimulationConfig CreateStudyConfig()
        {
            return new SimulationConfig
            {
                SeedStart = StudySeedStart,
                RunCount = StudyRuns,
                MaxMovesPerRun = StudyMaxMoves,
                TickDeltaTime = 0.05f,
                CarryProfileAcrossRuns = false
            };
        }

        [Test]
        public void HabitualRightBot_MimicAccuracy_IsWithin60To70Percent()
        {
            var report = new SessionRunner().RunBot(new HabitualRightBot(), CreateStudyConfig());
            Assert.That(report.OverallPredictedPct, Is.InRange(60.0, 70.0),
                $"HabitualRightBot Mimic accuracy was {report.OverallPredictedPct:F1}% ({report.TotalMimicRead}/{report.TotalMimicForksResolved}), expected 60–70%.");
        }

        [Test]
        public void AlternatingBot_MimicAccuracy_IsWithin60To70Percent()
        {
            var report = new SessionRunner().RunBot(new AlternatingBot(), CreateStudyConfig());
            Assert.That(report.OverallPredictedPct, Is.InRange(60.0, 70.0),
                $"AlternatingBot Mimic accuracy was {report.OverallPredictedPct:F1}% ({report.TotalMimicRead}/{report.TotalMimicForksResolved}), expected 60–70%.");
        }

        [Test]
        public void RandomBot_MimicAccuracy_IsNear50Percent()
        {
            var report = new SessionRunner().RunBot(new RandomBot(), CreateStudyConfig());
            Assert.That(report.OverallPredictedPct, Is.InRange(45.0, 55.0),
                $"RandomBot Mimic accuracy was {report.OverallPredictedPct:F1}% ({report.TotalMimicRead}/{report.TotalMimicForksResolved}), expected ~50% (45–55%).");
        }

        [Test]
        public void HumanBlufferBot_LivesAtLeast1Point5xLongerThanRandom()
        {
            var runner = new SessionRunner();
            SimulationConfig cfg = CreateStudyConfig();

            BotAggregateReport randomReport = runner.RunBot(new RandomBot(), cfg);
            BotAggregateReport blufferReport = runner.RunBot(new HumanBlufferBot(), cfg);

            double ratio = blufferReport.AvgMoves / randomReport.AvgMoves;
            Assert.That(ratio, Is.GreaterThanOrEqualTo(1.5),
                $"HumanBlufferBot lived {blufferReport.AvgMoves:F1} moves vs RandomBot {randomReport.AvgMoves:F1} moves " +
                $"(ratio {ratio:F2}x, Mimic={blufferReport.OverallPredictedPct:F1}%, Bluffs={blufferReport.TotalBluffs}/{StudyRuns}), expected >= 1.50x.");
        }

        [Test]
        public void PhaseBaitBreakBot_LivesAtLeast1Point5xLongerThanRandom()
        {
            var runner = new SessionRunner();
            SimulationConfig cfg = CreateStudyConfig();

            BotAggregateReport randomReport = runner.RunBot(new RandomBot(), cfg);
            BotAggregateReport baitReport = runner.RunBot(new PhaseBaitBreakBot(), cfg);

            double ratio = baitReport.AvgMoves / randomReport.AvgMoves;
            Assert.That(ratio, Is.GreaterThanOrEqualTo(1.5),
                $"PhaseBaitBreakBot lived {baitReport.AvgMoves:F1} moves vs RandomBot {randomReport.AvgMoves:F1} moves " +
                $"(ratio {ratio:F2}x, Mimic={baitReport.OverallPredictedPct:F1}%, Bluffs={baitReport.TotalBluffs}/{StudyRuns}), expected >= 1.50x.");
        }
    }
}
