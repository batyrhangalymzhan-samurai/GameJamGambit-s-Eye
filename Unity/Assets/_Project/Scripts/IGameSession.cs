using System;
using System.Collections.Generic;

namespace Horse.Gameplay
{
    public enum MoveDirection { FarLeft, NearLeft, NearRight, FarRight }

    public readonly struct Cell
    {
        public readonly int Column, Row;
        public Cell(int column, int row) { Column = column; Row = row; }
    }

    public readonly struct LegalMove
    {
        public readonly MoveDirection Direction;
        public readonly Cell Target;
        // Signed horizontal travel in one-metre columns.
        public readonly int ColumnDelta;
        public readonly bool Fork;

        public LegalMove(MoveDirection direction, Cell target, int columnDelta, bool fork)
        {
            Direction = direction;
            Target = target;
            ColumnDelta = columnDelta;
            Fork = fork;
        }
    }

    public readonly struct MoveResult
    {
        public readonly bool Landed, Hit, Predicted, Fooled;
        public readonly float Energy;

        public MoveResult(bool landed, bool hit, bool predicted, bool fooled, float energy)
        {
            Landed = landed;
            Hit = hit;
            Predicted = predicted;
            Fooled = fooled;
            Energy = energy;
        }
    }

    // Start resets the same instance and publishes the initial rows. TryMove commits
    // synchronously: row events, OnMoved, then OnGameOver for a terminal move.
    // GetLegalMoves is a borrowed view valid until the next session operation.
    public interface IGameSession
    {
        Cell Position { get; }
        int Score { get; }
        float Energy { get; } // 0..1
        void Start();
        void Tick(float dt);
        MoveResult TryMove(MoveDirection dir);
        IReadOnlyList<LegalMove> GetLegalMoves();
        event Action<int> OnRowSpawned;
        event Action<LegalMove, MoveResult> OnMoved;
        event Action OnGameOver;
    }
}
