using Horse.Core;
using UnityEngine;

namespace Horse.Gameplay.Enemies
{
    public sealed class MimicChestEnemy : PackAEnemy
    {
        public override EnemyStats Stats => new(EnemyType.Mimic, "Мимик", 12, 58, 0, 3);
        public override bool IsDisguised => IsAlive && !revealed;
        Transform lid, fangs, throat, tongue;
        bool revealed;
        float age;

        protected override void ResetVisual()
        {
            lid = Model.Find("Lid");
            fangs = Model.Find("Fangs");
            throat = Model.Find("Throat");
            tongue = Model.Find("Tendril");
            revealed = false;
            Pose(0, 0);
        }

        protected override void Land(Cell player)
        {
            if (player != Cell) return;
            revealed = true;
            age = 0;
            Apply(PlayerEffect.Grab);
            Apply(PlayerEffect.Pseudopod);
            Apply(PlayerEffect.AcidBite);
        }

        public override void TickVisuals(float dt)
        {
            if (!IsAlive || !revealed || age >= .65f) return;
            age += dt;
            float open = Ease(age / .14f) - .89f * Ease((age - .34f) / .09f)
                + .81f * Ease((age - .43f) / .2f);
            Pose(open, open * (1 + .32f * Mathf.Sin(Mathf.PI * Mathf.Clamp01((age - .14f) / .2f))));
        }

        void Pose(float open, float reach)
        {
            lid.localRotation = fangs.localRotation = Quaternion.Euler(102 * open, 0, 0);
            fangs.gameObject.SetActive(open > .24f);
            throat.gameObject.SetActive(open > .42f);
            tongue.gameObject.SetActive(open > .28f);
            tongue.localScale = new Vector3(1, 1, reach);
        }
    }
}
