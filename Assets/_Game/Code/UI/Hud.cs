using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace HBA
{
    /// <summary>Экран: только счётчик конфет, короткие фразы мамы и подсказка у кровати.
    /// Таймера на экране нет — время читается по свечам во дворе. Собирается кодом.</summary>
    public class Hud : MonoBehaviour
    {
        static readonly Color Cream = new(1f, 0.97f, 0.9f);
        static readonly Color Pink = new(1f, 0.55f, 0.75f);

        Game _g;
        Canvas _canvas;
        Text _candy, _prompt, _subtitle, _big, _mask;
        Image _fade, _flash, _cross, _candyIcon, _barTop, _barBottom;
        readonly Image[] _found = new Image[5];
        Image _tooth;
        float _subtitleUntil, _candyPulse, _hitPulse, _flashA, _letterbox, _letterboxTarget, _nextLie, _lieUntil;
        int _lie;
        Color _hitColor = Color.white;
        int _shownCandy = -1;
        GameObject _title;

        // Счётчик конфет: табличка, конфеты, летящие к ней, и «+N» рядом.
        sealed class Flying
        {
            public Image img;
            public Vector2 from, mid;
            public float t, spin;
            public int value;
            public bool gold;
        }
        const float FlyTime = 0.42f;
        static readonly Color Plum = new(0.25f, 0.13f, 0.27f, 0.93f);
        static readonly Color GoldTint = new(1f, 0.82f, 0.25f);
        readonly List<Flying> _flying = new();
        RectTransform _counter;
        Image _plate, _plateEdge;
        Text _gain;
        int _pending, _gainSum;
        float _gainUntil, _goldPulse;
        bool _gainGold, _skinned;

        public static Hud Create(Game g)
        {
            var c = Ui.Canvas("HUD", 10, g.transform);
            var h = c.gameObject.AddComponent<Hud>();
            h._g = g;
            h._canvas = c;
            h.Build();
            return h;
        }

        static Sprite _dot;
        static Sprite CreateCrosshair()
        {
            if (_dot) return _dot;
            const int size = 48;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.name = "Round crosshair";
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            var pixels = new Color[size * size];
            for(int y=0;y<size;y++)
                for(int x=0;x<size;x++)
                {
                    float d = Vector2.Distance(new Vector2(x+0.5f,y+0.5f), new Vector2(size/2f,size/2f));
                    float alpha = Mathf.Clamp01(23f-d);
                    float white = Mathf.Clamp01(18.5f-d);
                    var c = Color.Lerp(new Color(0.07f,0.035f,0.10f,0.9f), Color.white, white);
                    c.a *= alpha;
                    pixels[y*size+x]=c;
                }
            tex.SetPixels(pixels); tex.Apply(false,true);
            _dot = Sprite.Create(tex, new Rect(0,0,size,size), new Vector2(0.5f,0.5f), size);
            return _dot;
        }


        void Build()
        {
            var root = _canvas.transform;
            _cross = Ui.Box(root, Color.white, "Cross");
            _cross.sprite = CreateCrosshair();
            _cross.rectTransform.anchorMin = _cross.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            _cross.rectTransform.anchoredPosition = Vector2.zero;
            _cross.rectTransform.sizeDelta = new Vector2(10, 10);

            var cr = _counter = Ui.Rect("Candy", root, new Vector2(1, 1), new Vector2(-181, -80), new Vector2(290, 104));
            _plateEdge = Ui.Box(cr, Pink, "PlateEdge");
            Ui.Stretch(_plateEdge.rectTransform, -5);
            _plate = Ui.Box(cr, Plum, "Plate");
            Ui.Stretch(_plate.rectTransform, 0);
            _candyIcon = Ui.Box(cr, Color.white, "Icon");
            Place(_candyIcon.rectTransform, new Vector2(0, 0.5f), new Vector2(56, 0), new Vector2(100, 100));
            _candy = Ui.Label(cr, "", 66, TextAnchor.MiddleRight, Cream);
            Ui.Stretch(_candy.rectTransform, 0);
            _candy.rectTransform.offsetMin = new Vector2(108, 0);
            _candy.rectTransform.offsetMax = new Vector2(-24, 0);
            _candy.fontStyle = FontStyle.Bold;
            _candy.alignByGeometry = true; // у рукописного шрифта цифры иначе прижаты к низу таблички
            _candy.resizeTextForBestFit = true;
            _candy.resizeTextMinSize = 28;
            _candy.resizeTextMaxSize = 66;
            var gr = Ui.Rect("Gain", cr, new Vector2(0, 0.5f), new Vector2(-20, 0), new Vector2(260, 90), new Vector2(1, 0.5f));
            _gain = Ui.Label(gr, "", 58, TextAnchor.MiddleRight, Cream);
            _gain.fontStyle = FontStyle.Bold;
            _gain.alignByGeometry = true;
            Ui.Stretch(_gain.rectTransform, 0);
            var go = _gain.gameObject.AddComponent<Outline>();
            go.effectColor = new Color(0.15f, 0.05f, 0.12f, 0.9f);
            go.effectDistance = new Vector2(2.5f, -2.5f);
            var co = _candy.gameObject.AddComponent<Outline>();
            co.effectColor = new Color(0.15f, 0.05f, 0.12f, 0.8f);
            co.effectDistance = new Vector2(2, -2);

            // Счётчик однажды оказывается не про конфеты (поздние стадии), а под ним — ряд найденных вещей.
            _tooth = Ui.Box(_candyIcon.transform.parent, Color.white, "Tooth");
            _tooth.sprite = MemoryIcon("tooth");
            _tooth.preserveAspect = true;
            Place(_tooth.rectTransform, new Vector2(0, 0.5f), new Vector2(56, 0), new Vector2(72, 72));
            _tooth.enabled = false;
            string[] icons = { "photo", "drawing", "card", "gift", "box" };
            for (int i = 0; i < _found.Length; i++)
            {
                _found[i] = Ui.Box(root, Color.white, "Found_" + icons[i]);
                _found[i].sprite = MemoryIcon(icons[i]);
                _found[i].preserveAspect = true;
                _found[i].enabled = false;
                Place(_found[i].rectTransform, Vector2.one, new Vector2(-68, -176), new Vector2(44, 44));
            }

            var pr = Ui.Rect("Prompt", root, new Vector2(0.5f, 0.5f), new Vector2(0, -90), new Vector2(900, 60));
            _prompt = Ui.Label(pr, "", 38, TextAnchor.MiddleCenter, Cream);
            Ui.Stretch(_prompt.rectTransform, 0);
            Ui.Shadowed(_prompt, 3);

            var sr = Ui.Rect("Subtitle", root, new Vector2(0.5f, 0), new Vector2(0, 80), new Vector2(1300, 90), new Vector2(0.5f, 0));
            _subtitle = Ui.Label(sr, "", 44, TextAnchor.MiddleCenter, Cream);
            Ui.Stretch(_subtitle.rectTransform, 0);
            var ol = _subtitle.gameObject.AddComponent<Outline>();
            ol.effectColor = new Color(0.15f, 0.05f, 0.12f, 0.9f);
            ol.effectDistance = new Vector2(2.5f, -2.5f);
            Ui.Shadowed(_subtitle, 4);

            var mr = Ui.Rect("Mask", root, new Vector2(0, 0), new Vector2(40, 36), new Vector2(700, 50), new Vector2(0, 0));
            _mask = Ui.Label(mr, "", 28, TextAnchor.LowerLeft, new Color(0.85f, 0.88f, 1f));
            Ui.Stretch(_mask.rectTransform, 0);
            Ui.Shadowed(_mask, 2);

            _barTop = Bar(root, "LetterboxTop", 1f);
            _barBottom = Bar(root, "LetterboxBottom", 0f);

            _fade = Ui.Box(root, Color.black, "Fade");
            Ui.Stretch(_fade.rectTransform, 0);
            SetFade(1);
            _flash = Ui.Box(root, new Color(1, 1, 1, 0), "Flash");
            Ui.Stretch(_flash.rectTransform, 0);

            var br = Ui.Rect("Big", root, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1600, 200));
            _big = Ui.Label(br, "", 88, TextAnchor.MiddleCenter, Cream);
            Ui.Stretch(_big.rectTransform, 0);
        }

        static void Place(RectTransform rt, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = anchor;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
        }

        static Image Bar(Transform root, string name, float side)
        {
            var b = Ui.Box(root, Color.black, name);
            b.rectTransform.anchorMin = new Vector2(0, side);
            b.rectTransform.anchorMax = new Vector2(1, side);
            b.rectTransform.pivot = new Vector2(0.5f, side);
            b.rectTransform.sizeDelta = Vector2.zero;
            return b;
        }

        static Sprite MemoryIcon(string kind)
        {
            var t = MemoryArt.Icon(kind);
            return Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), t.width);
        }

        // ---------- титульный экран ----------

        /// <summary>Ждёт клика. Возвращает через callback true, если игрок выбрал «Начать заново».</summary>
        public IEnumerator Title(bool hasSave, System.Action<bool> chosen)
        {
            _title = Ui.Rect("Title", _canvas.transform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1600, 700)).gameObject;
            bool again = Progress.D.loops > 0; // после финала праздник начинается снова
            var t1 = Ui.Label(_title.transform, again ? "С ДНЁМ РОЖДЕНИЯ." : "С ДНЁМ РОЖДЕНИЯ!", 110, TextAnchor.MiddleCenter, again ? new Color(0.86f, 0.74f, 0.82f) : Pink);
            if (again) t1.rectTransform.localRotation = Quaternion.Euler(0, 0, -1.5f);
            t1.rectTransform.anchoredPosition = new Vector2(0, 140);
            t1.rectTransform.sizeDelta = new Vector2(1600, 160);
            var t2 = Ui.Label(_title.transform, again ? "СНОВА" : "HAPPY BIRTHDAY AGAIN", 44, TextAnchor.MiddleCenter, Cream);
            t2.rectTransform.anchoredPosition = new Vector2(0, 40);
            t2.rectTransform.sizeDelta = new Vector2(1600, 70);
            string hint = hasSave ? "ЛКМ — продолжить праздник\nR — начать заново" : "ЛКМ — начать праздник";
            var t3 = Ui.Label(_title.transform, hint + "\n\n<size=26>WASD — ходить   ЛКМ — бить   E — смотреть, лечь спать</size>", 36, TextAnchor.MiddleCenter, new Color(0.8f, 0.8f, 0.85f));
            t3.rectTransform.anchoredPosition = new Vector2(0, -170);
            t3.rectTransform.sizeDelta = new Vector2(1600, 220);
            _title.transform.SetAsLastSibling();
            PlayerMotor.LockCursor(false);
            bool reset = false;
            while (true)
            {
                if (AdminMenu.BlocksInput) { yield return null; continue; }
                var kb = Keyboard.current;
                var mouse = Mouse.current;
                if (mouse != null && mouse.leftButton.wasPressedThisFrame) break;
                if (kb != null && (kb.enterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame)) break;
                if (hasSave && kb != null && kb.rKey.wasPressedThisFrame) { reset = true; break; }
                if (Game.SkipTitle) break;
                yield return null;
            }
            Destroy(_title);
            chosen(reset);
        }

        /// <summary>Прерванная сцена (F1): убрать титул, рамку, вспышку и надписи.</summary>
        public void Abort()
        {
            StopAllCoroutines();
            if (_title) Destroy(_title);
            _letterboxTarget = _letterbox = _flashA = 0f;
            _flash.color = Color.clear;
            BigText("");
            _subtitle.text = "";
        }

        // ---------- затемнение, вспышка, кинорамка ----------

        public void SetFade(float a) => _fade.color = new Color(0, 0, 0, a);
        public float Fade => _fade.color.a;

        /// <summary>Вспышка цветом, гаснет сама.</summary>
        public void Flash(Color c, float strength = 1f)
        {
            _flashA = Mathf.Clamp01(strength);
            _flash.color = new Color(c.r, c.g, c.b, _flashA);
        }

        /// <summary>Чёрные полосы сверху и снизу (сцены финала).</summary>
        public void Letterbox(bool on) => _letterboxTarget = on ? 1f : 0f;

        public IEnumerator FadeTo(float to, float duration)
        {
            float from = _fade.color.a;
            for (float t = 0; t < duration; t += Time.deltaTime)
            {
                SetFade(Mathf.Lerp(from, to, t / duration));
                yield return null;
            }
            SetFade(to);
        }

        public void BigText(string s)
        {
            _big.text = s;
            _big.transform.parent.SetAsLastSibling();
        }

        // ---------- сообщения ----------

        public void Subtitle(string who, string line, float seconds)
        {
            _subtitle.text = string.IsNullOrEmpty(who) ? line : $"<color=#ffb3c7>{who}:</color> {line}";
            _subtitleUntil = Time.time + seconds;
        }

        /// <summary>Прицел вздрагивает при попадании: сила 0..1.5, встречный удар — золотой.</summary>
        public void HitPulse(float power, bool counter)
        {
            _hitPulse = Mathf.Max(_hitPulse, power);
            _hitColor = counter ? new Color(1f, 0.82f, 0.25f) : Pink;
        }

        // ---------- счётчик конфет ----------

        /// <summary>Конфета подобрана: летит снизу экрана на табличку. Число растёт, когда она долетела.</summary>
        public void CandyGained(int value, bool gold)
        {
            // счётчика сейчас не видно — лететь некуда, сумма покажется сразу
            if (value <= 0 || !_skinned || !_candy.enabled) return;
            float half = ((RectTransform)_canvas.transform).rect.height * 0.5f;
            Vector2 from = new(Random.Range(-130f, 130f), -half * Random.Range(0.55f, 0.75f)), to = CounterPoint();
            var img = Ui.Box(_canvas.transform, gold ? new Color(1f, 0.9f, 0.45f) : Color.white, "CandyFly");
            img.sprite = Dread.Stage >= 5 ? _tooth.sprite : _candyIcon.sprite;
            img.preserveAspect = true;
            img.enabled = false;
            Place(img.rectTransform, new Vector2(0.5f, 0.5f), from, Vector2.one * (gold ? 104f : 80f));
            img.transform.SetSiblingIndex(_barTop.transform.GetSiblingIndex()); // под рамкой и затемнением
            _flying.Add(new Flying
            {
                img = img, from = from, value = value, gold = gold,
                mid = new Vector2(Mathf.Lerp(from.x, to.x, 0.2f) + Random.Range(-140f, 60f), Mathf.Lerp(from.y, to.y, 0.8f)),
                spin = Random.Range(-220f, 220f),
                t = -Mathf.Min(0.9f, _flying.Count * 0.09f), // горсть летит цепочкой, а не одним комком
            });
            _pending += value;
        }

        Vector2 CounterPoint() => _canvas.transform.InverseTransformPoint(_candyIcon.transform.position);

        /// <summary>Картинки берём у экрана желаний: он создаётся позже HUD.</summary>
        void Skin()
        {
            var w = _g.Wishes;
            if (_skinned || !w || !w.CandySprite) return;
            _skinned = true;
            foreach (var p in new[] { _plateEdge, _plate })
            {
                p.sprite = w.RoundPanel;
                p.type = Image.Type.Sliced;
                p.pixelsPerUnitMultiplier = 0.6f;
            }
            _candyIcon.sprite = w.CandySprite;
            _candyIcon.preserveAspect = true;
        }

        void StepFlying(bool hudOn)
        {
            if (!hudOn)
            {
                foreach (var f in _flying) if (f.img) Destroy(f.img.gameObject);
                _flying.Clear();
                _pending = 0;
                _gainUntil = 0f;
                return;
            }
            if (_flying.Count == 0) return;
            float now = Time.unscaledTime, step = Time.unscaledDeltaTime / FlyTime;
            Vector2 to = CounterPoint();
            for (int i = _flying.Count - 1; i >= 0; i--)
            {
                var f = _flying[i];
                f.t += step;
                if (f.t >= 1f)
                {
                    _pending = Mathf.Max(0, _pending - f.value);
                    bool more = now < _gainUntil;
                    _gainSum = more ? _gainSum + f.value : f.value;
                    _gainGold = f.gold || (more && _gainGold);
                    _gainUntil = now + 1.3f;
                    _candyPulse = 1f;
                    if (f.gold) _goldPulse = 1f;
                    Destroy(f.img.gameObject);
                    _flying.RemoveAt(i);
                    continue;
                }
                if (f.t < 0f) continue;
                float e = Mathf.Lerp(f.t, f.t * f.t, 0.7f), r = 1f - e;
                f.img.enabled = true;
                var rt = f.img.rectTransform;
                rt.anchoredPosition = r * r * f.from + 2f * r * e * f.mid + e * e * to;
                rt.localScale = Vector3.one * (Mathf.Clamp01(f.t * 7f) * Mathf.Lerp(1.2f, 0.8f, e));
                rt.localRotation = Quaternion.Euler(0, 0, f.spin * r);
            }
        }

        void Update()
        {
            if (_g == null) return;
            Skin();
            _hitPulse = Mathf.MoveTowards(_hitPulse, 0f, Time.unscaledDeltaTime * 6f);
            _cross.rectTransform.localScale = Vector3.one * (1f + _hitPulse * 1.1f);
            _cross.color = Color.Lerp(Color.white, _hitColor, Mathf.Clamp01(_hitPulse * 1.5f));
            var phase = _g.Phase;
            bool play = phase is Phase.Day or Phase.Night or Phase.Morning;
            bool ui = _g.UiBlocksInput;

            var f = _g.player.Focused;
            _prompt.text = f != null && play && !ui && f.CanInteract ? $"<b>[E]</b> {f.Prompt}" : "";
            _cross.enabled = play && !ui && !_g.HudHidden;

            bool hudOn = play && !_g.Cinematic && !_g.HudHidden;
            StepFlying(hudOn);
            int total = Mathf.Max(0, Progress.D.candy - _pending); // без тех, что ещё в полёте
            if (_shownCandy != total)
            {
                if (_shownCandy >= 0 && total > _shownCandy) _candyPulse = 1f;
                _shownCandy = total;
            }
            // Поздние стадии: на мгновение счётчик показывает не то число. Настоящая сумма не меняется.
            int stage = Dread.Stage;
            if (stage >= 3 && Time.time > _nextLie)
            {
                _nextLie = Time.time + Random.Range(6f, 16f) * (stage >= 5 ? 0.5f : 1f);
                _lieUntil = Time.time + 0.12f;
                _lie = stage >= 5 && Random.value < 0.5f ? Progress.D.day : Random.Range(0, 99999);
            }
            _candy.text = (Time.time < _lieUntil ? _lie : _shownCandy).ToString();
            float udt = Time.unscaledDeltaTime;
            _candyPulse = Mathf.MoveTowards(_candyPulse, 0, udt * 4f);
            _goldPulse = Mathf.MoveTowards(_goldPulse, 0, udt * 1.6f);
            Color hot = Color.Lerp(Color.white, GoldTint, Mathf.Clamp01(_goldPulse * 3f));
            _counter.localScale = Vector3.one * (1f + _candyPulse * 0.1f);
            _candyIcon.rectTransform.localScale = Vector3.one * (1f + _candyPulse * 0.3f);
            _candyIcon.rectTransform.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(_candyPulse * Mathf.PI * 3f) * 14f * _candyPulse);
            _candy.rectTransform.localScale = Vector3.one * (1f + _candyPulse * 0.14f);
            _candy.color = Color.Lerp(Cream, GoldTint, _goldPulse);
            _plateEdge.color = Color.Lerp(Pink, hot, Mathf.Max(_candyPulse, _goldPulse));
            float gainLeft = _gainUntil - Time.unscaledTime;
            _gain.text = gainLeft > 0f ? "+" + _gainSum : "";
            Color gc = _gainGold ? GoldTint : Cream;
            gc.a = Mathf.Clamp01(gainLeft * 3f);
            _gain.color = gc;
            _candy.enabled = _plate.enabled = _plateEdge.enabled = _gain.enabled = hudOn;
            _candyIcon.enabled = hudOn && stage < 5;
            _tooth.enabled = hudOn && stage >= 5;
            int slot = 0;
            for (int i = _found.Length - 1; i >= 0; i--)
            {
                bool has = MemoryObject.Has((MemoryKind)i);
                _found[i].enabled = hudOn && has;
                if (has) _found[i].rectTransform.anchoredPosition = new Vector2(-68 - 52 * slot++, -176);
            }

            _mask.text = EchoMask.Unlocked && phase == Phase.Day && hudOn
                ? (_g.echo.On ? $"Маска надета: конфеты ×{_g.balance.maskMultiplier:0.#}   [Q] снять" : "[Q] надеть маску сна")
                : "";

            if (Time.time > _subtitleUntil) _subtitle.text = "";

            if (_flashA > 0f)
            {
                _flashA = Mathf.MoveTowards(_flashA, 0f, Time.unscaledDeltaTime * 2.2f);
                var c = _flash.color;
                c.a = _flashA;
                _flash.color = c;
            }
            _letterbox = Mathf.MoveTowards(_letterbox, _letterboxTarget, Time.unscaledDeltaTime * 1.5f);
            _barTop.rectTransform.sizeDelta = _barBottom.rectTransform.sizeDelta = new Vector2(0, Ease.InOutCubic(_letterbox) * 120f);
        }
    }
}
