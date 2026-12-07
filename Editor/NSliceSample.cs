using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.Scripting.APIUpdating;

namespace SeptoForce.NSlicing.Editor
{
    [MovedFrom(true, sourceNamespace: "Franko.NSlicing.Editor", sourceAssembly: "Franko.NSlicing.Editor")]
    public static class NSliceSample
    {
        [MenuItem("Tools/N-Slicing/Create Sample")]
        public static void Create()
        {
            var folder = AssetDatabase.GenerateUniqueAssetPath("Assets/NSlicingSample");
            AssetDatabase.CreateFolder("Assets", Path.GetFileName(folder));
            var texture = new Texture2D(120, 120, TextureFormat.RGBA32, false);
            var pixels = new Color32[120 * 120];
            for (var y = 0; y < 120; y++)
                for (var x = 0; x < 120; x++)
                {
                    var edge = Mathf.Min(x, y, 119 - x, 119 - y);
                    var center = Mathf.Abs(x - 59.5f) < 9 && Mathf.Abs(y - 59.5f) < 9;
                    var ornament = Mathf.Abs(x - 59.5f) < 9 && (y < 18 || y > 101) ||
                        Mathf.Abs(y - 59.5f) < 9 && (x < 18 || x > 101);
                    pixels[y * 120 + x] = center || ornament ? new Color32(236, 172, 75, 255) :
                        edge < 3 ? new Color32(39, 53, 76, 255) : edge < 7 ? new Color32(118, 175, 198, 255) :
                        (x / 6 + y / 6) % 2 == 0 ? new Color32(42, 66, 83, 255) : new Color32(50, 77, 95, 255);
                }
            texture.SetPixels32(pixels);
            texture.Apply();
            var texturePath = folder + "/OrnamentPanel.png";
            File.WriteAllBytes(texturePath, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(texturePath);
            var importer = (TextureImporter)AssetImporter.GetAtPath(texturePath);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 100;
            importer.mipmapEnabled = false;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            var textureSettings = new TextureImporterSettings();
            importer.ReadTextureSettings(textureSettings);
            textureSettings.spriteMeshType = SpriteMeshType.FullRect;
            importer.SetTextureSettings(textureSettings);
            importer.SaveAndReimport();
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(texturePath);
            var stretch = CreateDefinition(folder + "/Stretch.asset", sprite, SliceMode.Stretch);
            var tiled = CreateDefinition(folder + "/Tiled.asset", sprite, SliceMode.Tile);

            var previous = SceneManager.GetActiveScene();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            try
            {
                SceneManager.SetActiveScene(scene);
                var root = new GameObject("N-Slicing Sample", typeof(Canvas), typeof(CanvasScaler));
                var canvas = root.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                var scaler = root.GetComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1000, 700);
                AddImage(root.transform, "Native 5x5", stretch, new Vector2(-350, 80), new Vector2(120, 120));
                AddImage(root.transform, "Stretched 5x5", stretch, new Vector2(60, 160), new Vector2(580, 180));
                AddImage(root.transform, "Tiled 5x5", tiled, new Vector2(60, -130), new Vector2(580, 300));
                EditorSceneManager.SaveScene(scene, folder + "/NSlicingSample.unity");
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, true);
                if (previous.IsValid() && previous.isLoaded)
                    SceneManager.SetActiveScene(previous);
            }
            AssetDatabase.SaveAssetIfDirty(stretch);
            AssetDatabase.SaveAssetIfDirty(tiled);
            Selection.activeObject = stretch;
            NSliceEditorWindow.Open(stretch);
            Debug.Log($"N-Slicing sample created in {folder}. The original open scenes were preserved.");
        }

        private static NSliceDefinition CreateDefinition(string path, Sprite sprite, SliceMode mode)
        {
            var data = ScriptableObject.CreateInstance<NSliceDefinition>();
            var bands = new[]
            {
                new SliceBand(0.15f, SliceMode.Fixed), new SliceBand(0.4f, mode),
                new SliceBand(0.6f, SliceMode.Fixed), new SliceBand(0.85f, mode), new SliceBand(1, SliceMode.Fixed)
            };
            data.Configure(sprite, new SliceAxis(bands), new SliceAxis(bands));
            AssetDatabase.CreateAsset(data, path);
            return data;
        }

        private static void AddImage(Transform parent, string name, NSliceDefinition data, Vector2 position, Vector2 size)
        {
            var item = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(NSliceModifier));
            item.transform.SetParent(parent, false);
            var rect = (RectTransform)item.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            var image = item.GetComponent<Image>();
            image.sprite = data.Sprite;
            image.raycastTarget = false;
            item.GetComponent<NSliceModifier>().Definition = data;
        }
    }
}
