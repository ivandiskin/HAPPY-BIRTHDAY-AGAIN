using UnityEngine;

namespace HBA
{
    /// <summary>Лежит на дочернем объекте Visual. Здесь только ссылки на части модели —
    /// заменил модель, перетащил новые части в эти поля, логика не меняется.</summary>
    public class PinataVisual : MonoBehaviour
    {
        [Tooltip("Целая пиньята. Прячется в момент поломки.")]
        public GameObject whole;
        [Tooltip("Стадии повреждений по порядку (вмятины, дыры, повисшая лапа). Включаются накопительно.")]
        public GameObject[] damageStages;
        [Tooltip("Заранее нарезанные куски. На каждом Rigidbody (kinematic) и коллайдер.")]
        public Rigidbody[] pieces;
        [Tooltip("Откуда летят конфеты и обрывки.")]
        public Transform candyPoint;
    }
}
