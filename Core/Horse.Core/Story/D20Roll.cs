using System;

namespace Horse.Core
{
    /// <summary>Шесть канонических диапазонов D20 из Gambits_Eye_README_Claude.md.</summary>
    public enum D20Band : byte
    {
        /// <summary>1 — критический провал (осложнение + безумие, но открывается улика или обход).</summary>
        CritFail = 0,
        /// <summary>2–5 — провал (ловушка, потеря ресурса или рост влияния Глаза; сцена идёт вперёд).</summary>
        Fail = 1,
        /// <summary>6–10 — успех с ценой.</summary>
        SuccessWithCost = 2,
        /// <summary>11–16 — успех.</summary>
        Success = 3,
        /// <summary>17–19 — высокий успех.</summary>
        HighSuccess = 4,
        /// <summary>20 — критический успех (вне прогноза Глаза).</summary>
        CritSuccess = 5,
    }

    /// <summary>Направление проверки D20, с которым взаимодействуют пассивные способности 7 классов.</summary>
    public enum RollSkill : byte
    {
        General = 0,
        Force = 1,
        Defense = 2,
        Persuasion = 3,
        Auction = 4,
        Analysis = 5,
        Alibi = 6,
        Insight = 7,
        Nature = 8,
        Eye = 9,
        Occult = 10,
        Track = 11,
        Investigation = 12,
        Chaos = 13,
        Arcana = 14,
    }

    /// <summary>Прозрачная разбивка модификатора D20 для логики, тестов и экрана «Досье Алгоритма».</summary>
    public sealed class D20RollModifierBreakdown
    {
        public const int MinTotalModifier = -5;
        public const int MaxTotalModifier = 5;

        /// <summary>Поправка от % угаданных Глазом в последнем забеге (Алгоритм): от −3 до +2.</summary>
        public int AlgorithmGuessedDelta { get; internal set; }
        /// <summary>Поправка от числа блефов в последнем забеге (Алгоритм): от 0 до +3.</summary>
        public int AlgorithmBluffBonus { get; internal set; }
        /// <summary>Суммарный вклад механики Алгоритм.</summary>
        public int AlgorithmTotal => AlgorithmGuessedDelta + AlgorithmBluffBonus;
        /// <summary>Бонус класса героя (навык + классовая пассивка).</summary>
        public int ClassBonus { get; internal set; }
        /// <summary>Бонус командной поддержки / предметов / карт Свидетеля.</summary>
        public int SupportBonus { get; internal set; }
        /// <summary>Сценарный модификатор выбора.</summary>
        public int BaseModifier { get; internal set; }
        /// <summary>Штраф высокого безумия (−1 при ≥80, −2 при захвате Глазом на 100).</summary>
        public int MadnessPenalty { get; internal set; }
        /// <summary>Сумма всех компонентов до ограничения.</summary>
        public int RawTotal => AlgorithmGuessedDelta + AlgorithmBluffBonus + ClassBonus + SupportBonus + BaseModifier + MadnessPenalty;
        /// <summary>Итоговый модификатор, ограниченный [−5, +5], чтобы бонусы не стирали цену сцены.</summary>
        public int TotalModifier => Bits.Clamp(RawTotal, MinTotalModifier, MaxTotalModifier);

        public string FormatShortRu()
        {
            int t = TotalModifier;
            return t > 0 ? "+" + t : t.ToString();
        }
    }

    /// <summary>Результат одного детерминированного броска D20.</summary>
    public sealed class D20RollResult
    {
        public int RollIndex { get; internal set; }
        public HeroClass Hero { get; internal set; }
        public RollSkill Skill { get; internal set; }
        /// <summary>Натуральное значение грани D20 (1..20).</summary>
        public int NaturalRoll { get; internal set; }
        public D20RollModifierBreakdown Modifiers { get; internal set; }
        /// <summary>NaturalRoll + Modifiers.TotalModifier (без ограничения).</summary>
        public int ModifiedTotal { get; internal set; }
        /// <summary>Итоговое значение в шкале 1..20.</summary>
        public int ClampedTotal { get; internal set; }
        public D20Band Band { get; internal set; }

        public bool IsNaturalOne => NaturalRoll == 1;
        public bool IsNaturalTwenty => NaturalRoll == 20;
        public string BandTitleRu => D20Roll.BandTitleRu(Band);
        public string BandRangeLabel => D20Roll.BandRangeLabel(Band);
        public string BandJsonKey => D20Roll.BandJsonKey(Band);

        public override string ToString()
        {
            string mod = Modifiers != null ? Modifiers.FormatShortRu() : "0";
            return "D20(" + NaturalRoll + " " + mod + " = " + ClampedTotal + ", " + BandTitleRu + ")";
        }
    }

