using UnityEngine;

namespace GameCore.TitleMenu
{
    /// <summary>
    /// The player's company, named after them: "Tad Savage" runs "TAD DISTRIBUTION". The first word of the name in
    /// PlayerPrefs "PlayerName" (set on New Career) is the owner; nobody signed in yet = Tug Dudley, the default boss.
    /// Used by the title screen's shipping-label logo and the loading screen's logo card.
    /// </summary>
    public static class CompanyBrand
    {
        public const string DefaultPlayer = "Tug Dudley";
        public const string Kind = "DISTRIBUTION";

        /// <summary>"TAD" for "Tad Savage" (first word, upper case, at most 14 letters).</summary>
        public static string Owner(string playerName = null)
        {
            string n = (playerName ?? PlayerPrefs.GetString("PlayerName", "")).Trim();
            if (string.IsNullOrEmpty(n)) n = DefaultPlayer;
            int sp = n.IndexOf(' ');
            if (sp > 0) n = n.Substring(0, sp);
            if (n.Length > 14) n = n.Substring(0, 14);
            return n.ToUpperInvariant();
        }

        /// <summary>"TAD DISTRIBUTION".</summary>
        public static string Name(string playerName = null) => $"{Owner(playerName)} {Kind}";

        /// <summary>"TAD DISTRIBUTION CO." for the small sender line on a label.</summary>
        public static string Sender(string playerName = null) => $"{Name(playerName)} CO.";

        /// <summary>A font size that keeps a logo line of <paramref name="text"/> inside a box that fits
        /// <paramref name="fitsChars"/> characters at <paramref name="maxSize"/>.</summary>
        public static int FitSize(string text, int maxSize, float fitsChars, int minSize)
        {
            int len = string.IsNullOrEmpty(text) ? 1 : text.Length;
            if (len <= fitsChars) return maxSize;
            return Mathf.Max(minSize, Mathf.FloorToInt(maxSize * fitsChars / len));
        }
    }
}
