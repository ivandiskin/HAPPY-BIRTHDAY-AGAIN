using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace HBA
{
    /// <summary>Задул свечи → темнота → свет, на открытке +1 год, висит новая маленькая пиньята → итоги.</summary>
    public class Finale : MonoBehaviour
    {
        public PlayerController player;
        public PinataHanger hanger;
        public Hud hud;
        public Image blackout;
        public Text yearCard;
        [TextArea] public string yearCardFormat = "С днём\nрождения!\nТебе {0}";
        public GameObject endPanel;
        public Text endStats;
        public Button againButton;
        public Light[] roomLights;
        public AudioSource music;

        Game G => Game.I;
        float[] _lightBase;

        void Start()
        {
            endPanel.SetActive(false);
            SetBlack(0);
            againButton.onClick.AddListener(Again);
            UpdateCard();
            _lightBase = new float[roomLights.Length];
            for (int i = 0; i < roomLights.Length; i++) _lightBase[i] = roomLights[i] ? roomLights[i].intensity : 0;
        }

        void UpdateCard() { if (yearCard) yearCard.text = string.Format(yearCardFormat, G.Data.year); }

        public void Begin(CandleCake cake) => StartCoroutine(Run(cake));

        IEnumerator Run(CandleCake cake)
        {
            player.Frozen = true;
            G.Finished = true;
            Sfx.Play(G.style.blow, cake.transform.position, 1f, 1f, 0f);
            yield return new WaitForSeconds(0.25f);
            // свечи гаснут по очереди
            foreach (var f in cake.flames) { f.SetActive(false); yield return new WaitForSeconds(0.07f); }

            // темнота
            for (float t = 0; t < 0.5f; t += Time.deltaTime)
            {
                float k = t / 0.5f;
                SetBlack(k);
                SetLights(1 - k);
                if (music) music.volume = Mathf.Lerp(music.volume, 0, k);
                yield return null;
            }
            SetBlack(1);
            SetLights(0);
            AudioListener.volume = 0.3f;
            yield return new WaitForSeconds(1.8f);

            // пока темно — комната "перезапускается"
            G.Data.year++;
            G.Save();
            UpdateCard();
            cake.ResetCandles();
            hanger.HangForEpilogue(0, 0.6f);

            AudioListener.volume = 1f;
            Sfx.Play2D(G.style.lampClank, 0.8f, 1.4f); // щелчок выключателя
            SetLights(1);
            for (float t = 0; t < 0.8f; t += Time.deltaTime) { SetBlack(1 - t / 0.8f); yield return null; }
            SetBlack(0);
            if (music) music.volume = 0.25f;

            yield return new WaitForSeconds(1.8f);
            int sec = Mathf.RoundToInt(G.Data.playTime);
            endStats.text = $"Время: {sec / 60}:{sec % 60:00}\nУдаров: {G.Data.hits}\nНа открытке теперь {G.Data.year}";
            endPanel.SetActive(true);
            PlayerController.LockCursor(false);
        }

        void SetBlack(float a)
        {
            if (!blackout) return;
            blackout.enabled = a > 0.001f;
            var c = blackout.color; c.a = a; blackout.color = c;
        }

        void SetLights(float k)
        {
            if (_lightBase == null) return;
            for (int i = 0; i < roomLights.Length; i++) if (roomLights[i]) roomLights[i].intensity = _lightBase[i] * k;
        }

        void Again()
        {
            G.ResetProgress(G.Data.year);
            Time.timeScale = 1;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }
    }
}
