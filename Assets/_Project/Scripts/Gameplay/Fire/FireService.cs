using System.Collections.Generic;
using System.Linq;
using GameCore.Actors;
using GameCore.Economy;
using GameCore.Hud;
using GameCore.Inventory;
using GameCore.Services;
using UnityEngine;

/// <summary>
/// Fires (Mr Savage, 2026-12-26). One at a time, rare: a cigarette in the wrong bin, a condenser, the shop's chemicals, a wire the rats chewed. It spreads
/// square by square over what burns, the crew fights it or runs (FireService.Crew.cs), 911 is called and the fire department comes (<see cref="FireVisit"/>).
/// What it ruins and what is left: FireService.Damage.cs. Numbers: <see cref="FireRules"/>. Off in HAL blocks. Saved, also in the middle of a fire.
/// </summary>
public partial class FireService : MonoBehaviour
{
    private static FireService s_instance;
    private static FireState s_state = new();
    private static long s_minute = -1;
    private static readonly List<Vector2Int> s_ruined = new(), s_out = new();
    private float _tick;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { s_instance = null; s_state = new(); s_minute = -1; s_hands.Clear(); s_pallets.Clear(); s_heaps.Clear(); s_assembly = null; s_was.Clear(); }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        if (s_instance != null) return;
        var go = new GameObject("FireService");
        DontDestroyOnLoad(go);
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += (_, __) => Restore(null);
        s_instance = go.AddComponent<FireService>();
    }

    public static bool Active => EmployeeFeelings.Active;
    public static FireState State => s_state;
    public static bool Burning => s_state.burning;
    public static bool IsBurnt(string palletId) => !string.IsNullOrEmpty(palletId) && s_state.pallets.Contains(palletId);

    public static FireState Capture() => s_state;

    public static void Restore(FireState saved)
    {
        SendCrewBack(); s_was.Clear();
        FireVisit.Cancel();
        FireFx.Clear();
        ClearHeaps();
        Intercom.Hush();
        s_state = saved ?? new FireState();
        s_state.squares ??= new(); s_state.burnt ??= new(); s_state.things ??= new(); s_state.pallets ??= new(); s_state.spent ??= new();
        if (s_state.burning && s_state.Help == FireHelp.Working) s_state.Help = FireHelp.Called;   // they come (back) in; the visit is paid only once
        s_minute = -1; s_assembly = null;
    }

    // ── starting ──────────────────────────────────────────────────────────────────────────────────────────

    /// <summary>Somebody smoked here: now and then that goes wrong. <paramref name="times"/> = how much worse than the break room this place is.</summary>
    public static void Cigarette(EmployeeIdentity e, float times = 1f)
    {
        if (e == null || e.Record == null || !Active || !FireRules.MayStart(GameWeek.Today, s_state.lastDay, s_state.burning)) return;
        var r = e.Record;
        if (Random.value < FireRules.PerCigarette * times * FireRules.Carelessness(r.safety, r.morale, r.fatigue)) FromCigarette(e);
    }

    /// <summary>The cigarette did it (also the test menu's way in).</summary>
    public static bool FromCigarette(EmployeeIdentity e)
    {
        int level = FloorView.IsUpstairs(e.transform.position) ? 1 : 0;
        var grid = SceneLookup.On(level);
        if (grid == null) return false;
        var at = grid.WorldToCell(e.transform.position);
        var room = RoomService.At(at, level);
        var place = room == null ? FirePlace.Smoker : (RoomType)room.type == RoomType.BreakRoom ? FirePlace.BreakRoom : FirePlace.Office;
        return Start(place, NearestFuel(grid, at, 5) ?? at, level, 0, e.Record.employeeName);
    }

    public static bool Start(FirePlace place, Vector2Int cell, int level, int unit = 0, string who = null)
    {
        if (s_state.burning || !Active) return false;
        long now = GameWeek.NowMinute;
        var s = s_state;
        s.burning = true; s.seen = s.chemical = s.paid = false;
        s.place = (int)place; s.level = level; s.unit = unit; s.Help = FireHelp.None; s.calledAt = -1; s.calledBy = "";
        s.since = now; s.startedOn = GameWeek.Today; s.mess = -1; s.count++;
        s.squares.Clear(); s.burnt.Clear();
        s.cause = FireLines.Cause(place, who);
        var room = place == FirePlace.Roof ? null : RoomService.At(cell, level);
        s.where = place == FirePlace.Roof ? "on the roof" : room != null ? "in the " + RoomRules.TitleOf((RoomType)room.type) : "on the floor";
        FindPallets();
        FireRules.Light(s, cell, place == FirePlace.Roof ? FireRules.UnitFuel : Mathf.Max(place == FirePlace.Machine ? FireRules.MachineFuel : 6f, Fuel(cell)));
        if (HasChemicals(cell)) s.chemical = true;
        s_assembly = null;
        return true;
    }

    private static Vector2Int? NearestFuel(PlacementGrid grid, Vector2Int from, int reach)
    {
        s_state.level = grid.Level;
        FindPallets();
        Vector2Int? best = null; float near = float.MaxValue;
        for (int x = -reach; x <= reach; x++)
            for (int y = -reach; y <= reach; y++)
            {
                var c = from + new Vector2Int(x, y); float d = x * x + y * y;
                if (d < near && RoomService.At(c, grid.Level) == RoomService.At(from, grid.Level) && Fuel(c) >= 1f) { near = d; best = c; }
            }
        return best;
    }

    /// <summary>Once a game hour: condensers, shops and rats.</summary>
    private static void HourRoll()
    {
        if (!FireRules.MayStart(GameWeek.Today, s_state.lastDay, s_state.burning)) return;
        foreach (var u in CoolingService.Units)
            if (Random.value < FireRules.UnitHour(u.Overdue, u.Stage == CoolingStage.Broken) && StartOnRoof(u)) return;
        foreach (var r in RoomService.All)
            if ((RoomType)r.type == RoomType.MaintenanceShop && Random.value < FireRules.ShopHour(MachineCondition.All.Count(m => m != null && m.isActiveAndEnabled && m.InTheWay)) && StartInShop(r)) return;
        if (PestService.Count > 0 && Random.value < FireRules.RatHour(PestService.Count)) StartInStock();
    }

    public static bool StartOnRoof(CoolingUnitRecord u) { var f = CoolingService.Footprint(u); return Start(FirePlace.Roof, new Vector2Int(f.x + 1, f.y + 1), 0, u.id); }

    public static bool StartInShop(RoomRecord shop)
    {
        var from = shop.pieces.Find(p => p.id == RoomRules.GreaseId) ?? shop.pieces.Find(p => p.id == RoomRules.WorkbenchId);
        return from != null && Start(FirePlace.Shop, from.Cell, shop.level);
    }

    /// <summary>Rats: a wire behind some stock.</summary>
    public static bool StartInStock()
    {
        s_state.level = 0;
        FindPallets();
        return s_pallets.Count > 0 && Start(FirePlace.Wires, s_pallets.Keys.ElementAt(Random.Range(0, s_pallets.Count)), 0);
    }

    /// <summary>A crashed forklift caught fire where it stands. False when another fire burns already (or in a HAL block).</summary>
    public static bool StartOnMachine(Vector3 at)
    {
        var grid = SceneLookup.Grid;
        return grid != null && grid.IsInsideGrid(grid.WorldToCell(at)) && Start(FirePlace.Machine, grid.WorldToCell(at), 0);
    }

    // ── what a square is made of ──────────────────────────────────────────────────────────────────────────

    /// <summary>Stock standing still on the burning floor, by square.</summary>
    private static readonly Dictionary<Vector2Int, List<GameObject>> s_pallets = new();

    private static void FindPallets()
    {
        s_pallets.Clear();
        var grid = SceneLookup.On(s_state.level);
        if (grid == null || s_state.level != 0 || !ServiceLocator.TryGet<InventoryService>(out var inv) || inv == null) return;
        foreach (var link in PalletMasterLink.All)
        {
            if (link == null || !link.gameObject.activeInHierarchy || s_state.pallets.Contains(link.PalletId)) continue;
            var r = inv.GetPallet(link.PalletId);
            // no item behind it = a stack of empties: those stay, the selectors need them
            if (r == null || r.Quantity <= 0 || string.IsNullOrEmpty(r.SkuId) || inv.GetSkuData(r.SkuId) == null || !PalletLifecycleResolver.IsAtRest(link.transform)) continue;
            var freight = link.GetComponent<OutboundPalletBuilder>();
            if (freight != null && !string.IsNullOrEmpty(freight.OrderId)) continue;                 // an order's freight: burnt, it would hold that order up for ever
            if (link.GetComponentInParent<TruckController>() != null) continue;
            var c = grid.WorldToCell(link.transform.position);
            if (!s_pallets.TryGetValue(c, out var list)) s_pallets[c] = list = new();
            list.Add(link.gameObject);
        }
    }

    /// <summary>Game minutes this square burns; 0 = bare floor, below 0 = a wall, a machine's way out of doors, or nothing at all.</summary>
    private static float Fuel(Vector2Int c)
    {
        var grid = SceneLookup.On(s_state.level);
        if (grid == null || !grid.IsInsideGrid(c)) return -1f;
        var list = grid.GetObjectsInCell(c);
        if (list == null) return -1f;
        float fuel = 0f; bool floor = s_state.level == 1;
        foreach (var o in list)
        {
            if (o.data == null || o.isBuffer || o.instance == null || !o.instance.activeSelf) continue;
            if (RoomRules.IsDoor(o.data.id) || o.data.id == RoomRules.ShopDoorSideId) return 0f;      // out through the doorway, slowly
            if (o.data.category == "Walls" || RoomRules.IsStructure(o.data.id)) return -1f;
            if (o.data.isFloor || (o.data.objName ?? "").StartsWith("Foundation")) floor = true;
            fuel = Mathf.Max(fuel, FireRules.FuelOf(o.data.id, o.data.category));
        }
        if (s_pallets.ContainsKey(c)) fuel = Mathf.Max(fuel, FireRules.StockFuel);
        return fuel > 0f ? fuel : !floor ? -1f : RoomService.At(c, s_state.level) != null ? FireRules.RoomFloor : 0f;
    }

    private static bool HasChemicals(Vector2Int c)
    {
        var list = SceneLookup.On(s_state.level)?.GetObjectsInCell(c);
        if (list != null) foreach (var o in list) if (o.data != null && FireRules.IsChemical(o.data.id)) return true;
        return false;
    }

    /// <summary>The middle of a square on the burning floor, or on the roof.</summary>
    public static Vector3 At(Vector2Int c)
    {
        if (!s_state.OnRoof) return MessService.Center(c, s_state.level);
        var p = SceneLookup.Grid.GetCellCenter(c);
        var v = CoolingService.ViewOf(s_state.unit);
        if (v != null) p.y = v.transform.position.y;
        return p;
    }

    public static Vector3 Middle()
    {
        var list = s_state.squares.Count > 0 ? s_state.squares.Select(q => q.Cell) : s_state.burnt;
        var sum = Vector3.zero; int n = 0;
        foreach (var c in list) { sum += At(c); n++; }
        return n > 0 ? sum / n : Vector3.zero;
    }

    public static Vector2Int? NearestSquare(Vector3 to)
    {
        Vector2Int? best = null; float near = float.MaxValue;
        foreach (var q in s_state.squares) { float d = (At(q.Cell) - to).sqrMagnitude; if (d < near) { near = d; best = q.Cell; } }
        return best;
    }

    // ── running ───────────────────────────────────────────────────────────────────────────────────────────

    private void Update()
    {
        _tick -= Time.deltaTime;
        if (_tick > 0f) return;
        _tick = 0.25f;
        if (SceneLookup.Grid == null || GameWeek.Service() == null || ShiftDutyService.Loading) return;
        FireFx.Show(s_state);
        ShowHeaps();
        if (!Active) return;
        long now = GameWeek.NowMinute;
        if (s_minute < 0 || now < s_minute || now - s_minute > 24 * 60) { s_minute = now; return; }
        while (s_minute < now)
        {
            s_minute++;
            if (s_state.burning) Minute(s_minute);
            else if (s_minute % 60 == 0) HourRoll();
        }
        if (s_state.burning) Crew(now); else { if (s_hands.Count > 0) SendCrewBack(); if (s_was.Count > 0) GoBack(); }
    }

    private static void Minute(long now)
    {
        var s = s_state;
        if (!s.seen && now - s.since >= FireRules.SeenAfter) RaiseAlarm();
        FindPallets();
        s_ruined.Clear(); s_out.Clear();
        FireRules.Step(s, s.OnRoof ? OnUnit : Fuel, () => Random.value, s_ruined, s_out);
        foreach (var c in s_ruined) Ruin(c, false);
        foreach (var c in s_out) { Ruin(c, true); Soot(c); }
        if (!s.chemical && !s.OnRoof) foreach (var q in s.squares) if (HasChemicals(q.Cell)) { s.chemical = true; SystemsLogWindow.LogWarning("The fire reached the chemicals."); break; }
        if (FireRules.Calls(s, now)) Call(now);
        if (s.squares.Count == 0) Over();
    }

    /// <summary>On the roof only the unit itself burns.</summary>
    private static float OnUnit(Vector2Int c)
    {
        var u = CoolingService.Get(s_state.unit);
        return u != null && CoolingService.Footprint(u).Contains(c) ? FireRules.UnitFuel * 0.7f : -1f;
    }

    private static void RaiseAlarm()
    {
        s_state.seen = true;
        SystemsLogWindow.LogWarning($"FIRE {s_state.where}! {s_state.cause}");
        if (Time.timeScale > 1f) { var bar = FindAnyObjectByType<TopBarUI>(); if (bar != null) bar.SlowToNormal(); }   // at 10x it would be over before anybody saw it
    }

    private static void Call(long now)
    {
        s_state.Help = FireHelp.Called; s_state.calledAt = now;
        Intercom.Alternate(Intercom.FireOne, Intercom.FireTwo, FireRules.CallGap, FireRules.CallRounds(Random.value));
        SystemsLogWindow.LogWarning(s_state.chemical ? "Chemicals are burning. 911 has been called." : "911 has been called. The fire department is on its way.");
        FireVisit.Begin();
    }

    /// <summary>Foam or water on a square.</summary>
    public static void PutOut(Vector2Int c)
    {
        if (!FireRules.Burning(s_state, c)) return;
        FireRules.PutOut(s_state, c);
        FireFx.Steam(At(c));
        Soot(c);
        if (s_state.burning && s_state.squares.Count == 0) Over();
    }

    /// <summary>Everything at once (the fire department could not get in, or gave up).</summary>
    public static void PutOutAll() { foreach (var q in s_state.squares.ToArray()) PutOut(q.Cell); }

    private static void Over()
    {
        var s = s_state;
        if (!s.burning) return;
        s.burning = false; s.lastDay = GameWeek.Today; s.outAt = GameWeek.NowMinute;
        Intercom.StopAlternating();
        if (s.OnRoof) BreakUnit();
        int minutes = (int)Mathf.Max(1, GameWeek.NowMinute - s.since), burnt = s.things.Count(t => !t.cleared);
        string by = s.calledBy == "" ? "" : $" {s.calledBy} put it out.";
        SystemsLogWindow.Log($"The fire {s.where} is out after {minutes} minutes.{by} {s.burnt.Count} square{(s.burnt.Count == 1 ? "" : "s")} burnt{(burnt > 0 ? $", {burnt} thing{(burnt == 1 ? "" : "s")} ruined" : "")}.");
        HudAlerts.Raise("fire-out", HudAlertLevel.Warning, "The fire is out", $"{s.cause}{by}", Middle(), 40f);
        if (EmployeeRegistry.Instance != null)
            foreach (var e in EmployeeRegistry.Instance.All)
                if (e != null && e.Record != null && !e.SystemManaged && !ShiftDutyService.IsHome(e)) EmployeeFeelings.Add(e, Feeling.Safe, -5f);
        if (!s.OnRoof) FindAnyObjectByType<PlacementStateMachine>()?.History?.Clear();   // an undo must not give money back for what has burnt
        Heroes(minutes);
        s_minute = GameWeek.NowMinute;
    }

    // ── alerts (called by HudAlertsRuntime every second) ──────────────────────────────────────────────────

    public static void KeepAlerts()
    {
        if (!Active) return;
        var s = s_state;
        if (s.burning && s.seen)
        {
            string help = s.Help == FireHelp.None ? s_hands.Any(h => h.fights) ? "The crew is fighting it." : "Nobody is fighting it." : s.Help == FireHelp.Called ? "The fire department is on its way." : "The fire department is here.";
            HudAlerts.Keep("fire", HudAlertLevel.Danger, $"FIRE {s.where}", $"{s.squares.Count} square{(s.squares.Count == 1 ? "" : "s")} burning. {help}", Middle());
        }
        if (!s.burning && Lost().Count > 0)
        {
            var lost = Lost();
            HudAlerts.Keep("fire-loss", HudAlertLevel.Warning, $"{lost.Count} thing{(lost.Count == 1 ? "" : "s")} burnt", $"New ones cost ${lost.Sum(t => t.price):N0}.", null, FireUI.Open, "Click to replace them");
        }
    }
}
