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
            StopSwing();
            if (door) door.localRotation = _doorClosed;
            if (doorBlocker) doorBlocker.enabled = true;
        }

        /// <summary>Днём дверь чуть приоткрыта: внутри темно, пройти нельзя (блокер остаётся). Иногда она медленно закрывается сама.</summary>
        public void SetAjar(float degrees)
        {
            Init();
            if (door) door.localRotation = _doorClosed * Quaternion.Euler(0, degrees, 0);
            _ajar = degrees;
        }

        float _ajar, _ajarCheck;
        Coroutine _swing;

        void StopSwing()
        {
            if (_swing != null) StopCoroutine(_swing);
            _swing = null;
            _ajar = 0f;
        }

        void Update()
        {
            var g = Game.I;
            if (_ajar <= 0 || !door || !g || g.Phase != Phase.Day || !g.player) return;
            // если подойти к щели — дверь тихо прикрывается изнутри
            _ajarCheck -= Time.deltaTime;
            if (_ajarCheck > 0) return;
            _ajarCheck = 0.2f;
            if (Vector3.Distance(g.player.transform.position, door.position) < 2.2f)
            {
                _ajar = 0;
                _swing = StartCoroutine(SwingTo(_doorClosed, 1.6f));
                if (g.sfx) Sfx.Play(g.sfx.creak, door.position, 0.35f, 0.6f);
            }
        }

        IEnumerator SwingTo(Quaternion target, float seconds)
        {
            Quaternion from = door.localRotation;
            for (float t = 0; t < seconds; t += Time.deltaTime)
            {
                door.localRotation = Quaternion.Slerp(from, target, Ease.InOutCubic(t / seconds));
                yield return null;
            }
            door.localRotation = target;
            if (Game.I && Game.I.sfx) Sfx.Play(Game.I.sfx.thud, door.position, 0.3f, 0.8f);
        }

        public void SetNight(bool on)
        {
            if (nightLights != null) foreach (var l in nightLights) if (l) l.enabled = on;
        }

        public IEnumerator OpenDoor()
        {
            Init();
            StopSwing();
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
