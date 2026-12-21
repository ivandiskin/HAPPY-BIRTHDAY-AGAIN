using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace HBA
{
    /// <summary>Торт со свечами. Свечей столько, сколько тебе лет. Днём это таймер: свечи сгорают по очереди,
    /// последняя гаснет — наступает ночь. Ночью мама приносит торт с новыми свечами, их надо задуть.</summary>
    public class CandleCake : Interactable
    {
        [Tooltip("Верх торта: сюда встают свечи.")]
        public Transform top;
        public float topRadius = 0.12f;
        public Light glow;

        class Candle
        {
            public Transform root, wax, flame;
            public float burn; // 0 — целая, 1 — догорела
            public bool lit;
        }

        readonly List<Candle> _candles = new();
        float _secondsEach;
        int _current;

        public int Count => _candles.Count;
        public int Current => _current;
        public bool Burning { get; private set; }
        public bool BurnedOut { get; private set; }
        public bool Blown { get; private set; }
        public float CurrentBurn => _current < _candles.Count ? _candles[_current].burn : 1f;
        /// <summary>Сколько секунд дня осталось.</summary>
        public float SecondsLeft => Burning ? (_candles.Count - _current - CurrentBurn) * _secondsEach : 0f;
        public bool IsLit(int i) => i < _candles.Count && _candles[i].lit;
        public float BurnOf(int i) => i < _candles.Count ? _candles[i].burn : 1f;

        public override string Prompt => "Задуть свечи";
        public override bool CanInteract
        {
            get
            {
                var g = Game.I;
                return g && g.Phase == Phase.Night && !Blown && !g.UiBlocksInput;
            }
        }
        public override string BlockedPrompt => null;
        public override void Interact() => Game.I.RequestBlow();

        /// <summary>Новый торт: n целых горящих свечей.</summary>
        public void Setup(int n)
        {
            foreach (var c in _candles) if (c.root) Destroy(c.root.gameObject);
            _candles.Clear();
            var kit = Game.I.kit;
            int outer = Mathf.Min(n, 12);
            int inner = Mathf.Min(n - outer, 8);
            int core = n - outer - inner;
            for (int i = 0; i < n; i++)
            {
                Vector3 p;
                if (i < outer) p = Ring(i, outer, topRadius * 0.85f);
                else if (i < outer + inner) p = Ring(i - outer, inner, topRadius * 0.5f);
                else p = Ring(i - outer - inner, Mathf.Max(1, core), core == 1 ? 0 : topRadius * 0.2f);
                _candles.Add(MakeCandle(p, kit.candleColors[i % kit.candleColors.Length], kit));
            }
            Burning = BurnedOut = Blown = false;
            _current = 0;
            UpdateGlow();
        }

        static Vector3 Ring(int i, int n, float r)
        {
            float a = i * Mathf.PI * 2f / n + 0.3f;
            return new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r);
        }

        Candle MakeCandle(Vector3 local, Color color, WorldKit kit)
        {
            var c = new Candle { lit = true };
            c.root = new GameObject("Candle").transform;
            c.root.SetParent(top, false);
            c.root.localPosition = local;
            var wax = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(wax.GetComponent<Collider>());
            wax.transform.SetParent(c.root, false);
            var r = wax.GetComponent<Renderer>();
            r.sharedMaterial = kit.wax;
            var mpb = new MaterialPropertyBlock();
            mpb.SetColor("_BaseColor", color);
            r.SetPropertyBlock(mpb);
            c.wax = wax.transform;
            var flame = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(flame.GetComponent<Collider>());
            flame.transform.SetParent(c.root, false);
            flame.GetComponent<Renderer>().sharedMaterial = kit.flame;
            c.flame = flame.transform;
            SetHeight(c, 1f);
            return c;
        }

        static void SetHeight(Candle c, float k)
        {
            float h = Mathf.Lerp(0.012f, 0.085f, k);
            c.wax.localScale = new Vector3(0.012f, h / 2f, 0.012f);
            c.wax.localPosition = new Vector3(0, h / 2f, 0);
            c.flame.localPosition = new Vector3(0, h + 0.012f, 0);
        }

        public void StartBurning(float secondsEach)
        {
            _secondsEach = Mathf.Max(0.5f, secondsEach);
            _current = 0;
            Burning = true;
            BurnedOut = false;
        }

        /// <summary>Ночь: на торт ставят новые свечи, все горят.</summary>
        public void Relight()
        {
            Burning = false;
            BurnedOut = false;
            Blown = false;
            foreach (var c in _candles)
            {
                c.burn = 0;
                c.lit = true;
                c.flame.gameObject.SetActive(true);
                SetHeight(c, 1f);
            }
            UpdateGlow();
            var g = Game.I;
            if (g && g.sfx) Sfx.Play(g.sfx.candleLight, top.position, 0.6f);
        }

        /// <summary>Задуть: огоньки гаснут волной от ближнего края, дымок.</summary>
        public IEnumerator BlowOut()
        {
            Blown = true;
            var g = Game.I;
            if (g && g.sfx) Sfx.Play(g.sfx.blow, top.position, 1f);
            float each = Mathf.Clamp(0.9f / Mathf.Max(1, _candles.Count), 0.02f, 0.12f);
            foreach (var c in _candles)
            {
                if (!c.lit) continue;
                c.lit = false;
                c.flame.gameObject.SetActive(false);
                Fx.Smoke(c.flame.position, 3, 0.25f);
                UpdateGlow();
                yield return new WaitForSeconds(each);
            }
            yield return new WaitForSeconds(0.4f);
        }

        public void PlaceOn(Transform anchor)
        {
            transform.SetParent(anchor, false);
            transform.localPosition = Vector3.zero;
            transform.localRotation = Quaternion.identity;
        }

        void Update()
        {
            float t = Time.time;
            for (int i = 0; i < _candles.Count; i++)
            {
                var c = _candles[i];
                if (!c.lit) continue;
                float f = 1f + Mathf.Sin(t * 17f + i * 1.7f) * 0.12f + Mathf.Sin(t * 29f + i) * 0.06f;
                c.flame.localScale = new Vector3(0.011f, 0.022f * f, 0.011f);
            }
            if (!Burning) return;
            if (_current >= _candles.Count) { Burning = false; BurnedOut = true; return; }
            var cur = _candles[_current];
            cur.burn += Time.deltaTime / _secondsEach;
            SetHeight(cur, 1f - cur.burn);
            if (cur.burn >= 1f)
            {
                cur.burn = 1f;
                cur.lit = false;
                cur.flame.gameObject.SetActive(false);
                Fx.Smoke(cur.flame.position, 4, 0.3f);
                _current++;
                UpdateGlow();
                Game.I?.OnCandleOut(_current, _candles.Count);
                if (_current >= _candles.Count) { Burning = false; BurnedOut = true; }
            }
        }

        void UpdateGlow()
        {
            if (!glow) return;
            int lit = 0;
            foreach (var c in _candles) if (c.lit) lit++;
            glow.intensity = Mathf.Lerp(0f, 2.2f, Mathf.Clamp01(lit / 6f));
            glow.enabled = lit > 0;
        }
    }
}
