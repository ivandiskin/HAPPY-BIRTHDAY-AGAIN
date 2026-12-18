using UnityEngine;

namespace HBA
{
    /// <summary>Тихая странность: после каждой новой свечи в комнате меняется одна мелочь.
    /// Меняется, только пока игрок на неё не смотрит. Игра это никак не комментирует.</summary>
    public class Oddity : MonoBehaviour
    {
        [System.Serializable]
        public class Step
        {
            [Tooltip("После скольких горящих свечей применить.")]
            public int candles = 1;
            public Transform target;
            public bool move;
            public Vector3 localPosition;
            public Vector3 localEuler;
            public GameObject enable;
            public GameObject disable;
            [HideInInspector] public bool applied;
        }

        public Step[] steps;
        public Camera cam;

        void Start()
        {
            // при загрузке — сразу привести комнату в нужное состояние
            ApplyAll(true);
        }

        void Update()
        {
            if (Time.frameCount % 10 == 0) ApplyAll(false);
        }

        void ApplyAll(bool force)
        {
            int lit = Game.I.CandlesLit;
            foreach (var s in steps)
            {
                if (s.applied || lit < s.candles) continue;
                Transform probe = s.target ? s.target : (s.enable ? s.enable.transform : s.disable ? s.disable.transform : null);
                if (!force && probe && IsVisible(probe.position)) continue;
                if (s.target && s.move) s.target.SetLocalPositionAndRotation(s.localPosition, Quaternion.Euler(s.localEuler));
                if (s.enable) s.enable.SetActive(true);
                if (s.disable) s.disable.SetActive(false);
                s.applied = true;
            }
        }

        bool IsVisible(Vector3 p)
        {
            if (!cam) return false;
            Vector3 v = cam.WorldToViewportPoint(p);
            return v.z > 0 && v.x > -0.1f && v.x < 1.1f && v.y > -0.1f && v.y < 1.1f;
        }
    }
}
