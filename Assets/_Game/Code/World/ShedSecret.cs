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


        Transform _shed, _swing;
        Quaternion _closed;
        Light _lamp;
        LineRenderer _rope;




        Phase _phase;
        bool _open, _moving, _loot;
        float _door;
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
            // Keep the shed as a non-narrative daily candy stash.
            BuildLlama(g, root);
            _lamp = NewLight("Lamp", root, new Vector3(0f, 1.5f, 0.1f), new Color(1f, 0.68f, 0.36f), 1.8f, 0f);
            _lamp.enabled = false;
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
            if (!_loot || !g || !g.candy || g.Phase != Phase.Day) return;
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

        }

        void NewDay()
        {
            _day = Progress.D.day;
            _loot = true;

            CloseInstant();

        }

        void Update()
        {
            var g = Game.I;
            if (!g || !_shed) return;
            if (Progress.D.day != _day || (g.Phase == Phase.Morning && _phase != Phase.Morning)) NewDay();
            else if (g.Phase == Phase.Wishing && _phase != Phase.Wishing) CloseInstant(); // экран чёрный: к финалу сарай закрыт
            _phase = g.Phase;
            if (_open && !_moving && g.Phase == Phase.Day) Spill(g);
            if (_open || _moving)
            {
                float t = Time.time;
                _swing.localRotation = Quaternion.Euler(Mathf.Sin(t * 0.9f) * 2.2f, 0f, Mathf.Sin(t * 1.3f + 1f) * 1.6f);
                _lamp.intensity = 1.1f * _door;
            }
        }

    }
}
