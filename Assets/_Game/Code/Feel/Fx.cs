using UnityEngine;

namespace HBA
{
    /// <summary>Общие системы частиц: одна система на вид эффекта, частицы выпускаются в нужной точке.
    /// Четыре старые системы лежат в сцене, системы ударов по пиньяте собираются в Awake (картинки — FxArt).
    /// Вспышка, звезда, штрихи и кольцо живут в реальном времени и видны во время HitStop, бумага ждёт его конца.</summary>
    public class Fx : MonoBehaviour
    {
        static Fx _i;
        public ParticleSystem scraps;   // обрывки бумаги
        public ParticleSystem confetti; // поломка пиньяты
        public ParticleSystem smoke;    // задутые свечи, падение стен
        public ParticleSystem sparks;   // огоньки

        static readonly Color32[] Paper =
        {
            new Color32(255, 78, 160, 255), new Color32(52, 200, 245, 255), new Color32(255, 214, 54, 255), new Color32(255, 136, 46, 255),
            new Color32(98, 214, 92, 255), new Color32(164, 98, 240, 255), new Color32(255, 250, 240, 255),
        };
        static readonly Color32[] Pastel =
        {
            new Color32(255, 205, 226, 170), new Color32(200, 236, 255, 170), new Color32(255, 241, 196, 170), new Color32(226, 208, 255, 170),
        };
        static readonly Color32 Cream = new Color32(255, 238, 214, 110);

        FxArt _art;
        ParticleSystem _flash, _starFist, _starBat, _streaks, _ring, _puff, _paper, _strips, _candy, _confetti, _ribbons, _twinkle, _blood;

        void Awake()
        {
            _i = this;
            _art = new FxArt();
            if (_art.Ok) Build();
        }

        void OnDestroy()
        {
            _art?.Dispose();
            if (_i == this) _i = null;
        }

        // ---------------- старые эффекты ----------------

        public static void Scraps(Vector3 pos, Vector3 dir, int count) => Emit(_i ? _i.scraps : null, pos, dir, count, 3.2f);
        public static void Confetti(Vector3 pos, int count) => Emit(_i ? _i.confetti : null, pos, Vector3.up, count, 4.5f);
        public static void Smoke(Vector3 pos, int count, float speed = 0.5f) => Emit(_i ? _i.smoke : null, pos, Vector3.up, count, speed);
        /// <summary>Мягкие клубы картонной пыли: расходятся по сторонам и быстро тают.</summary>
        public static void Dust(Vector3 pos, int count, float speed)
        {
            if (!_i) return;
            if (!_i._art.Ok) { Smoke(pos, count, speed); return; }
            for (int i = 0; i < count; i++)
            {
                Vector3 v = Random.insideUnitSphere;
                v.y = Mathf.Abs(v.y) * 0.5f;
                Put(_i._puff, pos + Random.insideUnitSphere * 0.15f, v * speed, Random.Range(0.16f, 0.34f), Random.Range(0.45f, 0.9f), new Color(1f, 0.93f, 0.82f, 0.5f));
            }
        }

        /// <summary>Один клуб тёплого дымка над грилем.</summary>
        public static void Steam(Vector3 pos)
        {
            if (!_i || !_i._art.Ok) return;
            Put(_i._puff, pos, new Vector3(Random.Range(-0.06f, 0.10f), Random.Range(0.42f, 0.6f), Random.Range(-0.06f, 0.06f)),
                Random.Range(0.14f, 0.24f), Random.Range(1.2f, 1.9f), new Color(0.97f, 0.97f, 1f, 0.38f));
        }

        // One strand of fine smoke over a freshly extinguished wick; reuse the shared emitter.
        public static void WickSmoke(Vector3 wick, Vector3 breath, int index)
        {
            if (!_i || !_i.smoke) return;
            Vector3 drift = Vector3.Cross(Vector3.up, breath) * (.028f * Mathf.Sin(index * .77f));
            var p = new ParticleSystem.EmitParams {
                position = wick, velocity = Vector3.up * (.16f + .012f * index) + breath * (.11f - .012f * index) + drift,
                startSize = .017f + .001f * index, startLifetime = .56f + .018f * index,
                startColor = new Color32(212, 202, 190, 180), applyShapeToPosition = false
            };
            _i.smoke.Emit(p, 1);
        }

