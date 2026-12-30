using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace HBA
{
    /// <summary>Reversible daytime camera grading and focus. The authored horror-night volume is preserved.</summary>
    [DefaultExecutionOrder(5100)]
    public sealed class CameraLook : MonoBehaviour
    {
        public static CameraLook Instance { get; private set; }
        public static readonly string[] Names = { "Original", "Soft", "Dream", "Retro", "Festive" };
        public const int DefaultMode = 4;
        public int Mode { get; private set; } = DefaultMode;
        public float Blur { get; private set; }
        public bool DepthBlur { get; private set; }
        public float FocusDistance { get; private set; }
        public float BloomStrength { get; private set; }
        public float VignetteStrength { get; private set; }
        public float GrainStrength { get; private set; }
        public float Chromatic { get; private set; }
        public float Lens { get; private set; }
        public float Backdrop { get; private set; }

        Volume _volume;
        VolumeProfile _profile;
        DepthOfField _focus;
        Bloom _bloom;
        Vignette _vignette;
        FilmGrain _grain;
        ChromaticAberration _chroma;
        LensDistortion _lens;
        ColorAdjustments _color;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Instance = null;
            Shader.SetGlobalFloat("_HBABackdropSoft", 0f);
            Shader.SetGlobalFloat("_HBABackdropBlur",0f);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (!Instance) new GameObject("Camera Look").AddComponent<CameraLook>();
        }

        void Awake()
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
            _profile = ScriptableObject.CreateInstance<VolumeProfile>();
            _profile.hideFlags = HideFlags.DontSave;
            _volume = gameObject.AddComponent<Volume>();
            _volume.isGlobal = true;
            _volume.priority = 15f;
            _volume.sharedProfile = _profile;

            // Only override properties that this preview owns.
            _focus = _profile.Add<DepthOfField>(false);
            _focus.mode.overrideState = _focus.gaussianStart.overrideState = _focus.gaussianEnd.overrideState =
                _focus.gaussianMaxRadius.overrideState = _focus.highQualitySampling.overrideState = true;
            _focus.highQualitySampling.value = true;

            _bloom = _profile.Add<Bloom>(false);
            _bloom.intensity.overrideState = _bloom.scatter.overrideState = _bloom.threshold.overrideState = true;
            _bloom.threshold.value = 1.0f;
            _bloom.scatter.value = .78f;

            _vignette = _profile.Add<Vignette>(false);
            _vignette.intensity.overrideState = _vignette.smoothness.overrideState = true;
            _vignette.smoothness.value = .78f;

            _grain = _profile.Add<FilmGrain>(false);
            _grain.intensity.overrideState = _grain.type.overrideState = true;
            _grain.type.value = FilmGrainLookup.Thin1;

            _chroma = _profile.Add<ChromaticAberration>(false);
            _chroma.intensity.overrideState = true;

            _lens = _profile.Add<LensDistortion>(false);
            _lens.intensity.overrideState = _lens.scale.overrideState = true;

            _color = _profile.Add<ColorAdjustments>(false);
            _color.saturation.overrideState = _color.contrast.overrideState = _color.postExposure.overrideState = true;
            SetMode(DefaultMode);
        }

        public void SetMode(int mode)
        {
            Mode = Mathf.Clamp(mode,0,Names.Length-1);
            DepthBlur = false;
            switch(Mode)
            {
                case 0: SetValues(0,5f,.55f,.2f,0,0,0,0); break;
                case 1: SetValues(.25f,4.4f,.65f,.20f,.055f,0,0,.85f); break;
                case 2: SetValues(1.5f,3.7f,1.1f,.29f,.12f,.035f,-.10f,1f); break;
                // Яркий праздник: почти без виньетки и зерна, рисунок стен чёткий.
                case 4: SetValues(.25f,4.8f,.62f,.13f,.05f,.03f,.05f,1f); break;
                default: SetValues(.85f,4.8f,.58f,.38f,.22f,.14f,.09f,1f); break;
            }
        }

        public void SetValues(float blur,float focus,float bloom,float vignette,float grain,float chromatic,float lens,float backdrop)
        {
            Blur = Mathf.Clamp(blur,0,1.5f);
            FocusDistance = Mathf.Clamp(focus,2.5f,16);
            BloomStrength = Mathf.Clamp(bloom,0,1.6f);
            VignetteStrength = Mathf.Clamp(vignette,0,.65f);
            GrainStrength = Mathf.Clamp(grain,0,.5f);
            Chromatic = Mathf.Clamp(chromatic,0,.25f);
            Lens = Mathf.Clamp(lens,-.25f,.25f);
            Backdrop = Mathf.Clamp01(backdrop);

            _focus.mode.value = !DepthBlur || Blur < .5f ? DepthOfFieldMode.Off : DepthOfFieldMode.Gaussian;
            _focus.gaussianStart.value = FocusDistance;
            _focus.gaussianEnd.value = FocusDistance + 3.5f;
            _focus.gaussianMaxRadius.value = Mathf.Max(.5f,Blur);
            _bloom.intensity.value = BloomStrength;
            _vignette.intensity.value = VignetteStrength;
            _grain.intensity.value = GrainStrength;
            _chroma.intensity.value = Chromatic;
            _lens.intensity.value = Lens;
            _lens.scale.value = 1f + Mathf.Abs(Lens)*.15f;
            _color.saturation.value = Mode == 2 ? 10f : Mode == 3 ? 8f : Mode == 4 ? 20f : 15f;
            _color.contrast.value = Mode == 2 ? 2f : Mode == 3 ? 10f : 5f;
            _color.postExposure.value = Mode == 4 ? .38f : .15f;
            ApplyWeight();
        }

        public void SetDepthBlur(bool enabled)
        {
            DepthBlur = enabled;
            _focus.mode.value = DepthBlur && Blur >= .5f ? DepthOfFieldMode.Gaussian : DepthOfFieldMode.Off;
        }

        void LateUpdate() => ApplyWeight();

        void ApplyWeight()
        {
            if (!_volume) return;
            var g = Game.I;
            float t = g && g.atmosphere ? g.atmosphere.T : 0f;
            float amount = Mode == 0 ? 0f : 1f - Mathf.SmoothStep(0,1,Mathf.InverseLerp(.18f,.85f,t));
            _volume.weight = amount;
            Shader.SetGlobalFloat("_HBABackdropSoft", Backdrop * amount);
            Shader.SetGlobalFloat("_HBABackdropBlur", Blur * amount);
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            Shader.SetGlobalFloat("_HBABackdropSoft",0f);
            Shader.SetGlobalFloat("_HBABackdropBlur",0f);
            if (_profile)
            {
                foreach(var c in _profile.components) if(c) Destroy(c);
                Destroy(_profile);
            }
        }
    }
}
