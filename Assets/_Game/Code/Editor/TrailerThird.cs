using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace HBA.EditorTools
{
    /// <summary>Третий трейлер. Игрок двигается как живой: взгляд бросками с торможением, шаг с разгоном и остановкой,
    /// конфеты выбирает по дороге. Порядок сцен — ArtSource/trailer/third.json, удары стоят на половинных секундах.</summary>
    public partial class TrailerDirector
    {
        // ---------------- живой взгляд ----------------

        System.Func<Vector3> _eye;
        Vector2 _eyeOff, _eyeOut, _eyeVel;
        float _eyeT, _eyeDur = 0.4f, _eyeClock;
        bool _eyeSet;

        Vector2 AnglesTo(Vector3 at)
        {
            // Голову берём без тряски и покачивания, иначе взгляд дрожит вслед за ними.
            Vector3 d = at - (p.transform.position + Vector3.up * p.HeadHeight);
            float flat = new Vector2(d.x, d.z).magnitude;
            return new Vector2(Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, Mathf.Clamp(-Mathf.Atan2(d.y, flat) * Mathf.Rad2Deg, -70f, 46f));
        }

        /// <summary>Бросок взгляда на точку: чем дальше поворот, тем он дольше, но всегда быстрый старт и мягкая остановка.</summary>
        void Look(System.Func<Vector3> at, float dur = 0f)
        {
            Vector2 now = _eyeSet ? _eyeOut : new Vector2(p.Yaw, p.Pitch), to = AnglesTo(at());
            _eye = at;
            _eyeOff = new Vector2(Mathf.DeltaAngle(to.x, now.x), now.y - to.y);
            _eyeDur = dur > 0f ? dur : Mathf.Clamp(0.32f + _eyeOff.magnitude * 0.0068f, 0.34f, 1.15f);
            _eyeT = 0f;
            if (!_eyeSet) { _eyeOut = now; _eyeVel = Vector2.zero; _eyeSet = true; }
        }
        void Look(Vector3 at, float dur = 0f) => Look(() => at, dur);

        static float MinJerk(float x) { x = Mathf.Clamp01(x); return x * x * x * (x * (6f * x - 15f) + 10f); }

        /// <summary>Каждый кадр: довести взгляд. По вертикали рука чуть отстаёт, в покое еле заметно плывёт.</summary>
        void Eyes()
        {
            if (_eye == null) return;
            _eyeT += Dt;
            _eyeClock += Dt;
            Vector2 to = AnglesTo(_eye());
            // Старт резче, чем финиш: рука бросает мышь и доводит.
            float u = Mathf.Pow(Mathf.Clamp01(_eyeT / _eyeDur), 0.82f), v = Mathf.Pow(Mathf.Clamp01(_eyeT / (_eyeDur * 1.18f)), 0.82f);
            Vector2 want = new(to.x + _eyeOff.x * (1f - MinJerk(u)), to.y + _eyeOff.y * (1f - MinJerk(v)));
            want.x += (Mathf.PerlinNoise(_eyeClock * 0.55f, 3.1f) - 0.5f) * 1.5f;
            want.y += (Mathf.PerlinNoise(7.7f, _eyeClock * 0.5f) - 0.5f) * 1.0f;
            _eyeOut.x = Mathf.SmoothDampAngle(_eyeOut.x, want.x, ref _eyeVel.x, 0.055f, 9999f, Dt);
            _eyeOut.y = Mathf.SmoothDamp(_eyeOut.y, want.y, ref _eyeVel.y, 0.065f, 9999f, Dt);
            p.SetLook(_eyeOut.x, _eyeOut.y);
        }

        // ---------------- живой шаг ----------------

        Vector3 _go, _vel;
        float _goSpeed, _goAccel = 4.5f;

        void Go(Vector3 to, float speed, float accel = 4.5f) { _go = to; _goSpeed = speed; _goAccel = accel; }
        void Stop() { _go = p.transform.position; }

        /// <summary>Каждый кадр: ноги. Скорость набирается и гасится, к точке подходит с торможением.</summary>
        void Legs()
        {
            p.Frozen = false;
            Vector3 d = Vector3.ProjectOnPlane(_go - p.transform.position, Vector3.up);
            float m = d.magnitude, brake = Mathf.Sqrt(2f * _goAccel * 0.6f * Mathf.Max(0f, m - 0.05f));
            Vector3 want = m > 0.06f ? d / m * Mathf.Min(_goSpeed, brake) : Vector3.zero;
            _vel = Vector3.MoveTowards(_vel, want, _goAccel * Dt);
            Vector3 l = p.transform.InverseTransformDirection(_vel) / Mathf.Max(0.1f, g.balance.walkSpeed * p.SpeedMul);
            p.BotMove = new Vector2(l.x, l.z);
        }

        void Place(float x, float z, Vector3 look)
        {
            Stand(x, z, look);
            _eyeSet = false;
            _vel = Vector3.zero;
            _go = V(x, 0, z);
            Look(look, 0.01f);
            Eyes();
        }

        void Live() { Eyes(); Legs(); }

        /// <summary>Сцена с живым игроком: сначала указания, потом глаза и ноги.</summary>
        IEnumerator Play(float seconds, System.Action<float> act) => Roll(seconds, t => { act(t); if (!_flying) Live(); });

        // ---------------- сбор конфет ----------------

        Candy _want, _skip;
        float _wantAge;

        /// <summary>Собирать, что ближе и впереди. Смотрит на конфету, но идёт дугой и не останавливается у каждой.</summary>
        void Gather(float speed, float accel = 6f, System.Func<Vector3> idle = null, float hold = 0.3f)
        {
            _wantAge += Dt;
            if (_want && (!_want.gameObject.activeSelf || !_want.CanInteract || _wantAge > 1.7f)) { if (_wantAge > 1.7f) _skip = _want; _want = null; }
            Vector3 me = p.transform.position;
            if (!_want && _wantAge >= hold)
            {
                float best = float.MaxValue;
                foreach (var c in g.candy.Live)
                {
                    if (!c || !c.CanInteract || c.transform.position.y > 0.6f) continue;
                    Vector3 d = Vector3.ProjectOnPlane(c.transform.position - me, Vector3.up);
                    if (c == _skip || d.magnitude < 0.4f || InWay(me, c.transform.position)) continue;
                    if (_lawn.width > 0f && !_lawn.Contains(new Vector2(c.transform.position.x, c.transform.position.z))) continue;
                    // Орган игрок замечает раньше остальных.
                    float score = d.magnitude + Vector3.Angle(p.transform.forward, d) * 0.022f - (c == _organ ? 4f : 0f);
                    if (score < best) { best = score; _want = c; }
                }
                if (_want)
                {
                    _wantAge = 0f;
                    var c = _want;
                    Vector3 last = c.transform.position;
                    Look(() => { if (c && c.gameObject.activeSelf && c.CanInteract) last = c.transform.position; return last + Vector3.up * 0.1f + (c == _organ ? Vector3.zero : p.transform.forward * 0.35f); });
                }
                else if (idle != null && _toss.Count == 0) { _wantAge = -99f; Look(idle); Stop(); }
            }
            if (_want) Go(_want.transform.position, speed, accel);
        }
        void GatherReset() { _toss.Clear(); _skip = null; _want = null; _wantAge = 9f; _lawn = default; }
        /// <summary>Где собирать: x, z, ширина, глубина. Пусто — везде.</summary>
        Rect _lawn;

        class Toss { public Candy c; public Rigidbody rb; public Vector3 a, b, axis; public Quaternion rest; public float t, T; }
        readonly List<Toss> _toss = new();

        /// <summary>Раздать вылетевшим конфетам точки на траве впереди игрока. Летят дугой, отскакивают и ложатся:
        /// полёт считается здесь, чтобы россыпь не зависела от частоты кадров. organAt — какая по счёту станет органом.</summary>
        void Aim(Vector2[] spots, int organAt = -1, int kind = 0)
        {
            _toss.Clear();
            int i = 0;
            foreach (var c in new List<Candy>(g.candy.Live))
            {
                if (!c || i >= spots.Length) break;
                if (c.IsGold || !c.TryGetComponent<Rigidbody>(out var rb)) continue;
                bool organ = i == organAt;
                float j = organ ? 0f : 0.1f;
                rb.isKinematic = true;
                _toss.Add(new Toss
                {
                    c = c, rb = rb, a = c.transform.position,
                    b = V(spots[i].x + Random.Range(-j, j), organ ? 0.15f : 0.1f, spots[i].y + Random.Range(-j, j)),
                    axis = Random.onUnitSphere, rest = Quaternion.Euler(Random.Range(-12f, 12f), Random.value * 360f, Random.Range(-12f, 12f)),
                    T = Random.Range(0.42f, 0.72f),
                });
                if (organ) MakeOrgan(c, kind);
                i++;
            }
            if (i < spots.Length) Debug.LogWarning($"[TRAILER] конфет {i} из {spots.Length}");
        }

        /// <summary>Каждый кадр: вести конфеты по дугам.</summary>
        void Settle()
        {
            for (int i = _toss.Count - 1; i >= 0; i--)
            {
                var o = _toss[i];
                if (!o.c || !o.c.gameObject.activeSelf || (bool)Get(o.c, "_flying")) { _toss.RemoveAt(i); continue; }
                o.t += Time.deltaTime;
                const float hop = 0.26f;
                Vector3 land = Vector3.Lerp(o.a, o.b, 0.84f), pos;
                land.y = o.b.y;
                float up = 0.5f * 9.81f * o.T * o.T, spin = 620f * (1f - Mathf.Clamp01(o.t / (o.T + hop)));
                if (o.t < o.T)
                {
                    float u = o.t / o.T;
                    pos = Vector3.Lerp(o.a, land, u) + Vector3.up * (up * u * (1f - u));
                }
                else
                {
                    float u = Mathf.Clamp01((o.t - o.T) / hop);
                    pos = Vector3.Lerp(land, o.b, 1f - (1f - u) * (1f - u)) + Vector3.up * (0.34f * u * (1f - u));
                }
                var tr = o.c.transform;
                tr.position = pos;
                tr.Rotate(o.axis, spin * Time.deltaTime, Space.World);
                float s = Mathf.Clamp01((o.t - o.T) / hop);
                if (s > 0f) tr.rotation = Quaternion.Slerp(tr.rotation, o.rest, s * s);
                if (o.t >= o.T + hop) { tr.SetPositionAndRotation(o.b, o.rest); _toss.RemoveAt(i); }
            }
        }

        /// <summary>По прямой к точке мешает мама, дерево или торт.</summary>
        bool InWay(Vector3 me, Vector3 to)
        {
            foreach (var o in new[] { g.mom.transform.position, V(1.75f, 0, 3.1f), g.cake.transform.position })
            {
                Vector2 a = new(me.x, me.z), b = new(to.x, to.z), q = new(o.x, o.z), ab = b - a;
                float s = Mathf.Clamp01(Vector2.Dot(q - a, ab) / Mathf.Max(1e-4f, ab.sqrMagnitude));
                if (Vector2.Distance(q, a + ab * s) < 0.75f) return true;
            }
            return false;
        }

        /// <summary>Конфеты ложатся ближе: погасить разлёт в стороны.</summary>
        void Calm(float k)
        {
            foreach (var c in g.candy.Live)
                if (c && c.TryGetComponent<Rigidbody>(out var rb) && !rb.isKinematic) { var v = rb.linearVelocity; rb.linearVelocity = V(v.x * k, v.y, v.z * k); }
        }

        /// <summary>Мама стоит в стороне: игрок бегает за конфетами и не должен проходить сквозь неё.</summary>
        void MomAside()
        {
            Vector3 at = V(-2.6f, 0, 4.6f);
            g.mom.transform.SetPositionAndRotation(at, Quaternion.LookRotation(V(0.3f, 0, 0.6f) - at));
        }

        // ---------------- органы вместо конфет ----------------

        Candy _organ;
        float _organBeat;

        void MakeOrgan(Candy c, int kind)
        {
            _organ = c;
            CandyVisual.SetOrgan((MeshFilter)Get(c, "_visualMesh"), (MeshRenderer)Get(c, "_visualRenderer"), kind);
        }

        /// <summary>Орган чуть бьётся: два толчка и пауза.</summary>
        void BeatOrgan(float t, float period = 0.62f, float size = 2.2f)
        {
            if (!_organ || !_organ.gameObject.activeSelf || !(Get(_organ, "_visualMesh") is MeshFilter f)) return;
            float u = Mathf.Repeat(t, period);
            float k = Mathf.Exp(-u * 14f) * Mathf.Sin(Mathf.Min(1f, u * 16f) * Mathf.PI * 0.5f) + (u > 0.17f ? 0.7f * Mathf.Exp(-(u - 0.17f) * 14f) : 0f);
            f.transform.localScale = Vector3.one * size * (1f + 0.3f * k);
        }

        // ---------------- веки ----------------

        RawImage _lids;
        Texture2D _lidTex;
        /// <summary>Веки: 0 — открыты, 1 — закрыты. Край изогнутый и мягкий.</summary>
        void Lids(float k)
        {
            const int w = 96, h = 54;
            if (!_lids)
            {
                _lidTex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
                _lids = new GameObject("Lids", typeof(RectTransform)).AddComponent<RawImage>();
                _lids.transform.SetParent(((Canvas)Get(g.Hud, "_canvas")).transform, false);
                var r = _lids.rectTransform;
                r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero;
                _lids.texture = _lidTex;
                _lids.raycastTarget = false;
            }
            _lids.transform.SetAsLastSibling();
            _lids.enabled = k > 0.001f;
            if (k <= 0.001f) return;
            var px = new Color[w * h];
            float open = 1.75f * (1f - k);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float u = (x + 0.5f) / w * 2f - 1f, v = (y + 0.5f) / h * 2f - 1f;
                    float edge = open * (1f - 0.42f * u * u) - 0.12f;
                    px[y * w + x] = new Color(0, 0, 0, k >= 0.999f ? 1f : Mathf.SmoothStep(0f, 1f, (Mathf.Abs(v) - edge) / 0.26f));
                }
            _lidTex.SetPixels(px);
            _lidTex.Apply();
        }

        // ---------------- сцены ----------------

        /// <summary>4,5 с. Глазами пиньяты: висит под небом, верёвка рвётся, падение, два отскока, лежит на боку и видит маму.</summary>
        IEnumerator Shot41()
        {
            yield return NewDay();
            g.fists.Show(false);
            Pin(0).gameObject.SetActive(false);
            Pin(0).rope.enabled = false;
            g.mom.Waving = true;
            g.mom.transform.SetPositionAndRotation(V(-1.15f, 0, 1.35f), Quaternion.LookRotation(V(0.7f, 0, 2.6f)));
            // Своя морда внизу кадра: сразу понятно, чьи это глаза.
            var head = Instantiate(Pin(0).whole);
            head.SetActive(true);
            foreach (var c in head.GetComponentsInChildren<Collider>(true)) c.enabled = false;
            foreach (var r in head.GetComponentsInChildren<Renderer>(true)) r.SetPropertyBlock(null);
            head.transform.localScale = Pin(0).whole.transform.lossyScale;

            const float fall = 1.25f, ground = 0.27f, y0 = 3.55f, grav = 9.81f;
            float y = y0, vy = 0f, z = 4.75f, vz = 0f, x = -0.1f, vx = 0f;
            float pitch = 4f, vp = 0f, roll = 0f, vr = 0f, yaw = 180f, vyaw = 0f;
            int hits = 0;
            void Step(float t)
            {
                const int sub = 8;
                float h = Dt / sub;
                for (int i = 0; i < sub; i++)
                {
                    float at = t + i * h;
                    if (at < fall)
                    {
                        // Маятник на верёвке.
                        x = -0.1f + 0.10f * Mathf.Sin(at * 2.1f);
                        z = 4.75f + 0.05f * Mathf.Sin(at * 1.7f + 1f);
                        roll = 3.2f * Mathf.Sin(at * 2.1f + 0.4f);
                        pitch = 5f + 1.5f * Mathf.Sin(at * 1.7f);
                        yaw = 180f + 4f * Mathf.Sin(at * 0.9f);
                        vr = 4f; vp = 14f; vz = -0.35f; vx = 0.05f; vyaw = 3f;
                        continue;
                    }
                    if (y > ground + 1e-3f || vy > 0f)
                    {
                        vy -= grav * h;
                        if (hits == 0) { vp += 26f * h; vr += 16f * h; }
                    }
                    y += vy * h; z += vz * h; x += vx * h;
                    pitch += vp * h; roll += vr * h; yaw += vyaw * h;
                    if (y < ground && vy < 0f)
                    {
                        y = ground;
                        float v = -vy;
                        hits++;
                        bool live = v > 0.7f;
                        vy = live ? v * (hits == 1 ? 0.40f : 0.34f) : 0f;
                        if (hits == 1)
                        {
                            vz = -0.75f; vx = 0.12f; vp = -120f; vr = 105f; vyaw = -14f;
                            Sfx.Play2D(g.sfx.breakBoom, 0.75f, 0.85f);
                            Sfx.Play2D(g.sfx.candySpill, 0.6f, 1f);
                            Vector3 at0 = V(x, 0.3f, z - 0.75f);
                            g.candy.Burst(at0, 11, 11, 2.3f, V(0, 0, -1.5f));
                            Fx.Scraps(at0, Vector3.up, 10);
                        }
                        else if (live)
                        {
                            vz *= 0.5f; vr = Mathf.Max(vr * 0.5f, 45f); vp = 22f;
                            Sfx.Play2D(g.sfx.breakBoom, 0.3f, 1.15f);
                        }
                    }
                    if (hits >= 2)
                    {
                        // Перекатился на бок и покачивается, пока не ляжет.
                        const float w = 7.5f, zeta = 0.26f;
                        vr += (-w * w * (roll - 68f) - 2f * zeta * w * vr) * h;
                        vp += (-w * w * (pitch + 5f) - 2f * zeta * w * vp) * h;
                        vz *= Mathf.Exp(-3.2f * h); vx *= Mathf.Exp(-3.2f * h); vyaw *= Mathf.Exp(-3f * h);
                    }
                    else if (hits == 1)
                    {
                        vp += -30f * (pitch + 5f) * h; vp *= Mathf.Exp(-2.6f * h);
                    }
                }
            }
            void Put3(float t)
            {
                Step(t);
                var q = Quaternion.Euler(pitch, yaw, roll);
                _flyPos = V(x, y, z);
                _flyLook = _flyPos + q * Vector3.forward;
                _flyRoll = roll;
                _flying = true;
                p.Frozen = true;
                p.SetPose(V(x, 0, z), p.Yaw, 0);
                // Модель смотрит вдоль −X. Камера чуть позади макушки: внизу кадра видны своя голова и морда.
                Quaternion hq = q * Quaternion.Euler(0, 90f, 0);
                head.transform.rotation = hq;
                Vector3 eye = Vector3.Scale(V(-0.10f, 0.035f, 0f), head.transform.localScale);
                head.transform.position = _flyPos - hq * eye;
                Lids(t < 0.5f ? 1f - Mathf.SmoothStep(0f, 1f, t / 0.5f) : Mathf.SmoothStep(0f, 1f, (t - 4.0f) / 0.38f));
            }
            Put3(0f);
            yield return Wait(0.6f);
            y = y0; vy = 0;
            yield return Roll(4.5f, Put3);
            Destroy(head);
            g.candy.Clear();
        }

        /// <summary>12,5 с одним дублем: очнулся, взял биту, мама, три удара, сбор конфет — одна из них бьётся.</summary>
        IEnumerator Shot42()
        {
            yield return NewDay(() => { Lvl(WishKind.Speed, 2); g.balance.candyPerPinata = 15; g.balance.candyVariance = 0; });
            g.mom.Waving = true;
            g.fists.Show(false);
            g.balance.pickupRadius = 0.85f;
            var bat = LeanBat(V(1.16f, 0.02f, 2.5f), V(1.62f, 0.95f, 2.8f));
            MomAside();
            Vector3 b = V(1.4f, 0.55f, 2.66f), mom = V(-2.6f, 1.45f, 4.6f);
            var pin = Pin(0);
            Vector3 llama = V(0.45f, 1.45f, 3f);
            Place(0.15f, -0.9f, V(0.15f, 0.25f, 0.9f));
            Lids(1f);
            yield return Wait(1.6f);
            _subs = true;
            int k = 0;
            Vector3 b0 = bat.position;
            Quaternion r0 = bat.rotation;
            bool gather = false;
            GatherReset();
            _lawn = new Rect(-2.1f, 1.2f, 3.6f, 3.3f);
            yield return Play(11.3f, t =>
            {
                // моргнул и открыл глаза
                Lids(t < 0.55f ? Mathf.Lerp(1f, 0.45f, Mathf.SmoothStep(0, 1, t / 0.55f)) : t < 0.8f ? Mathf.Lerp(0.45f, 0.9f, Mathf.SmoothStep(0, 1, (t - 0.55f) / 0.25f)) : Mathf.Lerp(0.9f, 0f, Mathf.SmoothStep(0, 1, (t - 0.8f) / 0.5f)));
                if (At(t, 0.75f)) Look(llama, 0.75f);
                if (At(t, 1.75f)) Look(b);
                if (At(t, 1.95f)) Go(V(0.92f, 0, 1.78f), 2.0f, 3.2f);
                if (t >= 3.75f && t < 4.0f && bat.gameObject.activeSelf)
                {
                    // Бита сама идёт в руку, а не исчезает на месте.
                    float u = Mathf.SmoothStep(0f, 1f, (t - 3.75f) / 0.22f);
                    var c = p.cam.transform;
                    bat.position = Vector3.Lerp(b0, c.position + c.right * 0.42f - c.up * 0.75f + c.forward * 0.35f, u);
                    bat.rotation = Quaternion.Slerp(r0, c.rotation * Quaternion.Euler(-30f, 0, -15f), u);
                }
                if (At(t, 3.97f)) { bat.gameObject.SetActive(false); Lvl(WishKind.Bat, 1); g.fists.Show(true); }
                if (At(t, 4.15f)) { Look(mom); g.mom.Say("С днём рождения!", 1.8f); }
                if (At(t, 5.35f)) Look(llama);
                if (At(t, 5.5f)) Go(V(0.52f, 0, 1.52f), 1.3f, 3f);
                float[] beat = { 6.5f, 7.0f, 7.5f };
                for (int i = 0; i < beat.Length; i++) if (Hit(t, beat[i], BatLead)) Plan(pin, ++k, beat.Length);
                if (At(t, 7.68f)) { Random.InitState(5); Aim(new Vector2[] { new(0.1f, 2.6f), new(0.18f, 3.4f), new(0.65f, 3.8f), new(0.1f, 4.1f), new(-0.35f, 3.75f), new(-0.7f, 4.0f), new(-0.8f, 3.4f), new(-1.2f, 3.7f), new(-1.3f, 3.1f), new(-1.65f, 2.9f), new(-1.4f, 2.5f), new(-1.8f, 2.3f), new(-1.5f, 1.9f), new(-1.95f, 1.7f), new(0.55f, 2.6f) }, 1, 0); }
                if (t > 7.7f) Settle();
                if (t >= 8.1f) gather = true;
                BeatOrgan(t, 0.62f, 2.7f);
                // Новую ламу уже спускают: поднял глаза и пошёл к ней.
                if (At(t, 10.3f)) { gather = false; Look(llama); Go(V(0.3f, 0, 1.7f), 2.2f, 5f); }
                if (gather) Gather(_want && _want == _organ ? 1.2f : 2.5f, 5.5f, () => llama, 0.2f);
            });
            Destroy(bat.gameObject);
            _organ = null;
        }

        /// <summary>Одну из лежащих конфет, ближнюю к точке, подменить органом.</summary>
        void MarkOrgan(int kind, Vector3 near)
        {
            Candy best = null;
            float bd = float.MaxValue;
            foreach (var c in g.candy.Live)
            {
                if (!c || c.IsGold) continue;
                float d = Vector3.ProjectOnPlane(c.transform.position - near, Vector3.up).magnitude;
                if (d < bd) { bd = d; best = c; }
            }
            if (best) MakeOrgan(best, kind); else Debug.LogWarning("[TRAILER] нет конфеты под орган");
        }

        /// <summary>Удар-удар-сбор с другой стороны дерева.</summary>
        IEnumerator Again(float x, float z, float[] beat, float len, int candy, int organ, float speed, Vector2[] spots)
        {
            yield return NewDay(() => { BatSetup(2, 3); Progress.D.candy = candy; g.balance.candyPerPinata = 15; g.balance.candyVariance = 0; });
            g.balance.pickupRadius = 0.8f;
            MomAside();
            var pin = Pin(0);
            Place(x, z, V(0.5f, 1.35f, 3f));
            yield return Wait(0.8f);
            g.HudHidden = false;
            int k = 0;
            float last = beat[^1];
            GatherReset();
            yield return Play(len, t =>
            {
                for (int i = 0; i < beat.Length; i++) if (Hit(t, beat[i], BatLead)) Plan(pin, ++k, beat.Length);
                if (At(t, last + 0.15f)) { Random.InitState(5); Aim(spots, organ >= 0 ? 1 : -1, organ); }
                if (t > last + 0.16f) Settle();
                BeatOrgan(t, 0.5f);
                if (t > last + 0.45f) Gather(speed, 8f, null, 0.22f);
            });
            _organ = null;
        }

        IEnumerator Shot43() => Again(-0.95f, 2.35f, new[] { 0.5f, 1.0f }, 3.5f, 31, -1, 2.9f, new Vector2[] { new(-0.15f, 2.75f), new(0.0f, 2.35f), new(0.35f, 2.6f), new(0.35f, 2.1f), new(0.75f, 2.05f), new(0.45f, 1.65f), new(0.9f, 1.5f), new(0.5f, 1.2f), new(0.85f, 0.95f), new(0.4f, 0.75f), new(0.65f, 0.45f), new(0.1f, 0.4f), new(0.2f, 0.05f), new(-0.3f, 0.15f) });
        IEnumerator Shot44() => Again(0.25f, 4.45f, new[] { 0.5f }, 3.0f, 88, 1, 3.1f, new Vector2[] { new(0.05f, 3.3f), new(0.32f, 2.95f), new(0.55f, 2.7f), new(-0.05f, 2.6f), new(0.3f, 2.25f), new(-0.2f, 2.15f), new(0.05f, 1.8f), new(-0.45f, 1.85f), new(-0.35f, 1.4f), new(-0.8f, 1.6f), new(-0.85f, 1.15f), new(-1.25f, 1.45f), new(-1.3f, 1.0f), new(-1.7f, 1.4f) });

        /// <summary>8,5 с одним дублем: четыре удара, обвал, руки опускаются, и камера сама плывёт в новый двор — к шарикам.</summary>
        IEnumerator Shot45()
        {
            yield return NewDay(() => BatSetup());
            Place(3.72f, 2.0f, V(5.2f, 1.5f, 2.02f));
            yield return Wait(0.4f);
            int k = 0;
            const float lift = 3.6f;
            Vector3 pos0 = Vector3.zero, look0 = Vector3.zero;
            yield return Play(8.5f, t =>
            {
                for (int i = 0; i < 4; i++) if (Hit(t, 0.5f + 0.5f * i, BatLead)) Progress.D.wallHits[0] = 3 * ++k - 1;
                if (At(t, 2.75f)) Look(V(11.6f, 1.35f, 1.6f), 0.8f);
                if (At(t, 3.15f)) g.fists.Show(false);
                if (t < lift) return;
                if (At(t, lift)) { pos0 = p.cam.transform.position; look0 = pos0 + p.cam.transform.forward * 7f; }
                Fly(t - lift, true, true,
                    new Air(0f, pos0, look0),
                    new Air(1.5f, V(5.7f, 1.5f, 1.85f), V(12.2f, 1.2f, 1.5f)),
                    new Air(2.8f, V(8.4f, 1.72f, 1.25f), V(12.6f, 0.95f, 0.2f), -2f),
                    new Air(3.9f, V(9.3f, 1.7f, -0.2f), V(10.2f, 0.95f, -4.2f), -2.5f),
                    new Air(4.9f, V(8.75f, 1.6f, -1.35f), V(8.0f, 1.0f, -4.3f)));
            });
        }

        /// <summary>5 с. Громит праздник: три шарика, подарок, гриль, стол. Каждая вещь успевает развалиться в кадре.</summary>
        IEnumerator Shot46()
        {
            void Setup() { OpenYards(1); BatSetup(3, 3); Progress.D.candy = 233; }
            yield return NewDay(Setup);
            g.balance.punchInterval = 0.4f;
            Breakable[] pop = { Near<Breakable>(8.13f, -3.55f, "Balloon"), Near<Breakable>(8.47f, -3.77f, "Balloon"), Near<Breakable>(7.79f, -3.77f, "Balloon") };
            var at = new Vector3[pop.Length];
            for (int i = 0; i < pop.Length; i++)
            {
                var r = pop[i].GetComponentInChildren<Renderer>();
                at[i] = r.bounds.center; at[i].y = r.bounds.max.y - 0.2f;
                Debug.Log("[TRAILER] шарик " + pop[i].name + " " + at[i]);
            }
            Vector3 gift = V(7.43f, 0.35f, -3.97f);
            Place(8.35f, -2.35f, at[0]);
            yield return Wait(0.4f);
            g.HudHidden = false;
            yield return Play(2.5f, t =>
            {
                Hit(t, 0.5f, BatLead); Hit(t, 1.0f, BatLead); Hit(t, 1.5f, BatLead); Hit(t, 2.0f, BatLead);
                if (At(t, 0.6f)) Look(at[1], 0.24f);
                if (At(t, 1.1f)) Look(at[2], 0.24f);
                if (At(t, 1.1f)) Go(V(7.75f, 0, -2.75f), 1.6f, 7f);
                if (At(t, 1.58f)) Look(gift, 0.26f);
            });

            yield return NewDay(Setup);
            Toughness(Near<Breakable>(14.1f, 3.5f, "Grill"), 1);
            Place(12.75f, 2.4f, V(14.05f, 0.95f, 3.5f));
            Go(V(13.05f, 0, 2.62f), 1.2f, 4f);
            yield return Wait(0.3f);
            g.HudHidden = false;
            yield return Play(1f, t => Hit(t, 0.4f, BatLead));

            yield return NewDay(Setup);
            Toughness(Near<Breakable>(11.8f, 1.5f, "PicnicTable"), 1);
            Place(9.95f, 0.75f, V(11.6f, 0.8f, 1.35f));
            yield return Wait(0.3f);
            g.HudHidden = false;
            yield return Play(1.5f, t =>
            {
                if (At(t, 0f)) Go(V(10.35f, 0, 0.95f), 1.6f, 5f);
                Hit(t, 0.5f, BatLead);
            });
        }

        /// <summary>6,5 с. Большая пиньята: три удара, конфеты по всей площадке, пробежка — и свет гаснет.</summary>
        IEnumerator Shot47()
        {
            yield return NewDay(() =>
            {
                g.balance.festivePerLevel = 100f;
                g.balance.maxCandyObjects = 40;
                OpenYards(3); BatSetup(3, 3); Lvl(WishKind.Bat, 2); Lvl(WishKind.Festive, 1); Lvl(WishKind.Reward, 5);
                Progress.D.candy = 640;
            });
            Pinata pin = null;
            foreach (var s in g.spots.spots) if (s.big) pin = s.pinata;
            LiftNight(1.6f, 0.2f);
            Vector3 c = V(10.5f, 1.75f, 13.2f);
            Place(10.15f, 11.2f, c + V(0.3f, 0, 0));
            yield return Wait(2f);
            g.HudHidden = false;
            g.balance.pickupRadius = 1.5f;
            g.balance.walkSpeed = 4.4f;
            int k = 0;
            float[] beat = { 0.5f, 1.0f, 1.5f };
            GatherReset();
            _lawn = new Rect(8.3f, 11.2f, 4.0f, 4.6f);
            yield return Play(6.5f, t =>
            {
                for (int i = 0; i < beat.Length; i++) if (Hit(t, beat[i], BatLead)) Plan(pin, ++k, beat.Length);
                if (At(t, 1.55f))
                    for (int i = 0; i < 7; i++)
                    {
                        float a = i * Mathf.PI * 2f / 7f;
                        g.candy.Burst(c + V(Mathf.Cos(a) * 0.4f, -0.2f, Mathf.Sin(a) * 0.4f), 22, 11, 3.9f, V(Mathf.Cos(a) * 1.3f, 0.2f, Mathf.Sin(a) * 1.3f));
                    }
                if (t > 2.2f) Gather(4.1f, 9f, null, 0.42f);
                if (At(t, 6.1f)) Sfx.Play2D(g.sfx.thud, 0.9f, 0.6f);
                if (t >= 6.1f) NightLook(1f);
            });
        }

        /// <summary>Мигание: какие отрезки времени свет горит.</summary>
        static float Lamp(float t, params float[] onOff)
        {
            for (int i = 0; i + 1 < onOff.Length; i += 2) if (t >= onOff[i] && t < onOff[i + 1]) return 1f;
            return 0f;
        }

        /// <summary>11 с. Ночь: шёл к дому, услышал верёвку, обернулся. Глаза спускаются, свет мигает, капает кровь, сердце. Она идёт к нему.</summary>
        IEnumerator Shot48()
        {
            yield return NewDay();
            // Лама спускается там, где висела дневная: игрок ходит по той же оси, и кадр выходит симметричным.
            float X = 0.5f, near0 = float.MaxValue;
            foreach (var s in g.spots.spots) if (s.active && s.hook) { float q = Vector2.Distance(new(s.hook.position.x, s.hook.position.z), new(0.5f, 2.5f)); if (q < near0) { near0 = q; X = s.hook.position.x; } }
            g.SetPhase(Phase.Night);
            g.spots.EndDay();
            g.atmosphere.Set(1f);
            g.mom.gameObject.SetActive(false);
            g.house.SetNight(true);
            g.fists.Show(false);
            Place(X, 2.25f, V(X, 1.3f, -1.8f));
            yield return Wait(2f);
            HorrorMode.Horror = HorrorMode.Blood = true;
            g.balance.stalkerSpeed = 0f;
            var l = g.stalker;
            l.lightDelay = 0.12f;
            float rope = l.ropeLength, drop = l.dropTime;
            l.dropTime = 3.8f;
            l.ropeLength = 4.1f; // мордой на уровень глаз
            float baseSpot = l.spot.intensity, next = 5.5f;
            Vector3 Face() => l.body.TransformPoint(V(-0.24f, -0.2f, 0f) / Mathf.Max(0.01f, l.body.lossyScale.x));
            bool eyes = false;
            float gap = -1f;
            Transform el0 = null, er0 = null;
            Vector3 Eyes2() => el0 && er0 ? (el0.position + er0.position) * 0.5f + Vector3.down * 0.07f : Face();
            yield return Play(11f, t =>
            {
                g.atmosphere.Set(1f);
                if (At(t, 0f)) Go(V(X, 0, 0.5f), 0.9f, 2.2f);
                if (At(t, 1.1f)) l.Show(p, g.spots);
                if (At(t, 1.4f)) Go(p.transform.position + p.transform.forward * 0.22f, 1.0f, 2.5f);
                // Услышал — замер, сначала глянул через плечо, потом развернулся.
                if (At(t, 1.55f)) Look(V(X + 2.6f, 1.5f, 0.3f), 0.8f);
                if (At(t, 2.3f)) Look(() => l.BodyCenter.y > 2.6f ? V(l.BodyCenter.x, 2.6f, l.BodyCenter.z) : Face(), 0.95f);
                if (At(t, 6.1f)) Look(() => V(l.BodyCenter.x, 0.25f, l.BodyCenter.z - 0.1f), 0.5f);
                if (At(t, 6.95f)) Look(Face, 0.42f);
                if (At(t, 7.0f)) { g.balance.stalkerSpeed = 1.9f; g.balance.stalkerDistance = 0.85f; }
                if (At(t, 7.6f)) Go(V(X, 0, 0.1f), 0.5f, 1.2f);
                if (At(t, 9.2f)) Stop();
                if (At(t, 10.1f)) Look(Eyes2, 0.2f);
                if (t >= 8.62f)
                {
                    // Дальше по прямой, без качки: в темноте медленно, на вспышке бросок к лицу.
                    if (gap < 0f) { gap = l.BodyCenter.z - p.cam.transform.position.z; g.balance.stalkerSpeed = 0f; }
                    float u = Mathf.Clamp01((t - 10.24f) / 0.5f), near = Mathf.Lerp(gap, 0.88f, MinJerk((t - 8.62f) / 1.6f));
                    Hold(l, p.cam.transform.position + V(X - p.cam.transform.position.x, 0, Mathf.Lerp(near, 0.42f, u * u)));
                }
                if (t > 1.1f)
                {
                    if (!eyes && l.body.GetComponentInChildren<Light>(true)) 
                    {
                        eyes = true;
                        foreach (var e in l.body.GetComponentsInChildren<Transform>(true))
                        {
                            if (e.name == "EyeL") el0 = e; else if (e.name == "EyeR") er0 = e; else continue;
                            e.localScale *= 0.95f;
                        }
                    }
                    // Всегда лицом к игроку, лишь чуть покачивается на верёвке.
                    Vector3 bp = (Vector3)Get(l, "_bodyPos"), hang = bp - (Vector3)Get(l, "_anchor"), to = Vector3.ProjectOnPlane(p.cam.transform.position - bp, Vector3.up);
                    float sway = 5f * Mathf.Sin(t * 1.3f) * (1f - Mathf.SmoothStep(0f, 1f, (t - 8.5f) / 1f));
                    l.body.rotation = Quaternion.FromToRotation(Vector3.down, hang) * Quaternion.Euler(0, Quaternion.LookRotation(to).eulerAngles.y + 90f + sway, 0);
                    if (Get(l, "_eyeMat") is Material em) RedEyes.SetGlow(em, 2.2f);
                    if (Get(l, "_eyeLight") is Light el) { el.intensity = 0.4f; el.range = 0.9f; }
                }
                // Свет: мигая загорается, во время подхода проваливается, гаснет — и вспыхивает уже у лица.
                float lamp = l.Lit ? Lamp(t, 5.08f, 5.15f, 5.34f, 5.41f, 5.52f, 5.7f, 5.86f, 7.45f, 7.53f, 8.3f, 8.42f, 8.62f, 8.7f, 9.35f, 10.08f, 10.16f, 10.24f, 20f) : 0f;
                float wob = 0.88f + 0.12f * Mathf.PerlinNoise(t * 9f, 0.3f);
                l.spot.intensity = baseSpot * lamp * wob;
                if (l.beam) l.beam.gameObject.SetActive(lamp > 0f);
                foreach (float on in new[] { 5.08f, 5.52f, 5.86f, 9.35f, 10.08f, 10.24f }) if (At(t, on)) Note(g.sfx.thud[0], l.BodyCenter, 0f, 0.5f, 1.9f, 0f);
                if (t >= next && t < 10.6f)
                {
                    Note(g.sfx.thump[0], Vector3.zero, 0f, Mathf.Lerp(0.5f, 1f, (t - 5f) / 5f), 0.67f, 0f);
                    Note(g.sfx.thump[0], Vector3.zero, 0.17f, Mathf.Lerp(0.3f, 0.7f, (t - 5f) / 5f), 0.55f, 0f);
                    next = t + Mathf.Lerp(1.05f, 0.5f, (t - 5f) / 5f);
                }
                // Капли видно, а не только слышно.
                if (lamp > 0f && t > 5.9f && t < 9.3f && At(Mathf.Repeat(t, 0.24f), 0f)) Fx.Blood(l.BodyCenter + Vector3.down * 0.3f, Vector3.down, 4, 0.5f);
                if (At(t, 5.95f) || At(t, 6.2f) || At(t, 6.45f) || At(t, 6.7f)) Puddle(l.BodyCenter, t < 6f ? 0.75f : 0.45f);
                g.Hud.SetFade(t >= 10.74f ? 1f : 0f);
            });
            HorrorMode.Horror = false;
            l.Hide();
            l.ropeLength = rope;
            l.dropTime = drop;
            g.mom.gameObject.SetActive(true);
        }

        void Puddle(Vector3 from, float size)
        {
            var mode = FindFirstObjectByType<HorrorMode>();
            typeof(HorrorMode).GetMethod("Spill", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                .Invoke(mode, new object[] { from + Vector3.down * 0.3f, 0.12f, size, 0.4f });
        }

        /// <summary>Подвес ламы ровно над точкой: верх, корпус и прошлый корпус вместе, маятник не раскачивается.</summary>
        void Hold(NightLlama l, Vector3 at)
        {
            Vector3 a = (Vector3)Get(l, "_anchor"), b = (Vector3)Get(l, "_bodyPos");
            Put(l, "_anchor", V(at.x, a.y, at.z));
            Put(l, "_bodyPos", V(at.x, b.y, at.z));
            Put(l, "_bodyPrev", V(at.x, b.y, at.z));
        }
    }
}
