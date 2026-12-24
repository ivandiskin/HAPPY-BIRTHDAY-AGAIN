using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace HBA
{
    /// <summary>Хоррор и кровь. По умолчанию выключены, включаются только из консоли (DevConsole).
    /// Кровь: капли при ударах, лужи на траве, края экрана. Хоррор ночью: сердце, моргающий свет, лама гаснет и подбирается.</summary>
    public sealed class HorrorMode : MonoBehaviour
    {
        public static bool Horror, Blood;
        public static bool Ready => _i;
        static HorrorMode _i;

        const int MaxSplats = 40;
        static readonly RaycastHit[] Hits = new RaycastHit[24];

        Game _g;
        RawImage _edges;
        Texture2D _edgeTex, _splatTex;
        Material _splatMat;
        Mesh _quad;
        readonly List<Transform> _splats = new();
        int _nextSplat;
        float _screen, _tint = -1f, _dripAt, _puddleAt;
        float _beatAt, _beat2At = -1f, _scareAt = -1f, _flickAt, _flick = 1f, _spotBase = -1f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Horror = Blood = false;
            _i = null;
        }

        public static void Create(Game g)
        {
            if (_i || !g) return;
            var go = new GameObject("HorrorMode");
            go.transform.SetParent(g.transform, false);
            _i = go.AddComponent<HorrorMode>();
            _i._g = g;
        }

        void OnDestroy()
        {
            ClearBlood();
            if (_edgeTex) Destroy(_edgeTex);
            if (_splatTex) Destroy(_splatTex);
            if (_splatMat) Destroy(_splatMat);
            if (_quad) Destroy(_quad);
            if (_i == this) _i = null;
        }

        // ---------------- события ----------------

        public static void OnHit(Pinata p)
        {
            if (!_i || !Blood || !p) return;
            Fx.Blood(p.Center, Vector3.up * 0.2f, 12, 2.1f);
            _i.Spill(p.Center, 0.35f, Random.Range(0.18f, 0.34f), 0.3f);
            _i._screen = Mathf.Min(0.85f, _i._screen + 0.12f);
        }

        public static void OnBroken(Pinata p, Vector3 at)
        {
            if (!_i || !Blood) return;
            Fx.Blood(at, Vector3.up * 0.5f, 80, 3.6f);
            _i.Spill(at, 0.1f, Random.Range(0.9f, 1.2f), 0.25f);
            for (int i = 0; i < 6; i++) _i.Spill(at, 1.2f, Random.Range(0.25f, 0.6f), Random.Range(0.25f, 0.6f));
            _i._screen = 0.95f;
        }

        /// <summary>Испуг сразу: удар, красная вспышка, а ночью ещё и лама гаснет.</summary>
        public static void Scare()
        {
            if (!_i || !_i._g) return;
            var g = _i._g;
            if (g.sfx) Sfx.Play2D(g.sfx.hitHeavy, 0.9f, 0.5f);
            if (g.Hud) g.Hud.Flash(new Color(0.45f, 0f, 0.01f), 0.8f);
            CameraShake.Add(0.6f);
            if (Blood) _i._screen = 0.95f;
            if (_i.LlamaOut) g.stalker.Blackout(1.2f);
        }

        bool LlamaOut => _g && _g.Phase == Phase.Night && _g.stalker && _g.stalker.gameObject.activeInHierarchy;

        void Update()
        {
            if (!_g) return;
            UpdateBlood(Time.deltaTime);
            bool on = Horror && LlamaOut && _g.stalker.Lit && _g.player;
            Flicker(on);
            if (!on)
            {
                if (!Horror || !LlamaOut) _scareAt = _beat2At = -1f;
                return;
            }
            Heartbeat();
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
            if (clips == null || clips.Length == 0) return;
            float far = Mathf.InverseLerp(1.5f, 7f, Vector3.Distance(_g.player.transform.position + Vector3.up, _g.stalker.BodyCenter));
            float volume = Mathf.Lerp(0.6f, 0.22f, far);
            if (_beat2At > 0f && Time.time >= _beat2At)
            {
                _beat2At = -1f;
                Sfx.Play2D(clips, volume * 0.7f, 0.5f);
            }
            if (Time.time < _beatAt) return;
            _beatAt = Time.time + Mathf.Lerp(0.55f, 1.35f, far);
            _beat2At = Time.time + 0.18f;
            Sfx.Play2D(clips, volume, 0.58f);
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

        void UpdateBlood(float dt)
        {
            if (!Blood)
            {
                if (_splats.Count > 0 || _screen > 0f) ClearBlood();
                return;
            }
            // с ночной ламы капает
            if (LlamaOut && Time.time >= _dripAt)
            {
                _dripAt = Time.time + Random.Range(0.25f, 0.7f);
                Vector3 at = _g.stalker.BodyCenter + Vector3.down * 0.35f;
                Fx.Blood(at, Vector3.down * 2f, 2, 0.5f);
                if (Time.time >= _puddleAt)
                {
                    _puddleAt = Time.time + Random.Range(1.2f, 2.4f);
                    Spill(at, 0.15f, Random.Range(0.12f, 0.26f), 0.4f);
                }
            }
            _screen = Mathf.MoveTowards(_screen, 0f, dt * 0.3f);
            if (_screen > 0f && !_edges) BuildEdges();
            if (_edges)
            {
                _edges.enabled = _screen > 0.001f && !_g.HudHidden;
                _edges.color = new Color(1f, 1f, 1f, _screen);
            }
            TintSplats();
        }

        void ClearBlood()
        {
            StopAllCoroutines();
            foreach (var s in _splats) if (s) Destroy(s.gameObject);
            _splats.Clear();
            _nextSplat = 0;
            _screen = 0f;
            if (_edges) _edges.enabled = false;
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
            if (!Ground(from, out var hit) || !BuildSplat()) yield break;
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

        void BuildEdges()
        {
            _edgeTex = Draw("Blood edges", 256, 144, (x, y) =>
            {
                float u = x * 0.5f + 0.5f, v = y * 0.5f + 0.5f;
                float n = Mathf.PerlinNoise(u * 9f + 3.1f, v * 6f + 7.7f), fine = Mathf.PerlinNoise(u * 34f + 1.3f, v * 22f + 2.9f);
                float side = Mathf.Min(Mathf.Min(u, 1f - u) * 1.78f, Mathf.Min(v, 1f - v));
                float a = Mathf.Clamp01((0.03f + n * 0.17f + Mathf.Clamp01(fine - 0.55f) * 0.22f - side) * 16f);
                // сверху стекает полосами
                float run = Mathf.Clamp01((Mathf.PerlinNoise(u * 26f + 5.5f, 0.5f) - 0.52f) * 3.2f) * 0.36f;
                if (run > 0f) a = Mathf.Max(a, Mathf.Clamp01((run - (1f - v)) * 22f));
                float shade = Mathf.Lerp(0.18f, 0.46f, fine);
                return new Color(shade, shade * 0.03f, shade * 0.04f, a * 0.92f);
            });
            var canvas = Ui.Canvas("Blood", 5, transform); // под HUD: счётчик и подсказки остаются читаемыми
            var go = new GameObject("Edges", typeof(RectTransform), typeof(RawImage));
            go.transform.SetParent(canvas.transform, false);
            _edges = go.GetComponent<RawImage>();
            _edges.texture = _edgeTex;
            _edges.raycastTarget = false;
            Ui.Stretch(_edges.rectTransform, 0f);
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
