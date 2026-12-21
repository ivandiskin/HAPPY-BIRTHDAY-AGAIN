using System.Collections.Generic;
using UnityEngine;

namespace HBA
{
    /// <summary>Стойки с пиньятами по двору. Сколько стоек — зависит от дня и желания «Больше гостей».
    /// Стойки ставятся кольцами от центра двора; чем больше двор, тем дальше можно уйти.</summary>
    public class PinataField : MonoBehaviour
    {
        [Tooltip("Первая стойка — прямо перед комнатой, чтобы тутор сразу показал пиньяту.")]
        public Transform firstSpot;
        public float hookHeight = 2.4f;
        public float ropeLength = 0.45f;

        class Stand
        {
            public GameObject go;
            public Transform hook;
            public Pinata pinata;
            public float respawnAt = -1f;
            public bool big;
        }

        readonly List<Stand> _stands = new();
        bool _active;
        int _day;
        int _guestCursor;

        public bool Active => _active;
        public int StandCount => _stands.Count;

        public IEnumerable<Pinata> Hanging()
        {
            foreach (var s in _stands) if (s.pinata && s.pinata.Hanging) yield return s.pinata;
        }

        public Pinata Nearest(Vector3 p)
        {
            Pinata best = null;
            float bd = float.MaxValue;
            foreach (var s in _stands)
            {
                if (!s.pinata || !s.pinata.Hanging) continue;
                float d = (s.pinata.Center - p).sqrMagnitude;
                if (d < bd) { bd = d; best = s.pinata; }
            }
            return best;
        }

        /// <summary>Утро: убрать старые стойки и поставить новые под размер двора.</summary>
        public void Prepare(int day, Yard yard)
        {
            _day = day;
            _active = false;
            foreach (var s in _stands) if (s.go) Destroy(s.go);
            _stands.Clear();
            var g = Game.I;
            var b = g.balance;
            int count = Mathf.Min(b.maxPinatas, b.basePinatas + Mathf.FloorToInt((day - 1) * b.pinatasPerDay) + Progress.Level(WishKind.MorePinatas));
            var spots = Spots(yard, count);
            for (int i = 0; i < spots.Count; i++)
            {
                bool big = day >= 4 && g.kit.bigPinata && i == 3;
                _stands.Add(BuildStand(spots[i], yard.center.position, i, big));
            }
        }

        List<Vector3> Spots(Yard yard, int count)
        {
            var list = new List<Vector3>();
            Vector3 c = yard.center.position;
            if (firstSpot) list.Add(firstSpot.position);
            float[] rings = { 5.5f, 9f, 12.5f, 16f, 19.5f, 23f };
            for (int r = 0; r < rings.Length && list.Count < count; r++)
            {
                float radius = rings[r];
                if (radius > yard.Radius - 2f) break;
                int n = Mathf.Max(4, Mathf.RoundToInt(2 * Mathf.PI * radius / 5f));
                float off = r * 0.7f;
                for (int i = 0; i < n && list.Count < count; i++)
                {
                    float a = off + i * Mathf.PI * 2f / n;
                    Vector3 p = c + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * radius;
                    if (yard.Blocked(p, 2f)) continue;
                    bool near = false;
                    foreach (var q in list) if ((q - p).sqrMagnitude < 3.6f * 3.6f) { near = true; break; }
                    if (!near) list.Add(p);
                }
            }
            return list;
        }

        Stand BuildStand(Vector3 pos, Vector3 center, int index, bool big)
        {
            var kit = Game.I.kit;
            var s = new Stand { big = big };
            s.go = new GameObject("Stand_" + index);
            s.go.transform.SetParent(transform, false);
            s.go.transform.position = pos;
            Vector3 toC = center - pos;
            toC.y = 0;
            if (toC.sqrMagnitude < 0.01f) toC = Vector3.forward;
            // перекладина поперёк взгляда игрока, который подходит со стороны центра
            s.go.transform.rotation = Quaternion.LookRotation(toC.normalized);
            float half = big ? 1.5f : 0.95f;
            float h = big ? hookHeight + 0.6f : hookHeight;
            Prim(PrimitiveType.Cube, s.go.transform, new Vector3(-half, h / 2, 0), new Vector3(0.12f, h, 0.12f), kit.wood, true);
            Prim(PrimitiveType.Cube, s.go.transform, new Vector3(half, h / 2, 0), new Vector3(0.12f, h, 0.12f), kit.wood, true);
            Prim(PrimitiveType.Cube, s.go.transform, new Vector3(0, h + 0.05f, 0), new Vector3(half * 2 + 0.3f, 0.12f, 0.14f), kit.wood, false);
            Prim(PrimitiveType.Cube, s.go.transform, new Vector3(-half, 0.03f, 0), new Vector3(0.5f, 0.06f, 0.5f), kit.wood, false);
            Prim(PrimitiveType.Cube, s.go.transform, new Vector3(half, 0.03f, 0), new Vector3(0.5f, 0.06f, 0.5f), kit.wood, false);
            s.hook = new GameObject("Hook").transform;
            s.hook.SetParent(s.go.transform, false);
            s.hook.localPosition = new Vector3(0, h, 0);

            var prefab = big ? kit.bigPinata : kit.pinatas[(index + _day * 3) % kit.pinatas.Length];
            s.pinata = Instantiate(prefab, s.go.transform);
            s.pinata.gameObject.SetActive(false);
            s.pinata.Cleared += _ => s.respawnAt = Time.time + Game.I.balance.respawnDelay;
            return s;
        }

        static void Prim(PrimitiveType type, Transform parent, Vector3 pos, Vector3 scale, Material m, bool collider)
        {
            var go = GameObject.CreatePrimitive(type);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = m;
            if (!collider) Destroy(go.GetComponent<Collider>());
        }

        /// <summary>Повесить все пиньяты (начало дня).</summary>
        public void Begin()
        {
            _active = true;
            for (int i = 0; i < _stands.Count; i++) HangOn(_stands[i]);
        }

        void HangOn(Stand s)
        {
            var g = Game.I;
            var b = g.balance;
            float hp = b.pinataHp * Mathf.Pow(b.hpGrowthPerDay, _day - 1);
            int candy = Mathf.RoundToInt(b.candyPerPinata * Mathf.Pow(b.candyGrowthPerDay, _day - 1));
            string guest = Lines.Guests[_guestCursor++ % Lines.Guests.Length];
            Vector3 toPlayer = g.player.transform.position - s.hook.position;
            float yaw = Mathf.Atan2(toPlayer.x, toPlayer.z) * Mathf.Rad2Deg;
            s.pinata.Hang(s.hook, ropeLength, hp, candy, guest, yaw);
            s.respawnAt = -1f;
        }

        /// <summary>Вечер: пиньяты уезжают вверх, новые больше не появляются.</summary>
        public void EndDay()
        {
            _active = false;
            foreach (var s in _stands) if (s.pinata) s.pinata.LiftAway();
        }

        void Update()
        {
            if (!_active) return;
            foreach (var s in _stands)
                if (s.respawnAt > 0 && Time.time >= s.respawnAt) HangOn(s);
        }
    }
}
