using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
namespace HBA.EditorTools
{
    // Create the original Blender shed prefab and install into the existing yard without rebuilding it.
    public static class GardenShedInstaller
    {
        const string ModelPath = "Assets/_Game/Art/Models/GardenShed.fbx";
        const string AtlasPath = "Assets/_Game/Art/Textures/ShedAtlas.png";
        const string MatPath = "Assets/_Game/Art/Materials/ShedAtlas.mat";
        const string PrefabPath = "Assets/_Game/Prefabs/GardenShed.prefab";
        const string ScenePath = "Assets/_Game/Scenes/Main.unity";
        [MenuItem("HBA/Install Garden Shed")]
        public static void Install()
        {
            var scene = SceneManager.GetActiveScene();
            if (EditorApplication.isPlaying || scene.isDirty) throw new InvalidOperationException("Close Play Mode or save existing edits first");
            if (scene.path != ScenePath) scene = EditorSceneManager.OpenScene(ScenePath);
            if (scene.isDirty) throw new InvalidOperationException("Existing scene has unsaved edits; save before installing");
            var existing = scene.GetRootGameObjects().FirstOrDefault(x => x.name == "GardenShed");
            if (existing) throw new InvalidOperationException("The shed is already installed; use the existing instance");
            var mi = AssetImporter.GetAtPath(ModelPath) as ModelImporter;
            if (mi && !Mathf.Approximately(mi.globalScale,100f)) { mi.globalScale=100f; mi.SaveAndReimport(); }
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            var atlas = AssetDatabase.LoadAssetAtPath<Texture2D>(AtlasPath);
            if (!model || !atlas) throw new InvalidOperationException("Shed source assets are missing");
            var tex = AssetImporter.GetAtPath(AtlasPath) as TextureImporter;
            if (tex) { tex.filterMode = FilterMode.Bilinear; tex.wrapMode = TextureWrapMode.Clamp; tex.mipmapEnabled = true; tex.maxTextureSize = 1024; tex.SaveAndReimport(); }
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (!shader) throw new InvalidOperationException("URP Lit unavailable");
            var mat = AssetDatabase.LoadAssetAtPath<Material>(MatPath);
            if (!mat) { mat = new Material(shader) { name = "Painted shed" }; AssetDatabase.CreateAsset(mat, MatPath); }
            mat.SetTexture("_BaseMap", atlas);
            mat.SetColor("_BaseColor", Color.white);
            mat.SetFloat("_Smoothness", .08f);
            mat.SetFloat("_EnvironmentReflections", 0f);
            mat.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            EditorUtility.SetDirty(mat);
            var wrapper = new GameObject("GardenShed");
            var imported = (GameObject)PrefabUtility.InstantiatePrefab(model, wrapper.transform);
            imported.name = "BlenderModel";
            imported.transform.localPosition = Vector3.zero;
            // This FBX imports in Blender Z-up; rotate to Unity Y-up.
            imported.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            imported.transform.localScale = Vector3.one;
            foreach (var r in imported.GetComponentsInChildren<MeshRenderer>(true))
            {
                var arr = r.sharedMaterials;
                for (int i=0;i<arr.Length;i++) arr[i] = mat;
                r.sharedMaterials = arr;
            }
            var door = imported.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Door");
            if (!door) { UnityEngine.Object.DestroyImmediate(wrapper); throw new InvalidOperationException("Separate door pivot not found"); }
            var shell = imported.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Shell");
            if (!shell) { UnityEngine.Object.DestroyImmediate(wrapper); throw new InvalidOperationException("Shed shell not found"); }
            AddCollision(shell);
            AddCollision(door);
            var prefab = PrefabUtility.SaveAsPrefabAsset(wrapper, PrefabPath);
            UnityEngine.Object.DestroyImmediate(wrapper);
            if (!prefab) throw new InvalidOperationException("Failed to save shed prefab");
            var obj = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            obj.name = "GardenShed";
            var d = obj.GetComponentsInChildren<Transform>(true).First(t => t.name == "Door");
            var doorRenderer = d.GetComponentInChildren<MeshRenderer>(true);
            Vector3 forward = doorRenderer ? doorRenderer.bounds.center - obj.transform.position : d.position - obj.transform.position;
            forward.y=0;
            if(forward.sqrMagnitude < .01f) throw new InvalidOperationException("Cannot determine front-facing door");
            // Left of the house, away from the cake and tree, facing inward.
            Vector3 location = new Vector3(-4.35f,0f,-1.6f);
            Vector3 toward = -location; toward.y=0;
            obj.transform.rotation=Quaternion.AngleAxis(Vector3.SignedAngle(forward,toward,Vector3.up),Vector3.up);
            obj.transform.position=location;
            var bs=obj.GetComponentsInChildren<Renderer>();
            var bounds=bs[0].bounds;
            foreach(var r in bs)bounds.Encapsulate(r.bounds);
            if(bounds.min.y < -.015f || bounds.min.y > .015f) obj.transform.position -= Vector3.up*bounds.min.y;
            bs=obj.GetComponentsInChildren<Renderer>();bounds=bs[0].bounds;foreach(var r in bs)bounds.Encapsulate(r.bounds);
            var house=scene.GetRootGameObjects().FirstOrDefault(x=>x.name=="House");
            var hb = house?house.GetComponentsInChildren<Renderer>().First().bounds:new Bounds();
            if(house) foreach(var r in house.GetComponentsInChildren<Renderer>()) hb.Encapsulate(r.bounds);
            var cake=scene.GetRootGameObjects().FirstOrDefault(x=>x.name=="BigCake");
            if(cake) { var cr=cake.GetComponentsInChildren<Renderer>(); if(cr.Length>0) { var cb=cr[0].bounds; foreach(var r in cr) cb.Encapsulate(r.bounds); if(bounds.Intersects(cb)) { UnityEngine.Object.DestroyImmediate(obj); throw new InvalidOperationException("Shed overlaps cake"); } } }
            if(bounds.max.y>3f || bounds.min.x < -5.95f || bounds.max.z>5.45f || (house && bounds.Intersects(hb)))
            { UnityEngine.Object.DestroyImmediate(obj); throw new InvalidOperationException("Shed out of intended yard bounds or collides with house: "+bounds); }
            Debug.Log("[Shed] bounds="+bounds+" house="+hb+" door="+d.name+" colliders="+obj.GetComponentsInChildren<Collider>().Length+" meshes="+bs.Length);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Scene save failed");
            AssetDatabase.SaveAssets();
            Selection.activeGameObject=obj;
            Preview(obj);
        }
        static void AddCollision(Transform group)
        {
            foreach(var f in group.GetComponentsInChildren<MeshFilter>(true))
            {
                if (!f.sharedMesh) continue;
                var c=f.gameObject.AddComponent<MeshCollider>();
                c.sharedMesh=f.sharedMesh;
            }
        }
        static void Preview(GameObject shed)
        {
            GameObject cv = new GameObject("Temporary shed preview camera");
            Camera cam = cv.AddComponent<Camera>();
            cam.fieldOfView=58f;
            cam.nearClipPlane=.05f;cam.farClipPlane=80f;
            cam.transform.position=new Vector3(-1.5f,1.62f,1.0f);
            cam.transform.LookAt(shed.transform.position+Vector3.up*1.12f);
            cam.clearFlags=CameraClearFlags.Skybox;
            var rt=new RenderTexture(1280,720,24);
            var prev=RenderTexture.active;
            cam.targetTexture=rt;
            cam.Render();
            RenderTexture.active=rt;
            var t=new Texture2D(1280,720,TextureFormat.RGB24,false);
            t.ReadPixels(new Rect(0,0,1280,720),0,0);t.Apply();
            string dir=Path.Combine(Application.dataPath,"../Temp/ShedTest");
            Directory.CreateDirectory(dir);
            File.WriteAllBytes(Path.Combine(dir,"GardenShedInYard.png"),t.EncodeToPNG());
            cam.targetTexture=null;RenderTexture.active=prev;
            UnityEngine.Object.DestroyImmediate(t);
            UnityEngine.Object.DestroyImmediate(rt);
            UnityEngine.Object.DestroyImmediate(cv);
        }
    }
}
