using System;
using System.Collections.Generic;

namespace Horse.Core
{
    /// <summary>Прогресс одного уровня.</summary>
    public sealed class LevelProgress
    {
        public string LevelId = string.Empty;
        public bool Completed;
        /// <summary>Лучший результат по звёздам, 0..3.</summary>
        public int Stars;
        public int BestScore;
        public int BestBluffs;
        /// <summary>Самое быстрое прохождение, мс (0 — ещё не пройден).</summary>
        public long BestDurationMs;
        /// <summary>Сколько попыток сыграно (включая неудачные).</summary>
        public int Attempts;
        /// <summary>С какой попытки уровень впервые пройден (0 — ещё не пройден).</summary>
        public int CompletedOnAttempt;

        public LevelProgress Clone() => (LevelProgress)MemberwiseClone();
    }

    /// <summary>
    /// Прогресс игрока: пройденные уровни, звёзды, рекорды бесконечного режима. Хранится отдельно от
    /// PlayerProfile (там — знание Мимика о привычках). Сессия прогресс не меняет; запись — явно после забега:
    /// <code>session.OnGameOver += _ => { progress.Record(session); Save(progress.ToJson()); };</code>
    /// </summary>
    public sealed class PlayerProgress
    {
        public const int CurrentVersion = 1;

        public int Version = CurrentVersion;
        public string PlayerId = string.Empty;

        // бесконечный режим
        public int EndlessRuns;
        public int EndlessBestDistance;
        public int EndlessBestScore;
        public long EndlessBestDurationMs;

        // упорядочены по LevelId (ordinal) — JSON детерминирован
        private readonly List<LevelProgress> _levels = new List<LevelProgress>();

        public IReadOnlyList<LevelProgress> Levels => _levels;

        /// <summary>Прогресс уровня или null, если в него ещё не играли.</summary>
        public LevelProgress Get(string levelId)
        {
            int i = IndexOf(levelId);
            return i >= 0 ? _levels[i] : null;
        }

        public bool IsCompleted(string levelId) => Get(levelId)?.Completed == true;
        public int StarsOf(string levelId) => Get(levelId)?.Stars ?? 0;

        public int TotalStars
        {
            get
            {
                int sum = 0;
                foreach (LevelProgress l in _levels) sum += l.Stars;
                return sum;
            }
        }

        /// <summary>Уровень главы открыт: первый — всегда, остальные — после прохождения предыдущего.</summary>
        public bool IsUnlocked(IReadOnlyList<LevelDefinition> chapter, int index)
        {
            if (chapter == null || index < 0 || index >= chapter.Count) return false;
            return index == 0 || IsCompleted(chapter[index - 1].Id);
        }

        /// <summary>
        /// Учесть законченный забег: уровень (по session.LevelResult) или бесконечный режим (по Summary).
        /// Возвращает true, если побит рекорд (звёзды/очки уровня или дистанция/очки бесконечного режима).
        /// Повторный вызов для той же сессии бросает исключение.
        /// </summary>
        public bool Record(GameSession session)
        {
            if (session == null) throw new ArgumentNullException(nameof(session));
            if (session.State != SessionState.GameOver || session.Summary == null)
                throw new InvalidOperationException("Забег ещё не закончен");
            if (session.ProgressRecorded) throw new InvalidOperationException("Этот забег уже записан в прогресс");
            session.ProgressRecorded = true;
            return session.IsLevel ? RecordLevel(session.LevelResult) : RecordEndless(session.Summary);
        }

        public bool RecordLevel(LevelResult r)
        {
            if (r == null) throw new ArgumentNullException(nameof(r));
            int i = IndexOf(r.LevelId);
            LevelProgress l;
            if (i >= 0) l = _levels[i];
            else
            {
                l = new LevelProgress { LevelId = r.LevelId ?? string.Empty };
                _levels.Insert(~i, l);
            }
            l.Attempts++;
            if (!r.Completed) return false;
            bool record = !l.Completed || r.Stars > l.Stars || r.Score > l.BestScore;
            if (!l.Completed) l.CompletedOnAttempt = l.Attempts;
            l.Completed = true;
            l.Stars = Math.Max(l.Stars, r.Stars);
            l.BestScore = Math.Max(l.BestScore, r.Score);
            l.BestBluffs = Math.Max(l.BestBluffs, r.BluffCount);
            l.BestDurationMs = l.BestDurationMs == 0 ? r.DurationMs : Math.Min(l.BestDurationMs, r.DurationMs);
            return record;
        }

