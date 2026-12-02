using System;

namespace Horse.Core
{
    /// <summary>
    /// Все настраиваемые числа игры. Только целые (мс, проценты, очки) — так поведение
    /// побитово совпадает на клиенте и сервере. Не меняйте экземпляр после создания GameSession:
    /// сессия делает собственную копию через <see cref="Clone"/>.
    /// </summary>
    public sealed class GameParams
    {
        // ---------------- Лента ----------------

        public const int DefaultColumns = 5;

        /// <summary>Ширина ленты главы. По умолчанию 5, допустимый диапазон 3..8.</summary>
        public int Columns = DefaultColumns;

        /// <summary>Ряды в блоке генератора. Директор волн оперирует блоками.</summary>
        public int BlockRows = 8;
        /// <summary>Длина блока спокойной фазы в рядах (0 — как BlockRows).</summary>
        public int CalmBlockRows = 7;
        /// <summary>Длина блока передышки в рядах (0 — как BlockRows).</summary>
        public int BreatherBlockRows = 6;

        /// <summary>Сколько рядов держать сгенерированными (и отданными в OnRowSpawned) впереди коня. ≥ 3.</summary>
        public int ViewRowsAhead = 14;

        /// <summary>Запас рядов между конём и краем ленты на старте.</summary>
        public int StartLead = 2;

        /// <summary>Максимальный запас: если конь убежал дальше, лента догоняет.</summary>
        public int MaxLead = 3;

        /// <summary>На сколько рядов лента сдвигается в конце каждого окна решения.</summary>
        public int TapeRowsPerWindow = 1;

        // ---------------- Энергия ----------------

        public int MaxEnergy = 100;
        public int StartEnergy = 60;
        /// <summary>Попадание на метку.</summary>
        public int HitGain = 6;
        /// <summary>Промах (приземление на пустую клетку).</summary>
        public int MissPenalty = 4;
        /// <summary>Расход за каждое окно решения.</summary>
        public int WindowCost = 4;
        /// <summary>С этого цикла волн (счёт с 0: 5 — шестой цикл) расход окна растёт на WindowCostIncrease.</summary>
        public int WindowCostIncreaseFromCycle = 5;
        /// <summary>Прибавка к расходу окна с цикла WindowCostIncreaseFromCycle (4 + 2 = 6). 0 — без прибавки.</summary>
        public int WindowCostIncrease = 2;
        /// <summary>Не сходил за окно: штраф (плюс обычный расход окна).</summary>
        public int TimeoutPenalty = 4;
        /// <summary>«ПРОЧИТАН»: прыгнул туда, куда предсказал Мимик.</summary>
        public int ReadPenalty = 8;
        /// <summary>
        /// «ОБМАНУЛ»: энергия по длине серии «ОБМАНУЛ» подряд — 1-й, 2-й, 3-й и дальше (последнее значение
        /// повторяется). Вместо HitGain.
        /// </summary>
        public int[] FooledGains = { 6, 10, 14 };
        /// <summary>«Блеф»: «ОБМАНУЛ», когда уверенность Мимика в прогнозе была не ниже этой, %.</summary>
        public int BluffConfidencePercent = 70;
        /// <summary>«Блеф»: добавка энергии сверх FooledGains.</summary>
        public int BluffBonusEnergy = 8;
        /// <summary>«Блеф»: множитель очков за этот «ОБМАНУЛ».</summary>
        public int BluffScoreMultiplier = 2;

        // ---------------- Мягкий старт (начало каждого забега) ----------------

        /// <summary>
        /// Мягкий старт: пока конь (в начале окна) на рядах 0..SoftStartRows−1, расход окна — SoftStartWindowCost,
        /// штраф за промах — SoftStartMissPenalty. Генерацию ленты не трогает — только экономику. 0 — выключен.
        /// </summary>
        public int SoftStartRows = 40;
        /// <summary>
        /// За сколько рядов после SoftStartRows значения линейно (с округлением) возвращаются к WindowCost / MissPenalty:
        /// ряды SoftStartRows..SoftStartRows+SoftStartBlendRows. 0 — возврат скачком.
        /// </summary>
        public int SoftStartBlendRows = 20;
        /// <summary>Расход окна в мягком старте (вместо WindowCost). Прибавка позднего цикла WindowCostIncrease идёт сверху.</summary>
        public int SoftStartWindowCost = 2;
        /// <summary>Штраф за промах мимо метки в мягком старте (вместо MissPenalty).</summary>
        public int SoftStartMissPenalty = 2;

