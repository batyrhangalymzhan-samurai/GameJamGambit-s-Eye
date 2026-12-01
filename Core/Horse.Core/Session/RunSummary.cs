using System.Collections.Generic;

namespace Horse.Core
{
    public enum GameOverReason : byte
    {
        None = 0,
        /// <summary>Энергия упала до 0.</summary>
        Exhausted = 1,
        /// <summary>Лента накрыла коня (слишком много пропущенных окон).</summary>
        Swept = 2,
        /// <summary>Забег завершён вызовом Quit().</summary>
        Quit = 3,
        /// <summary>Уровень пройден: конь дошёл до ряда цели (LevelDefinition.GoalRow).</summary>
        LevelComplete = 4,
    }

    public enum PlayStyle : byte
    {
        /// <summary>Мало данных.</summary>
        Rookie = 0,
        Balanced = 1,
        RightHanded = 2,
        LeftHanded = 3,
        /// <summary>Любит длинный прыжок вперёд.</summary>
        Sprinter = 4,
        /// <summary>Любит широкие боковые прыжки.</summary>
        Zigzag = 5,
        /// <summary>Все направления почти поровну.</summary>
        Chaotic = 6,
        /// <summary>Часто обманывает Мимика.</summary>
        Trickster = 7,
        /// <summary>Мимик читает почти каждый выбор.</summary>
        OpenBook = 8,
    }

    /// <summary>Итоги забега для экрана «Досье». Все проценты — целые 0..100.</summary>
    public sealed class RunSummary
    {
        public int Seed { get; internal set; }
        /// <summary>Id уровня; null — бесконечный режим.</summary>
        public string LevelId { get; internal set; }
        public GameOverReason Reason { get; internal set; }
        public long DurationMs { get; internal set; }
        /// <summary>Сколько окон решения было открыто.</summary>
        public int Windows { get; internal set; }
        /// <summary>Пройдено рядов (ряд коня в конце).</summary>
        public int Distance { get; internal set; }
        public int Score { get; internal set; }

        /// <summary>Приземлений на метку (включая «ПРОЧИТАН» и «ОБМАНУЛ»).</summary>
        public int Hits { get; internal set; }
        public int Misses { get; internal set; }
        public int Timeouts { get; internal set; }

        /// <summary>Окон-развилок (ровно 2 достижимые метки), всех фаз.</summary>
        public int Forks { get; internal set; }
        /// <summary>Развилок с Мимиком (прогноз записан в журнал).</summary>
        public int MimicForks { get; internal set; }
        /// <summary>«ПРОЧИТАН».</summary>
        public int ReadCount { get; internal set; }
        /// <summary>«ОБМАНУЛ».</summary>
        public int FooledCount { get; internal set; }
        /// <summary>На развилке с Мимиком прыгнул мимо обеих меток или не успел.</summary>
        public int MimicMissed { get; internal set; }
        /// <summary>% угаданных Мимиком = Read / (Read + Fooled). 0, если выбора не было.</summary>
        public int GuessedPercent { get; internal set; }
        /// <summary>Средняя уверенность Мимика в прогнозах, %.</summary>
        public int AvgConfidencePercent { get; internal set; }

        /// <summary>Сколько раз сделан каждый из 4 прыжков (индекс = (int)JumpDir).</summary>
        public IReadOnlyList<int> MoveCounts { get; internal set; }
        /// <summary>Частоты 4 прыжков, % (индекс = (int)JumpDir).</summary>
        public IReadOnlyList<int> MovePercents { get; internal set; }
        public int RightPercent { get; internal set; }
        public int LongPercent { get; internal set; }

        public int BestFooledStreak { get; internal set; }
        public int CourageCount { get; internal set; }
        /// <summary>«Блефы»: «ОБМАНУЛ», когда Мимик был уверен не меньше BluffConfidencePercent.</summary>
        public int BluffCount { get; internal set; }
        /// <summary>Сколько раз срабатывало правило пощады (Мимик отступал).</summary>
        public int MercyCount { get; internal set; }
        public int FinalEnergy { get; internal set; }
        public int PeakEnergy { get; internal set; }

        public PlayStyle Style { get; internal set; }
        public string StyleTitle => PlayStyles.TitleRu(Style);
        public string StyleDescription => PlayStyles.DescriptionRu(Style);

        public int MovesTotal
        {
            get
            {
                int s = 0;
                if (MoveCounts != null) foreach (int c in MoveCounts) s += c;
                return s;
            }
        }

