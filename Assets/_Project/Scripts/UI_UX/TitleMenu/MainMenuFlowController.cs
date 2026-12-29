namespace GameCore.TitleMenu
{
    /// <summary>What the title menu lets the player do: first a manager, then a game, then saves to go back to.</summary>
    public static class MainMenuFlowController
    {
        public const string Continue = "btn-continue", New = "btn-new", Load = "btn-load", Sandbox = "btn-sandbox", Tutorial = "btn-tutorial",
                            Avatar = "btn-avatar", Settings = "btn-settings", Credits = "btn-credits", Quit = "btn-quit";

        public static bool IsOpen(string id, bool hasProfile, bool hasSave) => id switch
        {
            Avatar or Settings or Credits or Quit => true,
            Continue or Load => hasProfile && hasSave,
            _ => hasProfile,
        };

        /// <summary>The rows from top to bottom. The only thing a new player can do comes first.</summary>
        public static string[] Rows(bool hasProfile) => hasProfile
            ? new[] { Continue, New, Load, Sandbox, Tutorial, Avatar, Settings, Credits, Quit }
            : new[] { Avatar, Continue, New, Load, Sandbox, Tutorial, Settings, Credits, Quit };
    }
}