        // ---------------- Новичок (первые забеги профиля) ----------------

        /// <summary>
        /// Сколько первых забегов профиля считаются забегами новичка (по числу уже сыгранных забегов:
        /// PlayerProfile.RunsPlayed или явный параметр runsPlayed у GameSession). Без профиля и без runsPlayed —
        /// не новичок. 0 — выключено.
        /// </summary>
        public int NewbieRuns = 3;
        /// <summary>
        /// Штраф «ПРОЧИТАН» в забегах новичка (вместо ReadPenalty, но не больше него). Действует на все развилки
        /// забега; на обучающих развилках (TutorialSoftReadForks) берётся меньший из двух штрафов.
        /// </summary>
        public int NewbieReadPenalty = 4;

        // ---------------- Темп (окна решения) ----------------

        /// <summary>Максимум на решение в первом цикле волн, мс. Ход раньше сразу закрывает окно.</summary>
        public int BaseWindowMs = 800;
        /// <summary>Длительность прыжка, мс: после хода следующее окно открывается через столько (после таймаута — сразу).</summary>
        public int JumpDurationMs = 250;
        /// <summary>На сколько мс окно короче с каждым циклом волн.</summary>
        public int WindowStepMsPerCycle = 60;
        public int MinWindowMs = 550;
        /// <summary>Добавка к окну в фазе Мимика (время подумать на развилке).</summary>
        public int MimicExtraMs = 150;
        /// <summary>Добавка к окну в передышке.</summary>
        public int BreatherExtraMs = 100;

        // ---------------- Директор волн (в блоках) ----------------

        /// <summary>Длина спокойной фазы в первом цикле (разминка).</summary>
        public int IntroCalmBlocks = 2;
        public int CalmBlocksMin = 1;
        public int CalmBlocksMax = 2;
        /// <summary>Длина фазы Мимика в первом цикле. 0 — Мимик выключен.</summary>
        public int MimicBlocksStart = 1;
        public int MimicBlocksMax = 1;
        /// <summary>Фаза Мимика удлиняется на блок каждые N циклов.</summary>
        public int MimicGrowEveryCycles = 2;
        public int BreatherBlocks = 1;

        /// <summary>
        /// Правило пощады: сколько последних развилок Мимика (решённых «ПРОЧИТАН»/«ОБМАНУЛ») смотреть.
        /// 0 — пощада выключена.
        /// </summary>
        public int MercyWindowForks = 10;
        /// <summary>
        /// Если среди последних MercyWindowForks развилок угадано СТРОГО больше этой доли, % — Мимик
        /// отступает до конца текущей фазы Мимика (дальше обычная передышка). Лента при этом не меняется.
        /// </summary>
        public int MercyReadPercent = 80;
        /// <summary>
        /// Пощада срабатывает, только если ещё и средняя уверенность Мимика за эти MercyWindowForks развилок
        /// не ниже этой, %. 0 — без условия.
        /// </summary>
        public int MercyMinAvgConfidencePercent = 65;

        // ---------------- Генератор ----------------

        /// <summary>Сколько меток должно быть достижимо С МЕТКИ в спокойной фазе (1 = одна тропа). 0 — без требования.</summary>
        public int CalmTargetsFromMark = 1;
        /// <summary>
        /// Свободные развилки в спокойной фазе: доля меток, с которых достижимо на одну метку больше
        /// (обычно 2), %. Мимик там не предсказывает, но учится — здесь игрок может «прикормить» его привычкой.
        /// </summary>
        public int CalmForkPercent = 30;
        /// <summary>
        /// В фазе Мимика: с каждой метки ровно столько достижимых меток (2 = развилка). Исключение — метки
        /// у края ленты: с них развилка может быть только «в одну сторону», поэтому им разрешена и 1 цель
        /// (так генератор держит долю MimicCrossForkPercent).
        /// </summary>
        public int MimicTargetsFromMark = 2;
        /// <summary>В передышке: 0 — без требования (только гарантия ≥ 1).</summary>
        public int BreatherTargetsFromMark = 0;

        public int CalmMarksMin = 1, CalmMarksMax = 2;
        public int MimicMarksMin = 1, MimicMarksMax = 3;
        public int BreatherMarksMin = 2, BreatherMarksMax = 3;

        /// <summary>
        /// Типы развилок в фазе Мимика: доля развилок «влево/вправо» (одна метка слева, другая справа), %.
        /// Остальные — «длинный/широкий в одну сторону». Генератор держит долю в среднем по ленте.
        /// </summary>
        public int MimicCrossForkPercent = 60;

