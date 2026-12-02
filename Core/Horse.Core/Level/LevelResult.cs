namespace Horse.Core
{
    /// <summary>Итог попытки уровня (GameSession.LevelResult; при прохождении — ещё и OnLevelComplete).</summary>
    public sealed class LevelResult
    {
        public string LevelId { get; internal set; }
        /// <summary>Цель уровня выполнена.</summary>
        public bool Completed { get; internal set; }
        /// <summary>0..3; 0 — не пройден.</summary>
        public int Stars { get; internal set; }
        public int Score { get; internal set; }
        public int BluffCount { get; internal set; }
        /// <summary>% угаданных Мимиком = Read / (Read + Fooled); 0, если развилок с выбором не было.</summary>
        public int GuessedPercent { get; internal set; }
        public long DurationMs { get; internal set; }
        /// <summary>Ряд коня в конце попытки.</summary>
        public int Distance { get; internal set; }
        /// <summary>Сколько меток собрал конь за попытку.</summary>
        public int Hits { get; internal set; }
        /// <summary>Тип цели уровня (ReachRow или CollectMarks).</summary>
        public LevelGoalType GoalType { get; internal set; }
        /// <summary>Прогресс цели в конце попытки (Distance при ReachRow, Hits при CollectMarks).</summary>
        public int GoalProgress { get; internal set; }
        /// <summary>Целевое значение уровня (GoalRow при ReachRow, GoalMarks при CollectMarks).</summary>
        public int GoalTarget { get; internal set; }
        /// <summary>Ряд цели для ReachRow (0 для CollectMarks).</summary>
        public int GoalRow { get; internal set; }
        /// <summary>Почему попытка закончилась (LevelComplete — пройден).</summary>
        public GameOverReason Reason { get; internal set; }

        public string ToJson(bool pretty = true)
        {
            return new JsonWriter(pretty).BeginObject()
                .Field("levelId", LevelId ?? string.Empty)
                .Field("completed", Completed)
                .Field("stars", Stars)
                .Field("score", Score)
                .Field("bluffCount", BluffCount)
                .Field("guessedPercent", GuessedPercent)
                .Field("durationMs", DurationMs)
                .Field("distance", Distance)
                .Field("hits", Hits)
                .Field("goalType", GoalType.ToString())
                .Field("goalProgress", GoalProgress)
                .Field("goalTarget", GoalTarget)
                .Field("goalRow", GoalRow)
                .Field("reason", Reason.ToString())
                .EndObject().ToString();
        }

        public override string ToString() => LevelId + (Completed ? " ★" + Stars : " не пройден (" + Reason + ")") + ", " + GoalProgress + "/" + GoalTarget + ", очки " + Score + ", " + DurationMs / 1000 + " с";
    }
}
