using System;

namespace Horse.Core
{
    /// <summary>
    /// Предсказатель Мимика.
    ///
    /// Модель — цепочка сглаживаний Дирихле (интерполированные n-граммы), целочисленная
    /// (вероятности в ppm, 1 000 000 = 100%), чтобы прогноз совпадал на всех платформах:
    ///
    ///   P ← стартовые веса (правша + любит длинный прыжок)
    ///   P ← сгладить(униграммы ходов, P)            — общая частота 4 прыжков
    ///   P ← сгладить(контекст 1 последний ход, P)   — n-граммы 1..3
    ///   P ← сгладить(контекст 2 последних хода, P)
    ///   P ← сгладить(контекст 3 последних хода, P)
    ///   Pg = результат по глобальной статистике (учится на ВСЕХ ходах, в т.ч. в спокойных фазах)
    ///   Pp ← то же самое поверх Pg, но по статистике именно этой пары направлений на развилке (0..3)
    ///   P  = (100·Pg + PairWeightPercent·Pp) / (100 + PairWeightPercent)
    ///
    /// Последний шаг нормирует парную таблицу: как бы много развилок этой пары ни накопилось,
    /// её вклад не больше PairWeightPercent/100 от вклада глобальной статистики. Поэтому привычка,
    /// показанная в спокойной фазе, продолжает влиять на прогноз в фазе Мимика («прикорм → слом»).
    ///
    /// где сгладить(c, P)[d] = (c[d] + κ·P[d]) / (Σc + κ). Пустой контекст оставляет P без
    /// изменений, поэтому редкие контексты автоматически откатываются к более общим.
    /// Прогноз — та из двух меток развилки, у которой P больше; ничья → по стартовым весам.
    ///
    /// Забывание: на каждой развилке все счётчики умножаются на PredictorDecayPermille/1000
    /// (по умолчанию ×0.90), то есть Мимик помнит примерно последние 1/(1−0.90) = 10 развилок;
    /// на обычном ходе (не развилка) — на PredictorMoveDecayPermille/1000.
    /// Счётчики хранятся в фиксированной точке: одно наблюдение = <see cref="CountScale"/>.
    /// </summary>
    public sealed class MimicPredictor
    {
        public const int Directions = JumpDirs.Count;
        /// <summary>Контекстов на таблицу: 1 + 4 + 16 + 64.</summary>
        public const int Contexts = 85;
        /// <summary>Неупорядоченных пар из 4 направлений.</summary>
        public const int Pairs = 6;
        public const int GlobalTableSize = Contexts * Directions;
        public const int PairTableSize = Pairs * Contexts * Directions;

        internal const long One = 1_000_000;
        /// <summary>Одно наблюдение в таблицах счётчиков (фиксированная точка, чтобы затухание было целочисленным).</summary>
        public const int CountScale = 1000;
        /// <summary>Потолок счётчика (в наблюдениях): дальше контекст делится пополам. 1e6 × 1000 помещается в int.</summary>
        private const int CountCap = 1_000_000 * CountScale;

        private static readonly int[,] PairIndexTable =
        {
            { -1, 0, 1, 2 },
            { 0, -1, 3, 4 },
            { 1, 3, -1, 5 },
            { 2, 4, 5, -1 },
        };

        private readonly int[] _global = new int[GlobalTableSize];
        private readonly int[] _pair = new int[PairTableSize];
        private readonly long[] _prior = new long[Directions];
        private readonly int[] _kGlobal;
        private readonly int[] _kPair;
        private readonly int _decayPermille;
        private readonly int _moveDecayPermille;
        private readonly int _pairWeight;
        private readonly bool _learnForced;
        private readonly long[] _pg = new long[Directions];
        private readonly int[] _hist = new int[3]; // _hist[0] — последний ход
        private int _histLen;
        private readonly long[] _p = new long[Directions];

