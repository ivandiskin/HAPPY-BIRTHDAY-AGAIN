using UnityEngine;
using UnityEngine.UI;

namespace HBA
{
    /// <summary>A diegetic speech bubble above the large candle timer. It never intercepts input.</summary>
    public sealed class CakeTimeHint : MonoBehaviour
    {
        Canvas _canvas;
        CanvasGroup _group;
        RectTransform _bubbleRoot;
        Texture2D _texture;
        Sprite _sprite;

        void Start()
        {
            var go = new GameObject("Cake time hint", typeof(RectTransform), typeof(Canvas), typeof(CanvasGroup));
            _bubbleRoot = (RectTransform)go.transform;
            _bubbleRoot.SetParent(transform, false);
            _bubbleRoot.localPosition = new Vector3(0, 2.02f, 0);
            _bubbleRoot.sizeDelta = new Vector2(600, 255);
            _bubbleRoot.localScale = Vector3.one * 0.00355f;
            _canvas = go.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.WorldSpace;
            _canvas.sortingOrder = 1;
            _canvas.enabled = false;
            _group = go.GetComponent<CanvasGroup>();
            _group.interactable = false;
            _group.blocksRaycasts = false;

            var bg = Ui.Box(_bubbleRoot, Color.white, "Speech Bubble");
            bg.sprite = MakeBubble();
            Ui.Stretch(bg.rectTransform, 0);
            var text = Ui.Label(_bubbleRoot, "Свечи показывают,\nсколько времени осталось.", 47, TextAnchor.MiddleCenter,
                new Color(0.085f, 0.065f, 0.10f), "Explanation");
            text.rectTransform.anchorMin = new Vector2(0.03f, 0.28f);
            text.rectTransform.anchorMax = new Vector2(0.97f, 0.96f);
            text.rectTransform.offsetMin = new Vector2(10, 2);
            text.rectTransform.offsetMax = new Vector2(-10, -2);
            text.fontStyle = FontStyle.Bold;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = 36;
            text.resizeTextMaxSize = 47;
        }

        void LateUpdate()
        {
            if (!_canvas || !_bubbleRoot) return;
            var g = Game.I;
            if (!g || !g.player || !g.player.cam)
            {
                _canvas.enabled = false;
                return;
            }
            var cam = g.player.cam;
            bool daytime = (g.Phase == Phase.Morning || g.Phase == Phase.Day) && !g.UiBlocksInput;
            Vector3 delta = _bubbleRoot.position - cam.transform.position;
            float distance = delta.magnitude;
            _canvas.enabled = daytime && distance < 9f && distance > 0.4f;
            if (!_canvas.enabled) return;
            _bubbleRoot.rotation = Quaternion.LookRotation(delta, Vector3.up);
            _group.alpha = Mathf.Clamp01((9f-distance)/2f);
        }

        Sprite MakeBubble()
        {
            const int w = 320, h = 160;
            _texture = new Texture2D(w,h,TextureFormat.RGBA32,false);
            _texture.name = "Cake speech outline";
            _texture.filterMode = FilterMode.Bilinear;
            _texture.wrapMode = TextureWrapMode.Clamp;
            var pixels = new Color32[w*h];
            for(int y=0;y<h;y++)
                for(int x=0;x<w;x++)
                {
                    float p=x+.5f,q=y+.5f;
                    // Rounded-looking broad rectangle, pointed speaking tail to the candle below.
                    bool outer = (p>=6 && p<=w-6 && q>=36 && q<=h-6) ||
                        (q>=3 && q<=46 && Mathf.Abs(p-w*.5f)<=28f*(q-3f)/43f);
                    bool inner = (p>=14 && p<=w-14 && q>=44 && q<=h-14) ||
                        (q>=12 && q<=46 && Mathf.Abs(p-w*.5f)<=23f*(q-12f)/34f);
                    pixels[y*w+x] = inner ? new Color32(255,250,246,255) : outer ? new Color32(28,19,35,255) : new Color32(0,0,0,0);
                }
            _texture.SetPixels32(pixels);
            _texture.Apply(false,true);
            _sprite = Sprite.Create(_texture,new Rect(0,0,w,h),new Vector2(.5f,.5f));
            return _sprite;
        }

        void OnDestroy()
        {
            if (_sprite) Destroy(_sprite);
            if (_texture) Destroy(_texture);
        }
    }
}
