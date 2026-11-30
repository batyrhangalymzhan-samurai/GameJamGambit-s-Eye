using System;
using System.Collections.Generic;

namespace Horse.Core
{
    /// <summary>
    /// Четыре хода конём, только вперёд (строка растёт «вперёд», навстречу ленте).
    /// «Long» — длинный прыжок вперёд (+2 ряда), «Wide» — широкий в сторону (+1 ряд).
    /// </summary>
    public enum JumpDir : byte
    {
        /// <summary>(−2, +1)</summary>
        WideLeft = 0,
        /// <summary>(−1, +2)</summary>
        LongLeft = 1,
        /// <summary>(+1, +2)</summary>
        LongRight = 2,
        /// <summary>(+2, +1)</summary>
        WideRight = 3,
    }

    public static class JumpDirs
    {
        public const int Count = 4;

        private static readonly JumpDir[] AllArray = { JumpDir.WideLeft, JumpDir.LongLeft, JumpDir.LongRight, JumpDir.WideRight };

        /// <summary>Все направления в каноническом порядке (порядок важен для детерминизма).</summary>
        public static IReadOnlyList<JumpDir> All => AllArray;

        public static bool IsValid(this JumpDir d) => (byte)d < Count;

        public static int DeltaCol(this JumpDir d)
        {
            switch (d)
            {
                case JumpDir.WideLeft: return -2;
                case JumpDir.LongLeft: return -1;
                case JumpDir.LongRight: return 1;
                case JumpDir.WideRight: return 2;
                default: throw new ArgumentOutOfRangeException(nameof(d));
            }
        }

        public static int DeltaRow(this JumpDir d)
        {
            switch (d)
            {
                case JumpDir.WideLeft: return 1;
                case JumpDir.LongLeft: return 2;
                case JumpDir.LongRight: return 2;
                case JumpDir.WideRight: return 1;
                default: throw new ArgumentOutOfRangeException(nameof(d));
            }
        }

        /// <summary>Длинный прыжок вперёд (+2 ряда).</summary>
        public static bool IsLong(this JumpDir d) => d == JumpDir.LongLeft || d == JumpDir.LongRight;

        public static bool IsRight(this JumpDir d) => d == JumpDir.LongRight || d == JumpDir.WideRight;

        public static Cell Apply(this JumpDir d, Cell from) => new Cell(from.Col + d.DeltaCol(), from.Row + d.DeltaRow());
    }

    /// <summary>Клетка ленты: колонка 0..Columns-1, ряд ≥ 0 (растёт вперёд).</summary>
    public readonly struct Cell : IEquatable<Cell>
    {
        public readonly int Col;
        public readonly int Row;

        public Cell(int col, int row) { Col = col; Row = row; }

        public bool Equals(Cell other) => Col == other.Col && Row == other.Row;
        public override bool Equals(object obj) => obj is Cell c && Equals(c);
        public override int GetHashCode() => unchecked(Row * 31 + Col);
        public static bool operator ==(Cell a, Cell b) => a.Equals(b);
        public static bool operator !=(Cell a, Cell b) => !a.Equals(b);
        public override string ToString() => "(" + Col + "," + Row + ")";
    }
}
