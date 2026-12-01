using UnityEngine;
using UnityEngine.Rendering;

namespace Horse.Gameplay
{
    [CreateAssetMenu(menuName = "Horse/Theme", fileName = "HorseTheme")]
    public sealed class ThemeData : ScriptableObject
    {
        [Header("Optional prefabs: unit tile and ground-pivot rider")]
        public GameObject tileModel, horseModel, forkModel;

        [Header("3D Dungeon Models (Art/ FBX)")]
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

        [Header("Base Materials")]
        public Material tileDark, tileLight, riderMaterial, highlightMaterial, forkMaterial;
        public Material inkMaterial, runeMaterial;

        [Header("Palette & Material Role Colors (Art Direction v1 / Concept)")]
        public Color background = new Color32(10, 22, 29, 255);
        public Color fogColor = new Color32(11, 27, 36, 255);
        public Color fogMimicColor = new Color32(26, 14, 28, 255);
        public Color dark = new Color32(28, 46, 54, 255);
        public Color lightTile = new Color32(42, 65, 74, 255);
        public Color stoneColor = new Color32(43, 66, 75, 255);        // Deep dark teal dungeon stone (#2B424B)
        public Color stoneDarkColor = new Color32(10, 19, 24, 255);    // Deep mortar & crack shadows (#0A1318)
        public Color ivory = new Color32(246, 232, 200, 255);          // M_Teeth (#F6E8C8)
        public Color mint = new Color32(108, 255, 214, 255);           // Glowing mint trajectory & brackets (#6CFFD6)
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
        public Color knightRimColor = new Color32(170, 255, 238, 255); // Crisp cyan-ivory backlit rim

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
    }
}
