using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Uncle Tug's warehouse (2026-12-27): the one-door building the campaign starts in. Only numbers here, no scene access. One square = 1.325 m.
/// The dock wall is at the bottom (low y), the yard below it. The door and the bricked-up one stand where the two doors of HAL's standard
/// warehouse stand, so the yard, the gate and the trucks' way in are proven. <see cref="TugWarehouse"/> builds it.
/// </summary>
public static class TugWarehousePlan
{
    public readonly struct Item
    {
        public readonly int Id, X, Y, Rot; public readonly string Rack;
        public Item(int id, int x, int y, int rot = 0, string rack = null) { Id = id; X = x; Y = y; Rot = rot; Rack = rack; }
    }

    // The outside walls, corners included.
    public const int Left = 54, Right = 70, Front = 61, Back = 91;
    /// <summary>Middle of the dock door, five squares wide, and of the bricked-up second one.</summary>
    public const int DoorX = 63, OldDoorX = 57, SideDoorX = 60;
    public const int RoomsY = 86, RoomsX = 59, BathX = 66;
    public const int RackFrom = 70, RackBays = 6, RackLevels = 3;
    public const int LaneFrom = 65, LaneLong = 5, Lanes = 5;

    public const int Foundation = 964, Wall = 82, Corner = 17, DockDoor = 63, ManDoor = 49, ShipLane = 35, GuardShack = 47, SideLot = 107,
                     Rack = 52, Steps = 1019, EmptyPallets = 64, Light = 201, ReachTruck = 61, DockStocker = 28, PalletJack = 50, Charger = 920, ParkingRow = 950, Dumpster = 29;

    public static RectInt Building => new(Left, Front, Right - Left + 1, Back - Front + 1);
    public static RectInt Office => new(Left, RoomsY, RoomsX - Left + 1, Back - RoomsY + 1);
    public static RectInt BreakRoom => new(RoomsX, RoomsY, BathX - RoomsX + 1, Back - RoomsY + 1);
    /// <summary>The dingy one: no warehouse without a toilet (Mr Savage, 2026-12-27).</summary>
    public static RectInt Bathroom => new(BathX, RoomsY, Right - BathX + 1, Back - RoomsY + 1);
    public static Vector2Int OfficeDoor => new(57, RoomsY);
    public static Vector2Int BreakDoor => new(62, RoomsY);
    public static Vector2Int BathDoor => new(68, RoomsY);

    public static IEnumerable<Item> Ground()
    {
        for (int y = Front; y <= Back; y++) for (int x = Left; x <= Right; x++) yield return new Item(Foundation, x, y);
    }

    public static IEnumerable<Item> Walls()
    {
        yield return new Item(DockDoor, DoorX, Front);
        yield return new Item(ManDoor, SideDoorX, Front);
        yield return new Item(Corner, Left, Front, 3); yield return new Item(Corner, Right, Front, 2);
        yield return new Item(Corner, Left, Back, 0); yield return new Item(Corner, Right, Back, 1);
        for (int x = Left + 1; x < Right; x++)
        {
            if (Mathf.Abs(x - DoorX) > 2 && x != SideDoorX) yield return new Item(Wall, x, Front);
            yield return new Item(Wall, x, Back);
        }
        for (int y = Front + 1; y < Back; y++) { yield return new Item(Wall, Left, y, 1); yield return new Item(Wall, Right, y, 1); }
    }

    public static IEnumerable<Item> LaneSquares()
    {
        for (int x = 0; x < Lanes; x++) for (int y = 0; y < LaneLong; y++) yield return new Item(ShipLane, DoorX - 2 + x, LaneFrom + y);
    }

    /// <summary>One row on each long wall. Jacks only drive an aisle from its first bay to its last, so the left row runs away from the door and
    /// the right one back to it: together one round trip. X, Y = the lowest square of the bay (two squares along the wall).</summary>
    public static IEnumerable<Item> Racks()
    {
        for (int level = 0; level < RackLevels; level++)
            for (int i = 0; i < RackBays; i++)
            {
                string l = level == 0 ? "0" : ((char)('A' + level - 1)).ToString();
                yield return new Item(Rack, Left + 1, RackFrom + i * 2, 1, $"RACK|1|{1 + i * 2}|{level}|{l}|1|0|0|1");
                yield return new Item(Rack, Right - 1, RackFrom + (RackBays - 1 - i) * 2, 1, $"RACK|2|{1 + i * 2}|{level}|{l}|-1|0|0|-1");
            }
    }

    /// <summary>Asphalt wherever trucks and cars drive: the road from the gate, the yard, the apron at the door, the employees' lot on the left.
    /// The trucks' part follows the wheel tracks of real deliveries and pickups (2026-12-27).</summary>
    public static readonly RectInt[] Asphalt = { new(42, 0, 12, 38), new(34, 38, 58, 13), new(34, 51, 39, 10) };
    /// <summary>Two rows of three bays; their lane is on the right. Six cars, a crew of five.</summary>
    public static readonly Vector2Int[] ParkingRows = { new(34, 44), new(34, 52) };
    public const int ParkingRowSize = 8;

