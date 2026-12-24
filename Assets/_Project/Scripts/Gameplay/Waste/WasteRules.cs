using System;

public enum DumpsterStage { None, Coming, Here, Going }   // append only: saved as int

/// <summary>The dumpster as saved: where it stands, what is in it, and what has been thrown out since the company started.</summary>
[Serializable]
public class WasteState
{
    public int door, stage, fill, seed = 1;
    public int palletsDumped, goodsLost;

    public DumpsterStage Stage { get => (DumpsterStage)stage; set => stage = (int)value; }
}

/// <summary>Numbers and yes / no rules of the dumpster (2026-12-23). Pure, tested. Runtime: <see cref="WasteService"/>.</summary>
public static class WasteRules
{
    /// <summary>One price for bringing it, taking it away and tipping it.</summary>
    public const int Price = 5000;
    public const int Capacity = 10;
    /// <summary>Game minutes between the phone call and the truck setting off.</summary>
    public const float CallMinutes = 15f;

    /// <summary>May one more truck set off with a pallet? <paramref name="onTheWay"/> = pallets already being brought.</summary>
    public static bool RoomFor(WasteState s, int onTheWay) => s != null && s.Stage == DumpsterStage.Here && s.fill + onTheWay < Capacity;

    /// <summary>A pallet that is already at the door goes in as long as the dumpster stands there and is not full, also once it is due to leave.</summary>
    public static bool TakesPallet(WasteState s) => s != null && (s.Stage == DumpsterStage.Here || s.Stage == DumpsterStage.Going) && s.fill < Capacity;

    /// <summary>A truck under way when the game was saved starts its trip over: nothing else of it is saved.</summary>
    public static WasteState Clean(WasteState s)
    {
        if (s == null) return new WasteState();
        if (s.stage < 0 || s.stage > (int)DumpsterStage.Going || (s.Stage != DumpsterStage.None && s.door <= 0)) { s.stage = 0; s.door = 0; }
        if (s.Stage == DumpsterStage.None || s.Stage == DumpsterStage.Coming) s.fill = 0;
        s.fill = Math.Max(0, Math.Min(Capacity, s.fill));
        return s;
    }

    /// <summary>Far end first, left and right: the row (0 = at the wall) and column of the n-th pallet.</summary>
    public static (int row, int column) Spot(int n) => (Capacity / 2 - 1 - n / 2, n % 2);
}
