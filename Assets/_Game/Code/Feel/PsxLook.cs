using UnityEngine;

namespace HBA
{
    /// <summary>Параметры приставочного прохода (шейдер HBA/PsxPost). Чем дальше распад, тем грубее картинка:
    /// меньше строк, меньше цветов, иногда съезжают строки.</summary>
    [DefaultExecutionOrder(5001)]
    public sealed class PsxLook : MonoBehaviour
    {
        public static PsxLook Instance { get; private set; }
        public bool On { get; set; } = true;
        /// <summary>Строк на экране в первый, чистый день.</summary>
        public float rows = 300f;
        public float levels = 32f;
        float _glitch;

        static readonly int Psx = Shader.PropertyToID("_HBAPsx"), Rows = Shader.PropertyToID("_HBAPsxRows"),
            Levels = Shader.PropertyToID("_HBAPsxLevels"), DreadId = Shader.PropertyToID("_HBAPsxDread");

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Instance = null;
            Shader.SetGlobalFloat(Psx, 0);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (!Instance) new GameObject("PsxLook").AddComponent<PsxLook>();
        }

        void Awake()
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }

        /// <summary>Короткий всплеск помех (удар, вспышка).</summary>
        public static void Glitch(float amount) { if (Instance) Instance._glitch = Mathf.Max(Instance._glitch, amount); }

        void LateUpdate()
        {
            float d = Dread.T;
            _glitch = Mathf.MoveTowards(_glitch, 0, Time.unscaledDeltaTime * 2.5f);
            Shader.SetGlobalFloat(Psx, On ? 1f : 0f);
            Shader.SetGlobalFloat(Rows, Mathf.Lerp(rows, rows * 0.72f, d));
            Shader.SetGlobalFloat(Levels, Mathf.Lerp(levels, levels * 0.75f, d));
            Shader.SetGlobalFloat(DreadId, Mathf.Clamp01(d * d * 0.7f + _glitch));
        }

        void OnDestroy()
        {
            if (Instance == this) { Instance = null; Shader.SetGlobalFloat(Psx, 0); }
        }
    }
}
