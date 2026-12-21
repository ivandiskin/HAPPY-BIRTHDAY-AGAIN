using System.Collections.Generic;
using UnityEngine;

namespace HBA
{
    /// <summary>Двор. С каждым днём рождения он больше, а с третьего начинает ломать привычную геометрию:
    /// живая изгородь кренится и отрывается от земли, деревья и фонари клонятся, по краю появляются копии дома.</summary>
    public class Yard : MonoBehaviour
    {
        public Transform center;
        [Tooltip("Светлый круг травы внутри изгороди (масштабируется под радиус).")]
        public Transform lawn;
        [Tooltip("Препятствия для стоек: x, z — центр, w — радиус (y не используется).")]
        public Vector4[] obstacles;
        [Tooltip("Предметы, которые с каждым днём «едут»: деревья, фонари, фламинго, гном.")]
        public Transform[] weirdProps;
        [Tooltip("Дом. Его копии появляются по краю двора с 4-го дня.")]
        public GameObject house;

        public float Radius { get; private set; }

        readonly List<GameObject> _hedge = new();
        readonly List<GameObject> _echoes = new();
        Pose[] _rest;
        Vector3[] _restScale;
        Transform _hedgeRoot;

        void Awake()
        {
            _rest = new Pose[weirdProps.Length];
            _restScale = new Vector3[weirdProps.Length];
            for (int i = 0; i < weirdProps.Length; i++)
            {
                _rest[i] = new Pose(weirdProps[i].position, weirdProps[i].rotation);
                _restScale[i] = weirdProps[i].localScale;
            }
            _hedgeRoot = new GameObject("Hedge").transform;
            _hedgeRoot.SetParent(transform, false);
        }

        public bool Blocked(Vector3 p, float pad)
        {
            foreach (var o in obstacles)
            {
                float dx = p.x - o.x, dz = p.z - o.z;
                float r = o.w + pad;
                if (dx * dx + dz * dz < r * r) return true;
            }
            return false;
        }

        public void ApplyDay(int day, float radius)
        {
            Radius = radius;
            float weird = Mathf.Clamp01((day - 2) / 4f);
            var rng = new System.Random(day * 7919);
            float R() => (float)rng.NextDouble();

            if (lawn) lawn.localScale = new Vector3(radius * 2f, lawn.localScale.y, radius * 2f);
            BuildHedge(radius, weird, R);

            for (int i = 0; i < weirdProps.Length; i++)
            {
                var t = weirdProps[i];
                t.SetPositionAndRotation(_rest[i].position, _rest[i].rotation);
                t.localScale = _restScale[i];
                if (weird <= 0) continue;
                t.rotation = Quaternion.Euler((R() - 0.5f) * 40f * weird, (R() - 0.5f) * 180f * weird, (R() - 0.5f) * 40f * weird) * _rest[i].rotation;
                t.localScale = _restScale[i] * (1f + (R() - 0.3f) * 0.6f * weird);
                if (day >= 5 && R() < 0.3f) t.position += Vector3.up * R() * 1.2f;
            }

            foreach (var e in _echoes) if (e) Destroy(e);
            _echoes.Clear();
            int copies = house ? Mathf.Clamp(day - 3, 0, 5) : 0;
            Vector3 c = center.position;
            for (int i = 0; i < copies; i++)
            {
                float a = R() * Mathf.PI * 2f;
                Vector3 p = c + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * (radius - 3.5f);
                var copy = Instantiate(house, p, Quaternion.LookRotation(c - p), transform);
                copy.name = "HouseAgain_" + i;
                if (day >= 6) copy.transform.rotation *= Quaternion.Euler(0, 0, (R() - 0.5f) * 30f);
                _echoes.Add(copy);
            }
        }

        void BuildHedge(float radius, float weird, System.Func<float> R)
        {
            foreach (var h in _hedge) if (h) Destroy(h);
            _hedge.Clear();
            var kit = Game.I.kit;
            Vector3 c = center.position;
            const float seg = 1.5f;
            int n = Mathf.CeilToInt(2 * Mathf.PI * radius / seg);
            for (int i = 0; i < n; i++)
            {
                float a = i * Mathf.PI * 2f / n;
                Vector3 dir = new(Mathf.Cos(a), 0, Mathf.Sin(a));
                var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                go.name = "Hedge";
                go.transform.SetParent(_hedgeRoot, false);
                float h = 1.5f + R() * 0.3f;
                go.transform.position = c + dir * radius + Vector3.up * h / 2f;
                go.transform.rotation = Quaternion.LookRotation(dir);
                go.transform.localScale = new Vector3(seg * 1.15f, h, 1.1f);
                go.GetComponent<Renderer>().sharedMaterial = (i % 3 == 0) ? kit.hedgeDark : kit.hedge;
                if (weird > 0 && R() < weird * 0.6f)
                {
                    // кренится и приподнимается — но коллайдер остаётся на месте, двор не открывается
                    var vis = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    Destroy(vis.GetComponent<Collider>());
                    vis.transform.SetParent(go.transform, false);
                    vis.GetComponent<Renderer>().sharedMaterial = go.GetComponent<Renderer>().sharedMaterial;
                    vis.transform.localRotation = Quaternion.Euler((R() - 0.5f) * 50f * weird, (R() - 0.5f) * 40f * weird, (R() - 0.5f) * 50f * weird);
                    vis.transform.localPosition = new Vector3(0, R() * 1.4f * weird, 0);
                    go.GetComponent<Renderer>().enabled = false;
                }
                _hedge.Add(go);
            }
        }
    }
}