        // One smouldering point at the wick, not a burst of spark particles.
        public static void WickEmber(Vector3 wick, Vector3 breath)
        {
            if (!_i || !_i.sparks) return;
            _i.sparks.Emit(new ParticleSystem.EmitParams {
                position = wick, velocity = Vector3.up * .06f + breath * .06f,
                startSize = .008f, startLifetime = .20f,
                startColor = new Color32(255, 116, 26, 240), applyShapeToPosition = false
            }, 1);
        }

        public static void Sparks(Vector3 pos, int count) => Emit(_i ? _i.sparks : null, pos, Vector3.up, count, 1.4f);

        /// <summary>Тёмно-красные капли: разлетаются и падают. Включаются из консоли (HorrorMode.Blood).</summary>
        public static void Blood(Vector3 pos, Vector3 dir, int count, float speed)
        {
            if (!_i || !_i._blood) return;
            var p = new ParticleSystem.EmitParams();
            for (int i = 0; i < count; i++)
            {
                p.position = pos + Random.insideUnitSphere * 0.055f;
                p.velocity = (dir + Random.insideUnitSphere * 0.18f).normalized * (speed * Random.Range(0.6f, 1.1f));
                p.startColor = Color32.Lerp(new Color32(70, 2, 4, 255), new Color32(150, 8, 10, 255), Random.value);
                p.startSize = Random.Range(0.025f, 0.055f);
                p.startLifetime = Random.Range(0.8f, 1.25f);
                _i._blood.Emit(p, 1);
            }
        }

        public static void ClearBlood()
        {
            if (_i && _i._blood) _i._blood.Clear();
        }

        static void Emit(ParticleSystem ps, Vector3 pos, Vector3 dir, int count, float speed)
        {
            if (ps == null) return;
            var p = new ParticleSystem.EmitParams { applyShapeToPosition = true };
            for (int i = 0; i < count; i++)
            {
                p.position = pos;
                p.velocity = (dir.normalized * 0.7f + Random.insideUnitSphere).normalized * speed * Random.Range(0.4f, 1.1f);
                ps.Emit(p, 1);
            }
        }

        // ---------------- удары по пиньяте ----------------

        /// <summary>Удар: вспышка, звезда, штрихи, клочки бумаги, на сильном ударе ещё кольцо. dir — куда летит удар, power 0..1.5.</summary>
        public static void Impact(Vector3 pos, Vector3 dir, float power, bool bat)
        {
            if (!_i) return;
            if (!_i._art.Ok) { Scraps(pos, -dir, 10); return; }
            power = Mathf.Clamp(power, 0f, 1.5f);
            dir = Axes(dir, out var u, out var v);
            float k = 0.8f + 0.4f * power;
            Vector3 front = pos - dir * 0.05f;

            Put(_i._flash, front, Vector3.zero, 0.26f + 0.1f * power, 0.055f, new Color(1f, 0.76f, 0.42f, 0.45f + 0.15f * power));
            Put(bat ? _i._starBat : _i._starFist, front, Vector3.zero, (bat ? 0.27f : 0.22f) + 0.13f * power, 0.12f + 0.03f * power, Color.white);
            if (power >= 0.9f) Put(_i._ring, front, Vector3.zero, 0.55f * k, 0.2f, new Color(1f, 0.95f, 0.8f, 0.75f));

            // Штрихи: веер ровный, с небольшим разбросом, чтобы не слипались.
            int n = Mathf.RoundToInt(6 + 4 * power);
            float a0 = Random.value * Mathf.PI * 2f;
            for (int i = 0; i < n; i++)
            {
                Vector3 r = Around(u, v, a0 + (i + Random.Range(-0.3f, 0.3f)) * Mathf.PI * 2f / n);
                Put(_i._streaks, front + r * 0.08f * k, (r - dir * 0.2f) * Random.Range(2.4f, 4.4f) * k, Random.Range(0.016f, 0.028f) * k,
                    Random.Range(0.1f, 0.18f), i % 3 == 0 ? new Color(1f, 0.98f, 0.9f) : new Color(1f, 0.82f, 0.32f));
            }

            n = Mathf.RoundToInt(8 + 14 * power);
            for (int i = 0; i < n; i++)
            {
                Vector3 r = Around(u, v, Random.value * Mathf.PI * 2f);
                Vector3 to = (r * Random.Range(0.4f, 1.1f) - dir * Random.Range(0.2f, 0.9f) + Vector3.up * 0.45f).normalized;
                float s = Random.Range(0.022f, 0.05f);
                Put(_i._paper, front + r * Random.Range(0f, 0.07f), to * Random.Range(1.3f, 3.6f) * k, new Vector3(s, s * Random.Range(0.8f, 1.9f), s),
                    Random.Range(1.1f, 1.9f), Pick(Paper));
            }

            n = power >= 0.9f ? 4 : 2;
            for (int i = 0; i < n; i++)
                Put(_i._puff, front, (Around(u, v, Random.value * Mathf.PI * 2f) - dir * 0.3f) * Random.Range(0.3f, 0.7f), Random.Range(0.11f, 0.18f) * k,
                    Random.Range(0.3f, 0.5f), Cream);
        }

