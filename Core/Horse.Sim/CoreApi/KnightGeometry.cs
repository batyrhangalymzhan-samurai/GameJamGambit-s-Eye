using System;
using System.Collections.Generic;
using Horse.Core;

namespace Horse.Sim.CoreApi
{
    public readonly struct GridDelta : IEquatable<GridDelta>
    {
        public int Dx { get; }
        public int Dy { get; }

        public GridDelta(int dx, int dy)
        {
            Dx = dx;
            Dy = dy;
        }

        public bool Equals(GridDelta other) => Dx == other.Dx && Dy == other.Dy;
        public override bool Equals(object obj) => obj is GridDelta other && Equals(other);
        public override int GetHashCode() => (Dx * 397) ^ Dy;
        public override string ToString() => $"({(Dx >= 0 ? "+" : "")}{Dx}, {(Dy >= 0 ? "+" : "")}{Dy})";

        public static bool operator ==(GridDelta left, GridDelta right) => left.Equals(right);
        public static bool operator !=(GridDelta left, GridDelta right) => !left.Equals(right);
    }

    /// <summary>
    /// Independent geometry specification for Project Horse:
    /// allowed knight moves are strictly (-2,+1), (-1,+2), (+1,+2), (+2,+1) within 5 columns [0..4].
    /// Kept independent of Horse.Core's own JumpDirs methods so tests genuinely audit the Core.
    /// </summary>
    public static class KnightGeometry
    {
        public const int ColumnCount = 5;
        public const int MinColumn = 0;
        public const int MaxColumn = ColumnCount - 1;
        public const int CenterColumn = 2;

        public static readonly GridDelta WideLeftDelta = new GridDelta(-2, 1);
        public static readonly GridDelta LongLeftDelta = new GridDelta(-1, 2);
        public static readonly GridDelta LongRightDelta = new GridDelta(1, 2);
        public static readonly GridDelta WideRightDelta = new GridDelta(2, 1);

        public static readonly JumpDir[] AllDirections =
        {
            JumpDir.WideLeft,
            JumpDir.LongLeft,
            JumpDir.LongRight,
            JumpDir.WideRight
        };

        public static readonly GridDelta[] AllowedDeltas =
        {
            WideLeftDelta,
            LongLeftDelta,
            LongRightDelta,
            WideRightDelta
        };

        public static bool IsValidColumn(int col) => col >= MinColumn && col <= MaxColumn;

        public static bool IsAllowedDelta(int dx, int dy)
        {
            return (dx == -2 && dy == 1)
                || (dx == -1 && dy == 2)
                || (dx == 1 && dy == 2)
                || (dx == 2 && dy == 1);
        }

        public static bool IsAllowedDelta(GridDelta delta) => IsAllowedDelta(delta.Dx, delta.Dy);

        public static GridDelta ExpectedDelta(JumpDir dir)
        {
            switch (dir)
            {
                case JumpDir.WideLeft: return WideLeftDelta;
                case JumpDir.LongLeft: return LongLeftDelta;
                case JumpDir.LongRight: return LongRightDelta;
                case JumpDir.WideRight: return WideRightDelta;
                default:
                    throw new ArgumentOutOfRangeException(nameof(dir), dir, "Unknown JumpDir.");
            }
        }

        public static bool IsLeft(JumpDir dir) => dir == JumpDir.WideLeft || dir == JumpDir.LongLeft;
        public static bool IsRight(JumpDir dir) => dir == JumpDir.LongRight || dir == JumpDir.WideRight;
        public static bool IsLong(JumpDir dir) => dir == JumpDir.LongLeft || dir == JumpDir.LongRight;

        public static List<JumpDir> GetExpectedLegalDirs(int col)
        {
            var result = new List<JumpDir>(4);
            if (!IsValidColumn(col))
            {
                return result;
            }

            for (int i = 0; i < AllDirections.Length; i++)
            {
                JumpDir dir = AllDirections[i];
                if (IsValidColumn(col + ExpectedDelta(dir).Dx))
                {
                    result.Add(dir);
                }
            }

            return result;
        }

        public static bool TryInferColumnFromLegalMoves(IReadOnlyList<LegalMove> legalMoves, out int column)
        {
            int mask = 0;
            int count = 0;
            for (int i = 0; i < legalMoves.Count; i++)
            {
                JumpDir dir = legalMoves[i].Dir;
                int bit = 1 << (int)dir;
                if ((mask & bit) != 0)
                {
                    column = -1;
                    return false;
                }

                mask |= bit;
                count++;
            }

            for (int c = MinColumn; c <= MaxColumn; c++)
            {
                int expectedMask = 0;
                List<JumpDir> expected = GetExpectedLegalDirs(c);
                for (int i = 0; i < expected.Count; i++)
                {
                    expectedMask |= 1 << (int)expected[i];
                }

                if (mask == expectedMask && count == expected.Count)
                {
                    column = c;
                    return true;
                }
            }

            column = -1;
            return false;
        }
    }
}
