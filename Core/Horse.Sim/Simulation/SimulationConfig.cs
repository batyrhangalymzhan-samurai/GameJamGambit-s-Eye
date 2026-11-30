using System.Collections.Generic;

namespace Horse.Sim.Simulation
{
    public sealed class SimulationConfig
    {
        public int SeedStart { get; set; } = 1000;
        public int RunCount { get; set; } = 50;
        public int MaxMovesPerRun { get; set; } = 400;
        public float TickDeltaTime { get; set; } = 0.05f;
        /// <summary>Mean bot reaction time before TryMove in each decision window (ms). Default: 300 ms.</summary>
        public int ReactionMeanMs { get; set; } = 300;
        /// <summary>Symmetric uniform jitter around ReactionMeanMs (±ms). Default: ±100 ms → [200..400] ms.</summary>
        public int ReactionJitterMs { get; set; } = 100;
        public string BotFilter { get; set; } = "all";
        public string OutputReportPath { get; set; } = null;
        public bool CarryProfileAcrossRuns { get; set; } = false;
        public bool IncludeCarryProfileAudit { get; set; } = false;
        public bool IncludeLongevityStudy { get; set; } = false;
        public int LongevityRunCount { get; set; } = 100;
        public int LongevityMaxMoves { get; set; } = 2000;
        public Horse.Core.GameParams CustomParams { get; set; } = null;

        public IEnumerable<int> EnumerateSeeds()
        {
            for (int i = 0; i < RunCount; i++)
            {
                yield return SeedStart + i;
            }
        }
    }
}
