using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace HBA.EditorTools
{
    /// <summary>Если сцена Main собрана старой версией кода (нет баланса/желаний или потеряны скрипты),
    /// перед запуском игры пересобираем её автоматически, а не даём упасть.</summary>
    [InitializeOnLoad]
    public static class StaleSceneGuard
    {
        static StaleSceneGuard() => EditorApplication.playModeStateChanged += OnState;

        static void OnState(PlayModeStateChange s)
        {
            if (s != PlayModeStateChange.ExitingEditMode) return;
            var game = Object.FindFirstObjectByType<Game>();
            if (!game) return;
            bool stale = !game.balance || !game.kit || game.wishes == null || game.wishes.Length == 0;
            if (!stale)
                foreach (var w in game.wishes) if (!w) { stale = true; break; }
            if (!stale)
                foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                    if (GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject) > 0) { stale = true; break; }
            if (!stale) return;

            EditorApplication.isPlaying = false;
            Debug.LogWarning("[HBA] Сцена устарела — пересобираю (HBA → Собрать всё) и запускаю заново.");
            EditorApplication.delayCall += () =>
            {
                SceneBuilder.BuildAll();
                EditorApplication.EnterPlaymode();
            };
        }
    }
}
