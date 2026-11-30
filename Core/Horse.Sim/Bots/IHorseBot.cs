using System.Collections.Generic;
using Horse.Core;

namespace Horse.Sim.Bots
{
    public readonly struct BotContext
    {
        public Cell Position { get; }
        public int StepIndex { get; }
        public WindowInfo Window { get; }
        public IReadOnlyList<LegalMove> LegalMoves { get; }
        public JumpDir? LastMove { get; }
        public MoveResult? LastResult { get; }

        public BotContext(
            Cell position,
            int stepIndex,
            WindowInfo window,
            IReadOnlyList<LegalMove> legalMoves,
            JumpDir? lastMove,
            MoveResult? lastResult)
        {
            Position = position;
            StepIndex = stepIndex;
            Window = window;
            LegalMoves = legalMoves;
            LastMove = lastMove;
            LastResult = lastResult;
        }
    }

    public interface IHorseBot
    {
        string Id { get; }
        string DisplayName { get; }
        string Description { get; }
        double TargetAccuracyMinPct { get; }
        double TargetAccuracyMaxPct { get; }
        bool HasStrictAccuracyTarget { get; }

        void Reset(int seed);
        JumpDir ChooseMove(BotContext context);
    }

    internal static class BotMoveHelpers
    {
        /// <summary>
        /// Returns legal moves that land on a mark (HasMark == true).
        /// Falls back to all legal moves only if no mark is reachable.
        /// </summary>
        public static List<LegalMove> GetMarkOrAllMoves(IReadOnlyList<LegalMove> legal)
        {
            var marks = new List<LegalMove>(legal.Count);
            for (int i = 0; i < legal.Count; i++)
            {
                if (legal[i].HasMark)
                {
                    marks.Add(legal[i]);
                }
            }

            if (marks.Count > 0)
            {
                return marks;
            }

            for (int i = 0; i < legal.Count; i++)
            {
                marks.Add(legal[i]);
            }

            return marks;
        }

        public static List<LegalMove> FilterBySide(IReadOnlyList<LegalMove> moves, bool wantRight)
        {
            var result = new List<LegalMove>(moves.Count);
            for (int i = 0; i < moves.Count; i++)
            {
                if (moves[i].Dir.IsRight() == wantRight)
                {
                    result.Add(moves[i]);
                }
            }

            return result;
        }

        public static List<LegalMove> FilterByStride(IReadOnlyList<LegalMove> moves, bool wantLong)
        {
            var result = new List<LegalMove>(moves.Count);
            for (int i = 0; i < moves.Count; i++)
            {
                if (moves[i].Dir.IsLong() == wantLong)
                {
                    result.Add(moves[i]);
                }
            }

            return result;
        }
    }
}
