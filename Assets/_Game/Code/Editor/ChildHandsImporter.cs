using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine;

namespace HBA.EditorTools
{
    // Blender stores vertices in meters; the supplied PSX FBX's rig uses another basis.
    // Bake into the original FBX bind space during import, never by copying joints every frame.
    [ScriptedImporter(1, "hbaskin")]
    public sealed class ChildHandsImporter : ScriptedImporter
    {
        const string Original = "Assets/_Game/Art/Models/PSXArms/arms_rig.fbx";

        [Serializable] sealed class SkinData
        {
            public float[] points, normals, uv, weights, anchorPositions;
            public int[] indices, groups;
            public string[] bones, anchorNames;
        }

        static Vector3 Triple(float[] a, int i) => new Vector3(a[3*i],a[3*i+1],a[3*i+2]);
        static Matrix4x4 Basis(Vector3[] p)
        {
            var m = Matrix4x4.identity;
            m.SetColumn(0, (Vector4)(p[1]-p[0]));
            m.SetColumn(1, (Vector4)(p[2]-p[0]));
            m.SetColumn(2, (Vector4)(p[3]-p[0]));
            m.SetColumn(3, new Vector4(p[0].x,p[0].y,p[0].z,1));
            return m;
        }

        public override void OnImportAsset(AssetImportContext ctx)
        {
            ctx.DependsOnArtifact(Original);
            var rig = AssetDatabase.LoadAssetAtPath<GameObject>(Original);
            if (!rig) { ctx.LogImportError("Missing PSX skeleton for the birthday hand skin."); return; }
            var src = rig.GetComponentInChildren<SkinnedMeshRenderer>(true);
            if (!src || !src.sharedMesh) { ctx.LogImportError("Missing reference skin."); return; }
            var bp = src.sharedMesh.bindposes;
            var transforms = src.bones;
            var byName = new Dictionary<string,int>();
            for (int i=0; i<transforms.Length; ++i)
                if (transforms[i]) byName[transforms[i].name] = i;
            var d = JsonUtility.FromJson<SkinData>(System.IO.File.ReadAllText(ctx.assetPath));
            var from = new Vector3[4]; var to = new Vector3[4];
            for (int i=0;i<4;++i) {
                from[i] = Triple(d.anchorPositions,i);
                to[i] = bp[byName[d.anchorNames[i]]].inverse.MultiplyPoint3x4(Vector3.zero);
            }
            var conv = Basis(to) * Basis(from).inverse;
            if (Mathf.Abs(conv.determinant)<.0000001f) {ctx.LogImportError("Singular hand bind-space matrix.");return;}
            var rot = conv.inverse.transpose;
            int count = d.points.Length/3;
            var v = new Vector3[count]; var n = new Vector3[count]; var uv = new Vector2[count]; var w = new BoneWeight[count];
            var boneIndex = new int[d.bones.Length]; for (int b=0;b<d.bones.Length;++b) boneIndex[b]=byName[d.bones[b]];
            for (int i=0;i<count;++i) {
                v[i]=conv.MultiplyPoint3x4(Triple(d.points,i)); n[i]=rot.MultiplyVector(Triple(d.normals,i)).normalized;
                uv[i]=new Vector2(d.uv[2*i],d.uv[2*i+1]);
                int j=4*i; w[i]=new BoneWeight {
                    boneIndex0=boneIndex[d.groups[j]],boneIndex1=boneIndex[d.groups[j+1]],boneIndex2=boneIndex[d.groups[j+2]],boneIndex3=boneIndex[d.groups[j+3]],
                    weight0=d.weights[j],weight1=d.weights[j+1],weight2=d.weights[j+2],weight3=d.weights[j+3]
                };
            }
            var triangles=d.indices;
            if(conv.determinant<0)
                for(int i=0;i<triangles.Length;i+=3) {int tmp=triangles[i+1];triangles[i+1]=triangles[i+2];triangles[i+2]=tmp;}
            var skin = new Mesh {name="BirthdayHands", vertices=v, normals=n, uv=uv, bindposes=bp, boneWeights=w, triangles=triangles};
            skin.RecalculateBounds();
            ctx.AddObjectToAsset("skin",skin);ctx.SetMainObject(skin);
        }
    }
}