        // ---------------- Кураж ----------------

        /// <summary>Сколько «ОБМАНУЛ» подряд включают кураж.</summary>
        public int CourageStreak = 4;

        // ---------------- Обучающий Мимик (новый профиль) ----------------

        /// <summary>
        /// Сколько первых развилок Мимика нового профиля (по PlayerProfile.MimicForks за всю жизнь) идут с ОТКРЫТЫМ
        /// прогнозом: WindowInfo.OpenPrediction виден до хода. Без профиля обучения нет.
        /// </summary>
        public int TutorialOpenForks = 2;
        /// <summary>На скольких первых развилках нового профиля «ПРОЧИТАН» мягче.</summary>
        public int TutorialSoftReadForks = 6;
        /// <summary>Штраф «ПРОЧИТАН» на этих развилках, % от ReadPenalty (50 — вдвое меньше).</summary>
        public int TutorialReadPenaltyPercent = 50;
        /// <summary>Длительность куража выбирается равномерно из [Min, Max] мс (детерминированно от seed).</summary>
        public int CourageMinMs = 4000;
        public int CourageMaxMs = 5000;
        /// <summary>Промах/таймаут обнуляет серию «ОБМАНУЛ».</summary>
        public bool CourageStreakResetOnMiss = true;

        // ---------------- Механики (выключатели для уровней) ----------------

        /// <summary>Кураж включён. false — серия «ОБМАНУЛ» считается (очки), но кураж не включается.</summary>
        public bool CourageEnabled = true;
        /// <summary>
        /// «Око»: уверенность Мимика видна до хода (WindowInfo.MimicConfidencePercent, session.MimicConfidencePercent).
        /// false — там 0; сам прогноз и уверенность всё равно пишутся в журнал и раскрываются после окна.
        /// </summary>
        public bool ShowMimicConfidence = true;
        /// <summary>Все прогнозы Мимика открыты до хода (уровни «открытый Мимик»), как обучающие; без бонуса блефа.</summary>
        public bool MimicOpenPredictions = false;
        /// <summary>
        /// Промах сдвигает край ленты дополнительно на длину прыжка (запас Lead уменьшается на 1 при каждом промахе).
        /// Включается на уровнях без энергии, чтобы уровень нельзя было пройти, игнорируя метки.
        /// </summary>
        public bool MissTapeSurge = false;

        // ---------------- Предсказатель ----------------

        /// <summary>Стартовая доля правых ходов (правша), %.</summary>
        public int PriorRightPercent = 60;
        /// <summary>Стартовая доля длинных прыжков (+2 ряда), %.</summary>
        public int PriorLongPercent = 62;
        /// <summary>Сглаживание (псевдосчёт Дирихле) для уровней n-грамм: [0] — униграмма к стартовым весам, [1..3] — контекст 1..3 хода.</summary>
        public int[] GlobalSmoothing = { 6, 6, 8, 10 };
        /// <summary>То же для статистики конкретной пары направлений на развилке. Старшие уровни консервативнее — меньше подгонки под шум.</summary>
        public int[] PairSmoothing = { 3, 6, 10, 14 };
        /// <summary>
        /// Забывание внутри забега: на каждой развилке все счётчики предсказателя умножаются на
        /// PredictorDecayPermille / 1000 (900 = ×0.90, память ≈ 10 последних развилок). 1000 — без забывания.
        /// </summary>
        public int PredictorDecayPermille = 900;
        /// <summary>Забывание на обычном ходе (не развилка, в т.ч. в спокойной фазе), ‰. 1000 — без забывания.</summary>
        public int PredictorMoveDecayPermille = 900;
        /// <summary>
        /// Вес парной статистики (развилки этой пары направлений) относительно глобальной (= 100), %.
        /// 200 — пара может весить вдвое больше глобальной; 100 — поровну.
        /// </summary>
        public int PairWeightPercent = 50;
        /// <summary>
        /// Учить глобальную статистику и на вынужденных ходах (из клетки достижима одна метка). По умолчанию нет:
        /// такой ход задаёт генератор, а не привычка. Ходы с выбором учатся в любой фазе, в т.ч. в спокойной.
        /// </summary>
        public bool PredictorLearnForcedMoves = false;
        /// <summary>Какой процент статистики Мимика из профиля переносится в новый забег (забывание между забегами).</summary>
        public int ProfileCarryOverPercent = 30;

