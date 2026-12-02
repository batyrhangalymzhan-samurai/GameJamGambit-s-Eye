using System;
using System.Collections.Generic;

namespace Horse.Core
{
    /// <summary>Тип цели уровня.</summary>
    public enum LevelGoalType : byte
    {
        /// <summary>Дойти до ряда ≥ GoalRow.</summary>
        ReachRow = 0,
        /// <summary>Попасть на ≥ GoalMarks меток.</summary>
        CollectMarks = 1,
    }

    /// <summary>Режим Мимика на уровне.</summary>
    public enum MimicMode : byte
    {
        /// <summary>Фазы Мимика нет: лента без развилок с прогнозом.</summary>
        Off = 0,
        /// <summary>Мимик есть, все прогнозы открыты до хода (без бонуса блефа).</summary>
        Open = 1,
        /// <summary>Обычный запечатанный прогноз (обучающие развилки профиля — как в бесконечном режиме).</summary>
        Sealed = 2,
    }

    /// <summary>Какие механики включены на уровне.</summary>
    public sealed class LevelMechanics
    {
        /// <summary>Энергия: false — энергия не меняется и не кончается (только ход и метки).</summary>
        public bool Energy = true;
        public MimicMode Mimic = MimicMode.Sealed;
        /// <summary>«Око и Блеф»: уверенность Мимика видна до хода и «ОБМАНУЛ» при высокой уверенности — блеф.</summary>
        public bool EyeAndBluff = true;
        public bool Courage = true;

        public LevelMechanics Clone() => (LevelMechanics)MemberwiseClone();
    }

    /// <summary>Темп уровня. null — значение из базовых GameParams.</summary>
    public sealed class LevelTempo
    {
        /// <summary>Максимум на решение в первом цикле волн, мс (GameParams.BaseWindowMs).</summary>
        public int? BaseWindowMs;
        /// <summary>Нижняя граница окна, мс (GameParams.MinWindowMs).</summary>
        public int? MinWindowMs;
        /// <summary>На сколько мс окно короче с каждым циклом (GameParams.WindowStepMsPerCycle).</summary>
        public int? WindowStepMsPerCycle;

        public LevelTempo Clone() => (LevelTempo)MemberwiseClone();
    }

    /// <summary>
    /// Сила директора волн: длины фаз в блоках. null — значение из базовых GameParams.
    /// Длинная фаза Мимика и короткая разминка — сильный директор.
    /// </summary>
    public sealed class LevelDirector
    {
        /// <summary>Разминка — спокойная фаза первого цикла (GameParams.IntroCalmBlocks).</summary>
        public int? IntroCalmBlocks;
        public int? CalmBlocksMin;
        public int? CalmBlocksMax;
        /// <summary>Длина фазы Мимика в первом цикле (GameParams.MimicBlocksStart). При MimicMode.Off не используется.</summary>
        public int? MimicBlocks;
        /// <summary>Максимальная длина фазы Мимика (GameParams.MimicBlocksMax).</summary>
        public int? MimicBlocksMax;
        /// <summary>Фаза Мимика удлиняется на блок каждые N циклов (GameParams.MimicGrowEveryCycles).</summary>
        public int? MimicGrowEveryCycles;
        public int? BreatherBlocks;

        public LevelDirector Clone() => (LevelDirector)MemberwiseClone();
    }

    /// <summary>
    /// Уровень: лента (seed, ширина, директор, темп), цель (дойти до ряда <see cref="GoalRow"/> или собрать
    /// <see cref="GoalMarks"/> меток), стартовая энергия, включённые механики и пороги звёзд. Чистые данные:
    /// сессия переводит их в GameParams (<see cref="ApplyTo"/>) и следит за целью. Сериализуется в JSON без внешних библиотек.
    /// </summary>
    public sealed class LevelDefinition
    {
        public const int StarCount = 3;

