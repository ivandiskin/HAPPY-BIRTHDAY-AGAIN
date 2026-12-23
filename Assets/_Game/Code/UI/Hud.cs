using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace HBA
{
    /// <summary>Экран в духе тихих воксельных снов: внизу ряд тёмных круглых ячеек (конфеты и найденные вещи),
    /// крупный пиксельный текст с жёсткой тенью, мягкая подложка под подсказками.
    /// Таймера нет: время читается по свечам во дворе. Интерфейс тоже распадается вместе с миром —
    /// ячейки подрагивают, цифры иногда врут, конфета в ячейке однажды оказывается зубом.</summary>
    public class Hud : MonoBehaviour
    {
        static readonly Color Cream = new(1f, 0.96f, 0.93f);
        static readonly Color Pink = new(1f, 0.62f, 0.82f);
        static readonly Color Lilac = new(0.8f, 0.72f, 1f);

        class Slot
        {
            public RectTransform root;
            public Image bg, rim, icon;
            public Text count;
            public Vector2 home;
        }

        Game _g;
        Canvas _canvas;
        Text _prompt, _subtitle, _big, _mask;
        Image _fade, _flash, _cross, _promptBack, _barTop, _barBottom;
        RectTransform _bar;
        Slot _candy;
        readonly Slot[] _memory = new Slot[5];
        float _subtitleUntil, _candyPulse, _lie, _lieUntil, _letterbox, _letterboxTarget, _flashA;
        int _shownCandy = -1, _lieValue;
        GameObject _title;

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
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "Round crosshair", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(size / 2f, size / 2f));
                    float alpha = Mathf.Clamp01(23f - d);
                    float white = Mathf.Clamp01(18.5f - d);
                    var c = Color.Lerp(new Color(0.07f, 0.035f, 0.10f, 0.9f), Color.white, white);
                    c.a *= alpha;
                    pixels[y * size + x] = c;
                }
            tex.SetPixels(pixels); tex.Apply(false, true);
            _dot = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
            return _dot;
        }

        static Sprite _iconSprite(string kind)
        {
            var t = MemoryArt.Icon(kind);
            return Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), t.width);
        }

        Slot MakeSlot(Transform parent, Vector2 pos, float size, string icon)
        {
            var s = new Slot();
            s.root = Ui.Rect("Slot_" + icon, parent, new Vector2(0.5f, 0), pos, new Vector2(size, size));
            s.home = pos;
            s.bg = Ui.Box(s.root, Color.white, "Bg");
            s.bg.sprite = Ui.Slot;
            Ui.Stretch(s.bg.rectTransform, 0);
            s.rim = Ui.Box(s.root, new Color(Lilac.r, Lilac.g, Lilac.b, 0.35f), "Rim");
            s.rim.sprite = Ui.SlotRim;
            Ui.Stretch(s.rim.rectTransform, 0);
            s.icon = Ui.Box(s.root, Color.white, "Icon");
            s.icon.sprite = _iconSprite(icon);
            s.icon.preserveAspect = true;
            Ui.Stretch(s.icon.rectTransform, size * 0.16f);
            var cr = Ui.Rect("Count", s.root, new Vector2(1, 0), new Vector2(6, -4), new Vector2(size * 1.6f, 40), new Vector2(1, 0));
            s.count = Ui.Pixel(cr, "", 30, TextAnchor.LowerRight, Cream);
            return s;
        }

        void Build()
        {
            var root = _canvas.transform;
            _cross = Ui.Box(root, Color.white, "Cross");
            _cross.sprite = CreateCrosshair();
            _cross.rectTransform.anchorMin = _cross.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            _cross.rectTransform.anchoredPosition = Vector2.zero;
            _cross.rectTransform.sizeDelta = new Vector2(10, 10);

            // ряд ячеек: конфеты отдельно слева, потом пять мест для найденного
            _bar = Ui.Rect("Hotbar", root, new Vector2(0.5f, 0), new Vector2(0, 26), new Vector2(760, 96), new Vector2(0.5f, 0));
            const float size = 84, gap = 14;
            _candy = MakeSlot(_bar, new Vector2(-3f * (size + gap) - 22, size * 0.5f), size, "candy");
            string[] icons = { "photo", "drawing", "card", "gift", "box" };
            for (int i = 0; i < 5; i++)
                _memory[i] = MakeSlot(_bar, new Vector2((i - 1.5f) * (size + gap) + 22, size * 0.5f), size, icons[i]);

            var pr = Ui.Rect("Prompt", root, new Vector2(0.5f, 0.5f), new Vector2(0, -96), new Vector2(900, 56));
            _promptBack = Ui.Box(pr, new Color(0.05f, 0.02f, 0.08f, 0.55f), "Back");
            _promptBack.sprite = Ui.Soft;
            Ui.Stretch(_promptBack.rectTransform, -10);
            _prompt = Ui.Pixel(pr, "", 33, TextAnchor.MiddleCenter, Cream);

            var sr = Ui.Rect("Subtitle", root, new Vector2(0.5f, 0), new Vector2(0, 160), new Vector2(1500, 96), new Vector2(0.5f, 0));
            _subtitle = Ui.Pixel(sr, "", 39, TextAnchor.MiddleCenter, Cream);

            var mr = Ui.Rect("Mask", root, new Vector2(0, 0), new Vector2(40, 34), new Vector2(720, 48), new Vector2(0, 0));
            _mask = Ui.Pixel(mr, "", 27, TextAnchor.LowerLeft, Lilac);

            _barTop = Ui.Box(root, Color.black, "LetterboxTop");
            _barBottom = Ui.Box(root, Color.black, "LetterboxBottom");
            foreach (var b in new[] { _barTop, _barBottom })
            {
                b.rectTransform.anchorMin = new Vector2(0, b == _barTop ? 1 : 0);
                b.rectTransform.anchorMax = new Vector2(1, b == _barTop ? 1 : 0);
                b.rectTransform.pivot = new Vector2(0.5f, b == _barTop ? 1 : 0);
                b.rectTransform.sizeDelta = new Vector2(0, 0);
            }

            _fade = Ui.Box(root, Color.black, "Fade");
            Ui.Stretch(_fade.rectTransform, 0);
            SetFade(1);
            _flash = Ui.Box(root, new Color(1, 1, 1, 0), "Flash");
            Ui.Stretch(_flash.rectTransform, 0);

            var br = Ui.Rect("Big", root, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1700, 220));
            _big = Ui.Pixel(br, "", 78, TextAnchor.MiddleCenter, Cream);
        }

        // ---------- титульный экран ----------

        /// <summary>Ждёт клика. Возвращает через callback true, если игрок выбрал «Начать заново».</summary>
        public IEnumerator Title(bool hasSave, System.Action<bool> chosen)
        {
            bool again = Progress.D.loops > 0;
            _title = Ui.Rect("Title", _canvas.transform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1700, 760)).gameObject;
            var r1 = Ui.Rect("T1", _title.transform, new Vector2(0.5f, 0.5f), new Vector2(0, 150), new Vector2(1700, 170));
            var t1 = Ui.Pixel(r1, again ? "С ДНЁМ РОЖДЕНИЯ." : "С ДНЁМ РОЖДЕНИЯ!", 120, TextAnchor.MiddleCenter, again ? new Color(0.86f, 0.74f, 0.82f) : Pink);
            var r2 = Ui.Rect("T2", _title.transform, new Vector2(0.5f, 0.5f), new Vector2(0, 50), new Vector2(1700, 70));
            Ui.Pixel(r2, again ? "СНОВА" : "HAPPY BIRTHDAY AGAIN", 42, TextAnchor.MiddleCenter, Lilac);
            string hint = hasSave ? "ЛКМ - продолжить праздник\nR - начать заново" : "ЛКМ - начать праздник";
            var r3 = Ui.Rect("T3", _title.transform, new Vector2(0.5f, 0.5f), new Vector2(0, -170), new Vector2(1700, 230));
            Ui.Pixel(r3, hint + "\n\nWASD ходить   ЛКМ бить   E смотреть / лечь спать", 33, TextAnchor.MiddleCenter, new Color(0.85f, 0.82f, 0.9f));
            _title.transform.SetAsLastSibling();
            PlayerMotor.LockCursor(false);
            bool reset = false;
            float t = 0;
            while (true)
            {
                t += Time.unscaledDeltaTime;
                // заголовок дышит; в «снова» — еле заметно съезжает, как неровно наклеенный
                t1.rectTransform.localRotation = Quaternion.Euler(0, 0, again ? -1.5f + Mathf.Sin(t * 0.4f) * 0.3f : Mathf.Sin(t * 1.3f) * 1.2f);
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

        // ---------- затемнение, вспышка, кинорамка ----------

        public void SetFade(float a) => _fade.color = new Color(0, 0, 0, a);
        public float Fade => _fade.color.a;

        public IEnumerator FadeTo(float to, float duration)
        {
            float from = _fade.color.a;
            for (float t = 0; t < duration; t += Time.unscaledDeltaTime)
            {
                SetFade(Mathf.Lerp(from, to, t / duration));
                yield return null;
            }
            SetFade(to);
        }

        /// <summary>Вспышка цветом, гаснет сама.</summary>
        public void Flash(Color c, float strength = 1f)
        {
            _flash.color = new Color(c.r, c.g, c.b, 0);
            _flashA = Mathf.Clamp01(strength);
        }

        /// <summary>Чёрные полосы сверху и снизу (кинематографические сцены).</summary>
        public void Letterbox(bool on) => _letterboxTarget = on ? 1f : 0f;

        public void BigText(string s)
        {
            _big.text = s;
            _big.transform.parent.SetAsLastSibling();
        }

        // ---------- сообщения ----------

        public void Subtitle(string who, string line, float seconds)
        {
            _subtitle.text = string.IsNullOrEmpty(who) ? line : $"<color=#ffb3d9>{who}:</color> {line}";
            _subtitleUntil = Time.time + seconds;
        }

        void Update()
        {
            if (_g == null) return;
            float dt = Time.unscaledDeltaTime;
            var phase = _g.Phase;
            bool play = phase is Phase.Day or Phase.Night or Phase.Morning;
            bool ui = _g.UiBlocksInput;
            int stage = Dread.Stage;

            var f = _g.player.Focused;
            string prompt = f != null && play && !ui && f.CanInteract ? f.Prompt : "";
            _prompt.text = string.IsNullOrEmpty(prompt) ? "" : $"[E] {prompt}";
            _promptBack.enabled = _prompt.text.Length > 0;
            _cross.enabled = play && !ui && !_g.Cinematic && !_g.HudHidden;

            // ---- конфеты ----
            if (_shownCandy != Progress.D.candy)
            {
                if (_shownCandy >= 0 && Progress.D.candy > _shownCandy) _candyPulse = 1f;
                _shownCandy = Progress.D.candy;
            }
            // счётчик иногда показывает не то число (поздние стадии), ровно на мгновение
            if (stage >= 3 && Time.time > _lie)
            {
                _lie = Time.time + Random.Range(6f, 16f) * (stage >= 5 ? 0.5f : 1f);
                _lieUntil = Time.time + 0.12f;
                _lieValue = stage >= 5 && Random.value < 0.5f ? Progress.D.day : Random.Range(0, 99999);
            }
            int shown = Time.time < _lieUntil ? _lieValue : _shownCandy;
            _candy.count.text = shown.ToString();
            _candyPulse = Mathf.MoveTowards(_candyPulse, 0, dt * 4f);
            _candy.icon.rectTransform.localScale = Vector3.one * (1f + _candyPulse * 0.22f);
            _candy.icon.rectTransform.localRotation = Quaternion.Euler(0, 0, -20f + _candyPulse * 15f);
            if (stage >= 5 && _candy.icon.sprite.name != "tooth")
            {
                _candy.icon.sprite = _iconSprite("tooth");
                _candy.icon.sprite.name = "tooth";
            }
            else if (stage < 5 && _candy.icon.sprite.name == "tooth") _candy.icon.sprite = _iconSprite("candy");

            // ---- найденное ----
            for (int i = 0; i < _memory.Length; i++)
            {
                bool has = MemoryObject.Has((MemoryKind)i);
                _memory[i].icon.enabled = has;
                _memory[i].count.text = "";
                _memory[i].rim.color = new Color(Lilac.r, Lilac.g, Lilac.b, has ? 0.6f : 0.18f);
            }

            // ---- распад ячеек: обод краснеет, ряд дрожит ----
            float k = Dread.T;
            Color rim = Color.Lerp(new Color(Lilac.r, Lilac.g, Lilac.b, 0.4f), new Color(0.85f, 0.25f, 0.4f, 0.55f), k);
            _candy.rim.color = rim;
            float jitter = stage >= 4 ? (stage - 3) * 1.2f : 0f;
            foreach (var s in AllSlots())
            {
                Vector2 off = jitter > 0 && Random.value < 0.05f ? Random.insideUnitCircle * jitter * 3f : Vector2.zero;
                s.root.anchoredPosition = Vector2.Lerp(s.root.anchoredPosition, s.home + off, off == Vector2.zero ? dt * 10f : 1f);
            }

            bool hudOn = play && !_g.Cinematic && !_g.HudHidden;
            _bar.gameObject.SetActive(hudOn);

            _mask.text = EchoMask.Unlocked && phase == Phase.Day && !_g.Cinematic
                ? (_g.echo.On ? $"маска надета: конфеты x{_g.balance.maskMultiplier:0.#}   [Q] снять" : "[Q] надеть маску сна")
                : "";

            if (Time.time > _subtitleUntil) _subtitle.text = "";

            // ---- вспышка и рамка ----
            if (_flashA > 0)
            {
                var c = _flash.color;
                c.a = _flashA;
                _flash.color = c;
                _flashA = Mathf.MoveTowards(_flashA, 0, dt * 2.2f);
                if (_flashA <= 0) _flash.color = new Color(c.r, c.g, c.b, 0);
            }
            _letterbox = Mathf.MoveTowards(_letterbox, _letterboxTarget, dt * 1.5f);
            float h = Ease.InOutCubic(_letterbox) * 120f;
            _barTop.rectTransform.sizeDelta = _barBottom.rectTransform.sizeDelta = new Vector2(0, h);
        }

        System.Collections.Generic.IEnumerable<Slot> AllSlots()
        {
            yield return _candy;
            foreach (var m in _memory) yield return m;
        }
    }
}
