using Horse.Core;
using UnityEngine;

namespace Horse.Gameplay.Enemies
{
    public sealed class MagminEnemy : PackAEnemy
    {
        public override EnemyStats Stats => new(EnemyType.Magmin, "Магмин", 14, 9, 1, 2);
        public bool IsBurningCell(Cell cell) => IsAlive && cell == Cell;
        public bool InBlastRadius(Cell cell) => Distance(Cell, cell) <= 1;
        Transform body, cracks, burst;
        float age;

        protected override void ResetVisual()
        {
            body = Model.Find("Body");
            cracks = Model.Find("Embers");
            burst = Model.Find("Burst");
            age = 0;
            body.gameObject.SetActive(true);
            burst.gameObject.SetActive(false);
            cracks.localScale = Vector3.one;
        }

        protected override bool Rejects(DamageKind kind) => kind == DamageKind.Fire;

        protected override void Land(Cell player)
        {
            if (IsBurningCell(player)) Apply(PlayerEffect.Burn);
        }

        protected override void Defeat()
        {
            age = 0;
            body.gameObject.SetActive(false);
            burst.gameObject.SetActive(true);
            TickVisuals(0);
            if (Player.HasValue && InBlastRadius(Player.Value)) Apply(PlayerEffect.LavaBlast);
        }

        public override void TickVisuals(float dt)
        {
            if (!Model || !Model.gameObject.activeSelf) return;
            age += dt;
            if (IsAlive)
            {
                // Warn before a lethal hit: glowing fissures reach neighbouring cells.
                float radius = Player.HasValue && InBlastRadius(Player.Value) ? 2.85f : 1;
                float pulse = radius * (1 + .045f * Mathf.Sin(age * 9));
                cracks.localScale = new Vector3(pulse, 1, pulse);
                return;
            }
            float wave = Ease(age / .4f);
            burst.localScale = new Vector3(1 + 2 * wave, 1 + 2.1f * Mathf.Sin(wave * Mathf.PI), 1 + 2 * wave);
            cracks.localScale = new Vector3(3, 1, 3);
            if (age >= .48f) Model.gameObject.SetActive(false);
        }
    }
}
