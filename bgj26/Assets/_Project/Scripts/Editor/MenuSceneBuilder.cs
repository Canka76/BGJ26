using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;

namespace BGJ26.Editor
{
    /// <summary>
    /// Builds Assets/_Project/Scenes/Menu.unity from scratch and registers the two-scene
    /// build list: Menu first, then the game scene.
    /// </summary>
    public static class MenuSceneBuilder
    {
        private const string ScenePath = "Assets/_Project/Scenes/Menu.unity";
        private const string GameScenePath = "Assets/Scenes/demo_Scene.unity";

        [MenuItem("Tools/BGJ26/Build Menu Scene")]
        public static void BuildMenu() => Build();

        /// <summary>Called by -executeMethod from the command line.</summary>
        public static void RunFromCli() => Build();

        private static void Build()
        {
            const string dir = "Assets/_Project/Scenes";
            if (!Directory.Exists(dir))
                Directory.CreateDirectory(dir);

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // --- Camera (required; EmptyScene has none) ---
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.06f, 0.05f, 0.08f);
            camGo.AddComponent<AudioListener>();

            // --- EventSystem with legacy StandaloneInputModule ---
            var esGo = new GameObject("EventSystem");
            esGo.AddComponent<EventSystem>();
            esGo.AddComponent<StandaloneInputModule>();

            // --- StartMenu GameObject; hand-place the canvas/header/buttons here, then add
            //     StartMenuView and wire its fields in the Inspector. ---
            var menuGo = new GameObject("StartMenu");

            // --- Save scene ---
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.Refresh();

            // --- Build Settings: Menu first, then the game scene ---
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(ScenePath, true),
                new EditorBuildSettingsScene(GameScenePath, true),
            };

            Debug.Log($"[MenuSceneBuilder] Menu scene built and registered at {ScenePath}");
        }
    }
}
