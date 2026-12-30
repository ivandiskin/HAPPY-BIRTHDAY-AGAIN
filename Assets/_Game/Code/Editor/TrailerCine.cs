using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace HBA.EditorTools
{
    /// <summary>Второй трейлер, синематик: игровые куски вперемешку с пролётами камеры.
    /// Порядок и время сцен — в ArtSource/trailer/cine.json, музыка — шкатулка, удары стоят на целых и половинных секундах.</summary>
    public partial class TrailerDirector
    {
        bool _prompts, _flying;
        Balance _balance;
        Vector3 _flyPos, _flyLook;
        float _flyRoll;
        const float BatLead = 0.14f;

        /// <summary>Вернуть числа баланса к исходным: каждая сцена подкручивает своё.</summary>
        void Tune() => JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(_balance), g.balance);

        // ---------------- свободная камера ----------------

        struct Air
        {
            public float t, roll;
            public Vector3 pos, look;
            public Air(float t, Vector3 pos, Vector3 look, float roll = 0f) { this.t = t; this.pos = pos; this.look = look; this.roll = roll; }
        }

        /// <summary>Пролёт по ключам: скорость не рвётся на ключах (кубика Эрмита). soft — плавные старт и остановка.</summary>
        void Fly(float t, bool softIn, bool softOut, params Air[] k)
        {
            int n = k.Length, i = 0;
            while (i < n - 2 && t > k[i + 1].t) i++;
            Air a = k[i], b = k[i + 1];
            float span = Mathf.Max(1e-3f, b.t - a.t), s = Mathf.Clamp01((t - a.t) / span);
            Vector3 Slope(int j, bool look)
            {
                if (j == 0 && softIn || j == n - 1 && softOut) return Vector3.zero;
                Air p0 = k[Mathf.Max(0, j - 1)], p1 = k[Mathf.Min(n - 1, j + 1)];
                return ((look ? p1.look : p1.pos) - (look ? p0.look : p0.pos)) / Mathf.Max(1e-3f, p1.t - p0.t);
            }
            float s2 = s * s, s3 = s2 * s;
            Vector3 H(Vector3 p0, Vector3 m0, Vector3 p1, Vector3 m1) =>
                (2 * s3 - 3 * s2 + 1) * p0 + (s3 - 2 * s2 + s) * span * m0 + (-2 * s3 + 3 * s2) * p1 + (s3 - s2) * span * m1;
            _flyPos = H(a.pos, Slope(i, false), b.pos, Slope(i + 1, false));
            _flyLook = H(a.look, Slope(i, true), b.look, Slope(i + 1, true));
            _flyRoll = Mathf.Lerp(a.roll, b.roll, s * s * (3f - 2f * s));
            // еле заметное дыхание, чтобы камера не была рельсовой
            _flyPos += new Vector3(Mathf.PerlinNoise(t * 0.5f, 1.3f) - 0.5f, Mathf.PerlinNoise(4.1f, t * 0.6f) - 0.5f, 0) * 0.05f;
            _flying = true;
            p.Frozen = true;
            p.SetPose(V(_flyPos.x, 0, _flyPos.z), p.Yaw, 0);
        }

        void PlaceFly()
        {
            var c = p.cam.transform;
            if (_flying) c.SetPositionAndRotation(_flyPos, Quaternion.LookRotation(_flyLook - _flyPos) * Quaternion.Euler(0, 0, _flyRoll));
            else if (!g.bedtime.Active) c.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
        }

        // ---------------- реквизит ----------------

        /// <summary>Бита у дерева: только для трейлера, в игре она лежит в сарае.</summary>
        Transform LeanBat(Vector3 foot, Vector3 top)
        {
            var src = FindFirstObjectByType<BatPickup>(FindObjectsInactive.Include).transform.GetChild(0);
            var skin = src.GetComponentInChildren<SkinnedMeshRenderer>(true);
            var root = new GameObject("TrailerBat").transform;
            var bat = new GameObject("Bat").transform;
            bat.SetParent(root, false);
            bat.gameObject.AddComponent<MeshFilter>().sharedMesh = skin.sharedMesh;
            var rend = bat.gameObject.AddComponent<MeshRenderer>();
            rend.sharedMaterials = skin.sharedMaterials;
            float scale = skin.transform.lossyScale.x;
            bat.localScale = Vector3.one * scale;
            Bounds b = skin.sharedMesh.bounds;
            Vector3 long3 = b.size.x > b.size.y && b.size.x > b.size.z ? Vector3.right : b.size.y > b.size.z ? Vector3.up : Vector3.forward;
            // Стоит на толстом конце: рукоять смотрит вверх, её и берут.
            Vector3 up = (top - foot).normalized;
            bat.rotation = Quaternion.FromToRotation(-long3, up);
            float len = Vector3.Dot(b.size, long3) * scale;
            bat.position = foot + up * (len * 0.5f) - bat.rotation * b.center * scale;
            Debug.Log($"[TRAILER] бита {len:0.00} м, ось {long3}");
            return root;
        }

        void BatSetup(int strength = 3, int speed = 3)
        {
            Lvl(WishKind.Bat, 1); Lvl(WishKind.Strength, strength); Lvl(WishKind.Speed, speed);
        }

        void NightLook(float k)
        {
            var a = g.atmosphere;
            a.Set(k);
            if (a.nightVolume) a.nightVolume.weight = Mathf.Min(a.nightVolume.weight, 0.42f);
            RenderSettings.fogDensity = Mathf.Min(RenderSettings.fogDensity, 0.02f);
        }

        Color[] _night;
        /// <summary>Ночь для видео светлее игровой: на сжатом ролике иначе один чёрный кадр. lift — во сколько раз.</summary>
        void LiftNight(float lift, float top)
        {
            var a = g.atmosphere;
            _night ??= new[] { a.ambSkyNight, a.ambEqNight, a.ambGroundNight };
            a.topNightIntensity = top;
            a.topNight = new Color(0.45f, 0.55f, 1f);
            a.ambSkyNight = _night[0] * lift; a.ambEqNight = _night[1] * lift; a.ambGroundNight = _night[2] * lift;
        }

        // ---------------- сцены ----------------

        /// <summary>13 с. Из темноты: мама машет, лама, у дерева бита. Взял, взглянул на маму, три удара.</summary>
        IEnumerator Shot21()
        {
            yield return NewDay();
            g.mom.Waving = true;
            g.fists.Show(false);
            var bat = LeanBat(V(1.16f, 0.02f, 2.5f), V(1.62f, 0.95f, 2.8f));
            Vector3 b = V(1.38f, 0.45f, 2.64f);
            var pin = Pin(0);
            Cam(0, 0, new Key(0, 0.25f, -1.0f, V(0.35f, 1.25f, 3.2f)));
            g.Hud.SetFade(1f);
            yield return Wait(1f);
            _subs = true;
            int k = 0;
            yield return Roll(13f, t =>
            {
                g.Hud.SetFade(1f - Mathf.SmoothStep(0f, 1f, (t - 0.3f) / 1.4f));
                if (At(t, 5.0f))
                {
                    bat.gameObject.SetActive(false);
                    Lvl(WishKind.Bat, 1); Lvl(WishKind.Speed, 2);
                    g.fists.Show(true);
                    Sfx.Play2D(g.sfx.pickup, 0.55f, 0.8f);
                    Sfx.Play(g.sfx.thud, b, 0.5f, 1.2f);
                }
                if (At(t, 6.4f)) g.mom.Say("С днём рождения!", 2.0f);
                for (int i = 0; i < 3; i++) if (Hit(t, 9f + i, BatLead)) Plan(pin, ++k, 3);
                if (t < 8.7f) Cam(t, 1f,
                    new Key(0f, 0.25f, -1.0f, V(0.35f, 1.25f, 3.2f)),
                    new Key(2.2f, 0.3f, -0.7f, V(0.45f, 1.25f, 3.2f)),
                    new Key(3.2f, 0.55f, -0.2f, b),
                    new Key(4.8f, 0.95f, 1.75f, b, 1.2f),
                    new Key(5.4f, 0.95f, 1.6f, b + V(-0.1f, 0.35f, 0), 1.45f),
                    new Key(6.4f, 0.9f, 1.3f, V(-1.0f, 1.45f, 4f)),
                    new Key(7.6f, 0.8f, 1.3f, V(-1.0f, 1.45f, 4f)),
                    new Key(8.6f, 0.5f, 1.4f, V(0.5f, 1.25f, 3f)));
                else Gaze(pin.Hanging ? pin.Center : V(0.45f, 0.95f, 3f), 4f);
            });
            Destroy(bat.gameObject);
        }

        /// <summary>5 с. Каждую конфету — отдельно, на [E].</summary>
        IEnumerator Shot22()
        {
            yield return NewDay(() => Lvl(WishKind.Bat, 1));
            g.balance.pickupRadius = 0.02f;
            Pin(0).gameObject.SetActive(false);
            Stand(0.5f, 1.4f, V(0.6f, 0.2f, 3f));
            Vector3[] spots = { V(0.9f, 0.4f, 2.8f), V(-0.2f, 0.4f, 3.2f), V(-1.6f, 0.4f, 2.6f), V(-1.9f, 0.4f, 1.3f), V(-0.8f, 0.4f, 0.6f) };
            var list = new List<Candy>();
            foreach (var s in spots) { g.candy.Burst(s, 1, 1, 0.4f, Vector3.zero); list.Add(g.candy.Live[^1]); }
            yield return Wait(1.6f);
            g.HudHidden = false;
            _prompts = true;
            float[] when = { 1f, 2f, 3f, 4f, 4.75f };
            var at = new Vector3[list.Count];
            for (int i = 0; i < at.Length; i++) at[i] = list[i].transform.position;
            Gaze(at[0], 50f);
            yield return Wait(0.2f);
            int now = 0;
            yield return Roll(5f, t =>
            {
                if (now < at.Length && At(t, when[now])) { list[now].Interact(); now++; }
                int i = Mathf.Min(now, at.Length - 1);
                Vector3 me = p.transform.position, d = Vector3.ProjectOnPlane(at[i] - me, Vector3.up);
                Vector3 to = d.magnitude > 1.05f ? at[i] - d.normalized * 1.05f : me;
                Walk(V(to.x, 0, to.z), at[i], 0.8f, 7f);
            });
        }

        IEnumerator Smash(float x, float z, float len, int candy, float yaw = 0f)
        {
            yield return NewDay(() => { BatSetup(); Progress.D.candy = candy; Lvl(WishKind.Reward, 3); });
            var pin = Pin(0);
            Stand(x, z, pin.Center);
            yield return Wait(0.3f);
            g.HudHidden = false;
            float hit = len >= 1f ? 0.5f : 0.15f;
            // Замах начинается до склейки: первый кадр уже в движении.
            if (hit < BatLead) g.fists.RequestPunch();
            yield return Roll(len, t =>
            {
                Gaze(pin.Hanging ? pin.Center : V(0.5f, 0.9f, 3f), 5f);
                if (Hit(t, hit, BatLead)) Plan(pin, 1, 1);
            });
        }

        IEnumerator Grab1(float x, float z, float len, int candy)
        {
            yield return NewDay(() => { Lvl(WishKind.Bat, 1); Progress.D.candy = candy; });
            g.balance.pickupRadius = 0.02f;
            Vector3 dir = V(0.5f, 0, 3f) - V(x, 0, z);
            Stand(x, z, V(x, 0.1f, z) + dir.normalized * 1.3f);
            Vector3 side = Vector3.Cross(Vector3.up, dir.normalized) * 0.35f;
            for (int i = 0; i < 3; i++) g.candy.Burst(V(x, 0.3f, z) + dir.normalized * (1.1f + 0.35f * i) + side * (i - 1), 1, 1, 0.2f, Vector3.zero);
            yield return Wait(1.4f);
            g.HudHidden = false;
            _prompts = true;
            var live = new List<Candy>(g.candy.Live);
            Vector3 a = live[0].transform.position;
            Gaze(a, 60f);
            yield return Wait(0.15f);
            yield return Roll(len, t =>
            {
                for (int i = 0; i < live.Count; i++)
                    if (At(t, 0.12f + 0.22f * i)) { live[i].Interact(); if (i + 1 < live.Count) a = live[i + 1].transform.position; }
                Gaze(a, 14f);
            });
        }

        /// <summary>5 с. Ещё раз, ещё раз, ещё раз: склейки ускоряются.</summary>
        IEnumerator Shot23()
        {
            yield return Smash(0.5f, 1.45f, 1f, 24);
            yield return Grab1(-0.6f, 1.2f, 1f, 31);
            yield return Smash(-0.9f, 2.4f, 0.5f, 58);
            yield return Grab1(1.0f, 0.6f, 0.5f, 64);
            yield return Smash(1.75f, 3.9f, 0.5f, 97);
            yield return Grab1(-1.4f, 1.8f, 0.5f, 104);
            yield return Smash(0.2f, 4.5f, 0.5f, 143);
            yield return Smash(0.9f, 1.55f, 0.5f, 188);
        }

        WishData Wish(WishKind k) { foreach (var w in g.wishes) if (w && w.kind == k) return w; return null; }
        void PickWish(WishKind k) { Put(g.Wishes, "_hover", Wish(k)); Part0(g.Wishes, "Refresh"); }

        /// <summary>4 с. Улучшения.</summary>
        IEnumerator Shot24()
        {
            yield return NewDay(() => { Progress.D.candy = 420; Lvl(WishKind.Bat, 1); Lvl(WishKind.Reward, 1); Lvl(WishKind.Speed, 1); });
            g.SetPhase(Phase.Wishing);
            g.Wishes.Open();
            yield return Wait(2.4f);
            WishKind[] buy = { WishKind.Strength, WishKind.Reach, WishKind.Candle, WishKind.Speed };
            yield return Roll(4f, t =>
            {
                for (int i = 0; i < buy.Length; i++)
                {
                    if (At(t, 0.15f + 0.9f * i)) PickWish(buy[i]);
                    if (At(t, 0.5f + 0.9f * i)) g.Wishes.TryBuy(Wish(buy[i]));
                }
            });
            g.Wishes.Close();
        }

        /// <summary>5 с. Передышка: из-под нарисованного неба вниз, к закрытому дому. Во дворе никого.</summary>
        IEnumerator Shot25()
        {
            yield return NewDay();
            g.fists.Show(false);
            g.mom.gameObject.SetActive(false);
            Pin(0).gameObject.SetActive(false);
            Pin(0).rope.enabled = false;
            void Path(float t) => Fly(t, true, true,
                new Air(0f, V(0.0f, 4.75f, 5.6f), V(0f, 4.2f, -3f)),
                new Air(2.2f, V(0.0f, 3.1f, 5.0f), V(0f, 2.0f, -3f)),
                new Air(5f, V(0.0f, 1.35f, 3.3f), V(0f, 1.35f, -3f)));
            Path(0f);
            yield return Wait(0.5f);
            yield return Roll(5f, Path);
            g.mom.gameObject.SetActive(true);
        }

        /// <summary>6 с. Первая стена: трещины, обвал, новый двор.</summary>
        IEnumerator Shot26()
        {
            yield return NewDay(() => BatSetup());
            Stand(3.85f, 2.0f, V(5.2f, 1.45f, 2.0f));
            yield return Wait(0.4f);
            int k = 0;
            yield return Roll(6f, t =>
            {
                for (int i = 0; i < 4; i++) if (Hit(t, 0.5f + 0.5f * i, BatLead)) Progress.D.wallHits[0] = 3 * ++k - 1;
                if (t < 3.6f) Gaze(V(5.2f, 1.45f, 2.05f), 3f);
                else Walk(V(6.6f, 0, 1.7f), V(11.6f, 1.0f, 1.4f), 0.55f, 2f);
            });
        }

        /// <summary>8 с. Пролёт: над тортом, мимо ламы, в пролом, к накрытому столу, за которым никого.</summary>
        IEnumerator Shot27()
        {
            yield return NewDay(() => { OpenYards(1); BatSetup(); Lvl(WishKind.Candle, 2); });
            g.fists.Show(false);
            g.mom.Waving = false;
            void Path(float t) => Fly(t, false, true,
                new Air(0f, V(-5.3f, 1.75f, 2.75f), V(-1.5f, 1.35f, 2.3f)),
                new Air(1.4f, V(-3.4f, 1.72f, 2.05f), V(1.5f, 1.2f, 1.9f)),
                new Air(3.2f, V(0.4f, 1.35f, 1.55f), V(6f, 1.15f, 1.8f)),
                new Air(4.6f, V(4.4f, 1.3f, 1.75f), V(10.5f, 1.1f, 1.4f)),
                new Air(6.1f, V(8.3f, 1.35f, 0.9f), V(11.8f, 0.95f, 1.4f)),
                new Air(8f, V(10.3f, 1.4f, 0.0f), V(11.95f, 0.85f, 1.3f)));
            Path(0f);
            yield return Wait(0.8f);
            yield return Roll(8f, Path);
        }

        /// <summary>3 с. Бита потяжелее.</summary>
        IEnumerator Shot28()
        {
            yield return NewDay(() => { Progress.D.candy = 990; OpenYards(1); BatSetup(4); Lvl(WishKind.Reward, 3); Lvl(WishKind.Reach, 3); Lvl(WishKind.Candle, 3); });
            g.SetPhase(Phase.Wishing);
            g.Wishes.Open();
            PickWish(WishKind.Speed);
            yield return Wait(2.4f);
            yield return Roll(3f, t =>
            {
                if (At(t, 0.5f)) PickWish(WishKind.Bat);
                if (At(t, 1.5f)) g.Wishes.TryBuy(Wish(WishKind.Bat));
            });
            g.Wishes.Close();
        }

        /// <summary>7 с. Большая золотая пиньята.</summary>
        IEnumerator Shot29()
        {
            Tune();
            yield return NewDay(() =>
            {
                g.balance.festivePerLevel = 100f;
                g.balance.maxCandyObjects = 90;
                OpenYards(3); BatSetup(3, 3); Lvl(WishKind.Bat, 2); Lvl(WishKind.Festive, 1); Lvl(WishKind.Reward, 5);
                Progress.D.candy = 640;
            });
            Pinata pin = null;
            foreach (var s in g.spots.spots) if (s.big) pin = s.pinata;
            Stand(10.5f, 10.6f, pin.Center);
            yield return Wait(2f);
            g.HudHidden = false;
            g.balance.pickupRadius = 0.8f;
            int k = 0;
            float[] beat = { 1.5f, 2.5f, 3f, 3.5f, 4f };
            yield return Roll(7f, t =>
            {
                for (int i = 0; i < beat.Length; i++) if (Hit(t, beat[i], BatLead)) Plan(pin, ++k, beat.Length);
                // Взгляд чуть правее: бита не закрывает голову ламы.
                Vector3 c = (pin.Hanging ? pin.Center : V(10.5f, 1.3f, 13.2f)) + V(0.38f, 0, 0);
                if (t < 1.4f) Walk(V(10.5f, 0, 11.45f), c, 0.5f, 3f);
                else { p.Frozen = true; Gaze(c, 3f); }
            });
        }

        /// <summary>7 с. Гора конфет: идёт, а они тянутся к нему сами.</summary>
        IEnumerator Shot30()
        {
            yield return NewDay(() => { BatSetup(); Lvl(WishKind.Bat, 2); Lvl(WishKind.Reach, 4); Lvl(WishKind.Reward, 5); Progress.D.candy = 1180; });
            g.balance.pickupRadius = 0.02f;
            Pin(0).gameObject.SetActive(false);
            Pin(0).rope.enabled = false;
            Stand(4.2f, 0.4f, V(-1f, 0.8f, 1.2f));
            // Гора выложена слоями и держится, пока игрок не подойдёт; дальше конфеты летят к нему.
            void Lay(Vector3 at)
            {
                if (at.x > 4.8f || at.x < -5.4f || at.z > 5.0f || at.z < -1.2f) return;
                g.candy.Burst(at, 1, 1, 0f, Vector3.zero);
                var c = g.candy.Live[^1];
                c.GetComponent<Rigidbody>().isKinematic = true;
                c.transform.SetPositionAndRotation(at, Quaternion.Euler(Random.Range(-28f, 28f), Random.value * 360f, Random.Range(-28f, 28f)));
            }
            void Heap(float x, float z, float radius, float height, int layers)
            {
                for (int l = 0; l < layers; l++)
                {
                    float k = 1f - 0.2f * l, R = radius * k, H = height - 0.2f * l;
                    int n = Mathf.RoundToInt(R * R * 62f);
                    for (int i = 0; i < n; i++)
                    {
                        float q = Mathf.Sqrt((i + 0.5f) / n), ang = i * 2.39996f;
                        float y = H * (1f - q) * (1f + 0.35f * q) + Mathf.PerlinNoise(i * 0.37f, l) * 0.1f;
                        Lay(V(x + Mathf.Cos(ang) * q * R, 0.08f + y, z + Mathf.Sin(ang) * q * R));
                    }
                }
                Lay(V(x, height + 0.12f, z));
            }
            Heap(-0.8f, 1.25f, 2.35f, 1.55f, 3);
            Heap(2.0f, 0.35f, 1.15f, 0.55f, 2);
            for (int i = 0; i < 420; i++) Lay(V(Random.Range(-5.2f, 4.7f), 0.09f, Random.Range(-1.1f, 4.9f)));
            yield return Wait(1.8f);
            g.HudHidden = false;
            g.balance.pickupRadius = 0.36f;
            const float pull = 2.1f;
            yield return Roll(7f, t =>
            {
                Vector3 me = p.transform.position + p.transform.forward * 0.35f + Vector3.up * 0.95f;
                foreach (var c in g.candy.Live)
                {
                    if (!c || !c.CanInteract) continue;
                    Vector3 d = me - c.transform.position;
                    float m = d.magnitude;
                    if (m > pull || m < 0.05f) continue;
                    var rb = c.GetComponent<Rigidbody>();
                    rb.isKinematic = false;
                    float near = 1f - m / pull;
                    rb.linearVelocity = Vector3.Lerp(rb.linearVelocity, d / m * Mathf.Lerp(1.5f, 8f, near), 1f - Mathf.Exp(-(2f + 12f * near) * Dt));
                }
                // Точка едет по времени: скорость шага не зависит от частоты кадров съёмки.
                float u = t / 7f;
                Walk(V(Mathf.Lerp(3.9f, -1.2f, u), 0, Mathf.Lerp(0.4f, 1.1f, u)), V(-3.4f, 0.75f, 1.6f), 0.6f, 2f);
            });
        }

        /// <summary>4 с. Одержимость: бьёт уже всё подряд.</summary>
        IEnumerator Shot31()
        {
            void Setup() { OpenYards(1); BatSetup(); Progress.D.candy = 233; }
            IEnumerator Break(string name, float x, float z, float px, float pz, float h, float len)
            {
                yield return NewDay(Setup);
                var b = Near<Breakable>(x, z, name);
                if (b) Toughness(b, 1); else Debug.LogWarning("[TRAILER] нет " + name);
                Vector3 at = V(x, h, z);
                Stand(px, pz, at);
                yield return Wait(0.3f);
                g.HudHidden = false;
                yield return Roll(len, t => { Gaze(at, 5f); Hit(t, len >= 1f ? 0.5f : 0.15f, BatLead); });
            }
            yield return Break("GiftBox", 7.4f, -4.0f, 7.6f, -2.75f, 0.35f, 1f);
            yield return Break("LawnChair", 8.8f, -1.0f, 8.0f, 0.1f, 0.5f, 1f);
            yield return Break("Grill", 14.1f, 3.5f, 13.0f, 2.6f, 0.95f, 0.5f);
            yield return Break("LawnChair", 13.8f, -0.7f, 12.8f, -0.1f, 0.5f, 0.5f);
            yield return Break("PicnicTable", 11.8f, 1.5f, 10.3f, 0.9f, 0.8f, 1f);
        }

        /// <summary>8 с. Дни мелькают: свечей всё больше, сгорают всё быстрее. В конце гаснут разом.</summary>
        IEnumerator Shot32()
        {
            yield return NewDay();
            g.fists.Show(false);
            g.mom.gameObject.SetActive(false);
            Pin(0).gameObject.SetActive(false);
            Pin(0).rope.enabled = false;
            LiftNight(2.2f, 0.25f);
            var cake = g.cake;
            Vector3 c = cake.transform.position;
            float[] start = { 0f, 2f, 3f, 4f, 4.5f, 5f, 5.5f, 6f };
            int[] count = { 1, 2, 3, 4, 6, 8, 10, 12 };
            var left = typeof(BigCake).GetMethod("SetLeft", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            int day = -1;
            // Огоньки в кадре тёплые: в игре они почти белые и крупно не читаются.
            var warm = new MaterialPropertyBlock();
            foreach (var cd in cake.candles)
                foreach (var r in cd.flame ? cd.flame.GetComponentsInChildren<Renderer>(true) : new Renderer[0])
                {
                    r.GetPropertyBlock(warm);
                    warm.SetColor("_BaseColor", new Color(1.9f, 1.05f, 0.3f));
                    warm.SetColor("_Color", new Color(1.9f, 1.05f, 0.3f));
                    warm.SetColor("_EmissionColor", new Color(1.4f, 0.55f, 0.08f));
                    r.SetPropertyBlock(warm);
                }
            if (cake.glow) cake.glow.color = new Color(1f, 0.66f, 0.32f);
            void Step(float t)
            {
                int i = start.Length - 1;
                while (i > 0 && t < start[i] - 1e-4f) i--;
                float len = (i + 1 < start.Length ? start[i + 1] : 7.5f) - start[i], u = Mathf.Clamp01((t - start[i]) / len);
                if (i != day)
                {
                    day = i;
                    cake.Setup(count[i], false);
                    Sfx.Play(g.sfx.candleLight, c + Vector3.up, 0.5f, 0.95f + 0.05f * i);
                }
                bool last = i == start.Length - 1;
                if (t < 7.5f) for (int n = 0; n < count[i]; n++) left.Invoke(cake, new object[] { n, Mathf.Lerp(1f, last ? 0.35f : 0.12f, u) });
                if (At(t, 7.5f)) cake.Extinguish();
                // за каждый «день» успевает стемнеть
                float dusk = last ? Mathf.Lerp(0.4f, 0.85f, u) : Mathf.SmoothStep(0.05f, 0.72f, u * 1.15f);
                NightLook(t >= 7.5f ? 0.95f : dusk);
                float ang = Mathf.Lerp(-58f, 28f, t / 8f) * Mathf.Deg2Rad, r = Mathf.Lerp(1.75f, 1.12f, Mathf.SmoothStep(0, 1, t / 7.5f));
                Vector3 eye = c + V(Mathf.Sin(ang) * r, 0, -Mathf.Cos(ang) * r);
                eye.y = Mathf.Lerp(1.32f, 1.6f, t / 8f);
                _flyPos = eye; _flyLook = c + Vector3.up * Mathf.Lerp(1.05f, 1.12f, t / 8f); _flyRoll = 0; _flying = true;
                p.SetPose(V(eye.x, 0, eye.z), p.Yaw, 0);
            }
            Step(0f);
            yield return Wait(0.5f);
            day = -1;
            yield return Roll(8f, Step);
            g.mom.gameObject.SetActive(true);
        }

        /// <summary>6 с. Ночь: над травой прямо к сараю. Стук, дверь открывается, под лампочкой кто-то сидит.</summary>
        IEnumerator Shot33()
        {
            yield return NewDay(() => { Progress.D.horn = true; Progress.D.shedOpen = true; });
            g.fists.Show(false);
            LiftNight(5f, 0.75f);
            var shed = FindFirstObjectByType<ShedSecret>(FindObjectsInactive.Include);
            g.SetPhase(Phase.Night);
            g.spots.EndDay();
            g.mom.gameObject.SetActive(false);
            void Door(float a) { Put(shed, "_doorAngle", a); Part0(shed, "ApplyDoor"); }
            void Path(float t)
            {
                NightLook(1f);
                float jolt = 0f;
                for (int i = 0; i < 3; i++)
                {
                    float w = 2f + 0.5f * i;
                    if (At(t, w)) Sfx.Play(g.sfx.thud, V(-3.6f, 0.8f, -4.1f), 0.95f, 0.7f, 0.02f);
                    if (t >= w && t < w + 0.16f) jolt = Mathf.Sin((t - w) / 0.16f * Mathf.PI) * 2.2f;
                }
                if (At(t, 3.9f)) Sfx.Play(g.sfx.creak, V(-3.6f, 1f, -4.1f), 0.9f, 0.7f, 0.02f);
                Door(t < 3.9f ? jolt : shed.openAngle * Mathf.SmoothStep(0f, 1f, (t - 3.9f) / 1.5f));
                Fly(t, false, false,
                    new Air(0f, V(-0.6f, 2.3f, 5.0f), V(-2.9f, 1.2f, -2.5f), -4f),
                    new Air(1.6f, V(-1.7f, 1.5f, 2.6f), V(-3.5f, 1.0f, -4.0f), -5f),
                    new Air(3.2f, V(-2.95f, 1.05f, -0.5f), V(-3.9f, 0.95f, -4.3f), 0f),
                    new Air(4.8f, V(-3.7f, 1.0f, -2.5f), V(-4.2f, 0.85f, -4.8f)),
                    new Air(6f, V(-4.1f, 0.95f, -3.75f), V(-4.4f, 0.8f, -5.1f)));
            }
            Path(0f);
            yield return Wait(2f);
            yield return Roll(6f, Path);
            g.mom.gameObject.SetActive(true);
        }

        /// <summary>4 с. Руки связаны, дверь дома открывается, внутри ждёт мама.</summary>
        IEnumerator Shot34()
        {
            yield return NewDay();
            LiftNight(3f, 0.32f);
            g.SetPhase(Phase.Night);
            g.spots.EndDay();
            NightLook(1f);
            g.mom.BedMode(g.house.momSpot, g.house.momLookAt);
            g.house.SetNight(true);
            Stand(0.1f, 2.6f, V(0f, 1.2f, -1.8f));
            yield return Wait(1.8f);
            StartCoroutine(g.house.OpenDoor());
            yield return Wait(0.2f);
            yield return Roll(4f, t =>
            {
                NightLook(1f);
                Walk(V(0f, 0, 0.1f), V(0f, 1.3f, -3.5f), 0.38f, 3f);
            });
        }

        /// <summary>5 с. «Загадай желание» — и свеча гаснет.</summary>
        IEnumerator Shot35()
        {
            yield return NewDay();
            LiftNight(1f, 0.06f);
            g.SetPhase(Phase.Night);
            g.spots.EndDay();
            g.atmosphere.Set(1f);
            g.mom.BedMode(g.house.momSpot, g.house.momLookAt);
            g.house.SetNight(true);
            g.fists.Show(false);
            yield return Wait(1.8f);
            g.SetPhase(Phase.Bedtime);
            StartCoroutine(g.bedtime.Ritual(g));
            yield return Wait(0.2f);
            _subs = true;
            var wait = typeof(Bedtime).GetProperty("AwaitingBlow").GetSetMethod(true);
            yield return Roll(5f, t => { if (At(t, 3f)) wait.Invoke(g.bedtime, new object[] { false }); });
            g.bedtime.End();
        }

        /// <summary>5 с. Название.</summary>
        IEnumerator Shot36()
        {
            yield return NewDay();
            g.fists.Show(false);
            g.Hud.SetFade(1f);
            var canvas = (Canvas)Get(g.Hud, "_canvas");
            Text Line(string s, int size, float y, Color c)
            {
                var l = Ui.Label(canvas.transform, s, size, TextAnchor.MiddleCenter, c);
                l.rectTransform.anchorMin = l.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                l.rectTransform.anchoredPosition = new Vector2(0, y);
                l.rectTransform.sizeDelta = new Vector2(1700, 240);
                l.transform.SetAsLastSibling();
                return l;
            }
            var pink = new Color(1f, 0.45f, 0.62f);
            var a = Line("HAPPY BIRTHDAY", 132, 70, pink);
            var b = Line("AGAIN", 132, -80, pink);
            yield return Roll(5f, t =>
            {
                g.Hud.SetFade(1f);
                a.color = new Color(pink.r, pink.g, pink.b, Mathf.Clamp01((t - 0.5f) / 0.35f));
                b.color = new Color(pink.r, pink.g, pink.b, t >= 2f ? 1f : 0f);
            });
            Destroy(a.gameObject);
            Destroy(b.gameObject);
        }
    }
}
