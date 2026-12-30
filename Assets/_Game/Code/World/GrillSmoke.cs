using UnityEngine;

namespace HBA
{
    /// <summary>Дымок над грилем. Ночью угли гаснут.</summary>
    public class GrillSmoke : MonoBehaviour
    {
        public Renderer body;
        public float every = 0.22f;
        float _next;

        void Update()
        {
            var g = Game.I;
            if (!g || Time.time < _next || (body && !body.enabled)) return;
            _next = Time.time + every;
            if (g.Phase is Phase.Day or Phase.Morning or Phase.Title) Fx.Steam(transform.position + Random.insideUnitSphere * 0.1f);
        }
    }
}
