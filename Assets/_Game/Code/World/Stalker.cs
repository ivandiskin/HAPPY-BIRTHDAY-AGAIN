using UnityEngine;

namespace HBA
{
    /// <summary>Ночью за игроком летает пиньята со странными глазами. Пока на неё смотришь — замирает,
    /// отвернёшься — подлетает ближе. Зрачки всегда смотрят на тебя.</summary>
    public class Stalker : MonoBehaviour
    {
        public Transform body;
        public Transform[] eyes;
        public Transform[] pupils;
        public float follow = 2.6f;
        public float minDistance = 1.7f;

        Vector3 _vel;
        float _dist;

        public void Show(PlayerMotor p)
        {
            _dist = 6f;
            Vector3 pos = p.transform.position - p.transform.forward * _dist + Vector3.up * 2.4f;
            transform.position = pos;
            gameObject.SetActive(true);
        }

        public void Hide() => gameObject.SetActive(false);

        void Update()
        {
            var g = Game.I;
            if (g == null) return;
            var p = g.player;
            var cam = p.cam.transform;
            Vector3 toMe = transform.position - cam.position;
            bool watched = Vector3.Dot(cam.forward, toMe.normalized) > 0.75f;
            if (!watched) _dist = Mathf.MoveTowards(_dist, minDistance, Time.deltaTime * 0.35f);
            else _dist = Mathf.MoveTowards(_dist, follow, Time.deltaTime * 0.1f);

            float t = Time.time;
            Vector3 target = p.transform.position - p.transform.forward * _dist + p.transform.right * 0.9f
                             + Vector3.up * (2.0f + Mathf.Sin(t * 1.3f) * 0.15f);
            if (!watched) transform.position = Vector3.SmoothDamp(transform.position, target, ref _vel, 0.9f, 3f);
            else _vel = Vector3.zero;

            Vector3 look = cam.position - transform.position;
            look.y = 0;
            if (look.sqrMagnitude > 0.01f)
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(look), Time.deltaTime * (watched ? 0.5f : 3f));
            if (body) body.localRotation = Quaternion.Euler(Mathf.Sin(t * 0.9f) * 8f, 0, Mathf.Sin(t * 1.4f) * 10f);

            for (int i = 0; i < pupils.Length && i < eyes.Length; i++)
            {
                Vector3 d = eyes[i].InverseTransformPoint(cam.position).normalized;
                pupils[i].localPosition = d * 0.32f;
            }
        }
    }
}
