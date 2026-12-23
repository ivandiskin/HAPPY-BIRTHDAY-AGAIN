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
            InstallPass("HBA/EchoMask", "EchoMask", FeatureName, ScriptableRenderPassInput.Depth | ScriptableRenderPassInput.Color);
            // приставочный проход последним: зерно, дизеринг и низкое разрешение поверх всего, включая маску
            InstallPass("HBA/PsxPost", "PsxPost", "HBA PsxPost", ScriptableRenderPassInput.Color);
            AssetDatabase.SaveAssets();
        }

        static void InstallPass(string shaderName, string matName, string featureName, ScriptableRenderPassInput input)
        {
            var shader = Shader.Find(shaderName);
            if (shader == null) { Debug.LogError("[HBA] шейдер " + shaderName + " не найден"); return; }
            var mat = AssetDatabase.LoadAssetAtPath<Material>(BuildKit.GenMats + "/" + matName + ".mat");
            if (mat == null)
            {
                BuildKit.EnsureFolder(BuildKit.GenMats);
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, BuildKit.GenMats + "/" + matName + ".mat");
            }
            mat.shader = shader;

            foreach (var path in Renderers)
            {
                var data = AssetDatabase.LoadAssetAtPath<ScriptableRendererData>(path);
                if (data == null) continue;
                var feat = data.rendererFeatures.OfType<FullScreenPassRendererFeature>().FirstOrDefault(f => f && f.name == featureName);
                if (feat == null)
                {
                    feat = ScriptableObject.CreateInstance<FullScreenPassRendererFeature>();
                    feat.name = featureName;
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
                feat.requirements = input;
                feat.SetActive(true);
                EditorUtility.SetDirty(feat);
                EditorUtility.SetDirty(data);
            }
        }
    }
}
