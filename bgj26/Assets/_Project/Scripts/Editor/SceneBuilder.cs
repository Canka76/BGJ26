using System.IO;
using BGJ26.Game;
using BGJ26.Potion;
using BGJ26.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;

namespace BGJ26.Editor
{
    /// <summary>
    /// Builds Assets/_Project/Scenes/Shop.unity from scratch and registers it in Build Settings.
    /// </summary>
    public static class SceneBuilder
    {
        private const string ScenePath = "Assets/_Project/Scenes/Shop.unity";

        [MenuItem("Tools/BGJ26/Build Shop Scene")]
        public static void BuildMenu() => Build();

        /// <summary>Called by -executeMethod from the command line.</summary>
        public static void RunFromCli() => Build();

        private static void Build()
        {
            // Ensure scenes directory exists
            const string dir = "Assets/_Project/Scenes";
            if (!Directory.Exists(dir))
                Directory.CreateDirectory(dir);

            // Create a new empty scene
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            // --- Camera (required; EmptyScene has none) ---
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.1f, 0.1f, 0.1f);
            camGo.AddComponent<AudioListener>();


            // --- Canvas (1920×1080 Screen Space Overlay) ---
            var canvasGo = new GameObject("Canvas");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;

            var scaler = canvasGo.AddComponent<UnityEngine.UI.CanvasScaler>();
            scaler.uiScaleMode        = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);

            canvasGo.AddComponent<UnityEngine.UI.GraphicRaycaster>();

            // --- EventSystem with legacy StandaloneInputModule ---
            var esGo = new GameObject("EventSystem");
            esGo.AddComponent<EventSystem>();
            esGo.AddComponent<StandaloneInputModule>();

            // --- ShopLoop GameObject carrying all runtime components ---
            var shopGo = new GameObject("ShopLoop");
            shopGo.AddComponent<ShopLoop>();
            shopGo.AddComponent<BrewController>();
            shopGo.AddComponent<DialogueView>();
            // BrewView is NOT created here: its panel is hand-built and laid out in the
            // editor (see BREWING_DESIGN.md), then found at runtime by ShopLoop. If a
            // BrewPanel prefab exists under Assets/_Project/Prefabs, drop it into the
            // scene under Canvas before pressing Play.

            // --- Save scene ---
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.Refresh();

            // --- Add to Build Settings at index 0 ---
            var scenes = EditorBuildSettings.scenes;
            var newScene = new EditorBuildSettingsScene(ScenePath, true);

            // Remove any existing entry for this path
            var list = new System.Collections.Generic.List<EditorBuildSettingsScene>(scenes);
            list.RemoveAll(s => s.path == ScenePath);
            list.Insert(0, newScene);
            EditorBuildSettings.scenes = list.ToArray();

            Debug.Log($"[SceneBuilder] Shop scene built and registered at {ScenePath}");
        }
    }
}
