using System.Collections.Generic;
using Horse.Core;
using Horse.Sim.Bots;
using Horse.Sim.CoreApi;
using Horse.Sim.Reporting;
using Horse.Sim.Simulation;
using NUnit.Framework;

namespace Horse.Tests.Tests
{
    [TestFixture]
    public sealed class ReachabilityAndSimSelfTests
    {
        [Test]
        public void KnightGeometry_AllowedMovesAreExactlyFourForwardKnightVectors()
        {
            Assert.That(KnightGeometry.ColumnCount, Is.EqualTo(5));
            Assert.That(KnightGeometry.AllowedDeltas.Length, Is.EqualTo(4));

            Assert.That(KnightGeometry.IsAllowedDelta(-2, 1), Is.True);
            Assert.That(KnightGeometry.IsAllowedDelta(-1, 2), Is.True);
            Assert.That(KnightGeometry.IsAllowedDelta(1, 2), Is.True);
            Assert.That(KnightGeometry.IsAllowedDelta(2, 1), Is.True);

            Assert.That(KnightGeometry.IsAllowedDelta(-2, -1), Is.False);
            Assert.That(KnightGeometry.IsAllowedDelta(0, 1), Is.False);
            Assert.That(KnightGeometry.IsAllowedDelta(1, 1), Is.False);
            Assert.That(KnightGeometry.IsAllowedDelta(0, 0), Is.False);
        }

        [Test]
        public void ReachabilitySolver_MatchesExactGraphTheoryOnFiveColumnBoard()
        {
            Assert.That(KnightReachabilitySolver.GetMinMoves(0, 0, 2, 1), Is.EqualTo(1));
            Assert.That(KnightReachabilitySolver.GetMinMoves(0, 0, 1, 1), Is.EqualTo(-1));
            Assert.That(KnightReachabilitySolver.GetMinMoves(3, 0, 3, 3), Is.EqualTo(-1));
            Assert.That(KnightReachabilitySolver.GetMinMoves(3, 0, 4, 3), Is.EqualTo(2));
            Assert.That(KnightReachabilitySolver.GetMinMoves(0, 0, 4, 4), Is.EqualTo(4));

            const int allFiveColsMask = 0b11111;
            for (int dr = 4; dr <= 8; dr++)
            {
                for (int startCol = 0; startCol < 5; startCol++)
                {
                    Assert.That(KnightReachabilitySolver.GetReachableColumnMask(startCol, dr),
                        Is.EqualTo(allFiveColsMask));
                }
            }
        }

        [Test]
        public void AllFourBots_RunCleanlyAgainstHorseCoreWithZeroAnomalies()
        {
            IHorseBot[] bots =
            {
                new HabitualRightBot(),
                new AlternatingBot(),
                new RandomBot(),
                new BaitAndSwitchBot()
            };

            var runner = new SessionRunner();
            var cfg = new SimulationConfig
            {
                SeedStart = 100,
                RunCount = 5,
                MaxMovesPerRun = 150,
                TickDeltaTime = 0.05f
            };

            var reports = new List<BotAggregateReport>();
            for (int i = 0; i < bots.Length; i++)
            {
                BotAggregateReport report = runner.RunBot(bots[i], cfg);
                reports.Add(report);

                Assert.That(report.TotalLandedMoves, Is.GreaterThan(0),
                    $"Bot {bots[i].Id} landed 0 moves.");
                Assert.That(report.TotalMimicForksResolved, Is.GreaterThan(0),
                    $"Bot {bots[i].Id} never reached a Mimic fork.");
                Assert.That(report.AllAnomalies.Count, Is.EqualTo(0),
                    $"Bot {bots[i].Id} hit Core anomalies: {string.Join("; ", report.AllAnomalies)}");
            }

            string md = MarkdownReportBuilder.BuildMarkdownReport(reports, cfg);
            Assert.That(md, Does.Contain("Привычный правша"));
            Assert.That(md, Does.Contain("Чередующий"));
            Assert.That(md, Does.Contain("Случайный"));
            Assert.That(md, Does.Contain("Прикармливающий"));
        }

        [Test]
        public void StreakStats_ComputesMaxAverageAndThreePlusAccurately()
        {
            bool[] seq = { true, true, false, true, true, true, true, false, true };
            StreakStats stats = StreakStats.Compute(seq);

            Assert.That(stats.MaxStreak, Is.EqualTo(4));
            Assert.That(stats.StreakCount, Is.EqualTo(3));
            Assert.That(stats.StreaksOfThreeOrMore, Is.EqualTo(1));
            Assert.That(stats.AverageStreak, Is.EqualTo(7.0 / 3.0).Within(1e-6));
        }
    }
}
