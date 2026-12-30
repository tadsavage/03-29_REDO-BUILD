using System;
using System.Collections.Generic;
using UnityEngine;

public enum FirePlace { BreakRoom, Office, Shop, Roof, Wires, Smoker, Machine }                 // append only: saved as int
public enum FireHelp { None, Called, Working, Done }                                    // the fire department; append only

/// <summary>One burning square. <see cref="left"/> = game minutes of fuel, <see cref="full"/> = what it started with.</summary>
[Serializable]
public class FireSquare
{
    public int x, y;
    public float left, full, age;
    /// <summary>What stood on it is ruined already.</summary>
    public bool gone;
    public Vector2Int Cell => new(x, y);
}

/// <summary>A thing that burnt. Its remains lie there until the square is clean; it can be bought back in one go.</summary>
[Serializable]
public class BurntThing
{
    public int id, x, y, rot, level, price;
    public string room = "";          // a room's own piece
    public bool extra, cleared;
    public Vector2Int Cell => new(x, y);
}

[Serializable] public class SpentExtinguisher { public int x, y, level, day; }

[Serializable]
public class FireState
{
    // the fire itself
    public bool burning, seen, chemical, paid;
    public int place, level, unit, help, mess = -1, startedOn;
    public string where = "", cause = "", calledBy = "";
    public long since, calledAt = -1, outAt;
    public List<FireSquare> squares = new();
    public List<Vector2Int> burnt = new();
    // what stays
    public int lastDay = -99, count;
    public List<BurntThing> things = new();
    public List<string> pallets = new();
    public List<SpentExtinguisher> spent = new();

    public FireHelp Help { get => (FireHelp)help; set => help = (int)value; }
    public FirePlace Place => (FirePlace)place;
    public bool OnRoof => Place == FirePlace.Roof;
}

/// <summary>
/// Every number and decision of the fires (Mr Savage, 2026-12-26). Pure, tested. Runtime: <see cref="FireService"/>.
/// Design: docs/superpowers/specs/2026-12-26-fires-design.md
/// </summary>
public static class FireRules
{
    // ── how rare ──────────────────────────────────────────────────────────────────────────────────────────
    public const int SafeDays = 5;                  // no fire on the first five days
    public const int DaysBetween = 3;               // after a fire, at least this many days of peace
    public const float PerCigarette = 0.0021f;      // an ordinary smoker, in the break room
    public const float PerUnitHour = 0.00010f, PerShopHour = 0.00020f, PerRatHour = 0.00004f;

    /// <summary>How likely this person is to flick a cigarette into the wrong bin; 1 = an ordinary worker.</summary>
    public static float Carelessness(float safety, float morale, float fatigue)
    {
        float f = safety >= 75f ? 0.4f : safety < 40f ? 2.2f : 1f;
        if (morale < 35f) f *= 1.4f;
        if (fatigue > 75f) f *= 1.2f;
        return f;
    }

    /// <summary>Overdue service makes a unit three times as likely to catch fire. HIDDEN: no text in the game may say so.</summary>
    public static float UnitHour(bool overdue, bool broken) => PerUnitHour * (overdue ? 3f : 1f) * (broken ? 2f : 1f);
    public static float ShopHour(int brokenWaiting) => PerShopHour * (1f + Mathf.Min(4, brokenWaiting));
    public static float RatHour(int rats) => PerRatHour * Mathf.Min(12, rats);
    public static bool MayStart(int day, int lastDay, bool burning) => !burning && day > SafeDays && day - lastDay > DaysBetween;

    // ── how it spreads (one step = one game minute) ───────────────────────────────────────────────────────
    /// <summary>Fuel of a room's floor: it burns like bare floor, but the fire runs over it more easily. In the open hall it would never stop.</summary>
    public const float RoomFloor = 0.5f;
    public const int MostBurning = 40, MostBurnt = 90;
    public const float ToFuel = 0.28f, ToRoomFloor = 0.09f, ToFloor = 0.05f, ChemicalTimes = 1.7f, CatchMinutes = 2f, FloorMinutes = 7f;

    /// <summary>One game minute. <paramref name="fuel"/> = minutes a square would burn; 0 = bare floor, <see cref="RoomFloor"/> = the floor of a room, below 0 = fire cannot go there.
    /// <paramref name="ruined"/> gets the squares whose contents are lost now, <paramref name="out_"/> the ones that burnt out.</summary>
    public static void Step(FireState s, Func<Vector2Int, float> fuel, Func<float> roll, List<Vector2Int> ruined, List<Vector2Int> out_)
    {
        var next = new List<Vector2Int>();
        for (int i = s.squares.Count - 1; i >= 0; i--)
        {
            var q = s.squares[i];
            q.age += 1f; q.left -= 1f;
            if (!q.gone && q.left <= q.full * 0.5f) { q.gone = true; ruined.Add(q.Cell); }
            if (q.age >= CatchMinutes)
                for (int k = 0; k < 4; k++)
                {
                    var c = q.Cell + Around(k);
                    if (Burning(s, c) || s.burnt.Contains(c) || next.Contains(c)) continue;
                    float f = fuel(c);
                    if (f < 0f) continue;
                    if (roll() < (f >= 1f ? ToFuel : f > 0f ? ToRoomFloor : ToFloor) * (s.chemical ? ChemicalTimes : 1f)) next.Add(c);
                }
            if (q.left > 0f) continue;
            s.squares.RemoveAt(i); s.burnt.Add(q.Cell); out_.Add(q.Cell);
        }
        foreach (var c in next) if (s.squares.Count < MostBurning && s.squares.Count + s.burnt.Count < MostBurnt) Light(s, c, fuel(c));
    }

