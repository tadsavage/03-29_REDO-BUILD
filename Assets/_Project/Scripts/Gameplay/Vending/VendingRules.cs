using System;
using System.Collections.Generic;

public enum VendingClass { Junk, Middle, Good }
public enum VendingShape { Bar, Bag, Can, Bottle, Cup, Box }

public sealed class VendingProduct
{
    public int Id, Cost, Price;
    public string Name;
    public VendingClass Class;
    public VendingShape Shape;
    public bool Drink;
    public string Color, Accent;   // hex, for the item on the shelf
    public int Profit => Price - Cost;
}

[Serializable] public class VendingSlot { public int product; public int count; }

/// <summary>One machine as saved. x, y = its grid cell, written when saving and only used to find it again after a load.</summary>
[Serializable]
public class VendingMachineState
{
    public int x, y;
    public VendingSlot[] slots = new VendingSlot[0];
    public bool auto;
    public int day, soldToday, profitToday, profitYesterday, profitTotal;
    // the open order: what each slot will hold and how many items of it were paid for
    public bool ordered;
    public int[] want = new int[0], qty = new int[0];
    public long due;
    public int paid;   // for the stock, without the visit

    public int Stock { get { int n = 0; foreach (var s in slots) n += s.count; return n; } }
}

/// <summary>What one person bought lately.</summary>
[Serializable]
public class VendingTaste
{
    public string guid;
    public int last = -1, repeats;   // the same thing how many times in a row before the last one
    public int day, bought, emptyDay;
    public float points;             // what vending did to their feelings today
}

[Serializable]
public class VendingState
{
    public List<VendingMachineState> machines = new();
    public List<VendingTaste> tastes = new();
}

/// <summary>Everything about the vending machines that is a number (2026-12-24, docs/superpowers/specs/2026-12-24-vending-machines-design.md).
/// Pure: tested and simulated by VendingRulesTests. The game side is <see cref="VendingService"/>.</summary>
public static class VendingRules
{
    public const int Slots = 6, PerSlot = 12, VisitFee = 40, MaxBuysPerDay = 3;
    public const int LowStock = Slots * PerSlot / 4;       // automatic reorder from here down
    public const float DailyCap = 4f, AppreciatedShare = 0.5f, EmptyHit = -2f, StuckChance = 0.05f;
    public const int MinDelivery = 60, MaxDelivery = 120;  // game minutes
    public const int MaxLine = 4, MaxWatchers = 6;

    private static VendingProduct P(int id, string name, VendingClass c, VendingShape s, int cost, int price, bool drink, string color, string accent) =>
        new VendingProduct { Id = id, Name = name, Class = c, Shape = s, Cost = cost, Price = price, Drink = drink, Color = color, Accent = accent };

    /// <summary>Id = place in the list and is saved: only add at the end.</summary>
    public static readonly VendingProduct[] Products =
    {
        P(0, "Choco Brick", VendingClass.Junk, VendingShape.Bar, 1, 6, false, "#6B3A1E", "#F2C230"),
        P(1, "Discount Cola", VendingClass.Junk, VendingShape.Can, 1, 6, true, "#C62828", "#F4F4F4"),
        P(2, "Salt & Regret Chips", VendingClass.Junk, VendingShape.Bag, 1, 6, false, "#F5B81C", "#C62828"),
        P(3, "Cheese Dust Puffs", VendingClass.Junk, VendingShape.Bag, 1, 6, false, "#F0701A", "#FFE36B"),
        P(4, "Honest Peanuts", VendingClass.Middle, VendingShape.Bag, 2, 6, false, "#2F6FB5", "#F1D9A7"),
        P(5, "Name Brand Soda", VendingClass.Middle, VendingShape.Can, 2, 6, true, "#1E9E57", "#F4F4F4"),
        P(6, "Granola Bar", VendingClass.Middle, VendingShape.Bar, 3, 6, false, "#5E8C3A", "#F3E3B3"),
        P(7, "Iced Tea", VendingClass.Middle, VendingShape.Bottle, 2, 5, true, "#C98A3B", "#F7E45C"),
        P(8, "Turkey Sandwich", VendingClass.Good, VendingShape.Box, 6, 7, false, "#E9C98B", "#6DB33F"),
        P(9, "Fresh Fruit Cup", VendingClass.Good, VendingShape.Cup, 5, 6, false, "#FF7A59", "#8BD450"),
        P(10, "Cold Brew Coffee", VendingClass.Good, VendingShape.Bottle, 5, 6, true, "#3B2417", "#D9B48A"),
        P(11, "Chicken Wrap", VendingClass.Good, VendingShape.Box, 7, 8, false, "#F0E0C0", "#E2572B"),
    };

    public static VendingProduct Find(int id) => id >= 0 && id < Products.Length ? Products[id] : null;

    /// <summary>Same person, same favourite, for ever.</summary>
    public static int Favourite(string guid)
    {
        uint h = 2166136261;
        foreach (char c in "snack" + guid) h = (h ^ c) * 16777619;
        h ^= h >> 15;
        return (int)(h % (uint)Products.Length);
    }

    /// <summary>What a buy does for somebody, before the daily cap. repeats = how often they already had this one in a row.</summary>
    public static float Enjoy(VendingProduct p, bool favourite, int repeats)
    {
        float v = p.Class == VendingClass.Junk ? -1f : p.Class == VendingClass.Middle ? 1f : 3f;
        return v + (favourite ? 2f : 0f) - Math.Min(3, Math.Max(0, repeats));
    }

