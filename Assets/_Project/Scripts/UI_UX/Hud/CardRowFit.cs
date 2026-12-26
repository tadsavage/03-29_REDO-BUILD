using UnityEngine;

namespace GameCore.Hud
{
    /// <summary>Where a department's card row goes above the dock, and how wide its cards are. Numbers only, tested.</summary>
    public static class CardRowFit
    {
        /// <summary>Space between two cards, and what the row's own frame takes (HudDock.uss: .hud-card, .hud-dock-tray).</summary>
        public const float Gap = 10f, Frame = 34f;
        public const float Wide = 150f, Normal = 126f, Smallest = 92f;

        public static float RowWidth(int cards, float card) => cards * (card + Gap) + Frame;

        public static void Fit(int cards, float dockLeft, float dockWidth, float minLeft, float maxRight, out float card, out float left)
        {
            float most = Mathf.Floor((maxRight - minLeft - Frame) / Mathf.Max(1, cards) - Gap);
            card = Mathf.Clamp(most, Smallest, cards > 6 ? Normal : Wide);
            float row = RowWidth(cards, card);
            left = Mathf.Max(minLeft, Mathf.Min(dockLeft + (dockWidth - row) * 0.5f, maxRight - row));
        }
    }
}
