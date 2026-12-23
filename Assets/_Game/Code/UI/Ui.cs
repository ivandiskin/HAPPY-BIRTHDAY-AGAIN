using UnityEngine;
using UnityEngine.UI;

namespace HBA
{
    /// <summary>Помощники для интерфейса, который собирается кодом.</summary>
    public static class Ui
    {
        static Font _font;

        public static Font Font
        {
            get
            {
                if (_font) return _font;
                var kit = Game.I ? Game.I.kit : null;
                if (kit && kit.font) return _font = kit.font;
                try { _font = Font.CreateDynamicFontFromOSFont(new[] { "Segoe Print", "Comic Sans MS", "Arial" }, 32); }
                catch { _font = null; }
                if (!_font) _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                return _font;
            }
        }

        public static Canvas Canvas(string name, int order, Transform parent = null)
        {
            var go = new GameObject(name, typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            if (parent) go.transform.SetParent(parent, false);
            var c = go.GetComponent<Canvas>();
            c.renderMode = RenderMode.ScreenSpaceOverlay;
            c.sortingOrder = order;
            var s = go.GetComponent<CanvasScaler>();
            s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            s.referenceResolution = new Vector2(1920, 1080);
            s.matchWidthOrHeight = 0.5f;
            return c;
        }

        public static RectTransform Rect(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, Vector2? pivot = null)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = pivot ?? new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return rt;
        }

        public static void Stretch(RectTransform rt, float pad)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(pad, pad);
            rt.offsetMax = new Vector2(-pad, -pad);
        }

        public static Image Box(Transform parent, Color c, string name = "Box")
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.color = c;
            img.raycastTarget = false;
            return img;
        }

        public static Text Label(Transform parent, string text, int size, TextAnchor align, Color c, string name = "Text")
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var t = go.GetComponent<Text>();
            t.font = Font;
            t.text = text;
            t.fontSize = size;
            t.alignment = align;
            t.color = c;
            t.supportRichText = true;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            return t;
        }

        // ---------------- пиксельный текст ----------------
        // Шрифт растеризуется в маленьком размере, а потом увеличивается в PixelScale раз с точечной фильтрацией:
        // буквы получаются крупными «квадратными», как в старых приставочных играх.

        public const int PixelScale = 3;
        static Font _pixelFont;

        public static Font PixelFont
        {
            get
            {
                if (_pixelFont) return _pixelFont;
                try { _pixelFont = Font.CreateDynamicFontFromOSFont(new[] { "Lucida Console", "Consolas", "Courier New", "Arial" }, 12); }
                catch { _pixelFont = null; }
                if (!_pixelFont) _pixelFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                Font.textureRebuilt += OnFontRebuilt;
                Point(_pixelFont);
                return _pixelFont;
            }
        }

        static void OnFontRebuilt(Font f) { if (f == _pixelFont) Point(f); }
        static void Point(Font f)
        {
            if (f && f.material && f.material.mainTexture) f.material.mainTexture.filterMode = FilterMode.Point;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetFonts()
        {
            Font.textureRebuilt -= OnFontRebuilt;
            _pixelFont = null;
            _font = null;
        }

        /// <summary>Пиксельная надпись во весь parent (не растягивай её Stretch-ем: она уже растянута с учётом увеличения).
        /// size — видимый размер в пикселях референсного экрана.</summary>
        public static Text Pixel(Transform parent, string text, int size, TextAnchor align, Color c, string name = "PixelText")
        {
            var t = Label(parent, text, Mathf.Max(4, Mathf.RoundToInt(size / (float)PixelScale)), align, c, name);
            t.font = PixelFont;
            t.lineSpacing = 1.15f;
            var rt = t.rectTransform;
            float a = 0.5f - 0.5f / PixelScale, b = 0.5f + 0.5f / PixelScale;
            rt.anchorMin = new Vector2(a, a);
            rt.anchorMax = new Vector2(b, b);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            rt.localScale = Vector3.one * PixelScale;
            // жёсткая тень на 1 «пиксель» шрифта
            var s = t.gameObject.AddComponent<Shadow>();
            s.effectColor = new Color(0.06f, 0.02f, 0.08f, 0.85f);
            s.effectDistance = new Vector2(1, -1);
            return t;
        }

        // ---------------- круглые слоты ----------------
        static Sprite _slot, _slotRim, _soft;

        /// <summary>Тёмный круг с мягким краем: ячейка «хотбара».</summary>
        public static Sprite Slot => _slot ? _slot : _slot = Circle("Slot", 64, new Color(0.07f, 0.04f, 0.10f, 0.78f), new Color(0.07f, 0.04f, 0.10f, 0.78f), 0f);
        /// <summary>Только светлый ободок (рисуется поверх слота, им подсвечивается выбранное).</summary>
        public static Sprite SlotRim => _slotRim ? _slotRim : _slotRim = Circle("SlotRim", 64, new Color(1, 1, 1, 0), Color.white, 3f);
        /// <summary>Размытое пятно для подложек под текст.</summary>
        public static Sprite Soft => _soft ? _soft : _soft = Circle("Soft", 64, Color.white, Color.white, -1f);

        static Sprite Circle(string name, int n, Color fill, Color rim, float rimWidth)
        {
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { name = name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.DontSave };
            var px = new Color[n * n];
            float r = n * 0.5f - 1f;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(n * 0.5f, n * 0.5f));
                    Color c;
                    if (rimWidth < 0) { float k = Mathf.Clamp01(1f - d / r); c = new Color(1, 1, 1, k * k); }
                    else
                    {
                        float inside = Mathf.Clamp01(r - d);
                        float ring = rimWidth > 0 ? Mathf.Clamp01(1f - Mathf.Abs(d - (r - rimWidth * 0.5f)) / (rimWidth * 0.5f)) : 0f;
                        c = Color.Lerp(fill, rim, ring);
                        c.a = Mathf.Max(fill.a * inside, rim.a * ring * inside);
                    }
                    px[y * n + x] = c;
                }
            tex.SetPixels(px);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);
        }

        public static Shadow Shadowed(Graphic g, float d = 2f)
        {
            var s = g.gameObject.AddComponent<Shadow>();
            s.effectColor = new Color(0, 0, 0, 0.6f);
            s.effectDistance = new Vector2(d, -d);
            return s;
        }
    }
}
