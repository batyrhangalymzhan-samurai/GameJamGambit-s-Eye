using System.Collections.Generic;

namespace Horse.Sim.Simulation
{
    public sealed class SimulationConfig
    {
        public int SeedStart { get; set; } = 1000;
        public int RunCount { get; set; } = 50;
        public int MaxMovesPerRun { get; set; } = 400;
        public float TickDeltaTime { get; set; } = 0.05f;
        public string BotFilter { get; set; } = "all";
        public string OutputReportPath { get; set; } = null;
        public bool CarryProfileAcrossRuns { get; set; } = false;
        public bool IncludeCarryProfileAudit { get; set; } = false;

        public IEnumerable<int> EnumerateSeeds()
        {
            for (int i = 0; i < RunCount; i++)
            {
                yield return SeedStart + i;
            }
        }
    }
}
