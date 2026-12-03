using System;
using Horse.Core;
using UnityEngine;

namespace Horse.Gameplay.Enemies
{
    public enum DamageKind { Physical, Fire, Acid }
    public enum PlayerEffect { Slip, Glue, Grab, Burn, Dagger, LavaBlast, Pseudopod, AcidBite }

    public abstract class PackAEnemy : MonoBehaviour, IEnemyUnit
    {
        public abstract EnemyStats Stats { get; }
        public EnemyType Type => Stats.id;
        public Cell Cell { get; private set; }
        public int Hp { get; private set; }
        public bool IsAlive => Hp > 0;
        public virtual bool IsDisguised => false;
        public event Action<PlayerEffect> Effect;

        protected Transform Model { get; private set; }
        protected Cell? Player { get; private set; }
        protected void Apply(PlayerEffect effect) => Effect?.Invoke(effect);

        // The parent transform tracks the ribbon. Its origin is the top of tile (0,0).
        public void Initialize(Cell cell, ThemeData theme)
        {
            Cell = cell;
            Player = null;
            Hp = Stats.maxHp;
            transform.localPosition = new Vector3(cell.Col, .006f, cell.Row);
            if (!Model)
            {
                Model = transform.Find("Visual");
                if (!Model)
                {
                    var prefab = Resources.Load<GameObject>("PackA/" + Type);
                    Model = Instantiate(prefab.transform.Find("Visual"), transform, false);
                    Model.name = "Visual";
                }
            }
            Model.gameObject.SetActive(true);
            ResetVisual();
        }

        protected abstract void ResetVisual();
        protected virtual void Turn(Cell player) {}
        protected virtual void Land(Cell player) {}
        protected virtual void Defeat() => Model.gameObject.SetActive(false);
        protected virtual bool Rejects(DamageKind kind) => false;
        public abstract void TickVisuals(float dt);

        public void OnPlayerTurnStart(Cell playerCell)
        {
            Player = playerCell;
            if (IsAlive) Turn(playerCell);
        }

        public void OnPlayerLandedOn(Cell playerCell)
        {
            Player = playerCell;
            if (IsAlive) Land(playerCell);
        }

        // attackRoll includes modifiers. Repeated hits on a defeated unit are inert.
        public bool TryHit(int attackRoll, int damage, DamageKind kind = DamageKind.Physical)
        {
            if (!IsAlive || damage <= 0 || attackRoll < Stats.ac || Rejects(kind)) return false;
            if (damage >= Hp) OnDefeated();
            else Hp -= damage;
            return true;
        }

        public void OnDefeated()
        {
            if (!IsAlive) return;
            Hp = 0;
            Defeat();
        }

        protected static int Distance(Cell a, Cell b) =>
            Mathf.Max(Mathf.Abs(a.Col - b.Col), Mathf.Abs(a.Row - b.Row));

        protected static Vector3 Offset(Cell from, Cell to) =>
            new Vector3(to.Col - from.Col, 0, to.Row - from.Row);

        protected static float Ease(float t) => Mathf.SmoothStep(0, 1, t);
    }
}
