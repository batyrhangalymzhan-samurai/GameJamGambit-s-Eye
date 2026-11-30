using System;
using System.Collections.Generic;
using Horse.Core;

namespace Horse.Sim.CoreApi
{
    /// <summary>
    /// Event-capturing wrapper around Horse.Core.GameSession.
    /// Drives the exact public API: GameSession(seed), Start, Tick, TryMove(dir),
    /// GetLegalMoves, OnRowSpawned, OnMoved, OnGameOver.
    /// </summary>
    public sealed class TrackedGameSession
    {
        public GameSession Session { get; }
        public int Seed { get; }

        public bool IsGameOver => Session.State == SessionState.GameOver;
        public bool IsRunning => Session.IsRunning;
        public bool CanMove => Session.CanMove;
        public Cell Horse => Session.Horse;
        public int Energy => Session.Energy;
        public WindowInfo CurrentWindow => Session.CurrentWindow;
        public MimicJournal Journal => Session.Journal;
        public RunSummary FinalSummary { get; private set; }

        public int GameOverEventCount { get; private set; }
        public int MovedEventCount { get; private set; }
        public MoveResult? LastMovedEvent { get; private set; }

        private readonly long _jumpDurationMicros;
        private readonly List<RowData> _spawnedRows = new List<RowData>(256);
        public IReadOnlyList<RowData> SpawnedRows => _spawnedRows;

        public event Action<RowData> RowCaptured;

        public TrackedGameSession(int seed, PlayerProfile profile = null, GameParams parameters = null)
        {
            Seed = seed;
            Session = new GameSession(seed, profile, parameters);
            _jumpDurationMicros = Session.Params.JumpDurationMs * 1000L;

            Session.OnRowSpawned += HandleRowSpawned;
            Session.OnMoved += HandleMoved;
            Session.OnGameOver += HandleGameOver;
        }

        public void Start() => Session.Start();

        public void Tick(float deltaTime) => Session.Tick(deltaTime);

        public void TickMicros(long micros) => Session.TickMicros(micros);

        public IReadOnlyList<LegalMove> GetLegalMoves() => Session.GetLegalMoves();

        public MoveResult TryMove(JumpDir dir) => Session.TryMove(dir);

        /// <summary>
        /// Advances time via Tick(dt) until the current window closes and the next window opens
        /// (CanMove becomes true) or GameOver occurs.
        /// </summary>
        public void AdvanceToNextWindow(float dt = 0.05f, int maxTicks = 200)
        {
            int ticks = 0;
            while (Session.IsRunning && !Session.CanMove && ticks < maxTicks)
            {
                Session.Tick(dt);
                ticks++;
            }
        }

        /// <summary>
        /// Advances time cleanly past either the active jump (v0.4.0+: IsJumping == true)
        /// or the remaining decision window deadline (timeout). Leaves the session right at
        /// the start of the next window (or GameOver) without overshooting into it.
        /// </summary>
        public void FinishCurrentWindow()
        {
            if (!Session.IsRunning) return;
            if (Session.IsJumping)
            {
                long remaining = (long)Math.Ceiling((1.0 - Session.JumpProgress) * _jumpDurationMicros);
                if (remaining < 1000L) remaining = 1000L;
                Session.TickMicros(remaining);
                if (Session.IsRunning && Session.IsJumping)
                {
                    Session.TickMicros(1000L);
                }
            }
            else
            {
                long remaining = (long)Math.Ceiling(Session.WindowTimeLeftSeconds * 1_000_000.0) + 1000L;
                Session.TickMicros(remaining);
            }
        }

        private void HandleRowSpawned(RowData row)
        {
            _spawnedRows.Add(row);
            RowCaptured?.Invoke(row);
        }

        private void HandleMoved(MoveResult result)
        {
            MovedEventCount++;
            LastMovedEvent = result;
        }

        private void HandleGameOver(RunSummary summary)
        {
            GameOverEventCount++;
            FinalSummary = summary;
        }
    }
}