        /// <summary>Отрыв бахромы: крупные полосы бумаги медленно слетают вниз.</summary>
        public static void TearOff(Vector3 pos, Vector3 dir, int count)
        {
            if (!_i) return;
            if (!_i._art.Ok) { Scraps(pos, -dir, count); return; }
            dir = Axes(dir, out var u, out var v);
            for (int i = 0; i < count; i++)
            {
                Vector3 r = Around(u, v, Random.value * Mathf.PI * 2f);
                float s = Random.Range(0.1f, 0.19f);
                Put(_i._strips, pos - dir * 0.05f + r * Random.Range(0.02f, 0.14f), (r * 0.8f - dir * Random.Range(0.3f, 0.7f) + Vector3.up * 0.5f) * Random.Range(1f, 2.1f),
                    new Vector3(s * Random.Range(0.35f, 0.5f), s, s), Random.Range(1.6f, 2.4f), Pick(Paper));
            }
        }

        /// <summary>Пиньята лопнула: звезда, кольцо, фонтан конфетти, серпантин, искры и пастельное облако. scale: 1 — обычная лама, 1.9 — большая.</summary>
        public static void Burst(Vector3 pos, Vector3 dir, float scale)
        {
            if (!_i) return;
            if (!_i._art.Ok) { Scraps(pos, Vector3.up, 40); Confetti(pos, 40); return; }
            scale = Mathf.Clamp(scale, 0.5f, 2.5f);
            dir = Axes(dir, out _, out _);
            float big = Mathf.InverseLerp(1f, 1.9f, scale), spread = 0.24f * scale, force = Mathf.Sqrt(scale);
            Vector3 front = pos - dir * 0.15f * scale;

            Put(_i._flash, front, Vector3.zero, Mathf.Min(0.85f * scale, 1.3f), 0.09f, new Color(1f, 0.74f, 0.42f, 0.55f));
            Put(_i._starBat, front, Vector3.zero, Mathf.Min(0.8f * scale, 1.35f), 0.24f, Color.white);
            Put(_i._ring, front, Vector3.zero, 1.5f * scale, 0.38f, new Color(1f, 0.93f, 0.78f, 0.8f));
            Put(_i._ring, front, Vector3.zero, 1.05f * scale, 0.5f, new Color(1f, 0.62f, 0.82f, 0.55f));

            int n = Mathf.RoundToInt(Mathf.Lerp(68, 90, big));
            for (int i = 0; i < n; i++)
            {
                float s = Random.Range(0.026f, 0.052f) * Mathf.Lerp(1f, 1.3f, big);
                Put(_i._confetti, pos + Random.insideUnitSphere * spread, Fountain(dir, 0.9f, 2f) * Random.Range(1.6f, 3.4f) * force,
                    new Vector3(s, s * Random.Range(0.8f, 2f), s), Random.Range(2f, 3.5f), Paper[Random.Range(0, 6)]);
            }
            n = Mathf.RoundToInt(Mathf.Lerp(11, 16, big));
            for (int i = 0; i < n; i++)
            {
                float s = Random.Range(0.2f, 0.36f) * Mathf.Lerp(1f, 1.35f, big);
                Put(_i._ribbons, pos + Random.insideUnitSphere * spread, Fountain(dir, 0.8f, 1.8f) * Random.Range(1.8f, 3.2f) * force,
                    new Vector3(s * 0.8f, s, s * 0.8f), Random.Range(2f, 3.2f), Paper[Random.Range(0, 6)]);
            }
            n = Mathf.RoundToInt(Mathf.Lerp(18, 30, big));
            for (int i = 0; i < n; i++)
                Put(_i._twinkle, pos + Random.insideUnitSphere * spread * 1.6f, (Random.insideUnitSphere + Vector3.up * 0.5f) * Random.Range(0.8f, 2.4f) * force,
                    Random.Range(0.05f, 0.12f), Random.Range(0.7f, 1.5f), i % 2 == 0 ? new Color(1f, 0.86f, 0.45f) : new Color(1f, 0.72f, 0.9f));
            n = Mathf.RoundToInt(Mathf.Lerp(8, 12, big));
            for (int i = 0; i < n; i++)
            {
                Vector3 to = Random.onUnitSphere;
                Put(_i._puff, pos + to * spread * 0.6f, to * Random.Range(0.6f, 1.3f) * force, Random.Range(0.28f, 0.45f) * scale, Random.Range(0.5f, 0.9f), Pick(Pastel));
            }
        }