        /// <summary>Уникальный id уровня, например "1-07". Ключ прогресса игрока.</summary>
        public string Id = string.Empty;
        public string Title = string.Empty;
        /// <summary>Seed ленты уровня: у всех игроков и во всех попытках лента одна. Используйте его в GameSession.</summary>
        public int Seed;
        /// <summary>Ширина ленты, 3..8.</summary>
        public int Columns = GameParams.DefaultColumns;
        /// <summary>Тип цели: ReachRow (дойти до ряда GoalRow) или CollectMarks (собрать GoalMarks меток).</summary>
        public LevelGoalType GoalType = LevelGoalType.ReachRow;
        /// <summary>Цель для ReachRow: конь приземлился на ряд ≥ GoalRow — уровень пройден.</summary>
        public int GoalRow = 60;
        /// <summary>Цель для CollectMarks: конь попал на ≥ GoalMarks меток — уровень пройден.</summary>
        public int GoalMarks = 10;
        /// <summary>Целевое значение текущей цели (GoalRow при ReachRow, GoalMarks при CollectMarks).</summary>
        public int GoalTarget => GoalType == LevelGoalType.CollectMarks ? GoalMarks : GoalRow;
        /// <summary>Стартовая энергия; null — из базовых GameParams.</summary>
        public int? StartEnergy;
        public LevelMechanics Mechanics = new LevelMechanics();
        public LevelTempo Tempo = new LevelTempo();
        public LevelDirector Director = new LevelDirector();
        /// <summary>
        /// Звезда k (1..3) — уровень пройден, очки ≥ StarScores[k−1] и блефов ≥ StarBluffs[k−1].
        /// Звёзды идут по порядку: третья не даётся без второй.
        /// </summary>
        public int[] StarScores = { 0, 0, 0 };
        public int[] StarBluffs = { 0, 0, 0 };

        public LevelDefinition Clone()
        {
            var c = (LevelDefinition)MemberwiseClone();
            c.Mechanics = Mechanics.Clone();
            c.Tempo = Tempo.Clone();
            c.Director = Director.Clone();
            c.StarScores = (int[])StarScores.Clone();
            c.StarBluffs = (int[])StarBluffs.Clone();
            return c;
        }

        /// <summary>Сессия этого уровня на его ленте (Seed). Профиль и runsPlayed — как у обычной сессии.</summary>
        public GameSession CreateSession(PlayerProfile profile = null, GameParams baseParams = null, int? runsPlayed = null)
            => new GameSession(Seed, profile, baseParams, runsPlayed, this);

        /// <summary>Сколько звёзд за итог (0, если уровень не пройден).</summary>
        public int CountStars(bool completed, int score, int bluffs)
        {
            if (!completed) return 0;
            int stars = 0;
            for (int k = 0; k < StarCount; k++)
            {
                if (score < StarScores[k] || bluffs < StarBluffs[k]) break;
                stars++;
            }
            return stars;
        }

        /// <summary>
        /// Параметры забега этого уровня поверх <paramref name="baseParams"/> (копия; null — по умолчанию):
        /// ширина, стартовая энергия, темп, директор и выключатели механик.
        /// Энергия выключена → все приходы и расходы энергии 0. Мимик Off → фазы Мимика нет.
        /// Око и Блеф выключены → уверенность скрыта до хода, блефа нет. Кураж выключен → не включается.
        /// </summary>
        public GameParams ApplyTo(GameParams baseParams = null)
        {
            Validate();
            GameParams p = (baseParams ?? GameParams.CreateDefault()).Clone();
            p.Columns = Columns;
            if (StartEnergy.HasValue) p.StartEnergy = StartEnergy.Value;

            if (Tempo.BaseWindowMs.HasValue) p.BaseWindowMs = Tempo.BaseWindowMs.Value;
            if (Tempo.MinWindowMs.HasValue) p.MinWindowMs = Tempo.MinWindowMs.Value;
            if (Tempo.WindowStepMsPerCycle.HasValue) p.WindowStepMsPerCycle = Tempo.WindowStepMsPerCycle.Value;

            if (Director.IntroCalmBlocks.HasValue) p.IntroCalmBlocks = Director.IntroCalmBlocks.Value;
            if (Director.CalmBlocksMin.HasValue) p.CalmBlocksMin = Director.CalmBlocksMin.Value;
            if (Director.CalmBlocksMax.HasValue) p.CalmBlocksMax = Director.CalmBlocksMax.Value;
            if (Director.MimicBlocks.HasValue) p.MimicBlocksStart = Director.MimicBlocks.Value;
            if (Director.MimicBlocksMax.HasValue) p.MimicBlocksMax = Director.MimicBlocksMax.Value;
            if (Director.MimicGrowEveryCycles.HasValue) p.MimicGrowEveryCycles = Director.MimicGrowEveryCycles.Value;
            if (Director.BreatherBlocks.HasValue) p.BreatherBlocks = Director.BreatherBlocks.Value;
            if (p.MimicBlocksMax < p.MimicBlocksStart) p.MimicBlocksMax = p.MimicBlocksStart;

            if (!Mechanics.Energy)
            {
                p.HitGain = 0; p.MissPenalty = 0; p.WindowCost = 0; p.WindowCostIncrease = 0;
                p.TimeoutPenalty = 0; p.ReadPenalty = 0; p.BluffBonusEnergy = 0;
                p.FooledGains = new int[p.FooledGains.Length];
                p.MissTapeSurge = true;
            }
            switch (Mechanics.Mimic)
            {
                case MimicMode.Off:
                    p.MimicBlocksStart = 0;
                    p.MimicBlocksMax = 0;
                    break;
                case MimicMode.Open:
                    p.MimicOpenPredictions = true;
                    break;
            }
            if (!Mechanics.EyeAndBluff)
            {
                p.ShowMimicConfidence = false;
                p.BluffConfidencePercent = 101;   // 101 — блеф выключен
            }
            p.CourageEnabled = Mechanics.Courage;
            p.Validate();
            return p;
        }

