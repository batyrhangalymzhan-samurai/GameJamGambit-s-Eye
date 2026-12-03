namespace Horse.Gameplay.Enemies
{
    public readonly struct EnemyStats
    {
        public readonly EnemyType id;
        public readonly string displayName;
        public readonly int ac, maxHp, speedCells, dangerTier;

        public EnemyStats(EnemyType id, string displayName, int ac, int maxHp, int speedCells, int dangerTier)
        {
            this.id = id;
            this.displayName = displayName;
            this.ac = ac;
            this.maxHp = maxHp;
            this.speedCells = speedCells;
            this.dangerTier = dangerTier;
        }
    }
}
