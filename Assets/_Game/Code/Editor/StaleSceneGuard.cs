using UnityEditor;
using UnityEngine;

namespace HBA.EditorTools
{
    /// <summary>Перед запуском игры проверяет ссылки сцены Main и пишет, чего не хватает.
    /// Сам ничего не пересобирает: в сцене ручная расстановка, генератор бы её стёр.</summary>
    [InitializeOnLoad]
    public static class StaleSceneGuard
    {
        static StaleSceneGuard() => EditorApplication.playModeStateChanged += s =>
        {
            if (s != PlayModeStateChange.ExitingEditMode) return;
            foreach (var problem in SceneCheck.Problems()) Debug.LogWarning("[HBA] " + problem);
        };
    }
}
