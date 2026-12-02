using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Horse.Core.Tests
{
    /// <summary>Уровни (LevelDefinition, LevelResult), прогресс игрока и данные главы 1.</summary>
    internal static partial class Program
    {
        private static LevelDefinition TestLevel(string id = "t-01", int goal = 40, LevelMechanics mechanics = null, int seed = 5)
        {
            return new LevelDefinition
            {
                Id = id, Title = "тест", Seed = seed, GoalRow = goal,
                Mechanics = mechanics ?? new LevelMechanics(),
                StarScores = new[] { 0, 100, 200 }, StarBluffs = new[] { 0, 0, 2 },
            };
        }

        private static void LevelJson()
        {
            List<LevelDefinition> chapter = LevelCatalog.Chapter1();
            foreach (LevelDefinition l in chapter)
            {
                string json = l.ToJson();
                Eq(json, LevelDefinition.FromJson(json).ToJson(), "уровень " + l.Id + " туда-обратно");
            }
            string all = LevelDefinition.ListToJson(chapter);
            List<LevelDefinition> back = LevelDefinition.ListFromJson(all);
            Eq(chapter.Count, back.Count, "глава туда-обратно");
            Eq(all, LevelDefinition.ListToJson(back), "глава: тот же JSON");
            Eq(LevelDefinition.ListToJson(LevelCatalog.Chapter1(), false), LevelDefinition.ListToJson(LevelCatalog.Chapter1(), false), "каталог детерминирован");

            // умолчания: отсутствующее поле ≠ 0
            LevelDefinition d = LevelDefinition.FromJson("{\"id\": \"x\"}");
            Check(d.Columns == 5 && d.GoalType == LevelGoalType.ReachRow && d.GoalRow == 60 && d.GoalMarks == 10 && d.StartEnergy == null, "умолчания: ширина, цель, энергия из параметров");
            Check(d.Mechanics.Energy && d.Mechanics.Mimic == MimicMode.Sealed && d.Mechanics.EyeAndBluff && d.Mechanics.Courage, "умолчания механик");
            Check(d.Tempo.BaseWindowMs == null && d.Director.MimicBlocks == null, "умолчания темпа и директора — из GameParams");
            Check(d.StarScores.SequenceEqual(new[] { 0, 0, 0 }), "звёзды по умолчанию");
            LevelDefinition cm = LevelDefinition.FromJson("{\"id\": \"m\", \"goalType\": \"collectMarks\", \"goalMarks\": 12}");
            Check(cm.GoalType == LevelGoalType.CollectMarks && cm.GoalMarks == 12 && cm.GoalTarget == 12, "CollectMarks из JSON без учёта регистра");
            Check(cm.ToJson(false).Contains("\"goalType\":\"CollectMarks\"") && cm.ToJson(false).Contains("\"goalMarks\":12"), "CollectMarks в JSON");
            LevelDefinition t = LevelDefinition.FromJson("{\"id\": \"x\", \"tempo\": {\"baseWindowMs\": 700, \"minWindowMs\": 0}, \"mechanics\": {\"mimic\": \"open\"}}");
            Check(t.Tempo.BaseWindowMs == 700 && t.Tempo.WindowStepMsPerCycle == null, "поле темпа есть / нет");
            Eq(MimicMode.Open, t.Mechanics.Mimic, "режим Мимика без учёта регистра");
            Check(t.ToJson(false).Contains("\"minWindowMs\":0") && !t.ToJson(false).Contains("windowStepMsPerCycle"), "null не пишется, 0 пишется");

            Throws<FormatException>(() => LevelDefinition.FromJson("{\"id\": \"x\", \"goalType\": \"Survive\"}"), "неизвестный тип цели");
            Throws<ArgumentException>(() => LevelDefinition.FromJson("{\"id\": \"x\", \"goalType\": \"CollectMarks\", \"goalMarks\": 0}"), "goalMarks = 0");
            Throws<FormatException>(() => LevelDefinition.FromJson("{\"id\": \"x\", \"mechanics\": {\"mimic\": \"Maybe\"}}"), "неизвестный режим Мимика");
            Throws<FormatException>(() => LevelDefinition.FromJson("[1]"), "не объект");
            Throws<FormatException>(() => LevelDefinition.ListFromJson("{}"), "глава — не массив");
            Throws<ArgumentException>(() => LevelDefinition.FromJson("{\"id\": \"x\", \"columns\": 9}"), "ширина 9");
            Throws<ArgumentException>(() => LevelDefinition.FromJson("{\"id\": \"x\", \"startEnergy\": 0}"), "стартовая энергия 0");
            Throws<ArgumentException>(() => LevelDefinition.FromJson("{\"id\": \"x\", \"stars\": {\"score\": [1, 2]}}"), "два порога вместо трёх");
            Throws<ArgumentException>(() => LevelDefinition.FromJson("{\"title\": \"без id\"}"), "пустой id");
        }

        private static void LevelMechanicsMapping()
        {
            // перенос темпа, директора, ширины, энергии; остальное — из базовых параметров
            var lv = TestLevel();
            lv.Columns = 7; lv.StartEnergy = 45;
            lv.Tempo = new LevelTempo { BaseWindowMs = 700, MinWindowMs = 500, WindowStepMsPerCycle = 40 };
            lv.Director = new LevelDirector { IntroCalmBlocks = 1, MimicBlocks = 2, BreatherBlocks = 2 };
            var baseP = GameParams.CreateDefault(); baseP.HitGain = 7;
            GameParams p = lv.ApplyTo(baseP);
            Check(p.Columns == 7 && p.StartEnergy == 45 && p.HitGain == 7, "ширина, энергия, база");
            Check(p.BaseWindowMs == 700 && p.MinWindowMs == 500 && p.WindowStepMsPerCycle == 40, "темп");
            Check(p.IntroCalmBlocks == 1 && p.MimicBlocksStart == 2 && p.MimicBlocksMax == 2 && p.BreatherBlocks == 2, "директор (MimicBlocksMax подтянут)");
            Eq(7, baseP.HitGain, "база не изменена");
            Eq(GameParams.CreateDefault().BaseWindowMs, baseP.BaseWindowMs, "база не изменена (темп)");

            // энергия выключена: энергия стоит, не кончается, окна ничего не стоят; промах сдвигает ленту (MissTapeSurge)
            var noEnergy = TestLevel(goal: 200, mechanics: new LevelMechanics { Energy = false, Mimic = MimicMode.Sealed });
            Check(noEnergy.ApplyTo().MissTapeSurge, "без энергии включается MissTapeSurge");
            GameSession s = noEnergy.CreateSession(new PlayerProfile());
            s.OnWindowStarted += w => Check(w.WindowCost == 0 && w.MissPenalty == 0 && w.ReadPenalty == 0, "окно без энергии бесплатно");
            s.OnMoved += m => Eq(0, m.EnergyDelta, "энергия не меняется");
            Play(s, SloppyBot(3, 8), maxSeconds: 300);
            Eq(GameOverReason.LevelComplete, s.Summary.Reason, "без энергии уровень проходится при игре по меткам");
            Eq(60, s.Summary.FinalEnergy, "энергия на старте и в конце");
            Check(s.Summary.Misses > 0, "промахи были, но энергия не менялась");

            // Мимик выключен: фазы Мимика нет, журнал пуст
            var noMimic = TestLevel(goal: 150, mechanics: new LevelMechanics { Mimic = MimicMode.Off });
            GameParams pm = noMimic.ApplyTo();
            var dir = new WaveDirector(noMimic.Seed, pm);
            for (int row = 0; row < 2000; row++) Check(dir.GetPhase(row) != WavePhase.Mimic, "ряд " + row + " в фазе Мимика");
            s = noMimic.CreateSession();
            Play(s, MarkBot(2), maxSeconds: 200);
            Eq(0, s.Journal.Count, "без Мимика нет прогнозов");

            // открытый Мимик: все прогнозы видны до хода, обход — без блефа
            var open = TestLevel(goal: 300, mechanics: new LevelMechanics { Mimic = MimicMode.Open }, seed: 21);
            s = open.CreateSession();
            int openForks = 0;
            s.OnWindowStarted += w => { if (w.IsMimic) { Check(w.IsOpenPrediction, "прогноз открыт"); openForks++; } };
            s.OnMoved += m => Check(!m.IsBluff, "открытый прогноз — не блеф");
            Play(s, FoolBot(3), maxSeconds: 300);
            Check(openForks >= 10, "развилок с открытым прогнозом: " + openForks);

            // Око и Блеф: выключены — уверенность до хода скрыта (в журнале есть), блефов нет
            var blind = TestLevel(goal: 300, mechanics: new LevelMechanics { EyeAndBluff = false }, seed: 21);
            var eye = TestLevel(goal: 300, mechanics: new LevelMechanics { EyeAndBluff = true }, seed: 21);
            s = blind.CreateSession();
            int hidden = 0;
            s.OnWindowStarted += w => { if (w.IsMimic) { Eq(0, w.MimicConfidencePercent, "уверенность скрыта"); Eq(0, s.MimicConfidencePercent, "и в сессии"); hidden++; } };
            s.OnMoved += m => { if (m.WasMimic) Check(s.Journal.Last.ConfidencePercent >= 50, "журнал раскрывает уверенность"); };
            Play(s, FoolBot(3), maxSeconds: 300);
            Check(hidden >= 10, "развилок: " + hidden);
            Eq(0, s.Summary.BluffCount, "без Ока блефов нет");
            GameSession withEye = eye.CreateSession();
            Play(withEye, FoolBot(3), maxSeconds: 300);
            Check(withEye.Summary.BluffCount > 0, "с Оком блефы есть: " + withEye.Summary.BluffCount);

            // кураж выключен: серия считается, кураж не включается
            var calm = TestLevel(goal: 300, mechanics: new LevelMechanics { Courage = false }, seed: 21);
            s = calm.CreateSession();
            s.OnCourageChanged += _ => throw new Exception("кураж выключен");
            Play(s, FoolBot(3), maxSeconds: 300);
            Check(s.Summary.CourageCount == 0 && s.Summary.BestFooledStreak >= 4, "серия " + s.Summary.BestFooledStreak + ", куражей " + s.Summary.CourageCount);
        }

        private static void LevelCompletion()
        {
            var lv = TestLevel(goal: 30, mechanics: new LevelMechanics { Energy = false, Mimic = MimicMode.Off });
            GameSession s = lv.CreateSession();
            Check(s.IsLevel && s.GoalRow == 30 && s.Level.Id == "t-01" && s.LevelResult == null, "уровень до старта");
            var events = new List<string>();
            LevelResult fired = null;
            s.OnMoved += m => events.Add("M");
            s.OnLevelComplete += r => { events.Add("L"); fired = r; Eq(SessionState.GameOver, s.State, "состояние в OnLevelComplete"); };
            s.OnGameOver += g => events.Add("G");
            Play(s, MarkBot(1));
            string order = string.Concat(events);
            Check(order.EndsWith("MLG") && order.Count(c => c == 'L') == 1 && order.Count(c => c == 'G') == 1, "порядок событий: " + order.Substring(Math.Max(0, order.Length - 5)));
            LevelResult r0 = s.LevelResult;
            Check(ReferenceEquals(fired, r0), "событие и свойство — один итог");
            Eq(GameOverReason.LevelComplete, s.Summary.Reason, "причина");
            Check(r0.Completed && r0.Distance >= 30 && r0.Distance <= 32 && r0.GoalRow == 30 && r0.LevelId == "t-01", "итог: " + r0);
            Eq(lv.CountStars(true, r0.Score, r0.BluffCount), r0.Stars, "звёзды по порогам");
            Check(r0.Score == s.Summary.Score && r0.DurationMs == s.Summary.DurationMs && r0.BluffCount == s.Summary.BluffCount && r0.GuessedPercent == s.Summary.GuessedPercent, "итог = сводка");
            Check(s.Summary.LevelId == "t-01" && s.Summary.ToJson(false).Contains("\"levelId\":\"t-01\""), "id уровня в сводке");
            Check(r0.ToJson(false).Contains("\"completed\":true"), "JSON итога");
            Check(!s.TryMove(JumpDir.LongLeft).Landed, "после прохождения ходов нет");

            // звёзды: по порядку, третья — с блефами
            Eq(0, lv.CountStars(false, 999, 9), "не пройден — 0");
            Eq(1, lv.CountStars(true, 50, 0), "1 звезда");
            Eq(2, lv.CountStars(true, 150, 0), "2 звезды");
            Eq(2, lv.CountStars(true, 250, 1), "3-й не хватает блефов");
            Eq(3, lv.CountStars(true, 250, 2), "3 звезды");
            Eq(1, lv.CountStars(true, 50, 5), "блефы без очков не дают звёзд");

            // неудача: энергия кончилась — итог есть, события нет
            var hard = TestLevel(goal: 500, mechanics: new LevelMechanics { Mimic = MimicMode.Off });
            s = hard.CreateSession();
            bool any = false;
            s.OnLevelComplete += _ => any = true;
            Play(s, MissBot(5));
            Check(!any && s.LevelResult != null && !s.LevelResult.Completed && s.LevelResult.Stars == 0, "неудача без OnLevelComplete");
            Eq(GameOverReason.Exhausted, s.LevelResult.Reason, "причина неудачи");

            // Quit
            s = hard.CreateSession(); s.Start(); s.Quit();
            Eq(GameOverReason.Quit, s.LevelResult.Reason, "выход");

            // цель важнее нуля энергии: последний прыжок до цели при 1 энергии
            var edge = TestLevel(goal: 1, mechanics: new LevelMechanics { Mimic = MimicMode.Off });
            edge.StartEnergy = 1;
            s = edge.CreateSession();
            Play(s, MissBot(1));
            Check(s.LevelResult.Completed && s.Summary.FinalEnergy == 0, "дошёл с нулём энергии: " + s.LevelResult);

            // бесконечный режим не изменился
            s = new GameSession(1);
            Play(s, MarkBot(1), maxSeconds: 60);
            Check(!s.IsLevel && s.GoalRow == 0 && s.GoalTarget == 0 && s.GoalProgress == 0 && s.LevelResult == null && s.Summary.LevelId == null, "бесконечный режим");
            Check(!s.Summary.ToJson(false).Contains("levelId"), "в сводке бесконечного режима нет levelId");
        }

        private static void LevelGoalCollectMarks()
        {
            var lv = new LevelDefinition
            {
                Id = "cm-01",
                Title = "Метки",
                Seed = 77,
                GoalType = LevelGoalType.CollectMarks,
                GoalMarks = 10,
                Mechanics = new LevelMechanics { Energy = false, Mimic = MimicMode.Off, EyeAndBluff = false, Courage = false },
                StarScores = new[] { 0, 180, 220 },
                StarBluffs = new[] { 0, 0, 0 },
            };

            GameSession s = lv.CreateSession();
            Check(s.IsLevel && s.GoalType == LevelGoalType.CollectMarks && s.GoalMarks == 10 && s.GoalTarget == 10 && s.GoalProgress == 0 && s.GoalRow == 0, "начальное состояние CollectMarks");

            int lastWinProg = -1;
            int lastMoveProg = -1;
            int moveHitsSeen = 0;
            s.OnWindowStarted += w =>
            {
                Eq(LevelGoalType.CollectMarks, w.GoalType, "WindowInfo.GoalType");
                Eq(10, w.GoalTarget, "WindowInfo.GoalTarget");
                Check(w.HasGoal, "WindowInfo.HasGoal");
                Eq(s.Hits, w.GoalProgress, "WindowInfo.GoalProgress = Hits");
                Check(w.GoalProgress >= lastWinProg, "прогресс в WindowInfo не убывает");
                lastWinProg = w.GoalProgress;
            };
            s.OnMoved += m =>
            {
                Eq(LevelGoalType.CollectMarks, m.GoalType, "MoveResult.GoalType");
                Eq(10, m.GoalTarget, "MoveResult.GoalTarget");
                Check(m.HasGoal, "MoveResult.HasGoal");
                if (m.Hit) moveHitsSeen++;
                Eq(moveHitsSeen, m.GoalProgress, "MoveResult.GoalProgress совпадает с собранными метками");
                lastMoveProg = m.GoalProgress;
            };

            Play(s, MarkBot(1));
            Eq(GameOverReason.LevelComplete, s.Summary.Reason, "CollectMarks пройден");
            Eq(10, s.Hits, "ровно 10 собранных меток");
            Eq(10, lastMoveProg, "последний MoveResult.GoalProgress == 10");
            LevelResult r = s.LevelResult;
            Check(r.Completed && r.GoalType == LevelGoalType.CollectMarks && r.GoalProgress == 10 && r.GoalTarget == 10 && r.Hits == 10 && r.GoalRow == 0, "LevelResult CollectMarks: " + r);
            Check(r.ToJson(false).Contains("\"goalType\":\"CollectMarks\"") && r.ToJson(false).Contains("\"goalProgress\":10") && r.ToJson(false).Contains("\"goalTarget\":10"), "JSON LevelResult CollectMarks");

            // ReachRow тоже отдаёт прогресс цели в WindowInfo и MoveResult
            var reach = TestLevel(goal: 20, mechanics: new LevelMechanics { Mimic = MimicMode.Off });
            GameSession sr = reach.CreateSession();
            sr.OnWindowStarted += w =>
            {
                Eq(LevelGoalType.ReachRow, w.GoalType, "ReachRow WindowInfo.GoalType");
                Eq(20, w.GoalTarget, "ReachRow WindowInfo.GoalTarget");
                Eq(w.From.Row, w.GoalProgress, "ReachRow WindowInfo.GoalProgress = ряд");
            };
            sr.OnMoved += m =>
            {
                Eq(LevelGoalType.ReachRow, m.GoalType, "ReachRow MoveResult.GoalType");
                Eq(20, m.GoalTarget, "ReachRow MoveResult.GoalTarget");
                Eq(m.To.Row, m.GoalProgress, "ReachRow MoveResult.GoalProgress = ряд приземления");
            };
            Play(sr, MarkBot(2));
            Check(sr.LevelResult.Completed && sr.LevelResult.GoalType == LevelGoalType.ReachRow && sr.LevelResult.GoalProgress == sr.LevelResult.Distance && sr.LevelResult.GoalTarget == 20, "ReachRow LevelResult");

            // Бесконечный режим: HasGoal == false, GoalTarget == 0
            var endless = new GameSession(5);
            endless.OnWindowStarted += w => Check(!w.HasGoal && w.GoalTarget == 0 && w.GoalProgress == 0, "бесконечный WindowInfo без цели");
            endless.OnMoved += m => Check(!m.HasGoal && m.GoalTarget == 0 && m.GoalProgress == 0, "бесконечный MoveResult без цели");
            Play(endless, MarkBot(5), maxSeconds: 15);

            // Медлительность на CollectMarks без энергии: лента догоняет → Swept
            GameSession slow = lv.CreateSession();
            slow.Start();
            while (slow.IsRunning) slow.Tick(0.1f);
            Eq(GameOverReason.Swept, slow.Summary.Reason, "медлительность на CollectMarks → Swept");
            Check(!slow.LevelResult.Completed && slow.LevelResult.GoalProgress == 0, "не пройден при бездействии");

            // Промахи на CollectMarks без энергии: лента догоняет → Swept
            GameSession blind = lv.CreateSession();
            Play(blind, MissBot(9), reactionMs: 200);
            Eq(GameOverReason.Swept, blind.Summary.Reason, "промахи мимо меток → Swept");
            Check(!blind.LevelResult.Completed, "промахами CollectMarks не пройти");

            // Цель CollectMarks важнее нуля энергии на последнем прыжке
            var lastEnergy = new LevelDefinition
            {
                Id = "cm-edge",
                Title = "Последняя метка",
                Seed = 77,
                GoalType = LevelGoalType.CollectMarks,
                GoalMarks = 1,
                StartEnergy = 1,
                Mechanics = new LevelMechanics { Energy = true, Mimic = MimicMode.Off },
                StarScores = new[] { 0, 0, 0 },
                StarBluffs = new[] { 0, 0, 0 },
            };
            var pZeroGain = GameParams.CreateDefault();
            pZeroGain.HitGain = 0; // расход окна 2 обнулит энергию 1 в том же ходе
            GameSession se = lastEnergy.CreateSession(null, pZeroGain);
            Play(se, MarkBot(1));
            Check(se.LevelResult.Completed && se.Summary.FinalEnergy == 0 && se.Hits == 1, "CollectMarks с нулём энергии: " + se.LevelResult);
        }

        private static string LevelRows(LevelDefinition lv, Bot bot, out GameSession session)
        {
            var sb = new StringBuilder();
            GameSession s = lv.CreateSession();
            s.OnRowSpawned += r => sb.Append(r.Index).Append(':').Append(r.MarkMask).Append(';');
            Play(s, bot, reactionMs: 400, maxSeconds: 200);
            session = s;
            return sb.ToString();
        }

        private static void LevelTrackAndReplay()
        {
            foreach (LevelDefinition lv in LevelCatalog.Chapter1().Where((_, i) => i % 4 == 3))
            {
                string a = LevelRows(lv, MarkBot(1, 80), out GameSession sa);
                string b = LevelRows(lv, SloppyBot(2, 3), out GameSession sb);
                string c = LevelRows(lv, FoolBot(3), out _);
                int n = Math.Min(a.Length, Math.Min(b.Length, c.Length));
                Check(n > 300 && a.Substring(0, n) == b.Substring(0, n) && a.Substring(0, n) == c.Substring(0, n), lv.Id + ": лента зависит от ввода");
                // и это та же лента, что у генератора с параметрами уровня
                GameParams p = lv.ApplyTo();
                var gen = new TrackGenerator(lv.Seed, p, new WaveDirector(lv.Seed, p));
                var expect = new StringBuilder();
                for (int row = 0; expect.Length < n; row++) expect.Append(row).Append(':').Append(gen.GetRow(row).MarkMask).Append(';');
                Eq(expect.ToString().Substring(0, n), a.Substring(0, n), lv.Id + ": лента = seed + параметры уровня");

                RunSummary replay = GameSession.Replay(lv.Seed, sb.InputLog, sb.ClockMicros, null, null, null, lv);
                Eq(sb.Summary.ToJson(false), replay.ToJson(false), lv.Id + ": повтор уровня");
            }
        }

        private static void ProgressRecords()
        {
            List<LevelDefinition> chapter = LevelCatalog.Chapter1();
            var progress = new PlayerProgress { PlayerId = "p1" };
            Check(progress.IsUnlocked(chapter, 0) && !progress.IsUnlocked(chapter, 1) && !progress.IsUnlocked(chapter, 99), "открыт только первый");

            // попытка 1: стоит на месте — лента накрыла
            GameSession s = chapter[0].CreateSession();
            s.Start();
            while (s.IsRunning) s.Tick(0.1f);
            Eq(GameOverReason.Swept, s.Summary.Reason, "без ходов — Swept");
            Check(!progress.Record(s), "неудача — не рекорд");
            Throws<InvalidOperationException>(() => progress.Record(s), "повторная запись");
            Check(progress.Get(chapter[0].Id).Attempts == 1 && !progress.IsCompleted(chapter[0].Id), "одна неудачная попытка");

            // попытка 2: пройден
            s = chapter[0].CreateSession();
            Play(s, MarkBot(1));
            Check(progress.Record(s), "первое прохождение — рекорд");
            LevelProgress lp = progress.Get(chapter[0].Id);
            Check(lp.Completed && lp.CompletedOnAttempt == 2 && lp.Attempts == 2 && lp.Stars == s.LevelResult.Stars && lp.BestScore == s.LevelResult.Score, "прогресс уровня");
            Check(progress.IsUnlocked(chapter, 1) && !progress.IsUnlocked(chapter, 2), "открылся второй");

            // худшая попытка не портит лучшее
            int bestStars = lp.Stars, bestScore = lp.BestScore;
            progress.RecordLevel(new LevelResult { LevelId = chapter[0].Id, Completed = true, Stars = 1, Score = 10, DurationMs = 99_000 });
            lp = progress.Get(chapter[0].Id);
            Check(lp.Stars == bestStars && lp.BestScore == bestScore && lp.Attempts == 3 && lp.CompletedOnAttempt == 2, "лучший результат сохранён");

            // порядок по id и сумма звёзд
            progress.RecordLevel(new LevelResult { LevelId = "1-05", Completed = true, Stars = 3, Score = 1 });
            progress.RecordLevel(new LevelResult { LevelId = "1-03", Completed = false });
            Check(progress.Levels.Select(l => l.LevelId).SequenceEqual(new[] { "1-01", "1-03", "1-05" }), "уровни по порядку id");
            Eq(bestStars + 3, progress.TotalStars, "сумма звёзд");

            // бесконечный режим
            var e1 = new GameSession(3); Play(e1, MarkBot(3), maxSeconds: 60);
            Check(progress.Record(e1), "первый забег — рекорд");
            var e2 = new GameSession(3); e2.Start(); e2.Quit();
            Check(!progress.Record(e2), "короткий забег — не рекорд");
            Check(progress.EndlessRuns == 2 && progress.EndlessBestDistance == e1.Summary.Distance && progress.EndlessBestScore == e1.Summary.Score, "рекорд бесконечного режима");

            // JSON
            string json = progress.ToJson();
            PlayerProgress back = PlayerProgress.FromJson(json);
            Eq(json, back.ToJson(), "JSON туда-обратно");
            Eq(json, progress.Clone().ToJson(), "Clone");
            Eq("p1", back.PlayerId, "id игрока");
            PlayerProgress empty = PlayerProgress.FromJson("{}");
            Check(empty.Levels.Count == 0 && empty.EndlessRuns == 0, "пустой прогресс");
            Throws<FormatException>(() => PlayerProgress.FromJson("{\"version\": 99}"), "версия из будущего");
            Throws<FormatException>(() => PlayerProgress.FromJson("[]"), "не объект");

            // отдельно от профиля Мимика: профиль и прогресс пишутся независимо
            var profile = new PlayerProfile();
            var lvSession = chapter[0].CreateSession(profile);
            Play(lvSession, MarkBot(4));
            profile.RecordRun(lvSession);
            new PlayerProgress().Record(lvSession);
            Check(!profile.ToJson().Contains("levels") && !json.Contains("predictor"), "профиль и прогресс не смешиваются");
        }

        private static void Chapter1Plan()
        {
            List<LevelDefinition> ch = LevelCatalog.Chapter1();
            Eq(20, ch.Count, "уровней");
            var def = GameParams.CreateDefault();
            for (int i = 0; i < ch.Count; i++)
            {
                LevelDefinition l = ch[i];
                int n = i + 1;
                l.Validate();
                Eq("1-" + n.ToString("00"), l.Id, "id");
                Eq(5, l.Columns, l.Id + " ширина");
                Check(l.StarScores[1] <= l.StarScores[2] && l.StarScores[0] == 0, l.Id + ": пороги звёзд по возрастанию");
                LevelMechanics m = l.Mechanics;
                bool energy = n >= 4, mimic = n >= 7, eye = n >= 13, courage = n >= 16;
                Eq(n <= 3 ? LevelGoalType.CollectMarks : LevelGoalType.ReachRow, l.GoalType, l.Id + " тип цели");
                Eq(energy, m.Energy, l.Id + " энергия");
                Eq(!mimic ? MimicMode.Off : n <= 9 ? MimicMode.Open : MimicMode.Sealed, m.Mimic, l.Id + " Мимик");
                Eq(eye, m.EyeAndBluff, l.Id + " Око и Блеф");
                Eq(courage, m.Courage, l.Id + " кураж");
                Eq(eye, l.StarBluffs[2] > 0, l.Id + ": блефы для третьей звезды — с уровня Ока");
                if (n >= 16) Check(l.ApplyTo().BaseWindowMs < def.BaseWindowMs, l.Id + ": быстрее обычного темпа");
            }
            LevelDefinition final = ch[19];
            Check(ch.Take(19).Where(l => l.GoalType == LevelGoalType.ReachRow).All(l => l.GoalRow < final.GoalRow), "финал — самый длинный");
            Check(final.ApplyTo().MimicBlocksStart > def.MimicBlocksStart, "в финале долгая фаза Мимика");

            // проходимость и длина: «небрежный» бот (каждый 7-й ход мимо метки, реакция 450 мс), до 12 попыток
            var lines = new List<string>();
            foreach (LevelDefinition l in ch)
            {
                var durations = new List<long>();
                int firstWin = 0;
                for (int attempt = 1; attempt <= 12; attempt++)
                {
                    GameSession s = l.CreateSession();
                    Play(s, SloppyBot(attempt * 31 + 7, 7), reactionMs: 450);
                    if (!s.LevelResult.Completed) continue;
                    durations.Add(s.LevelResult.DurationMs);
                    if (firstWin == 0) firstWin = attempt;
                }
                Check(durations.Count > 0, l.Id + ": не пройден ни разу из 12");
                durations.Sort();
                long med = durations[durations.Count / 2] / 1000;
                lines.Add(l.Id + " " + med + "с/" + durations.Count + "из12");
                if (l.GoalType == LevelGoalType.CollectMarks)
                    Check(med >= 5 && med <= 45, l.Id + ": длина CollectMarks " + med + " с вне 5–45");
                else
                    Check(med >= 30 && med <= 90, l.Id + ": длина " + med + " с вне 30–90");
            }
            Info(string.Join(", ", lines));
        }

        /// <summary>
        /// Бот «хитрец»: полностью игнорирует метки, прыгает только самыми короткими ходами влево-вправо
        /// (WideLeft / WideRight, Δrow = +1).
        /// </summary>
        private static Bot CheaterBot(int mode, int seed = 1)
        {
            var rng = new Pcg32((ulong)seed, 131);
            bool preferRight = (mode & 1) == 1;
            return s =>
            {
                IReadOnlyList<LegalMove> moves = s.GetLegalMoves();
                bool hasLeft = false, hasRight = false;
                for (int i = 0; i < moves.Count; i++)
                {
                    if (moves[i].Dir == JumpDir.WideLeft) hasLeft = true;
                    else if (moves[i].Dir == JumpDir.WideRight) hasRight = true;
                }
                if (hasLeft && hasRight)
                {
                    if (mode == 2) return rng.NextInt(2) == 0 ? JumpDir.WideLeft : JumpDir.WideRight;
                    bool goRight = preferRight;
                    preferRight = !preferRight;
                    return goRight ? JumpDir.WideRight : JumpDir.WideLeft;
                }
                if (hasLeft) { preferRight = true; return JumpDir.WideLeft; }
                if (hasRight) { preferRight = false; return JumpDir.WideRight; }
                return moves[0].Dir;
            };
        }

        private static void CheaterBotFailsAllChapter1()
        {
            List<LevelDefinition> ch = LevelCatalog.Chapter1();
            int totalRuns = 0;
            foreach (LevelDefinition l in ch)
            {
                // Проверяем все варианты «хитреца» (лево-право, право-лево, случайный короткий) на разных скоростях реакции
                foreach (int reaction in new[] { 100, 300, 450 })
                {
                    for (int mode = 0; mode < 3; mode++)
                    {
                        int repeats = mode == 2 ? 5 : 1;
                        for (int r = 0; r < repeats; r++)
                        {
                            GameSession s = l.CreateSession();
                            Play(s, CheaterBot(mode, seed: r * 17 + 3), reactionMs: reaction, maxSeconds: 300);
                            totalRuns++;
                            Check(!s.LevelResult.Completed,
                                l.Id + ": хитрец (mode=" + mode + ", react=" + reaction + "мс) прошёл уровень! " + s.LevelResult);
                        }
                    }
                }
            }
            Info("Проверено " + totalRuns + " забегов хитреца по всем 20 уровням главы 1 — 0 прохождений");
        }

        /// <summary>
        /// Бот-новичок (как в README): реакция 450 ± 150 мс (равномерно 300..600 мс), 15% прыжков мимо меток,
        /// на развилках 70% вправо.
        /// </summary>
        private static RunSummary PlayNewbie(GameSession s, Pcg32 rng)
        {
            if (s.State == SessionState.NotStarted) s.Start();
            int lastWin = -1;
            long reactUs = 0;
            while (s.IsRunning && s.ClockSeconds < 300f)
            {
                if (s.WindowIndex != lastWin)
                {
                    lastWin = s.WindowIndex;
                    reactUs = rng.Range(300, 600) * 1000L;
                }
                if (s.CanMove && s.ClockMicros - s.CurrentWindow.OpenMicros >= reactUs)
                {
                    IReadOnlyList<LegalMove> moves = s.GetLegalMoves();
                    var marks = new List<LegalMove>(4);
                    var empty = new List<LegalMove>(4);
                    for (int i = 0; i < moves.Count; i++)
                    {
                        if (moves[i].HasMark) marks.Add(moves[i]);
                        else empty.Add(moves[i]);
                    }
                    JumpDir chosen;
                    if (empty.Count > 0 && rng.NextInt(100) < 15)
                    {
                        chosen = empty[rng.NextInt(empty.Count)].Dir;
                    }
                    else if (marks.Count == 1)
                    {
                        chosen = marks[0].Dir;
                    }
                    else if (marks.Count >= 2)
                    {
                        var right = marks.Where(m => m.Dir.IsRight()).ToList();
                        var left = marks.Where(m => !m.Dir.IsRight()).ToList();
                        if (right.Count > 0 && left.Count > 0)
                        {
                            List<LegalMove> pool = rng.NextInt(100) < 70 ? right : left;
                            chosen = pool[rng.NextInt(pool.Count)].Dir;
                        }
                        else chosen = marks[rng.NextInt(marks.Count)].Dir;
                    }
                    else
                    {
                        chosen = moves[rng.NextInt(moves.Count)].Dir;
                    }
                    s.TryMove(chosen);
                }
                s.Tick(1f / 60f);
            }
            if (s.IsRunning) s.Quit();
            return s.Summary;
        }

        private static void NewbieBotPasses1To10()
        {
            List<LevelDefinition> ch = LevelCatalog.Chapter1();
            const int players = 100;
            var attempts = new int[10][];
            var scores = new List<int>[10];
            var durations = new List<long>[10];
            for (int i = 0; i < 10; i++)
            {
                attempts[i] = new int[players];
                scores[i] = new List<int>(players);
                durations[i] = new List<long>(players);
            }

            for (int p = 0; p < players; p++)
            {
                var profile = new PlayerProfile();
                var rng = new Pcg32((ulong)(p + 1) * 997UL, 42);
                for (int i = 0; i < 10; i++)
                {
                    int att = 0;
                    bool won = false;
                    while (att < 15 && !won)
                    {
                        att++;
                        GameSession s = ch[i].CreateSession(profile);
                        PlayNewbie(s, rng);
                        profile.RecordRun(s);
                        if (s.LevelResult.Completed)
                        {
                            won = true;
                            scores[i].Add(s.LevelResult.Score);
                            durations[i].Add(s.LevelResult.DurationMs);
                        }
                    }
                    attempts[i][p] = won ? att : 99;
                }
            }

            var report = new List<string>();
            for (int i = 0; i < 10; i++)
            {
                int[] arr = attempts[i];
                Array.Sort(arr);
                int med = arr[players / 2];
                int inTwo = arr.Count(a => a <= 2);
                scores[i].Sort();
                durations[i].Sort();
                int p40 = scores[i].Count > 0 ? scores[i][(int)(scores[i].Count * 0.40)] : 0;
                int p85 = scores[i].Count > 0 ? scores[i][(int)(scores[i].Count * 0.85)] : 0;
                long medSec = durations[i].Count > 0 ? durations[i][durations[i].Count / 2] / 1000 : 0;
                report.Add(ch[i].Id + " med=" + med + " ≤2:" + inTwo + "% " + medSec + "с (sc40=" + p40 + "/sc85=" + p85 + ")");
                Check(med <= 2, ch[i].Id + ": медиана попыток новичка " + med + " > 2");
                Check(inTwo >= 90, ch[i].Id + ": за 1–2 попытки прошли только " + inTwo + "% новичков");
            }
            Info(string.Join("; ", report));
        }
    }
}