        public MimicPredictor(GameParams p)
        {
            if (p == null) throw new ArgumentNullException(nameof(p));
            _kGlobal = (int[])p.GlobalSmoothing.Clone();
            _kPair = (int[])p.PairSmoothing.Clone();
            _decayPermille = p.PredictorDecayPermille;
            _moveDecayPermille = p.PredictorMoveDecayPermille;
            _pairWeight = p.PairWeightPercent;
            _learnForced = p.PredictorLearnForcedMoves;
            long r = p.PriorRightPercent, l = p.PriorLongPercent;
            // единицы: % × % = 1/10000 → ×100 = ppm
            _prior[(int)JumpDir.LongRight] = r * l * 100;
            _prior[(int)JumpDir.LongLeft] = (100 - r) * l * 100;
            _prior[(int)JumpDir.WideRight] = r * (100 - l) * 100;
            _prior[(int)JumpDir.WideLeft] = (100 - r) * (100 - l) * 100;
        }

        /// <summary>Сколько последних ходов сейчас в истории (0..3).</summary>
        public int HistoryLength => _histLen;

        /// <summary>Индекс пары направлений развилки 0..5.</summary>
        public static int PairIndex(JumpDir a, JumpDir b)
        {
            if (!a.IsValid() || !b.IsValid() || a == b) throw new ArgumentException("Развилка — это два разных направления");
            return PairIndexTable[(int)a, (int)b];
        }

        /// <summary>
        /// Прогноз для развилки a|b. confidencePercent — доля прогноза среди двух вариантов (50..100).
        /// </summary>
        public JumpDir Predict(JumpDir a, JumpDir b, out int confidencePercent)
        {
            ComputeDistribution(a, b, _p);
            long pa = _p[(int)a], pb = _p[(int)b];
            JumpDir pick;
            if (pa != pb) pick = pa > pb ? a : b;
            else if (_prior[(int)a] != _prior[(int)b]) pick = _prior[(int)a] > _prior[(int)b] ? a : b;
            else pick = (byte)a < (byte)b ? a : b;
            long sum = pa + pb;
            confidencePercent = sum > 0 ? (int)((Math.Max(pa, pb) * 100 + sum / 2) / sum) : 50;
            return pick;
        }

        public JumpDir Predict(JumpDir a, JumpDir b) => Predict(a, b, out _);

        /// <summary>
        /// Полное распределение по 4 направлениям (ppm) с учётом истории и пары развилки a|b.
        /// Для отладки/UI («Мимик уверен на 73%»).
        /// </summary>
        public void ComputeDistribution(JumpDir a, JumpDir b, long[] outPpm)
        {
            if (outPpm == null || outPpm.Length < Directions) throw new ArgumentException(nameof(outPpm));
            int pair = PairIndex(a, b);
            for (int d = 0; d < Directions; d++) outPpm[d] = _prior[d];
            int levels = _histLen;
            for (int n = 0; n <= levels; n++) Smooth(_global, Ctx(n) * Directions, outPpm, _kGlobal[n]);
            for (int d = 0; d < Directions; d++) _pg[d] = outPpm[d];
            int pairBase = pair * Contexts;
            for (int n = 0; n <= levels; n++) Smooth(_pair, (pairBase + Ctx(n)) * Directions, outPpm, _kPair[n]);
            // нормировка: парная статистика весит не больше PairWeightPercent/100 от глобальной
            for (int d = 0; d < Directions; d++)
                outPpm[d] = (100 * _pg[d] + _pairWeight * outPpm[d]) / (100 + _pairWeight);
        }

        /// <summary>
        /// Учесть сделанный ход. Вызывается ПОСЛЕ разрешения окна — прогноз к этому моменту уже записан.
        /// forkA/forkB учитываются, только если wasFork и ход пришёлся на одну из меток развилки.
        /// Ход с развилки сначала «состаривает» всю статистику (затухание), потом добавляется сам.
        /// </summary>
        public void Observe(JumpDir dir, bool wasFork, JumpDir forkA, JumpDir forkB) => Observe(dir, 2, wasFork, forkA, forkB);

