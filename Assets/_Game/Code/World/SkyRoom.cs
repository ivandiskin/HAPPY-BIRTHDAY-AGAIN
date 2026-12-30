using System.Collections;
using UnityEngine;

namespace HBA
{
    /// <summary>За последней стеной: нарисованное небо, лестница и чёрная дверь. Вдали кто-то стоит и исчезает, если подойти.
    /// Дверь приоткрывается сама; кто шагнёт в неё, снова окажется на утренней траве.</summary>
    public class SkyRoom : MonoBehaviour
    {
        public Transform leaf, doorPoint;
        public TallFigure figure;
        public Transform figureSpot;
        public float openAngle = 78f, vanishAt = 9f;

        Quaternion _rest;
        float _angle;
        bool _creaked, _taken, _figureShown;

        void Awake() { if (leaf) _rest = leaf.localRotation; }

        void OnEnable()
        {
            _angle = 0f;
            _creaked = _taken = _figureShown = false;
            if (leaf) leaf.localRotation = _rest;
            if (figure) figure.Hide();
        }

        void Update()
        {
            var g = Game.I;
            if (!g || !g.player || _taken || !doorPoint) return;
            Vector3 p = g.player.transform.position;
            // Комната оживает, когда игрок подходит к пролому с площадки (стена неба — z = 17.6 в этой группе).
            if (transform.InverseTransformPoint(p).z < 14f) return;
            if (!_figureShown && figure && figureSpot)
            {
                _figureShown = true;
                figure.Glimpse(figureSpot.position, p, false, vanishAt, 30f);
            }
            float d = Vector3.Distance(p, doorPoint.position);
            if (d < 3.2f && !_creaked)
            {
                _creaked = true;
                Sfx.Play(g.sfx.creak, doorPoint.position + Vector3.up, 0.8f, 0.62f, 0.02f);
                Sfx.Duck(1f, 2.5f, 2f);
                if (figure) figure.Hide();
            }
            if (_creaked)
            {
                _angle = Mathf.MoveTowards(_angle, openAngle, Time.deltaTime * 38f);
                leaf.localRotation = Quaternion.Inverse(leaf.parent.rotation) * Quaternion.AngleAxis(_angle, Vector3.up) * leaf.parent.rotation * _rest;
            }
            if (d < 0.75f && _angle > openAngle * 0.5f && g.Phase == Phase.Day) StartCoroutine(StepThrough(g));
        }

        IEnumerator StepThrough(Game g)
        {
            _taken = true;
            g.player.Frozen = true;
            if (Soundscape.I) Soundscape.I.Whimper(doorPoint.position, 0.4f);
            yield return g.Hud.FadeTo(1f, 0.7f);
            g.player.SetPose(g.spawn.position, g.spawn.eulerAngles.y, 4f);
            yield return new WaitForSeconds(0.9f);
            g.player.Frozen = false;
            yield return g.Hud.FadeTo(0f, 1.2f);
            _taken = _creaked = false;
            _angle = 0f;
            leaf.localRotation = _rest;
        }
    }
}
