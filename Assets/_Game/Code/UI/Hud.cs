using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace HBA
{
    /// <summary>Экранный интерфейс: конфеты, свечи-таймер, возраст, подсказка действия, субтитры мамы,
    /// находки, маска, веки (пробуждение), затемнение, титульный экран. Собирается кодом.</summary>
    public class Hud : MonoBehaviour
    {
        static readonly Color Ink = new(0.16f, 0.1f, 0.14f);
        static readonly Color Cream = new(1f, 0.97f, 0.9f);

        Game _g;
        Canvas _canvas;
        Text _candy, _age, _prompt, _subtitle, _toast, _mask, _nightHint;
        Image _subtitleBg, _toastBg, _fade, _lidTop, _lidBottom, _cross;
        RectTransform _candleRow;
        readonly List<(Image wax, Image flame)> _candleIcons = new();
        float _subtitleUntil, _toastUntil, _candyPulse;
        int _shownCandy = -1;
        GameObject _title;
        Text _titleHint;

        public static Hud Create(Game g)
        {
            var c = Ui.Canvas("HUD", 10, g.transform);
            var h = c.gameObject.AddComponent<Hud>();
            h._g = g;
            h._canvas = c;
            h.Build();
            return h;
        }

        void Build()
        {
            var root = _canvas.transform;
            _cross = Ui.Box(root, new Color(1, 1, 1, 0.8f), "Cross");
            var crt = _cross.rectTransform;
            crt.sizeDelta = new Vector2(7, 7);

            var cr = Ui.Rect("Candy", root, new Vector2(1, 1), new Vector2(-40, -30), new Vector2(520, 80), new Vector2(1, 1));
            _candy = Ui.Label(cr, "", 54, TextAnchor.UpperRight, Cream);
            Ui.Stretch(_candy.rectTransform, 0);
            Ui.Shadowed(_candy, 3);

            var ar = Ui.Rect("Age", root, new Vector2(0, 1), new Vector2(40, -30), new Vector2(700, 110), new Vector2(0, 1));
            _age = Ui.Label(ar, "", 40, TextAnchor.UpperLeft, Cream);
            Ui.Stretch(_age.rectTransform, 0);
            Ui.Shadowed(_age, 3);

            _candleRow = Ui.Rect("Candles", root, new Vector2(0.5f, 1), new Vector2(0, -36), new Vector2(900, 90), new Vector2(0.5f, 1));

            var pr = Ui.Rect("Prompt", root, new Vector2(0.5f, 0.5f), new Vector2(0, -90), new Vector2(900, 60));
            _prompt = Ui.Label(pr, "", 38, TextAnchor.MiddleCenter, Cream);
            Ui.Stretch(_prompt.rectTransform, 0);
            Ui.Shadowed(_prompt, 3);

            var sr = Ui.Rect("Subtitle", root, new Vector2(0.5f, 0), new Vector2(0, 70), new Vector2(1300, 90), new Vector2(0.5f, 0));
            _subtitleBg = Ui.Box(sr, new Color(0, 0, 0, 0.55f));
            Ui.Stretch(_subtitleBg.rectTransform, 0);
            _subtitle = Ui.Label(sr, "", 38, TextAnchor.MiddleCenter, Cream);
            Ui.Stretch(_subtitle.rectTransform, 12);
            sr.gameObject.SetActive(false);

            var tr = Ui.Rect("Toast", root, new Vector2(0.5f, 0.5f), new Vector2(0, 230), new Vector2(1200, 110));
            _toastBg = Ui.Box(tr, new Color(0.98f, 0.94f, 0.82f, 0.95f));
            Ui.Stretch(_toastBg.rectTransform, 0);
            _toast = Ui.Label(tr, "", 36, TextAnchor.MiddleCenter, Ink);
            Ui.Stretch(_toast.rectTransform, 16);
            tr.gameObject.SetActive(false);

            var mr = Ui.Rect("Mask", root, new Vector2(0, 0), new Vector2(40, 40), new Vector2(700, 60), new Vector2(0, 0));
            _mask = Ui.Label(mr, "", 32, TextAnchor.LowerLeft, Cream);
            Ui.Stretch(_mask.rectTransform, 0);
            Ui.Shadowed(_mask, 2);

            var nr = Ui.Rect("NightHint", root, new Vector2(0.5f, 1), new Vector2(0, -40), new Vector2(1200, 60), new Vector2(0.5f, 1));
            _nightHint = Ui.Label(nr, "", 34, TextAnchor.UpperCenter, new Color(0.75f, 0.8f, 1f));
            Ui.Stretch(_nightHint.rectTransform, 0);
            Ui.Shadowed(_nightHint, 2);

            _lidTop = Ui.Box(root, Color.black, "LidTop");
            _lidTop.rectTransform.anchorMin = new Vector2(0, 0.5f);
            _lidTop.rectTransform.anchorMax = new Vector2(1, 1);
            _lidTop.rectTransform.offsetMin = _lidTop.rectTransform.offsetMax = Vector2.zero;
            _lidBottom = Ui.Box(root, Color.black, "LidBottom");
            _lidBottom.rectTransform.anchorMin = new Vector2(0, 0);
            _lidBottom.rectTransform.anchorMax = new Vector2(1, 0.5f);
            _lidBottom.rectTransform.offsetMin = _lidBottom.rectTransform.offsetMax = Vector2.zero;
            SetLids(0);

            _fade = Ui.Box(root, Color.black, "Fade");
            Ui.Stretch(_fade.rectTransform, 0);
            SetFade(1);
        }

        // ---------- титульный экран ----------

        /// <summary>Ждёт клика. Возвращает через callback true, если игрок выбрал «Начать заново».</summary>
        public IEnumerator Title(bool hasSave, System.Action<bool> chosen)
        {
            _title = Ui.Rect("Title", _canvas.transform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1600, 700)).gameObject;
            var t1 = Ui.Label(_title.transform, "С ДНЁМ РОЖДЕНИЯ!!", 110, TextAnchor.MiddleCenter, new Color(1f, 0.6f, 0.75f));
            t1.rectTransform.anchoredPosition = new Vector2(0, 140);
            t1.rectTransform.sizeDelta = new Vector2(1600, 160);
            var t2 = Ui.Label(_title.transform, "HAPPY BIRTHDAY AGAIN", 44, TextAnchor.MiddleCenter, Cream);
            t2.rectTransform.anchoredPosition = new Vector2(0, 40);
            t2.rectTransform.sizeDelta = new Vector2(1600, 70);
            string hint = hasSave
                ? $"ЛКМ — проснуться (тебе снова {_g.balance.firstAge + Progress.D.day - 1})\nR — начать заново"
                : "ЛКМ — проснуться";
            _titleHint = Ui.Label(_title.transform, hint, 36, TextAnchor.MiddleCenter, new Color(0.8f, 0.8f, 0.85f));
            _titleHint.rectTransform.anchoredPosition = new Vector2(0, -150);
            _titleHint.rectTransform.sizeDelta = new Vector2(1600, 140);
            _title.transform.SetAsLastSibling();
            PlayerMotor.LockCursor(false);
            bool reset = false;
            while (true)
            {
                var kb = Keyboard.current;
                var mouse = Mouse.current;
                if (mouse != null && mouse.leftButton.wasPressedThisFrame) break;
                if (kb != null && (kb.enterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame)) break;
                if (hasSave && kb != null && kb.rKey.wasPressedThisFrame) { reset = true; break; }
                if (Game.SkipTitle) break;
                yield return null;
            }
            Destroy(_title);
            PlayerMotor.LockCursor(true);
            chosen(reset);
        }

        // ---------- затемнение и веки ----------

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

        void SetLids(float closed)
        {
            float k = Mathf.Clamp01(closed) * 0.5f;
            _lidTop.rectTransform.anchorMin = new Vector2(0, 1f - k);
            _lidBottom.rectTransform.anchorMax = new Vector2(1, k);
            _lidTop.enabled = _lidBottom.enabled = closed > 0.001f;
        }

        /// <summary>Пробуждение: веки приоткрываются, моргают, открываются.</summary>
        public IEnumerator OpenEyes()
        {
            SetLids(1);
            SetFade(0);
            float[] keys = { 1f, 0.75f, 0.95f, 0.45f, 1f, 0.6f, 0f };
            float[] times = { 0.5f, 0.6f, 0.25f, 0.6f, 0.2f, 0.45f, 0.7f };
            float cur = 1f;
            for (int i = 0; i < keys.Length; i++)
            {
                float from = cur;
                for (float t = 0; t < times[i]; t += Time.deltaTime)
                {
                    SetLids(Mathf.Lerp(from, keys[i], Ease.InOutCubic(t / times[i])));
                    yield return null;
                }
                cur = keys[i];
            }
            SetLids(0);
        }

        // ---------- сообщения ----------

        public void Subtitle(string who, string line, float seconds)
        {
            _subtitle.text = string.IsNullOrEmpty(who) ? line : $"<color=#ffb3c7>{who}:</color> {line}";
            _subtitle.transform.parent.gameObject.SetActive(true);
            _subtitleUntil = Time.time + seconds;
        }

        public void Toast(string text, float seconds)
        {
            _toast.text = text;
            _toast.transform.parent.gameObject.SetActive(true);
            _toastUntil = Time.time + seconds;
        }

        // ---------- каждый кадр ----------

        void Update()
        {
            if (_g == null) return;
            var phase = _g.Phase;
            bool play = phase is Phase.Day or Phase.Night or Phase.Dusk;
            bool ui = _g.UiBlocksInput;

            // подсказка действия
            var f = _g.player.Focused;
            if (f != null && play && !ui)
            {
                _prompt.text = f.CanInteract ? $"<b>[E]</b> {f.Prompt}" : $"<color=#bbbbbb>{f.BlockedPrompt}</color>";
            }
            else _prompt.text = "";
            _cross.enabled = play && !ui;

            // конфеты
            if (_shownCandy != Progress.D.candy)
            {
                if (_shownCandy >= 0 && Progress.D.candy > _shownCandy) _candyPulse = 1f;
                _shownCandy = Progress.D.candy;
                _candy.text = $"Конфеты: {_shownCandy}";
            }
            _candyPulse = Mathf.MoveTowards(_candyPulse, 0, Time.deltaTime * 4f);
            _candy.rectTransform.localScale = Vector3.one * (1f + _candyPulse * 0.15f);
            bool hudOn = phase != Phase.Title && phase != Phase.Wake && phase != Phase.Sleep;
            _candy.enabled = hudOn || phase == Phase.Sleep;

            _age.enabled = hudOn;
            _age.text = $"Тебе {_g.Age} {YearsWord(_g.Age)}\n<size=30>День рождения №{Progress.D.day}</size>";

            UpdateCandles(phase == Phase.Day);
            _nightHint.text = phase == Phase.Night && !ui ? "Ночь. Можно только задуть свечи и лечь спать." : "";

            if (EchoMask.Unlocked && phase == Phase.Day)
                _mask.text = _g.echo.On ? $"<color=#9fc6ff>Маска надета: конфеты ×{_g.balance.maskMultiplier:0.#}</color>  [Q] снять" : "[Q] Надеть маску для сна";
            else _mask.text = "";

            if (_subtitle.transform.parent.gameObject.activeSelf && Time.time > _subtitleUntil) _subtitle.transform.parent.gameObject.SetActive(false);
            if (_toast.transform.parent.gameObject.activeSelf && Time.time > _toastUntil) _toast.transform.parent.gameObject.SetActive(false);
        }

        static string YearsWord(int n)
        {
            int a = n % 100, b = n % 10;
            if (a is >= 11 and <= 14) return "лет";
            if (b == 1) return "год";
            if (b is >= 2 and <= 4) return "года";
            return "лет";
        }

        void UpdateCandles(bool show)
        {
            var cake = _g.cake;
            _candleRow.gameObject.SetActive(show && cake.Count > 0);
            if (!show) return;
            if (_candleIcons.Count != cake.Count) RebuildCandles(cake.Count);
            for (int i = 0; i < _candleIcons.Count; i++)
            {
                var (wax, flame) = _candleIcons[i];
                float burn = cake.BurnOf(i);
                wax.rectTransform.sizeDelta = new Vector2(wax.rectTransform.sizeDelta.x, Mathf.Lerp(6f, 54f, 1f - burn));
                bool lit = cake.IsLit(i);
                flame.enabled = lit;
                if (lit)
                {
                    flame.rectTransform.anchoredPosition = new Vector2(0, Mathf.Lerp(6f, 54f, 1f - burn) + 10f);
                    float fl = 1f + Mathf.Sin(Time.time * 15f + i) * 0.15f;
                    flame.rectTransform.localScale = new Vector3(1, fl, 1);
                }
                wax.color = i < cake.Current ? new Color(0.5f, 0.45f, 0.5f, 0.6f) : _g.kit.candleColors[i % _g.kit.candleColors.Length];
            }
        }

        void RebuildCandles(int n)
        {
            foreach (Transform c in _candleRow) Destroy(c.gameObject);
            _candleIcons.Clear();
            float step = Mathf.Min(40f, 880f / Mathf.Max(1, n));
            for (int i = 0; i < n; i++)
            {
                var slot = Ui.Rect("C" + i, _candleRow, new Vector2(0.5f, 0), new Vector2((i - (n - 1) / 2f) * step, 0), new Vector2(16, 90), new Vector2(0.5f, 0));
                var wax = Ui.Box(slot, Color.white, "Wax");
                wax.rectTransform.anchorMin = wax.rectTransform.anchorMax = new Vector2(0.5f, 0);
                wax.rectTransform.pivot = new Vector2(0.5f, 0);
                wax.rectTransform.anchoredPosition = Vector2.zero;
                wax.rectTransform.sizeDelta = new Vector2(14, 54);
                var flame = Ui.Box(slot, new Color(1f, 0.75f, 0.25f), "Flame");
                flame.rectTransform.anchorMin = flame.rectTransform.anchorMax = new Vector2(0.5f, 0);
                flame.rectTransform.sizeDelta = new Vector2(10, 18);
                flame.rectTransform.localRotation = Quaternion.Euler(0, 0, 45);
                _candleIcons.Add((wax, flame));
            }
        }
    }
}
