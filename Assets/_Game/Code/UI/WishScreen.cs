using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace HBA
{
    /// <summary>Дерево желаний в виде торта. Открывается после того, как герой задул свечу, на тёмном экране.
    /// Нижний ярус — базовые желания (время, сила, сбор, награда), средний — двор и маска, верхний — арка.
    /// Платишь конфетами. «Доброе утро» закрывает экран.</summary>
    public class WishScreen : MonoBehaviour
    {
        static readonly Color Bg = new(0.05f, 0.04f, 0.09f, 1f);
        static readonly Color Cream = new(1f, 0.97f, 0.9f);
        static readonly Color Gold = new(1f, 0.84f, 0.4f);
        static readonly Color[] TierColors = { new(1f, 0.61f, 0.76f), new(0.56f, 0.9f, 0.8f), new(1f, 0.95f, 0.9f) };
        static readonly float[] TierY = { -250f, -20f, 170f };
        static readonly float[] TierW = { 1380f, 980f, 560f };
        static readonly float[] TierH = { 230f, 210f, 170f };

        Game _g;
        Canvas _canvas;
        GameObject _root;
        Text _candy, _infoTitle, _infoBody;
        readonly Dictionary<WishData, (Image bg, Text label)> _nodes = new();
        WishData _hover;
        Image _candleFlame;

        public bool IsOpen { get; private set; }

        public static WishScreen Create(Game g)
        {
            var c = Ui.Canvas("Wishes", 20, g.transform);
            var w = c.gameObject.AddComponent<WishScreen>();
            w._g = g;
            w._canvas = c;
            w.Build();
            return w;
        }

        void Build()
        {
            if (!FindFirstObjectByType<EventSystem>())
            {
                var es = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
                es.transform.SetParent(_g.transform, false);
            }
            _root = new GameObject("Root", typeof(RectTransform));
            _root.SetActive(false); // что бы ни случилось дальше, экран желаний не должен висеть поверх игры
            _root.transform.SetParent(_canvas.transform, false);
            Ui.Stretch((RectTransform)_root.transform, 0);
            var bg = Ui.Box(_root.transform, Bg, "Bg");
            Ui.Stretch(bg.rectTransform, 0);
            bg.raycastTarget = true;

            var title = Ui.Label(_root.transform, "Загадай желание", 80, TextAnchor.MiddleCenter, Gold);
            title.rectTransform.anchorMin = title.rectTransform.anchorMax = new Vector2(0.5f, 1);
            title.rectTransform.anchoredPosition = new Vector2(0, -80);
            title.rectTransform.sizeDelta = new Vector2(1400, 110);

            _candy = Ui.Label(_root.transform, "", 48, TextAnchor.UpperRight, Cream);
            _candy.rectTransform.anchorMin = _candy.rectTransform.anchorMax = new Vector2(1, 1);
            _candy.rectTransform.pivot = new Vector2(1, 1);
            _candy.rectTransform.anchoredPosition = new Vector2(-50, -40);
            _candy.rectTransform.sizeDelta = new Vector2(600, 70);

            var cake = Ui.Rect("Cake", _root.transform, new Vector2(0.5f, 0.5f), new Vector2(0, -10), new Vector2(1500, 760));
            // тарелка
            var plate = Ui.Box(cake, new Color(0.92f, 0.9f, 0.95f), "Plate");
            plate.rectTransform.anchoredPosition = new Vector2(0, TierY[0] - TierH[0] / 2f - 10f);
            plate.rectTransform.sizeDelta = new Vector2(TierW[0] + 140f, 26f);
            for (int t = 0; t < 3; t++) BuildTier(cake, t);
            // красная свеча наверху (уже задута — идёт дымок)
            var candle = Ui.Box(cake, new Color(0.9f, 0.15f, 0.2f), "RedCandle");
            candle.rectTransform.anchoredPosition = new Vector2(0, TierY[2] + TierH[2] / 2f + 55f);
            candle.rectTransform.sizeDelta = new Vector2(26, 110);
            _candleFlame = Ui.Box(cake, new Color(0.8f, 0.8f, 0.85f, 0.35f), "Smoke");
            _candleFlame.rectTransform.anchoredPosition = new Vector2(0, TierY[2] + TierH[2] / 2f + 140f);
            _candleFlame.rectTransform.sizeDelta = new Vector2(14, 40);

            if (_g.wishes != null) foreach (var w in _g.wishes) if (w) BuildNode(cake, w);

            var info = Ui.Rect("Info", _root.transform, new Vector2(0, 0), new Vector2(60, 40), new Vector2(1150, 120), new Vector2(0, 0));
            _infoTitle = Ui.Label(info, "", 38, TextAnchor.UpperLeft, Gold);
            _infoTitle.rectTransform.anchorMin = new Vector2(0, 1);
            _infoTitle.rectTransform.anchorMax = new Vector2(1, 1);
            _infoTitle.rectTransform.pivot = new Vector2(0.5f, 1);
            _infoTitle.rectTransform.sizeDelta = new Vector2(0, 50);
            _infoBody = Ui.Label(info, "", 30, TextAnchor.UpperLeft, Cream);
            _infoBody.rectTransform.anchorMin = Vector2.zero;
            _infoBody.rectTransform.anchorMax = new Vector2(1, 1);
            _infoBody.rectTransform.offsetMin = Vector2.zero;
            _infoBody.rectTransform.offsetMax = new Vector2(0, -52);

            var done = Button(_root.transform, "Доброе утро  >>", new Vector2(1, 0), new Vector2(-50, 50), new Vector2(440, 100), new Color(1f, 0.6f, 0.75f));
            done.onClick.AddListener(Close);

        }

        void BuildTier(RectTransform cake, int t)
        {
            var body = Ui.Box(cake, TierColors[t], "Tier" + t);
            body.rectTransform.anchoredPosition = new Vector2(0, TierY[t]);
            body.rectTransform.sizeDelta = new Vector2(TierW[t], TierH[t]);
            // глазурь сверху и потёки
            var glaze = Ui.Box(cake, new Color(1f, 0.98f, 0.95f), "Glaze" + t);
            glaze.rectTransform.anchoredPosition = new Vector2(0, TierY[t] + TierH[t] / 2f - 12f);
            glaze.rectTransform.sizeDelta = new Vector2(TierW[t] + 16f, 26f);
            var rng = new System.Random(11 + t);
            int drips = Mathf.RoundToInt(TierW[t] / 90f);
            for (int i = 0; i < drips; i++)
            {
                var d = Ui.Box(cake, new Color(1f, 0.98f, 0.95f), "Drip");
                float x = -TierW[t] / 2f + 30f + i * (TierW[t] - 60f) / Mathf.Max(1, drips - 1);
                float h = 20f + (float)rng.NextDouble() * 45f;
                d.rectTransform.anchoredPosition = new Vector2(x, TierY[t] + TierH[t] / 2f - 24f - h / 2f);
                d.rectTransform.sizeDelta = new Vector2(22f, h);
            }
            // посыпка
            var kit = _g.kit;
            for (int i = 0; i < 26; i++)
            {
                var c = kit && kit.fringe.Length > 0 ? kit.fringe[i % kit.fringe.Length] : Color.white;
                var s = Ui.Box(cake, c, "Sprinkle");
                s.rectTransform.anchoredPosition = new Vector2(((float)rng.NextDouble() - 0.5f) * (TierW[t] - 40f), TierY[t] + ((float)rng.NextDouble() - 0.5f) * (TierH[t] - 70f) - 15f);
                s.rectTransform.sizeDelta = new Vector2(16, 6);
                s.rectTransform.localRotation = Quaternion.Euler(0, 0, (float)rng.NextDouble() * 180f);
            }
        }

        static Vector2 NodePos(WishData w)
        {
            int tier = Mathf.Clamp(Mathf.RoundToInt(w.treePos.y), 0, 2);
            return new Vector2(w.treePos.x * 320f, TierY[tier] - 10f);
        }

        void BuildNode(RectTransform parent, WishData w)
        {
            var b = Button(parent, "", new Vector2(0.5f, 0.5f), NodePos(w), new Vector2(290, 140), Color.white);
            var label = b.GetComponentInChildren<Text>();
            label.fontSize = 28;
            var hover = b.gameObject.AddComponent<WishHover>();
            hover.onEnter = () => { _hover = w; Refresh(); };
            b.onClick.AddListener(() => { TryBuy(w); _hover = w; Refresh(); });
            _nodes[w] = (b.GetComponent<Image>(), label);
        }

        static Button Button(Transform parent, string text, Vector2 anchor, Vector2 pos, Vector2 size, Color color)
        {
            var rt = Ui.Rect("Button", parent, anchor, pos, size, anchor.x > 0.9f ? new Vector2(1, 0) : new Vector2(0.5f, 0.5f));
            var img = rt.gameObject.AddComponent<Image>();
            img.color = color;
            var btn = rt.gameObject.AddComponent<Button>();
            btn.targetGraphic = img;
            var t = Ui.Label(rt, text, 40, TextAnchor.MiddleCenter, new Color(0.12f, 0.08f, 0.12f));
            Ui.Stretch(t.rectTransform, 8);
            return btn;
        }

        public enum NodeState { Locked, Maxed, Affordable, TooExpensive }

        public NodeState StateOf(WishData w)
        {
            int lvl = Progress.Level(w.kind);
            if (w.requires && Progress.Level(w.requires.kind) < w.requiresLevel) return NodeState.Locked;
            if (lvl >= w.maxLevel) return NodeState.Maxed;
            return Progress.D.candy >= w.CostAt(lvl) ? NodeState.Affordable : NodeState.TooExpensive;
        }

        public bool TryBuy(WishData w)
        {
            if (StateOf(w) != NodeState.Affordable) return false;
            int cost = w.CostAt(Progress.Level(w.kind));
            if (!Progress.Spend(cost)) return false;
            Progress.LevelUp(w.kind);
            if (_g.sfx) Sfx.Play2D(_g.sfx.buy, 0.9f);
            _g.OnWishBought(w);
            Refresh();
            return true;
        }

        public void Open()
        {
            IsOpen = true;
            _hover = null;
            _root.SetActive(true);
            PlayerMotor.LockCursor(false);
            Refresh();
        }

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            _root.SetActive(false);
            _g.OnWishesClosed();
        }

        void Update()
        {
            if (!IsOpen || !_candleFlame) return;
            float t = Time.time;
            _candleFlame.rectTransform.anchoredPosition = new Vector2(Mathf.Sin(t * 2.3f) * 10f, TierY[2] + TierH[2] / 2f + 140f + Mathf.Repeat(t * 20f, 30f));
            _candleFlame.color = new Color(0.8f, 0.8f, 0.85f, 0.35f * (1f - Mathf.Repeat(t * 20f, 30f) / 30f));
        }

        void Refresh()
        {
            _candy.text = $"Конфеты: {Progress.D.candy}";
            foreach (var kv in _nodes)
            {
                var w = kv.Key;
                var (bg, label) = kv.Value;
                int lvl = Progress.Level(w.kind);
                string lv = w.maxLevel > 1 ? $"  {lvl}/{w.maxLevel}" : "";
                switch (StateOf(w))
                {
                    case NodeState.Locked:
                        bg.color = new Color(0.45f, 0.42f, 0.5f);
                        label.text = $"<color=#d8d4e0>???\n<size=20>после «{w.requires.title}»</size></color>";
                        break;
                    case NodeState.Maxed:
                        bg.color = Gold;
                        label.text = $"{w.title}\n<size=22>сбылось</size>";
                        break;
                    case NodeState.Affordable:
                        bg.color = new Color(1f, 0.97f, 0.88f);
                        label.text = $"{w.title}{lv}\n<size=24>{w.CostAt(lvl)} конфет</size>";
                        break;
                    default:
                        bg.color = new Color(0.75f, 0.72f, 0.78f);
                        label.text = $"{w.title}{lv}\n<size=24><color=#7a1f2b>{w.CostAt(lvl)} конфет</color></size>";
                        break;
                }
            }
            var h = _hover;
            if (h != null && StateOf(h) != NodeState.Locked)
            {
                _infoTitle.text = h.title;
                _infoBody.text = h.description;
            }
            else
            {
                _infoTitle.text = "";
                _infoBody.text = "Наведи на желание, чтобы прочитать. Нажми, чтобы загадать.";
            }
        }
    }
}