        // ---------------- Очки ----------------

        public int ScorePerRow = 10;
        public int ScorePerHit = 5;
        /// <summary>Очки за «ОБМАНУЛ» × длина серии подряд (1-й ×1, 2-й ×2, ...); «блеф» ещё × BluffScoreMultiplier.</summary>
        public int ScorePerFooled = 25;

        // ---------------- Стиль для «Досье» ----------------

        public int StyleMinMoves = 12;
        public int StyleMinMimicForks = 4;
        /// <summary>Доля стороны/типа прыжка, начиная с которой это «стиль», %.</summary>
        public int StyleDominancePercent = 62;
        public int StyleTricksterPercent = 65;
        public int StyleOpenBookPercent = 65;
        /// <summary>Если ни одно направление не превышает эту долю — «Хаос», %.</summary>
        public int StyleChaosMaxSharePercent = 31;

        public static GameParams CreateDefault() => new GameParams();

        /// <summary>
        /// Значение «мягкого старта» для ряда коня <paramref name="row"/>: <paramref name="soft"/> до SoftStartRows,
        /// затем линейно к <paramref name="normal"/> за SoftStartBlendRows рядов (округление к ближайшему целому,
        /// половина — от soft), дальше <paramref name="normal"/>. Чистая целочисленная функция.
        /// </summary>
        public int SoftStartValue(int row, int soft, int normal)
        {
            if (row >= SoftStartRows + SoftStartBlendRows) return normal;
            if (row < SoftStartRows) return soft;
            long num = (long)(normal - soft) * (row - SoftStartRows);
            long den = SoftStartBlendRows;
            long step = (2 * num + (num >= 0 ? den : -den)) / (2 * den);
            return soft + (int)step;
        }

        /// <summary>
        /// Базовый расход окна на ряду коня <paramref name="row"/> с мягким стартом (без прибавки позднего цикла).
        /// Мягкий старт только смягчает: если WindowCost меньше SoftStartWindowCost, берётся WindowCost.
        /// </summary>
        public int WindowCostAt(int row) => SoftStartValue(row, Math.Min(SoftStartWindowCost, WindowCost), WindowCost);

        /// <summary>Штраф за промах на ряду коня <paramref name="row"/> с мягким стартом (не больше MissPenalty).</summary>
        public int MissPenaltyAt(int row) => SoftStartValue(row, Math.Min(SoftStartMissPenalty, MissPenalty), MissPenalty);

        /// <summary>Забег новичка: профиль сыграл меньше NewbieRuns забегов (runsPlayed &lt; 0 — неизвестно, не новичок).</summary>
        public bool IsNewbieRun(int runsPlayed) => runsPlayed >= 0 && runsPlayed < NewbieRuns;

        public GameParams Clone()
        {
            var c = (GameParams)MemberwiseClone();
            c.GlobalSmoothing = (int[])GlobalSmoothing.Clone();
            c.PairSmoothing = (int[])PairSmoothing.Clone();
            c.FooledGains = (int[])FooledGains.Clone();
            return c;
        }