        /// <summary>
        /// То же с числом меток, достижимых в этом окне. Ход без выбора (markTargets ≤ 1, а LearnForcedMoves
        /// выключен) не говорит о привычке игрока: он только сдвигает историю n-грамм и «состаривает» статистику.
        /// </summary>
        public void Observe(JumpDir dir, int markTargets, bool wasFork, JumpDir forkA, JumpDir forkB)
        {
            if (!dir.IsValid()) throw new ArgumentOutOfRangeException(nameof(dir));
            Decay(wasFork ? _decayPermille : _moveDecayPermille);
            int d = (int)dir;
            int levels = _histLen;
            if (markTargets >= 2 || _learnForced)
                for (int n = 0; n <= levels; n++) Inc(_global, Ctx(n) * Directions, d);
            if (wasFork && forkA != forkB && (dir == forkA || dir == forkB))
            {
                int pairBase = PairIndex(forkA, forkB) * Contexts;
                for (int n = 0; n <= levels; n++) Inc(_pair, (pairBase + Ctx(n)) * Directions, d);
            }
            _hist[2] = _hist[1];
            _hist[1] = _hist[0];
            _hist[0] = d;
            if (_histLen < 3) _histLen++;
        }

        /// <summary>Забыть последние ходы (новый забег). Статистика сохраняется.</summary>
        public void ResetHistory()
        {
            _histLen = 0;
            _hist[0] = _hist[1] = _hist[2] = 0;
        }

        /// <summary>Умножить все счётчики на decay ‰ (округление вниз — старое со временем обнуляется).</summary>
        private void Decay(int k)
        {
            if (k >= 1000) return;
            for (int i = 0; i < _global.Length; i++)
                if (_global[i] != 0) _global[i] = (int)((long)_global[i] * k / 1000);
            for (int i = 0; i < _pair.Length; i++)
                if (_pair[i] != 0) _pair[i] = (int)((long)_pair[i] * k / 1000);
        }

        internal int[] ExportGlobal() => (int[])_global.Clone();
        internal int[] ExportPair() => (int[])_pair.Clone();

        /// <summary>Загрузить статистику из профиля (в единицах CountScale), оставив carryPercent % от каждого счётчика.</summary>
        internal void ImportCounts(int[] global, int[] pair, int carryPercent)
        {
            if (global != null && global.Length == GlobalTableSize)
                for (int i = 0; i < GlobalTableSize; i++) _global[i] = Scale(global[i], carryPercent);
            if (pair != null && pair.Length == PairTableSize)
                for (int i = 0; i < PairTableSize; i++) _pair[i] = Scale(pair[i], carryPercent);
        }

        private static int Scale(int v, int percent)
        {
            if (v <= 0) return 0;
            long s = (long)v * percent / 100;
            return s > CountCap ? CountCap : (int)s;
        }

        /// <summary>Индекс контекста уровня n (0 — без контекста, n — последние n ходов).</summary>
        private int Ctx(int n)
        {
            switch (n)
            {
                case 0: return 0;
                case 1: return 1 + _hist[0];
                case 2: return 5 + _hist[0] * 4 + _hist[1];
                default: return 21 + _hist[0] * 16 + _hist[1] * 4 + _hist[2];
            }
        }

        private static void Smooth(int[] table, int offset, long[] p, int k)
        {
            long total = 0;
            for (int d = 0; d < Directions; d++) total += table[offset + d];
            if (total == 0) return;
            long kScaled = (long)k * CountScale;
            long denom = total + kScaled;
            for (int d = 0; d < Directions; d++)
                p[d] = (table[offset + d] * One + kScaled * p[d]) / denom;
        }

        private static void Inc(int[] table, int offset, int d)
        {
            if (table[offset + d] > CountCap - CountScale)
                for (int i = 0; i < Directions; i++) table[offset + i] /= 2;
            table[offset + d] += CountScale;
        }
    }
}