    /// <summary>
    /// Детерминированный бросок D20 через Pcg32 с модификатором от Алгоритма (блефы и % угаданных
    /// в последнем забеге), класса героя, командной поддержки и безумия.
    /// Диапазоны строго соответствуют Gambits_Eye_README_Claude.md: 1 / 2–5 / 6–10 / 11–16 / 17–19 / 20.
    /// </summary>
    public static class D20Roll
    {
        /// <summary>Вычисляет поправку Алгоритма от % угаданных в последнем забеге.</summary>
        public static int AlgorithmGuessedModifier(int guessedPercent, bool hasRun)
        {
            if (!hasRun) return 0;
            int g = Bits.Clamp(guessedPercent, 0, 100);
            if (g <= 25) return 2;
            if (g <= 40) return 1;
            if (g <= 54) return 0;
            if (g <= 69) return -1;
            if (g <= 84) return -2;
            return -3;
        }

        /// <summary>Вычисляет бонус Алгоритма от числа блефов в последнем забеге.</summary>
        public static int AlgorithmBluffModifier(int bluffCount, bool hasRun)
        {
            if (!hasRun || bluffCount <= 0) return 0;
            if (bluffCount >= 6) return 3;
            if (bluffCount >= 3) return 2;
            return 1;
        }

        /// <summary>Классовый модификатор героя с учётом навыка, состояния безумия и механики Алгоритм.</summary>
        public static int ClassModifier(HeroClass hero, RollSkill skill, int algorithmGuessedDelta, int bluffCount, bool hasRun, int heroMadness)
        {
            int bonus = 0;
            switch (hero)
            {
                case HeroClass.Fighter:
                    if (skill == RollSkill.Force || skill == RollSkill.Defense) bonus += 2;
                    break;
                case HeroClass.Bard:
                    if (skill == RollSkill.Persuasion || skill == RollSkill.Auction) bonus += 2;
                    break;
                case HeroClass.Wizard:
                    if (skill == RollSkill.Analysis || skill == RollSkill.Alibi) bonus += 2;
                    // Пассивка «Поправка формулы»: ослабляет отрицательный штраф Алгоритма на +1
                    if (algorithmGuessedDelta < 0) bonus += 1;
                    break;
                case HeroClass.Druid:
                    if (skill == RollSkill.Insight || skill == RollSkill.Nature) bonus += 2;
                    break;
                case HeroClass.Warlock:
                    if (skill == RollSkill.Eye || skill == RollSkill.Occult)
                    {
                        bonus += 1;
                        if (heroMadness >= 50) bonus += 1;
                    }
                    break;
                case HeroClass.Ranger:
                    if (skill == RollSkill.Track || skill == RollSkill.Investigation || skill == RollSkill.Alibi) bonus += 2;
                    break;
                case HeroClass.Sorcerer:
                    if (skill == RollSkill.Chaos || skill == RollSkill.Arcana) bonus += 2;
                    // Пассивка «Срыв прогноза»: дополнительный +1, если команда блефовала в последнем забеге
                    if (hasRun && bluffCount >= 1) bonus += 1;
                    break;
            }
            return bonus;
        }

        /// <summary>Полный расчёт модификаторов D20 для текущего StoryState (можно показывать игроку ДО броска).</summary>
        public static D20RollModifierBreakdown ComputeModifiers(
            StoryState state,
            HeroClass hero,
            RollSkill skill = RollSkill.General,
            bool useAlgorithmModifier = true,
            int baseModifier = 0,
            int supportBonus = 0)
        {
            AlgorithmSnapshot run = state != null ? state.LastRun : null;
            bool hasRun = useAlgorithmModifier && run != null && run.HasRun;
            int guessedDelta = hasRun ? AlgorithmGuessedModifier(run.GuessedPercent, true) : 0;
            int bluffBonus = hasRun ? AlgorithmBluffModifier(run.BluffCount, true) : 0;
            int madness = state != null ? state.GetMadness(hero) : 0;
            bool captured = state != null && state.IsCapturedByEye(hero);
            int classBonus = ClassModifier(hero, skill, guessedDelta, hasRun ? run.BluffCount : 0, hasRun, madness);
            int madnessPenalty = captured ? -2 : (madness >= 80 ? -1 : 0);

            return new D20RollModifierBreakdown
            {
                AlgorithmGuessedDelta = guessedDelta,
                AlgorithmBluffBonus = bluffBonus,
                ClassBonus = classBonus,
                SupportBonus = supportBonus,
                BaseModifier = baseModifier,
                MadnessPenalty = madnessPenalty,
            };
        }