        public string ToJson(bool pretty = true)
        {
            var w = new JsonWriter(pretty);
            w.BeginObject()
                .Field("seed", Seed);
            if (LevelId != null) w.Field("levelId", LevelId);
            w.Field("reason", Reason.ToString())
                .Field("durationMs", DurationMs)
                .Field("windows", Windows)
                .Field("distance", Distance)
                .Field("score", Score)
                .Field("hits", Hits)
                .Field("misses", Misses)
                .Field("timeouts", Timeouts)
                .Field("forks", Forks)
                .Field("mimicForks", MimicForks)
                .Field("read", ReadCount)
                .Field("fooled", FooledCount)
                .Field("mimicMissed", MimicMissed)
                .Field("guessedPercent", GuessedPercent)
                .Field("avgConfidencePercent", AvgConfidencePercent)
                .Field("moveCounts", MoveCounts)
                .Field("movePercents", MovePercents)
                .Field("rightPercent", RightPercent)
                .Field("longPercent", LongPercent)
                .Field("bestFooledStreak", BestFooledStreak)
                .Field("courageCount", CourageCount)
                .Field("bluffCount", BluffCount)
                .Field("mercyCount", MercyCount)
                .Field("finalEnergy", FinalEnergy)
                .Field("peakEnergy", PeakEnergy)
                .Field("style", Style.ToString())
                .Field("styleTitle", StyleTitle)
                .EndObject();
            return w.ToString();
        }

        public override string ToString()
        {
            return Reason + ": dist " + Distance + ", score " + Score + ", hits " + Hits + "/" + MovesTotal +
                   ", mimic " + ReadCount + " read / " + FooledCount + " fooled (" + GuessedPercent + "% guessed), style " + Style;
        }
    }

    /// <summary>Определение стиля игрока и подписи для «Досье».</summary>
    public static class PlayStyles
    {
        /// <param name="moveCounts">Счётчики 4 прыжков (индекс = (int)JumpDir).</param>
        /// <param name="read">«ПРОЧИТАН» за период.</param>
        /// <param name="fooled">«ОБМАНУЛ» за период.</param>
        /// <param name="p">Пороги стилей.</param>
        public static PlayStyle Classify(IReadOnlyList<int> moveCounts, int read, int fooled, GameParams p)
        {
            int resolved = read + fooled;
            if (resolved >= p.StyleMinMimicForks)
            {
                int fooledPct = Bits.Percent(fooled, resolved);
                if (fooledPct >= p.StyleTricksterPercent) return PlayStyle.Trickster;
                if (100 - fooledPct >= p.StyleOpenBookPercent) return PlayStyle.OpenBook;
            }

            int wl = moveCounts[(int)JumpDir.WideLeft], ll = moveCounts[(int)JumpDir.LongLeft];
            int lr = moveCounts[(int)JumpDir.LongRight], wr = moveCounts[(int)JumpDir.WideRight];
            int total = wl + ll + lr + wr;
            if (total < p.StyleMinMoves) return PlayStyle.Rookie;

            int right = Bits.Percent(lr + wr, total);
            int left = Bits.Percent(wl + ll, total);
            int lng = Bits.Percent(ll + lr, total);
            int wide = Bits.Percent(wl + wr, total);

            PlayStyle best = PlayStyle.Balanced;
            int bestShare = p.StyleDominancePercent - 1;
            if (right > bestShare) { best = PlayStyle.RightHanded; bestShare = right; }
            if (left > bestShare) { best = PlayStyle.LeftHanded; bestShare = left; }
            if (lng > bestShare) { best = PlayStyle.Sprinter; bestShare = lng; }
            if (wide > bestShare) { best = PlayStyle.Zigzag; }
            if (best != PlayStyle.Balanced) return best;

            int maxShare = 0;
            foreach (int c in new[] { wl, ll, lr, wr })
            {
                int s = Bits.Percent(c, total);
                if (s > maxShare) maxShare = s;
            }
            return maxShare <= p.StyleChaosMaxSharePercent ? PlayStyle.Chaotic : PlayStyle.Balanced;
        }

        public static string TitleRu(PlayStyle s)
        {
            switch (s)
            {
                case PlayStyle.Rookie: return "Новичок";
                case PlayStyle.Balanced: return "Универсал";
                case PlayStyle.RightHanded: return "Правша";
                case PlayStyle.LeftHanded: return "Левша";
                case PlayStyle.Sprinter: return "Спринтер";
                case PlayStyle.Zigzag: return "Зигзаг";
                case PlayStyle.Chaotic: return "Хаос";
                case PlayStyle.Trickster: return "Обманщик";
                case PlayStyle.OpenBook: return "Открытая книга";
                default: return s.ToString();
            }
        }

        public static string DescriptionRu(PlayStyle s)
        {
            switch (s)
            {
                case PlayStyle.Rookie: return "Мимику пока не на чем учиться.";
                case PlayStyle.Balanced: return "Явных привычек нет — прыгает по ситуации.";
                case PlayStyle.RightHanded: return "Тянется вправо. Мимик это заметил.";
                case PlayStyle.LeftHanded: return "Уходит влево чаще, чем думает.";
                case PlayStyle.Sprinter: return "Любит длинный прыжок вперёд.";
                case PlayStyle.Zigzag: return "Предпочитает широкие боковые прыжки.";
                case PlayStyle.Chaotic: return "Ходы почти равновероятны — читать трудно.";
                case PlayStyle.Trickster: return "Регулярно обманывает Мимика.";
                case PlayStyle.OpenBook: return "Мимик читает почти каждый выбор.";
                default: return string.Empty;
            }
        }
    }
}
