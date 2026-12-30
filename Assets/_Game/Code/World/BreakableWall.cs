using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace HBA
{
    /// <summary>Картонная часть стены, которую можно проломить. Трещины растут этапами, рисунок при этом цел,
    /// потом лист разваливается по этим же трещинам. Слабому игроку стена только пружинит, а трещинка затягивается.
    /// Начало координат — низ середины проёма, +Z смотрит во двор игрока.</summary>
    public class BreakableWall : MonoBehaviour, IHittable
    {
        public const int Stages = 4;

        [Tooltip("Номер в сохранении, 0..3.")]
        public int id;
        [Tooltip("Чем меряется сила: Strength — кулаки, Bat — бита.")]
        public WishKind need = WishKind.Strength;
        public int needLevel = 2;
        [Tooltip("Флаг, который открывает стена (точки пиньят смотрят на него). Candle — никакого.")]
        public WishKind opens = WishKind.YardRight;
        public int hitsPerStage = 3;
        public float width = 4.6f, height = 3.6f, depth = 0.05f;
        public Material mural, cardboard, crackDark, crackPaper, wood, signMaterial;
        [Tooltip("UV рисунка в начале координат и прирост U на метр локальной X.")]
        public Vector2 uvOrigin;
        public float uvPerMeter = 0.1f, uvPerHeight = 0.2f;
        [Tooltip("Включается, когда стена сломана.")]
        public GameObject[] behind;
        public int reward = 14;
        [Tooltip("Рисунок рядом с проёмом: сколько нужно силы.")]
        public Renderer sign;
        [TextArea] public string weakHint = "Стена только дрогнула. Нужны кулаки покрепче.";

        public bool Broken => (Progress.D.walls & (1 << id)) != 0;
        public bool StrongEnough => Progress.Level(need) >= needLevel;

        Transform _panel;
        MeshFilter _crackFilter;
        Mesh _panelMesh, _crackMesh;
        BoxCollider _box;
        Fracture _fracture;
        readonly List<GameObject> _debris = new();
        readonly List<Mesh> _meshes = new();
        Texture2D _signTex;
        int _signShown = -1;
        float _bend, _bendVel, _twist, _twistVel, _signPulse, _nextHint;
        float _radius, _radiusTarget, _heal;
        Vector3 _signScale;
        bool _built, _temporary;

        void Build()
        {
            if (_built) return;
            _built = true;
            _box = gameObject.AddComponent<BoxCollider>();
            _box.center = new Vector3(0, height / 2f, -0.15f);
            _box.size = new Vector3(width, height, 0.3f);
            _panel = new GameObject("Panel").transform;
            _panel.SetParent(transform, false);
            float w = width / 2f;
            _panelMesh = Fracture.Slab(new[] { new Vector2(-w, 0), new Vector2(w, 0), new Vector2(w, height), new Vector2(-w, height) },
                Vector2.zero, depth, UvAt, "WallPanel");
            AddMesh(_panel.gameObject, _panelMesh, mural, cardboard);
            var cracks = new GameObject("Cracks");
            cracks.transform.SetParent(_panel, false);
            _crackMesh = new Mesh { name = "WallCracks", hideFlags = HideFlags.DontSave };
            _crackMesh.MarkDynamic();
            _crackFilter = AddMesh(cracks, _crackMesh, crackPaper, crackDark);
            if (sign) _signScale = sign.transform.localScale;
        }

        Vector2 UvAt(Vector2 p) => new(uvOrigin.x + p.x * uvPerMeter, uvOrigin.y + p.y * uvPerHeight);

        static MeshFilter AddMesh(GameObject go, Mesh mesh, params Material[] mats)
        {
            var f = go.AddComponent<MeshFilter>();
            f.sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            for (int i = 0; i < mats.Length; i++) mats[i] = WorldStyle.Resolve(mats[i]);
            r.sharedMaterials = mats;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return f;
        }

        /// <summary>Утро и загрузка: стена целая, с трещинами или уже проломлена.</summary>
        public void Restore()
        {
            Build();
            StopAllCoroutines();
            ClearDebris();
            _bend = _bendVel = _twist = _twistVel = 0f;
            _temporary = false;
            bool broken = Broken;
            _panel.gameObject.SetActive(!broken);
            _box.enabled = !broken;
            if (sign) sign.gameObject.SetActive(!broken);
            if (behind != null) foreach (var b in behind) if (b) b.SetActive(broken);
            _fracture = null;
            _radius = _radiusTarget = 0f;
            if (broken || Progress.D.wallHits[id] > 0)
                _fracture = MakeFracture(new Vector2(Progress.D.wallAt[id * 2], Progress.D.wallAt[id * 2 + 1]));
            if (broken)
            {
                foreach (var s in _fracture.shards) if (Fringe(s)) MakeShard(s);
            }
            else
            {
                _radius = _radiusTarget = StageRadius(Stage);
                DrawCracks();
            }
            RefreshSign();
        }

        int Stage => Mathf.Clamp(Progress.D.wallHits[id] / Mathf.Max(1, hitsPerStage), 0, Stages);
        float FullRadius => Mathf.Sqrt(width * width + height * height);
        float StageRadius(int stage) => stage <= 0 ? (Progress.D.wallHits[id] > 0 ? 0.22f : 0f) : FullRadius * (stage switch { 1 => 0.16f, 2 => 0.32f, 3 => 0.56f, _ => 1f });

        Fracture MakeFracture(Vector2 at)
        {
            float w = width / 2f;
            at.x = Mathf.Clamp(at.x, -w + 0.7f, w - 0.7f);
            at.y = Mathf.Clamp(at.y, 0.7f, height - 0.8f);
            return new Fracture(new Rect(-w, 0, width, height), at, 1000 + id * 77);
        }

        /// <summary>Куски, которые остаются висеть рваным краем.</summary>
        bool Fringe(Fracture.Shard s)
        {
            float edge = width / 2f - Mathf.Abs(s.center.x);
            return s.side && edge < 0.5f && s.distance > 1.1f && ((int)(s.center.y * 97f) & 3) != 0;
        }

        // ---------------- удары ----------------

        public void OnBatHit(BatHit hit)
        {
            var g = Game.I;
            if (!g || Broken || !_built) return;
            g.OnSceneryHit();
            Vector3 local = transform.InverseTransformPoint(hit.point);
            Vector2 at = new(local.x, local.y);
            Vector3 front = hit.point + transform.forward * 0.05f;
            if (StrongEnough) Crack(g, hit, at, front);
            else Bounce(g, hit, at, front);
        }

        void Bounce(Game g, BatHit hit, Vector2 at, Vector3 front)
        {
            // Лист пружинит и отталкивает руку.
            _bendVel += 5.2f;
            _twistVel += Mathf.Sign(at.x) * 26f;
            Sfx.Play(g.sfx.thud, front, 0.75f, 0.8f, 0.05f);
            Sfx.Play(g.sfx.squeak, front, 0.22f, 0.6f, 0.08f);
            Fx.Dust(front, 2, 0.5f);
            CameraShake.Kick(-1.6f, -hit.side * 1.4f, 0f, 1.5f);
            if (g.fists && g.fists.psxView) g.fists.psxView.Kick(new Vector3(0, 0.02f, -0.12f), new Vector3(-9f, hit.side * 4f, 0f));
            // Волосяная трещинка появляется и тут же затягивается.
            if (Progress.D.wallHits[id] == 0)
            {
                _fracture = MakeFracture(at);
                _temporary = true;
                _radiusTarget = 0.42f;
                _heal = 0.55f;
            }
            _signPulse = 1f;
            if (Time.time < _nextHint || !g.Hud) return;
            _nextHint = Time.time + 3.5f;
            g.Hud.Subtitle("", weakHint, 2.6f);
        }

        void Crack(Game g, BatHit hit, Vector2 at, Vector3 front)
        {
            var d = Progress.D;
            if (d.wallHits[id] == 0 || _fracture == null || _temporary)
            {
                _fracture = MakeFracture(at);
                _temporary = false;
                _radius = 0f;
                d.wallAt[id * 2] = at.x;
                d.wallAt[id * 2 + 1] = at.y;
            }
            int before = Stage;
            d.wallHits[id] += (hit.heavy ? 2 : 1) + Mathf.Clamp(Progress.Level(need) - needLevel, 0, 2);
            int stage = Stage;
            float power = hit.heavy || hit.bat ? 1f : 0.7f;
            _bendVel += 3f * power;
            _twistVel += Mathf.Sign(at.x) * 14f * power;
            Sfx.Play(hit.bat ? g.sfx.hitBat : g.sfx.hit, front, 0.7f, 0.85f);
            Sfx.Play(g.sfx.crunch, front, 0.55f + 0.1f * stage, 0.95f - 0.06f * stage);
            Fx.Impact(front, hit.direction, power, hit.bat);
            HitStop.Do(g.balance.hitStop * (stage > before ? 1.5f : 0.8f));
            CameraShake.Add(stage > before ? 0.4f : 0.18f);
            CameraShake.Kick(1.1f * power, hit.side * 0.8f, 0f, -1f);
            _radiusTarget = StageRadius(stage);
            if (stage <= before) return;
            // Новый этап: треск, пыль и клочья краски из самих трещин.
            Sfx.Play(g.sfx.breakBurst, front, 0.35f, 0.8f + 0.1f * stage);
            foreach (var c in _fracture.cracks)
                if (c.near < _radiusTarget && Random.value < 0.09f)
                    Fx.Scraps(ToWorld(c.b) + transform.forward * 0.06f, transform.forward, 1);
            if (stage >= Stages) StartCoroutine(Collapse(g, hit));
            else Progress.Save();
        }

        Vector3 ToWorld(Vector2 p) => transform.TransformPoint(new Vector3(p.x, p.y, 0));

        // ---------------- обвал ----------------

        IEnumerator Collapse(Game g, BatHit hit)
        {
            var d = Progress.D;
            d.walls |= 1 << id;
            if (opens != WishKind.Candle && Progress.Level(opens) == 0) d.wish[(int)opens] = 1;
            Progress.Save();
            if (behind != null) foreach (var b in behind) if (b) b.SetActive(true);

            // Мгновение, когда лист уже весь в трещинах, но ещё стоит.
            _radius = _radiusTarget;
            DrawCracks();
            Vector3 center = transform.TransformPoint(0, height * 0.45f, 0);
            Sfx.Play(g.sfx.ropeStrain, center, 0.7f, 0.7f);
            _bendVel += 4f;
            yield return new WaitForSeconds(0.22f);

            _panel.gameObject.SetActive(false);
            _box.enabled = false;
            if (sign) sign.gameObject.SetActive(false);
            Vector3 push = Vector3.ProjectOnPlane(hit.direction, Vector3.up).normalized;
            if (Vector3.Dot(push, -transform.forward) < 0.3f) push = -transform.forward;
            var cc = g.player ? g.player.GetComponent<CharacterController>() : null;
            var moving = new List<(Rigidbody rb, Fracture.Shard shard)>();
            foreach (var s in _fracture.shards)
            {
                var go = MakeShard(s);
                if (Fringe(s)) continue;
                // Лист уже разошёлся по швам: куски чуть сдвинуты и повёрнуты, между ними щели.
                go.transform.localScale = new Vector3(0.982f, 0.982f, 1f);
                go.transform.localPosition += new Vector3(0, 0, Random.Range(-0.05f, 0.012f));
                go.transform.localRotation = Quaternion.Euler(Random.Range(-2.5f, 2.5f), Random.Range(-2.5f, 2.5f), Random.Range(-1f, 1f));
                var col = go.AddComponent<MeshCollider>();
                col.convex = true;
                col.sharedMesh = go.GetComponent<MeshFilter>().sharedMesh;
                if (cc) Physics.IgnoreCollision(cc, col);
                go.layer = 2; // удары и взгляд проходят сквозь картон
                var rb = go.AddComponent<Rigidbody>();
                rb.mass = 0.7f;
                rb.linearDamping = 0.9f;   // картон: лёгкий и парусит
                rb.angularDamping = 0.6f;
                rb.isKinematic = true;
                moving.Add((rb, s));
            }
            Braces(cc);

            HitStop.Do(0.09f, 0.32f, 0.75f);
            CameraShake.Add(0.75f);
            CameraShake.Kick(2.5f, 0, hit.side * 2f, -5f);
            Sfx.Duck(0.8f, 0.3f, 0.8f);
            Sfx.Play(g.sfx.breakBoom, center, 1f, 0.8f, 0.02f);
            Sfx.Play(g.sfx.breakBurst, center, 0.9f, 0.75f);
            Sfx.PlayDelayed(g.sfx.crunch, center, 0.18f, 0.8f, 0.7f);
            Sfx.PlayDelayed(g.sfx.rattle, center, 0.5f, 0.6f, 0.8f);
            Fx.Burst(ToWorld(new Vector2(Progress.D.wallAt[id * 2], Progress.D.wallAt[id * 2 + 1])), push, 1.5f);
            g.candy.Burst(center - push * 0.3f, g.ScaleCandy(reward), 14, 4.2f, -push * 0.7f);
            g.spots.OpenUnlocked();

            // Волна от места удара: ближние куски вышибает внутрь, дальние складываются следом.
            moving.Sort((a, b) => a.shard.distance.CompareTo(b.shard.distance));
            float time = 0f;
            int next = 0;
            while (next < moving.Count)
            {
                while (next < moving.Count && moving[next].shard.distance * 0.13f <= time)
                {
                    var (rb, s) = moving[next++];
                    if (!rb) continue;
                    float near = 1f / (1f + s.distance * 0.9f);
                    rb.isKinematic = false;
                    Vector3 lift = Vector3.up * Random.Range(0.4f, 1.8f) * near;
                    rb.linearVelocity = push * (1.3f + 6.5f * near) + lift + transform.right * (s.center.x * Random.Range(0.1f, 0.5f));
                    // Верхние куски опрокидываются назад, как падающий лист.
                    rb.angularVelocity = transform.right * -(0.8f + s.center.y * 0.5f) + Random.insideUnitSphere * 2.6f * (0.4f + near);
                    if (next % 4 == 0)
                    {
                        Fx.Dust(ToWorld(s.center), 3, 1.2f);
                        Fx.TearOff(ToWorld(s.center), push, 1);
                    }
                }
                time += Time.deltaTime;
                yield return null;
            }
            Fx.Dust(transform.TransformPoint(-1f, 0.15f, -0.5f), 10, 2f);
            Fx.Dust(transform.TransformPoint(1f, 0.15f, -0.5f), 10, 2f);
            Sfx.PlayDelayed(g.sfx.cheer, center, 0.7f, 0.35f, 1f);
            yield return new WaitForSeconds(2.4f);

            // Куски комкаются и исчезают, несколько плоских остаются лежать.
            int keep = 6;
            foreach (var (rb, s) in moving)
            {
                if (!rb) continue;
                if (keep > 0 && rb.position.y < 0.25f && s.outline.Length > 8)
                {
                    keep--;
                    Destroy(rb.GetComponent<Collider>());
                    Destroy(rb);
                    continue;
                }
                StartCoroutine(Crumple(rb.gameObject));
                yield return new WaitForSeconds(0.05f);
            }
        }

        IEnumerator Crumple(GameObject go)
        {
            var t = go.transform;
            Destroy(go.GetComponent<Rigidbody>());
            Destroy(go.GetComponent<Collider>());
            Vector3 p = t.position;
            Quaternion q = t.rotation;
            for (float k = 0; k < 1f; k += Time.deltaTime / 0.35f)
            {
                t.localScale = Vector3.one * (1f - Ease.InCubic(k));
                t.SetPositionAndRotation(p + Vector3.up * 0.15f * Ease.OutCubic(k), q * Quaternion.Euler(0, 0, 160f * k * k));
                yield return null;
            }
            Fx.Scraps(p, Vector3.up, 2);
            go.SetActive(false);
        }

        GameObject MakeShard(Fracture.Shard s)
        {
            var go = new GameObject("Shard");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(s.center.x, s.center.y, 0);
            var mesh = Fracture.Slab(s.outline, s.center, depth, UvAt, "Shard");
            _meshes.Add(mesh);
            AddMesh(go, mesh, mural, cardboard);
            _debris.Add(go);
            return go;
        }

        /// <summary>Рейки, которые держали лист сзади: падают вслед за ним.</summary>
        void Braces(CharacterController cc)
        {
            float w = width / 2f;
            void Lath(Vector3 pos, Vector3 size, float roll)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                go.name = "Lath";
                go.layer = 2;
                go.transform.SetParent(transform, false);
                go.transform.localPosition = pos;
                go.transform.localRotation = Quaternion.Euler(0, 0, roll);
                go.transform.localScale = size;
                go.GetComponent<Renderer>().sharedMaterial = WorldStyle.Resolve(wood);
                if (cc) Physics.IgnoreCollision(cc, go.GetComponent<Collider>());
                var rb = go.AddComponent<Rigidbody>();
                rb.mass = 2f;
                rb.linearVelocity = -transform.forward * Random.Range(0.5f, 1.4f);
                rb.angularVelocity = transform.right * -Random.Range(0.5f, 1.1f) + transform.forward * Random.Range(-0.5f, 0.5f);
                _debris.Add(go);
            }
            Lath(new Vector3(-w * 0.55f, height * 0.48f, -0.22f), new Vector3(0.09f, height * 0.94f, 0.05f), 0);
            Lath(new Vector3(w * 0.55f, height * 0.48f, -0.22f), new Vector3(0.09f, height * 0.94f, 0.05f), 0);
            Lath(new Vector3(0, height * 0.62f, -0.30f), new Vector3(width * 0.8f, 0.09f, 0.05f), 0);
            Lath(new Vector3(0, height * 0.35f, -0.38f), new Vector3(width * 0.7f, 0.09f, 0.05f), 32f);
        }

        void ClearDebris()
        {
            foreach (var g in _debris) if (g) Destroy(g);
            _debris.Clear();
            foreach (var m in _meshes) if (m) Destroy(m);
            _meshes.Clear();
        }

        void OnDestroy()
        {
            ClearDebris();
            if (_panelMesh) Destroy(_panelMesh);
            if (_crackMesh) Destroy(_crackMesh);
            if (_signTex) Destroy(_signTex);
        }

        // ---------------- трещины ----------------

        void Update()
        {
            if (!_built || Broken && !_panel.gameObject.activeSelf) return;
            float dt = Mathf.Min(Time.deltaTime, 0.04f);
            if (dt > 0f)
            {
                _bendVel += (-520f * _bend - 13f * _bendVel) * dt;
                _bend += _bendVel * dt;
                _twistVel += (-420f * _twist - 11f * _twistVel) * dt;
                _twist += _twistVel * dt;
                // Лист закреплён снизу: верх уходит назад и возвращается.
                _panel.localRotation = Quaternion.Euler(-Mathf.Clamp(_bend * 14f, -5f, 5f), Mathf.Clamp(_twist, -2f, 2f), 0);
            }
            if (_heal > 0f && (_heal -= dt) <= 0f && _temporary) _radiusTarget = 0f;
            if (!Mathf.Approximately(_radius, _radiusTarget))
            {
                float speed = _radiusTarget > _radius ? Mathf.Max(4f, (_radiusTarget - _radius) * 16f) : 0.55f;
                _radius = Mathf.MoveTowards(_radius, _radiusTarget, speed * dt);
                DrawCracks();
            }
            if (sign && sign.gameObject.activeSelf)
            {
                if (_signShown != Progress.Level(need)) RefreshSign();
                _signPulse = Mathf.MoveTowards(_signPulse, 0f, dt * 1.6f);
                float beat = _signPulse * Mathf.Sin(_signPulse * 24f);
                sign.transform.localScale = _signScale * (1f + 0.16f * _signPulse);
                sign.transform.localRotation = Quaternion.Euler(0, 0, -4f + beat * 7f);
            }
        }

        static readonly List<Vector3> V = new();
        static readonly List<int> Light = new(), Dark = new();

        void DrawCracks()
        {
            V.Clear();
            Light.Clear();
            Dark.Clear();
            float w = width / 2f;
            // Шов по краю: видно, что это отдельный лист, прибитый к стене.
            Ribbon(new Vector2(-w, 0), new Vector2(-w, height), 0.02f, 0.02f, 0.004f, Dark);
            Ribbon(new Vector2(w, 0), new Vector2(w, height), 0.02f, 0.02f, 0.004f, Dark);
            Ribbon(new Vector2(-w, height), new Vector2(w, height), 0.02f, 0.02f, 0.004f, Dark);
            if (_fracture != null && _radius > 0.01f)
            {
                float grown = Mathf.Clamp01(_radius / (FullRadius * 0.7f));
                foreach (var c in _fracture.cracks)
                {
                    if (c.near >= _radius) break;
                    Vector2 b = c.b;
                    float far = c.far;
                    if (far > _radius)
                    {
                        b = Vector2.Lerp(c.a, c.b, (_radius - c.near) / Mathf.Max(0.001f, c.far - c.near));
                        far = _radius;
                    }
                    float Thick(float dist) => (Mathf.Lerp(0.007f, 0.022f, grown) * Mathf.Lerp(1.5f, 0.25f, dist / _radius) + 0.004f) * (0.65f + 0.7f * Mathf.Repeat(dist * 7.31f, 1f));
                    float ta = Thick(c.near), tb = Thick(far);
                    if (!_temporary) Ribbon(c.a, b, ta * 2.3f, tb * 2.1f, 0.003f, Light);
                    Ribbon(c.a, b, ta, tb, 0.006f, Dark);
                }
            }
            _crackMesh.Clear();
            _crackMesh.SetVertices(V);
            _crackMesh.subMeshCount = 2;
            _crackMesh.SetTriangles(Light, 0);
            _crackMesh.SetTriangles(Dark, 1);
            _crackMesh.RecalculateNormals();
            _crackMesh.RecalculateBounds();
        }

        static void Ribbon(Vector2 a, Vector2 b, float wa, float wb, float z, List<int> tris)
        {
            Vector2 d = b - a;
            float len = d.magnitude;
            if (len < 1e-4f) return;
            d /= len;
            Vector2 n = Vector2.Perpendicular(d);
            a -= d * wa * 0.4f;
            b += d * wb * 0.4f;
            int s = V.Count;
            V.Add(P(a - n * wa * 0.5f, z)); V.Add(P(b - n * wb * 0.5f, z)); V.Add(P(b + n * wb * 0.5f, z)); V.Add(P(a + n * wa * 0.5f, z));
            tris.Add(s); tris.Add(s + 1); tris.Add(s + 2);
            tris.Add(s); tris.Add(s + 2); tris.Add(s + 3);
        }
        static Vector3 P(Vector2 p, float z) => new(p.x, p.y, z);

        // ---------------- рисунок с требованием ----------------

        /// <summary>Детский рисунок на стене: сколько кулаков (или бит) нужно и сколько уже есть. Закрашенные — есть.</summary>
        void RefreshSign()
        {
            _signShown = Progress.Level(need);
            if (!sign) return;
            const int h = 160;
            int n = Mathf.Max(1, needLevel), w = n * 140 + 40;
            if (!_signTex || _signTex.width != w)
            {
                if (_signTex) Destroy(_signTex);
                _signTex = new Texture2D(w, h, TextureFormat.RGBA32, true) { name = "WallSign", hideFlags = HideFlags.DontSave, wrapMode = TextureWrapMode.Clamp };
            }
            Color paper = new(1f, 0.965f, 0.86f), ink = new(0.24f, 0.16f, 0.36f), empty = new(0.86f, 0.82f, 0.76f);
            Color[] fills = { new(1f, 0.36f, 0.55f), new(1f, 0.66f, 0.16f), new(0.25f, 0.72f, 0.95f) };
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float grain = Mathf.PerlinNoise(x * 0.12f, y * 0.12f) * 0.05f;
                    Color c = paper * (1f - grain);
                    int edge = Mathf.Min(Mathf.Min(x, w - 1 - x), Mathf.Min(y, h - 1 - y));
                    if (edge is >= 7 and < 12) c = new Color(1f, 0.55f, 0.62f);
                    int i = (x - 20) / 140;
                    if (x >= 20 && i < n)
                    {
                        bool have = i < _signShown;
                        // Карандаш: контур и штриховка чуть гуляют.
                        float gx = ((x - 20 - i * 140) / 70f - 1f) * 1.08f + Mathf.Sin(y * 0.21f + i) * 0.012f, gy = (y / 80f - 1f) * 1.2f + Mathf.Sin(x * 0.19f) * 0.012f;
                        float a = WishScreen.WishGlyph(need, gx, gy), around = 0f;
                        for (int k = 0; k < 8; k++)
                        {
                            float an = k * Mathf.PI / 4f;
                            around = Mathf.Max(around, WishScreen.WishGlyph(need, gx + Mathf.Cos(an) * 0.09f, gy + Mathf.Sin(an) * 0.09f));
                        }
                        c = Color.Lerp(c, ink, around);
                        float hatch = (x + y) % 9 < 7 ? 1f : 0.86f;
                        Color fill = have ? fills[i % fills.Length] : empty;
                        c = Color.Lerp(c, new Color(fill.r * hatch, fill.g * hatch, fill.b * hatch), a);
                    }
                    c.a = 1f;
                    px[y * w + x] = c;
                }
            _signTex.SetPixels(px);
            _signTex.Apply(true, false);
            var block = new MaterialPropertyBlock();
            block.SetTexture("_BaseMap", _signTex);
            sign.SetPropertyBlock(block);
        }
    }
}
