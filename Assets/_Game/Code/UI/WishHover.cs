using UnityEngine;
using UnityEngine.EventSystems;

namespace HBA
{
    /// <summary>Наведение мыши на узел желания.</summary>
    public class WishHover : MonoBehaviour, IPointerEnterHandler, ISelectHandler
    {
        public System.Action onEnter;
        public void OnPointerEnter(PointerEventData e) => onEnter?.Invoke();
        public void OnSelect(BaseEventData e) => onEnter?.Invoke();
    }
}
