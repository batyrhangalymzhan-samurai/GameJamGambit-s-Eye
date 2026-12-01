namespace Horse.Core
{
    /// <summary>Итог попытки уровня (GameSession.LevelResult; при прохождении — ещё и OnLevelComplete).</summary>
    public sealed class LevelResult
    {
        public string LevelId { get; internal set; }
        /// <summary>Конь дошёл до ряда цели.</summary>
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
                .Field("goalRow", GoalRow)
                .Field("reason", Reason.ToString())
                .EndObject().ToString();
        }

        public override string ToString() => LevelId + (Completed ? " ★" + Stars : " не пройден (" + Reason + ")") + ", очки " + Score + ", " + DurationMs / 1000 + " с";
    }
}
