using System.Collections;
using UnityEngine;

namespace HBA
{
    /// <summary>Руки в кадре. Днём правая держит биту, утром руки трут глаза, ночью они внизу, связанные верёвкой.</summary>
    public class Hands : MonoBehaviour
    {
        public enum Mode { Hidden, HoldBat, RubEyes, Tied }

        public Transform left, right;
        [Tooltip("Узел биты: днём правая рука повторяет его движение.")]
        public Transform batHolder;
        [Tooltip("Верёвка между запястьями (видна только ночью).")]
        public GameObject rope;
        public Vector3 gripOffset = new(0, 0, 0.02f);

        public Mode Current { get; private set; } = Mode.Hidden;

        static readonly Vector3 LHidden = new(-0.3f, -0.95f, 0.3f), RHidden = new(0.3f, -0.95f, 0.3f);
        static readonly Vector3 LEyes = new(-0.06f, -0.03f, 0.2f), REyes = new(0.06f, -0.03f, 0.2f);
        static readonly Vector3 LTied = new(-0.045f, -0.42f, 0.44f), RTied = new(0.045f, -0.42f, 0.44f);

        float _blend = 1f;
        Vector3 _lFrom, _rFrom;
        Quaternion _lRotFrom, _rRotFrom;

        void Start() => Set(Mode.Hidden, true);

        public void Set(Mode m, bool instant = false)
        {
            _lFrom = left.localPosition; _rFrom = right.localPosition;
            _lRotFrom = left.localRotation; _rRotFrom = right.localRotation;
            Current = m;
            _blend = instant ? 1f : 0f;
            if (rope) rope.SetActive(m == Mode.Tied);
        }

        /// <summary>Потереть глаза: руки поднимаются к лицу и делают пару кругов.</summary>
        public IEnumerator RubEyes(float duration)
        {
            Set(Mode.RubEyes);
            yield return new WaitForSeconds(duration);
            Set(Mode.Hidden);
            yield return new WaitForSeconds(0.35f);
        }

        static readonly Vector3 LElbow = new(-0.32f, -0.8f, 0.02f), RElbow = new(0.32f, -0.8f, 0.02f);

        static Quaternion Arm(Vector3 fist, Vector3 elbow) => Quaternion.LookRotation(fist - elbow, Vector3.up);

        void LateUpdate()
        {
            _blend = Mathf.Min(1f, _blend + Time.deltaTime / 0.35f);
            float e = Ease.OutCubic(_blend);
            Vector3 lp, rp;
            switch (Current)
            {
                case Mode.RubEyes:
                    float t = Time.time * 7f;
                    lp = LEyes + new Vector3(Mathf.Cos(t) * 0.015f, Mathf.Sin(t) * 0.012f, 0);
                    rp = REyes + new Vector3(Mathf.Cos(t + 2f) * 0.015f, Mathf.Sin(t + 2f) * 0.012f, 0);
                    break;
                case Mode.Tied:
                    float sway = Mathf.Sin(Time.time * 1.3f) * 0.01f;
                    lp = LTied + new Vector3(0, sway, 0);
                    rp = RTied + new Vector3(0, sway, 0);
                    break;
                case Mode.HoldBat:
                    lp = LHidden;
                    rp = batHolder ? batHolder.localPosition + batHolder.localRotation * gripOffset : RHidden;
                    break;
                default:
                    lp = LHidden; rp = RHidden;
                    break;
            }
            Quaternion lr = Arm(lp, LElbow), rr = Arm(rp, RElbow);
            left.localPosition = Vector3.Lerp(_lFrom, lp, e);
            right.localPosition = Vector3.Lerp(_rFrom, rp, e);
            left.localRotation = Quaternion.Slerp(_lRotFrom, lr, e);
            right.localRotation = Quaternion.Slerp(_rRotFrom, rr, e);
            if (_blend >= 1f)
            {
                _lFrom = lp; _rFrom = rp; _lRotFrom = lr; _rRotFrom = rr;
            }
        }
    }
}
