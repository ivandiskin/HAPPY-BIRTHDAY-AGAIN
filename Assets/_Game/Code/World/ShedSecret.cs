using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;

namespace HBA
{
    /// <summary>Сарай во дворе. [E] — открыть или закрыть дверь. Внутри горсть конфет раз в день, детский рисунок на стене
    /// и старая лама на верёвке. Ночью из закрытого сарая тихо стучат, а если открыть — у ламы загораются глаза.
    /// Содержимое собирается кодом, координаты — от корня GardenShed (дверь смотрит в +Z).</summary>
    public class ShedSecret : Interactable
    {
        const float OpenAngle = 108f, SwingTime = 1.1f, RopeLength = 0.56f;
        static readonly Vector3 HangPoint = new(0.17f, 1.98f, -0.17f), StashPoint = new(0f, 0.55f, 0.25f);
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        Transform _shed, _swing;
        Quaternion _closed;
        Light _lamp;
        LineRenderer _rope;
        MeshRenderer _drawing;
        GameObject _eyes;
        Material _eyeMat;
        MaterialPropertyBlock _mpb;
        Phase _phase;
        bool _open, _moving, _loot;
        float _door, _eyesAt, _knockIn = 8f;
        int _day = -1;

        public static void Create(Game g)
        {
            if (!g || !g.stalker || !g.stalker.body) return;
            var shed = GameObject.Find("GardenShed");
            if (!shed) return;
            Transform door = null;
            foreach (var t in shed.GetComponentsInChildren<Transform>(true))
                if (t.name == "Door") { door = t; break; }
            if (!door || door.GetComponent<ShedSecret>()) return;
            door.gameObject.AddComponent<ShedSecret>().Build(g, shed.transform);
        }

        public override string Prompt => _open ? "закрыть сарай"
            : Game.I && Game.I.Phase == Phase.Night ? "заглянуть в сарай" : "открыть сарай";

        public override bool CanInteract
        {
            get
            {
                var g = Game.I;
                return _shed && !_moving && g && g.Phase is Phase.Morning or Phase.Day or Phase.Night;
            }
        }

        public override void Interact()
        {
            if (CanInteract) StartCoroutine(Swing(!_open));
        }

        // ---------- содержимое ----------

        void Build(Game g, Transform shed)
        {
            _shed = shed;
            _closed = Quaternion.Inverse(shed.rotation) * transform.rotation;
            var root = new GameObject("ShedContent").transform;
            root.SetParent(shed, false);
            // Story drawing removed; the shed and its physical interaction are retained.
            BuildLlama(g, root);
            _lamp = NewLight("Lamp", root, new Vector3(0f, 1.5f, 0.1f), new Color(1f, 0.68f, 0.36f), 1.8f, 0f);
            _lamp.enabled = false;
        }

        void BuildDrawing(Transform root)
        {
            Material mat = null;
            foreach (var r in _shed.GetComponentsInChildren<MeshRenderer>(true))
                if (r.name == "Shell") { mat = r.sharedMaterial; break; }
            if (!mat) return;

            // Точно на заднюю стену, чуть перед досками.
            var at = new Vector3(-0.35f, 0.98f, -0.54f);
            Vector3 from = root.TransformPoint(new Vector3(at.x, at.y, 0.1f));
            if (Physics.Raycast(from, -root.forward, out var hit, 1.2f, ~0, QueryTriggerInteraction.Ignore) && hit.collider.transform.IsChildOf(_shed))
                at.z = root.InverseTransformPoint(hit.point).z + 0.015f;

            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "Drawing";
            Destroy(quad.GetComponent<Collider>());
            quad.transform.SetParent(root, false);
            quad.transform.localPosition = at;
            quad.transform.localRotation = Quaternion.Euler(0f, 180f, 4f);
            _drawing = quad.GetComponent<MeshRenderer>();
            _drawing.sharedMaterial = mat; // материал сарая, картинка — через MaterialPropertyBlock
            _drawing.shadowCastingMode = ShadowCastingMode.Off;
        }

