using System;

namespace Horse.Gameplay
{
    /// <summary>
    /// The one place that knows which hero is on the board. Keys match DiceWalk_(key).fbx.
    /// When HeroSelection arrives, connect it here: Provider = () => HeroSelection.(current).ToString();
    /// </summary>
    public static class ActiveHero
    {
        public const string DefaultKey = "Fighter";
        public static Func<string> Provider;

        public static string Key
        {
            get
            {
                string key = Provider?.Invoke();
                return string.IsNullOrEmpty(key) ? DefaultKey : key;
            }
        }
    }
}
