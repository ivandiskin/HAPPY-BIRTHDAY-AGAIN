using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace HBA
{
    /// <summary>Вещь вблизи: картинка на тёмном фоне и одна строка, если она нужна. Время не останавливается —
    /// свечи на торте горят, пока смотришь. Закрыть: E, ЛКМ, Esc.</summary>
    public class MemoryView : MonoBehaviour
    {
        static MemoryView _i;
        /// <summary>Тот же кадр, в котором окно закрыли, ещё считается открытым: E и ЛКМ не должны тут же сработать в мире.</summary>
        public static bool IsOpen => _i && (_i._open || Time.frameCount <= _i._closedFrame + 1);
        int _closedFrame = -10;

        Canvas _canvas;
        RectTransform _card;
        Image _dim, _frame;
        RawImage _pic;
        Text _caption;
        bool _open;
        float _t, _openedAt;

        public static MemoryView Create(Transform parent)
        {
            var c = Ui.Canvas("MemoryView", 25, parent);
            var v = c.gameObject.AddComponent<MemoryView>();
            v._canvas = c;
            v.Build();
            _i = v;
            return v;
        }

        void OnDestroy() { if (_i == this) _i = null; }

        void Build()
        {
            var root = _canvas.transform;
            _dim = Ui.Box(root, new Color(0.03f, 0.02f, 0.05f, 0.82f), "Dim");
            Ui.Stretch(_dim.rectTransform, 0);
            _card = Ui.Rect("Card", root, new Vector2(0.5f, 0.5f), new Vector2(0, 40), new Vector2(600, 600));
            _frame = Ui.Box(_card, new Color(0.94f, 0.92f, 0.88f), "Frame");
            Ui.Stretch(_frame.rectTransform, 0);
            var picGo = new GameObject("Picture", typeof(RectTransform), typeof(RawImage));
            picGo.transform.SetParent(_card, false);
            _pic = picGo.GetComponent<RawImage>();
            _pic.raycastTarget = false;
            Ui.Stretch(_pic.rectTransform, 22);
            var cap = Ui.Rect("Caption", root, new Vector2(0.5f, 0), new Vector2(0, 120), new Vector2(1500, 90), new Vector2(0.5f, 0));
            _caption = Ui.Label(cap, "", 34, TextAnchor.MiddleCenter, new Color(0.96f, 0.9f, 0.95f));
            Ui.Stretch(_caption.rectTransform, 0);
            Ui.Shadowed(_caption, 3);
            _canvas.gameObject.SetActive(false);
        }

        public static void Show(Texture2D tex, string caption)
        {
            if (!_i || !tex) return;
            _i.Open(tex, caption);
        }

        void Open(Texture2D tex, string caption)
        {
            _pic.texture = tex;
            _caption.text = caption ?? "";
            _canvas.gameObject.SetActive(true);
            _canvas.transform.SetAsLastSibling();
            _open = true;
            _t = 0;
            _openedAt = Time.unscaledTime;
        }

        public static void Close()
        {
            if (!_i || !_i._open) return;
            _i._open = false;
            _i._closedFrame = Time.frameCount;
            _i._canvas.gameObject.SetActive(false);
        }

        void Update()
        {
            if (!_open) return;
            _t = Mathf.MoveTowards(_t, 1f, Time.unscaledDeltaTime * 4f);
            float e = Ease.OutCubic(_t);
            _card.localScale = Vector3.one * Mathf.Lerp(0.9f, 1f, e);
            _card.localRotation = Quaternion.Euler(0, 0, Mathf.Lerp(-6f, -1.5f, e) + Mathf.Sin(Time.unscaledTime * 0.7f) * 0.4f);
            _dim.color = new Color(0.03f, 0.02f, 0.05f, 0.82f * e);
            var g = Game.I;
            // поздние стадии: картинка чуть «дышит», как будто под водой
            float s = Dread.T;
            if (s > 0.5f) _pic.uvRect = new Rect(Mathf.Sin(Time.unscaledTime * 1.3f) * 0.004f * s, 0, 1, 1);
            if (AdminMenu.BlocksInput || Time.unscaledTime - _openedAt < 0.25f) return;
            var kb = Keyboard.current;
            var m = Mouse.current;
            if ((kb != null && (kb.eKey.wasPressedThisFrame || kb.escapeKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame)) ||
                (m != null && m.leftButton.wasPressedThisFrame) ||
                (g && g.Phase != Phase.Day && g.Phase != Phase.Morning))
                Close();
        }
    }
}