        void ShowDrawing()
        {
            if (!_drawing) return;
            var tex = MemoryArt.Drawing(Dread.Stage);
            _drawing.enabled = tex;
            if (!tex) return;
            _mpb ??= new MaterialPropertyBlock();
            _mpb.SetTexture("_BaseMap", tex);
            _mpb.SetTexture("_MainTex", tex);
            _mpb.SetColor(BaseColor, Color.white);
            _drawing.SetPropertyBlock(_mpb);
            _drawing.transform.localScale = new Vector3(0.42f, 0.42f * tex.height / tex.width, 1f);
        }

        /// <summary>Старая лама: копия ночной, меньше и выцветшая. Качается вместе с верёвкой вокруг точки под крышей.</summary>
        void BuildLlama(Game g, Transform root)
        {
            _swing = new GameObject("OldLlama").transform;
            _swing.SetParent(root, false);
            _swing.localPosition = HangPoint;

            var body = Instantiate(g.stalker.body.gameObject, _swing).transform;
            body.name = "Body";
            body.gameObject.SetActive(true);
            body.localPosition = Vector3.down * RopeLength;
            body.localRotation = Quaternion.Euler(0f, 90f, 0f); // модель смотрит в −X, дверь — в +Z
            body.localScale = g.stalker.body.localScale * 0.6f;
            foreach (var c in body.GetComponentsInChildren<Collider>(true)) Destroy(c);

            var faded = new MaterialPropertyBlock();
            foreach (var r in body.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (!mats[i] || !mats[i].HasProperty(BaseColor)) continue;
                    Color c = mats[i].GetColor(BaseColor);
                    float grey = c.grayscale;
                    c = Color.Lerp(c, new Color(grey, grey * 0.94f, grey * 0.9f), 0.55f) * 0.7f;
                    c.a = 1f;
                    faded.SetColor(BaseColor, c);
                    r.SetPropertyBlock(faded, i);
                }
            }

            _rope = new GameObject("Rope").AddComponent<LineRenderer>();
            _rope.transform.SetParent(_swing, false);
            _rope.useWorldSpace = false;
            _rope.positionCount = 2;
            _rope.SetPosition(0, Vector3.zero);
            _rope.SetPosition(1, Vector3.down * RopeLength);
            _rope.widthMultiplier = 0.016f;
            _rope.textureMode = LineTextureMode.Tile;
            _rope.shadowCastingMode = ShadowCastingMode.Off;
            _rope.enabled = false;

            _eyes = new GameObject("Eyes");
            _eyes.transform.SetParent(body, false);
            _eyeMat = RedEyes.CreateMaterial();
            RedEyes.Pair(_eyes.transform, new Vector3(-0.335f, -0.11f, 0.07f), new Vector3(-0.335f, -0.11f, -0.07f), 0.055f, _eyeMat);
            NewLight("EyeGlow", _eyes.transform, new Vector3(-0.5f, -0.12f, 0f), new Color(1f, 0.06f, 0.03f), 1.1f, 0.6f);
            _eyes.SetActive(false);
        }

        static Light NewLight(string name, Transform parent, Vector3 at, Color color, float range, float intensity)
        {
            var l = new GameObject(name).AddComponent<Light>();
            l.transform.SetParent(parent, false);
            l.transform.localPosition = at;
            l.type = LightType.Point;
            l.color = color;
            l.range = range;
            l.intensity = intensity;
            l.shadows = LightShadows.None;
            return l;
        }

        // ---------- дверь ----------

        void SetDoor(float open)
        {
            _door = open;
            transform.rotation = _shed.rotation * Quaternion.AngleAxis(OpenAngle * open, Vector3.up) * _closed;
        }

