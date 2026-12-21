using System.Collections;
using UnityEngine;

namespace HBA
{
    /// <summary>То, что появляется за спиной ночью: кровать, место для мамы с тортом, осколки разорванной пиньяты.</summary>
    public class NightSet : MonoBehaviour
    {
        public NightBed bed;
        public Transform momSpot;
        [Tooltip("Где лежит тело игрока в кровати. +Z — к ногам.")]
        public Transform lie;
        public Transform shards;

        public void Show(Vector3 pos, Quaternion rot)
        {
            transform.SetPositionAndRotation(pos, rot);
            gameObject.SetActive(true);
            StartCoroutine(Grow());
        }

        IEnumerator Grow()
        {
            for (float t = 0; t < 0.8f; t += Time.deltaTime)
            {
                transform.localScale = Vector3.one * Ease.OutBack(t / 0.8f);
                yield return null;
            }
            transform.localScale = Vector3.one;
        }

        public void Hide() => gameObject.SetActive(false);
    }
}
