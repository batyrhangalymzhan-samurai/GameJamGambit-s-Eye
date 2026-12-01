using System.Text;

namespace Horse.Core
{
    /// <summary>Фаза волны (директор волн): спокойно → развилки с Мимиком → передышка.</summary>
    public enum WavePhase : byte
    {
        Calm = 0,
        Mimic = 1,
        Breather = 2,
    }

    /// <summary>
    /// Один ряд ленты. Неизменяемый. Метки — битовая маска по колонкам (бит c = метка в колонке c).
    /// </summary>
    public readonly struct RowData
    {
        /// <summary>Номер ряда (0 — стартовый, растёт вперёд).</summary>
        public readonly int Index;
        public readonly int MarkMask;
        public readonly WavePhase Phase;
        /// <summary>Номер блока генератора (см. WaveDirector.GetBlockForRow; длина блока зависит от фазы).</summary>
        public readonly int Block;
        /// <summary>Номер цикла волн (растёт со сложностью).</summary>
        public readonly int Cycle;

        public readonly int Columns;

        public RowData(int index, int markMask, WavePhase phase, int block, int cycle)
            : this(index, markMask, phase, block, cycle, GameParams.DefaultColumns) { }

        public RowData(int index, int markMask, WavePhase phase, int block, int cycle, int columns)
        {
            Columns = columns;
            Index = index;
            MarkMask = markMask;
            Phase = phase;
            Block = block;
            Cycle = cycle;
        }

        public bool HasMark(int col) => col >= 0 && col < 31 && ((MarkMask >> col) & 1) != 0;

        public int MarkCount => Bits.PopCount(MarkMask);

        /// <summary>Строка вида "x.x.." для логов (columns — ширина ленты).</summary>
        public string ToPattern(int columns)
        {
            var sb = new StringBuilder(columns);
            for (int c = 0; c < columns; c++) sb.Append(HasMark(c) ? 'x' : '.');
            return sb.ToString();
        }

        public override string ToString() => "Row " + Index + " [" + ToPattern(Columns) + "] " + Phase;
    }
}
