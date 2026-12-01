using UnityEngine;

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

        [Header("Base Materials")]
        public Material tileDark, tileLight, riderMaterial, highlightMaterial, forkMaterial;
        public Material inkMaterial, runeMaterial;

        [Header("Palette & Material Role Colors")]
        public Color background = new Color32(17, 31, 38, 255);
        public Color dark = new Color32(48, 72, 79, 255);
        public Color lightTile = new Color32(61, 90, 94, 255);
        public Color stoneColor = new Color32(87, 116, 121, 255);      // M_Stone (#577479)
        public Color stoneDarkColor = new Color32(19, 33, 42, 255);    // M_StoneDark (#13212A)
        public Color ivory = new Color32(251, 222, 164, 255);          // M_Teeth (#FBDEA4)
        public Color mint = new Color32(131, 239, 202, 255);
        public Color amber = new Color32(255, 177, 70, 255);           // M_Rune (#FFB146)
        public Color danger = new Color32(255, 69, 74, 255);
        public Color bluffGlow = new Color32(209, 164, 255, 255);
        public Color fleshColor = new Color32(181, 51, 63, 255);       // M_Flesh (#B5333F)
        public Color throatColor = new Color32(46, 10, 20, 255);       // M_Throat (#2E0A14)
        public Color eyeColor = new Color32(255, 217, 102, 255);       // M_Eye (#FFD966)
        public Color woodColor = new Color32(108, 74, 46, 255);        // M_Wood (#6C4A2E)
        public Color metalColor = new Color32(76, 84, 89, 255);        // M_Metal (#4C5459)
        public Color clothColor = new Color32(58, 42, 32, 255);        // M_Cloth (#3A2A20)
        public Color flameColor = new Color32(255, 138, 42, 255);      // M_Flame (#FF8A2A)
        public Color knightBodyColor = new Color32(238, 223, 192, 255);// M_Knight_Body (#EEDFC0)
        public Color knightAccentColor = new Color32(227, 166, 64, 255);// M_Knight_Accent (#E3A640)

        [Header("Lighting")]
        public Color sunlight = new Color32(255, 242, 216, 255);
        [Range(0, 3)] public float intensity = 1.25f;
        public Vector3 lightAngles = new Vector3(51, -32, 0);

        [Header("Audio")]
        public AudioClip jump, land, read, fooledSound, bluffSound, end, mimicEnter;

        [Header("Localized Labels")]
        public string energy = "ЭНЕРГИЯ", score = "СЧЁТ", summary = "ДОСЬЕ";
        public string restart = "Коснитесь, чтобы начать снова";
        public string predicted = "ПРОЧИТАН!", fooled = "ОБМАНУЛ!", bluff = "БЛЕФ!";
    }
}