    public static void Light(FireState s, Vector2Int c, float fuel)
    {
        if (Burning(s, c)) return;
        float f = Mathf.Max(FloorMinutes, fuel);
        s.squares.Add(new FireSquare { x = c.x, y = c.y, left = f, full = f });
    }

    /// <summary>Water or foam on a square. True = its contents are ruined (it had burnt for half of its time or more).</summary>
    public static bool PutOut(FireState s, Vector2Int c)
    {
        var q = s.squares.Find(o => o.Cell == c);
        if (q == null) return false;
        s.squares.Remove(q); s.burnt.Add(c);
        return q.gone;
    }

    public static bool Burning(FireState s, Vector2Int c) { foreach (var q in s.squares) if (q.x == c.x && q.y == c.y) return true; return false; }
    public static Vector2Int Around(int k) => k switch { 0 => Vector2Int.right, 1 => Vector2Int.up, 2 => Vector2Int.left, _ => Vector2Int.down };

    // ── the crew ──────────────────────────────────────────────────────────────────────────────────────────
    public const int Fighters = 3, SquaresPerExtinguisher = 4;
    public const float ExtinguisherReach = 32f, SpraySeconds = 2.4f, HurtChance = 0.03f;

    /// <summary>In a decent mood and not a careless one: helps. Everybody else gets out.</summary>
    public static bool Fights(float morale, float safety) => morale >= 45f && safety >= 40f;
    /// <summary>Would rather have it on video.</summary>
    public static bool Films(float morale, float safety) => morale < 30f || (morale < 45f && safety < 40f);
    /// <summary>Full again the next morning.</summary>
    public static bool IsSpent(SpentExtinguisher e, int today, int hour) => today == e.day || (today == e.day + 1 && hour < RefillHour);
    public const int RefillHour = 6;

    // ── 911 ───────────────────────────────────────────────────────────────────────────────────────────────
    public const int CallAfter = 5, SeenAfter = 1, NoRoadMinutes = 30;
    public const float CallGap = 6f;
    public const int Visit = 1200, ChemicalVisit = 10000, AmbulanceTrip = 500;

    public static bool Calls(FireState s, long now) => s.burning && s.seen && s.Help == FireHelp.None && (s.chemical || s.OnRoof || now - s.since >= CallAfter);
    public static int Fee(bool chemical) => chemical ? ChemicalVisit : Visit;
    /// <summary>Three or four times round.</summary>
    public static int CallRounds(float roll) => roll < 0.5f ? 3 : 4;

    // ── what burns ────────────────────────────────────────────────────────────────────────────────────────
    public const float FurnitureFuel = 14f, StockFuel = 20f, ChemicalFuel = 26f, UnitFuel = 40f;
    /// <summary>A forklift that blew up: burns long enough for somebody to get there with an extinguisher.</summary>
    public const float MachineFuel = 45f;

    /// <summary>Game minutes a placed thing burns; 0 = it does not. Walls, racks, doors and machines never do.</summary>
    public static float FuelOf(int id, string category)
    {
        if (id == RoomRules.GreaseId) return ChemicalFuel;
        if (category == "Inventory") return StockFuel;
        return BuyBack(id, 0) > 0 ? FurnitureFuel : 0f;
    }

    public static bool IsChemical(int id) => id == RoomRules.GreaseId;

    /// <summary>What a burnt thing costs to buy again: its own price, or a fair one for what came with a room. 0 = it does not burn.</summary>
    public static int BuyBack(int id, int cost) => id switch
    {
        RoomRules.ChairId => 600, RoomRules.DeskId => 1900, RoomRules.VisitorChairId => 400, RoomRules.CabinetId => 325, RoomRules.VendingId => 2500,
        RoomRules.CounterId => 1800, RoomRules.FridgeId => 900, RoomRules.TableId => 750, RoomRules.BoardId => 100, RoomRules.BinId => 60,
        RoomRules.PlantId => 150, RoomRules.CoolerId => 500, RoomRules.RugId => 300, RoomRules.StandId => 800,
        RoomRules.WorkbenchId => 1500, RoomRules.PartsShelfId => 800, RoomRules.GreaseId => 400, RoomRules.TireRackId => 900,
        // loose furniture, vending machines, bins and planters from the build menu
        98 or 99 => 500, 906 => 150, 907 => 325, 908 => 525, 910 => 3250, 80 or 81 => 2500, 909 => 250, 36 => 60, 67 => 65,
        _ => Mathf.Max(0, cost),
    };
}
