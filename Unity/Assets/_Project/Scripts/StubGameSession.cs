using System;
using System.Collections.Generic;

namespace Horse.Gameplay
{
    public sealed class StubGameSession : IGameSession
    {
        static readonly int[] Deltas = { -2, -1, 1, 2 };
        readonly List<LegalMove> moves = new List<LegalMove>(4);
        readonly Random random;
        int lastRow, turns, predicted;
        bool alive;

        public Cell Position { get; private set; }
        public int Score { get; private set; }
        public float Energy { get; private set; }
        public event Action<int> OnRowSpawned;
        public event Action<LegalMove, MoveResult> OnMoved;
        public event Action OnGameOver;

        public StubGameSession() : this(new Random()) { }
        public StubGameSession(Random random) { this.random = random; }

        public void Start()
        {
            Position = new Cell(2, 0);
            Energy = 1;
            Score = turns = 0;
            alive = true;
            lastRow = -9;
            SpawnAhead();
            RefreshMoves();
        }

        public IReadOnlyList<LegalMove> GetLegalMoves() => alive ? moves : Array.Empty<LegalMove>();

        public void Tick(float dt)
        {
            if (!alive || !(dt > 0)) return;
            Energy = Math.Max(0f, Energy - dt * 0.055f);
            CheckGameOver();
        }

        public MoveResult TryMove(MoveDirection dir)
        {
            int index = 0;
            while (index < moves.Count && moves[index].Direction != dir) index++;
            if (!alive || index == moves.Count)
                return new MoveResult(false, false, false, false, Energy);

            var move = moves[index];
            bool hit = move.Fork && index == predicted;
            bool fooled = move.Fork && !hit;
            Position = move.Target;
            turns++;
            Score += (Math.Abs(move.ColumnDelta) == 1 ? 2 : 1) + (fooled ? 3 : 0);
            Energy = Math.Min(1f, Math.Max(0f, Energy + (hit ? -0.32f : fooled ? 0.24f : -0.012f)));
            var result = new MoveResult(true, hit, hit, fooled, Energy);
            SpawnAhead();
            RefreshMoves();
            OnMoved?.Invoke(move, result);
            CheckGameOver();
            return result;
        }

        void SpawnAhead()
        {
            while (lastRow < Position.Row + 15)
            {
                lastRow++;
                OnRowSpawned?.Invoke(lastRow);
            }
        }

        void RefreshMoves()
        {
            moves.Clear();
            for (int i = 0; i < Deltas.Length; i++)
            {
                int dx = Deltas[i];
                int column = Position.Column + dx;
                if (column < 0 || column >= 5) continue;
                var target = new Cell(column, Position.Row + 3 - Math.Abs(dx));
                moves.Add(new LegalMove((MoveDirection)i, target, dx, false));
            }
            predicted = -1;
            if (turns % 3 != 1) return;
            int first = random.Next(moves.Count);
            int second = (first + 1 + random.Next(moves.Count - 1)) % moves.Count;
            MarkFork(first);
            MarkFork(second);
            predicted = random.Next(2) == 0 ? first : second;
        }

        void MarkFork(int index)
        {
            var move = moves[index];
            moves[index] = new LegalMove(move.Direction, move.Target, move.ColumnDelta, true);
        }

        void CheckGameOver()
        {
            if (Energy > 0 || !alive) return;
            alive = false;
            OnGameOver?.Invoke();
        }
    }
}
