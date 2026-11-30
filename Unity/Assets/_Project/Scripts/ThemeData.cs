using UnityEngine;

namespace Horse.Gameplay
{
    [CreateAssetMenu(menuName = "Horse/Theme", fileName = "HorseTheme")]
    public sealed class ThemeData : ScriptableObject
    {
        [Header("Optional prefabs: unit tile and ground-pivot rider")]
        public GameObject tileModel, horseModel, forkModel;
        public Material tileDark, tileLight, riderMaterial, highlightMaterial, forkMaterial;
        public Material inkMaterial, runeMaterial;
        public Color background = new Color32(17, 31, 38, 255);
        public Color dark = new Color32(48, 72, 79, 255);
        public Color lightTile = new Color32(61, 90, 94, 255);
        public Color ivory = new Color32(251, 222, 164, 255);
        public Color mint = new Color32(131, 239, 202, 255);
        public Color amber = new Color32(255, 177, 70, 255);
        public Color danger = new Color32(255, 69, 74, 255);
        public Color bluffGlow = new Color32(209, 164, 255, 255);
        public Color sunlight = new Color32(255, 242, 216, 255);
        [Range(0, 3)] public float intensity = 1.25f;
        public Vector3 lightAngles = new Vector3(51, -32, 0);
        public AudioClip jump, land, read, fooledSound, bluffSound, end, mimicEnter;
        public string energy = "ЭНЕРГИЯ", score = "СЧЁТ", summary = "ДОСЬЕ";
        public string restart = "Коснитесь, чтобы начать снова";
        public string predicted = "ПРОЧИТАН!", fooled = "ОБМАНУЛ!", bluff = "БЛЕФ!";
    }
}