        /// <summary>Бросает ArgumentException, если параметры несовместимы.</summary>
        public void Validate()
        {
            Require(Columns >= 3 && Columns <= 8, "Columns должен быть 3..8");
            Require(BlockRows >= 2, "BlockRows ≥ 2");
            Require(CalmBlockRows == 0 || CalmBlockRows >= 2, "CalmBlockRows: 0 или ≥ 2");
            Require(BreatherBlockRows == 0 || BreatherBlockRows >= 2, "BreatherBlockRows: 0 или ≥ 2");
            Require(ViewRowsAhead >= 3, "ViewRowsAhead ≥ 3");
            Require(StartLead >= 0 && MaxLead >= StartLead, "0 ≤ StartLead ≤ MaxLead");
            Require(TapeRowsPerWindow >= 0, "TapeRowsPerWindow ≥ 0");
            Require(MaxEnergy > 0 && StartEnergy > 0 && StartEnergy <= MaxEnergy, "0 < StartEnergy ≤ MaxEnergy");
            Require(HitGain >= 0 && MissPenalty >= 0 && WindowCost >= 0 && TimeoutPenalty >= 0 && ReadPenalty >= 0, "энергетические параметры ≥ 0");
            Require(FooledGains != null && FooledGains.Length >= 1, "FooledGains: хотя бы одно значение");
            foreach (int g in FooledGains) Require(g >= 0, "FooledGains ≥ 0");
            Require(WindowCostIncreaseFromCycle >= 0 && WindowCostIncrease >= 0, "рост расхода окна ≥ 0");
            Require(SoftStartRows >= 0 && SoftStartBlendRows >= 0 && SoftStartWindowCost >= 0 && SoftStartMissPenalty >= 0, "мягкий старт: параметры ≥ 0");
            Require(NewbieRuns >= 0 && NewbieReadPenalty >= 0, "новичок: NewbieRuns ≥ 0, NewbieReadPenalty ≥ 0");
            Require(BluffConfidencePercent >= 0 && BluffConfidencePercent <= 101 && BluffBonusEnergy >= 0 && BluffScoreMultiplier >= 1, "параметры блефа (101 — блеф выключен)");
            Require(MercyMinAvgConfidencePercent >= 0 && MercyMinAvgConfidencePercent <= 100, "MercyMinAvgConfidencePercent 0..100");
            Require(MinWindowMs >= 50 && BaseWindowMs >= MinWindowMs, "50 ≤ MinWindowMs ≤ BaseWindowMs");
            Require(JumpDurationMs >= 0, "JumpDurationMs ≥ 0");
            Require(TutorialOpenForks >= 0 && TutorialSoftReadForks >= 0 && TutorialReadPenaltyPercent >= 0 && TutorialReadPenaltyPercent <= 100, "параметры обучения");
            Require(WindowStepMsPerCycle >= 0 && MimicExtraMs >= 0 && BreatherExtraMs >= 0, "добавки к окну ≥ 0");
            Require(IntroCalmBlocks >= 0 && CalmBlocksMin >= 0 && CalmBlocksMax >= CalmBlocksMin, "блоки спокойной фазы");
            Require(MimicBlocksStart >= 0 && MimicBlocksMax >= MimicBlocksStart && MimicGrowEveryCycles >= 0, "блоки фазы Мимика");
            Require(BreatherBlocks >= 0, "BreatherBlocks ≥ 0");
            Require(MercyWindowForks >= 0 && MercyReadPercent >= 0 && MercyReadPercent <= 100, "пощада: MercyWindowForks ≥ 0, MercyReadPercent 0..100");
            Require(CalmBlocksMin + MimicBlocksStart + BreatherBlocks >= 1 && IntroCalmBlocks + MimicBlocksStart + BreatherBlocks >= 1, "цикл волн не может быть пустым");
            Require(CalmTargetsFromMark >= 0 && MimicTargetsFromMark >= 0 && BreatherTargetsFromMark >= 0, "цели генератора ≥ 0");
            Require(CalmMarksMin >= 0 && CalmMarksMax >= CalmMarksMin && MimicMarksMin >= 0 && MimicMarksMax >= MimicMarksMin && BreatherMarksMin >= 0 && BreatherMarksMax >= BreatherMarksMin, "диапазоны меток в ряду");
            Require(CalmForkPercent >= 0 && CalmForkPercent <= 100, "CalmForkPercent 0..100");
            Require(MimicCrossForkPercent >= 0 && MimicCrossForkPercent <= 100, "MimicCrossForkPercent 0..100");
            Require(CourageStreak >= 1 && CourageMinMs >= 0 && CourageMaxMs >= CourageMinMs, "параметры куража");
            Require(PriorRightPercent > 0 && PriorRightPercent < 100 && PriorLongPercent > 0 && PriorLongPercent < 100, "стартовые веса 1..99%");
            Require(GlobalSmoothing != null && GlobalSmoothing.Length == 4 && PairSmoothing != null && PairSmoothing.Length == 4, "сглаживание: по 4 уровня");
            foreach (int k in GlobalSmoothing) Require(k >= 1, "сглаживание ≥ 1");
            foreach (int k in PairSmoothing) Require(k >= 1, "сглаживание ≥ 1");
            Require(PredictorDecayPermille >= 1 && PredictorDecayPermille <= 1000, "PredictorDecayPermille 1..1000");
            Require(PredictorMoveDecayPermille >= 1 && PredictorMoveDecayPermille <= 1000, "PredictorMoveDecayPermille 1..1000");
            Require(PairWeightPercent >= 0 && PairWeightPercent <= 10000, "PairWeightPercent 0..10000");
            Require(ProfileCarryOverPercent >= 0 && ProfileCarryOverPercent <= 100, "ProfileCarryOverPercent 0..100");
        }

        private static void Require(bool ok, string message)
        {
            if (!ok) throw new ArgumentException("GameParams: " + message);
        }
    }
}
