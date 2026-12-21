using UnityEngine;

namespace HBA
{
    /// <summary>То, с чем можно что-то сделать клавишей E.</summary>
    public abstract class Interactable : MonoBehaviour
    {
        /// <summary>Подсказка, когда можно: «Задуть свечи».</summary>
        public abstract string Prompt { get; }
        public virtual bool CanInteract => true;
        /// <summary>Подсказка, когда пока нельзя (серым). null — не показывать ничего.</summary>
        public virtual string BlockedPrompt => null;
        public abstract void Interact();
    }

    public struct BatHit
    {
        public Vector3 point, direction;
        public float damage;
        public bool heavy;
    }

    public interface IHittable
    {
        void OnBatHit(BatHit hit);
    }
}
