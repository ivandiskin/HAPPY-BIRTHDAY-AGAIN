using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace HBA.EditorTools
{
    /// <summary>Мелкие помощники для сборщика. Только для редактора.</summary>
    public static class BuildUtil
    {
        public const string Root = "Assets/_Game";
        public const string Models = Root + "/Art/Models";

        public static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        /// <summary>Загрузить или создать ассет. Существующий не пересоздаём — ссылки на него не ломаются.</summary>
        public static T LoadOrCreate<T>(string path) where T : ScriptableObject
        {
            var a = AssetDatabase.LoadAssetAtPath<T>(path);
            if (a != null) return a;
            EnsureFolder(Path.GetDirectoryName(path).Replace('\\', '/'));
            a = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(a, path);
            return a;
        }

        public static Material Mat(string path, Color c, string shader = "Universal Render Pipeline/Lit", float smooth = 0.12f)
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                EnsureFolder(Path.GetDirectoryName(path).Replace('\\', '/'));
                m = new Material(Shader.Find(shader));
                AssetDatabase.CreateAsset(m, path);
            }
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
            EditorUtility.SetDirty(m);
            return m;
        }

        public static GameObject Model(string name) => AssetDatabase.LoadAssetAtPath<GameObject>($"{Models}/{name}.fbx");

        public static GameObject Prim(PrimitiveType type, Transform parent, Vector3 pos, Vector3 scale, Material mat, Vector3 euler = default, bool collider = false, string name = null)
        {
            var go = GameObject.CreatePrimitive(type);
            if (name != null) go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(euler);
            go.transform.localScale = scale;
            if (mat) go.GetComponent<Renderer>().sharedMaterial = mat;
            if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        public static GameObject Empty(string name, Transform parent, Vector3 pos = default, Vector3 euler = default)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(euler);
            return go;
        }

        public static Transform FindDeep(Transform t, string name)
        {
            if (t.name == name) return t;
            foreach (Transform c in t)
            {
                var r = FindDeep(c, name);
                if (r) return r;
            }
            return null;
        }

        public static GameObject PlaceModel(GameObject model, Transform parent, Vector3 pos = default, Vector3 euler = default, float scale = 1f)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(model);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(euler);
            go.transform.localScale = Vector3.one * scale;
            return go;
        }

        /// <summary>Границы всех рендереров в локальных координатах root.</summary>
        public static Bounds LocalBounds(Transform root, Transform of)
        {
            var rs = of.GetComponentsInChildren<Renderer>(true);
            bool init = false;
            var b = new Bounds();
            foreach (var r in rs)
            {
                var mf = r.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;
                var mb = mf.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var corner = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    var p = root.InverseTransformPoint(r.transform.TransformPoint(corner));
                    if (!init) { b = new Bounds(p, Vector3.zero); init = true; }
                    else b.Encapsulate(p);
                }
            }
            return b;
        }

        public static void SetLayerRecursive(GameObject go, int layer)
        {
            go.layer = layer;
            foreach (Transform c in go.transform) SetLayerRecursive(c.gameObject, layer);
        }

        // ---- текст в мире ----

        public static Text WorldText(Transform parent, string text, Vector3 pos, Vector3 euler, Font font, Color color,
            float widthM = 0.4f, float heightM = 0.2f, int fontSize = 60, TextAnchor anchor = TextAnchor.MiddleCenter, string name = "Text")
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Canvas));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(euler);
            const float px = 0.001f;
            go.transform.localScale = Vector3.one * px;
            var rt = (RectTransform)go.transform;
            rt.sizeDelta = new Vector2(widthM / px, heightM / px);
            go.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            var t = new GameObject("Label", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            t.transform.SetParent(go.transform, false);
            var trt = (RectTransform)t.transform;
            trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one; trt.offsetMin = trt.offsetMax = Vector2.zero;
            t.font = font;
            t.fontSize = fontSize;
            t.color = color;
            t.alignment = anchor;
            t.supportRichText = true;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            t.text = text;
            return t;
        }

        // ---- экранный интерфейс ----

        public static RectTransform UiRect(string name, Transform parent, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return rt;
        }

        public static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        public static Image UiImage(string name, Transform parent, Color c, Vector2 anchor, Vector2 pos, Vector2 size, float rot = 0)
        {
            var rt = UiRect(name, parent, anchor, new Vector2(0.5f, 0.5f), pos, size);
            rt.localRotation = Quaternion.Euler(0, 0, rot);
            var img = rt.gameObject.AddComponent<Image>();
            img.color = c;
            img.raycastTarget = false;
            return img;
        }

        public static Text UiText(string name, Transform parent, string text, Font font, int size, Color c, Vector2 anchor, Vector2 pos, Vector2 box, TextAnchor align = TextAnchor.MiddleCenter, float rot = 0)
        {
            var rt = UiRect(name, parent, anchor, new Vector2(0.5f, 0.5f), pos, box);
            rt.localRotation = Quaternion.Euler(0, 0, rot);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = font;
            t.fontSize = size;
            t.color = c;
            t.alignment = align;
            t.text = text;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            return t;
        }

        /// <summary>Кнопка — просто надпись от руки с подчёркиванием, без "карточки".</summary>
        public static Button UiButton(string name, Transform parent, string text, Font font, int size, Color c, Color hover, Vector2 pos, float rot, out Text label)
        {
            label = UiText(name, parent, text, font, size, c, new Vector2(0.5f, 0.5f), pos, new Vector2(620, size * 1.6f), TextAnchor.MiddleCenter, rot);
            label.raycastTarget = true;
            // цвет кнопки множится на цвет надписи, поэтому надпись белая, а цвета — в ColorBlock
            label.color = Color.white;
            var b = label.gameObject.AddComponent<Button>();
            b.targetGraphic = label;
            var colors = b.colors;
            colors.normalColor = c;
            colors.highlightedColor = hover;
            colors.selectedColor = c;
            colors.pressedColor = hover * 0.8f;
            colors.fadeDuration = 0.05f;
            b.colors = colors;
            var underline = UiImage("Underline", label.transform, c, new Vector2(0.5f, 0f), new Vector2(0, 6), new Vector2(text.Length * size * 0.42f, 4), -1.2f);
            underline.color = new Color(c.r, c.g, c.b, 0.6f);
            return b;
        }
    }
}