        // ---------------- выпуск ----------------

        static void Put(ParticleSystem ps, Vector3 pos, Vector3 vel, float size, float life, Color32 color) => Put(ps, pos, vel, Vector3.one * size, life, color);

        static void Put(ParticleSystem ps, Vector3 pos, Vector3 vel, Vector3 size, float life, Color32 color)
        {
            if (ps == null) return;
            var p = new ParticleSystem.EmitParams { position = pos, velocity = vel, startLifetime = life, startColor = color };
            if (ps.main.startSize3D) p.startSize3D = size;
            else p.startSize = size.x;
            ps.Emit(p, 1);
        }

        static Color32 Pick(Color32[] from) => from[Random.Range(0, from.Length)];
        static Vector3 Around(Vector3 u, Vector3 v, float angle) => u * Mathf.Cos(angle) + v * Mathf.Sin(angle);

        /// <summary>Вверх и в стороны, с небольшим сносом по ходу удара.</summary>
        static Vector3 Fountain(Vector3 dir, float upMin, float upMax)
        {
            Vector2 c = Random.insideUnitCircle * 1.3f;
            return new Vector3(c.x, Random.Range(upMin, upMax), c.y) + dir * 0.3f;
        }

        /// <summary>Нормирует направление и даёт две оси поперёк него.</summary>
        static Vector3 Axes(Vector3 dir, out Vector3 u, out Vector3 v)
        {
            dir = dir.sqrMagnitude > 1e-6f ? dir.normalized : Vector3.forward;
            u = Vector3.Cross(dir, Mathf.Abs(dir.y) > 0.95f ? Vector3.right : Vector3.up).normalized;
            v = Vector3.Cross(u, dir);
            return dir;
        }

        // ---------------- сборка систем ----------------

        void Build()
        {
            var pop = Curve(0f, 0.25f, 0.25f, 1.12f, 0.45f, 1f, 1f, 0f);
            var paper = Curve(0f, 0.2f, 0.06f, 1f, 0.8f, 1f, 1f, 0f);
            var grow = new AnimationCurve(new Keyframe(0f, 0.2f, 0f, 2.6f), new Keyframe(1f, 1f, 0f, 0f));
            var blink = Curve(0f, 0.3f, 0.12f, 1f, 0.28f, 0.25f, 0.42f, 0.95f, 0.58f, 0.2f, 0.74f, 0.75f, 0.87f, 0.15f, 0.94f, 0.45f, 1f, 0f);

            _flash = Make("Flash", _art.flash, 8, 0f, true, Curve(0f, 0.8f, 0.3f, 1f, 1f, 0.7f), 0.2f);
            _starFist = Make("StarFist", _art.starFist, 8, 0f, true, pop, 1f);
            _starBat = Make("StarBat", _art.starBat, 8, 0f, true, pop, 1f);
            _ring = Make("Ring", _art.ring, 10, 0f, true, grow, 0.25f);
            _streaks = Make("Streaks", _art.streak, 80, 0f, true, Curve(0f, 1f, 0.4f, 1f, 1f, 0f), 1f);
            Air(_streaks, 0.4f, 0.22f, 0f, 1f);
            var main = _streaks.main;
            main.startRotation = 0f;
            var r = _streaks.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.lengthScale = 2f;
            r.velocityScale = 0.04f;
            r.cameraVelocityScale = 0f;

            _puff = Make("Puff", _art.puff, 64, -0.02f, false, grow, 0.15f);
            Air(_puff, 0.1f, 0.12f, 0f, 1f);
            _candy = Make("CandyBits", _art.candy, 60, 1f, false, paper, 1f);
            _blood = Make("Blood", _art.drop, 32, 1f, false, Curve(0f, 0.8f, 0.2f, 1f, 1f, 0.7f), 0.88f);
            var bloodRenderer = _blood.GetComponent<ParticleSystemRenderer>();
            bloodRenderer.renderMode = ParticleSystemRenderMode.Stretch;
            bloodRenderer.lengthScale = 1.55f;
            bloodRenderer.velocityScale = .055f;
            _twinkle = Make("Twinkle", _art.twinkle, 90, 0.06f, false, blink, 0.8f);
            Air(_twinkle, 0.2f, 0.12f, 0.15f, 0.8f);

            _paper = Make("Paper", _art.paper, 320, 0.2f, false, paper, 1f);
            Air(_paper, 0.45f, 0.15f, 0.4f, 1.1f);
            Tumble(_paper, _art.paperMesh, 9f);
            _strips = Make("Strips", _art.fringe, 64, 0.12f, false, paper, 1f);
            Air(_strips, 0.35f, 0.15f, 0.5f, 0.8f);
            Tumble(_strips, _art.fringeMesh, 4f);
            _confetti = Make("BurstConfetti", _art.paper, 280, 0.13f, false, paper, 1f);
            Air(_confetti, 0.45f, 0.09f, 0.45f, 0.8f);
            Tumble(_confetti, _art.paperMesh, 8f);
            _ribbons = Make("Ribbons", _art.ribbon, 48, 0.13f, false, paper, 1f);
            Air(_ribbons, 0.45f, 0.09f, 0.35f, 0.6f);
            Tumble(_ribbons, _art.ribbonMesh, 3f);
            // Серпантин вылетает сжатой пружиной и раскручивается в полёте.
            var size = _ribbons.sizeOverLifetime;
            size.separateAxes = true;
            size.x = new ParticleSystem.MinMaxCurve(1f, paper);
            size.y = new ParticleSystem.MinMaxCurve(1f, Curve(0f, 0.1f, 0.3f, 1.15f, 0.5f, 0.95f, 0.85f, 1.05f, 1f, 0f));
            size.z = new ParticleSystem.MinMaxCurve(1f, paper);
        }