        /// <summary>Бросает ArgumentException, если уровень некорректен.</summary>
        public void Validate()
        {
            Require(!string.IsNullOrEmpty(Id), "пустой Id");
            Require(Columns >= 3 && Columns <= 8, "Columns 3..8");
            Require(Enum.IsDefined(typeof(LevelGoalType), GoalType), "неизвестный GoalType");
            if (GoalType == LevelGoalType.CollectMarks) Require(GoalMarks >= 1, "GoalMarks ≥ 1");
            else Require(GoalRow >= 1, "GoalRow ≥ 1");
            Require(!StartEnergy.HasValue || StartEnergy.Value > 0, "StartEnergy > 0");
            Require(Mechanics != null && Tempo != null && Director != null, "секции mechanics/tempo/director");
            Require(StarScores != null && StarScores.Length == StarCount && StarBluffs != null && StarBluffs.Length == StarCount, "по 3 порога звёзд");
            for (int k = 0; k < StarCount; k++) Require(StarScores[k] >= 0 && StarBluffs[k] >= 0, "пороги звёзд ≥ 0");
        }

        private void Require(bool ok, string message)
        {
            if (!ok) throw new ArgumentException("LevelDefinition " + Id + ": " + message);
        }

        // ------------------------------------------------------------------ JSON

        public string ToJson(bool pretty = true)
        {
            var w = new JsonWriter(pretty);
            Write(w);
            return w.ToString();
        }

        /// <summary>Массив уровней (глава) в JSON.</summary>
        public static string ListToJson(IReadOnlyList<LevelDefinition> levels, bool pretty = true)
        {
            var w = new JsonWriter(pretty);
            w.BeginArray();
            foreach (LevelDefinition l in levels) l.Write(w);
            w.EndArray();
            return w.ToString();
        }

        public static LevelDefinition FromJson(string json)
        {
            if (!(JsonReader.Parse(json) is Dictionary<string, object> o)) throw new FormatException("Уровень: ожидался JSON-объект");
            return Read(o);
        }

        public static List<LevelDefinition> ListFromJson(string json)
        {
            if (!(JsonReader.Parse(json) is List<object> arr)) throw new FormatException("Уровни: ожидался JSON-массив");
            var list = new List<LevelDefinition>(arr.Count);
            foreach (object e in arr)
            {
                if (!(e is Dictionary<string, object> o)) throw new FormatException("Уровни: элемент не объект");
                list.Add(Read(o));
            }
            return list;
        }

        private void Write(JsonWriter w)
        {
            w.BeginObject()
                .Field("id", Id ?? string.Empty)
                .Field("title", Title ?? string.Empty)
                .Field("seed", Seed)
                .Field("columns", Columns)
                .Field("goalType", GoalType.ToString());
            if (GoalType == LevelGoalType.CollectMarks) w.Field("goalMarks", GoalMarks);
            else w.Field("goalRow", GoalRow);
            Opt(w, "startEnergy", StartEnergy);
            w.Name("mechanics").BeginObject()
                .Field("energy", Mechanics.Energy)
                .Field("mimic", Mechanics.Mimic.ToString())
                .Field("eyeAndBluff", Mechanics.EyeAndBluff)
                .Field("courage", Mechanics.Courage)
                .EndObject();
            w.Name("tempo").BeginObject();
            Opt(w, "baseWindowMs", Tempo.BaseWindowMs);
            Opt(w, "minWindowMs", Tempo.MinWindowMs);
            Opt(w, "windowStepMsPerCycle", Tempo.WindowStepMsPerCycle);
            w.EndObject();
            w.Name("director").BeginObject();
            Opt(w, "introCalmBlocks", Director.IntroCalmBlocks);
            Opt(w, "calmBlocksMin", Director.CalmBlocksMin);
            Opt(w, "calmBlocksMax", Director.CalmBlocksMax);
            Opt(w, "mimicBlocks", Director.MimicBlocks);
            Opt(w, "mimicBlocksMax", Director.MimicBlocksMax);
            Opt(w, "mimicGrowEveryCycles", Director.MimicGrowEveryCycles);
            Opt(w, "breatherBlocks", Director.BreatherBlocks);
            w.EndObject();
            w.Name("stars").BeginObject()
                .Field("score", StarScores)
                .Field("bluffs", StarBluffs)
                .EndObject();
            w.EndObject();
        }