    public static int RepeatsOf(VendingTaste t, int product) => t.last == product ? t.repeats + 1 : 0;

    /// <summary>The part of a change that still fits in today's -4..+4.</summary>
    public static float Capped(VendingTaste t, float change)
    {
        float to = Math.Max(-DailyCap, Math.Min(DailyCap, t.points + change));
        float part = to - t.points;
        t.points = to;
        return part;
    }

    public static void NewDay(VendingTaste t, int day) { if (t.day != day) { t.day = day; t.bought = 0; t.points = 0f; } }

    /// <summary>Which slot somebody goes for (roll 0..1); -1 = nothing left.</summary>
    public static int PickSlot(VendingMachineState m, VendingTaste t, int favourite, float roll)
    {
        float total = 0f;
        foreach (var s in m.slots) total += Weight(s, t, favourite);
        if (total <= 0f) return -1;
        float at = roll * total;
        int last = -1;
        for (int i = 0; i < m.slots.Length; i++)
        {
            float w = Weight(m.slots[i], t, favourite);
            if (w <= 0f) continue;
            last = i;
            if ((at -= w) < 0f) return i;
        }
        return last;
    }

    private static float Weight(VendingSlot s, VendingTaste t, int favourite)
    {
        var p = Find(s.product);
        return p == null || s.count <= 0 ? 0f : Math.Max(0.25f, 2f + Enjoy(p, p.Id == favourite, RepeatsOf(t, p.Id)));
    }

    /// <summary>How likely they get something on a break.</summary>
    public static float BuyChance(VendingMachineState m, VendingTaste t, int favourite)
    {
        if (t.bought >= MaxBuysPerDay) return 0f;
        float best = -4f;
        foreach (var s in m.slots)
            if (s.count > 0 && Find(s.product) is { } p) best = Math.Max(best, Enjoy(p, p.Id == favourite, RepeatsOf(t, p.Id)));
        return Math.Max(0.5f, Math.Min(0.85f, 0.65f + 0.05f * best));
    }

    public static void Bought(VendingTaste t, int product)
    {
        t.repeats = RepeatsOf(t, product);
        t.last = product;
        t.bought++;
    }

    // ── ordering ──

    /// <summary>How many items this slot needs to be full of that product.</summary>
    public static int Needed(VendingSlot s, int product) => s.product == product ? Math.Max(0, PerSlot - s.count) : PerSlot;

    public static int StockCost(VendingMachineState m, int[] want)
    {
        int sum = 0;
        for (int i = 0; i < m.slots.Length; i++) sum += Needed(m.slots[i], want[i]) * (Find(want[i])?.Cost ?? 0);
        return sum;
    }

    public static void PlaceOrder(VendingMachineState m, int[] want, long due)
    {
        m.paid = StockCost(m, want);
        m.want = (int[])want.Clone();
        m.qty = new int[want.Length];
        for (int i = 0; i < want.Length; i++) m.qty[i] = Needed(m.slots[i], want[i]);
        m.due = due;
        m.ordered = true;
    }

    /// <summary>The vendor fills one slot. What was in it goes out when it is something else.</summary>
    public static void Fill(VendingMachineState m, int i)
    {
        if (!m.ordered || i < 0 || i >= m.slots.Length || i >= m.want.Length) return;
        var s = m.slots[i];
        s.count = Math.Min(PerSlot, (s.product == m.want[i] ? s.count : 0) + m.qty[i]);
        s.product = m.want[i];
        m.qty[i] = 0;
    }

    public static void CloseOrder(VendingMachineState m) { m.ordered = false; m.want = new int[0]; m.qty = new int[0]; m.paid = 0; m.due = 0; }

    public static int[] Current(VendingMachineState m) => Array.ConvertAll(m.slots, s => s.product);

    // ── new and loaded machines ──

    /// <summary>Half full with a cheap mix.</summary>
    public static VendingMachineState Starter()
    {
        var m = new VendingMachineState { slots = new VendingSlot[Slots] };
        int[] mix = { 2, 4, 0, 6, 1, 5 };
        for (int i = 0; i < Slots; i++) m.slots[i] = new VendingSlot { product = mix[i], count = PerSlot / 2 };
        return m;
    }

    /// <summary>False = cannot be used. Otherwise put right where needed.</summary>
    public static bool Clean(VendingMachineState m)
    {
        if (m == null || m.slots == null || m.slots.Length != Slots) return false;
        foreach (var s in m.slots)
        {
            if (s == null) return false;
            if (Find(s.product) == null) { s.product = 0; s.count = 0; }
            s.count = Math.Max(0, Math.Min(PerSlot, s.count));
        }
        if (m.ordered && (m.want == null || m.qty == null || m.want.Length != Slots || m.qty.Length != Slots || Array.Exists(m.want, w => Find(w) == null))) CloseOrder(m);
        return true;
    }

    public static void NewDay(VendingMachineState m, int day)
    {
        if (m.day == day) return;
        m.profitYesterday = m.day == day - 1 ? m.profitToday : 0;
        m.day = day; m.soldToday = 0; m.profitToday = 0;
    }
}
