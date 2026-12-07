using UnityEngine;
using UnityEngine.SceneManagement;

namespace GameCore.TitleMenu
{
    /// <summary>
    /// The one place that knows the title screen's scene. Every "back to the menu" in the game (pause menu MAIN MENU,
    /// bankruptcy, "Continue" with nothing to continue) goes through <see cref="Load"/>. The old MainMenu scene is no
    /// longer loaded by anything (kept on disk, out of the build).
    /// </summary>
    public static class TitleMenuScene
    {
        public const string Name = "TitleMenu";

        /// <summary>True while the title scene is the active scene.</summary>
        public static bool IsActive => SceneManager.GetActiveScene().name == Name;

        /// <summary>Returns to the title screen (the boot splash only ever plays once per session).</summary>
        public static void Load()
        {
            Time.timeScale = 1f;   // the menu must not inherit the pause
            SceneManager.LoadScene(Name);
        }
    }
}
