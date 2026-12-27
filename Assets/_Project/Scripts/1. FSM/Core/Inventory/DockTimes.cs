using UnityEngine;

namespace GameCore.Inventory
{
    /// <summary>
    /// How long a truck gets at a door (Mr Savage, 2026-12-27). Two different numbers on purpose:
    /// the SLOT is the room it takes on the calendar, the ALLOWANCE is how long the player has before it counts as late.
    /// The slot was cut to what loading really takes (about 5 game minutes a pallet since the clock was slowed on 2026-11-10);
    /// the allowance kept the old generous 19 minutes a pallet, so nobody is fined sooner than before.
    /// </summary>
    public static class DockTimes
    {
        /// <summary>Minutes in every slot for one truck to leave and the next to back in.</summary>
        public const int SwapMinutes = 30;
        /// <summary>Slot minutes for each pallet, loading or unloading.</summary>
        public const int SlotMinutesPerPallet = 7;
        /// <summary>Minutes a pallet before a truck counts as late.</summary>
        public const int AllowedMinutesPerPallet = 19;

        /// <summary>Game minutes before its slot that a driver, delivery or pickup, shows up at the gate. From the gate to the door takes about 22,
        /// so the trailer stands at the door when the slot starts. (90 and 120 were from before the clock was slowed on 2026-11-10.)</summary>
        public const int ArrivalLeadMinutes = 45;
        public const int GateToDoorMinutes = 25;

        /// <summary>Calendar steps for a load: the swap plus its pallets, rounded up to a whole step. 7 pallets = 1.5 h, 12 = 2 h, 22 = 3.5 h.</summary>
        public static int SlotBlocks(int pallets, int blockMinutes)
            => pallets <= 0 ? 1 : Mathf.CeilToInt((SwapMinutes + pallets * SlotMinutesPerPallet) / (float)blockMinutes);

        /// <summary>Minutes from the slot's start until the load is late: never less than the slot itself, never less than the old slot was.</summary>
        public static int AllowedMinutes(int slotMinutes, int pallets, int blockMinutes)
            => Mathf.Max(slotMinutes, Mathf.CeilToInt(Mathf.Max(0, pallets) * AllowedMinutesPerPallet / (float)blockMinutes) * blockMinutes);
    }
}
