using System.Collections;
using UnityEngine;

namespace HBA
{
    /// <summary>Домик за спиной игрока. Днём дверь закрыта. Ночью она открывается сама, на траву ложится полоса тёплого света.
    /// Внутри одна спальня: зеркало слева, кровать справа, мама с тортом между ними.</summary>
    public class House : MonoBehaviour
    {
        public Transform door;
        public Collider doorBlocker;
        public float openAngle = 100f;
        public Light[] nightLights;
        public Transform momSpot, momLookAt;
        [Tooltip("Объём комнаты: внутри — значит игрок дома.")]
        public BoxCollider interior;

        Quaternion _doorClosed;
        bool _init;

        void Init()
        {
            if (_init) return;
            _init = true;
            if (door) _doorClosed = door.localRotation;
        }

        void Awake() => Init();

        public bool PlayerInside(Vector3 p)
        {
            if (!interior) return false;
            Vector3 l = interior.transform.InverseTransformPoint(p) - interior.center;
            Vector3 h = interior.size * 0.5f;
            return Mathf.Abs(l.x) < h.x && Mathf.Abs(l.z) < h.z && l.y > -h.y - 0.5f && l.y < h.y;
        }

        public void CloseInstant()
        {
            Init();
            if (door) door.localRotation = _doorClosed;
            if (doorBlocker) doorBlocker.enabled = true;
        }

        public void SetNight(bool on)
        {
            if (nightLights != null) foreach (var l in nightLights) if (l) l.enabled = on;
        }

        public IEnumerator OpenDoor()
        {
            Init();
            var g = Game.I;
            if (g && g.sfx && door)
            {
                Sfx.Play(g.sfx.thud, door.position, 0.3f, 1.5f); // щёлкнул засов
                Sfx.PlayDelayed(g.sfx.creak, door.position, 0.08f, 0.8f, 0.9f);
            }
            if (doorBlocker) doorBlocker.enabled = false;
            Quaternion open = _doorClosed * Quaternion.Euler(0, openAngle, 0);
            for (float t = 0; t < 1.3f; t += Time.deltaTime)
            {
                if (door) door.localRotation = Quaternion.Slerp(_doorClosed, open, Ease.OutBack(t / 1.3f * 0.95f));
                yield return null;
            }
            if (door) door.localRotation = open;
            if (g && g.sfx && door) Sfx.Play(g.sfx.thud, door.position, 0.45f, 0.75f); // дверь упёрлась в стену
        }
    }
}
