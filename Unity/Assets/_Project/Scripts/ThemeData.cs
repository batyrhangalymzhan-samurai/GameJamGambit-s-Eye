using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace Horse.Gameplay
{
    /// <summary>
    /// Stylized translucent surface & wobble parameters for one tile color (dark or light)
    /// in the Dream jelly/honey board.
    /// </summary>
    [Serializable]
    public struct TileSurfaceStyle
    {
        public Color baseColor;
        public Color sssColor;
        public Color rimColor;
        public Color specColor;
        [Range(0.30f, 1.0f)] public float centerAlpha;
        [Range(0.20f, 1.0f)] public float edgeAlpha;
        [Range(0.0f, 2.5f)]  public float sssStrength;
        [Range(0.05f, 1.2f)] public float sssWrap;
        [Range(0.8f, 8.0f)]  public float sssPower;
        [Range(0.0f, 1.0f)]  public float sssDistortion;
        [Range(0.10f, 0.98f)] public float smoothness;
        [Range(0.0f, 2.0f)]  public float specStrength;
        [Range(0.0f, 2.0f)]  public float broadSpecStrength;
        [Range(0.8f, 6.0f)]  public float rimPower;
        [Range(0.0f, 2.0f)]  public float rimStrength;
        [Range(0.0f, 1.5f)]  public float envReflectStrength;
        [Range(0.0f, 1.0f)]  public float viscosity;

        [Header("Wobble Feel Multipliers (layered on JuiceSettings)")]
        [Range(0.4f, 2.5f)]  public float wobbleDurationScale;
        [Range(0.3f, 2.2f)]  public float wobbleCyclesScale;
        [Range(0.4f, 2.5f)]  public float wobbleDampingScale;
        [Range(0.4f, 2.0f)]  public float wobbleAmplitudeScale;
        [Range(0.0f, 2.0f)]  public float jellyJiggleStrength;

        public static TileSurfaceStyle CreateBlackJelly() => new TileSurfaceStyle
        {
            baseColor = new Color32(4, 6, 18, 255),            // Deep dark optical core ("тёмное ядро у чёрного")
            sssColor = new Color32(48, 118, 255, 255),         // Luminous light-through sapphire edge transmission
            rimColor = new Color32(255, 230, 168, 255),        // Bright sunlit translucent liquid edge ("яркая кромка")
            specColor = new Color32(255, 252, 240, 255),       // Wet glassy gelatin highlight
            centerAlpha = 0.88f,                               // Deep dark translucent core
            edgeAlpha = 0.40f,                                 // Clearly translucent glowing edges!
            sssStrength = 1.18f,
            sssWrap = 0.42f,
            sssPower = 2.4f,
            sssDistortion = 0.52f,
            smoothness = 0.95f,
            specStrength = 1.60f,
            broadSpecStrength = 0.28f,
            rimPower = 2.1f,
            rimStrength = 1.10f,
            envReflectStrength = 0.92f,
            viscosity = 0.08f,
            wobbleDurationScale = 1.28f,
            wobbleCyclesScale = 1.35f,
            wobbleDampingScale = 0.72f,
            wobbleAmplitudeScale = 1.48f,
            jellyJiggleStrength = 1.50f
        };

        public static TileSurfaceStyle CreateWhiteJelly() => new TileSurfaceStyle
        {
            baseColor = new Color32(242, 246, 254, 255),       // Translucent milky-crystal white jelly
            sssColor = new Color32(255, 242, 210, 255),        // Bright sunlit light-passing-through opal glow
            rimColor = new Color32(255, 255, 255, 255),        // Crisp bright wet liquid edge ("яркая кромка")
            specColor = new Color32(255, 255, 255, 255),       // Wet gelatin catchlight
            centerAlpha = 0.64f,                               // More transparent — sky & light pass right through!
            edgeAlpha = 0.32f,
            sssStrength = 1.18f,
            sssWrap = 0.54f,
            sssPower = 2.2f,
            sssDistortion = 0.50f,
            smoothness = 0.95f,
            specStrength = 1.50f,
            broadSpecStrength = 0.28f,
            rimPower = 2.1f,
            rimStrength = 1.05f,
            envReflectStrength = 0.84f,
            viscosity = 0.08f,
            wobbleDurationScale = 1.28f,
            wobbleCyclesScale = 1.35f,
            wobbleDampingScale = 0.72f,
            wobbleAmplitudeScale = 1.48f,
            jellyJiggleStrength = 1.50f
        };

        public static TileSurfaceStyle CreateAmberHoney() => new TileSurfaceStyle
        {
            baseColor = new Color32(94, 30, 2, 255),           // Deep dark chestnut-amber core ("густой тёмно-янтарный в глубине")
            sssColor = new Color32(255, 142, 14, 255),         // Glowing saturated light-amber edges ("светлый янтарь по краям")
            rimColor = new Color32(255, 212, 82, 255),         // Luminous golden syrup edge rim
            specColor = new Color32(255, 232, 152, 255),       // Wide wet viscous golden highlight ("широкий влажный блик")
            centerAlpha = 0.94f,                               // Thick dense dark-amber core
            edgeAlpha = 0.56f,                                 // Translucent bright light-amber edges
            sssStrength = 0.96f,                               // Calibrated so ACES stays rich jewel amber (never washed to cream!)
            sssWrap = 0.68f,
            sssPower = 2.0f,
            sssDistortion = 0.56f,
            smoothness = 0.82f,
            specStrength = 1.18f,
            broadSpecStrength = 0.88f,                         // Wide glossy wet syrupy sheen
            rimPower = 1.9f,
            rimStrength = 0.92f,
            envReflectStrength = 0.68f,
            viscosity = 0.88f,
            wobbleDurationScale = 1.92f,                       // Visibly slower, thicker heavy honey undulation
            wobbleCyclesScale = 0.62f,                         // Lazy thick frequency
            wobbleDampingScale = 1.20f,                        // Viscous damping
            wobbleAmplitudeScale = 1.24f,                      // Clearly visible thick slump
            jellyJiggleStrength = 0.45f
        };
    }

    /// <summary>
    /// Live-switchable pair of dark/light tile materials stored in ThemeData.
    /// </summary>
    [Serializable]
    public struct TileMaterialPreset
    {
        public string id;
        public string displayName;
        public string shortLabel;
        public TileSurfaceStyle darkTile;
        public TileSurfaceStyle lightTile;
        public Color mimicTintShift;

        public static TileMaterialPreset CreateJellyBoth() => new TileMaterialPreset
        {
            id = "jelly_both",
            displayName = "Желе (оба цвета)",
            shortLabel = "ЖЕЛЕ",
            darkTile = TileSurfaceStyle.CreateBlackJelly(),
            lightTile = TileSurfaceStyle.CreateWhiteJelly(),
            mimicTintShift = new Color32(72, 24, 68, 255)
        };

        public static TileMaterialPreset CreateBlackJellyWhiteHoney() => new TileMaterialPreset
        {
            id = "black_jelly_white_honey",
            displayName = "Чёрное желе + белый мёд",
            shortLabel = "МЁД",
            darkTile = TileSurfaceStyle.CreateBlackJelly(),
            lightTile = TileSurfaceStyle.CreateAmberHoney(),
            mimicTintShift = new Color32(78, 26, 56, 255)
        };
    }

    [CreateAssetMenu(menuName = "Horse/Theme", fileName = "HorseTheme")]
    public sealed class ThemeData : ScriptableObject
    {
        [Header("Theme Mode & Visual Architecture")]
        public string themeName = "Dungeon";
        public bool floatingBoard;              // True in Dream: board floats in sky without dungeon walls/torches
        public bool checkerboardTiles;          // True in Dream: alternating black & white chess tiles
        public bool useJellyTiles;              // True in Dream: translucent pillow tiles + RideJelly shader + wobble
        public bool useGoldenDiamondMarks;      // True in Dream: sculpted golden diamond mark resting on the tile
        [Range(40f, 65f)] public float cameraPitchDeg = 56f;
        [Range(0.4f, 2.0f)] public float cameraSideMargin = 0.82f;

        [Header("Switchable Sky Background (Floating Board Themes)")]
        public BackgroundTheme backgroundTheme;

        [Header("Live-Switchable Tile Material Presets")]
        public TileMaterialPreset[] tilePresets;
        public int defaultTilePresetIndex;

        [Header("Optional prefabs: unit tile and ground-pivot rider")]
        public GameObject tileModel, horseModel, forkModel;

        [Header("3D Models (Art/ FBX)")]
        public GameObject softTileModel;        // SM_Tile_Soft (Dream 8x8 rounded jelly/honey tile)
        public GameObject intactFloorTileModel; // SM_Tile_Floor_00 (~70% of ordinary floor tiles)
        public GameObject[] floorTileModels;    // SM_Tile_Floor_01..03 (~30% cracked variants)
        public GameObject runeTileModel;
        public GameObject mimicTileModel;
        public AnimationClip mimicBiteClip;
        public AnimationClip knightLandClip;    // A_Knight_Land for SM_Knight
        public GameObject wallModel;
        public GameObject torchModel;
        public GameObject columnModel;          // SM_Column (Hall / Crypt pillars)
        public GameObject bridgeEdgeModel;      // SM_Bridge_Edge (Chasm bridge parapets)
        public GameObject sarcophagusModel;     // SM_Sarcophagus (Crypt decor with candles)

        [Header("URP Post-Processing & Shaders")]
        public VolumeProfile postProcessProfile;
        public Shader lightPoolShader;
        public Shader jellyTileShader;

        [Header("Base Materials")]
        public Material tileDark, tileLight, riderMaterial, highlightMaterial, forkMaterial;
        public Material inkMaterial, runeMaterial;

        [Header("Palette & Material Role Colors")]
        public Color background = new Color32(10, 22, 29, 255);
        public Color fogColor = new Color32(11, 27, 36, 255);
        public Color fogMimicColor = new Color32(26, 14, 28, 255);
        public Color dark = new Color32(28, 46, 54, 255);
        public Color lightTile = new Color32(42, 65, 74, 255);
        public Color stoneColor = new Color32(43, 66, 75, 255);        // Deep dark teal dungeon stone (#2B424B)
        public Color stoneDarkColor = new Color32(10, 19, 24, 255);    // Deep mortar & crack shadows (#0A1318)
        public Color ivory = new Color32(246, 232, 200, 255);          // M_Teeth (#F6E8C8)
        public Color mint = new Color32(108, 255, 214, 255);           // Highlight/trajectory accent (gold in Dream, mint in Dungeon)
        public Color amber = new Color32(255, 184, 72, 255);           // M_Rune (#FFB848)
        public Color danger = new Color32(255, 72, 76, 255);
        public Color bluffGlow = new Color32(209, 164, 255, 255);
        public Color fleshColor = new Color32(184, 46, 59, 255);       // M_Flesh (#B82E3B)
        public Color throatColor = new Color32(28, 7, 14, 255);        // M_Throat (#1C070E)
        public Color eyeColor = new Color32(255, 222, 92, 255);        // M_Eye (#FFDE5C)
        public Color woodColor = new Color32(94, 62, 38, 255);         // M_Wood
        public Color metalColor = new Color32(66, 74, 79, 255);        // M_Metal
        public Color clothColor = new Color32(46, 33, 24, 255);        // M_Cloth
        public Color flameColor = new Color32(63, 224, 196, 255);      // M_Flame (#3FE0C4)
        public Color flameCoreColor = new Color32(239, 255, 252, 255); // M_FlameCore (#EFFFFC)
        public Color glowColor = new Color32(63, 224, 196, 255);       // M_Glow (#3FE0C4 column slits)
        public Color trimColor = new Color32(217, 164, 65, 255);       // M_Trim (#D9A441 gold bands/sconces)
        public Color waxColor = new Color32(236, 224, 200, 255);       // M_Wax (#ECE0C8 candles)
        public Color candleFlameColor = new Color32(255, 177, 59, 255);// M_CandleFlame (#FFB13B)
        public Color torchWarmGlow = new Color32(255, 168, 68, 255);   // Warm amber floor/trim light accent
        public Color torchCoolGlow = new Color32(63, 224, 196, 255);   // Cool turquoise torch light pool
        public Color knightBodyColor = new Color32(243, 233, 214, 255);// M_Knight_Body (#F3E9D6 glossy ivory)
        public Color knightAccentColor = new Color32(233, 180, 76, 255);// M_Knight_Accent (#E9B44C polished gold)
        public Color knightRimColor = new Color32(170, 255, 238, 255); // Backlit silhouette rim

        [Header("HUD Palette")]
        public Color hudTopBackdrop = new Color(0.039f, 0.086f, 0.114f, 1.0f);
        public Color hudPanelColor = new Color(0.054f, 0.110f, 0.140f, 1.0f);
        public Color hudTrackColor = new Color(0.170f, 0.280f, 0.310f, 1.0f);
        public Color hudButtonBg = new Color(0.065f, 0.140f, 0.175f, 1.0f);
        public Color hudButtonAltBg = new Color(0.140f, 0.130f, 0.090f, 1.0f);
        public Color hudDividerColor = new Color(0.133f, 0.215f, 0.247f, 1.0f);
        public Color hudTutorialBg = new Color(0.035f, 0.090f, 0.130f, 1.0f);

        [Header("Lighting")]
        public Color sunlight = new Color32(208, 232, 242, 255);
        [Range(0, 3)] public float intensity = 1.15f;
        public Vector3 lightAngles = new Vector3(54, -28, 0);

        [Header("Audio")]
        public AudioClip jump, land, read, fooledSound, bluffSound, end, mimicEnter;

        [Header("Movement & Feedback Juice Parameters")]
        public JuiceSettings juice = JuiceSettings.CreateDefault();

        [Header("Localized Labels")]
        public string energy = "ЭНЕРГИЯ", score = "СЧЁТ", summary = "ДОСЬЕ";
        public string restart = "Коснитесь, чтобы начать снова";
        public string predicted = "ПРОЧИТАН!", fooled = "ОБМАНУЛ!", bluff = "БЛЕФ!";

        public TileMaterialPreset[] GetEffectiveTilePresets()
        {
            if (tilePresets != null && tilePresets.Length > 0) return tilePresets;
            return new[]
            {
                TileMaterialPreset.CreateJellyBoth(),
                TileMaterialPreset.CreateBlackJellyWhiteHoney()
            };
        }
    }
}
