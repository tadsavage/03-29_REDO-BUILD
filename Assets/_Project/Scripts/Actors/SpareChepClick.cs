using UnityEngine;

namespace GameCore.Actors
{
    /// <summary>
    /// Sits on the spare empty pallet a selector's jack carries until the order needs its second pallet
    /// (OrderSelectionTaskDriver.ChepStack.cs). Clicking the spare opens the same order card as clicking
    /// the pallet being picked (Tad, 2026-11-28: "make it so you could click on either").
    /// </summary>
    public class SpareChepClick : MonoBehaviour
    {
        public OrderSelectionTaskDriver Driver;

        /// <summary>The order pallet this spare belongs with, or null once the trip has no live pallet.</summary>
        public OutboundPalletBuilder OrderPallet => Driver != null ? Driver.ClickTargetPallet : null;
    }
}
