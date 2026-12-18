using UnityEngine;

namespace HBA
{
    /// <summary>Что-то, с чем можно сделать "E". Игрок ищет его лучом из камеры.</summary>
    public abstract class Interactable : MonoBehaviour
    {
        /// <summary>Подсказка целиком, например "E – взять". Пустая строка — не показывать.</summary>
        public abstract string Prompt { get; }
        public virtual bool CanInteract => true;
        public abstract void Interact(PlayerController player);
    }

    public struct BatHit
    {
        public Vector3 point;
        public Vector3 normal;
        public Vector3 direction;
        public float damage;
        public bool fromGuest;
        /// <summary>Первый удар после покупки: громче и сочнее, чтобы улучшение ощущалось.</summary>
        public bool heavy;
    }

    /// <summary>Всё, что реагирует на удар битой: пиньята, шарик, гость, лампа.</summary>
    public interface IHittable
    {
        void OnBatHit(BatHit hit);
    }
}
