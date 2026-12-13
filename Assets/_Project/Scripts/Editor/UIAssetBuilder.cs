using System.Linq;
using System.Text;
using DeadFrequency.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace DeadFrequency.EditorTools
{
    /// <summary>
    /// Builds the UI's TextMeshPro font assets from the Barlow TTFs, makes Barlow the project default, moves
    /// existing scene/prefab text onto it, and imports the generated icons as sprites.
    /// </summary>
    public static class UIAssetBuilder
    {
        const string SourceDir = "Assets/_Project/Fonts/Barlow/";
        const string OutDir = "Assets/_Project/Resources/Fonts/";
        const string TmpSettingsPath = "Assets/TextMesh Pro/Resources/TMP Settings.asset";
        const string LegacyFontPath = "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset";

        [MenuItem("Dead Frequency/Build UI Fonts", priority = 40)]
        public static void BuildFonts()
        {
            System.IO.Directory.CreateDirectory(OutDir);
            var legacy = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(LegacyFontPath);

            if (EditorSceneManager.GetActiveScene().isDirty)
            {
                Debug.LogError("[UI] Save the open scene first: building the fonts reopens scenes.");
                return;
            }
            // The two families UI code asks for (named so the runtime finds them); Bold (700) and
            // SemiBold (600) map to real cuts.
            var body = Create("Barlow-Regular", "Barlow SDF", legacy);
            var display = Create("BarlowCondensed-SemiBold", "Barlow Condensed SDF", legacy);
            SetWeight(body, 6, Create("Barlow-SemiBold", null, legacy));
            SetWeight(body, 7, Create("Barlow-Bold", null, legacy));
            SetWeight(display, 6, Create("BarlowCondensed-Bold", null, legacy));
            SetWeight(display, 7, Create("BarlowCondensed-ExtraBold", null, legacy));

            var settings = AssetDatabase.LoadAssetAtPath<TMP_Settings>(TmpSettingsPath);
            if (settings != null)
            {
                var so = new SerializedObject(settings);
                so.FindProperty("m_defaultFontAsset").objectReferenceValue = body;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(settings);
            }
            AssetDatabase.SaveAssets();
            ReplaceProjectFonts(legacy, body);
            Debug.Log("[UI] Fonts built: " + OutDir);
        }

        static string Charset()
        {
            var sb = new StringBuilder();
            for (int c = 32; c < 127; c++) sb.Append((char)c);
            for (int c = 160; c < 256; c++) sb.Append((char)c);
            sb.Append("–—‘’“”•…→←↑↓×✓€™");
            return sb.ToString();
        }

        /// <summary>A static SDF font asset with the UI charset baked in; anything else falls back to LiberationSans.</summary>
        static TMP_FontAsset Create(string file, string assetName, TMP_FontAsset fallback)
        {
            assetName ??= file + " SDF";
            string path = OutDir + assetName + ".asset";
            AssetDatabase.DeleteAsset(path);
            var font = AssetDatabase.LoadAssetAtPath<Font>(SourceDir + file + ".ttf");
            var asset = TMP_FontAsset.CreateFontAsset(font, 64, 8, GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, false);
            asset.name = assetName;
            AssetDatabase.CreateAsset(asset, path);
            asset.atlasTexture.name = file + " Atlas";
            AssetDatabase.AddObjectToAsset(asset.atlasTexture, asset);
            asset.material.name = file + " Material";
            AssetDatabase.AddObjectToAsset(asset.material, asset);

            asset.TryAddCharacters(Charset(), out string missing);
            if (!string.IsNullOrEmpty(missing)) Debug.Log($"[UI] {file}: not in font, uses fallback: {missing}");
            asset.atlasPopulationMode = AtlasPopulationMode.Static; // no atlas churn in play mode / git
            if (fallback != null) asset.fallbackFontAssetTable = new System.Collections.Generic.List<TMP_FontAsset> { fallback };
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssets();
            return asset;
        }

        static void SetWeight(TMP_FontAsset family, int index, TMP_FontAsset cut)
        {
            var so = new SerializedObject(family);
            var table = so.FindProperty("m_FontWeightTable");
            if (table.arraySize <= index) table.arraySize = 10;
            table.GetArrayElementAtIndex(index).FindPropertyRelative("regularTypeface").objectReferenceValue = cut;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(family);
        }

        /// <summary>Points every TextMeshPro component in the prefabs and scenes at the new body font.</summary>
        static void ReplaceProjectFonts(TMP_FontAsset legacy, TMP_FontAsset body)
        {
            if (legacy == null || body == null) return;
            int changed = 0;
            foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/_Project" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var root = PrefabUtility.LoadPrefabContents(path);
                int n = Swap(root.GetComponentsInChildren<TMP_Text>(true), legacy, body);
                if (n > 0) PrefabUtility.SaveAsPrefabAsset(root, path);
                PrefabUtility.UnloadPrefabContents(root);
                changed += n;
            }

            var active = EditorSceneManager.GetActiveScene().path;
            foreach (var guid in AssetDatabase.FindAssets("t:Scene", new[] { "Assets/_Project/Scenes" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                var texts = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<TMP_Text>(true)).ToArray();
                int n = Swap(texts, legacy, body);
                if (n > 0) EditorSceneManager.SaveScene(scene);
                changed += n;
            }
            if (!string.IsNullOrEmpty(active)) EditorSceneManager.OpenScene(active, OpenSceneMode.Single);
            Debug.Log($"[UI] Moved {changed} text component(s) to {body.name}");
        }

        static int Swap(TMP_Text[] texts, TMP_FontAsset legacy, TMP_FontAsset body)
        {
            int n = 0;
            foreach (var t in texts)
            {
                if (t.font != legacy && t.font != null) continue;
                t.font = body;
                t.fontSharedMaterial = body.material;
                EditorUtility.SetDirty(t);
                n++;
            }
            return n;
        }
    }

    /// <summary>Generated icons (Resources/Icons) import as crisp, tintable UI sprites.</summary>
    sealed class IconImportSettings : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            if (!assetPath.Replace('\\', '/').Contains("/Resources/Icons/")) return;
            var importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = true;
            importer.filterMode = FilterMode.Trilinear;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
        }
    }
}
