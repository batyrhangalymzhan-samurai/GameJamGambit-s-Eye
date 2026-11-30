using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Horse.Sim.Bots;
using Horse.Sim.Reporting;
using Horse.Sim.Simulation;

namespace Horse.Sim
{
    public static class Program
    {
        public static int Main(string[] args)
        {
            SimulationConfig config = ParseArgs(args);

            IHorseBot[] allBots =
            {
                new HabitualRightBot(),
                new AlternatingBot(),
                new RandomBot(),
                new BaitAndSwitchBot(),
                new PhaseBaitBreakBot(),
                new HumanBlufferBot()
            };

            var selectedBots = new List<IHorseBot>();
            for (int i = 0; i < allBots.Length; i++)
            {
                if (string.Equals(config.BotFilter, "all", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(allBots[i].Id, config.BotFilter, StringComparison.OrdinalIgnoreCase))
                {
                    selectedBots.Add(allBots[i]);
                }
            }

            if (selectedBots.Count == 0)
            {
                Console.Error.WriteLine($"Unknown --bot filter '{config.BotFilter}'. Use: all | habitual_right | alternating | random | bait_and_switch | phase_bait_break | human_bluffer");
                return 2;
            }

            var runner = new SessionRunner();
            var reports = new List<BotAggregateReport>(selectedBots.Count);

            for (int i = 0; i < selectedBots.Count; i++)
            {
                IHorseBot bot = selectedBots[i];
                Console.WriteLine($"Running [{bot.DisplayName}] ({config.RunCount} runs, seeds {config.SeedStart}..{config.SeedStart + config.RunCount - 1})...");
                reports.Add(runner.RunBot(bot, config));
            }

            string markdown = MarkdownReportBuilder.BuildMarkdownReport(reports, config);

            if (config.IncludeCarryProfileAudit && !config.CarryProfileAcrossRuns)
            {
                var carryCfg = new SimulationConfig
                {
                    SeedStart = config.SeedStart,
                    RunCount = config.RunCount,
                    MaxMovesPerRun = config.MaxMovesPerRun,
                    TickDeltaTime = config.TickDeltaTime,
                    ReactionMeanMs = config.ReactionMeanMs,
                    ReactionJitterMs = config.ReactionJitterMs,
                    BotFilter = config.BotFilter,
                    CarryProfileAcrossRuns = true
                };

                var carryReports = new List<BotAggregateReport>(selectedBots.Count);
                for (int i = 0; i < selectedBots.Count; i++)
                {
                    IHorseBot bot = selectedBots[i];
                    Console.WriteLine($"Running carry-profile audit [{bot.DisplayName}] ({carryCfg.RunCount} sequential runs)...");
                    carryReports.Add(runner.RunBot(bot, carryCfg));
                }

                markdown += Environment.NewLine
                    + "---" + Environment.NewLine
                    + Environment.NewLine
                    + MarkdownReportBuilder.BuildCarryProfileAuditSection(carryReports, carryCfg);
            }

            if (config.IncludeLongevityStudy)
            {
                var longCfg = new SimulationConfig
                {
                    SeedStart = 2000,
                    RunCount = config.LongevityRunCount,
                    MaxMovesPerRun = config.LongevityMaxMoves,
                    TickDeltaTime = config.TickDeltaTime,
                    ReactionMeanMs = config.ReactionMeanMs,
                    ReactionJitterMs = config.ReactionJitterMs,
                    CarryProfileAcrossRuns = false
                };

                IHorseBot[] studyBots =
                {
                    new HabitualRightBot(),
                    new AlternatingBot(),
                    new RandomBot(),
                    new BaitAndSwitchBot(),
                    new PhaseBaitBreakBot(),
                    new HumanBlufferBot(),
                    new SelfAwareAntiHabitBot()
                };

                var longReports = new List<BotAggregateReport>(studyBots.Length);
                for (int i = 0; i < studyBots.Length; i++)
                {
                    Console.WriteLine($"Running LongevityStudy [{studyBots[i].DisplayName}] ({longCfg.RunCount} runs, cap={longCfg.MaxMovesPerRun}, reaction={longCfg.ReactionMeanMs}±{longCfg.ReactionJitterMs}ms)...");
                    longReports.Add(runner.RunBot(studyBots[i], longCfg));
                }

                markdown += Environment.NewLine
                    + "---" + Environment.NewLine
                    + Environment.NewLine
                    + MarkdownReportBuilder.BuildLongevityStudySection(longReports, longCfg);

                // Reaction-time comparison on v0.4.0: instant bot (0 ms) vs human-like reaction (default 300 ± 100 ms)
                var instantCfg = new SimulationConfig
                {
                    SeedStart = longCfg.SeedStart,
                    RunCount = longCfg.RunCount,
                    MaxMovesPerRun = longCfg.MaxMovesPerRun,
                    TickDeltaTime = longCfg.TickDeltaTime,
                    ReactionMeanMs = 0,
                    ReactionJitterMs = 0,
                    CarryProfileAcrossRuns = false
                };

                var instantReports = new List<BotAggregateReport>(studyBots.Length);
                for (int i = 0; i < studyBots.Length; i++)
                {
                    Console.WriteLine($"Running v0.4.0 instant-reaction baseline (0ms) [{studyBots[i].DisplayName}] ({instantCfg.RunCount} runs)...");
                    instantReports.Add(runner.RunBot(studyBots[i], instantCfg));
                }

                markdown += Environment.NewLine
                    + "---" + Environment.NewLine
                    + Environment.NewLine
                    + MarkdownReportBuilder.BuildReactionComparisonSection(instantReports, longReports, longCfg);
            }

            Console.WriteLine();
            Console.WriteLine(markdown);

            if (!string.IsNullOrWhiteSpace(config.OutputReportPath))
            {
                string dir = Path.GetDirectoryName(config.OutputReportPath);
                if (!string.IsNullOrEmpty(dir))
                {
                    Directory.CreateDirectory(dir);
                }

                File.WriteAllText(config.OutputReportPath, markdown);
                Console.WriteLine($"Report written to: {config.OutputReportPath}");
            }

            return 0;
        }

        private static SimulationConfig ParseArgs(string[] args)
        {
            var cfg = new SimulationConfig();
            if (args == null) return cfg;

            for (int i = 0; i < args.Length; i++)
            {
                string arg = args[i];
                if (arg == "--seeds" && i + 1 < args.Length && int.TryParse(args[++i], out int runs))
                {
                    cfg.RunCount = Math.Max(1, runs);
                }
                else if (arg == "--seed-start" && i + 1 < args.Length && int.TryParse(args[++i], out int seedStart))
                {
                    cfg.SeedStart = seedStart;
                }
                else if (arg == "--max-moves" && i + 1 < args.Length && int.TryParse(args[++i], out int maxMoves))
                {
                    cfg.MaxMovesPerRun = Math.Max(1, maxMoves);
                }
                else if (arg == "--dt" && i + 1 < args.Length
                    && float.TryParse(args[++i], NumberStyles.Float, CultureInfo.InvariantCulture, out float dt))
                {
                    cfg.TickDeltaTime = dt > 0f ? dt : 0.05f;
                }
                else if (arg == "--bot" && i + 1 < args.Length)
                {
                    cfg.BotFilter = args[++i];
                }
                else if (arg == "--out" && i + 1 < args.Length)
                {
                    cfg.OutputReportPath = args[++i];
                }
                else if (arg == "--carry-profile")
                {
                    cfg.CarryProfileAcrossRuns = true;
                }
                else if (arg == "--with-profile-audit")
                {
                    cfg.IncludeCarryProfileAudit = true;
                }
                else if (arg == "--longevity")
                {
                    cfg.IncludeLongevityStudy = true;
                }
                else if (arg == "--longevity-runs" && i + 1 < args.Length && int.TryParse(args[++i], out int lRuns))
                {
                    cfg.LongevityRunCount = Math.Max(1, lRuns);
                }
                else if (arg == "--longevity-cap" && i + 1 < args.Length && int.TryParse(args[++i], out int lCap))
                {
                    cfg.LongevityMaxMoves = Math.Max(1, lCap);
                }
                else if (arg == "--reaction-ms" && i + 1 < args.Length && int.TryParse(args[++i], out int rMs))
                {
                    cfg.ReactionMeanMs = Math.Max(0, rMs);
                }
                else if (arg == "--reaction-jitter" && i + 1 < args.Length && int.TryParse(args[++i], out int rJit))
                {
                    cfg.ReactionJitterMs = Math.Max(0, rJit);
                }
            }

            return cfg;
        }
    }
}