        /// <summary>
        /// Определяет диапазон D20 по канону README:
        /// натуральная 1 — всегда CritFail; натуральная 20 — всегда CritSuccess;
        /// для 2..19 итоговое значение (naturalRoll + totalModifier), ограниченное 1..20,
        /// попадает в 1 / 2–5 / 6–10 / 11–16 / 17–19 / 20.
        /// </summary>
        public static D20Band ClassifyBand(int naturalRoll, int totalModifier)
        {
            if (naturalRoll < 1 || naturalRoll > 20)
                throw new ArgumentOutOfRangeException(nameof(naturalRoll), "Грань D20 должна быть в диапазоне 1..20");
            if (naturalRoll == 1) return D20Band.CritFail;
            if (naturalRoll == 20) return D20Band.CritSuccess;

            int total = Bits.Clamp(naturalRoll + totalModifier, 1, 20);
            if (total <= 1) return D20Band.CritFail;
            if (total <= 5) return D20Band.Fail;
            if (total <= 10) return D20Band.SuccessWithCost;
            if (total <= 16) return D20Band.Success;
            if (total <= 19) return D20Band.HighSuccess;
            return D20Band.CritSuccess;
        }

        /// <summary>Выполняет детерминированный бросок D20, используя Pcg32-поток состояния StoryState.</summary>
        public static D20RollResult Roll(
            StoryState state,
            HeroClass hero,
            RollSkill skill = RollSkill.General,
            bool useAlgorithmModifier = true,
            int baseModifier = 0,
            int supportBonus = 0)
        {
            if (state == null) throw new ArgumentNullException(nameof(state));
            Pcg32 rng = state.NextRollRng(out int rollIndex);
            D20RollModifierBreakdown mods = ComputeModifiers(state, hero, skill, useAlgorithmModifier, baseModifier, supportBonus);
            return Execute(rng, rollIndex, hero, skill, mods);
        }

        /// <summary>Выполняет детерминированный бросок D20 через явно переданный Pcg32.</summary>
        public static D20RollResult Roll(
            Pcg32 rng,
            StoryState state,
            HeroClass hero,
            RollSkill skill = RollSkill.General,
            bool useAlgorithmModifier = true,
            int baseModifier = 0,
            int supportBonus = 0,
            int rollIndex = 0)
        {
            if (rng == null) throw new ArgumentNullException(nameof(rng));
            D20RollModifierBreakdown mods = ComputeModifiers(state, hero, skill, useAlgorithmModifier, baseModifier, supportBonus);
            return Execute(rng, rollIndex, hero, skill, mods);
        }

        private static D20RollResult Execute(Pcg32 rng, int rollIndex, HeroClass hero, RollSkill skill, D20RollModifierBreakdown mods)
        {
            int natural = rng.Range(1, 20);
            int total = natural + mods.TotalModifier;
            int clamped = Bits.Clamp(total, 1, 20);
            D20Band band = ClassifyBand(natural, mods.TotalModifier);

            return new D20RollResult
            {
                RollIndex = rollIndex,
                Hero = hero,
                Skill = skill,
                NaturalRoll = natural,
                Modifiers = mods,
                ModifiedTotal = total,
                ClampedTotal = clamped,
                Band = band,
            };
        }

        public static string BandTitleRu(D20Band band)
        {
            switch (band)
            {
                case D20Band.CritFail: return "Критический провал";
                case D20Band.Fail: return "Провал";
                case D20Band.SuccessWithCost: return "Успех с ценой";
                case D20Band.Success: return "Успех";
                case D20Band.HighSuccess: return "Высокий успех";
                case D20Band.CritSuccess: return "Критический успех";
                default: return band.ToString();
            }
        }

        public static string BandRangeLabel(D20Band band)
        {
            switch (band)
            {
                case D20Band.CritFail: return "1";
                case D20Band.Fail: return "2–5";
                case D20Band.SuccessWithCost: return "6–10";
                case D20Band.Success: return "11–16";
                case D20Band.HighSuccess: return "17–19";
                case D20Band.CritSuccess: return "20";
                default: return string.Empty;
            }
        }

        public static string BandJsonKey(D20Band band)
        {
            switch (band)
            {
                case D20Band.CritFail: return "critFail";
                case D20Band.Fail: return "fail";
                case D20Band.SuccessWithCost: return "cost";
                case D20Band.Success: return "success";
                case D20Band.HighSuccess: return "high";
                case D20Band.CritSuccess: return "crit";
                default: return "success";
            }
        }

        public static bool TryParseSkill(string value, out RollSkill skill)
        {
            skill = RollSkill.General;
            if (string.IsNullOrWhiteSpace(value)) return true;
            return Enum.TryParse(value.Trim(), true, out skill) && Enum.IsDefined(typeof(RollSkill), skill);
        }
    }
}
