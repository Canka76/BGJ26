using UnityEngine;

namespace BGJ26.Game
{
    /// <summary>Build-settings scene names and the one quit path.</summary>
    public static class GameScenes
    {
        public const string Menu = "Menu";
        public const string Game = "demo_Scene";

        public static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
