using UnityEngine;

namespace HBA
{
    /// <summary>Палка на столе под лампой. Первое, что делает игрок.</summary>
    public class StickPickup : Interactable
    {
        public GameObject model;
        public Light lamp;

        public override string Prompt => "E – взять";
        public override bool CanInteract => model.activeSelf;

        void Start()
        {
            if (Game.I.Data.stickTaken) model.SetActive(false);
        }

        public override void Interact(PlayerController player)
        {
            model.SetActive(false);
            Game.I.TakeStick();
            player.bat.Give();
            Sfx.Play2D(Game.I.style.pickup, 0.8f);
        }

        /// <summary>Мягкая подсказка: палка подпрыгивает, лампа моргает.</summary>
        public void Nudge()
        {
            if (!model.activeSelf) return;
            StartCoroutine(Hop());
        }

        System.Collections.IEnumerator Hop()
        {
            Sfx.Play(Game.I.style.nudge, transform.position, 0.6f);
            var t = model.transform;
            Vector3 p0 = t.localPosition;
            float l0 = lamp ? lamp.intensity : 0;
            for (float k = 0; k < 0.5f; k += Time.deltaTime)
            {
                float s = Mathf.Sin(k / 0.5f * Mathf.PI);
                t.localPosition = p0 + Vector3.up * 0.05f * s;
                if (lamp) lamp.intensity = l0 * (1f + 0.8f * s);
                yield return null;
            }
            t.localPosition = p0;
            if (lamp) lamp.intensity = l0;
        }
    }
}