    /// <summary>First down, everything else stands on it. Biggest pieces first.</summary>
    public static IEnumerable<Item> Paving()
    {
        var open = new HashSet<Vector2Int>();
        foreach (var r in Asphalt) foreach (var c in r.allPositionsWithin) open.Add(c);
        foreach (var p in ParkingRows)
        {
            foreach (var c in new RectInt(p.x, p.y, ParkingRowSize, ParkingRowSize).allPositionsWithin) open.Remove(c);
            yield return new Item(ParkingRow, p.x, p.y);
        }
        foreach (var (id, size) in new[] { (959, 8), (958, 4), (957, 2), (956, 1) })
            for (int y = 0; y < Front; y++)
                for (int x = 0; x < 100; x++)
                {
                    bool fits = true;
                    for (int i = 0; i < size * size && fits; i++) fits = open.Contains(new Vector2Int(x + i % size, y + i / size));
                    if (!fits) continue;
                    for (int i = 0; i < size * size; i++) open.Remove(new Vector2Int(x + i % size, y + i / size));
                    yield return new Item(id, x, y);
                }
    }

    public static IEnumerable<Item> Yard()
    {
        yield return new Item(GuardShack, 47, 23, 2);
        yield return new Item(SideLot, 80, 43, 3);
        yield return new Item(Steps, SideDoorX, Front - 1);
        yield return new Item(Dumpster, 52, 63, 1);
    }

    /// <summary>The old roof ladder, on the right-hand wall.</summary>
    public static Vector2Int LadderWall => new(Right, 78);

    /// <summary>Weeds along the walls. Real pieces: whoever wants a tidy yard can delete them.</summary>
    public static IEnumerable<Item> Weeds()
    {
        const string left = "g.rg.s.gsg..rgg.s.g.rgs.g..gr", right = "s.gg.r.rg.g.s....gg.rs.g.gg.s", back = "g.sg.r.g.r.gs.g.r", front = "g............gs";
        for (int i = 0; i < left.Length; i++) if (Weed(left[i], Left - 1, Front + 1 + i, i, out var w)) yield return w;
        for (int i = 0; i < right.Length; i++) if (Weed(right[i], Right + 1, Front + 1 + i, i, out var w)) yield return w;
        for (int i = 0; i < back.Length; i++) if (Weed(back[i], Left + i, Back + 1, i, out var w)) yield return w;
        for (int i = 0; i < front.Length; i++) if (Weed(front[i], Left + i, Front - 1, i, out var w)) yield return w;
    }

    private static bool Weed(char c, int x, int y, int i, out Item item)
    {
        int id = c switch { 'g' => 72, 'r' => 71, 's' => 73, _ => 0 };
        item = new Item(id, x, y, i % 4);
        return id != 0;
    }

    /// <summary>Things that stand about in the yard and are not for sale (<see cref="TugYard"/>): where, in squares, and how they are turned.</summary>
    public static readonly (string name, float x, float y, float turn)[] Junk =
    {
        ("Pallets", 56.9f, 59.7f, 8), ("PalletLeaning", 58.3f, 60.15f, 4), ("BarrelRusty", 55.2f, 59.9f, 20), ("BarrelBlue", 55.7f, 59.5f, 80), ("Tyre", 54.7f, 59.2f, 0),
        ("Bollard", 59.2f, 59.7f, 0), ("Bollard", 66.1f, 59.7f, 0), ("Bollard", 71f, 59.7f, 0), ("BarrelRusty", 71.4f, 65f, 140), ("Tyre", 52.6f, 66.3f, 30),
    };

    /// <summary>Where Furgy sleeps, and what they patrol. Squares, all outside the building.</summary>
    public static readonly Vector2 DogBed = new(47f, 27f);   // on the island behind the shack, between the two lanes
    public static readonly Vector2[] DogSpots =
    {
        new(57, 57.5f), new(52, 64), new(51.5f, 75), new(52, 88), new(62, 94), new(73, 90), new(73.5f, 76), new(73, 64), new(69, 57), new(76, 53), new(46, 57), new(44, 48), new(55, 42), new(51, 30), new(66, 40), new(38, 35),
    };

    public static IEnumerable<Item> Inside()
    {
        // One stack, on open floor between the racks: beside the chargers, or two side by side, the pallet jacks blocked each other.
        yield return new Item(EmptyPallets, 61, 76);
        // Wall lights: one over the yard, the others shine into the hall.
        yield return new Item(Light, OldDoorX, Front, 0);
        foreach (int y in new[] { 67, 76, 83 }) { yield return new Item(Light, Left, y, 3); yield return new Item(Light, Right, y, 1); }
    }

    /// <summary>Machines and chargers for a crew of five, against the wall of the old door.</summary>
    public static IEnumerable<Item> Machines()
    {
        yield return new Item(Charger, 56, 64, 3); yield return new Item(Charger, 56, 66, 3); yield return new Item(Charger, 56, 68, 3);
        yield return new Item(ReachTruck, 61, 82, 3); yield return new Item(DockStocker, 59, 62, 1);
        yield return new Item(PalletJack, 58, 72, 0); yield return new Item(PalletJack, 60, 72, 0);
    }
}