        /// <summary>Пустая система: сама ничего не выпускает. unscaled — не замирает во время HitStop. fadeFrom — доля жизни, с которой гаснет.</summary>
        ParticleSystem Make(string name, Material mat, int max, float gravity, bool unscaled, AnimationCurve size, float fadeFrom)
        {
            var go = new GameObject("Fx " + name) { layer = gameObject.layer };
            go.SetActive(false); // настройка до первого Play
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.useUnscaledTime = unscaled;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Shape;
            main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
            main.maxParticles = max;
            main.startSpeed = 0f;
            main.gravityModifier = gravity;
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            var em = ps.emission;
            em.enabled = false;
            var sh = ps.shape;
            sh.enabled = false;
            var s = ps.sizeOverLifetime;
            s.enabled = true;
            s.size = new ParticleSystem.MinMaxCurve(1f, size);
            if (fadeFrom < 1f)
            {
                var col = ps.colorOverLifetime;
                col.enabled = true;
                var g = new Gradient();
                g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                    new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, fadeFrom), new GradientAlphaKey(0f, 1f) });
                col.color = g;
            }
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.maxParticleSize = 3f;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            go.SetActive(true);
            return ps;
        }

        /// <summary>Воздух: скорость быстро падает до limit, дальше частицу носит шум.</summary>
        static void Air(ParticleSystem ps, float limit, float dampen, float noise, float frequency)
        {
            var lim = ps.limitVelocityOverLifetime;
            lim.enabled = true;
            lim.limit = limit;
            lim.dampen = dampen;
            lim.drag = 0f;
            if (noise <= 0f) return;
            var n = ps.noise;
            n.enabled = true;
            n.strength = noise;
            n.frequency = frequency;
            n.scrollSpeed = 0.4f;
            n.quality = ParticleSystemNoiseQuality.Medium;
        }

        /// <summary>Бумага из сетки: кувыркается по трём осям.</summary>
        static void Tumble(ParticleSystem ps, Mesh mesh, float spin)
        {
            var main = ps.main;
            main.startSize3D = true;
            main.startRotation3D = true;
            var any = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startRotationX = any;
            main.startRotationY = any;
            main.startRotationZ = any;
            var rot = ps.rotationOverLifetime;
            rot.enabled = true;
            rot.separateAxes = true;
            var turn = new ParticleSystem.MinMaxCurve(-spin, spin);
            rot.x = turn;
            rot.y = turn;
            rot.z = turn;
            var r = ps.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Mesh;
            r.mesh = mesh;
            r.alignment = ParticleSystemRenderSpace.World;
            r.enableGPUInstancing = false; // шейдер без инстансинга
        }

        /// <summary>Кривая из пар «время, значение».</summary>
        static AnimationCurve Curve(params float[] tv)
        {
            var c = new AnimationCurve();
            for (int i = 0; i < tv.Length; i += 2) c.AddKey(new Keyframe(tv[i], tv[i + 1]));
            return c;
        }
    }
}
