using System.Collections.Generic;

namespace Horse.Core
{
    /// <summary>
    /// Встроенные главы. Каждый вызов возвращает новые копии (их можно менять). Те же данные в JSON:
    /// <c>LevelDefinition.ListToJson(LevelCatalog.Chapter1())</c>; клиент может подменить главу своим JSON
    /// через <c>LevelDefinition.ListFromJson</c>.
    /// </summary>
    public static class LevelCatalog
    {
        public const int Chapter1Columns = 5;

        /// <summary>
        /// Глава 1, 20 уровней, ширина 5. 1–3 — ход и метки (CollectMarks: 8 / 12 / 15 меток, без энергии и Мимика,
        /// лента догоняет при промахах и медлительности); 4–6 — энергия; 7–9 — открытый Мимик; 10–12 — закрытый;
        /// 13–15 — Око и Блеф; 16–18 — кураж и скорость; 19 — всё вместе; 20 — длинный финал с долгой фазой Мимика.
        /// Длины и пороги подобраны симулятором (бот-новичок, см. README «Уровни»): 2 звезды — примерно
        /// 40-й перцентиль очков новичка при прохождении, 3 звезды — 85-й (и блефы с 13-го уровня).
        /// </summary>
        public static List<LevelDefinition> Chapter1()
        {
            var list = new List<LevelDefinition>(20);
            // ---- 1–3: ход и метки (CollectMarks: нельзя пройти, прыгая мимо меток)
            list.Add(MarksLevel(1, "Первые шаги", marks: 8, Basics(), stars: (180, 220)));
            list.Add(MarksLevel(2, "Буква Г", marks: 12, Basics(), stars: (270, 320)));
            list.Add(MarksLevel(3, "Тропа", marks: 15, Basics(), stars: (315, 375)));
            // ---- 4–6: энергия
            list.Add(Level(4, "Свет в фонаре", goal: 80, Energy(), stars: (1030, 1060)));
            list.Add(Level(5, "Не мимо", goal: 95, Energy(), stars: (1230, 1260)));
            list.Add(Level(6, "Долгий коридор", goal: 110, Energy(), stars: (1420, 1445)));
            // ---- 7–9: открытый Мимик
            list.Add(Level(7, "Он смотрит", goal: 100, Mimic(MimicMode.Open), stars: (1440, 1610), director: Early()));
            list.Add(Level(8, "Подсказка", goal: 110, Mimic(MimicMode.Open), stars: (1560, 1730), director: Early()));
            list.Add(Level(9, "Обойди его", goal: 115, Mimic(MimicMode.Open), stars: (1640, 1850), director: Early()));
            // ---- 10–12: закрытый Мимик
            list.Add(Level(10, "Запечатан", goal: 110, Mimic(MimicMode.Sealed), stars: (1570, 1770), director: Early()));
            list.Add(Level(11, "Привычка", goal: 115, Mimic(MimicMode.Sealed), stars: (1670, 1870), director: Early()));
            list.Add(Level(12, "Чтение", goal: 125, Mimic(MimicMode.Sealed), stars: (1810, 2010)));
            // ---- 13–15: Око и Блеф
            list.Add(Level(13, "Око", goal: 120, Eye(), stars: (1820, 2060), bluffs: 2, director: Early()));
            list.Add(Level(14, "Блеф", goal: 125, Eye(), stars: (1890, 2140), bluffs: 3));
            list.Add(Level(15, "Взгляд в упор", goal: 135, Eye(), stars: (2010, 2260), bluffs: 3));
            // ---- 16–18: кураж и скорость
            list.Add(Level(16, "Кураж", goal: 135, All(), stars: (2070, 2320), bluffs: 3, tempo: Fast(780, 580)));
            list.Add(Level(17, "Галоп", goal: 140, All(), stars: (2200, 2440), bluffs: 4, tempo: Fast(760, 570)));
            list.Add(Level(18, "Карьер", goal: 150, All(), stars: (2430, 2700), bluffs: 4, tempo: Fast(740, 560), startEnergy: 55));
            // ---- 19: всё вместе
            list.Add(Level(19, "Всё сразу", goal: 160, All(), stars: (3000, 3360), bluffs: 6, tempo: Fast(740, 560),
                director: new LevelDirector { IntroCalmBlocks = 1, MimicBlocks = 1, MimicBlocksMax = 2, MimicGrowEveryCycles = 1 }, startEnergy: 55));
            // ---- 20: финал, долгая фаза Мимика
            list.Add(Level(20, "Логово", goal: 180, All(), stars: (3330, 3650), bluffs: 7, tempo: Fast(780, 580),
                director: new LevelDirector { IntroCalmBlocks = 1, MimicBlocks = 2, MimicBlocksMax = 2 }, startEnergy: 75));
            return list;
        }

        private static LevelDefinition MarksLevel(int n, string title, int marks, LevelMechanics mechanics, (int two, int three) stars,
            int bluffs = 0, LevelTempo tempo = null, LevelDirector director = null, int? startEnergy = null)
        {
            LevelDefinition l = Level(n, title, goal: 1, mechanics, stars, bluffs, tempo, director, startEnergy);
            l.GoalType = LevelGoalType.CollectMarks;
            l.GoalMarks = marks;
            return l;
        }

        private static LevelDefinition Level(int n, string title, int goal, LevelMechanics mechanics, (int two, int three) stars,
            int bluffs = 0, LevelTempo tempo = null, LevelDirector director = null, int? startEnergy = null)
        {
            return new LevelDefinition
            {
                Id = "1-" + (n < 10 ? "0" : "") + n,
                Title = title,
                Seed = 1000 + n,
                Columns = Chapter1Columns,
                GoalType = LevelGoalType.ReachRow,
                GoalRow = goal,
                StartEnergy = startEnergy,
                Mechanics = mechanics,
                Tempo = tempo ?? new LevelTempo(),
                Director = director ?? new LevelDirector(),
                // 1 звезда — пройти; 2 — очки; 3 — больше очков и (с Ока) блефы
                StarScores = new[] { 0, stars.two, stars.three },
                StarBluffs = new[] { 0, 0, bluffs },
            };
        }

        private static LevelMechanics Basics() => new LevelMechanics { Energy = false, Mimic = MimicMode.Off, EyeAndBluff = false, Courage = false };
        private static LevelMechanics Energy() => new LevelMechanics { Energy = true, Mimic = MimicMode.Off, EyeAndBluff = false, Courage = false };
        private static LevelMechanics Mimic(MimicMode mode) => new LevelMechanics { Energy = true, Mimic = mode, EyeAndBluff = false, Courage = false };
        private static LevelMechanics Eye() => new LevelMechanics { Energy = true, Mimic = MimicMode.Sealed, EyeAndBluff = true, Courage = false };
        private static LevelMechanics All() => new LevelMechanics { Energy = true, Mimic = MimicMode.Sealed, EyeAndBluff = true, Courage = true };

        /// <summary>Мимик почти сразу: разминка в один блок.</summary>
        private static LevelDirector Early() => new LevelDirector { IntroCalmBlocks = 1 };

        private static LevelTempo Fast(int baseMs, int minMs) => new LevelTempo { BaseWindowMs = baseMs, MinWindowMs = minMs };
    }
}
