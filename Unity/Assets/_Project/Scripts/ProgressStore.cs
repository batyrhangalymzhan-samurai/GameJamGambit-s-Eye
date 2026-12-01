using System;
using System.Collections.Generic;
using System.IO;
using Horse.Core;
using UnityEngine;

namespace Horse.Gameplay
{
    /// <summary>
    /// Atomic on-device persistence for Core 0.6.0 PlayerProgress (chapter stars, best scores,
    /// unlocked levels, and endless records) stored separately from PlayerProfile.
    /// </summary>
    internal sealed class ProgressStore
    {
        readonly string path;
        public PlayerProgress Data { get; private set; }

        public ProgressStore(string directory)
        {
            path = Path.Combine(directory, "player-progress.json");
            Data = Load();
        }

        public bool Record(GameSession session)
        {
            if (session == null) return false;
            bool isRecord = Data.Record(session);
            Save();
            return isRecord;
        }

        public int GetCurrentLevelIndex(IReadOnlyList<LevelDefinition> chapter)
        {
            if (chapter == null || chapter.Count == 0) return 0;
            for (int i = 0; i < chapter.Count; i++)
            {
                if (!Data.IsCompleted(chapter[i].Id))
                    return i;
            }
            return chapter.Count - 1;
        }

        public void Save()
        {
            try
            {
                string dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                string tmp = path + ".tmp";
                File.WriteAllText(tmp, Data.ToJson(false));
                if (File.Exists(path)) File.Replace(tmp, path, null);
                else File.Move(tmp, path);
#if DEVELOPMENT_BUILD
                Debug.Log($"RideProgress saved stars={Data.TotalStars} levels={Data.Levels.Count} endlessRuns={Data.EndlessRuns}");
#endif
            }
            catch (Exception error)
            {
                Debug.LogWarning($"Ride progress save failed: {error.Message}");
            }
        }

        PlayerProgress Load()
        {
            try
            {
                if (File.Exists(path))
                {
                    var loaded = PlayerProgress.FromJson(File.ReadAllText(path));
#if DEVELOPMENT_BUILD
                    Debug.Log($"RideProgress loaded stars={loaded.TotalStars} levels={loaded.Levels.Count} endlessRuns={loaded.EndlessRuns}");
#endif
                    return loaded;
                }
            }
            catch (Exception error)
            {
                Debug.LogWarning($"Ride progress load failed, starting fresh: {error.Message}");
            }
            return new PlayerProgress();
        }

        /// <summary>
        /// Demo/capture helper ONLY: temporarily swaps in a preview progress snapshot in memory
        /// without overwriting the player's real save file on disk.
        /// </summary>
        public void UseTemporaryPreview(IReadOnlyList<LevelDefinition> chapter, int completedCount)
        {
            if (chapter == null) return;
            int count = Mathf.Clamp(completedCount, 0, chapter.Count);
            int[] sampleStars = { 3, 3, 2, 3, 2, 3, 1, 2 };
            var sb = new System.Text.StringBuilder();
            sb.Append("{\"version\":1,\"playerId\":\"demo\",\"endless\":{\"runs\":4,\"bestDistance\":96,\"bestScore\":1840,\"bestDurationMs\":68000},\"levels\":[");
            for (int i = 0; i < count; i++)
            {
                if (i > 0) sb.Append(',');
                LevelDefinition lvl = chapter[i];
                int stars = sampleStars[i % sampleStars.Length];
                int score = stars >= 3 ? lvl.StarScores[2] + 95 : stars == 2 ? lvl.StarScores[1] + 45 : Mathf.Max(420, lvl.StarScores[1] - 60);
                sb.Append("{\"id\":\"").Append(lvl.Id)
                  .Append("\",\"completed\":true,\"stars\":").Append(stars)
                  .Append(",\"bestScore\":").Append(score)
                  .Append(",\"bestBluffs\":").Append(lvl.StarBluffs[2])
                  .Append(",\"bestDurationMs\":42000,\"attempts\":1,\"completedOnAttempt\":1}");
            }
            sb.Append("]}");
            Data = PlayerProgress.FromJson(sb.ToString());
        }
    }
}
