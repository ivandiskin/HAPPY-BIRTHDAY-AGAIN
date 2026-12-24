using UnityEngine;

namespace HBA
{
    /// <summary>Параметры приставочного прохода (шейдер HBA/PsxPost). Первые дни его нет совсем: рисованный стиль чистый.
    /// Со второй стадии распада он постепенно проступает — меньше строк, меньше цветов, потом съезжают строки.</summary>
    [DefaultExecutionOrder(5001)]
    public sealed class PsxLook : MonoBehaviour
    {
        public static PsxLook Instance { get; private set; }
        /// <summary>По сюжету / выключено / полная сила сразу (F1).</summary>
        public static readonly string[] Names = { "По сюжету", "Выкл", "Всегда" };
        public int Mode { get; private set; }
        /// <summary>Общая сила эффекта, 0..1 (F1).</summary>
        public float Strength { get; private set; } = 1f;
        /// <summary>Насколько эффект проявлен сейчас.</summary>
        public float Amount { get; private set; }
        float _glitch;

        // По стадиям 0..6: доля эффекта, строк на экране, уровней цвета.
        static readonly float[] StageAmount = { 0f, 0f, 0.3f, 0.5f, 0.7f, 0.85f, 1f };
        static readonly float[] StageRows = { 720f, 720f, 600f, 480f, 390f, 320f, 270f };
        static readonly float[] StageLevels = { 64f, 64f, 48f, 40f, 34f, 29f, 25f };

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

        public void Set(int mode, float strength)
        {
            Mode = Mathf.Clamp(mode, 0, Names.Length - 1);
            Strength = Mathf.Clamp01(strength);
        }

        public void ResetLook() => Set(0, 1f);

        /// <summary>Короткий всплеск помех (удар в финале, вспышка).</summary>
        public static void Glitch(float amount) { if (Instance) Instance._glitch = Mathf.Max(Instance._glitch, amount); }

        void LateUpdate()
        {
            int stage = Mode == 2 ? Dread.Max : Dread.Stage;
            float d = stage / (float)Dread.Max;
            _glitch = Mathf.MoveTowards(_glitch, 0, Time.unscaledDeltaTime * 2.5f);
            Amount = Mode == 1 ? 0f : StageAmount[stage] * Strength;
            Shader.SetGlobalFloat(Psx, Amount);
            Shader.SetGlobalFloat(Rows, StageRows[stage]);
            Shader.SetGlobalFloat(Levels, StageLevels[stage]);
            Shader.SetGlobalFloat(DreadId, Mathf.Clamp01(d * d * 0.7f + _glitch));
        }

        void OnDestroy()
        {
            if (Instance == this) { Instance = null; Shader.SetGlobalFloat(Psx, 0); }
        }
    }
}
