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

        [MenuItem("Monterey/Debug/Shot: player views")] static void DbgViews() { MDW.DebugShots.Views(System.DateTime.Now.ToString("HHmmss")); }
        [MenuItem("Monterey/Debug/Shot: gait sprint")] static void DbgGaitS() { MDW.DebugShots.Gait(System.DateTime.Now.ToString("HHmmss"), MDW.Act.Sprint, 0.8f); }
        [MenuItem("Monterey/Debug/Shot: gait walk")] static void DbgGaitW() { MDW.DebugShots.Gait(System.DateTime.Now.ToString("HHmmss"), MDW.Act.Walk); }
        [MenuItem("Monterey/Debug/Dump weapon meshes")] static void DbgDump() { MDW.DebugShots.DumpWeaponMeshes(); }
        [MenuItem("Monterey/Debug/Shot: weapon lineup")] static void DbgWeapons() { MDW.DebugShots.Weapons(); }

        [MenuItem("Monterey/Play Test Map (map thử nghiệm nhỏ)")]
        public static void PlayTest()
        {
            PlayerPrefs.SetInt("MDW_TestMap", 1); PlayerPrefs.Save();
            Open();
        }

        [MenuItem("Monterey/Play Demo (chạy thử)")]
        public static void PlayDemo()
        {
            PlayerPrefs.SetInt("MDW_TestMap", 0); PlayerPrefs.Save();
            Open();
        }

        static void Open()
        {
            if (!System.IO.File.Exists("Assets/Scenes/MontereyDemo.unity")) CreateScene();
            else EditorSceneManager.OpenScene("Assets/Scenes/MontereyDemo.unity");
            EditorApplication.isPlaying = true;
        }
    }
}
#endif
