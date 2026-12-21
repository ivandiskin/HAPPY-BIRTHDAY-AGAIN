using UnityEngine;

namespace HBA
{
    /// <summary>Маска для сна. Когда надета, мир чёрный, а шаги и удары пускают волны, которые ненадолго
    /// прорисовывают картинку (шейдер HBA/EchoMask в полноэкранном проходе рендера). Конфеты × balance.maskMultiplier.</summary>
    public class EchoMask : MonoBehaviour
    {
        const int Max = 8;
        static readonly int IdOn = Shader.PropertyToID("_EchoOn");
        static readonly int IdData = Shader.PropertyToID("_EchoData");
        static readonly int IdExtra = Shader.PropertyToID("_EchoExtra");
        static readonly int IdParams = Shader.PropertyToID("_EchoParams");

        readonly Vector4[] _data = new Vector4[Max];
        readonly Vector4[] _extra = new Vector4[Max];
        int _next;

        public bool On { get; private set; }
        public static bool Unlocked => Progress.Level(WishKind.SleepMask) > 0;
        public event System.Action<bool> Toggled;

        void Awake()
        {
            for (int i = 0; i < Max; i++) { _data[i] = new Vector4(0, -9999, 0, 999); _extra[i] = new Vector4(1, 0, 0, 0); }
            Push();
            Shader.SetGlobalFloat(IdOn, 0);
        }

        public void SetOn(bool on)
        {
            on &= Unlocked;
            if (on == On) return;
            On = on;
            Shader.SetGlobalFloat(IdOn, On ? 1 : 0);
            if (On && Game.I) Emit(Game.I.player.transform.position + Vector3.up * 0.2f, 1.6f);
            Toggled?.Invoke(On);
        }

        /// <summary>Пустить волну. strength: 1 — шаг, 2 — удар.</summary>
        public void Emit(Vector3 pos, float strength = 1f)
        {
            if (!On) return;
            _data[_next] = new Vector4(pos.x, pos.y, pos.z, 0);
            _extra[_next] = new Vector4(strength, 0, 0, 0);
            _next = (_next + 1) % Max;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            for (int i = 0; i < Max; i++) _data[i].w += dt;
            Push();
        }

        void Push()
        {
            var b = Game.I ? Game.I.balance : null;
            Shader.SetGlobalVectorArray(IdData, _data);
            Shader.SetGlobalVectorArray(IdExtra, _extra);
            Shader.SetGlobalVector(IdParams, new Vector4(b ? b.echoSpeed : 9f, b ? b.echoLife : 1.7f, 0.55f, 0));
        }

        void OnDisable() => Shader.SetGlobalFloat(IdOn, 0);
    }
}
