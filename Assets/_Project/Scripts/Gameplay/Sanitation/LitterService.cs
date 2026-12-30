using System;
using System.Collections.Generic;
using GameCore.Economy;
using GameCore.Hud;
using GameCore.Services;
using UnityEngine;
using Random = UnityEngine.Random;

/// <summary>One piece of trash on the floor.</summary>
[Serializable]
public class Litter
{
    public int id, kind, seed;
    public float x, y, z;
    /// <summary>A piece off a forklift (<see cref="ForkliftDebris"/>); <see cref="seed"/> says which shape.</summary>
    public bool part;
    public TrashKind Kind => (TrashKind)kind;
    public Vector3 At => new(x, y, z);
}

/// <summary>What is in one can, dumpster or jack bin, found again by item and place.</summary>
[Serializable]
public class BinSnapshot { public int item, number; public float x, y, z; public TrashLoad load = new(); }

/// <summary>
/// Trash on the floor (2026-12-24): who drops it, where it lands, what it does to people, and the 05:00 pickup of the yard dumpsters.
/// Lives in <see cref="SanitationState"/>, saved and loaded by <see cref="MessService"/>. Numbers: <see cref="LitterRules"/>, drawing: <see cref="LitterView"/>.
/// </summary>
public class LitterService : MonoBehaviour
{
    private const int CatchUpMinutes = 60;
    private static SanitationState s_state = new();
    private static readonly Dictionary<string, (int day, float lost)> s_today = new();
    private static readonly HashSet<string> s_stepped = new();                    // person + piece
    private static LitterService s_instance;
    private long _minute = -1;
    private float _tick;

