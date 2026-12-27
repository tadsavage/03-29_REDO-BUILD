using System.Collections.Generic;

namespace GameCore.Inventory
{
    /// <summary>
    /// Which door a delivery takes (Mr Savage, 2026-12-27). It used to be any free door at random, whatever the player had booked.
    /// Its own door comes first. If that one is busy, only a door nobody needs before the load is off; otherwise it waits, and after
    /// <see cref="PatienceMinutes"/> past its slot it takes whatever is free.
    /// </summary>
    public static class DoorPick
    {
        public const int PatienceMinutes = 60;
        /// <summary>No booking ahead on that door.</summary>
        public const int Open = int.MaxValue;

        /// <param name="booked">The door on the schedule, 0 = none.</param>
        /// <param name="free">The free doors with the minutes until somebody else's slot starts there (0 = running now).</param>
        /// <param name="need">Minutes this load needs a door for.</param>
        /// <param name="minutesPastSlot">Minutes since its own slot started, negative before it.</param>
        /// <returns>A door number, 0 = wait.</returns>
        public static int Choose(int booked, IReadOnlyList<(int door, int untilNext)> free, int need, int minutesPastSlot)
        {
            int best = 0, bestUntil = -1;
            foreach (var (door, untilNext) in free)
            {
                if (booked > 0 && door == booked) return door;
                if (untilNext > bestUntil) { best = door; bestUntil = untilNext; }
            }
            if (best == 0) return 0;
            return booked <= 0 || bestUntil >= need || minutesPastSlot >= PatienceMinutes ? best : 0;
        }
    }
}
