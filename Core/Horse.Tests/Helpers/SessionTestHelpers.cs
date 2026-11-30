using System.Collections.Generic;
using Horse.Core;
using Horse.Sim.CoreApi;
using NUnit.Framework;

namespace Horse.Tests.Helpers
{
    internal static class SessionTestHelpers
    {
        public const float DefaultDt = 0.05f;

        /// <summary>
        /// Navigates the knight to any target column in [0..4] using only legal forward moves.
        /// Guaranteed reachable within 4 moves from any column in [0..4].
        /// </summary>
        public static bool NavigateToColumn(TrackedGameSession session, int targetColumn, float dt = DefaultDt)
        {
            if (session.Horse.Col == targetColumn)
            {
                return true;
            }

            for (int dr = 1; dr <= 4; dr++)
            {
                if (KnightReachabilitySolver.TryFindShortestPath(
                        session.Horse.Col,
                        session.Horse.Row,
                        targetColumn,
                        session.Horse.Row + dr,
                        out List<JumpDir> path))
                {
                    for (int i = 0; i < path.Count && session.IsRunning; i++)
                    {
                        if (!session.CanMove)
                        {
                            session.AdvanceToNextWindow(dt);
                            if (!session.IsRunning) return false;
                        }

                        MoveResult res = session.TryMove(path[i]);
                        if (!res.Landed) return false;

                        if (session.IsRunning)
                        {
                            session.AdvanceToNextWindow(dt);
                        }
                    }

                    return session.IsRunning && session.Horse.Col == targetColumn;
                }
            }

            return false;
        }

        /// <summary>
        /// Creates a fresh GameSession(seed), starts it, and replays an exact deterministic
        /// sequence of window moves so counterfactual tests can branch from identical prior state.
        /// </summary>
        public static TrackedGameSession ReplayPrefix(
            int seed,
            IReadOnlyList<JumpDir> prefixMoves,
            float dt = DefaultDt,
            GameParams parameters = null)
        {
            var session = new TrackedGameSession(seed, parameters: parameters);
            session.Start();

            for (int i = 0; i < prefixMoves.Count; i++)
            {
                Assert.That(session.IsRunning, Is.True,
                    $"Session ended unexpectedly during prefix replay at step {i}.");
                Assert.That(session.CanMove, Is.True,
                    $"Expected CanMove=true at prefix step {i}.");

                MoveResult res = session.TryMove(prefixMoves[i]);
                Assert.That(res.Landed, Is.True,
                    $"Prefix move {prefixMoves[i]} failed to land at step {i} (reject={res.Reject}).");

                if (session.IsRunning)
                {
                    session.AdvanceToNextWindow(dt);
                }
            }

            return session;
        }
    }
}