        private static void Opt(JsonWriter w, string name, int? v)
        {
            if (v.HasValue) w.Field(name, v.Value);
        }

        /// <summary>Отсутствующие поля — по умолчанию; неизвестные игнорируются. Результат проверяется Validate().</summary>
        private static LevelDefinition Read(Dictionary<string, object> o)
        {
            string goalTypeStr = JsonReader.Str(o, "goalType", LevelGoalType.ReachRow.ToString());
            if (!Enum.TryParse(goalTypeStr, true, out LevelGoalType goalType) || !Enum.IsDefined(typeof(LevelGoalType), goalType))
                throw new FormatException("Уровень " + JsonReader.Str(o, "id") + ": неизвестный тип цели «" + goalTypeStr + "»");
            var l = new LevelDefinition
            {
                Id = JsonReader.Str(o, "id"),
                Title = JsonReader.Str(o, "title"),
                Seed = JsonReader.Int(o, "seed"),
                Columns = JsonReader.Int(o, "columns", GameParams.DefaultColumns),
                GoalType = goalType,
                GoalRow = JsonReader.Int(o, "goalRow", 60),
                GoalMarks = JsonReader.Int(o, "goalMarks", 10),
                StartEnergy = JsonReader.OptInt(o, "startEnergy"),
            };
            Dictionary<string, object> m = JsonReader.Obj(o, "mechanics");
            l.Mechanics.Energy = JsonReader.Bool(m, "energy", true);
            string mimic = JsonReader.Str(m, "mimic", MimicMode.Sealed.ToString());
            if (!Enum.TryParse(mimic, true, out MimicMode mode) || !Enum.IsDefined(typeof(MimicMode), mode))
                throw new FormatException("Уровень " + l.Id + ": неизвестный режим Мимика «" + mimic + "»");
            l.Mechanics.Mimic = mode;
            l.Mechanics.EyeAndBluff = JsonReader.Bool(m, "eyeAndBluff", true);
            l.Mechanics.Courage = JsonReader.Bool(m, "courage", true);

            Dictionary<string, object> t = JsonReader.Obj(o, "tempo");
            l.Tempo.BaseWindowMs = JsonReader.OptInt(t, "baseWindowMs");
            l.Tempo.MinWindowMs = JsonReader.OptInt(t, "minWindowMs");
            l.Tempo.WindowStepMsPerCycle = JsonReader.OptInt(t, "windowStepMsPerCycle");

            Dictionary<string, object> d = JsonReader.Obj(o, "director");
            l.Director.IntroCalmBlocks = JsonReader.OptInt(d, "introCalmBlocks");
            l.Director.CalmBlocksMin = JsonReader.OptInt(d, "calmBlocksMin");
            l.Director.CalmBlocksMax = JsonReader.OptInt(d, "calmBlocksMax");
            l.Director.MimicBlocks = JsonReader.OptInt(d, "mimicBlocks");
            l.Director.MimicBlocksMax = JsonReader.OptInt(d, "mimicBlocksMax");
            l.Director.MimicGrowEveryCycles = JsonReader.OptInt(d, "mimicGrowEveryCycles");
            l.Director.BreatherBlocks = JsonReader.OptInt(d, "breatherBlocks");

            Dictionary<string, object> s = JsonReader.Obj(o, "stars");
            l.StarScores = JsonReader.IntArray(s, "score") ?? new int[StarCount];
            l.StarBluffs = JsonReader.IntArray(s, "bluffs") ?? new int[StarCount];
            l.Validate();
            return l;
        }
    }
}
