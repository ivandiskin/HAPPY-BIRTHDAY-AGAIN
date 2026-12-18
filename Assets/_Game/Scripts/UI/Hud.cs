using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace HBA
{
    /// <summary>Всё на экране: прицел, подсказка "E – …", обучающая подсказка, счётчик конфет, пауза.</summary>
    public class Hud : MonoBehaviour
    {
        public PlayerController player;
        public Text prompt;
        public Text hint;
        public CanvasGroup counterGroup;
        public Text counter;
        public RectTransform counterPop;
        public Image crosshair;

        [Header("Пауза")]
        public GameObject pausePanel;
        public Button resumeButton;
        public Button shakeButton;
        public Text shakeLabel;
        public Button quitButton;

        public bool Paused { get; private set; }

        float _hintAlpha, _hintTarget;
        float _pop;
        Game G => Game.I;

        void Start()
        {
            CameraShake.Enabled = PlayerPrefs.GetInt("hba_shake", 1) == 1;
            G.CandyChanged += OnCandy;
            counterGroup.alpha = G.Data.everHadCandy ? 1 : 0;
            counter.text = G.Data.candy.ToString();
            hint.text = "";
            pausePanel.SetActive(false);
            resumeButton.onClick.AddListener(() => SetPaused(false));
            shakeButton.onClick.AddListener(ToggleShake);
            quitButton.onClick.AddListener(() => { G.Save(); Application.Quit(); });
            UpdateShakeLabel();
        }

        void OnCandy()
        {
            counter.text = G.Data.candy.ToString();
            if (G.Data.everHadCandy) counterGroup.alpha = Mathf.Max(counterGroup.alpha, 0.01f);
            _pop = 1f;
        }

        public void ShowHint(string text)
        {
            hint.text = text;
            _hintTarget = 1;
        }

        public void HideHint() => _hintTarget = 0;

        /// <summary>Мягко "напомнить" уже показанную подсказку.</summary>
        public void PulseHint() { _hintAlpha = 0.2f; }

        void Update()
        {
            var kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame && !G.Finished) SetPaused(!Paused);

            // счётчик появляется при первой конфете и подпрыгивает
            if (G.Data.everHadCandy && counterGroup.alpha < 1) counterGroup.alpha = Mathf.MoveTowards(counterGroup.alpha, 1, Time.unscaledDeltaTime * 3f);
            _pop = Mathf.MoveTowards(_pop, 0, Time.unscaledDeltaTime * 5f);
            counterPop.localScale = Vector3.one * (1f + 0.25f * Ease.OutBack(_pop) * _pop);

            _hintAlpha = Mathf.MoveTowards(_hintAlpha, _hintTarget, Time.unscaledDeltaTime * 2.5f);
            var c = hint.color; c.a = _hintAlpha; hint.color = c;

            var f = player.Focused;
            prompt.text = f != null && !Paused ? f.Prompt : "";
            crosshair.enabled = !Paused && !G.Finished;
            crosshair.transform.localScale = Vector3.one * (f != null ? 1.8f : 1f);
        }

        public void SetPaused(bool on)
        {
            Paused = on;
            HitStop.Paused = on;
            Time.timeScale = on ? 0 : HitStop.BaseScale;
            pausePanel.SetActive(on);
            player.Frozen = on;
            PlayerController.LockCursor(!on);
            AudioListener.pause = on;
        }

        void ToggleShake()
        {
            CameraShake.Enabled = !CameraShake.Enabled;
            PlayerPrefs.SetInt("hba_shake", CameraShake.Enabled ? 1 : 0);
            UpdateShakeLabel();
        }

        void UpdateShakeLabel() => shakeLabel.text = CameraShake.Enabled ? "Тряска камеры: да" : "Тряска камеры: нет";
    }
}
