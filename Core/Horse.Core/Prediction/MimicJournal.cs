using System;
using System.Collections;
using System.Collections.Generic;

namespace Horse.Core
{
    public enum MimicVerdict : byte
    {
        /// <summary>Окно ещё идёт.</summary>
        Pending = 0,
        /// <summary>«ПРОЧИТАН» — игрок прыгнул на предсказанную метку.</summary>
        Read = 1,
        /// <summary>«ОБМАНУЛ» — игрок прыгнул на другую метку.</summary>
        Fooled = 2,
        /// <summary>Игрок прыгнул мимо обеих меток.</summary>
        Missed = 3,
        /// <summary>Игрок не успел сходить.</summary>
        Timeout = 4,
        /// <summary>Забег закончился посреди окна (Quit).</summary>
        Abandoned = 5,
    }

    /// <summary>
    /// Запись журнала Мимика. Прогноз фиксируется в конструкторе (readonly) в НАЧАЛЕ окна,
    /// до любого ввода, и больше не меняется. Наружу он раскрывается только после разрешения окна.
    /// </summary>
    public sealed class MimicJournalEntry
    {
        private readonly JumpDir _prediction;
        private readonly int _confidence;

        public int WindowIndex { get; }
        /// <summary>Время открытия окна (момент записи прогноза), мкс от старта.</summary>
        public long CommittedAtMicros { get; }
        public Cell From { get; }
        public JumpDir CandidateA { get; }
        public JumpDir CandidateB { get; }

        public MimicVerdict Verdict { get; private set; }
        public bool IsResolved => Verdict != MimicVerdict.Pending;
        /// <summary>Куда прыгнул игрок (null — не прыгал).</summary>
        public JumpDir? Chosen { get; private set; }

        /// <summary>
        /// Обучающая развилка: прогноз открыт игроку до хода (первые развилки нового профиля).
        /// </summary>
        public bool IsOpen { get; }

        /// <summary>Прогноз Мимика. null, пока окно не разрешено — чтобы UI не мог подсмотреть (кроме открытых развилок).</summary>
        public JumpDir? Prediction => IsResolved || IsOpen ? _prediction : (JumpDir?)null;

        /// <summary>Уверенность Мимика 50..100%. -1, пока окно не разрешено (кроме открытых развилок).</summary>
        public int ConfidencePercent => IsResolved || IsOpen ? _confidence : -1;

        /// <summary>Прогноз без проверки раскрытия — для логики сессии и серверных проверок.</summary>
        internal JumpDir SealedPrediction => _prediction;
        internal int SealedConfidence => _confidence;

        internal MimicJournalEntry(int windowIndex, long committedAt, Cell from, JumpDir a, JumpDir b, JumpDir prediction, int confidence, bool isOpen = false)
        {
            IsOpen = isOpen;
            WindowIndex = windowIndex;
            CommittedAtMicros = committedAt;
            From = from;
            CandidateA = a;
            CandidateB = b;
            _prediction = prediction;
            _confidence = confidence;
            Verdict = MimicVerdict.Pending;
        }

        internal void Resolve(JumpDir? chosen, MimicVerdict verdict)
        {
            if (IsResolved) throw new InvalidOperationException("Запись журнала уже разрешена");
            if (verdict == MimicVerdict.Pending) throw new ArgumentException(nameof(verdict));
            Chosen = chosen;
            Verdict = verdict;
        }

        public override string ToString()
        {
            string pred = IsResolved || IsOpen ? _prediction.ToString() : "?";
            return "#" + WindowIndex + " " + From + " " + CandidateA + "|" + CandidateB + " -> predicted " + pred + ", " + Verdict;
        }
    }

    /// <summary>Журнал прогнозов Мимика за забег (только добавление).</summary>
    public sealed class MimicJournal : IReadOnlyList<MimicJournalEntry>
    {
        private readonly List<MimicJournalEntry> _entries = new List<MimicJournalEntry>(64);

        public int Count => _entries.Count;
        public MimicJournalEntry this[int index] => _entries[index];
        public MimicJournalEntry Last => _entries.Count > 0 ? _entries[_entries.Count - 1] : null;

        internal MimicJournalEntry Commit(int windowIndex, long at, Cell from, JumpDir a, JumpDir b, JumpDir prediction, int confidence, bool isOpen = false)
        {
            var e = new MimicJournalEntry(windowIndex, at, from, a, b, prediction, confidence, isOpen);
            _entries.Add(e);
            return e;
        }

        public IEnumerator<MimicJournalEntry> GetEnumerator() => _entries.GetEnumerator();
        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }
}
