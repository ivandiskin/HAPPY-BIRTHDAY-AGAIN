using UnityEngine;

namespace HBA
{
    /// <summary>Всё, что относится к виду и звуку. Меняется из инспектора без правки кода.</summary>
    [CreateAssetMenu(menuName = "HBA/Style Kit")]
    public class StyleKit : ScriptableObject
    {
        [Header("Палитра (материалы ниже обычно покрашены в эти цвета)")]
        public Color main = new Color32(0xE8, 0x46, 0x5B, 0xFF);
        public Color yellow = new Color32(0xF2, 0xB3, 0x3D, 0xFF);
        public Color teal = new Color32(0x3E, 0x8E, 0x86, 0xFF);
        public Color cream = new Color32(0xF1, 0xE4, 0xC8, 0xFF);
        public Color kraft = new Color32(0xC8, 0xA0, 0x6A, 0xFF);
        public Color ink = new Color32(0x2B, 0x24, 0x20, 0xFF);
        public Color cardboard = new Color32(0x9C, 0x74, 0x48, 0xFF);

        [Header("Материалы палитры (цвет берут из полей выше — меняй цвет здесь)")]
        public Material matMain;
        public Material matYellow;
        public Material matTeal;
        public Material matCream;
        public Material matKraft;
        public Material matCardboard;
        public Material matInk;
        [Tooltip("Стены и пол — отдельные, чтобы комнату можно было приглушить, не трогая пиньяты.")]
        public Material matWall;
        public Material matFloor;
        public Color wall = new Color32(0xE6, 0xD6, 0xB8, 0xFF);
        public Color floor = new Color32(0x8E, 0x6A, 0x46, 0xFF);

        [Header("Интерфейс")]
        public Font font;
        public Color uiText = new Color32(0x2B, 0x24, 0x20, 0xFF);
        public Color uiPaper = new Color32(0xF1, 0xE4, 0xC8, 0xFF);
        public Color uiAccent = new Color32(0xE8, 0x46, 0x5B, 0xFF);
        [Tooltip("Цвет текста подсказок поверх 3D: светлый с тенью.")]
        public Color hintText = new Color32(0xFF, 0xF6, 0xE6, 0xFF);

        [Header("Звуки (несколько вариантов — подряд одинаковых не будет)")]
        public AudioClip[] hit;
        public AudioClip[] hitHeavy;
        public AudioClip[] miss;
        public AudioClip[] thud;
        public AudioClip[] crunch;
        public AudioClip breakBurst;
        public AudioClip[] candyPickup;
        public AudioClip buy;
        public AudioClip tableReady;
        public AudioClip creak;
        public AudioClip horn;
        public AudioClip balloonPop;
        public AudioClip candleLight;
        public AudioClip blow;
        public AudioClip squeak;
        public AudioClip pickup;
        public AudioClip nudge;
        public AudioClip lampClank;
        public AudioClip roomTone;

        [Header("Сочность удара")]
        public float hitStopTime = 0.045f;
        public float breakHitStopTime = 0.12f;
        [Range(0, 1)] public float hitTrauma = 0.32f;
        [Range(0, 1)] public float breakTrauma = 0.8f;
        [Range(0, 1)] public float missTrauma = 0.06f;
        public float shakeDecay = 1.6f;
        public float shakeMaxAngle = 2.5f;
        public float shakeMaxOffset = 0.05f;
        [Tooltip("Сила отлёта пиньяты от удара (градусы/с на единицу).")]
        public float knockback = 70f;
        public int scrapsPerHit = 12;
        public int scrapsOnBreak = 60;
        [Tooltip("Пауза тишины перед последним хрустом.")]
        public float breakSilence = 0.09f;

#if UNITY_EDITOR
        void OnValidate() => ApplyPalette();

        /// <summary>Перекрасить материалы в цвета палитры.</summary>
        public void ApplyPalette()
        {
            Paint(matMain, main); Paint(matYellow, yellow); Paint(matTeal, teal); Paint(matCream, cream);
            Paint(matKraft, kraft); Paint(matCardboard, cardboard); Paint(matInk, ink);
            Paint(matWall, wall); Paint(matFloor, floor);
        }

        static void Paint(Material m, Color c)
        {
            if (m == null) return;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            else m.color = c;
            UnityEditor.EditorUtility.SetDirty(m);
        }
#endif
    }
}
