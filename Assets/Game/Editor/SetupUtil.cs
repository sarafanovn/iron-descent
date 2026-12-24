using System.Linq;
using UnityEditor;
using UnityEngine;

namespace DungeonShooter.EditorTools
{
    // Общие помощники для сборки префабов и ассетов из кода.
    public static class SetupUtil
    {
        public const string Root = "Assets/Game";

        public static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            var parent = System.IO.Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(path));
        }

        public static GameObject Model(string path, string name)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (asset == null) throw new System.Exception($"[ProjectSetup] model not found: {path}");
            var go = (GameObject)PrefabUtility.InstantiatePrefab(asset);
            PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            go.name = name;
            foreach (var c in go.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
            return go;
        }

        public static Bounds Measure(GameObject go)
        {
            var renderers = go.GetComponentsInChildren<Renderer>();
            var b = renderers[0].bounds;
            foreach (var r in renderers.Skip(1)) b.Encapsulate(r.bounds);
            return b;
        }

        // Масштаб до нужной высоты, центр по XZ, основание на y = 0. Вызывать после SetParent к корню в (0,0,0).
        public static void FitHeight(GameObject model, float height)
        {
            if (model.GetComponentsInChildren<Renderer>().Length == 0) return;
            var before = Measure(model);
            if (before.size.y < 1e-4f) return;
            model.transform.localScale *= height / before.size.y;
            Ground(model);
        }

        // Масштаб так, чтобы проекция на пол влезла в квадрат footprint×footprint, а высота не превысила maxHeight.
        public static void FitFootprint(GameObject model, float footprint, float maxHeight)
        {
            var b = Measure(model);
            float k = footprint / Mathf.Max(b.size.x, b.size.z, 1e-4f);
            if (b.size.y * k > maxHeight) k = maxHeight / Mathf.Max(b.size.y, 1e-4f);
            model.transform.localScale *= k;
            Ground(model);
        }

        static void Ground(GameObject model)
        {
            var b = Measure(model);
            model.transform.position -= new Vector3(b.center.x, b.min.y, b.center.z);
        }

        public static void SetLayer(GameObject go, int layer)
        {
            foreach (var t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
        }

        public static GameObject Save(GameObject go, string path)
        {
            EnsureFolder(System.IO.Path.GetDirectoryName(path).Replace('\\', '/'));
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, path);
            Object.DestroyImmediate(go);
            return prefab;
        }

        public static T CreateOrLoad<T>(string path, System.Action<T> initNew = null) where T : ScriptableObject
        {
            var a = AssetDatabase.LoadAssetAtPath<T>(path);
            if (a != null) return a;
            EnsureFolder(System.IO.Path.GetDirectoryName(path).Replace('\\', '/'));
            a = ScriptableObject.CreateInstance<T>();
            initNew?.Invoke(a);
            AssetDatabase.CreateAsset(a, path);
            return a;
        }

        public static Material Mat(string name, Shader shader, Color color)
        {
            string path = $"{Root}/Materials/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(shader);
                AssetDatabase.CreateAsset(m, path);
            }
            m.shader = shader;
            m.SetColor("_BaseColor", color);
            EditorUtility.SetDirty(m);
            return m;
        }

        public static Texture2D Texture(string path, bool normalMap = false, bool sRGB = true)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            if (importer == null) throw new System.Exception($"[ProjectSetup] texture not found: {path}");
            var type = normalMap ? TextureImporterType.NormalMap : TextureImporterType.Default;
            if (importer.textureType != type || importer.sRGBTexture != sRGB)
            {
                importer.textureType = type;
                importer.sRGBTexture = sRGB;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        // Импорт PNG как спрайта с 9-slice рамкой.
        public static Sprite Sprite(string path, float border = 0f)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            if (importer == null) throw new System.Exception($"[ProjectSetup] sprite not found: {path}");
            var b = new Vector4(border, border, border, border);
            if (importer.textureType != TextureImporterType.Sprite || importer.spriteBorder != b)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spriteBorder = b;
                importer.mipmapEnabled = false;
                importer.alphaIsTransparency = true;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        // Процедурная PNG-текстура (сохраняется как ассет).
        public static Texture2D GenerateTexture(string path, int size, System.Func<int, int, Color> pixel, TextureWrapMode wrap)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
                tex.SetPixel(x, y, pixel(x, y));
            System.IO.File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.wrapMode = wrap;
            importer.alphaIsTransparency = true;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
    }
}
