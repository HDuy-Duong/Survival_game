#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace MDW.EditorTools
{
    /// <summary>Menu: Monterey > Create Demo Scene. The game also bootstraps itself in any scene when you press Play.</summary>
    public static class MontereySetup
    {
        [MenuItem("Monterey/Create Demo Scene (tạo scene demo)")]
        public static void CreateScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            System.IO.Directory.CreateDirectory("Assets/Scenes");
            const string path = "Assets/Scenes/MontereyDemo.unity";
            EditorSceneManager.SaveScene(scene, path);
            var list = new System.Collections.Generic.List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            if (!list.Exists(s => s.path == path)) list.Insert(0, new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = list.ToArray();
            Debug.Log("Monterey: scene created at " + path + ". Press Play to start the demo.");
        }

        [MenuItem("Monterey/Play Demo (chạy thử)")]
        public static void PlayDemo()
        {
            if (!System.IO.File.Exists("Assets/Scenes/MontereyDemo.unity")) CreateScene();
            else EditorSceneManager.OpenScene("Assets/Scenes/MontereyDemo.unity");
            EditorApplication.isPlaying = true;
        }
    }
}
#endif
