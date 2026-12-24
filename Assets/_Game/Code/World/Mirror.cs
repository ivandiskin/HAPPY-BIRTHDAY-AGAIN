using UnityEngine;

namespace HBA
{
    /// <summary>Мутное зеркало у кровати. Отдельная камера смотрит «из-за стекла» через рамку зеркала
    /// (внеосевая проекция), рендерит в маленькую текстуру — поэтому картинка мутная, лицо не читается.
    /// На месте игрока в отражении стоит человек в радужной бахроме (слой, который видит только зеркало).
    /// Подсказки нет: зеркало просто реагирует на то, где стоит игрок.</summary>
    public class Mirror : MonoBehaviour
    {
        public const int ReflectionLayer = 8; // видит только зеркальная камера
        public const int FirstPersonLayer = 9; // руки: зеркало их не видит

        [Tooltip("Плоскость стекла: Quad, лицевая сторона смотрит в комнату (локальная -Z).")]
        public Transform glass;
        public Camera mirrorCam;
        public Transform reflection;   // Hero_Mirror
        public Vector2 glassSize = new(0.8f, 1.6f);
        public int resolution = 112;
        public float maxDistance = 9f;

        RenderTexture _rt;
        bool _turnMarked;

        /// <summary>Распад (ставит Unraveling): фигура перестаёт повторять поворот игрока.</summary>
        public static bool FigureStill;
        /// <summary>Фигура ростом с ребёнка.</summary>
        public static float FigureScale = 1f;
        /// <summary>Фигура стоит спиной.</summary>
        public static bool FigureAway;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { FigureStill = false; FigureScale = 1f; FigureAway = false; }

        void Start()
        {
            _rt = new RenderTexture(resolution, Mathf.RoundToInt(resolution * glassSize.y / glassSize.x), 16) { name = "MirrorRT", filterMode = FilterMode.Bilinear };
            mirrorCam.targetTexture = _rt;
            var r = glass.GetComponent<Renderer>();
            if (r)
            {
                var m = r.material;
                m.mainTexture = _rt;
                if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", _rt);
                // камера смотрит из-за стекла — картинку разворачиваем по горизонтали
                m.mainTextureScale = new Vector2(-1, 1);
                m.mainTextureOffset = new Vector2(1, 0);
            }
        }

        void OnDestroy()
        {
            if (_rt) _rt.Release();
        }

        void LateUpdate()
        {
            var g = Game.I;
            if (g == null || g.player == null) return;
            var eye = g.player.cam.transform.position;
            Vector3 c = glass.position;
            Vector3 n = -glass.forward;      // нормаль в комнату
            Vector3 up = glass.up;
            float side = Vector3.Dot(eye - c, n);
            bool active = side > 0.05f && (eye - c).magnitude < maxDistance && g.Phase is Phase.Night or Phase.Bedtime;
            mirrorCam.enabled = active;
            if (reflection)
            {
                bool showFigure = active && g.Phase == Phase.Night;
                reflection.gameObject.SetActive(showFigure);
                if (showFigure)
                {
                    // фигура стоит там же, где игрок, и смотрит туда же…
                    var body = g.player.transform;
                    Quaternion rot = body.rotation;
                    // …пока не перестаёт: поздно ночью она не поворачивается вслед, а смотрит прямо в стекло
                    if (FigureStill)
                    {
                        Vector3 toGlass = Vector3.ProjectOnPlane(c - body.position, Vector3.up);
                        rot = toGlass.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(toGlass) : rot;
                        if (!_turnMarked && Vector3.Angle(body.forward, toGlass) > 60f) { _turnMarked = true; Progress.MarkSeen(Seen.MirrorTurn); }
                    }
                    if (FigureAway) rot *= Quaternion.Euler(0, 180f, 0);
                    reflection.SetPositionAndRotation(body.position, rot);
                    reflection.localScale = Vector3.one * FigureScale;
                }
            }
            if (!active) return;

            Vector3 eyeR = eye - 2f * side * n;  // отражённый глаз за стеклом
            mirrorCam.transform.SetPositionAndRotation(eyeR, Quaternion.LookRotation(n, up));
            var cr = mirrorCam.transform.right;
            Vector3 d = c - eyeR;
            float near = Vector3.Dot(d, n);
            float cx = Vector3.Dot(d, cr), cy = Vector3.Dot(d, up);
            float hw = glassSize.x * 0.5f, hh = glassSize.y * 0.5f;
            mirrorCam.nearClipPlane = Mathf.Max(0.02f, near);
            mirrorCam.farClipPlane = near + 12f;
            mirrorCam.projectionMatrix = Matrix4x4.Frustum(cx - hw, cx + hw, cy - hh, cy + hh, mirrorCam.nearClipPlane, mirrorCam.farClipPlane);
        }
    }
}