        public bool RecordEndless(RunSummary s)
        {
            if (s == null) throw new ArgumentNullException(nameof(s));
            EndlessRuns++;
            bool record = s.Distance > EndlessBestDistance || s.Score > EndlessBestScore;
            EndlessBestDistance = Math.Max(EndlessBestDistance, s.Distance);
            EndlessBestScore = Math.Max(EndlessBestScore, s.Score);
            EndlessBestDurationMs = Math.Max(EndlessBestDurationMs, s.DurationMs);
            return record;
        }

        /// <summary>Бинарный поиск по LevelId; не найден — ~(место вставки).</summary>
        private int IndexOf(string levelId)
        {
            levelId = levelId ?? string.Empty;
            int lo = 0, hi = _levels.Count - 1;
            while (lo <= hi)
            {
                int mid = (lo + hi) >> 1;
                int c = string.CompareOrdinal(_levels[mid].LevelId, levelId);
                if (c == 0) return mid;
                if (c < 0) lo = mid + 1; else hi = mid - 1;
            }
            return ~lo;
        }

        public PlayerProgress Clone() => FromJson(ToJson(false));

        // ------------------------------------------------------------------ JSON

        public string ToJson(bool pretty = true)
        {
            var w = new JsonWriter(pretty);
            w.BeginObject()
                .Field("version", Version)
                .Field("playerId", PlayerId ?? string.Empty)
                .Name("endless").BeginObject()
                    .Field("runs", EndlessRuns)
                    .Field("bestDistance", EndlessBestDistance)
                    .Field("bestScore", EndlessBestScore)
                    .Field("bestDurationMs", EndlessBestDurationMs)
                .EndObject()
                .Name("levels").BeginArray();
            foreach (LevelProgress l in _levels)
            {
                w.BeginObject()
                    .Field("id", l.LevelId)
                    .Field("completed", l.Completed)
                    .Field("stars", l.Stars)
                    .Field("bestScore", l.BestScore)
                    .Field("bestBluffs", l.BestBluffs)
                    .Field("bestDurationMs", l.BestDurationMs)
                    .Field("attempts", l.Attempts)
                    .Field("completedOnAttempt", l.CompletedOnAttempt)
                    .EndObject();
            }
            w.EndArray().EndObject();
            return w.ToString();
        }

        /// <summary>Разбор прогресса. Неизвестные поля игнорируются, отсутствующие — по умолчанию.</summary>
        public static PlayerProgress FromJson(string json)
        {
            if (!(JsonReader.Parse(json) is Dictionary<string, object> root))
                throw new FormatException("Прогресс: ожидался JSON-объект");
            int version = JsonReader.Int(root, "version", 0);
            if (version > CurrentVersion) throw new FormatException("Прогресс версии " + version + " новее поддерживаемой " + CurrentVersion);
            var p = new PlayerProgress { PlayerId = JsonReader.Str(root, "playerId") };
            Dictionary<string, object> e = JsonReader.Obj(root, "endless");
            p.EndlessRuns = JsonReader.Int(e, "runs");
            p.EndlessBestDistance = JsonReader.Int(e, "bestDistance");
            p.EndlessBestScore = JsonReader.Int(e, "bestScore");
            p.EndlessBestDurationMs = JsonReader.Long(e, "bestDurationMs");
            List<object> levels = JsonReader.Arr(root, "levels");
            if (levels != null)
            {
                foreach (object item in levels)
                {
                    if (!(item is Dictionary<string, object> o)) continue;
                    var l = new LevelProgress
                    {
                        LevelId = JsonReader.Str(o, "id"),
                        Completed = JsonReader.Bool(o, "completed"),
                        Stars = Math.Max(0, Math.Min(LevelDefinition.StarCount, JsonReader.Int(o, "stars"))),
                        BestScore = JsonReader.Int(o, "bestScore"),
                        BestBluffs = JsonReader.Int(o, "bestBluffs"),
                        BestDurationMs = JsonReader.Long(o, "bestDurationMs"),
                        Attempts = JsonReader.Int(o, "attempts"),
                        CompletedOnAttempt = JsonReader.Int(o, "completedOnAttempt"),
                    };
                    int i = p.IndexOf(l.LevelId);
                    if (i >= 0) p._levels[i] = l; else p._levels.Insert(~i, l);
                }
            }
            return p;
        }
    }
}
