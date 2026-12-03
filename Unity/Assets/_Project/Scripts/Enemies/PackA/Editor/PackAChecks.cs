using System;
using Horse.Core;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Horse.Gameplay.Enemies.Editor
{
    public static class PackAChecks
    {
        [MenuItem("Tools/Enemies/Check Pack A")]
        public static void Run()
        {
            var board = new GameObject("Pack A test") { hideFlags = HideFlags.HideAndDontSave };
            try
            {
                CheckEncounter(board.transform);
                foreach (var unit in board.GetComponentsInChildren<PackAEnemy>(true))
                    CheckModel(unit);
                Debug.Log("Pack A checks passed.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(board);
            }
        }

        static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }

        static void CheckModel(PackAEnemy unit)
        {
            Require(!unit.GetComponentInChildren<Light>(true), "Unexpected light");
            uint indices = 0;
            foreach (var part in unit.GetComponentsInChildren<MeshFilter>(true))
            {
                var mesh = part.sharedMesh;
                var renderer = part.GetComponent<MeshRenderer>();
                Require(renderer.shadowCastingMode == ShadowCastingMode.Off && !renderer.receiveShadows,
                    "Realtime shadows on " + part.name);
                for (int i = 0; i < mesh.subMeshCount; i++) indices += mesh.GetIndexCount(i);

                foreach (var material in renderer.sharedMaterials)
                {
                    Require(material && material.shader, "Missing material on " + part.name);
                    if (part.name == "Contact")
                    {
                        Require(material.shader.name == "Horse/Ride Blob Shadow", "Missing contact decal");
                        continue;
                    }
                    Require(material.shader.name == "Horse/Ride Surface" &&
                        material.GetFloat("_BacklightStrength") > 0, "Surface on " + part.name);
                    Require(mesh.HasVertexAttribute(VertexAttribute.Color), "Missing AO on " + part.name);
                }
            }
            Require(indices > 0 && indices <= 4500, "Triangle budget for " + unit.Type);
        }

        static void CheckEncounter(Transform board)
        {
            int cost = 0;
            var fight = new PackAEncounter(n => cost += n);
            var here = new Cell(2, 3);
            var far = new Cell(2, 0);
            PackAEnemy Spawn(EnemyType kind) => fight.Spawn(kind, here, board, null);

            var boggle = (BoggleEnemy)Spawn(EnemyType.Boggle);
            fight.BeginTurn(far);
            Require(!boggle.TransferPool(new Cell(2, 4)) && fight.TryBeginJump(), "Portal range");
            fight.Land(here);
            fight.EndTurn();
            fight.BeginTurn(here);
            Require(!fight.TryBeginJump() && boggle.PoolCell == new Cell(2, 5), "Slip or transfer");
            fight.TickVisuals(.4f);
            Require(fight.TryBeginJump(), "Slip expiry");
            fight.Land(boggle.PoolCell);
            fight.EndTurn();
            fight.BeginTurn(boggle.PoolCell);
            Require(fight.TryBeginJump() && cost == 3 && fight.ExtraJumpCost == 0, "Glue consumption");
            fight.EndTurn();
            boggle.OnDefeated();

            cost = 0;
            var runner = Spawn(EnemyType.Quickling);
            fight.BeginTurn(far);
            fight.BeginTurn(far);
            Require(cost == 3 && !runner.TryHit(20, 10), "Combo and evasion");
            fight.TickVisuals(.6f);
            Require(runner.transform.Find("Visual").localPosition == Vector3.zero &&
                !runner.TryHit(15, 10) && runner.TryHit(16, 10), "Return and armor");
            fight.EndTurn();

            cost = 0;
            var magmin = Spawn(EnemyType.Magmin);
            fight.BeginTurn(far);
            Require(!magmin.TryHit(20, 9, DamageKind.Fire) && fight.TryBeginJump(), "Fire immunity");
            fight.Land(here);
            fight.EndTurn();
            fight.EndTurn();
            Require(cost == 2 && fight.BurningTurns == 1, "Burn on turn end");
            fight.BeginTurn(new Cell(3, 4));
            magmin.TryHit(14, 9);
            magmin.OnDefeated();
            fight.EndTurn();
            Require(cost == 9 && fight.BurningTurns == 0, "Diagonal blast or burn expiry");
            magmin.Initialize(here, null);
            magmin.OnPlayerTurnStart(far);
            magmin.OnDefeated();
            Require(cost == 9, "Blast outside radius");

            cost = 0;
            var chest = Spawn(EnemyType.Mimic);
            fight.BeginTurn(far);
            Require(chest.IsDisguised && fight.TryBeginJump(), "Disguise");
            fight.Land(here);
            fight.Land(here);
            fight.EndTurn();
            fight.BeginTurn(here);
            Require(!chest.IsDisguised && !fight.TryBeginJump() && cost == 6, "Grab, strike and bite");
            fight.TickVisuals(.7f);
            Require(fight.TryBeginJump() && chest.TryHit(12, 58), "Grab expiry");
            fight.EndTurn();
        }
    }
}
