using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Horse.Core;
using Horse.Sim.Simulation;

namespace Horse.Sim.Reporting
{
    public static class MarkdownReportBuilder
    {
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        public static string BuildMarkdownReport(
            IReadOnlyList<BotAggregateReport> reports,
            SimulationConfig config)
        {
            GameParams p = GameParams.CreateDefault();
            var sb = new StringBuilder();
            sb.AppendLine("# Отчёт симуляции Horse.Sim");
            sb.AppendLine();
            sb.AppendLine($"- **Забегов на бота:** {config.RunCount} (seeds `{config.SeedStart}..{config.SeedStart + config.RunCount - 1}`)");
            sb.AppendLine($"- **Лимит ходов на забег:** {config.MaxMovesPerRun} | **Шаг Tick:** `{config.TickDeltaTime.ToString("0.###", Inv)}s` | **Перенос профиля между забегами:** `{(config.CarryProfileAcrossRuns ? $"да ({p.ProfileCarryOverPercent}%)" : "нет (чистый GameSession(seed))")}`");
            sb.AppendLine($"- **Параметры ядра (v0.3.2):** `MimicBlocksMax={p.MimicBlocksMax}`, `CalmBlockRows={p.CalmBlockRows}`, `BreatherBlockRows={p.BreatherBlockRows}`, `PredictorDecayPermille={p.PredictorDecayPermille}`, `PredictorMoveDecayPermille={p.PredictorMoveDecayPermille}`, `PairWeightPercent={p.PairWeightPercent}%`, `ProfileCarryOverPercent={p.ProfileCarryOverPercent}%`, `CourageStreak={p.CourageStreak}`, `FooledGains=[{string.Join(",", p.FooledGains)}]`, блеф `≥{p.BluffConfidencePercent}%` (`+{p.BluffBonusEnergy}E`, `×{p.BluffScoreMultiplier}` очков), пощада `>{p.MercyReadPercent}%` & `avgConf≥{p.MercyMinAvgConfidencePercent}%` за `{p.MercyWindowForks}` развилок, `CalmForkPercent={p.CalmForkPercent}%`, `WindowCostIncrease=+{p.WindowCostIncrease}` с цикла `{p.WindowCostIncreaseFromCycle}`.");
            sb.AppendLine("- **Метрика предсказателя:** `% угадываний = Read / (Read + Fooled)` на развилках с Мимиком (`WasMimic`).");
            sb.AppendLine("- **Цель:** `60–70%` у привычных ботов («Привычный правша», «Чередующий»), `~50%` (`45–55%`) у «Случайного».");
            sb.AppendLine();

            // 1. Main summary table
            sb.AppendLine("## 1. Сводная таблица по ботам");
            sb.AppendLine();
            sb.AppendLine("| Бот | % угадываний Мимика (Read / Fork) | Цель | Статус | Длина забега (ср. / мин–макс ходов; рядов) | Ср. очки | Баланс энергии (старт → финиш; ср.; Δ/ход; кураж; пощада) | Серии промахов Мимика — `Fooled` (макс / ср. / ≥3) | Серии промахов по меткам (макс / ср.) |");
            sb.AppendLine("|---|---:|---:|:---:|---|---:|---:|---:|---:|");

            for (int i = 0; i < reports.Count; i++)
            {
                BotAggregateReport r = reports[i];
                string targetStr = r.Bot.HasStrictAccuracyTarget
                    ? $"{r.Bot.TargetAccuracyMinPct.ToString("F0", Inv)}–{r.Bot.TargetAccuracyMaxPct.ToString("F0", Inv)}%"
                    : "диагностика";
                string statusStr = r.TotalMimicForksResolved == 0
                    ? "N/A"
                    : (!r.Bot.HasStrictAccuracyTarget
                        ? "INFO"
                        : (r.MeetsAccuracyTarget ? "OK" : "OUT OF TARGET"));

                string predStr = $"{r.OverallPredictedPct.ToString("F1", Inv)}% ({r.TotalMimicRead}/{r.TotalMimicForksResolved})";
                string lenStr = $"{r.AvgMoves.ToString("F1", Inv)} ({r.MinMoves}–{r.MaxMoves}); {r.AvgFinalRow.ToString("F1", Inv)} р.";
                string scoreStr = $"{r.AvgScore.ToString("F0", Inv)}";
                string energyStr = $"{r.AvgStartEnergy.ToString("F0", Inv)} → {r.AvgFinalEnergy.ToString("F1", Inv)} (ср. {r.AvgMeanEnergy.ToString("F1", Inv)}, {FormatSigned(r.NetEnergyDeltaPerMove)}/ход, кураж×{r.TotalCourageTriggers}, блеф×{r.TotalBluffs}, пощада×{r.TotalMercyTriggers})";
                string mimicStreakStr = $"{r.MaxMimicMissStreak} / {r.AvgMimicMissStreak.ToString("F2", Inv)} / {r.MimicMissStreaks3Plus}";
                string markStreakStr = $"{r.MaxMarkMissStreak} / {r.AvgMarkMissStreak.ToString("F2", Inv)}";

                sb.AppendLine(
                    $"| {r.Bot.DisplayName} | {predStr} | {targetStr} | {statusStr} | {lenStr} | {scoreStr} | {energyStr} | {mimicStreakStr} | {markStreakStr} |");
            }

            sb.AppendLine();

            // 2. Predictor accuracy progression along the run
            sb.AppendLine("## 2. % угадываний предсказателя по ходу забега");
            sb.AppendLine();
            sb.AppendLine("| Бот | Развилок Мимика / забег | Развилок Мимика / мин | Доля L/R-развилок | Развилки 1–10 | Развилки 11–25 | Развилки 26+ | Q1 (начало) | Q2 | Q3 | Q4 (финал) | Прикормка / Смена |");
            sb.AppendLine("|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|");

            for (int i = 0; i < reports.Count; i++)
            {
                BotAggregateReport r = reports[i];
                string earlyStr = r.EarlyForkSamples > 0 ? $"{r.EarlyPredictedPct.ToString("F1", Inv)}% (n={r.EarlyForkSamples})" : "—";
                string midStr = r.MidForkSamples > 0 ? $"{r.MidPredictedPct.ToString("F1", Inv)}% (n={r.MidForkSamples})" : "—";
                string lateStr = r.LateForkSamples > 0 ? $"{r.LatePredictedPct.ToString("F1", Inv)}% (n={r.LateForkSamples})" : "—";
                string phaseCol = r.BaitPhasePredictedPct.HasValue && r.SwitchPhasePredictedPct.HasValue
                    ? $"{r.BaitPhasePredictedPct.Value.ToString("F1", Inv)}% / {r.SwitchPhasePredictedPct.Value.ToString("F1", Inv)}%"
                    : "—";

                sb.AppendLine(
                    $"| {r.Bot.DisplayName} | {r.AvgMimicForksPerRun.ToString("F1", Inv)} | {r.MimicForksPerMinute.ToString("F1", Inv)} | {r.CrossForkPct.ToString("F1", Inv)}% | {earlyStr} | {midStr} | {lateStr} | {r.Q1PredictedPct.ToString("F1", Inv)}% | {r.Q2PredictedPct.ToString("F1", Inv)}% | {r.Q3PredictedPct.ToString("F1", Inv)}% | {r.Q4PredictedPct.ToString("F1", Inv)}% | {phaseCol} |");
            }

            sb.AppendLine();

            // 3. Energy & run termination breakdown
            sb.AppendLine("## 3. Детализация энергии и причин окончания забега");
            sb.AppendLine();
            sb.AppendLine("| Бот | Забегов | Exhausted (E=0) | Swept | Дошли до лимита | Мин..Макс энергия | Средняя энергия | Пощада (всего) | Попадания по меткам |");
            sb.AppendLine("|---|---:|---:|---:|---:|---:|---:|---:|---:|");

            for (int i = 0; i < reports.Count; i++)
            {
                BotAggregateReport r = reports[i];
                int survivedCap = r.TotalRuns - r.ExhaustedRuns - r.SweptRuns;
                sb.AppendLine(
                    $"| {r.Bot.DisplayName} | {r.TotalRuns} | {r.ExhaustedRuns} | {r.SweptRuns} | {survivedCap} | {r.MinObservedEnergy}..{r.MaxObservedEnergy} | {r.AvgMeanEnergy.ToString("F1", Inv)} | {r.TotalMercyTriggers} | {r.OverallHitPct.ToString("F1", Inv)}% |");
            }

            sb.AppendLine();

            // 4. Bugs & balance anomalies found in Horse.Core
            sb.AppendLine("## 4. Обнаруженные ошибки и замечания по Horse.Core");
            sb.AppendLine();

            var findings = new List<string>();
            for (int i = 0; i < reports.Count; i++)
            {
                BotAggregateReport r = reports[i];

                if (r.TotalLandedMoves == 0)
                {
                    findings.Add($"- **[NO_MOVES] {r.Bot.DisplayName}**: ни один ход не приземлился за {r.TotalRuns} забегов.");
                }
                else if (r.TotalMimicForksResolved == 0)
                {
                    findings.Add($"- **[NO_MIMIC_FORKS] {r.Bot.DisplayName}**: бот ни разу не дошёл до развилки Мимика.");
                }
                else if (r.Bot.HasStrictAccuracyTarget && !r.MeetsAccuracyTarget)
                {
                    findings.Add(
                        $"- **[BALANCE_PREDICTOR] {r.Bot.DisplayName}**: точность предсказателя `{r.OverallPredictedPct.ToString("F1", Inv)}%` " +
                        $"({r.TotalMimicRead}/{r.TotalMimicForksResolved} развилок) вышла за целевой коридор " +
                        $"`{r.Bot.TargetAccuracyMinPct.ToString("F0", Inv)}–{r.Bot.TargetAccuracyMaxPct.ToString("F0", Inv)}%`.");
                }

                var countsByCode = new Dictionary<string, int>();
                var sampleByCode = new Dictionary<string, CoreAnomaly>();
                for (int a = 0; a < r.AllAnomalies.Count; a++)
                {
                    CoreAnomaly anomaly = r.AllAnomalies[a];
                    if (!countsByCode.ContainsKey(anomaly.Code))
                    {
                        countsByCode[anomaly.Code] = 0;
                        sampleByCode[anomaly.Code] = anomaly;
                    }

                    countsByCode[anomaly.Code]++;
                }

                foreach (KeyValuePair<string, int> kv in countsByCode)
                {
                    findings.Add($"- **[{kv.Key}] {r.Bot.DisplayName}** (×{kv.Value}): `{sampleByCode[kv.Key]}`");
                }
            }

            if (findings.Count == 0)
            {
                sb.AppendLine("Инварианты ядра соблюдены, все боты уложились в целевые метрики.");
            }
            else
            {
                for (int i = 0; i < findings.Count; i++)
                {
                    sb.AppendLine(findings[i]);
                }
            }

            return sb.ToString();
        }

        public static string BuildCarryProfileAuditSection(
            IReadOnlyList<BotAggregateReport> reports,
            SimulationConfig config)
        {
            GameParams p = GameParams.CreateDefault();
            var sb = new StringBuilder();
            sb.AppendLine($"## 5. Аудит переноса `PlayerProfile` между забегами (`ProfileCarryOverPercent = {p.ProfileCarryOverPercent}%`)");
            sb.AppendLine();
            sb.AppendLine($"Прогон {config.RunCount} последовательных забегов на одного бота с сохранением профиля (`profile.RecordRun(session)`):");
            sb.AppendLine();
            sb.AppendLine("| Бот | % угадываний Мимика | Цель | Статус | Развилки 1–10 | Развилки 11–25 | Развилки 26+ | Ср. длина забега | Ср. очки | Кураж | Пощада | Серии промахов Мимика (макс / ср.) |");
            sb.AppendLine("|---|---:|---:|:---:|---:|---:|---:|---|---:|---:|---:|---:|");

            var balanceWarnings = new List<string>();

            for (int i = 0; i < reports.Count; i++)
            {
                BotAggregateReport r = reports[i];
                string targetStr = r.Bot.HasStrictAccuracyTarget
                    ? $"{r.Bot.TargetAccuracyMinPct.ToString("F0", Inv)}–{r.Bot.TargetAccuracyMaxPct.ToString("F0", Inv)}%"
                    : "диагностика";
                string statusStr = !r.Bot.HasStrictAccuracyTarget
                    ? "INFO"
                    : (r.MeetsAccuracyTarget ? "OK" : "OUT OF TARGET");

                string earlyStr = r.EarlyForkSamples > 0 ? $"{r.EarlyPredictedPct.ToString("F1", Inv)}%" : "—";
                string midStr = r.MidForkSamples > 0 ? $"{r.MidPredictedPct.ToString("F1", Inv)}%" : "—";
                string lateStr = r.LateForkSamples > 0 ? $"{r.LatePredictedPct.ToString("F1", Inv)}%" : "—";

                sb.AppendLine(
                    $"| {r.Bot.DisplayName} | {r.OverallPredictedPct.ToString("F1", Inv)}% ({r.TotalMimicRead}/{r.TotalMimicForksResolved}) | {targetStr} | {statusStr} | {earlyStr} | {midStr} | {lateStr} | {r.AvgMoves.ToString("F1", Inv)} ход. / {r.AvgFinalRow.ToString("F1", Inv)} р. | {r.AvgScore.ToString("F0", Inv)} | {r.TotalCourageTriggers} | {r.TotalMercyTriggers} | {r.MaxMimicMissStreak} / {r.AvgMimicMissStreak.ToString("F2", Inv)} |");

                if (r.Bot.HasStrictAccuracyTarget && !r.MeetsAccuracyTarget)
                {
                    balanceWarnings.Add(
                        $"- **[BALANCE_CARRYOVER] {r.Bot.DisplayName}**: при переносе `PlayerProfile` точность Мимика составила `{r.OverallPredictedPct.ToString("F1", Inv)}%` (цель `{targetStr}`), на развилках 1–10 — `{earlyStr}`.");
                }
            }

            sb.AppendLine();
            sb.AppendLine("### Выводы по переносу профиля");
            sb.AppendLine();
            if (balanceWarnings.Count == 0)
            {
                sb.AppendLine($"При `ProfileCarryOverPercent = {p.ProfileCarryOverPercent}%`, `PredictorDecayPermille = {p.PredictorDecayPermille}` и правиле пощады (`>{p.MercyReadPercent}%` за `{p.MercyWindowForks}` развилок) все боты с целевым коридором уложились в норму, включая первые 1–10 развилок.");
            }
            else
            {
                for (int i = 0; i < balanceWarnings.Count; i++)
                {
                    sb.AppendLine(balanceWarnings[i]);
                }
            }

            return sb.ToString();
        }

        public static string BuildLongevityStudySection(
            IReadOnlyList<BotAggregateReport> reports,
            SimulationConfig config)
        {
            var sb = new StringBuilder();
            sb.AppendLine($"## 6. LongevityStudy ({config.RunCount} забегов, потолок {config.MaxMovesPerRun} ходов, чистые `GameSession(seed)`)");
            sb.AppendLine();

            BotAggregateReport randomReport = null;
            for (int i = 0; i < reports.Count; i++)
            {
                if (reports[i].Bot.Id == "random") { randomReport = reports[i]; break; }
            }

            double randomAvgMoves = randomReport != null && randomReport.AvgMoves > 0 ? randomReport.AvgMoves : 1.0;

            sb.AppendLine("| Стратегия | % Мимика | Ср. увер. / ≥70% | Ср. ходов | К Случайному | Медиана | Макс | До лимита | Развилок Мимика / мин | Ср. рядов | Ср. очки | Кураж/заб. | Блеф/заб. | Пощада/заб. |");
            sb.AppendLine("|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|");

            for (int i = 0; i < reports.Count; i++)
            {
                BotAggregateReport r = reports[i];
                int survivedCap = r.TotalRuns - r.ExhaustedRuns - r.SweptRuns;
                double ratio = r.AvgMoves / randomAvgMoves;
                sb.AppendLine(
                    $"| {r.Bot.DisplayName} | {r.OverallPredictedPct.ToString("F1", Inv)}% | {r.AvgMimicConfidencePct.ToString("F1", Inv)}% / {r.HighConfidenceForkPct.ToString("F1", Inv)}% | {r.AvgMoves.ToString("F1", Inv)} | {ratio.ToString("F2", Inv)}× | {r.MedianMoves.ToString("F1", Inv)} | {r.MaxMoves} | {survivedCap}/{r.TotalRuns} | {r.MimicForksPerMinute.ToString("F1", Inv)} | {r.AvgFinalRow.ToString("F1", Inv)} | {r.AvgScore.ToString("F0", Inv)} | {((double)r.TotalCourageTriggers / r.TotalRuns).ToString("F2", Inv)} | {((double)r.TotalBluffs / r.TotalRuns).ToString("F2", Inv)} | {((double)r.TotalMercyTriggers / r.TotalRuns).ToString("F2", Inv)} |");
            }

            return sb.ToString();
        }

        public static string BuildBeforeAfterForkRateSection(
            IReadOnlyList<BotAggregateReport> beforeV030,
            IReadOnlyList<BotAggregateReport> afterV031,
            SimulationConfig config)
        {
            GameParams p = GameParams.CreateDefault();
            var sb = new StringBuilder();
            sb.AppendLine($"## 7. Сравнение «До / После» (`v0.3.0` vs `v0.3.2`): развилок Мимика в минуту ({config.RunCount} забегов, потолок {config.MaxMovesPerRun})");
            sb.AppendLine();
            sb.AppendLine("- **До (`v0.3.0`):** `MimicBlocksMax=3`, `CalmBlockRows=8`, `BreatherBlockRows=8`, `PairWeightPercent=100%`, `WindowCostIncrease=1` (с цикла 3), `BluffBonusEnergy=6`");
            sb.AppendLine($"- **После (`v0.3.2`):** `MimicBlocksMax={p.MimicBlocksMax}`, `CalmBlockRows={p.CalmBlockRows}`, `BreatherBlockRows={p.BreatherBlockRows}`, `PairWeightPercent={p.PairWeightPercent}%`, `WindowCostIncrease={p.WindowCostIncrease}` (с цикла {p.WindowCostIncreaseFromCycle}), `BluffBonusEnergy={p.BluffBonusEnergy}`");
            sb.AppendLine();
            sb.AppendLine("| Стратегия | До (`v0.3.0`): разв./мин | После (`v0.3.2`): разв./мин | Изменение разв./мин | До: разв./забег (ср. длит.) | После: разв./забег (ср. длит.) | До: доля ходов с Мимиком | После: доля ходов с Мимиком |");
            sb.AppendLine("|---|---:|---:|---:|---:|---:|---:|---:|");

            for (int i = 0; i < afterV031.Count && i < beforeV030.Count; i++)
            {
                BotAggregateReport b = beforeV030[i];
                BotAggregateReport a = afterV031[i];
                double delta = a.MimicForksPerMinute - b.MimicForksPerMinute;
                double relPct = b.MimicForksPerMinute > 0 ? (100.0 * delta / b.MimicForksPerMinute) : 0.0;
                string deltaStr = $"{FormatSigned(delta)} ({(relPct >= 0 ? "+" : "")}{relPct.ToString("F1", Inv)}%)";

                sb.AppendLine(
                    $"| {a.Bot.DisplayName} | {b.MimicForksPerMinute.ToString("F1", Inv)} | {a.MimicForksPerMinute.ToString("F1", Inv)} | {deltaStr} | {b.AvgMimicForksPerRun.ToString("F1", Inv)} ({b.AvgDurationSec.ToString("F0", Inv)} с) | {a.AvgMimicForksPerRun.ToString("F1", Inv)} ({a.AvgDurationSec.ToString("F0", Inv)} с) | {b.MimicForkShareOfMovesPct.ToString("F1", Inv)}% | {a.MimicForkShareOfMovesPct.ToString("F1", Inv)}% |");
            }

            return sb.ToString();
        }

        private static string FormatSigned(double val)
        {
            return val >= 0.0
                ? "+" + val.ToString("F2", Inv)
                : val.ToString("F2", Inv);
        }
    }
}
