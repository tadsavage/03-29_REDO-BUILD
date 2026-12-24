using System;
using System.Collections.Generic;

/// <summary>
/// Where the trucks booked on a door go when a dumpster takes it (2026-12-24): another door at the same time, else the nearest open time
/// that same day (later before earlier). Only trucks due within <see cref="LookAheadHours"/> count; later ones are moved when they
/// get that close, if the dumpster is still there. Pure planning; <c>DockScheduleService.ClearDoor</c> carries it out.
/// </summary>
public static class DoorClearing
{
    public const int LookAheadHours = 12;

    public struct Booking { public string Id; public int Day, Block, Span, Door; }

    /// <param name="all">Every booking that holds a door.</param>
    /// <param name="doors">The doors trucks can use.</param>
    /// <returns>The bookings to change, with their new time and door. Null = <paramref name="stuck"/> has nowhere to go.</returns>
    public static List<Booking> Plan(IReadOnlyList<Booking> all, IReadOnlyList<int> doors, int door, int today, int nowBlock,
                                     int blocksPerDay, out Booking stuck)
    {
        stuck = default;
        var taken = new List<Booking>();
        var leaving = new List<Booking>();
        foreach (var b in all)
            if (b.Door != door) taken.Add(b);
            else if (b.Day >= today && b.Day * blocksPerDay + b.Block < today * blocksPerDay + nowBlock + LookAheadHours * blocksPerDay / 24) leaving.Add(b);
            else taken.Add(b);
        leaving.Sort((a, b) => a.Day != b.Day ? a.Day.CompareTo(b.Day) : a.Block.CompareTo(b.Block));

        var moves = new List<Booking>();
        foreach (var b in leaving)
        {
            bool placed = false;
            for (int off = 0; off < blocksPerDay && !placed; off++)
                for (int sign = 1; sign >= -1 && !placed; sign -= 2)
                {
                    if (off == 0 && sign < 0) continue;
                    int block = b.Block + off * sign;
                    // Its own time is always allowed; a new time has to be on this day and still to come.
                    if (off > 0 && (block < 0 || block + b.Span > blocksPerDay || (b.Day == today && block <= nowBlock))) continue;
                    foreach (int d in doors)
                    {
                        if (d == door || taken.Exists(t => t.Door == d && t.Day == b.Day && t.Block < block + b.Span && block < t.Block + Math.Max(1, t.Span))) continue;
                        var moved = b; moved.Door = d; moved.Block = block;
                        moves.Add(moved); taken.Add(moved); placed = true;
                        break;
                    }
                }
            if (!placed) { stuck = b; return null; }
        }
        return moves;
    }
}
