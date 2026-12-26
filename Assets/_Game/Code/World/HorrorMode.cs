using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace HBA
{
    /// <summary>Optional night-only atmosphere: heartbeat, light flicker and drips from the night llama.</summary>
    public sealed class HorrorMode : MonoBehaviour
    {
        public static bool Horror, Blood;
        public static bool Ready => _i;
        static HorrorMode _i;

        const int MaxSplats = 40;
        static readonly RaycastHit[] Hits = new RaycastHit[24];

        Game _g;
        Texture2D _splatTex;
        AudioSource _heart;
        AudioLowPassFilter _heartFilter;
        float _heartVolume;
        Material _splatMat;
        Mesh _quad;
        readonly List<Transform> _splats = new();
        int _nextSplat;
        float _tint = -1f, _dripAt, _puddleAt;
        float _beatAt, _beat2At = -1f, _scareAt = -1f, _flickAt, _flick = 1f, _spotBase = -1f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Horror = false;
            Blood = true;
            _i = null;
        }

        public static void Create(Game g)
        {
            if (_i || !g) return;
            var go = new GameObject("HorrorMode");
            go.transform.SetParent(g.transform, false);
            _i = go.AddComponent<HorrorMode>();
            _i._g = g;
            _i.BuildSplat(); // prewarm decal texture/mesh while loading, not during the first night
        }

        void OnDestroy()
        {
            ClearBlood();
            if (_splatTex) Destroy(_splatTex);
            if (_splatMat) Destroy(_splatMat);
            if (_quad) Destroy(_quad);
            if (_i == this) _i = null;
        }

        // ---------------- события ----------------

        /// <summary>Испуг сразу: удар, красная вспышка, а ночью ещё и лама гаснет.</summary>
        public static void Scare()
        {
            if (!_i || !_i._g || !Horror || !_i.LlamaOut) return;
            var g = _i._g;
            if (g.sfx) Sfx.Play2D(g.sfx.hitHeavy, 0.9f, 0.5f);
            if (g.Hud) g.Hud.Flash(new Color(0.45f, 0f, 0.01f), 0.8f);
            CameraShake.Add(0.6f);
            if (_i.LlamaOut) g.stalker.Blackout(1.2f);
        }

        bool LlamaOut => _g && _g.Phase == Phase.Night && _g.stalker && _g.stalker.gameObject.activeInHierarchy;

        void Update()
        {
            if (!_g) return;
            bool active = Horror && LlamaOut && !_g.Cinematic && _g.player;
            UpdateBlood(active);
            Flicker(active && _g.stalker.Lit);
            if (!active)
            {
                if (_heart && _heart.gameObject.activeSelf)
                {
                    _heart.Stop();
                    _heart.gameObject.SetActive(false);
                }
                _heartVolume = 0f;
                _beatAt = 0f;
                _scareAt = _beat2At = -1f;
                return;
            }
            Heartbeat();
            if (!_g.stalker.Lit) return;
            if (_scareAt < 0f) _scareAt = Time.time + Random.Range(14f, 26f);
            if (Time.time >= _scareAt)
            {
                _scareAt = -1f;
                if (_g.sfx) Sfx.Play(_g.sfx.creak, _g.stalker.BodyCenter, 0.8f, 0.55f);
                _g.stalker.Blackout(1.2f);
            }
        }

        // ---------------- хоррор ----------------

        /// <summary>Два глухих удара. Чем ближе лама, тем чаще и громче.</summary>
        void Heartbeat()
        {
            var clips = _g.sfx ? _g.sfx.thump : null;
            if (clips == null || clips.Length == 0 || !clips[0]) return;
            if (!_heart)
            {
                var child = new GameObject("Night heartbeat");
                child.transform.SetParent(transform, false);
                _heart = child.AddComponent<AudioSource>();
                _heart.playOnAwake = false;
                _heart.spatialBlend = 0f;
                _heart.priority = 72;
                _heartFilter = child.AddComponent<AudioLowPassFilter>();
                _heartFilter.cutoffFrequency = 180f;
            }
            if (!_heart.gameObject.activeSelf) _heart.gameObject.SetActive(true);
            float far = Mathf.InverseLerp(1.5f, 8f, Vector3.Distance(_g.player.transform.position + Vector3.up, _g.stalker.BodyCenter));
            _heartVolume = Mathf.MoveTowards(_heartVolume, Mathf.Lerp(0.52f, 0.08f, far), Time.deltaTime * 1.4f);
            _heart.volume = _heartVolume;
            _heartFilter.cutoffFrequency = Mathf.Lerp(255f, 135f, far);
            if (_beat2At > 0f && Time.time >= _beat2At)
            {
                _beat2At = -1f;
                _heart.pitch = .52f;
                _heart.PlayOneShot(clips[0], .62f);
            }
            if (Time.time < _beatAt) return;
            _beatAt = Time.time + Mathf.Lerp(0.62f, 1.25f, far);
            _beat2At = Time.time + 0.16f;
            _heart.pitch = .67f;
            _heart.PlayOneShot(clips[0], 1f);
        }

        void Flicker(bool on)
        {
            var spot = _g.stalker ? _g.stalker.spot : null;
            if (!spot) return;
            if (!on)
            {
                if (_spotBase >= 0f) spot.intensity = _spotBase;
                _spotBase = -1f;
                return;
            }
            if (_spotBase < 0f) _spotBase = spot.intensity;
            if (Time.time >= _flickAt)
            {
                bool dip = Random.value < 0.24f;
                _flick = dip ? Random.Range(0.05f, 0.4f) : Random.Range(0.8f, 1.08f);
                _flickAt = Time.time + (dip ? Random.Range(0.04f, 0.1f) : Random.Range(0.08f, 0.5f));
            }
            spot.intensity = _spotBase * _flick;
        }

        // ---------------- кровь ----------------

        bool _bloodActive;
        void UpdateBlood(bool active)
        {
            if (!active || !Blood)
            {
                if (_bloodActive || _splats.Count > 0) ClearBlood();
                return;
            }
            _bloodActive = true;
            // Start only once the llama has actually descended into the yard.
            if (_g.stalker.Lit && Time.time >= _dripAt)
            {
                _dripAt = Time.time + Random.Range(0.25f, 0.55f);
                Vector3 at = _g.stalker.BodyCenter + Vector3.down * 0.25f;
                Fx.Blood(at, Vector3.down, 1, 0.65f);
                if (Time.time >= _puddleAt)
                {
                    _puddleAt = Time.time + Random.Range(1.2f, 2.4f);
                    float delay = Ground(at, out var ground)
                        ? Mathf.Sqrt(2f * Mathf.Max(.1f, at.y - ground.point.y) / 9.81f)
                        : .55f;
                    Spill(at, 0.07f, Random.Range(0.12f, 0.25f), delay);
                }
            }
            TintSplats();
        }

        void ClearBlood()
        {
            StopAllCoroutines();
            Fx.ClearBlood();
            foreach (var splat in _splats) if (splat) Destroy(splat.gameObject);
            _splats.Clear();
            _nextSplat = 0;
            _bloodActive = false;
            _dripAt = _puddleAt = 0f;
        }

        void Spill(Vector3 from, float spread, float size, float delay)
        {
            Vector2 o = Random.insideUnitCircle * spread;
            StartCoroutine(SpillRoutine(from + new Vector3(o.x, 0f, o.y), size, delay));
        }

        /// <summary>Лужа появляется, когда капли долетели, и быстро расплывается.</summary>
        IEnumerator SpillRoutine(Vector3 from, float size, float delay)
        {
            yield return new WaitForSeconds(delay);
            if (!Horror || !Blood || !LlamaOut || !Ground(from, out var hit) || !BuildSplat()) yield break;
            Transform t;
            if (_splats.Count < MaxSplats)
            {
                var go = new GameObject("Blood splat");
                go.transform.SetParent(transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = _quad;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = _splatMat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                t = go.transform;
                _splats.Add(t);
            }
            else
            {
                t = _splats[_nextSplat];
                _nextSplat = (_nextSplat + 1) % MaxSplats;
            }
            t.SetPositionAndRotation(hit.point + hit.normal * Random.Range(0.012f, 0.02f),
                Quaternion.FromToRotation(Vector3.up, hit.normal) * Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
            for (float k = 0f; k < 1f && t;)
            {
                k = Mathf.Min(1f, k + Time.deltaTime / 0.22f);
                t.localScale = Vector3.one * (size * Mathf.Lerp(0.35f, 1f, 1f - (1f - k) * (1f - k)));
                yield return null;
            }
        }

        /// <summary>Земля под точкой: пиньяты, конфеты и игрок не считаются.</summary>
        static bool Ground(Vector3 from, out RaycastHit best)
        {
            best = default;
            bool found = false;
            int n = Physics.RaycastNonAlloc(from, Vector3.down, Hits, 8f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var h = Hits[i];
                if (h.rigidbody || h.normal.y < 0.7f || h.collider is CharacterController) continue;
                if (h.collider.GetComponentInParent<Pinata>() || h.collider.GetComponentInParent<Candy>()) continue;
                if (found && h.point.y <= best.point.y) continue;
                best = h;
                found = true;
            }
            return found;
        }

        // ---------------- картинки ----------------

        bool BuildSplat()
        {
            if (_splatMat) return true;
            var shader = Resources.Load<Shader>("HBA/Fx/FxParticle");
            if (!shader) return false;
            var drops = new[]
            {
                new Vector3(0.72f, 0.31f, 0.10f), new Vector3(-0.66f, 0.52f, 0.07f), new Vector3(-0.78f, -0.22f, 0.11f),
                new Vector3(0.18f, -0.82f, 0.08f), new Vector3(0.58f, -0.62f, 0.06f), new Vector3(-0.12f, 0.84f, 0.06f),
            };
            _splatTex = Draw("Blood splat", 128, 128, (x, y) =>
            {
                float r = Mathf.Sqrt(x * x + y * y), a = Mathf.Atan2(y, x);
                float edge = 0.38f + 0.2f * Mathf.PerlinNoise(Mathf.Cos(a) * 1.7f + 5f, Mathf.Sin(a) * 1.7f + 5f)
                    + 0.14f * Mathf.Pow(Mathf.Abs(Mathf.Sin(a * 3.5f + 1f)), 6f);
                float m = Mathf.Clamp01((edge - r) * 14f);
                foreach (var d in drops)
                    m = Mathf.Max(m, Mathf.Clamp01((d.z - Mathf.Sqrt((x - d.x) * (x - d.x) + (y - d.y) * (y - d.y))) * 18f));
                float shade = Mathf.Lerp(0.75f, 1f, Mathf.Clamp01(r / edge));
                return new Color(shade, shade, shade, m * 0.95f);
            });
            _splatMat = new Material(shader) { name = "Blood splat", hideFlags = HideFlags.DontSave, renderQueue = 2990 };
            _splatMat.SetTexture("_MainTex", _splatTex);
            _splatMat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            _splatMat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            _splatMat.SetFloat("_Shade", 0f);
            _splatMat.SetFloat("_Pull", 0.03f);
            _quad = new Mesh { name = "Blood splat", hideFlags = HideFlags.DontSave };
            _quad.vertices = new[] { new Vector3(-0.5f, 0, -0.5f), new Vector3(-0.5f, 0, 0.5f), new Vector3(0.5f, 0, 0.5f), new Vector3(0.5f, 0, -0.5f) };
            _quad.uv = new[] { new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0) };
            _quad.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
            _quad.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            _tint = -1f;
            TintSplats();
            return true;
        }

        /// <summary>Лужи не освещаются, поэтому к ночи темнеют сами.</summary>
        void TintSplats()
        {
            if (!_quad) return;
            float night = _g.atmosphere ? _g.atmosphere.T : 0f;
            if (Mathf.Abs(night - _tint) < 0.01f) return;
            _tint = night;
            var c = new Color(0.42f, 0.015f, 0.02f) * Mathf.Lerp(1f, 0.38f, night);
            c.a = 1f;
            _quad.colors = new[] { c, c, c, c };
        }

        /// <summary>Картинка функцией от координат −1..1.</summary>
        static Texture2D Draw(string name, int w, int h, System.Func<float, float, Color> f)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false)
                { name = name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.DontSave };
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    px[y * w + x] = f((x + 0.5f) / w * 2f - 1f, (y + 0.5f) / h * 2f - 1f);
            t.SetPixels(px);
            t.Apply(false, true);
            return t;
        }
    }
}
