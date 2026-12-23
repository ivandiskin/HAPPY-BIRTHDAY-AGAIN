using UnityEngine;
using UnityEngine.EventSystems;

namespace HBA
{
    /// <summary>Наведение мыши на узел желания. onPress приходит и от выключенной кнопки — чтобы ответить «не хватает».</summary>
    public class WishHover : MonoBehaviour, IPointerEnterHandler, IPointerDownHandler, ISelectHandler
    {
        public System.Action onEnter, onPress;
        public void OnPointerEnter(PointerEventData e) => onEnter?.Invoke();
        public void OnPointerDown(PointerEventData e) => onPress?.Invoke();
        public void OnSelect(BaseEventData e) => onEnter?.Invoke();
    }
}