        IEnumerator Swing(bool open)
        {
            _moving = true;
            _open = open;
            var g = Game.I;
            Vector3 at = transform.position + Vector3.up * 0.7f;
            if (g && g.sfx)
            {
                if (open) Sfx.Play(g.sfx.thud, at, 0.2f, 1.6f); // щеколда
                Sfx.Play(g.sfx.creak, at, 0.6f, open ? 0.75f : 0.9f);
            }
            if (open)
            {
                // материал верёвки появляется уже после загрузки сцены (RopeBeamLook)
                if (g && g.stalker && g.stalker.rope) _rope.sharedMaterial = g.stalker.rope.sharedMaterial;
                _rope.enabled = _rope.sharedMaterial;
                _lamp.enabled = true;
                _eyesAt = Time.time + SwingTime + 0.6f;
            }
            float from = _door, to = open ? 1f : 0f;
            for (float t = 0f; t < SwingTime; t += Time.deltaTime)
            {
                SetDoor(Mathf.Lerp(from, to, Ease.InOutCubic(t / SwingTime)));
                if (open && t > SwingTime * 0.6f) Spill(g);
                yield return null;
            }
            SetDoor(to);
            if (open) Spill(g);
            else
            {
                _lamp.enabled = false;
                if (g && g.sfx) Sfx.Play(g.sfx.thud, at, 0.4f, 0.8f);
            }
            _moving = false;
        }

        /// <summary>Первый раз за день из двери высыпается горсть конфет.</summary>
        void Spill(Game g)
        {
            if (!_loot || !g || !g.candy) return;
            _loot = false;
            Vector3 at = _shed.TransformPoint(StashPoint);
            g.candy.Burst(at, 3 + Mathf.Min(Progress.D.day, 9), 6, 2.2f, _shed.forward * 1.5f);
            if (g.sfx) Sfx.Play(g.sfx.candySpill, at, 0.45f);
        }

        void CloseInstant()
        {
            StopAllCoroutines();
            _moving = _open = false;
            SetDoor(0f);
            _lamp.enabled = false;
            _eyes.SetActive(false);
        }

        void NewDay()
        {
            _day = Progress.D.day;
            _loot = true;
            _knockIn = Random.Range(6f, 11f);
            CloseInstant();
            ShowDrawing();
        }

        void Update()
        {
            var g = Game.I;
            if (!g || !_shed) return;
            if (Progress.D.day != _day || (g.Phase == Phase.Morning && _phase != Phase.Morning)) NewDay();
            else if (g.Phase == Phase.Wishing && _phase != Phase.Wishing) CloseInstant(); // экран чёрный: к финалу сарай закрыт
            bool night = g.Phase == Phase.Night;
            if (night && _phase != Phase.Night) _eyesAt = Time.time + 1.5f; // дверь могли оставить открытой с вечера
            _phase = g.Phase;

            bool eyes = _open && night && Time.time >= _eyesAt;
            if (_eyes.activeSelf != eyes)
            {
                _eyes.SetActive(eyes);
                if (eyes && g.sfx) Sfx.Play(g.sfx.squeak, _swing.position, 0.3f, 0.6f);
            }
            if (_open || _moving)
            {
                float t = Time.time;
                _swing.localRotation = Quaternion.Euler(Mathf.Sin(t * 0.9f) * 2.2f, 0f, Mathf.Sin(t * 1.3f + 1f) * 1.6f);
                float flicker = night ? Mathf.Lerp(0.55f, 1f, Mathf.PerlinNoise(t * 7f, 0.3f)) : 1f;
                _lamp.intensity = 1.1f * _door * flicker * (eyes ? 0.4f : 1f);
            }
            else if (night && !g.Cinematic && g.sfx)
            {
                _knockIn -= Time.deltaTime;
                if (_knockIn > 0f) return;
                _knockIn = Random.Range(11f, 20f);
                for (int i = 0; i < 3; i++)
                    Sfx.PlayDelayed(g.sfx.thud, transform.position + Vector3.up * 0.7f, i * 0.3f, 0.3f, 0.7f, 0.04f);
            }
        }

        void OnDestroy() { if (_eyeMat) Destroy(_eyeMat); }
    }
}