    /// <summary>Goes up with every change: the view rebuilds.</summary>
    public static int Version { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { s_state = new(); s_today.Clear(); s_stepped.Clear(); s_instance = null; Version = 0; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        if (s_instance != null) return;
        var go = new GameObject("LitterService");
        DontDestroyOnLoad(go);
        s_instance = go.AddComponent<LitterService>();
        go.AddComponent<LitterView>();
    }

    public static bool Active => EmployeeFeelings.Active;
    public static IReadOnlyList<Litter> All => s_state.litter;
    public static int Count => s_state.litter.Count;
    public static int CountOf(TrashKind k) { int n = 0; foreach (var l in s_state.litter) if (l.Kind == k) n++; return n; }

    // ── saving (called by MessService) ────────────────────────────────────────────────────────────────────

    public static void Capture(SanitationState into)
    {
        into.litter = s_state.litter;
        into.bins = new List<BinSnapshot>();
        foreach (var b in SceneRegistry<TrashBin>.Active())
        {
            if (b == null || !b.Placed) continue;
            var jack = b.GetComponentInParent<SanitationJack>();
            if (b.load.Total == 0 && jack == null) continue;
            var p = b.Root.transform.position;
            into.bins.Add(new BinSnapshot { item = b.Root.data.id, number = jack != null ? jack.Number : 0, x = p.x, y = p.y, z = p.z,
                load = new TrashLoad { plastic = b.load.plastic, wood = b.load.wood, garbage = b.load.garbage } });
        }
    }

    public static void Restore(SanitationState from)
    {
        s_state = from;
        s_state.litter ??= new List<Litter>();
        s_state.bins ??= new List<BinSnapshot>();
        s_state.litter.RemoveAll(l => l == null || l.kind < 0 || l.kind > 2);
        s_today.Clear(); s_stepped.Clear();
        if (s_instance != null) s_instance._minute = -1;
        Version++;
        PorterService.Clear();

        // The bins of the world before this load are still there until the end of the frame: only the ones placed now count.
        var placed = new HashSet<PlacedObject>(PlacedObjectRegistry.All);
        var free = new List<TrashBin>();
        foreach (var b in SceneRegistry<TrashBin>.Active()) if (b != null && b.Placed && placed.Contains(b.Root)) { b.load = new TrashLoad(); b.Show(); free.Add(b); }
        foreach (var s in s_state.bins)
        {
            TrashBin best = null; float least = float.MaxValue;
            foreach (var b in free)
            {
                if (b.Root.data.id != s.item) continue;
                float d = (b.Root.transform.position - new Vector3(s.x, s.y, s.z)).sqrMagnitude, range = b.IsJack ? 3f : 1.5f;
                if (d <= range * range && d < least) { least = d; best = b; }
            }
            if (best == null) continue;
            free.Remove(best);
            best.load = s.load ?? new TrashLoad(); best.Show();
            if (best.IsJack) best.GetComponentInParent<SanitationJack>().Number = s.number;
        }
    }

    // ── dropping and picking up ───────────────────────────────────────────────────────────────────────────

    /// <summary>A piece falls on the floor beside <paramref name="at"/>. Indoor floor only, never in a staging lane or under something solid.</summary>
    public static bool Drop(TrashKind kind, Vector3 at)
    {
        var grid = SceneLookup.Grid;
        if (!Active || grid == null || s_state.litter.Count >= LitterRules.MaxOnFloor) return false;
        for (int i = 0; i < 10; i++)
        {
            var off = Random.insideUnitCircle * (0.4f + i * 0.15f);
            var p = at + new Vector3(off.x, 0f, off.y);
            var cell = grid.WorldToCell(p);
            if (!FloorAt(grid, cell, at.y, out float y)) continue;
            s_state.litter.Add(new Litter { id = s_state.nextId++, kind = (int)kind, seed = Random.Range(1, 9999), x = p.x, y = y, z = p.z });
            Version++;
            return true;
        }
        return false;
    }

    /// <summary>A forklift piece came to rest. It may lie anywhere, staging lanes too.</summary>
    public static bool AddPart(Vector3 p, int seed)
    {
        if (!Active || s_state.litter.Count >= LitterRules.MaxOnFloor) return false;
        s_state.litter.Add(new Litter { id = s_state.nextId++, kind = (int)TrashKind.Garbage, seed = seed, part = true, x = p.x, y = p.y, z = p.z });
        Version++;
        return true;
    }

    private static bool FloorAt(PlacementGrid grid, Vector2Int cell, float near, out float y)
    {
        y = 0f;
        if (!grid.IsInsideGrid(cell) || LaneNamingService.TryGetSlot(cell, out _)) return false;
        var list = grid.GetObjectsInCell(cell);
        if (list == null) return false;
        bool floor = false;
        foreach (var o in list)
        {
            if (o.data == null) continue;
            if (o.data.isFloor && !o.data.yardGroundOnly) { floor = true; continue; }
            if (o.data.replacesWalls || GameCore.Actors.MachineClearance.IsSolidData(o.data)) return false;
        }
        y = MessService.Center(cell).y;
        return floor && Mathf.Abs(y - near) < 1.6f;   // a driver sits higher than the floor
    }

    /// <summary>Somebody wants to get rid of a piece: a can in reach, else the floor or their pocket. A can that is full gets it beside it.</summary>
    public static void Discard(EmployeeIdentity who, TrashKind kind)
    {
        if (!Active || who == null || who.Record == null) return;
        var at = who.transform.position;
        var can = TrashBin.NearestCan(at, LitterRules.CanRange);
        if (can != null) { can.Take(kind, 1); return; }
        can = TrashBin.NearestCan(at, LitterRules.CanRange, full: true);
        if (can != null) { Drop(kind, can.transform.position); return; }
        if (Random.value < LitterRules.FloorChance(who.Record.morale, TraitEffects.Litter(who.Record))) Drop(kind, at);
    }

    public static bool Exists(Litter l) => l != null && s_state.litter.Contains(l);
    public static bool PickUp(Litter l) { if (!s_state.litter.Remove(l)) return false; Version++; return true; }

    // ── time ──────────────────────────────────────────────────────────────────────────────────────────────

    private void Update()
    {
        _tick -= Time.deltaTime;
        if (_tick > 0f) return;
        _tick = 0.3f;
        if (GameWeek.Service() == null || ShiftDutyService.Loading || !Active) { _minute = -1; return; }
        long now = GameWeek.NowMinute;
        if (_minute < 0 || now < _minute) _minute = now;
        // A skipped night: nobody was here to drop anything, but the dumpsters are still emptied.
        for (long h = _minute / 60 + 1; h * 60 <= now; h++) if (h % 24 == LitterRules.PickupHour) { Pickup(); }
        bool newHour = now / 60 != _minute / 60;
        int minutes = (int)Math.Min(now - _minute, CatchUpMinutes);
        _minute = now;

        if (EmployeeRegistry.Instance == null) return;
        foreach (var e in EmployeeRegistry.Instance.All)
        {
            if (e == null || e.Record == null || e.SystemManaged || !HrService.OnTheClock(e) || !e.isActiveAndEnabled) continue;
            if (minutes > 0 && BreakService.IsFloorRole(e.Record.role) && !BreakService.IsOnBreak(e) && Random.value < LitterRules.DropsPerHour(e.Record.morale) / 60f * minutes)
                Discard(e, TrashKind.Garbage);
            if (newHour) Hour(e);
            if (e.AssignedSlot == null && s_state.litter.Count > 0) Trip(e);
        }
    }

    private static void Hour(EmployeeIdentity e)
    {
        int near = 0; var at = e.transform.position;
        foreach (var l in s_state.litter) if ((l.At - at).sqrMagnitude < LitterRules.NearRadius * LitterRules.NearRadius) near++;
        string id = e.Record.employeeGuid;
        if (string.IsNullOrEmpty(id)) return;
        float lost = s_today.TryGetValue(id, out var t) && t.day == GameWeek.Today ? t.lost : 0f, hit = LitterRules.HourHit(near, lost);
        if (hit <= 0f) return;
        s_today[id] = (GameWeek.Today, lost + hit);
        EmployeeFeelings.Add(e, Feeling.Safe, -hit * 0.5f);
        EmployeeFeelings.Add(e, Feeling.Appreciated, -hit * 0.5f);
    }

    private static void Trip(EmployeeIdentity e)
    {
        var at = e.transform.position;
        foreach (var l in s_state.litter)
        {
            float dx = l.x - at.x, dz = l.z - at.z;
            if (dx * dx + dz * dz > 0.16f || Mathf.Abs(l.y - at.y) > 0.6f || !s_stepped.Add(e.Record.employeeGuid + l.id)) continue;
            if (e.Record.role.Normalize() != EmployeeRole.Sanitation && Random.value < LitterRules.TripChance) AccidentService.Force(e, AccidentSeverity.Minor, "Twisted ankle", "Tripped over trash");
            return;
        }
    }

    private static void Pickup()
    {
        int cost = 0, income = 0, emptied = 0;
        foreach (var b in SceneRegistry<TrashBin>.Active())
        {
            if (b == null || !b.Only.HasValue || !b.Placed || b.load.Total < LitterRules.PickupMinimum) continue;
            var (c, i) = LitterRules.Pickup(b.Only.Value, b.load);
            cost += c; income += i; emptied++;
            b.load = new TrashLoad(); b.Show();
        }
        if (emptied == 0 || !ServiceLocator.TryGet(out MoneyService money) || money == null) return;
        if (cost > 0) money.Deduct(cost, FinanceCategory.Sanitation);
        if (income > 0) money.AddCapital(income, FinanceCategory.Recycling);
        SystemsLogWindow.Log($"{emptied} dumpster{(emptied == 1 ? "" : "s")} emptied. Garbage cost ${cost:N0}, recycling paid ${income:N0}.");
    }

    public static void KeepAlerts()
    {
        if (!Active) return;
        if (Count >= LitterRules.AlertAt)
            HudAlerts.Keep("litter", HudAlertLevel.Warning, "The floor is a mess", $"{Count} pieces of trash are lying around. Trash cans and a porter help.", s_state.litter[Count / 2].At);
        int porters = 0;
        if (EmployeeRegistry.Instance != null)
            foreach (var e in EmployeeRegistry.Instance.All) if (e != null && e.Record != null && !e.SystemManaged && e.Record.role == EmployeeRole.Sanitation) porters++;
        bool jack = false, dumpster = false, load = false; TrashBin full = null;
        foreach (var b in SceneRegistry<TrashBin>.Active())
        {
            if (b == null || !b.Placed) continue;
            if (b.IsJack) { jack = true; load |= b.Full; }
            if (b.Only.HasValue) { dumpster = true; if (b.Full) full = b; }
        }
        if (porters > 0 && !jack && Count >= 5)
            HudAlerts.Keep("no-sanitation-jack", HudAlertLevel.Warning, "Your porter needs a Sanitation Jack", "Without one they only mop. Build > Equipment, $1,900.", null);
        if (full != null)
            HudAlerts.Keep("dumpster-full", HudAlertLevel.Warning, "A dumpster is full", $"The {full.Only.Value.ToString().ToLowerInvariant()} dumpster takes nothing more until it is emptied at 5 AM.", full.transform.position);
        if (load && !dumpster)
            HudAlerts.Keep("no-dumpster", HudAlertLevel.Warning, "No dumpster outside", "The porter's bin is full and there is nowhere to empty it. Build > Sanitation.", null);
        if (PorterService.NoWayOut)
            HudAlerts.Keep("dumpster-no-way", HudAlertLevel.Warning, "Your porter can't reach the dumpster", "There is no way to it on foot. A man door or a gate may be missing.", null);
    }
}
