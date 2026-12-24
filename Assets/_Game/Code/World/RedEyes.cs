using UnityEngine;
using UnityEngine.Rendering;

namespace HBA
{
    /// <summary>Пара светящихся красных глаз. Материал без освещения, поэтому их видно и в полной темноте.</summary>
    public static class RedEyes
    {
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor"), ColorId = Shader.PropertyToID("_Color");
        static readonly Color Red = new(3.2f, 0.1f, 0.05f);

        /// <summary>Новый материал на каждого владельца: удалить его должен тот, кто создал.</summary>
        public static Material CreateMaterial()
        {
            var shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (!shader) shader = Shader.Find("Sprites/Default");
            var m = new Material(shader) { name = "Red eyes", hideFlags = HideFlags.DontSave };
            SetGlow(m, 1f);
            return m;
        }

        /// <summary>Яркость глаз: 1 — обычная, 0 — погасли.</summary>
        public static void SetGlow(Material mat, float strength)
        {
            if (!mat) return;
            Color c = Red * Mathf.Max(0f, strength);
            c.a = 1f;
            if (mat.HasProperty(BaseColorId)) mat.SetColor(BaseColorId, c);
            if (mat.HasProperty(ColorId)) mat.SetColor(ColorId, c);
        }

        /// <summary>Два глаза в координатах родителя.</summary>
        public static void Pair(Transform parent, Vector3 a, Vector3 b, float size, Material mat)
        {
            Eye("EyeL", parent, a, size, mat);
            Eye("EyeR", parent, b, size, mat);
        }

        static void Eye(string name, Transform parent, Vector3 at, float size, Material mat)
        {
            var e = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            e.name = name;
            e.layer = parent.gameObject.layer;
            var col = e.GetComponent<Collider>();
            col.enabled = false;
            Object.Destroy(col);
            e.transform.SetParent(parent, false);
            e.transform.localPosition = at;
            e.transform.localScale = Vector3.one * size;
            var r = e.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
        }
    }
}
