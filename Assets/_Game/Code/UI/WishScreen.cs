using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace HBA
{
    /// <summary>Экран желаний: открывается, когда задул свечи. Улучшения — это желания на день рождения,
    /// дерево из трёх веток. Платишь конфетами. «Спокойной ночи» закрывает экран — потом в кровать.</summary>
    public class WishScreen : MonoBehaviour
    {
        static readonly Color Night = new(0.06f, 0.07f, 0.16f, 0.97f);
        static readonly Color Cream = new(1f, 0.97f, 0.9f);
        static readonly Color Gold = new(1f, 0.82f, 0.35f);

        Game _g;
        Canvas _canvas;
        GameObject _root;
        Text _candy, _infoTitle, _infoBody;
        readonly Dictionary<WishData, (Image bg, Text label)> _nodes = new();
        WishData _hover;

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
            _root.transform.SetParent(_canvas.transform, false);
            Ui.Stretch((RectTransform)_root.transform, 0);
            var bg = Ui.Box(_root.transform, Night, "Bg");
            Ui.Stretch(bg.rectTransform, 0);
            bg.raycastTarget = true;
            var rng = new System.Random(5);
            for (int i = 0; i < 90; i++)
            {
                var s = Ui.Box(_root.transform, new Color(1, 1, 0.9f, 0.2f + (float)rng.NextDouble() * 0.5f), "Star");
                s.rectTransform.anchorMin = s.rectTransform.anchorMax = new Vector2((float)rng.NextDouble(), (float)rng.NextDouble());
                float size = 2 + (float)rng.NextDouble() * 4;
                s.rectTransform.sizeDelta = new Vector2(size, size);
                s.rectTransform.localRotation = Quaternion.Euler(0, 0, 45);
            }

            var title = Ui.Label(_root.transform, "Загадай желание", 84, TextAnchor.MiddleCenter, Gold);
            title.rectTransform.anchorMin = title.rectTransform.anchorMax = new Vector2(0.5f, 1);
            title.rectTransform.anchoredPosition = new Vector2(0, -90);
            title.rectTransform.sizeDelta = new Vector2(1400, 120);
            var sub = Ui.Label(_root.transform, "Свечи задуты. Каждое желание стоит конфет.", 34, TextAnchor.MiddleCenter, new Color(0.8f, 0.82f, 0.95f));
            sub.rectTransform.anchorMin = sub.rectTransform.anchorMax = new Vector2(0.5f, 1);
            sub.rectTransform.anchoredPosition = new Vector2(0, -165);
            sub.rectTransform.sizeDelta = new Vector2(1400, 50);

            _candy = Ui.Label(_root.transform, "", 48, TextAnchor.UpperRight, Cream);
            _candy.rectTransform.anchorMin = _candy.rectTransform.anchorMax = new Vector2(1, 1);
            _candy.rectTransform.pivot = new Vector2(1, 1);
            _candy.rectTransform.anchoredPosition = new Vector2(-50, -40);
            _candy.rectTransform.sizeDelta = new Vector2(600, 70);

            var tree = Ui.Rect("Tree", _root.transform, new Vector2(0.5f, 0.5f), new Vector2(0, 40), new Vector2(1500, 600));
            // сначала линии, потом узлы
            foreach (var w in _g.wishes)
                if (w.requires) Line(tree, NodePos(w.requires), NodePos(w));
            foreach (var w in _g.wishes) BuildNode(tree, w);

            var info = Ui.Rect("Info", _root.transform, new Vector2(0.5f, 0), new Vector2(-150, 60), new Vector2(1200, 170), new Vector2(0.5f, 0));
            _infoTitle = Ui.Label(info, "", 40, TextAnchor.UpperLeft, Gold);
            _infoTitle.rectTransform.anchorMin = new Vector2(0, 1);
            _infoTitle.rectTransform.anchorMax = new Vector2(1, 1);
            _infoTitle.rectTransform.pivot = new Vector2(0.5f, 1);
            _infoTitle.rectTransform.sizeDelta = new Vector2(0, 56);
            _infoBody = Ui.Label(info, "", 32, TextAnchor.UpperLeft, Cream);
            _infoBody.rectTransform.anchorMin = Vector2.zero;
            _infoBody.rectTransform.anchorMax = new Vector2(1, 1);
            _infoBody.rectTransform.offsetMin = Vector2.zero;
            _infoBody.rectTransform.offsetMax = new Vector2(0, -60);

            var done = Button(_root.transform, "Спокойной ночи  >>", new Vector2(1, 0), new Vector2(-50, 60), new Vector2(460, 100), new Color(0.95f, 0.55f, 0.7f));
            done.onClick.AddListener(Close);

            _root.SetActive(false);
        }

        static Vector2 NodePos(WishData w) => new((w.treePos.x - 1) * 470f, 210f - w.treePos.y * 200f);

        void Line(RectTransform parent, Vector2 a, Vector2 b)
        {
            var img = Ui.Box(parent, new Color(1f, 0.85f, 0.5f, 0.35f), "Line");
            var rt = img.rectTransform;
            Vector2 d = b - a;
            rt.anchoredPosition = (a + b) / 2f;
            rt.sizeDelta = new Vector2(d.magnitude, 6);
            rt.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
        }

        void BuildNode(RectTransform parent, WishData w)
        {
            var b = Button(parent, "", new Vector2(0.5f, 0.5f), NodePos(w), new Vector2(380, 130), Color.white);
            var label = b.GetComponentInChildren<Text>();
            label.fontSize = 30;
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
            Fx.Sparks(_g.player.cam.transform.position + _g.player.cam.transform.forward, 10);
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
            PlayerMotor.LockCursor(true);
            _g.OnWishesClosed();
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
                        bg.color = new Color(0.25f, 0.25f, 0.33f);
                        label.text = $"<color=#9999aa>???\n<size=22>после «{w.requires.title}»</size></color>";
                        break;
                    case NodeState.Maxed:
                        bg.color = Gold;
                        label.text = $"{w.title}\n<size=24>исполнено</size>";
                        break;
                    case NodeState.Affordable:
                        bg.color = new Color(1f, 0.95f, 0.85f);
                        label.text = $"{w.title}{lv}\n<size=26>{w.CostAt(lvl)} конфет</size>";
                        break;
                    default:
                        bg.color = new Color(0.62f, 0.6f, 0.66f);
                        label.text = $"{w.title}{lv}\n<size=26><color=#7a1f2b>{w.CostAt(lvl)} конфет</color></size>";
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
