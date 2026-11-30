using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Horse.Core.Tests
{
    internal delegate JumpDir? Bot(GameSession s);

    /// <summary>
    /// Самодостаточный раннер тестов (без NuGet): Horse.Core.Tests [--report] [--filter substring]
    /// </summary>
    internal static class Program
    {
        private static int _passed, _failed;
        private static string _filter;

        private static int Main(string[] args)
        {
            for (int i = 0; i < args.Length; i++)
                if (args[i] == "--filter" && i + 1 < args.Length) _filter = args[++i];

            Test("Генератор: из любой клетки есть метка на следующий прыжок", GeneratorGuarantee);
            Test("Генератор: детерминизм по seed", GeneratorDeterminism);
            Test("Директор волн: спокойно → Мимик → передышка, окна короче", WaveDirectorCycle);
            Test("Ходы: только вперёд буквой Г, край ленты, один ход за окно", LegalMoves);
            Test("Энергия: попадание, промах, таймаут, ограничение 0..100", EnergyRules);
            Test("Мимик: прогноз записан в начале окна и не меняется", MimicCommitBeforeInput);
            Test("Мимик: ПРОЧИТАН = −8 − расход окна", ReadOutcome);
            Test("Мимик: ОБМАНУЛ = двойная энергия, серия включает кураж", FooledOutcome);
            Test("Кураж: окна в интервале не списывают расход", CourageWindows);
            Test("Кураж: длительность 4–5 с", CourageDurationRange);
            Test("Предсказатель: стартовые веса (правша, длинный прыжок)", PredictorPriors);
            Test("Предсказатель: учится привычке на развилке", PredictorLearnsHabit);
            Test("Предсказатель: n-граммы ловят чередование", PredictorLearnsAlternation);
            Test("Лента: без ходов коня накрывает (Swept)", SweptWhenIdle);
            Test("Лента: большой dt эквивалентен мелким шагам", BigTickEquivalent);
            Test("Энергия 0 → Exhausted", ExhaustedWhenMissing);
            Test("Сессия: детерминизм всех событий", SessionDeterminism);
            Test("Повтор по InputLog воспроизводит итог", ReplayReproduces);
            Test("Профиль: JSON туда-обратно, перенос предсказателя", ProfileRoundTrip);
            Test("Сводка «Досье»: проценты и стиль", SummaryAndStyle);
            Test("Фазз: 300 забегов случайным ботом, инварианты", FuzzInvariants);

            if (_filter == null || "report".Contains(_filter)) BalanceReport();

            Console.WriteLine();
            Console.WriteLine(_passed + " passed, " + _failed + " failed");
            return _failed == 0 ? 0 : 1;
        }

        // ================================================================== тесты

        private static void GeneratorGuarantee()
        {
            var p = GameParams.CreateDefault();
            long calmMarks = 0, calmExact = 0, mimicMarks = 0, mimicExact = 0, rows = 0;
            for (int seed = 1; seed <= 300; seed++)
            {
                var gen = new TrackGenerator(seed, p, new WaveDirector(seed, p));
                for (int y = 0; y < 1500; y++)
                {
                    RowData row = gen.GetRow(y);
                    rows++;
                    for (int c = 0; c < p.Columns; c++)
                    {
                        int t = gen.CountMarkTargets(c, y);
                        Check(t >= 1, "seed " + seed + " клетка (" + c + "," + y + ") без достижимой метки");
                        if (!row.HasMark(c)) continue;
                        if (row.Phase == WavePhase.Calm) { calmMarks++; if (t == 1) calmExact++; }
                        if (row.Phase == WavePhase.Mimic) { mimicMarks++; if (t == 2) mimicExact++; }
                    }
                }
            }
            int calmPct = Pct(calmExact, calmMarks), mimicPct = Pct(mimicExact, mimicMarks);
            Info(rows + " рядов; с метки ровно 1 цель в Calm: " + calmPct + "%, ровно 2 (развилка) в Mimic: " + mimicPct + "%");
            Check(mimicPct >= 90, "в фазе Мимика развилок с меток слишком мало: " + mimicPct + "%");
            Check(calmPct >= 80, "в спокойной фазе одиночных троп слишком мало: " + calmPct + "%");
        }

        private static void GeneratorDeterminism()
        {
            var p = GameParams.CreateDefault();
            string a = Masks(42, p, 400), b = Masks(42, p, 400), c = Masks(43, p, 400);
            Check(a == b, "одинаковый seed дал разную ленту");
            Check(a != c, "разные seed дали одинаковую ленту");
        }

        private static string Masks(int seed, GameParams p, int n)
        {
            var gen = new TrackGenerator(seed, p, new WaveDirector(seed, p));
            var sb = new StringBuilder();
            for (int y = 0; y < n; y++) sb.Append(gen.GetRow(y).MarkMask).Append(',');
            return sb.ToString();
        }

        private static void WaveDirectorCycle()
        {
            var p = GameParams.CreateDefault();
            var d = new WaveDirector(5, p);
            Eq(WavePhase.Calm, d.GetBlock(0).Phase, "блок 0");
            Eq(WavePhase.Calm, d.GetBlock(1).Phase, "блок 1 (разминка 2 блока)");
            Eq(WavePhase.Mimic, d.GetBlock(2).Phase, "блок 2");
            Eq(WavePhase.Breather, d.GetBlock(3).Phase, "блок 3");
            Eq(WavePhase.Calm, d.GetBlock(4).Phase, "блок 4 — новый цикл");
            Eq(1, d.GetBlock(4).Cycle, "цикл 1");
            var order = new List<WavePhase>();
            for (int b = 0; b < 200; b++)
            {
                WavePhase ph = d.GetBlock(b).Phase;
                if (order.Count == 0 || order[order.Count - 1] != ph) order.Add(ph);
            }
            for (int i = 1; i < order.Count; i++)
            {
                WavePhase prev = order[i - 1], cur = order[i];
                bool ok = (prev == WavePhase.Calm && cur == WavePhase.Mimic) || (prev == WavePhase.Mimic && cur == WavePhase.Breather) || (prev == WavePhase.Breather && cur == WavePhase.Calm);
                Check(ok, "порядок фаз нарушен: " + prev + " → " + cur);
            }
            Check(d.GetWindowMs(0) > d.GetWindowMs(p.BlockRows * 150), "окна должны укорачиваться");
            Check(d.GetWindowMs(p.BlockRows * 150) >= p.MinWindowMs, "не короче минимума");
        }

        private static void LegalMoves()
        {
            var s = new GameSession(11);
            s.Start();
            IReadOnlyList<LegalMove> moves = s.GetLegalMoves();
            Eq(4, moves.Count, "из центра 4 хода");
            foreach (LegalMove m in moves) Check(m.Target.Row > 0, "ход назад/вбок");
            MoveResult r = s.TryMove(JumpDir.WideLeft);
            Check(r.Landed, "ход принят");
            Eq(new Cell(0, 1), r.To, "(−2,+1) из (2,0)");
            Eq(MoveReject.AlreadyMoved, s.TryMove(JumpDir.LongRight).Reject, "второй ход в окне");
            Eq(0, s.GetLegalMoves().Count, "после хода список пуст");
            s.Tick(1.0f);
            moves = s.GetLegalMoves();
            Eq(2, moves.Count, "с края 2 хода");
            Check(moves.All(m => m.Dir == JumpDir.LongRight || m.Dir == JumpDir.WideRight), "с левого края только вправо");
            Eq(MoveReject.OffBoard, s.TryMove(JumpDir.WideLeft).Reject, "за край");
            Eq(MoveReject.InvalidDirection, s.TryMove((JumpDir)7).Reject, "мусорное значение");
            Check(s.TryMove(JumpDir.LongRight).Landed, "легальный ход с края");
            Eq(new Cell(1, 3), s.Horse, "(+1,+2)");
        }

        private static void EnergyRules()
        {
            var p = GameParams.CreateDefault();
            p.MimicBlocksStart = 0;
            p.MimicBlocksMax = 0;
            bool done = false;
            for (int seed = 1; seed < 500 && !done; seed++)
            {
                var probe = new GameSession(seed, null, p);
                probe.Start();
                LegalMove[] mv = probe.GetLegalMoves().ToArray();
                if (!mv.Any(m => m.HasMark) || !mv.Any(m => !m.HasMark)) continue;
                JumpDir markDir = mv.First(m => m.HasMark).Dir, emptyDir = mv.First(m => !m.HasMark).Dir;

                var s = new GameSession(seed, null, p); s.Start();
                MoveResult hit = s.TryMove(markDir);
                Eq(MoveOutcome.Hit, hit.Outcome, "попадание");
                Check(hit.Hit && hit.Landed && !hit.Predicted && !hit.Fooled, "флаги попадания");
                Eq(60 + 6 - 4, hit.Energy, "попадание +6, расход 4");

                s = new GameSession(seed, null, p); s.Start();
                MoveResult miss = s.TryMove(emptyDir);
                Eq(MoveOutcome.Miss, miss.Outcome, "промах");
                Eq(60 - 4 - 4, miss.Energy, "промах −4, расход 4");

                s = new GameSession(seed, null, p); s.Start();
                MoveResult timeout = default;
                s.OnMoved += m => timeout = m;
                s.Tick(1.0f);
                Eq(MoveOutcome.Timeout, timeout.Outcome, "таймаут");
                Check(!timeout.Landed, "таймаут — не прыжок");
                Eq(60 - 4 - 4, s.Energy, "таймаут −4, расход 4");
                Eq(0, s.Horse.Row, "конь стоит");

                var p99 = p.Clone(); p99.StartEnergy = 99;
                s = new GameSession(seed, null, p99); s.Start();
                MoveResult capped = s.TryMove(markDir);
                Eq(100, capped.Energy, "не выше 100");
                Eq(1, capped.EnergyDelta, "фактическая дельта");
                done = true;
            }
            Check(done, "не нашли seed со стартовой меткой и пустой клеткой");
        }

        private static void MimicCommitBeforeInput()
        {
            var s = new GameSession(7);
            int mimicWindows = 0, resolved = 0;
            JumpDir? sealedAtOpen = null;
            s.OnWindowStarted += w =>
            {
                sealedAtOpen = null;
                if (!w.IsMimic) return;
                mimicWindows++;
                MimicJournalEntry e = s.Journal.Last;
                Check(e != null && e.WindowIndex == w.Index, "прогноз должен быть в журнале уже при открытии окна");
                Check(!e.IsResolved && e.Prediction == null && e.ConfidencePercent == -1, "прогноз скрыт до хода");
                Check(e.CandidateA == w.ForkA && e.CandidateB == w.ForkB, "кандидаты = развилка");
                Check(s.InputLog.Count == 0 || s.InputLog[s.InputLog.Count - 1].WindowIndex < w.Index, "ввода в этом окне ещё не было");
                sealedAtOpen = e.SealedPrediction;
            };
            s.OnMoved += m =>
            {
                if (!m.WasMimic) return;
                MimicJournalEntry e = s.Journal.Last;
                Check(e.IsResolved, "запись разрешена после хода");
                Eq(sealedAtOpen, e.Prediction, "прогноз не изменился после ввода");
                if (m.Outcome == MoveOutcome.Read) Check(m.Predicted && m.Dir == e.Prediction, "ПРОЧИТАН = прыгнул на прогноз");
                if (m.Outcome == MoveOutcome.Fooled) Check(m.Fooled && m.Hit && m.Dir != e.Prediction, "ОБМАНУЛ = другая метка");
                resolved++;
            };
            Play(s, MarkBot(1));
            Info("окон с Мимиком: " + mimicWindows + ", дистанция " + s.Summary.Distance);
            Check(mimicWindows >= 5, "слишком мало развилок с Мимиком: " + mimicWindows);
            Eq(mimicWindows, s.Journal.Count, "каждое окно с Мимиком — ровно одна запись журнала");
            Check(resolved <= mimicWindows, "разрешённых записей не больше, чем окон");
        }

        private static void ReadOutcome()
        {
            var s = new GameSession(21);
            int reads = 0;
            s.OnMoved += m =>
            {
                if (!m.WasMimic) return;
                Eq(MoveOutcome.Read, m.Outcome, "бот всегда прыгает на прогноз");
                if (!m.CostWaived && m.Energy > 0) Eq(-8 - 4, m.EnergyDelta, "ПРОЧИТАН −8 и расход 4");
                reads++;
            };
            Play(s, ReadBot(2));
            Check(reads > 0, "не было развилок с Мимиком");
            Eq(100, s.Summary.GuessedPercent, "Мимик угадал всё");
            Eq(0, s.Summary.CourageCount, "без ОБМАНУЛ нет куража");
        }

        private static void FooledOutcome()
        {
            var s = new GameSession(21);
            int fooled = 0, triggers = 0;
            s.OnMoved += m =>
            {
                if (m.CourageTriggered) triggers++;
                if (!m.WasMimic) return;
                Eq(MoveOutcome.Fooled, m.Outcome, "бот всегда обманывает");
                int expected = 6 * 2 - (m.CostWaived ? 0 : 4);
                if (m.Energy < 100) Eq(expected, m.EnergyDelta, "ОБМАНУЛ: 2×6 и расход");
                fooled++;
                if (fooled == 3) Check(m.CourageTriggered, "3 ОБМАНУЛ подряд включают кураж");
            };
            Play(s, FoolBot(3), maxSeconds: 240);
            Check(fooled >= 3, "мало развилок: " + fooled);
            Eq(0, s.Summary.GuessedPercent, "Мимик не угадал ничего");
            Check(s.Summary.CourageCount == triggers && triggers >= 1, "кураж учтён в сводке");
            Check(s.Summary.BestFooledStreak >= 3, "лучшая серия");
        }

        private static void CourageWindows()
        {
            var p = GameParams.CreateDefault();
            p.CourageMinMs = p.CourageMaxMs = 4500;
            var s = new GameSession(33, null, p);
            long start = long.MaxValue, end = long.MinValue;
            int checkedWindows = 0, waivedWindows = 0, onEvents = 0, offEvents = 0;
            bool windowFlag = false;
            s.OnCourageChanged += on => { if (on) onEvents++; else offEvents++; };
            s.OnWindowStarted += w =>
            {
                bool expected = w.OpenMicros >= start && w.OpenMicros < end;
                Eq(expected, w.CourageActive, "окно #" + w.Index + " кураж");
                Eq(expected, s.IsCourageActive, "IsCourageActive");
                windowFlag = w.CourageActive;
                checkedWindows++;
                if (expected) waivedWindows++;
            };
            s.OnMoved += m =>
            {
                Eq(windowFlag, m.CostWaived, "расход списан/не списан по флагу окна");
                if (!m.CourageTriggered) return;
                long st = s.CurrentWindow.DeadlineMicros;
                if (start <= st && st < end) end = Math.Max(end, st + 4_500_000);
                else { start = st; end = st + 4_500_000; }
            };
            Play(s, FoolBot(4), maxSeconds: 300);
            Info("окон: " + checkedWindows + ", из них под куражом: " + waivedWindows + ", включений: " + onEvents);
            Check(waivedWindows >= 4, "кураж должен покрыть несколько окон");
            Check(onEvents >= 1 && offEvents >= 1, "события OnCourageChanged");
        }

        private static void CourageDurationRange()
        {
            var p = GameParams.CreateDefault();
            for (int seed = 1; seed <= 20; seed++)
            {
                var s = new GameSession(seed, null, p);
                long trigger = -1, firstOff = -1;
                bool retrigger = false;
                s.OnMoved += m => { if (m.CourageTriggered) { if (trigger < 0) trigger = s.CurrentWindow.DeadlineMicros; else if (firstOff < 0) retrigger = true; } };
                s.OnWindowStarted += w => { if (trigger >= 0 && firstOff < 0 && w.OpenMicros > trigger && !w.CourageActive) firstOff = w.OpenMicros; };
                Play(s, FoolBot(seed), maxSeconds: 200);
                if (trigger < 0 || firstOff < 0 || retrigger) continue;
                long span = firstOff - trigger;
                int maxWindowUs = (p.BaseWindowMs + p.MimicExtraMs) * 1000;
                Check(span >= 4_000_000 && span <= 5_000_000 + maxWindowUs, "seed " + seed + ": кураж длился " + span / 1000 + " мс");
            }
        }

        private static void PredictorPriors()
        {
            var pr = new MimicPredictor(GameParams.CreateDefault());
            Eq(JumpDir.LongRight, pr.Predict(JumpDir.LongLeft, JumpDir.LongRight), "правша");
            Eq(JumpDir.WideRight, pr.Predict(JumpDir.WideLeft, JumpDir.WideRight), "правша (широкие)");
            Eq(JumpDir.LongRight, pr.Predict(JumpDir.WideRight, JumpDir.LongRight), "любит длинный");
            Eq(JumpDir.LongLeft, pr.Predict(JumpDir.WideLeft, JumpDir.LongLeft), "любит длинный (слева)");
            pr.Predict(JumpDir.LongLeft, JumpDir.LongRight, out int conf);
            Check(conf > 50 && conf < 70, "стартовая уверенность умеренная: " + conf);
        }

        private static void PredictorLearnsHabit()
        {
            var pr = new MimicPredictor(GameParams.CreateDefault());
            for (int i = 0; i < 6; i++)
            {
                pr.Observe(JumpDir.LongRight, false, default, default);
                pr.Observe(JumpDir.WideLeft, true, JumpDir.WideLeft, JumpDir.LongRight);
            }
            Eq(JumpDir.WideLeft, pr.Predict(JumpDir.WideLeft, JumpDir.LongRight), "привычка WideLeft на этой развилке");
        }

        private static void PredictorLearnsAlternation()
        {
            var pr = new MimicPredictor(GameParams.CreateDefault());
            JumpDir a = JumpDir.LongLeft, b = JumpDir.LongRight;
            int correct = 0, total = 0;
            for (int i = 0; i < 60; i++)
            {
                JumpDir actual = i % 2 == 0 ? a : b;
                if (i >= 20) { total++; if (pr.Predict(a, b) == actual) correct++; }
                pr.Observe(actual, true, a, b);
            }
            Info("чередование L/R: угадано " + correct + "/" + total);
            Check(correct * 100 / total >= 90, "n-граммы должны ловить чередование");
        }

        private static void SweptWhenIdle()
        {
            var s = new GameSession(3);
            s.Start();
            while (s.IsRunning && s.ClockSeconds < 60) s.Tick(0.05f);
            Eq(GameOverReason.Swept, s.Summary.Reason, "причина");
            Eq(3, s.Summary.Timeouts, "StartLead=2 → накрыло на 3-м пропуске");
            Eq(60 - 3 * 8, s.Summary.FinalEnergy, "энергия");
        }

        private static void BigTickEquivalent()
        {
            var a = new GameSession(3); a.Start();
            while (a.IsRunning) a.Tick(0.01f);
            var b = new GameSession(3); b.Start();
            b.Tick(1000f);
            Eq(a.Summary.ToJson(false), b.Summary.ToJson(false), "итог одинаков");
        }

        private static void ExhaustedWhenMissing()
        {
            var s = new GameSession(9);
            Play(s, MissBot(5));
            Eq(GameOverReason.Exhausted, s.Summary.Reason, "причина");
            Eq(0, s.Summary.FinalEnergy, "энергия 0");
        }

        private static void SessionDeterminism()
        {
            string a = Trace(1234, MarkBot(9)), b = Trace(1234, MarkBot(9)), c = Trace(1235, MarkBot(9));
            Check(a.Length > 1000, "трасса пуста");
            Check(a == b, "одинаковый seed и ввод → разные события");
            Check(a != c, "разные seed → одинаковые события");
            string f1 = Trace(77, FoolBot(1)), f2 = Trace(77, FoolBot(1));
            Check(f1 == f2, "детерминизм с куражом");
        }

        private static void ReplayReproduces()
        {
            foreach (int seed in new[] { 5, 17, 99 })
            {
                foreach (Bot bot in new[] { MarkBot(seed), FoolBot(seed), RandomBot(seed) })
                {
                    var s = new GameSession(seed);
                    Play(s, bot, maxSeconds: 120);
                    RunSummary replay = GameSession.Replay(seed, s.InputLog, s.ClockMicros);
                    Eq(s.Summary.ToJson(false), replay.ToJson(false), "seed " + seed);
                }
            }
        }

        private static void ProfileRoundTrip()
        {
            var profile = new PlayerProfile { PlayerId = "игрок \"№1\"\n\t\\ ok" };
            var s = new GameSession(50, profile);
            Play(s, MarkBot(50, 85));
            profile.RecordRun(s);
            Throws<InvalidOperationException>(() => profile.RecordRun(s), "повторная запись");
            string json = profile.ToJson();
            PlayerProfile back = PlayerProfile.FromJson(json);
            Eq(json, back.ToJson(), "JSON туда-обратно");
            Eq(profile.PlayerId, back.PlayerId, "строка с экранированием");
            Eq(1, back.RunsPlayed, "забегов");
            Check(back.PredictorGlobal != null && back.PredictorGlobal.Sum() > 0, "статистика предсказателя сохранена");

            // Перенос: обученный профиль меняет распределение предсказателя.
            var fresh = new GameSession(1);
            var learned = new GameSession(1, back);
            long[] pf = new long[4], pl = new long[4];
            fresh.DebugPredictorDistribution(JumpDir.LongLeft, JumpDir.LongRight, pf);
            learned.DebugPredictorDistribution(JumpDir.LongLeft, JumpDir.LongRight, pl);
            Check(!pf.SequenceEqual(pl), "профиль должен влиять на Мимика");

            // Сессия не меняет профиль сама.
            string before = back.ToJson();
            Play(learned, MarkBot(2));
            Eq(before, back.ToJson(), "профиль меняется только через RecordRun");

            Throws<FormatException>(() => PlayerProfile.FromJson("{\"version\": 99}"), "версия из будущего");
            Throws<FormatException>(() => PlayerProfile.FromJson("[1,2"), "битый JSON");
            PlayerProfile empty = PlayerProfile.FromJson("{}");
            Eq(0, empty.RunsPlayed, "пустой профиль");
        }

        private static void SummaryAndStyle()
        {
            var p = GameParams.CreateDefault();
            Eq(PlayStyle.RightHanded, PlayStyles.Classify(new[] { 0, 0, 10, 10 }, 0, 0, p), "правша");
            Eq(PlayStyle.Sprinter, PlayStyles.Classify(new[] { 0, 10, 10, 0 }, 0, 0, p), "спринтер");
            Eq(PlayStyle.Zigzag, PlayStyles.Classify(new[] { 10, 0, 0, 10 }, 0, 0, p), "зигзаг");
            Eq(PlayStyle.LeftHanded, PlayStyles.Classify(new[] { 9, 9, 2, 2 }, 0, 0, p), "левша");
            Eq(PlayStyle.Chaotic, PlayStyles.Classify(new[] { 5, 5, 5, 5 }, 0, 0, p), "хаос");
            Eq(PlayStyle.Balanced, PlayStyles.Classify(new[] { 4, 4, 6, 4 }, 0, 0, p), "универсал");
            Eq(PlayStyle.Rookie, PlayStyles.Classify(new[] { 1, 1, 1, 1 }, 0, 0, p), "новичок");
            Eq(PlayStyle.Trickster, PlayStyles.Classify(new[] { 5, 5, 5, 5 }, 1, 5, p), "обманщик");
            Eq(PlayStyle.OpenBook, PlayStyles.Classify(new[] { 5, 5, 5, 5 }, 5, 1, p), "открытая книга");

            var s = new GameSession(8);
            Play(s, MarkBot(8));
            RunSummary r = s.Summary;
            Eq(r.MovesTotal, r.Hits + r.Misses, "ходы = попадания + промахи");
            Check(Math.Abs(r.MovePercents.Sum() - 100) <= 2, "проценты прыжков ≈ 100");
            Eq(r.MimicForks, s.Journal.Count, "развилки с Мимиком = записи журнала");
            Eq(r.MimicForks, r.ReadCount + r.FooledCount + r.MimicMissed + (s.Journal.Count(e => e.Verdict == MimicVerdict.Abandoned)), "исходы развилок");
            Check(r.GuessedPercent >= 0 && r.GuessedPercent <= 100, "процент угаданных");
            Check(!string.IsNullOrEmpty(r.StyleTitle), "подпись стиля");
            Check(r.ToJson().Contains("\"guessedPercent\""), "JSON сводки");
        }

        private static void FuzzInvariants()
        {
            for (int seed = 1; seed <= 300; seed++)
            {
                var s = new GameSession(seed);
                int lastRow = 0;
                s.OnMoved += m =>
                {
                    Check(m.Energy >= 0 && m.Energy <= 100, "энергия вне 0..100");
                    if (m.Landed)
                    {
                        Check(m.To.Row > m.From.Row, "ход не вперёд");
                        Check(m.To.Col >= 0 && m.To.Col < 5, "конь вне ленты");
                        int dc = m.To.Col - m.From.Col, dr = m.To.Row - m.From.Row;
                        Check((Math.Abs(dc) == 1 && dr == 2) || (Math.Abs(dc) == 2 && dr == 1), "не буква Г");
                    }
                };
                Play(s, RandomBot(seed), maxSeconds: 300, perFrame: x =>
                {
                    Check(x.Horse.Row >= lastRow, "конь поехал назад");
                    lastRow = x.Horse.Row;
                    if (x.IsRunning) Check(x.Lead >= 0, "лента накрыла живого коня");
                });
                Check(s.State == SessionState.GameOver && s.Summary != null, "забег не закончился");
            }
        }

        // ================================================================== баланс (информативно)

        private static void BalanceReport()
        {
            Console.WriteLine();
            Console.WriteLine("— Баланс (информативно; бот всегда берёт метки, реакция 250 мс, до 15 мин) —");
            foreach (var (name, make) in new (string, Func<int, Bot>)[]
            {
                ("честная монетка на развилке ", seed => MarkBot(seed, 50)),
                ("правша 80% на развилке     ", seed => MarkBot(seed, 80)),
                ("всегда обманывает (оракул) ", seed => FoolBot(seed)),
            })
            {
                var dist = new List<int>();
                var dur = new List<long>();
                long read = 0, fooled = 0, mimic = 0, mimicPhaseWindows = 0;
                for (int seed = 1; seed <= 100; seed++)
                {
                    var s = new GameSession(seed);
                    s.OnWindowStarted += w => { if (w.Phase == WavePhase.Mimic) mimicPhaseWindows++; };
                    Play(s, make(seed));
                    dist.Add(s.Summary.Distance);
                    dur.Add(s.Summary.DurationMs);
                    read += s.Summary.ReadCount;
                    fooled += s.Summary.FooledCount;
                    mimic += s.Summary.MimicForks;
                }
                dist.Sort();
                dur.Sort();
                Console.WriteLine("  " + name + ": медиана " + dist[dist.Count / 2] + " рядов / " + dur[dur.Count / 2] / 1000 + " с, " +
                                  "Мимик угадал " + Pct(read, read + fooled) + "%, окон-развилок в фазе Мимика " + Pct(mimic, mimicPhaseWindows) + "%");
            }
        }

        // ================================================================== боты и прогон

        private static RunSummary Play(GameSession s, Bot bot, int reactionMs = 250, float step = 1f / 60f, float maxSeconds = 900f, Action<GameSession> perFrame = null)
        {
            if (s.State == SessionState.NotStarted) s.Start();
            long reaction = reactionMs * 1000L;
            while (s.IsRunning && s.ClockSeconds < maxSeconds)
            {
                if (s.CanMove && s.ClockMicros - s.CurrentWindow.OpenMicros >= reaction)
                {
                    JumpDir? d = bot(s);
                    if (d.HasValue)
                    {
                        MoveResult r = s.TryMove(d.Value);
                        if (!r.Landed) throw new Exception("ход бота отклонён: " + r);
                    }
                }
                perFrame?.Invoke(s);
                s.Tick(step);
            }
            if (s.IsRunning) s.Quit();
            return s.Summary;
        }

        /// <summary>Всегда берёт метку; на развилке «лево/право» уходит вправо с вероятностью rightBias%.</summary>
        private static Bot MarkBot(int seed, int rightBias = 50)
        {
            var rng = new Pcg32((ulong)seed, 77);
            return s =>
            {
                IReadOnlyList<LegalMove> moves = s.GetLegalMoves();
                var marks = moves.Where(m => m.HasMark).ToList();
                if (marks.Count == 0) return moves[rng.NextInt(moves.Count)].Dir;
                if (marks.Count == 1) return marks[0].Dir;
                var right = marks.Where(m => m.Dir.IsRight()).ToList();
                var left = marks.Where(m => !m.Dir.IsRight()).ToList();
                if (right.Count > 0 && left.Count > 0)
                {
                    List<LegalMove> pool = rng.NextInt(100) < rightBias ? right : left;
                    return pool[rng.NextInt(pool.Count)].Dir;
                }
                return marks[rng.NextInt(marks.Count)].Dir;
            };
        }

        /// <summary>Подглядывает прогноз (internal) и прыгает на него.</summary>
        private static Bot ReadBot(int seed)
        {
            Bot fallback = MarkBot(seed);
            return s => s.CurrentWindow.IsMimic ? s.Journal.Last.SealedPrediction : fallback(s);
        }

        /// <summary>Подглядывает прогноз (internal) и прыгает на другую метку.</summary>
        private static Bot FoolBot(int seed)
        {
            Bot fallback = MarkBot(seed);
            return s =>
            {
                WindowInfo w = s.CurrentWindow;
                if (!w.IsMimic) return fallback(s);
                JumpDir pred = s.Journal.Last.SealedPrediction;
                return pred == w.ForkA ? w.ForkB : w.ForkA;
            };
        }

        private static Bot MissBot(int seed)
        {
            var rng = new Pcg32((ulong)seed, 5);
            return s =>
            {
                var moves = s.GetLegalMoves();
                var empty = moves.Where(m => !m.HasMark).ToList();
                var pool = empty.Count > 0 ? empty : moves.ToList();
                return pool[rng.NextInt(pool.Count)].Dir;
            };
        }

        /// <summary>Случайный легальный ход; иногда пропускает окно.</summary>
        private static Bot RandomBot(int seed)
        {
            var rng = new Pcg32((ulong)seed, 9);
            int skippedWindow = -1;
            return s =>
            {
                if (s.WindowIndex == skippedWindow) return null;
                if (rng.NextInt(100) < 8) { skippedWindow = s.WindowIndex; return null; }
                var moves = s.GetLegalMoves();
                return moves[rng.NextInt(moves.Count)].Dir;
            };
        }

        private static string Trace(int seed, Bot bot)
        {
            var sb = new StringBuilder();
            var s = new GameSession(seed);
            s.OnRowSpawned += r => sb.Append('R').Append(r.Index).Append(':').Append(r.MarkMask).Append(';');
            s.OnWindowStarted += w => sb.Append('W').Append(w.ToString()).Append(w.CourageActive ? "+C" : "").Append(';');
            s.OnMoved += m => sb.Append('M').Append(m.ToString()).Append(';');
            s.OnCourageChanged += c => sb.Append("C").Append(c).Append(';');
            s.OnGameOver += g => sb.Append('G').Append(g.ToJson(false));
            Play(s, bot);
            foreach (MimicJournalEntry e in s.Journal) sb.Append('J').Append(e).Append(';');
            return sb.ToString();
        }

        // ================================================================== мини-фреймворк

        private static void Test(string name, Action body)
        {
            if (_filter != null && name.IndexOf(_filter, StringComparison.OrdinalIgnoreCase) < 0) return;
            try
            {
                body();
                _passed++;
                Console.WriteLine("PASS  " + name);
            }
            catch (Exception e)
            {
                _failed++;
                Console.WriteLine("FAIL  " + name + "\n      " + e.Message + "\n" + e.StackTrace);
            }
        }

        private static void Info(string msg) => Console.WriteLine("      · " + msg);

        private static void Check(bool ok, string msg)
        {
            if (!ok) throw new Exception(msg);
        }

        private static void Eq<T>(T expected, T actual, string msg)
        {
            if (!EqualityComparer<T>.Default.Equals(expected, actual))
                throw new Exception(msg + ": ожидалось " + expected + ", получено " + actual);
        }

        private static void Throws<TEx>(Action a, string msg) where TEx : Exception
        {
            try { a(); }
            catch (TEx) { return; }
            throw new Exception(msg + ": ожидалось исключение " + typeof(TEx).Name);
        }

        private static int Pct(long part, long total) => total <= 0 ? 0 : (int)(part * 100 / total);
    }
}
