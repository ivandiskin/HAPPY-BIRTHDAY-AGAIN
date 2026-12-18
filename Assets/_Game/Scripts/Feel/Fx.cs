using UnityEngine;

namespace HBA
{
    /// <summary>Общие системы частиц: одна система на вид эффекта, частицы выпускаются в нужной точке.
    /// Так не создаём объекты на каждый удар.</summary>
    public class Fx : MonoBehaviour
    {
        static Fx _i;
        public ParticleSystem scraps;   // обрывки бумаги из места удара
        public ParticleSystem confetti; // поломка, свечи, финал
        public ParticleSystem dust;     // удар по дивану, шарик
        public ParticleSystem sparks;   // загорание свечи

        void Awake() => _i = this;

        public static void Scraps(Vector3 pos, Vector3 dir, int count) => Emit(_i ? _i.scraps : null, pos, dir, count, 3.2f);
        public static void Confetti(Vector3 pos, int count) => Emit(_i ? _i.confetti : null, pos, Vector3.up, count, 4.5f);
        public static void Dust(Vector3 pos, int count) => Emit(_i ? _i.dust : null, pos, Vector3.up, count, 0.8f);
        public static void Sparks(Vector3 pos, int count) => Emit(_i ? _i.sparks : null, pos, Vector3.up, count, 1.5f);

        static void Emit(ParticleSystem ps, Vector3 pos, Vector3 dir, int count, float speed)
        {
            if (ps == null) return;
            var p = new ParticleSystem.EmitParams { applyShapeToPosition = true };
            for (int i = 0; i < count; i++)
            {
                p.position = pos;
                p.velocity = (dir.normalized * 0.7f + Random.insideUnitSphere).normalized * speed * Random.Range(0.4f, 1.1f);
                ps.Emit(p, 1);
            }
        }
    }
}
