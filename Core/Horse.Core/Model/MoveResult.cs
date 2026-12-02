namespace Horse.Core
{
    public enum MoveOutcome : byte
    {
        /// <summary>Ход не принят (см. <see cref="MoveResult.Reject"/>).</summary>
        Rejected = 0,
        /// <summary>Приземлился на метку.</summary>
        Hit = 1,
        /// <summary>Приземлился на пустую клетку.</summary>
        Miss = 2,
        /// <summary>«ПРОЧИТАН»: развилка с Мимиком, прыгнул на предсказанную метку.</summary>
        Read = 3,
        /// <summary>«ОБМАНУЛ»: развилка с Мимиком, прыгнул на другую метку.</summary>
        Fooled = 4,
        /// <summary>Окно закончилось без хода. Конь стоит, лента приближается.</summary>
        Timeout = 5,
    }

    public enum MoveReject : byte
    {
        None = 0,
        /// <summary>Сессия не запущена или уже закончена.</summary>
        NotRunning = 1,
        /// <summary>В этом окне уже был ход — ждите следующего окна.</summary>
        AlreadyMoved = 2,
        /// <summary>Ход за край ленты.</summary>
        OffBoard = 3,
        /// <summary>Значение enum вне диапазона.</summary>
        InvalidDirection = 4,
    }

    /// <summary>Результат хода (или таймаута окна). Неизменяемый, без аллокаций.</summary>
    public readonly struct MoveResult
    {
        /// <summary>Конь действительно прыгнул (ход принят).</summary>
        public bool Landed { get; }
        /// <summary>Приземлился на метку (в т.ч. при «ПРОЧИТАН» и «ОБМАНУЛ»).</summary>
        public bool Hit { get; }
        /// <summary>«ПРОЧИТАН»: прыгнул на клетку, предсказанную Мимиком.</summary>
        public bool Predicted { get; }
        /// <summary>«ОБМАНУЛ»: на развилке с Мимиком выбрал другую метку.</summary>
        public bool Fooled { get; }
        /// <summary>Энергия после хода.</summary>
        public int Energy { get; }

        public MoveOutcome Outcome { get; }
        public MoveReject Reject { get; }
        public JumpDir Dir { get; }
        public Cell From { get; }
        public Cell To { get; }
        /// <summary>Фактическое изменение энергии за ход (с учётом расхода окна и ограничения 0..Max).</summary>
        public int EnergyDelta { get; }
        public int WindowIndex { get; }
        /// <summary>С клетки было достижимо ровно 2 метки.</summary>
        public bool WasFork { get; }
        /// <summary>Развилка с Мимиком (прогноз был записан в журнал до ввода).</summary>
        public bool WasMimic { get; }
        /// <summary>Расход окна не списан (кураж).</summary>
        public bool CostWaived { get; }
        /// <summary>Этот ход включил кураж.</summary>
        public bool CourageTriggered { get; }
        /// <summary>Этот ход включил пощаду: Мимик отступает до конца фазы (см. GameSession.OnMercy).</summary>
        public bool MercyTriggered { get; }
        /// <summary>«Блеф»: «ОБМАНУЛ», когда Мимик был уверен в прогнозе не меньше BluffConfidencePercent (+энергия, ×очки).</summary>
        public bool IsBluff { get; }
        /// <summary>Для «ОБМАНУЛ»: длина серии подряд вместе с этим ходом (1, 2, 3...); иначе 0.</summary>
        public int FooledStreak { get; }
        /// <summary>Тип цели уровня (ReachRow в бесконечном режиме).</summary>
        public LevelGoalType GoalType { get; }
        /// <summary>Прогресс цели после этого хода (ряд коня или собранные метки; 0 в бесконечном режиме).</summary>
        public int GoalProgress { get; }
        /// <summary>Целевое значение уровня (0 в бесконечном режиме).</summary>
        public int GoalTarget { get; }
        /// <summary>Есть ли у сессии цель уровня.</summary>
        public bool HasGoal => GoalTarget > 0;

        internal MoveResult(bool landed, bool hit, bool predicted, bool fooled, int energy, MoveOutcome outcome,
            MoveReject reject, JumpDir dir, Cell from, Cell to, int energyDelta, int windowIndex, bool wasFork,
            bool wasMimic, bool costWaived, bool courageTriggered, bool mercyTriggered = false, bool isBluff = false,
            int fooledStreak = 0, LevelGoalType goalType = LevelGoalType.ReachRow, int goalProgress = 0, int goalTarget = 0)
        {
            Landed = landed;
            Hit = hit;
            Predicted = predicted;
            Fooled = fooled;
            Energy = energy;
            Outcome = outcome;
            Reject = reject;
            Dir = dir;
            From = from;
            To = to;
            EnergyDelta = energyDelta;
            WindowIndex = windowIndex;
            WasFork = wasFork;
            WasMimic = wasMimic;
            CostWaived = costWaived;
            CourageTriggered = courageTriggered;
            MercyTriggered = mercyTriggered;
            IsBluff = isBluff;
            FooledStreak = fooledStreak;
            GoalType = goalType;
            GoalProgress = goalProgress;
            GoalTarget = goalTarget;
        }

        internal static MoveResult Rejected(MoveReject reason, JumpDir dir, Cell at, int energy, int window,
            LevelGoalType goalType = LevelGoalType.ReachRow, int goalProgress = 0, int goalTarget = 0)
        {
            return new MoveResult(false, false, false, false, energy, MoveOutcome.Rejected, reason, dir, at, at, 0,
                window, false, false, false, false, false, false, 0, goalType, goalProgress, goalTarget);
        }

        public override string ToString()
        {
            if (Outcome == MoveOutcome.Rejected) return "Rejected(" + Reject + ") " + Dir;
            if (Outcome == MoveOutcome.Timeout) return "#" + WindowIndex + " Timeout E=" + Energy + " (" + EnergyDelta + ")";
            return "#" + WindowIndex + " " + Dir + " " + From + "->" + To + " " + Outcome + " E=" + Energy + " (" + EnergyDelta + ")";
        }
    }

    /// <summary>Легальный ход из текущей клетки.</summary>
    public readonly struct LegalMove
    {
        public readonly JumpDir Dir;
        public readonly Cell Target;
        /// <summary>На целевой клетке есть метка.</summary>
        public readonly bool HasMark;

        public LegalMove(JumpDir dir, Cell target, bool hasMark)
        {
            Dir = dir;
            Target = target;
            HasMark = hasMark;
        }

        public override string ToString() => Dir + "->" + Target + (HasMark ? " *" : "");
    }

    /// <summary>
    /// Описание окна решения. Прогноз Мимика здесь НЕ раскрывается — только факт, что он сделан
    /// (раскрывается в журнале после хода).
    /// </summary>
    public readonly struct WindowInfo
    {
        public readonly int Index;
        public readonly long OpenMicros;
        public readonly long DeadlineMicros;
        public readonly WavePhase Phase;
        public readonly int Cycle;
        public readonly Cell From;
        /// <summary>Сколько легальных ходов ведут на метку.</summary>
        public readonly int MarkTargets;
        public readonly bool IsFork;
        /// <summary>Развилка с Мимиком: прогноз уже записан в журнал.</summary>
        public readonly bool IsMimic;
        /// <summary>Два направления развилки (валидны при IsFork), ForkA &lt; ForkB.</summary>
        public readonly JumpDir ForkA;
        public readonly JumpDir ForkB;
        /// <summary>Кураж: расход этого окна не списывается.</summary>
        public readonly bool CourageActive;
        /// <summary>Пощада: Мимик отступил, развилки в этом окне без прогноза (до конца фазы Мимика).</summary>
        public readonly bool MercyActive;
        /// <summary>
        /// Уверенность Мимика в прогнозе этого окна, 50..100; 0 — прогноза нет. Направление не раскрывается.
        /// </summary>
        public readonly int MimicConfidencePercent;
        /// <summary>Сколько энергии спишет это окно как расход (0 под куражом; с позднего цикла больше).</summary>
        public readonly int WindowCost;
        /// <summary>Обучающий Мимик: прогноз этого окна открыт игроку до хода (см. OpenPrediction).</summary>
        public bool IsOpenPrediction => OpenPrediction.HasValue;
        /// <summary>Направление прогноза, если он открыт (обучающие развилки нового профиля); иначе null.</summary>
        public readonly JumpDir? OpenPrediction;
        /// <summary>Штраф за промах мимо метки в этом окне (меньше в мягком старте; расход окна — отдельно).</summary>
        public readonly int MissPenalty;
        /// <summary>Штраф «ПРОЧИТАН» в этом окне (меньше в обучении и в забегах новичка; расход окна — отдельно).</summary>
        public readonly int ReadPenalty;
        /// <summary>Мягкий старт: расход окна и/или штраф за промах в этом окне ещё не вернулись к обычным.</summary>
        public readonly bool SoftStart;
        /// <summary>Тип цели уровня (ReachRow в бесконечном режиме).</summary>
        public readonly LevelGoalType GoalType;
        /// <summary>Текущий прогресс цели на момент открытия окна (ряд коня или собранные метки; 0 в бесконечном режиме).</summary>
        public readonly int GoalProgress;
        /// <summary>Целевое значение уровня (GoalRow при ReachRow, GoalMarks при CollectMarks; 0 в бесконечном режиме).</summary>
        public readonly int GoalTarget;
        /// <summary>Есть ли у сессии цель уровня.</summary>
        public bool HasGoal => GoalTarget > 0;

        internal WindowInfo(int index, long openMicros, long deadlineMicros, WavePhase phase, int cycle, Cell from,
            int markTargets, bool isFork, bool isMimic, JumpDir forkA, JumpDir forkB, bool courageActive, bool mercyActive,
            int mimicConfidencePercent, int windowCost, JumpDir? openPrediction = null, int missPenalty = 0,
            int readPenalty = 0, bool softStart = false, LevelGoalType goalType = LevelGoalType.ReachRow,
            int goalProgress = 0, int goalTarget = 0)
        {
            OpenPrediction = openPrediction;
            MissPenalty = missPenalty;
            ReadPenalty = readPenalty;
            SoftStart = softStart;
            GoalType = goalType;
            GoalProgress = goalProgress;
            GoalTarget = goalTarget;
            Index = index;
            OpenMicros = openMicros;
            DeadlineMicros = deadlineMicros;
            Phase = phase;
            Cycle = cycle;
            From = from;
            MarkTargets = markTargets;
            IsFork = isFork;
            IsMimic = isMimic;
            ForkA = forkA;
            ForkB = forkB;
            CourageActive = courageActive;
            MercyActive = mercyActive;
            MimicConfidencePercent = mimicConfidencePercent;
            WindowCost = windowCost;
        }

        /// <summary>Максимум на решение, с (ход раньше сразу закрывает окно).</summary>
        public float DurationSeconds => (DeadlineMicros - OpenMicros) / 1_000_000f;

        public override string ToString()
        {
            return "Window #" + Index + " " + Phase + " at " + From + (IsMimic ? " MIMIC " + ForkA + "|" + ForkB : (IsFork ? " fork" : ""));
        }
    }

    /// <summary>Запись ввода для повтора/проверки на сервере.</summary>
    public readonly struct InputRecord
    {
        public readonly int WindowIndex;
        public readonly long ClockMicros;
        public readonly JumpDir Dir;

        public InputRecord(int windowIndex, long clockMicros, JumpDir dir)
        {
            WindowIndex = windowIndex;
            ClockMicros = clockMicros;
            Dir = dir;
        }

        public override string ToString() => "#" + WindowIndex + "@" + ClockMicros + "us " + Dir;
    }
}
