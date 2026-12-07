using UnityEngine;

namespace GameCore.TitleMenu
{
    /// <summary>
    /// Fonts and words shared by the title screen and the loading screen. Lives at Resources/TitleMenuTheme (made by
    /// Tools > Title Menu > Build Title Menu Scene), so a player build can load it between scenes; referencing the fonts
    /// from here is what pulls them into the build.
    /// </summary>
    [CreateAssetMenu(menuName = "Warehouse/Title Menu Theme", fileName = "TitleMenuTheme")]
    public class TitleMenuTheme : ScriptableObject
    {
        public const string ResourcePath = "TitleMenuTheme";

        public Font black;       // Work Sans Black: headlines
        public Font extraBold;   // Work Sans ExtraBold: labels
        public Font bold;        // Work Sans Bold: values
        public Font medium;      // Work Sans Medium: body text

        [TextArea] public string[] tips =
        {
            "Full pallets go out on a reach truck. Loose cases need a selector and a jack.",
            "Book the dock before you release an order: a trailer that waits past its slot costs you a fine.",
            "Keep a pick face stocked for every item you sell, or selectors walk off short.",
            "A jack with a flat battery parks itself. Give it a charger before the rush.",
            "Staging lanes are first in, first out. Load the oldest pallets first.",
            "Reach trucks never drive with their forks up. Neither should you.",
            "Overtime starts after eight hours. Payroll notices before you do.",
            "Buying in bulk is cheaper, but only if you have racks to put it in.",
        };

        [TextArea] public string[] statusLines =
        {
            "Sweeping the dock",
            "Charging the pallet jacks",
            "Counting cases",
            "Unlocking the roll-up doors",
            "Printing pick labels",
            "Brewing the break-room coffee",
            "Waking up the night shift",
            "Checking the manifest twice",
        };

        private static TitleMenuTheme s_cached;
        public static TitleMenuTheme Load()
        {
            if (s_cached == null) s_cached = Resources.Load<TitleMenuTheme>(ResourcePath);
            return s_cached;
        }
    }
}
