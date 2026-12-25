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
        public int Mode { get; private set; } = 4;
        public bool Outline { get; private set; } = false;
        public float OutlineWidth { get; private set; } = 1.25f;
        public float OutlineStrength { get; private set; } = 0.88f;
        Shader _shader;
        readonly Dictionary<Material, Material> _styled = new();
        readonly Dictionary<Material, Material> _original = new();
        float _nextScan;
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
            if (Time.unscaledTime >= _nextScan)
            {
                _nextScan = Time.unscaledTime + 0.35f;
                Refresh();
            }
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
            SetMode(4);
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
            if (alpha) m.EnableKeyword("_ALPHATEST_ON");
            _styled.Add(source, m);
            _original.Add(m, source);
            return m;
        }

        public void Refresh()
        {
            foreach (var r in FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (!(r is MeshRenderer || r is SkinnedMeshRenderer || r is LineRenderer)) continue;
                r.GetSharedMaterials(_scratch);
                bool changed = false;
                for (int i = 0; i < _scratch.Count; i++)
                {
                    var next = Convert(_scratch[i]);
                    if (next != _scratch[i]) { _scratch[i] = next; changed = true; }
                }
                if (changed) r.SetSharedMaterials(_scratch);
            }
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
