using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace HBA.EditorTools
{
    /// <summary>Целостность открытой сцены: потерянные скрипты, битые ссылки, пустые обязательные поля, все ли желания на месте.</summary>
    public static class SceneCheck
    {
        /// <summary>Поля, которые законно бывают пустыми.</summary>
        static readonly HashSet<string> Optional = new() { "WishData.requires", "AudioBank.musicBox" };

        [MenuItem("HBA/Проверить ссылки сцены")]
        public static void Report()
        {
            var list = Problems();
            foreach (var p in list) Debug.LogWarning("[HBA] " + p);
            Debug.Log(list.Count == 0 ? "[HBA] Ссылки сцены в порядке" : $"[HBA] Проблем в сцене: {list.Count}");
        }

        public static List<string> Problems()
        {
            var list = new List<string>();
            var game = Object.FindFirstObjectByType<Game>();
            if (!game) return list;
            foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                int missing = GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject);
                if (missing > 0) list.Add($"{Path(t)}: потерян скрипт ({missing})");
                foreach (var c in t.GetComponents<MonoBehaviour>())
                    if (c && c.GetType().Namespace == "HBA") Fields(c, Path(t), list);
                if (t.TryGetComponent<Renderer>(out var r) && r is MeshRenderer && r.sharedMaterials.Any(m => !m)) list.Add($"{Path(t)}: пустой материал");
                if (t.TryGetComponent<MeshFilter>(out var f) && !f.sharedMesh) list.Add($"{Path(t)}: пустой меш");
            }
            foreach (var k in (WishKind[])System.Enum.GetValues(typeof(WishKind)))
            {
                if (k == WishKind.LastWish) continue;
                int n = game.wishes == null ? 0 : game.wishes.Count(w => w && w.kind == k);
                if (n != 1) list.Add($"желание {k}: в сцене {n} шт., нужно одно");
            }
            return list;
        }

        /// <summary>Сломанные ссылки у любого поля, пустые — только у обязательных ссылок Game, Unraveling и Finale.</summary>
        static void Fields(MonoBehaviour c, string path, List<string> list)
        {
            bool strict = c is Game or Unraveling;
            // Legacy story fields are deliberately empty in this variant.
            var it = new SerializedObject(c).GetIterator();
            while (it.NextVisible(true))
            {
                if (it.propertyType != SerializedPropertyType.ObjectReference || it.objectReferenceValue) continue;
                string key = c.GetType().Name + "." + it.propertyPath;
                if (Optional.Contains(key) || key == "Game.finale" || (c is Unraveling && (key == "Unraveling.figure" || key == "Unraveling.guestTable" || key == "Unraveling.balloonDeflated" || key == "Unraveling.watchSpot"))) continue;
                if (it.objectReferenceInstanceIDValue != 0) list.Add($"{path}: битая ссылка {key}");
                else if (strict) list.Add($"{path}: пусто {key}");
            }
        }

        static string Path(Transform t) => t.parent ? Path(t.parent) + "/" + t.name : t.name;
    }
}
