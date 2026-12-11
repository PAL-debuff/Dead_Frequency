using UnityEditor;
using UnityEditor.SceneManagement;

namespace DeadFrequency.EditorTools
{
    /// <summary>
    /// Always enter Play Mode from the MainMenu scene. The Lobby and Game scenes need a running
    /// network session, so playing them directly would do nothing useful.
    /// </summary>
    [InitializeOnLoad]
    static class PlayModeStartScene
    {
        static PlayModeStartScene() => EditorApplication.delayCall += Apply;

        public static void Apply()
        {
            var scene = AssetDatabase.LoadAssetAtPath<SceneAsset>(ProjectBuilder.MainMenuScenePath);
            if (scene != null) EditorSceneManager.playModeStartScene = scene;
        }
    }
}
