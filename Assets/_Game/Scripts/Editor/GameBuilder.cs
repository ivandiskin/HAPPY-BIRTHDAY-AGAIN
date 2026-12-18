using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace HBA.EditorTools
{
    /// <summary>Меню HBA. "Собрать всё" пересоздаёт данные, префабы и сцену Main из кода.
    /// ВНИМАНИЕ: сцена и префабы перезаписываются. Числа в ScriptableObject тоже возвращаются к значениям из кода.</summary>
    public static class GameBuilder
    {
        [MenuItem("HBA/Собрать всё (перезапишет сцену и префабы)")]
        public static void BuildAll()
        {
            AssetsBuilder.BuildAll();
            SceneBuilder.Build();
            AssetDatabase.SaveAssets();
            Debug.Log("[HBA] Сборка готова: " + SceneBuilder.ScenePath);
        }

        /// <summary>Для batchmode: собрать и проверить, что в сцене нет пустых ссылок.</summary>
        public static void BuildAllBatch()
        {
            try
            {
                BuildAll();
                int missing = SceneChecks.CountMissingReferences();
                Debug.Log($"[HBA] пустых ссылок в сцене: {missing}");
                EditorApplication.Exit(missing == 0 ? 0 : 2);
            }
            catch (System.Exception e)
            {
                Debug.LogException(e);
                EditorApplication.Exit(1);
            }
        }

        [MenuItem("HBA/Открыть сцену Main")]
        public static void OpenMain() => EditorSceneManager.OpenScene(SceneBuilder.ScenePath);

        [MenuItem("HBA/Стереть сохранение")]
        public static void ClearSave()
        {
            PlayerPrefs.DeleteKey("hba_save_v1");
            PlayerPrefs.Save();
            Debug.Log("[HBA] Сохранение стёрто");
        }
    }

    public static class SceneChecks
    {
        /// <summary>Сериализованные ссылки на объекты, которые указывают в никуда (Missing), и пустые обязательные поля наших компонентов.</summary>
        public static int CountMissingReferences()
        {
            int n = 0;
            foreach (var mb in Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (mb == null) { n++; Debug.LogWarning("[HBA] пропавший скрипт"); continue; }
                if (!(mb.GetType().Namespace ?? "").StartsWith("HBA")) continue;
                var so = new SerializedObject(mb);
                var it = so.GetIterator();
                while (it.NextVisible(true))
                {
                    if (it.propertyType != SerializedPropertyType.ObjectReference) continue;
                    bool missing = it.objectReferenceValue == null && it.objectReferenceInstanceIDValue != 0;
                    // необязательные поля, которые могут быть пустыми по задумке
                    bool optional = it.name is "flickerLight" or "pivot" or "sound" or "target" or "enable" or "disable" or "fallbackHornPoint" or "lamp" or "item" or "music";
                    if (missing || (it.objectReferenceValue == null && !optional))
                    {
                        n++;
                        Debug.LogWarning($"[HBA] пустая ссылка: {mb.gameObject.name}/{mb.GetType().Name}.{it.propertyPath}");
                    }
                }
            }
            return n;
        }
    }
}
