using System;
using System.Collections.Generic;
using System.IO;
using Horse.Core;
using UnityEngine;

namespace Horse.Gameplay
{
    internal sealed class RunStatsStore
    {
        [Serializable]
        struct Entry
        {
            public int distanceRows;
            public long durationMs;
            public int guessedPercent;
            public int mimicGuessesResolved;
            public int bluffs;
            public int markMisses;
            public long firstMoveMs; // -1 if the run ended before the first accepted move.
        }

        [Serializable]
        sealed class History
        {
            public List<Entry> runs = new List<Entry>();
        }

        readonly string path;
        readonly List<Entry> pending = new List<Entry>();

        public RunStatsStore(string directory) => path = Path.Combine(directory, "ride-runs.json");

        public bool Record(RunSummary run, IReadOnlyList<InputRecord> inputs)
        {
            pending.Add(new Entry
            {
                distanceRows = run.Distance,
                durationMs = run.DurationMs,
                guessedPercent = run.GuessedPercent,
                mimicGuessesResolved = run.ReadCount + run.FooledCount,
                bluffs = run.BluffCount,
                markMisses = run.Misses,
                firstMoveMs = inputs.Count == 0 ? -1L : inputs[0].ClockMicros / 1000
            });
            return Flush();
        }

        public bool TryExport()
        {
            if (!Flush() || !File.Exists(path)) return false;
            try
            {
#if UNITY_ANDROID && !UNITY_EDITOR
                using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                using var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
                using var exporter = new AndroidJavaClass("game.horse.stats.RideStatsExport");
                exporter.CallStatic("open", activity, path);
#else
                GUIUtility.systemCopyBuffer = File.ReadAllText(path);
#endif
                return true;
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or AndroidJavaException)
            {
                Debug.LogWarning($"Ride statistics export failed: {error.Message}");
                return false;
            }
        }

        bool Flush()
        {
            if (pending.Count == 0) return true;
            try
            {
                bool exists = File.Exists(path);
                var history = exists ? JsonUtility.FromJson<History>(File.ReadAllText(path)) : new History();
                if (history?.runs == null) throw new InvalidDataException("Missing run history.");
                history.runs.AddRange(pending);

                Directory.CreateDirectory(Path.GetDirectoryName(path));
                string temporary = path + ".tmp";
                File.WriteAllText(temporary, JsonUtility.ToJson(history, true));
                if (exists) File.Replace(temporary, path, null);
                else File.Move(temporary, path);
                pending.Clear();
                return true;
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException
                or NotSupportedException)
            {
                Debug.LogWarning($"Ride statistics save failed: {error.Message}");
                return false;
            }
        }
    }
}
