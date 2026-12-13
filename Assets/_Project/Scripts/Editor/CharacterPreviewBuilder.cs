using UnityEditor;
using UnityEngine;

namespace DeadFrequency.EditorTools
{
    /// <summary>
    /// Bakes Resources/UI/CharacterPreview.prefab: plain (non-networked) copies of the four survivor models
    /// taken from the Player prefab, so the lobby can show the picked survivor on a turntable.
    /// </summary>
    static class CharacterPreviewBuilder
    {
        const string PlayerPrefab = "Assets/_Project/Prefabs/Player.prefab";
        const string Folder = "Assets/_Project/Resources/UI";
        const string Output = Folder + "/CharacterPreview.prefab";

        [MenuItem("Dead Frequency/Build Character Preview")]
        public static void Build()
        {
            var contents = PrefabUtility.LoadPrefabContents(PlayerPrefab);
            try
            {
                var visual = contents.GetComponentInChildren<DeadFrequency.View.PlayerVisual>(true);
                var so = new SerializedObject(visual);
                var models = so.FindProperty("m_CharacterModels");

                var root = new GameObject("CharacterPreview");
                for (int i = 0; i < models.arraySize; i++)
                {
                    var source = models.GetArrayElementAtIndex(i).objectReferenceValue as GameObject;
                    if (source == null) continue;
                    var copy = Object.Instantiate(source, root.transform);
                    copy.name = source.name;
                    copy.transform.localPosition = Vector3.zero;
                    copy.transform.localRotation = Quaternion.identity;
                    copy.transform.localScale = source.transform.localScale;
                    copy.SetActive(i == 0);
                    foreach (var r in copy.GetComponentsInChildren<Renderer>(true))
                        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }

                if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/_Project/Resources", "UI");
                PrefabUtility.SaveAsPrefabAsset(root, Output);
                Object.DestroyImmediate(root);
                Debug.Log($"[UI] Character preview saved: {Output} ({models.arraySize} models)");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }
        }
    }
}
