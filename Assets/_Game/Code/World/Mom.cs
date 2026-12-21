using UnityEngine;
using UnityEngine.UI;

namespace HBA
{
    /// <summary>Мама. Слишком высокая, вместо лица — яркая маска с улыбкой. Днём машет из двора,
    /// ночью стоит у кровати с тортом. Голова поворачивается за игроком быстрее тела.</summary>
    public class Mom : MonoBehaviour
    {
        public Transform body;
        public Transform head;
        public Transform armL, armR;
        [Tooltip("Куда ставится торт, когда мама его держит.")]
        public Transform cakeAnchor;
        public Transform dayPoint;

        public bool Waving { get; set; }
        public bool HoldingCake { get; private set; }

        Canvas _bubble;
        Text _bubbleText;
        Image _bubbleBg;
        float _bubbleUntil;
        bool _tutorial;
        readonly bool[] _done = new bool[3];
        float _headYaw;

        void Start() => BuildBubble();

        void BuildBubble()
        {
            var go = new GameObject("Bubble", typeof(Canvas), typeof(CanvasScaler));
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0, 2.95f, 0);
            _bubble = go.GetComponent<Canvas>();
            _bubble.renderMode = RenderMode.WorldSpace;
            var rt = (RectTransform)go.transform;
            rt.sizeDelta = new Vector2(620, 240);
            rt.localScale = Vector3.one * 0.0034f;
            _bubbleBg = Ui.Box(go.transform, new Color(1f, 0.98f, 0.92f, 0.96f));
            Ui.Stretch(_bubbleBg.rectTransform, 0);
            _bubbleText = Ui.Label(go.transform, "", 38, TextAnchor.MiddleLeft, new Color(0.15f, 0.1f, 0.12f));
            Ui.Stretch(_bubbleText.rectTransform, 22);
            go.SetActive(false);
        }

        public void GoTo(Transform point)
        {
            transform.SetPositionAndRotation(point.position, point.rotation);
        }

        public void HoldCake(CandleCake cake, bool hold)
        {
            HoldingCake = hold;
            if (hold) cake.PlaceOn(cakeAnchor);
        }

        /// <summary>Сказать фразу: пузырь над головой и субтитр внизу экрана.</summary>
        public void Say(string line, float seconds = 4.5f)
        {
            if (_tutorial) return;
            _bubbleText.text = line;
            _bubbleText.fontSize = 40;
            _bubble.gameObject.SetActive(true);
            _bubbleUntil = Time.time + seconds;
            Game.I?.Hud?.Subtitle("Мама", line, seconds);
            var g = Game.I;
            if (g && g.sfx) Sfx.Play(g.sfx.squeak, head.position, 0.25f, 0.7f, 0.15f);
        }

        /// <summary>Тутор первого дня: три шага в пузыре.</summary>
        public void ShowTutorial(bool on)
        {
            _tutorial = on;
            for (int i = 0; i < _done.Length; i++) _done[i] = false;
            _bubble.gameObject.SetActive(on);
            if (on) RefreshTutorial();
        }

        public void TutorialStepDone(int i)
        {
            if (!_tutorial || i >= _done.Length || _done[i]) return;
            _done[i] = true;
            RefreshTutorial();
        }

        void RefreshTutorial()
        {
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < Lines.TutorialSteps.Length; i++)
            {
                string s = $"{i + 1}: {Lines.TutorialSteps[i]}";
                sb.AppendLine(_done[i] ? $"<color=#3a9a4a>{s}  — да!</color>" : s);
            }
            _bubbleText.text = sb.ToString().TrimEnd();
            _bubbleText.fontSize = 36;
        }

        void Update()
        {
            var g = Game.I;
            if (_bubble && _bubble.gameObject.activeSelf && !_tutorial && Time.time > _bubbleUntil) _bubble.gameObject.SetActive(false);
            if (g == null) return;
            Vector3 cam = g.player.cam.transform.position;
            if (_bubble && _bubble.gameObject.activeSelf)
                _bubble.transform.rotation = Quaternion.LookRotation(_bubble.transform.position - cam);

            // тело медленно разворачивается к игроку, голова — быстро и дальше, чем можно
            Vector3 to = cam - transform.position;
            to.y = 0;
            if (to.sqrMagnitude > 0.01f)
            {
                var want = Quaternion.LookRotation(to);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, want, 35f * Time.deltaTime);
                float rel = Mathf.DeltaAngle(transform.eulerAngles.y, want.eulerAngles.y);
                _headYaw = Mathf.MoveTowardsAngle(_headYaw, Mathf.Clamp(rel, -150f, 150f), 240f * Time.deltaTime);
                if (head) head.localRotation = Quaternion.Euler(0, _headYaw, Mathf.Sin(Time.time * 0.7f) * 6f);
            }

            float t = Time.time;
            if (HoldingCake)
            {
                if (armL) armL.localRotation = Quaternion.Euler(-75, 0, 10);
                if (armR) armR.localRotation = Quaternion.Euler(-75, 0, -10);
            }
            else
            {
                if (armL) armL.localRotation = Quaternion.Euler(0, 0, -8 - Mathf.Sin(t * 1.1f) * 2f);
                if (armR) armR.localRotation = Waving
                    ? Quaternion.Euler(0, 0, 150 + Mathf.Sin(t * 7f) * 25f)
                    : Quaternion.Euler(0, 0, 8 + Mathf.Sin(t * 1.1f) * 2f);
            }
            if (body) body.localScale = new Vector3(1, 1 + Mathf.Sin(t * 1.4f) * 0.01f, 1);
        }
    }
}
