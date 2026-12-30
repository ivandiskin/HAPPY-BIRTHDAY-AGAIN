using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace HBA
{
    /// <summary>Runtime art direction. Original materials remain unchanged, including when returning to the original look.</summary>
    [DefaultExecutionOrder(5000)]
    public sealed class WorldStyle : MonoBehaviour
    {
        public static WorldStyle Instance { get; private set; }
        public static readonly string[] Names = { "Original", "Flat", "Soft", "Toon", "Painted" };
        /// <summary>Вид по умолчанию: Toon без обводки.</summary>
        public const int DefaultMode = 3;
        public int Mode { get; private set; } = DefaultMode;
        public bool Outline { get; private set; } = false;
        public float OutlineWidth { get; private set; } = 1.25f;
        public float OutlineStrength { get; private set; } = 0.88f;
        Shader _shader;
        readonly Dictionary<Material, Material> _styled = new();
        readonly Dictionary<Material, Material> _original = new();
        float _nextScan;
        bool _initialScan;
        Renderer[] _pendingScan;
        int _scanCursor;
        const int ScanSlice = 48;
        readonly List<Material> _scratch = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Instance = null;
            Shader.SetGlobalFloat("_HBAOutlineStrength", 0);
            Shader.SetGlobalFloat("_HBAStyleNight", 0);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (!Instance) new GameObject("WorldStyle").AddComponent<WorldStyle>();
        }

        void Awake()
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
            _shader = Resources.Load<Shader>("StylizedWorld");
            if (!_shader || !_shader.isSupported) Mode = 0;
            ApplyGlobals();
        }

        void LateUpdate()
        {
            var g = Game.I;
            Shader.SetGlobalFloat("_HBAStyleNight", g && g.atmosphere ? g.atmosphere.T : 0);
            if (!_initialScan)
            {
                _initialScan = true;
                Refresh(); // Initial authored and pooled inactive renderers, before gameplay.
                _nextScan = Time.unscaledTime + 2f;
            }
            if (Mode == 0) return;
            if (_pendingScan == null && Time.unscaledTime >= _nextScan)
            {
                _pendingScan = FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
                _scanCursor = 0;
                _nextScan = Time.unscaledTime + 2f;
            }
            if (_pendingScan == null) return;
            using var marker = RefreshMarker.Auto();
            int limit = Mathf.Min(_scanCursor + ScanSlice, _pendingScan.Length);
            while (_scanCursor < limit) ApplyRenderer(_pendingScan[_scanCursor++]);
            if (_scanCursor >= _pendingScan.Length) _pendingScan = null;
        }

        public void SetMode(int mode)
        {
            Mode = _shader && _shader.isSupported ? Mathf.Clamp(mode, 0, Names.Length - 1) : 0;
            ApplyGlobals();
            Refresh();
        }

        public void SetOutline(bool enabled, float width, float strength)
        {
            Outline = enabled;
            OutlineWidth = Mathf.Clamp(width, 0.5f, 3f);
            OutlineStrength = Mathf.Clamp01(strength);
            ApplyGlobals();
        }

        public void ResetLook()
        {
            SetMode(DefaultMode);
            SetOutline(false, 1.25f, 0.88f);
        }

        void ApplyGlobals()
        {
            Shader.SetGlobalFloat("_HBAStyleMode", Mode);
            Shader.SetGlobalFloat("_HBAOutlineWidth", OutlineWidth);
            Shader.SetGlobalFloat("_HBAOutlineStrength", Outline ? OutlineStrength : 0);
        }

        public static Material Resolve(Material material) => Instance ? Instance.Convert(material) : material;

        Material Convert(Material source)
        {
            if (!source) return source;
            if (_original.TryGetValue(source, out var original))
                return Mode == 0 ? original : source;
            if (Mode == 0 || !_shader) return source;
            string shaderName = source.shader.name;
            if (shaderName != "Universal Render Pipeline/Lit" &&
                shaderName != "Universal Render Pipeline/Simple Lit") return source;
            if (source.renderQueue > (int)RenderQueue.AlphaTest || (source.HasProperty("_Surface") && source.GetFloat("_Surface") > 0)) return source;
            if (_styled.TryGetValue(source, out var existing)) return existing;

            bool emission = source.IsKeywordEnabled("_EMISSION");
            bool alpha = source.IsKeywordEnabled("_ALPHATEST_ON");
            var m = new Material(source) { shader = _shader, name = source.name + " (HBA Style)", hideFlags = HideFlags.DontSave };
            m.renderQueue = source.renderQueue;
            // Preserve authored culling when the runtime material changes shader.
            if (source.HasProperty("_Cull")) m.SetFloat("_Cull", source.GetFloat("_Cull"));
            // Only the painted pavilion should have neutral flat lighting across its corners.
            var texture = source.HasProperty("_BaseMap") ? source.GetTexture("_BaseMap") : null;
            bool mural = source.name == "Mural" || source.name == "Ceiling" || source.name == "MuralTree" ||
                (texture && texture.name.StartsWith("Mural_"));
            m.SetFloat("_HBABackdrop", mural ? 1f : 0f);
            m.shaderKeywords = System.Array.Empty<string>();
            if (emission) m.EnableKeyword("_EMISSION");
            // Only cottage glass and lantern have an authored emissive atlas.
            // Explicitly retain its map: source Lit keyword can be absent after import.
            if (source.name == "Gen_PaintedCottage" && source.HasProperty("_EmissionMap") &&
                source.GetTexture("_EmissionMap") is Texture glow && glow.name == "PaintedCottageGlow")
            {
                m.SetTexture("_EmissionMap", glow);
                m.SetColor("_EmissionColor", source.GetColor("_EmissionColor"));
                m.SetFloat("_HBACottageGlow", 1f);
            }
            if (alpha) m.EnableKeyword("_ALPHATEST_ON");
            _styled.Add(source, m);
            _original.Add(m, source);
            return m;
        }

        static readonly Unity.Profiling.ProfilerMarker RefreshMarker = new("HBA.WorldStyle.Refresh");
        public void Refresh()
        {
            using var marker = RefreshMarker.Auto();
            _pendingScan = null;
            foreach (var r in FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                ApplyRenderer(r);
        }

        void ApplyRenderer(Renderer r)
        {
            if (!r || !(r is MeshRenderer || r is SkinnedMeshRenderer || r is LineRenderer)) return;
            r.GetSharedMaterials(_scratch);
            bool changed = false;
            for (int i = 0; i < _scratch.Count; i++)
            {
                var next = Convert(_scratch[i]);
                if (next != _scratch[i]) { _scratch[i] = next; changed = true; }
            }
            if (changed) r.SetSharedMaterials(_scratch);
        }

        void OnDestroy()
        {
            if (Instance != this) return;
            Mode = 0;
            Refresh();
            foreach (var m in _styled.Values) if (m) Destroy(m);
            Instance = null;
            Shader.SetGlobalFloat("_HBAOutlineStrength", 0);
            Shader.SetGlobalFloat("_HBAStyleNight", 0);
        }
    }
}
