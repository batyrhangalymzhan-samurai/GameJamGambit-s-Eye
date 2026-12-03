using System;
using Horse.Core;
using UnityEditor;
using UnityEngine;

namespace Horse.Gameplay.Enemies.Editor
{
    public static class PackBContractChecks
    {
        [MenuItem("Tools/Enemies/Check Pack B")]
        public static void Run()
        {
            var board = new GameObject("Pack B checks") { hideFlags = HideFlags.HideAndDontSave };
            try
            {
                foreach (EnemyType type in new[] { EnemyType.Darkling, EnemyType.Gargoyle, EnemyType.WillOWisp })
                {
                    GameObject prefab = Resources.Load<GameObject>("PackB/" + type);
                    Require(prefab != null, "Missing prefab: " + type);
                    var instance = UnityEngine.Object.Instantiate(prefab, board.transform);
                    var unit = instance.GetComponent<PackBEnemy>();
                    Require(unit != null && unit is IEnemyUnit, "IEnemyUnit contract: " + type);
                    unit.Initialize(new Cell(2, 2), null);
                    Require(unit.Type == type && unit.IsAlive && unit.Hp == unit.Stats.maxHp, "Initialize: " + type);
                    unit.OnPlayerTurnStart(new Cell(2, 1));
                    unit.OnPlayerLandedOn(new Cell(2, 2));
                    unit.TickVisuals(.2f);
                    unit.OnDefeated();
                    unit.OnDefeated();
                    Require(!unit.IsAlive && unit.Hp == 0, "Idempotent defeat: " + type);
                    UnityEngine.Object.DestroyImmediate(instance);
                }
                CheckDarkling(board.transform);
                CheckGargoyle(board.transform);
                CheckWisp(board.transform);
                Debug.Log("Pack B contract and combat checks passed.");
            }
            finally { UnityEngine.Object.DestroyImmediate(board); }
        }

        static T Spawn<T>(Transform board, EnemyType type) where T : PackBEnemy
        {
            var instance = UnityEngine.Object.Instantiate(Resources.Load<GameObject>("PackB/" + type), board);
            var unit = instance.GetComponent<T>();
            unit.Initialize(new Cell(2, 2), null);
            return unit;
        }

        static void CheckDarkling(Transform board)
        {
            bool bright = false;
            var encounter = new PackBEncounter(_ => bright, () => 100, _ => { });
            var unit = (DarklingEnemy)encounter.Spawn(EnemyType.Darkling, new Cell(2, 2), board, null);
            int ambush = 0, dagger = 0, flash = 0;
            unit.Effect += effect => { if (effect == PackBEffect.Ambush) ambush++; if (effect == PackBEffect.Dagger) dagger++; if (effect == PackBEffect.DeathFlash) flash++; };
            unit.OnPlayerTurnStart(new Cell(2, 1));
            unit.OnPlayerLandedOn(new Cell(2, 2));
            Require(ambush == 1, "Darkling cannot strike twice in a turn");
            bright = true;
            unit.OnPlayerTurnStart(new Cell(2, 1));
            Require(dagger == 0, "Bright Darkling cannot reach adjacent cells");
            unit.OnPlayerLandedOn(new Cell(2, 2));
            Require(dagger == 1, "Bright dagger on its own cell");
            unit.OnDefeated(); unit.OnDefeated();
            Require(flash == 1, "One death flash");
        }

        static void CheckGargoyle(Transform board)
        {
            var unit = Spawn<GargoyleEnemy>(board, EnemyType.Gargoyle);
            int hits = 0;
            unit.Effect += effect => { if (effect == PackBEffect.Bite || effect == PackBEffect.Claws) hits++; };
            Require(unit.IsDisguised, "Gargoyle begins as statue");
            unit.OnPlayerTurnStart(new Cell(2, 1));
            Require(hits == 2 && !unit.IsDisguised, "Bite plus claws wakes Gargoyle");
            unit.OnPlayerTurnStart(new Cell(2, 1));
            Require(hits == 2, "Gargoyle recovery turn");
            unit.OnPlayerTurnStart(new Cell(2, 1));
            Require(hits == 4, "Gargoyle attacks after recovery");
        }

        static void CheckWisp(Transform board)
        {
            var encounter = new PackBEncounter(_ => false, () => WillOWispEnemy.DrainThreshold, _ => { });
            var unit = (WillOWispEnemy)encounter.Spawn(EnemyType.WillOWisp, new Cell(2, 2), board, null);
            int shocks = 0, drains = 0;
            unit.Effect += effect => { if (effect == PackBEffect.Shock) shocks++; if (effect == PackBEffect.LifeDrain) drains++; };
            unit.OnPlayerTurnStart(new Cell(2, 2));
            Require(shocks == 1 && drains == 1, "Wisp shock and low-energy drain");
            unit.OnPlayerTurnStart(new Cell(2, 2));
            unit.OnPlayerTurnStart(new Cell(2, 2));
            Require(unit.IsInvisible && !unit.TryHit(100, 10), "Invisible Wisp cannot be hit");
        }

        static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
    }
}
