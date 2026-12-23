using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using static HBA.EditorTools.BuildKit;

namespace HBA.EditorTools
{
    public static class PsxFistViewBuilder
    {
        const string Folder = Models + "/PSXArms";
        const string RigPath = Folder + "/arms_rig.fbx";
        const string TexturePath = Folder + "/arms_01.png";

        public static bool TryAttach(Fists fists, Transform cam)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(RigPath);
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePath);
            if (!prefab || !texture) return false;
            var clips = AssetDatabase.LoadAllAssetsAtPath(RigPath).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview__")).ToArray();
            AnimationClip idle = clips.FirstOrDefault(c => c.name.EndsWith("|guard_idle"));
            AnimationClip left = clips.FirstOrDefault(c => c.name.EndsWith("|jab.L"));
            AnimationClip right = clips.FirstOrDefault(c => c.name.EndsWith("|jab.R"));
            if (!idle || !left || !right) return false;

            var root = Empty("PSX First Person Arms", cam);
            var view = root.AddComponent<PsxFistView>();
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            PrefabUtility.UnpackPrefabInstance(instance, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            instance.transform.SetParent(root.transform, false);
            instance.name = "PSX Arms Rig";
            foreach (var animator in instance.GetComponentsInChildren<Animator>(true)) animator.enabled = false;
            StripColliders(instance);

            string materialPath = Folder + "/PSX_Arms_Skin.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            if (!mat)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(mat, materialPath);
            }
            mat.SetColor("_BaseColor", Color.white);
            mat.SetTexture("_BaseMap", texture);
            mat.SetFloat("_Smoothness", 0.08f);
            mat.SetFloat("_Metallic", 0);
            EditorUtility.SetDirty(mat);
            foreach (var skin in instance.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                skin.sharedMaterials = Enumerable.Repeat(mat, skin.sharedMaterials.Length).ToArray();
                skin.shadowCastingMode = ShadowCastingMode.Off;
                skin.receiveShadows = false;
                // Bounds encompass extended jabs, even when the arms are close to the camera.
                skin.updateWhenOffscreen = true;
            }
            view.rig = instance;
            view.guardIdle = idle; view.jabLeft = left; view.jabRight = right;

            idle.SampleAnimation(instance, 0);
            instance.transform.SetLocalPositionAndRotation(view.rigOffset, Quaternion.identity);
            instance.transform.localScale = Vector3.one * view.rigScale;

            var s1 = new List<GameObject>();
            var s2 = new List<GameObject>();
            var s3 = new List<GameObject>();
            var paper = new[] {
                Mat("PSX_Fringe_Pink", new Color(0.96f,0.30f,0.55f),0.12f),
                Mat("PSX_Fringe_Yellow", new Color(1f,0.81f,0.21f),0.1f),
                Mat("PSX_Fringe_Teal", new Color(0.24f,0.77f,0.71f),0.12f)
            };
            foreach (string side in new[]{"L","R"})
            {
                var bone = FindDeep(instance.transform, "forearm." + side);
                if (!bone) continue;
                s1.Add(Band(bone, "Fringe1_" + side, 0.00155f, paper[0], 0.00044f, 0.00046f, 4));
                s2.Add(Band(bone, "Fringe2_" + side, 0.00105f, paper[1], 0.00051f, 0.00065f, 6));
                s3.Add(Band(bone, "Fringe3_" + side, 0.00043f, paper[2], 0.00054f, 0.00079f, 7));
            }
            view.fringe1=s1.ToArray(); view.fringe2=s2.ToArray(); view.fringe3=s3.ToArray();
            view.SetFringe(0);
            SetLayer(root, Mirror.FirstPersonLayer);
            fists.psxView = view;
            return true;
        }

        static GameObject Band(Transform bone, string name, float y, Material mat, float radius, float length, int count)
        {
            var group = Empty(name,bone);
            for(int i=0;i<count;i++)
            {
                float angle=360f*i/count + 15f;
                float rad=angle*Mathf.Deg2Rad;
                var strip=Prim(PrimitiveType.Cube, group.transform,
                    new Vector3(Mathf.Sin(rad)*radius,y,Mathf.Cos(rad)*radius),
                    new Vector3(0.00030f,length,0.00006f),mat,
                    new Vector3(i%2==0?9f:-6f,angle,0),false,"Paper strip");
                strip.GetComponent<Renderer>().shadowCastingMode=ShadowCastingMode.Off;
            }
            group.SetActive(false);
            return group;
        }
    }
}
