using Horse.Core;

namespace Horse.Gameplay.Enemies
{
    public interface IEnemyUnit
    {
        EnemyType Type { get; }
        Cell Cell { get; }
        bool IsAlive { get; }
        bool IsDisguised { get; }
        void Initialize(Cell cell, ThemeData theme);
        void OnPlayerTurnStart(Cell playerCell);
        void OnPlayerLandedOn(Cell playerCell);
        void OnDefeated();
        void TickVisuals(float dt);
    }
}
