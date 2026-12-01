using UnityEngine;

namespace Horse.Gameplay
{
    /// <summary>
    /// Switchable sky & painterly atmosphere asset (e.g. "Пэрриш") for floating-board themes.
    /// Drives the procedural sky-gradient shader, Blender SM_Cloud_01..04 cumulus clouds,
    /// Blender SM_Island_01..03 floating islands with depth parallax, horizon dissolve fog,
    /// and scene lighting/environment reflections shared with jelly/honey tiles and the knight.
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
        public Shader islandShader;

        [Header("Blender 3D Sky Props (SM_Cloud_01..04 & SM_Island_01..03)")]
        public GameObject[] cloudModels;
        public GameObject[] islandModels;

        [Header("Sky Gradient (Maxfield Parrish Palette)")]
        public Color zenithColor = new Color32(6, 28, 126, 255);        // Deep Parrish cobalt-ultramarine
        public Color midSkyColor = new Color32(18, 78, 198, 255);       // Luminous royal cobalt-azure
        public Color horizonGlowColor = new Color32(255, 186, 76, 255); // Warm gilded amber-peach horizon
        public Color sunCoreColor = new Color32(255, 242, 184, 255);    // Soft sunlit cream-gold core
        public Color abyssSkyColor = new Color32(8, 24, 82, 255);       // Dreamy deep cobalt below board
        public Color mimicTintColor = new Color32(44, 16, 60, 255);     // Surreal twilight plum shift in Mimic phase
        public Color horizonFogColor = new Color32(238, 202, 138, 255); // Luminous warm sunlit horizon haze for seamless board dissolve

        [Header("Sky Composition & Seamless Board Horizon Dissolve")]
        [Range(0.25f, 0.88f)] public float horizonHeight = 0.56f;
        [Range(0.08f, 0.45f)] public float horizonBandWidth = 0.20f;
        public Vector2 sunPosition = new Vector2(0.56f, 0.59f);
        [Range(0.15f, 0.85f)] public float sunRadius = 0.34f;
        [Range(0f, 0.05f)]    public float painterlyGrain = 0.012f;
        [Range(4f, 12f)]      public float horizonFadeStartRow = 7.4f;
        [Range(6f, 13f)]      public float horizonAlphaStartRow = 9.4f;
        [Range(10f, 15f)]     public float horizonFadeEndRow = 13.5f;

        [Header("Painterly Clouds (SM_Cloud_01..04 + Shader)")]
        public Color cloudLitColor = new Color32(255, 224, 134, 255);   // Warm sunlit golden crowns
        public Color cloudMidColor = new Color32(156, 178, 228, 255);   // Clean cool periwinkle-sky transition (zero muddy beige!)
        public Color cloudShadowColor = new Color32(34, 72, 166, 255);  // Rich cool Parrish bluish-cobalt undersides
        public Color cloudRimColor = new Color32(255, 232, 146, 255);   // Warm backlit golden crest rim
        [Range(0.2f, 1f)]     public float cloudOpacity = 0.88f;
        [Range(0f, 1.5f)]     public float cloudDriftSpeed = 0.18f;
        [Range(0f, 0.4f)]     public float cloudParallax = 0.14f;
        [Range(4, 24)]        public int cloudClusterCount = 12;
        public int cloudSeed = 1922;

        [Header("Floating Islands (SM_Island_01..03 for Depth & Parallax)")]
        public Color islandTopColor = new Color32(174, 168, 132, 255);  // Sunlit atmospheric Parrish terrace lawn (M_IslandTop)
        public Color islandRockColor = new Color32(34, 58, 126, 255);   // Parrish cobalt cliff & cypresses (M_IslandRock)
        public Color islandShadowColor = new Color32(14, 28, 82, 255);  // Deep ultramarine cliff shadow
        public Color islandRimColor = new Color32(255, 216, 134, 255);  // Warm golden horizon rim light
        [Range(0f, 0.3f)]     public float islandParallax = 0.08f;
        [Range(0, 12)]        public int islandCount = 6;

        [Header("Scene Lighting & Environment Reflections")]
        public Color keyLightColor = new Color32(255, 238, 202, 255);
        [Range(0f, 3f)]       public float keyLightIntensity = 1.28f;
        public Vector3 keyLightAngles = new Vector3(40f, 142f, 0f);
        public Color ambientSkyColor = new Color32(48, 98, 198, 255);
        public Color ambientEquatorColor = new Color32(226, 168, 98, 255);
        public Color ambientGroundColor = new Color32(20, 38, 96, 255);
        public Color envZenithColor = new Color32(22, 88, 210, 255);
        public Color envHorizonColor = new Color32(255, 198, 100, 255);
        public Color envNadirColor = new Color32(12, 26, 76, 255);
        public float fogStartDistance = 24.0f;
        public float fogEndDistance = 42.0f;
    }
}
