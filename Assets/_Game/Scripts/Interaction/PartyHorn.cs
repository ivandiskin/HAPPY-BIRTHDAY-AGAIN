using UnityEngine;

namespace HBA
{
    /// <summary>Дудка на столе: E — дунуть.</summary>
    public class PartyHorn : Interactable
    {
        public Transform model;
        float _pulse;

        public override string Prompt => "E – дунуть";

        public override void Interact(PlayerController player)
        {
            Sfx.Play(Game.I.style.horn, transform.position, 1f, Random.Range(0.85f, 1.2f), 0f);
            _pulse = 1f;
        }

        void Update()
        {
            if (model == null || _pulse <= 0) return;
            _pulse = Mathf.Max(0, _pulse - Time.deltaTime * 1.5f);
            model.localScale = new Vector3(1, 1, 1f + 0.6f * Mathf.Sin(_pulse * Mathf.PI));
        }
    }
}
