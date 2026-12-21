using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace HBA.EditorTools
{
    /// <summary>Ставит полноэкранный проход «маска для сна» (шейдер HBA/EchoMask) в рендереры URP проекта.
    /// Пока маска снята, проход ничего не меняет.</summary>
    public static class EchoFeature
    {
        const string FeatureName = "HBA EchoMask";
        static readonly string[] Renderers = { "Assets/Settings/PC_Renderer.asset", "Assets/Settings/Mobile_Renderer.asset" };

        public static void Install()
        {
            var shader = Shader.Find("HBA/EchoMask");
            if (shader == null) { Debug.LogError("[HBA] шейдер HBA/EchoMask не найден"); return; }
            var mat = AssetDatabase.LoadAssetAtPath<Material>(BuildKit.GenMats + "/EchoMask.mat");
            if (mat == null)
            {
                BuildKit.EnsureFolder(BuildKit.GenMats);
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, BuildKit.GenMats + "/EchoMask.mat");
            }
            mat.shader = shader;

            foreach (var path in Renderers)
            {
                var data = AssetDatabase.LoadAssetAtPath<ScriptableRendererData>(path);
                if (data == null) continue;
                var feat = data.rendererFeatures.OfType<FullScreenPassRendererFeature>().FirstOrDefault(f => f && f.name == FeatureName);
                if (feat == null)
                {
                    feat = ScriptableObject.CreateInstance<FullScreenPassRendererFeature>();
                    feat.name = FeatureName;
                    AssetDatabase.AddObjectToAsset(feat, data);
                    data.rendererFeatures.Add(feat);
                    AssetDatabase.TryGetGUIDAndLocalFileIdentifier(feat, out _, out long localId);
                    var so = new SerializedObject(data);
                    var map = so.FindProperty("m_RendererFeatureMap");
                    map.arraySize++;
                    map.GetArrayElementAtIndex(map.arraySize - 1).longValue = localId;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
                feat.passMaterial = mat;
                feat.injectionPoint = FullScreenPassRendererFeature.InjectionPoint.AfterRenderingPostProcessing;
                feat.fetchColorBuffer = true;
                feat.requirements = ScriptableRenderPassInput.Depth | ScriptableRenderPassInput.Color;
                feat.SetActive(true);
                EditorUtility.SetDirty(feat);
                EditorUtility.SetDirty(data);
            }
            AssetDatabase.SaveAssets();
        }
    }
}
