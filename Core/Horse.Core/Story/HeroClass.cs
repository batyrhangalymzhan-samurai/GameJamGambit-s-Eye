using System;
using System.Collections.Generic;

namespace Horse.Core
{
    /// <summary>
    /// Семь классов героев-D20 из канона Gambit's Eye (Gambits_Eye_README_Claude.md) и Art/DiceHeroes.
    /// Порядок и значения фиксированы для сериализации и индексации массивов безумия [0..6].
    /// </summary>
    public enum HeroClass : byte
    {
        Fighter = 0,
        Bard = 1,
        Wizard = 2,
        Druid = 3,
        Warlock = 4,
        Ranger = 5,
        Sorcerer = 6,
    }

    /// <summary>Описание одного героя-класса: каноническая арка, пассивная способность, портрет и цвет.</summary>
    public sealed class HeroDefinition
    {
        public HeroClass Class { get; }
        /// <summary>Ключ файла в Art/DiceHeroes/Portraits/{Id}.png и DiceHero_{Id}.fbx.</summary>
        public string Id { get; }
        public string NameRu { get; }
        public string DieLabel { get; }
        public string ArcTitleRu { get; }
        public string ArcSummaryRu { get; }
        public string PassiveTitleRu { get; }
        public string PassiveDescriptionRu { get; }
        /// <summary>Фирменный цвет класса из Art/DiceHeroes/Scripts/choose_template.html.</summary>
        public string AccentHex { get; }

        public HeroDefinition(
            HeroClass heroClass,
            string id,
            string nameRu,
            string dieLabel,
            string arcTitleRu,
            string arcSummaryRu,
            string passiveTitleRu,
            string passiveDescriptionRu,
            string accentHex)
        {
            Class = heroClass;
            Id = id;
            NameRu = nameRu;
            DieLabel = dieLabel;
            ArcTitleRu = arcTitleRu;
            ArcSummaryRu = arcSummaryRu;
            PassiveTitleRu = passiveTitleRu;
            PassiveDescriptionRu = passiveDescriptionRu;
            AccentHex = accentHex;
        }
    }

    /// <summary>Справочник семи героев Gambit's Eye и парсинг имён классов.</summary>
    public static class HeroCatalog
    {
        public const int Count = 7;

        private static readonly HeroDefinition[] Definitions =
        {
            new HeroDefinition(
                HeroClass.Fighter,
                "Fighter",
                "Воин",
                "d10",
                "Щит, который не удержал",
                "Носит расколотый щит с семью зарубками и сомневается, кого именно запер за проходом.",
                "Зарубки щита",
                "+2 к проверкам силы и защиты; получает на 20% меньше безумия при потрясениях.",
                "#ffd9b0"),
            new HeroDefinition(
                HeroClass.Bard,
                "Bard",
                "Бард",
                "d8",
                "Песня седьмого имени",
                "Слышит мелодию без одной ноты, которую узнаёт каждый обитатель подземелья.",
                "Седьмая нота",
                "+2 к убеждению и торгам на Аукционе; открытая карта Свидетеля даёт команде +5 сплочённости.",
                "#ffe14a"),
            new HeroDefinition(
                HeroClass.Wizard,
                "Wizard",
                "Волшебник",
                "d6",
                "Формула невозможного",
                "Находит руны, вычисляющие броски заранее, и узнаёт в них собственный почерк.",
                "Поправка формулы",
                "+2 к анализу и проверке Алиби; ослабляет штраф Алгоритма на +1, если Глаз угадал привычку.",
                "#ff9d7a"),
            new HeroDefinition(
                HeroClass.Druid,
                "Druid",
                "Друид",
                "d8",
                "Корни под камнем",
                "Слышит корни под плитами, питающиеся воспоминаниями погибших в петле.",
                "Память корней",
                "+2 к проницательности и природе; при «Успехе с ценой» (6–10) снижает рост безумия на 3.",
                "#b6f06a"),
            new HeroDefinition(
                HeroClass.Warlock,
                "Warlock",
                "Колдун",
                "d8",
                "Договор без подписи",
                "Слышит второе дыхание за линзой; договор вырезан на обратной грани D20.",
                "Сделка на грани",
                "+1 против влияния Глаза и оккультизма (+2 при безумии ≥ 50), но при провале (1–5) получает +2 безумия.",
                "#ff9a1f"),
            new HeroDefinition(
                HeroClass.Ranger,
                "Ranger",
                "Следопыт",
                "d%",
                "Следы, ведущие назад",
                "Читает в пыли отпечатки семи костей, уходящие вверх — старше нынешнего спуска.",
                "Чтение следов",
                "+2 к выслеживанию, расследованию и поиску противоречий в Алиби.",
                "#d8f08a"),
            new HeroDefinition(
                HeroClass.Sorcerer,
                "Sorcerer",
                "Чародей",
                "d6",
                "Грань, которую нельзя бросить",
                "Иногда видит число до остановки кости и боится, что его сила питает предсказания Глаза.",
                "Срыв прогноза",
                "+2 к хаосу и магии; получает дополнительный +1 к D20, если команда блефовала против Алгоритма.",
                "#7df4ff"),
        };

        public static IReadOnlyList<HeroDefinition> All => Definitions;

        public static HeroDefinition Get(HeroClass hero)
        {
            int idx = (int)hero;
            if (idx < 0 || idx >= Definitions.Length)
                throw new ArgumentOutOfRangeException(nameof(hero), "Неизвестный класс героя: " + hero);
            return Definitions[idx];
        }

        public static string NameRu(HeroClass hero) => Get(hero).NameRu;

        public static string PortraitId(HeroClass hero) => Get(hero).Id;

        /// <summary>Разбирает имя класса (английское ID или русское название) без учёта регистра.</summary>
        public static bool TryParse(string value, out HeroClass hero)
        {
            hero = HeroClass.Fighter;
            if (string.IsNullOrWhiteSpace(value)) return false;
            string s = value.Trim();
            if (Enum.TryParse(s, true, out HeroClass parsed) && Enum.IsDefined(typeof(HeroClass), parsed))
            {
                hero = parsed;
                return true;
            }
            for (int i = 0; i < Definitions.Length; i++)
            {
                if (string.Equals(Definitions[i].NameRu, s, StringComparison.OrdinalIgnoreCase))
                {
                    hero = Definitions[i].Class;
                    return true;
                }
            }
            if (string.Equals(s, "Warrior", StringComparison.OrdinalIgnoreCase))
            {
                hero = HeroClass.Fighter;
                return true;
            }
            return false;
        }
    }
}
