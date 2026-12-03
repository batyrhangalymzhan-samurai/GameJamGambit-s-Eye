using System;
using System.Collections.Generic;
using Horse.Core;
using Horse.Gameplay.Enemies;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Horse.Gameplay
{
    /// <summary>Connects board enemies to a run. Placement depends only on the seed and the row number.</summary>
    internal sealed class EnemyDirector : IDisposable
    {
        const int FirstRow = 10, RowsPerEnemy = 7;
        static readonly EnemyType[] PackA = { EnemyType.Boggle, EnemyType.Quickling, EnemyType.Magmin, EnemyType.Mimic };

        readonly Transform board;
        readonly Action<string> showEvent;
        readonly List<(EnemyType type, Cell cell)> queue = new List<(EnemyType, Cell)>();
        readonly List<PackAEnemy> units = new List<PackAEnemy>();
        PackAEncounter packA;
        int seed;
        bool enabled, jumped;

        public string Status { get; private set; } = "";

        public EnemyDirector(Transform parent, Action<string> showEvent)
        {
            this.showEvent = showEvent;
            board = new GameObject("Enemy board").transform;
            board.SetParent(parent, false);
        }

        public void Begin(int runSeed, bool withEnemies, Action<int> spendEnergy)
        {
            Clear();
            seed = runSeed;
            enabled = withEnemies;
            packA = new PackAEncounter(spendEnergy);
            packA.Effect += effect => showEvent(Describe(effect));
        }

        public void RowSpawned(RowData row)
        {
            if (!enabled || row.Index < FirstRow) return;
            uint roll = Hash(seed, row.Index / RowsPerEnemy);
            if (row.Index % RowsPerEnemy != (int)(roll % RowsPerEnemy)) return;
            // Never on a mark: marks stay a choice about the Eye, not about a monster.
            int free = row.Columns - row.MarkCount;
            if (free <= 0) return;
            int pick = (int)((roll >> 8) % (uint)free);
            for (int col = 0; col < row.Columns; col++)
            {
                if (row.HasMark(col) || pick-- > 0) continue;
                queue.Add((PackA[(roll >> 20) % (uint)PackA.Length], new Cell(col, row.Index)));
                return;
            }
        }

        /// <summary>Call when a decision window opens. Closes the previous turn and opens the next one.</summary>
        public void NextTurn(Cell player, int sweepRow, ThemeData theme)
        {
            if (packA == null) return;
            if (jumped) packA.Land(player);
            jumped = false;
            packA.EndTurn();
            for (int i = units.Count - 1; i >= 0; i--)
            {
                if (units[i].Cell.Row >= sweepRow) continue;
                packA.Despawn(units[i]);
                units.RemoveAt(i);
            }
            foreach (var (type, cell) in queue) units.Add(packA.Spawn(type, cell, board, theme));
            queue.Clear();
            packA.BeginTurn(player);
        }

        public bool TryBeginJump()
        {
            if (packA == null) return true;
            if (!packA.TryBeginJump()) return false;
            jumped = true;
            return true;
        }

        public void Tick(float dt, Vector3 boardOrigin)
        {
            board.position = boardOrigin;
            if (packA == null) return;
            packA.TickVisuals(dt);
            Status = packA.DelaySeconds > 0 ? GameStrings.EnemyStatusHeld
                : packA.ExtraJumpCost > 0 ? string.Format(GameStrings.EnemyStatusGlueFormat, packA.ExtraJumpCost)
                : packA.BurningTurns > 0 ? string.Format(GameStrings.EnemyStatusBurnFormat, packA.BurningTurns)
                : "";
        }

        public void Clear()
        {
            packA?.Dispose();
            packA = null;
            units.Clear();
            queue.Clear();
            jumped = false;
            Status = "";
        }

        public void Dispose()
        {
            Clear();
            if (board) Object.Destroy(board.gameObject);
        }

        static uint Hash(int seed, int band)
        {
            unchecked
            {
                uint h = (uint)seed * 2654435761u ^ (uint)band * 2246822519u;
                h = (h ^ (h >> 15)) * 3266489917u;
                h = (h ^ (h >> 13)) * 668265263u;
                return h ^ (h >> 16);
            }
        }

        static string Describe(PlayerEffect effect)
        {
            switch (effect)
            {
                case PlayerEffect.Slip: return GameStrings.EnemySlip;
                case PlayerEffect.Glue: return GameStrings.EnemyGlue;
                case PlayerEffect.Grab: return GameStrings.EnemyGrab;
                case PlayerEffect.Burn: return GameStrings.EnemyBurn;
                case PlayerEffect.Dagger: return GameStrings.EnemyDagger;
                case PlayerEffect.LavaBlast: return GameStrings.EnemyLavaBlast;
                case PlayerEffect.Pseudopod: return GameStrings.EnemyPseudopod;
                default: return GameStrings.EnemyAcidBite;
            }
        }
    }
}
