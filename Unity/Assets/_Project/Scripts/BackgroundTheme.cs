using UnityEngine;

namespace Horse.Gameplay
{
    /// <summary>
    /// Switchable sky & painterly atmosphere asset (e.g. "Пэрриш") for floating-board themes.
    /// Drives the procedural sky-gradient shader, sculpted painterly clouds, ambient/key lighting,
    /// horizon fog, and environment reflection colors shared with jelly/honey tiles and the knight.
    /// </summary>
    [CreateAssetMenu(menuName = "Horse/Background Theme", fileName = "BackgroundTheme")]
    public sealed class BackgroundTheme : ScriptableObject
    {
        [Header("Identity")]
        public string id = "parrish";
        public string displayName = "Пэрриш";

        [Header("Shaders")]
        public Shader skyShader;
        public Shader cloudShader;

        [Header("Sky Gradient (Maxfield Parrish Palette)")]
        public Color zenithColor = new Color32(10, 26, 92, 255);        // Deep Parrish cobalt-ultramarine
        public Color midSkyColor = new Color32(28, 76, 168, 255);       // Luminous royal cobalt-azure
        public Color horizonGlowColor = new Color32(252, 188, 92, 255); // Warm gilded amber-peach horizon
        public Color sunCoreColor = new Color32(255, 240, 184, 255);    // Soft sunlit cream-gold core
        public Color abyssSkyColor = new Color32(16, 33, 86, 255);      // Dreamy deep cobalt below board
        public Color mimicTintColor = new Color32(42, 18, 56, 255);     // Surreal twilight plum shift in Mimic phase
        public Color horizonFogColor = new Color32(146, 134, 152, 255); // Soft golden-lavender atmospheric haze

        [Header("Sky Composition")]
        [Range(0.25f, 0.88f)] public float horizonHeight = 0.67f;
        [Range(0.08f, 0.45f)] public float horizonBandWidth = 0.23f;
        public Vector2 sunPosition = new Vector2(0.56f, 0.70f);
        [Range(0.15f, 0.85f)] public float sunRadius = 0.44f;
        [Range(0f, 0.05f)]    public float painterlyGrain = 0.014f;

        [Header("Painterly Clouds (Procedural Shapes + Shader)")]
        public Color cloudLitColor = new Color32(255, 232, 178, 255);   // Warm golden-cream sunlit tops
        public Color cloudMidColor = new Color32(220, 154, 126, 255);   // Rose-peach painterly midtone
        public Color cloudShadowColor = new Color32(38, 58, 128, 255);  // Rich Parrish cobalt shadow bellies
        public Color cloudRimColor = new Color32(255, 220, 138, 255);   // Warm backlit golden lining
        [Range(0.2f, 1f)]     public float cloudOpacity = 0.92f;
        [Range(0f, 1.5f)]     public float cloudDriftSpeed = 0.24f;
        [Range(4, 24)]        public int cloudClusterCount = 16;
        public int cloudSeed = 1922; // Year of Maxfield Parrish's "Daybreak"

        [Header("Scene Lighting & Environment Reflections")]
        public Color keyLightColor = new Color32(255, 236, 200, 255);
        [Range(0f, 3f)]       public float keyLightIntensity = 1.24f;
        public Vector3 keyLightAngles = new Vector3(44f, -32f, 0f);
        public Color ambientSkyColor = new Color32(58, 96, 174, 255);
        public Color ambientEquatorColor = new Color32(214, 158, 96, 255);
        public Color ambientGroundColor = new Color32(28, 42, 92, 255);
        public Color envZenithColor = new Color32(34, 84, 184, 255);
        public Color envHorizonColor = new Color32(255, 198, 108, 255);
        public Color envNadirColor = new Color32(18, 30, 74, 255);
        public float fogStartDistance = 21.5f;
        public float fogEndDistance = 35.5f;
    }
}
