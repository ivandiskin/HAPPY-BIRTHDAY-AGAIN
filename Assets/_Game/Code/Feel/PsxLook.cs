using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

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
        public const int DefaultMode = 2;
        public const float DefaultStrength = .30f;
        public int Mode { get; private set; } = DefaultMode;
        /// <summary>Общая сила эффекта, 0..1 (F1).</summary>
        public float Strength { get; private set; } = DefaultStrength;
        /// <summary>Насколько эффект проявлен сейчас.</summary>
        public float Amount { get; private set; }
        float _glitch;
        UniversalRenderPipelineAsset _pipeline;
        readonly List<(ScriptableRendererFeature feature, bool wasActive)> _passes = new();

        // Full-screen features copy the camera color buffer even when the shader returns
        // its input unchanged. Skip the entire pass when its effect is inactive.
        void GateRenderPasses()
        {
            var current = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (_pipeline != current)
            {
                RestoreRenderPasses();
                _pipeline = current;
                if (_pipeline)
                {
                    foreach (var data in _pipeline.rendererDataList)
                    {
                        if (!data) continue;
                        foreach (var feature in data.rendererFeatures)
                        {
                            if (!feature || (feature.name != "HBA PsxPost" && feature.name != "HBA EchoMask")) continue;
                            if (_passes.Exists(p => p.feature == feature)) continue;
                            _passes.Add((feature, feature.isActive));
                        }
                    }
                }
            }
            bool echo = Game.I && Game.I.echo && Game.I.echo.On;
            foreach (var entry in _passes)
            {
                if (!entry.feature) continue;
                bool active = entry.wasActive && (entry.feature.name == "HBA PsxPost" ? Amount >= 0.001f : echo);
                if (entry.feature.isActive != active) entry.feature.SetActive(active);
            }
        }

        // Never persist runtime toggles into the renderer assets or leave the editor changed.
        void RestoreRenderPasses()
        {
            foreach (var entry in _passes)
                if (entry.feature && entry.feature.isActive != entry.wasActive)
                    entry.feature.SetActive(entry.wasActive);
            _passes.Clear();
            _pipeline = null;
        }

        void OnDisable() => RestoreRenderPasses();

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

        public void ResetLook() => Set(DefaultMode, DefaultStrength);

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
            Shader.SetGlobalFloat(DreadId, 0f); // Retain pixel styling, never horror glitches.
            GateRenderPasses();
        }

        void OnDestroy()
        {
            if (Instance == this) { Instance = null; Shader.SetGlobalFloat(Psx, 0); }
        }
    }
}
