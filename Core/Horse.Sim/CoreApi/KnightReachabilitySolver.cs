using System.Collections.Generic;
using Horse.Core;

namespace Horse.Sim.CoreApi
{
    /// <summary>
    /// Independent reachability verifier on the 5-column forward knight DAG.
    /// Verifies both immediate 1-window reachability (from any landing cell (c, y) to rows y+1/y+2)
    /// and multi-step shortest paths across the ribbon.
    /// </summary>
    public static class KnightReachabilitySolver
    {
        /// <summary>
        /// Counts how many legal 1-move forward knight jumps from column `col` at row `y`
        /// land directly on a mark in `rowPlus1` (for dy=+1) or `rowPlus2` (for dy=+2).
        /// </summary>
        public static int CountImmediateReachableMarks(int col, RowData rowPlus1, RowData rowPlus2)
        {
            if (!KnightGeometry.IsValidColumn(col))
            {
                return 0;
            }

            int count = 0;
            for (int i = 0; i < KnightGeometry.AllowedDeltas.Length; i++)
            {
                GridDelta d = KnightGeometry.AllowedDeltas[i];
                int targetCol = col + d.Dx;
                if (!KnightGeometry.IsValidColumn(targetCol))
                {
                    continue;
                }

                bool hasMark = d.Dy == 1
                    ? rowPlus1.HasMark(targetCol)
                    : rowPlus2.HasMark(targetCol);

                if (hasMark)
                {
                    count++;
                }
            }

            return count;
        }

        /// <summary>
        /// Returns minimum number of forward knight moves from (startCol, startRow) to
        /// (targetCol, targetRow) staying within columns [0..4], or -1 if unreachable.
        /// </summary>
        public static int GetMinMoves(int startCol, int startRow, int targetCol, int targetRow)
        {
            if (!KnightGeometry.IsValidColumn(startCol) || !KnightGeometry.IsValidColumn(targetCol))
            {
                return -1;
            }

            int deltaRow = targetRow - startRow;
            if (deltaRow < 0)
            {
                return -1;
            }

            if (deltaRow == 0)
            {
                return startCol == targetCol ? 0 : -1;
            }

            const int inf = int.MaxValue;
            int[,] dp = new int[deltaRow + 1, KnightGeometry.ColumnCount];
            for (int r = 0; r <= deltaRow; r++)
            {
                for (int c = 0; c < KnightGeometry.ColumnCount; c++)
                {
                    dp[r, c] = inf;
                }
            }

            dp[0, startCol] = 0;

            for (int r = 0; r < deltaRow; r++)
            {
                for (int c = 0; c < KnightGeometry.ColumnCount; c++)
                {
                    int cur = dp[r, c];
                    if (cur == inf)
                    {
                        continue;
                    }

                    int nextSteps = cur + 1;
                    for (int m = 0; m < KnightGeometry.AllowedDeltas.Length; m++)
                    {
                        GridDelta d = KnightGeometry.AllowedDeltas[m];
                        int nc = c + d.Dx;
                        int nr = r + d.Dy;
                        if (nc >= KnightGeometry.MinColumn && nc <= KnightGeometry.MaxColumn && nr <= deltaRow)
                        {
                            if (nextSteps < dp[nr, nc])
                            {
                                dp[nr, nc] = nextSteps;
                            }
                        }
                    }
                }
            }

            int result = dp[deltaRow, targetCol];
            return result == inf ? -1 : result;
        }

        /// <summary>
        /// Computes an exact shortest legal move path from (startCol, startRow) to (targetCol, targetRow).
        /// </summary>
        public static bool TryFindShortestPath(
            int startCol,
            int startRow,
            int targetCol,
            int targetRow,
            out List<JumpDir> path)
        {
            path = new List<JumpDir>();

            if (!KnightGeometry.IsValidColumn(startCol) || !KnightGeometry.IsValidColumn(targetCol))
            {
                return false;
            }

            int deltaRow = targetRow - startRow;
            if (deltaRow < 0)
            {
                return false;
            }

            if (deltaRow == 0)
            {
                return startCol == targetCol;
            }

            const int inf = int.MaxValue;
            int[,] dist = new int[deltaRow + 1, KnightGeometry.ColumnCount];
            int[,] prevCol = new int[deltaRow + 1, KnightGeometry.ColumnCount];
            int[,] prevRow = new int[deltaRow + 1, KnightGeometry.ColumnCount];
            JumpDir[,] prevDir = new JumpDir[deltaRow + 1, KnightGeometry.ColumnCount];

            for (int r = 0; r <= deltaRow; r++)
            {
                for (int c = 0; c < KnightGeometry.ColumnCount; c++)
                {
                    dist[r, c] = inf;
                    prevCol[r, c] = -1;
                    prevRow[r, c] = -1;
                }
            }

            dist[0, startCol] = 0;

            for (int r = 0; r < deltaRow; r++)
            {
                for (int c = 0; c < KnightGeometry.ColumnCount; c++)
                {
                    int cur = dist[r, c];
                    if (cur == inf)
                    {
                        continue;
                    }

                    int nextSteps = cur + 1;
                    for (int m = 0; m < KnightGeometry.AllDirections.Length; m++)
                    {
                        JumpDir dir = KnightGeometry.AllDirections[m];
                        GridDelta d = KnightGeometry.ExpectedDelta(dir);
                        int nc = c + d.Dx;
                        int nr = r + d.Dy;
                        if (nc >= KnightGeometry.MinColumn && nc <= KnightGeometry.MaxColumn && nr <= deltaRow)
                        {
                            if (nextSteps < dist[nr, nc])
                            {
                                dist[nr, nc] = nextSteps;
                                prevCol[nr, nc] = c;
                                prevRow[nr, nc] = r;
                                prevDir[nr, nc] = dir;
                            }
                        }
                    }
                }
            }

            if (dist[deltaRow, targetCol] == inf)
            {
                return false;
            }

            int curC = targetCol;
            int curR = deltaRow;
            while (curR > 0)
            {
                path.Add(prevDir[curR, curC]);
                int pc = prevCol[curR, curC];
                int pr = prevRow[curR, curC];
                curC = pc;
                curR = pr;
            }

            path.Reverse();
            return true;
        }

        public static int GetReachableColumnMask(int startCol, int deltaRow)
        {
            if (!KnightGeometry.IsValidColumn(startCol) || deltaRow < 0)
            {
                return 0;
            }

            if (deltaRow == 0)
            {
                return 1 << startCol;
            }

            bool[,] reach = new bool[deltaRow + 1, KnightGeometry.ColumnCount];
            reach[0, startCol] = true;

            for (int r = 0; r < deltaRow; r++)
            {
                for (int c = 0; c < KnightGeometry.ColumnCount; c++)
                {
                    if (!reach[r, c])
                    {
                        continue;
                    }

                    for (int m = 0; m < KnightGeometry.AllowedDeltas.Length; m++)
                    {
                        GridDelta d = KnightGeometry.AllowedDeltas[m];
                        int nc = c + d.Dx;
                        int nr = r + d.Dy;
                        if (nc >= KnightGeometry.MinColumn && nc <= KnightGeometry.MaxColumn && nr <= deltaRow)
                        {
                            reach[nr, nc] = true;
                        }
                    }
                }
            }

            int mask = 0;
            for (int c = 0; c < KnightGeometry.ColumnCount; c++)
            {
                if (reach[deltaRow, c])
                {
                    mask |= 1 << c;
                }
            }

            return mask;
        }
    }
}
