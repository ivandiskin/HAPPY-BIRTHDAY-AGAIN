using System.Collections;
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
        Image _fade, _cross, _candyIcon;
        float _subtitleUntil, _candyPulse, _hitPulse;
        Color _hitColor = Color.white;
        int _shownCandy = -1;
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

            var cr = Ui.Rect("Candy", root, new Vector2(1, 1), new Vector2(-44, -34), new Vector2(420, 80), new Vector2(1, 1));
            _candyIcon = Ui.Box(cr, Pink, "Icon");
            var irt = _candyIcon.rectTransform;
            irt.anchorMin = irt.anchorMax = new Vector2(1, 0.5f);
            irt.anchoredPosition = new Vector2(-24, 0);
            irt.sizeDelta = new Vector2(34, 34);
            irt.localRotation = Quaternion.Euler(0, 0, 45);
            _candy = Ui.Label(cr, "", 56, TextAnchor.MiddleRight, Cream);
            Ui.Stretch(_candy.rectTransform, 0);
            _candy.rectTransform.offsetMax = new Vector2(-62, 0);
            var co = _candy.gameObject.AddComponent<Outline>();
            co.effectColor = new Color(0.15f, 0.05f, 0.12f, 0.8f);
            co.effectDistance = new Vector2(2, -2);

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

            _fade = Ui.Box(root, Color.black, "Fade");
            Ui.Stretch(_fade.rectTransform, 0);
            SetFade(1);

            var br = Ui.Rect("Big", root, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1600, 200));
            _big = Ui.Label(br, "", 88, TextAnchor.MiddleCenter, Cream);
            Ui.Stretch(_big.rectTransform, 0);
        }

        // ---------- титульный экран ----------

        /// <summary>Ждёт клика. Возвращает через callback true, если игрок выбрал «Начать заново».</summary>
        public IEnumerator Title(bool hasSave, System.Action<bool> chosen)
        {
            _title = Ui.Rect("Title", _canvas.transform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1600, 700)).gameObject;
            var t1 = Ui.Label(_title.transform, "С ДНЁМ РОЖДЕНИЯ!", 110, TextAnchor.MiddleCenter, Pink);
            t1.rectTransform.anchoredPosition = new Vector2(0, 140);
            t1.rectTransform.sizeDelta = new Vector2(1600, 160);
            var t2 = Ui.Label(_title.transform, "HAPPY BIRTHDAY AGAIN", 44, TextAnchor.MiddleCenter, Cream);
            t2.rectTransform.anchoredPosition = new Vector2(0, 40);
            t2.rectTransform.sizeDelta = new Vector2(1600, 70);
            string hint = hasSave ? "ЛКМ — продолжить праздник\nR — начать заново" : "ЛКМ — начать праздник";
            var t3 = Ui.Label(_title.transform, hint + "\n\n<size=26>WASD — ходить   ЛКМ — бить   E — лечь спать</size>", 36, TextAnchor.MiddleCenter, new Color(0.8f, 0.8f, 0.85f));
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

        // ---------- затемнение ----------

        public void SetFade(float a) => _fade.color = new Color(0, 0, 0, a);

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

        void Update()
        {
            if (_g == null) return;
            _hitPulse = Mathf.MoveTowards(_hitPulse, 0f, Time.unscaledDeltaTime * 6f);
            _cross.rectTransform.localScale = Vector3.one * (1f + _hitPulse * 1.1f);
            _cross.color = Color.Lerp(Color.white, _hitColor, Mathf.Clamp01(_hitPulse * 1.5f));
            var phase = _g.Phase;
            bool play = phase is Phase.Day or Phase.Night or Phase.Morning;
            bool ui = _g.UiBlocksInput;

            var f = _g.player.Focused;
            _prompt.text = f != null && play && !ui && f.CanInteract ? $"<b>[E]</b> {f.Prompt}" : "";
            _cross.enabled = play && !ui;

            if (_shownCandy != Progress.D.candy)
            {
                if (_shownCandy >= 0 && Progress.D.candy > _shownCandy) _candyPulse = 1f;
                _shownCandy = Progress.D.candy;
                _candy.text = _shownCandy.ToString();
            }
            _candyPulse = Mathf.MoveTowards(_candyPulse, 0, Time.deltaTime * 4f);
            _candy.rectTransform.localScale = Vector3.one * (1f + _candyPulse * 0.18f);
            bool hudOn = phase is Phase.Day or Phase.Night or Phase.Morning;
            _candy.enabled = _candyIcon.enabled = hudOn;

            _mask.text = EchoMask.Unlocked && phase == Phase.Day
                ? (_g.echo.On ? $"Маска надета: конфеты ×{_g.balance.maskMultiplier:0.#}   [Q] снять" : "[Q] надеть маску сна")
                : "";

            if (Time.time > _subtitleUntil) _subtitle.text = "";
        }
    }
}
