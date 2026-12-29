using System.Collections.Generic;
using GameCore.Building.Roof;
using GameCore.Economy;
using GameCore.Hud;
using GameCore.Inventory;
using GameCore.Services;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>A closed room with its climate. Rooms follow from the walls and are made again whenever those change.</summary>
public class CoolingRoom
{
    public int number, squares, running;                 // running = units that are switched on and not broken
    public float strength;                               // what those are worth
    public Vector2Int anchor;
    public float temp, setpoint, effort;
    public readonly List<CoolingUnitRecord> units = new();
    /// <summary>What its units draw now, all together.</summary>
    public float Kw => effort * running * CoolingRules.FullKw;
}

/// <summary>
/// Ammonia cooling (2026-12-24): the units on the roof, the rooms under them, the power bill, maintenance, and stock kept in the cold.
/// Everything is counted in game minutes, each one once. Numbers and decisions: <see cref="CoolingRules"/>. Off in HAL blocks.
/// </summary>
public class CoolingService : MonoBehaviour
{
    const float RoofGraceSeconds = 6f;

    static CoolingService s_instance;
    static CoolingState s_state = new();
    static readonly List<CoolingRoom> s_rooms = new();
    static readonly Dictionary<int, CoolingUnit> s_views = new();
    static readonly Dictionary<string, float> s_cold = new();
    static int[,] s_map;
    static int s_roofVersion = -1;
    static long s_minute = -1;
    static bool s_fromSave;                              // rooms are still to be matched with the saved ones

    readonly Dictionary<int, float> _noRoofSince = new();
    PlacementStateMachine _tools;
    float _nextCheck;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { s_instance = null; s_views.Clear(); RoofLadders.Clear(); Clear(); }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (s_instance != null) return;
        var go = new GameObject("CoolingService");
        DontDestroyOnLoad(go);
        s_instance = go.AddComponent<CoolingService>();
        SceneManager.sceneLoaded += s_instance.SceneLoaded;
    }

    void OnDestroy() { SceneManager.sceneLoaded -= SceneLoaded; if (s_instance == this) s_instance = null; }
    void SceneLoaded(Scene s, LoadSceneMode m) => Clear();

    /// <summary>Everything gone: a new scene, or a save about to load.</summary>
    public static void Clear()
    {
        CoolingTechs.Clear(); RoofLadders.Clear();
        foreach (var v in s_views.Values) if (v != null) Destroy(v.gameObject);
        s_views.Clear(); s_rooms.Clear(); s_cold.Clear();
        s_state = new CoolingState();
        s_map = null; s_roofVersion = -1; s_minute = -1; s_fromSave = false;
        if (s_instance != null) s_instance._noRoofSince.Clear();
    }

    public static bool Active => AccidentService.Active;

    public static IReadOnlyList<CoolingUnitRecord> Units => s_state.units;
    public static CoolingState State => s_state;
    public static IReadOnlyList<CoolingRoom> Rooms => s_rooms;
    /// <summary>Goes up whenever the rooms were made again.</summary>
    public static int RoomsVersion { get; private set; }
    public static IEnumerable<CoolingUnit> Views => s_views.Values;
    public static bool HasRooms => s_rooms.Count > 0;
    public static float KwhToday => s_state.kwhToday;
    public static float CostToday => s_state.costToday;

    public static CoolingUnitRecord Get(int id) => s_state.units.Find(u => u.id == id);
    public static CoolingUnit ViewOf(int id) => s_views.TryGetValue(id, out var v) ? v : null;
    public static int NumberOf(CoolingUnitRecord u) => s_state.units.IndexOf(u) + 1;

    /// <summary>The rooms the player cools (or cooled until just now), in a fixed order.</summary>
    public static List<CoolingRoom> CooledRooms() => s_rooms.FindAll(r => r.units.Count > 0 || r.temp < CoolingRules.Outside - 1f);

    public static CoolingRoom RoomAt(Vector2Int c) =>
        s_map != null && c.x >= 0 && c.y >= 0 && c.x < s_map.GetLength(0) && c.y < s_map.GetLength(1) && s_map[c.x, c.y] >= 0 ? s_rooms[s_map[c.x, c.y]] : null;

    public static CoolingRoom RoomAt(Vector3 world) => SceneLookup.Grid is { } grid ? RoomAt(grid.WorldToCell(world)) : null;

    /// <summary>Does stock standing here keep longer?</summary>
    /// <summary>The temperature at a spot: its room's, else the weather's.</summary>
    public static float TempAt(Vector3 world) => RoomAt(world) is { } r ? r.temp : CoolingRules.Outside;

    public static bool IsCold(Vector3 world) => Active && RoomAt(world) is { } r && CoolingRules.Coldness(r.temp) > 0.05f;

    // ── where a unit may stand ───────────────────────────────────────────────────────────────────────────

    public static RectInt Footprint(int x, int y, int turns) =>
        (turns & 1) == 0 ? new RectInt(x, y, CoolingRules.Length, CoolingRules.Depth) : new RectInt(x, y, CoolingRules.Depth, CoolingRules.Length);

    public static RectInt Footprint(CoolingUnitRecord u) => Footprint(u.x, u.y, u.turns);

    /// <summary>Why a unit cannot stand here, or null when it can.</summary>
    public static string Problem(RectInt rect, int ignoreId = 0)
    {
        var roof = RoofService.Instance;
        if (roof == null) return "It goes on the roof";
        bool wall = false; int roofed = 0;
        foreach (var c in rect.allPositionsWithin) { if (roof.HasRoofAt(c)) roofed++; else if (roof.HasWallAt(c)) wall = true; }
        if (roofed < rect.width * rect.height) return roofed > 0 && wall ? "Not on top of a wall" : "It goes on the roof";
        CoolingRoom room = null;
        foreach (var c in rect.allPositionsWithin)
        {
            var r = RoomAt(c);
            if (r == null) return "Close the last wall first";
            room ??= r;
            if (r != room) return "Not over two rooms";
        }
        foreach (var u in s_state.units) if (u.id != ignoreId && Footprint(u).Overlaps(rect)) return "Another unit is in the way";
        if (GameCore.Building.Roof.Skylights.Overlaps(rect)) return "A skylight is in the way";
        return null;
    }

    // ── units come and go (called by the commands) ───────────────────────────────────────────────────────

    public static CoolingUnitRecord NewRecord(RectInt rect, int turns) => new() { id = s_state.nextId++, x = rect.x, y = rect.y, turns = turns & 3 };

    public static void Add(CoolingUnitRecord u)
    {
        s_state.units.Add(u);
        s_state.units.Sort((a, b) => a.id.CompareTo(b.id));
        MakeView(u);
        Sort();
    }

    public static void Remove(CoolingUnitRecord u)
    {
        s_state.units.Remove(u);
        if (s_views.TryGetValue(u.id, out var v)) { if (v != null) Destroy(v.gameObject); s_views.Remove(u.id); }
        Sort();
    }

    public static void Moved(CoolingUnitRecord u) { ViewOf(u.id)?.Seat(); Sort(); }

    static void MakeView(CoolingUnitRecord u) { var v = CoolingUnit.Create(u); if (v != null) s_views[u.id] = v; }

    public static int SellValue(CoolingUnitRecord u, MoneyService money) => CoolingRules.SellValue(u, money.CalculateRefund(CoolingRules.Price));

    /// <summary>Which unit cools which room.</summary>
    static void Sort()
    {
        foreach (var r in s_rooms) r.units.Clear();
        foreach (var u in s_state.units) RoomOf(u)?.units.Add(u);
    }

    /// <summary>The room under most of the unit.</summary>
    public static CoolingRoom RoomOf(CoolingUnitRecord u)
    {
        CoolingRoom best = null; int most = 0;
        var count = new Dictionary<CoolingRoom, int>();
        foreach (var c in Footprint(u).allPositionsWithin)
        {
            var r = RoomAt(c); if (r == null) continue;
            count.TryGetValue(r, out int n); count[r] = ++n;
            if (n > most) { most = n; best = r; }
        }
        return best;
    }

    // ── what the player can do ───────────────────────────────────────────────────────────────────────────

    /// <summary>What the button in the widget would do now: the job, its price, and whether one of our own does it. Price 0 = nothing to press.</summary>
    public static (CoolingStage job, int price, bool own) Offer(CoolingUnitRecord u)
    {
        var (job, price, _) = CoolingRules.Job(u);
        int parts = CoolingRules.OwnParts(u);
        bool own = parts > 0 && CoolingTechs.OwnOnShift;
        if (price <= 0 || (u.order != 0 && (u.outside || own))) return (job, 0, own);   // somebody is on it
        return (job, own ? parts : price, own);
    }

    /// <summary>Sends for a tech: maintenance, a repair or a new unit, whichever this unit needs. The company is paid now, parts for our own tech
    /// when the work starts. The unit goes on running until somebody works on it. False when there is not enough money.</summary>
    public static bool StartJob(CoolingUnitRecord u)
    {
        var (job, price, own) = Offer(u);
        if (price <= 0 || !ServiceLocator.TryGet<MoneyService>(out var money) || money == null) return false;
        if (!money.CanAfford(price)) { UIToast.Show($"This costs ${price:N0}, and there is not enough money"); return false; }
        string what = job == CoolingStage.Servicing ? "maintenance" : job == CoolingStage.Repairing ? "a repair" : "a replacement";
        u.order = (int)job; u.outside = !own;
        if (own) { SystemsLogWindow.Log($"Cooling unit {NumberOf(u)}: your refrigeration tech will do {what}."); return true; }
        u.due = GameWeek.NowMinute + Random.Range(CoolingRules.VisitMin, CoolingRules.VisitMax);
        Pay(money, price);
        SystemsLogWindow.Log($"Cooling unit {NumberOf(u)}: a service tech is coming for {what}, ${price:N0}. He gets here around {GameWeek.Clock((int)(u.due % 1440))}.");
        return true;
    }

    public static void Pay(MoneyService money, int price)
    {
        money.RemoveCapital(price, FinanceCategory.Maintenance, "Cooling units");
        money.RecordSpentTodayByObjectCategory(FinanceCategory.Maintenance, price);
    }

    /// <summary>The switch in the widget: every unit of the room.</summary>
    public static void Switch(CoolingRoom room, bool on)
    {
        if (room == null) return;
        foreach (var u in room.units) u.off = !on;
        Count(room);
    }
    public static bool IsOn(CoolingRoom room) { foreach (var u in room.units) if (!u.off) return true; return false; }

    static void Count(CoolingRoom r)
    {
        r.running = 0; r.strength = 0f;
        foreach (var u in r.units) if (u.On) { r.running++; r.strength += CoolingRules.Strength(u); }
        r.effort = CoolingRules.Effort(r.temp, r.setpoint, r.squares, r.strength);
    }

    public static void ChangeSetpoint(CoolingRoom room, float by) { if (room != null) room.setpoint = CoolingRules.ClampSet(room.setpoint + by); }

    // ── running ──────────────────────────────────────────────────────────────────────────────────────────

    void Update()
    {
        var roof = RoofService.Instance;
        if (roof == null || roof.Grid == null || !roof.Built) return;
        if (roof.Version != s_roofVersion) FindRooms(roof);
        if (Time.unscaledTime >= _nextCheck) { _nextCheck = Time.unscaledTime + 0.5f; CheckRoofs(roof); }

        if (!ServiceLocator.TryGet<SimulationTimeService>(out var clock) || clock == null) return;
        long now = clock.TotalMinutesElapsed;
        if (!Active || s_minute < 0 || now < s_minute || now - s_minute > 3 * 1440) { s_minute = now; return; }
        while (s_minute < now) Minute(++s_minute);
    }

    static void Minute(long minute)
    {
        int day = (int)(minute / 1440);
        if (day != s_state.day) { s_state.day = day; s_state.kwhToday = s_state.costToday = 0f; }

        foreach (var r in s_rooms)
        {
            Count(r);
            r.temp = CoolingRules.Step(r.temp, r.setpoint, r.squares, r.strength, 1f);
            float kwh = r.Kw / 60f;
            s_state.kwhToday += kwh;
            s_state.costToday += kwh * CoolingRules.PricePerKwh;
            s_state.owed += kwh * CoolingRules.PricePerKwh;
        }
        foreach (var u in s_state.units)
        {
            bool runs = u.On && RoomOfUnit(u) is { effort: > 0f };
            var happened = CoolingRules.StepUnit(u, runs, 1f, () => Random.value, CoolingTechs.IsAt(u));
            if (happened != CoolingEvent.None) Tell(u, happened);
        }
        if (minute % 60 == 0) { Bill(); KeepCold(); }
        if (minute % ColdChain.CheckMinutes == 0) SpoilageService.CheckColdChain(ColdChain.CheckMinutes / 60f);
    }

    static CoolingRoom RoomOfUnit(CoolingUnitRecord u) { foreach (var r in s_rooms) if (r.units.Contains(u)) return r; return null; }

    /// <summary>Is this unit's fan turning?</summary>
    public static bool Runs(CoolingUnitRecord u) => Active && u.On && RoomOfUnit(u) is { effort: > 0f };

    /// <summary>0 = still, 1 = flat out. A unit that is on but has nothing to do for now idles.</summary>
    public static float FanSpeed(CoolingUnitRecord u) => !Active || !u.On || RoomOfUnit(u) is not { } r ? 0f : r.effort <= 0f ? 0.3f : Mathf.Lerp(0.55f, 1f, r.effort);

    static void Tell(CoolingUnitRecord u, CoolingEvent e)
    {
        string name = $"Cooling unit {NumberOf(u)}";
        if (e == CoolingEvent.BrokeDown)
            SystemsLogWindow.LogWarning(u.finished ? $"{name} broke down and is beyond repair. The room is warming up." : $"{name} broke down. The room is warming up.");
        else
        {
            string line = e == CoolingEvent.Serviced ? $"{name}: maintenance done, it runs again." : e == CoolingEvent.Repaired ? $"{name} has been fixed" : $"{name} was replaced and runs again.";
            SystemsLogWindow.Log(line);
            if (e != CoolingEvent.Serviced) HudAlerts.Raise("cooling-fixed-" + u.id, HudAlertLevel.Good, e == CoolingEvent.Repaired ? line : $"{name} has been replaced", "It is running again.", ViewOf(u.id)?.transform.position, 30f);
        }
    }

    static void Bill()
    {
        int dollars = Mathf.FloorToInt(s_state.owed);
        if (dollars <= 0 || !ServiceLocator.TryGet<MoneyService>(out var money) || money == null) return;
        s_state.owed -= dollars;
        money.RemoveCapital(dollars, FinanceCategory.Utilities, "Cooling power");
        money.RecordUpkeepSpend(dollars);
    }

    /// <summary>Once an hour: every pallet standing in a cold room earns time on its code date.</summary>
    static void KeepCold()
    {
        if (!ServiceLocator.TryGet<InventoryService>(out var inv) || inv == null) return;
        if (s_cold.Count == 0 && CooledRooms().Count == 0) return;
        var gone = new HashSet<string>(s_cold.Keys);
        foreach (var r in inv.GetAllPallets())
        {
            if (r == null || r.Quantity <= 0 || r.IsContaminated || r.ExpirationDayNumber < 0) continue;
            gone.Remove(r.PalletId);
            var link = PalletMasterLink.Find(r.PalletId);
            float cold = link != null && RoomAt(link.transform.position) is { } room ? CoolingRules.Coldness(room.temp) : 0f;
            if (cold <= 0f) continue;
            s_cold.TryGetValue(r.PalletId, out float credit);
            r.ExpirationDayNumber += CoolingRules.AddCold(ref credit, cold, 1f);
            s_cold[r.PalletId] = credit;
        }
        foreach (var id in gone) s_cold.Remove(id);
    }

    // ── rooms and roofs ──────────────────────────────────────────────────────────────────────────────────

    static void FindRooms(RoofService roof)
    {
        s_roofVersion = roof.Version;
        var oldMap = s_map; var old = new List<CoolingRoom>(s_rooms);
        var (map, sizes) = CoolingRooms.Find(roof.Walls, roof.Floor);
        System.Func<int, int, (float, float)?> before = (x, y) => oldMap != null && oldMap[x, y] >= 0 ? (old[oldMap[x, y]].temp, old[oldMap[x, y]].setpoint) : null;
        if (s_fromSave)
        {
            var saved = new Dictionary<(int, int), (float, float)>();
            foreach (var r in s_state.rooms) saved[(r.x, r.y)] = (r.temp, r.setpoint);
            before = (x, y) => saved.TryGetValue((x, y), out var v) ? v : null;
            s_fromSave = false;
        }
        var climates = CoolingRooms.Carry(map, sizes.Count, before);
        s_map = map;
        s_rooms.Clear();
        for (int i = 0; i < sizes.Count; i++)
            s_rooms.Add(new CoolingRoom { number = i + 1, squares = sizes[i], temp = climates[i].temp, setpoint = climates[i].setpoint });
        for (int x = map.GetLength(0) - 1; x >= 0; x--)
            for (int y = map.GetLength(1) - 1; y >= 0; y--) if (map[x, y] >= 0) s_rooms[map[x, y]].anchor = new Vector2Int(x, y);
        Sort();
        foreach (var v in s_views.Values) if (v != null) v.Seat();   // the deck may have moved
        foreach (var v in RoofLadders.Views) if (v != null) v.Seat();
        RoomsVersion++;
    }

    /// <summary>While the building is open its units wait, hidden, and come back with the roof, like the skylights (Mr Savage, 2026-12-27).
    /// One is sold only when the building under it is gone, and not while the player still has something in hand.</summary>
    void CheckRoofs(RoofService roof)
    {
        if (s_state.units.Count == 0 && s_state.ladders.Count == 0) return;
        if (_tools == null) _tools = FindAnyObjectByType<PlacementStateMachine>();
        bool busy = _tools != null && _tools.HasToolInHand;
        RoofLadders.Check(busy);
        for (int i = s_state.units.Count - 1; i >= 0; i--)
        {
            var u = s_state.units[i];
            bool roofed = true, lost = false;
            foreach (var c in Footprint(u).allPositionsWithin)
            {
                if (roof.HasRoofAt(c) || roof.HasWallAt(c)) continue;   // a room built under it later: its walls hold it up
                roofed = false;
                lost |= Skylights.Lost(roof.HasFloorAt(c), false);
            }
            var view = ViewOf(u.id); if (view != null) view.Roofed = roofed;
            if (!lost) { _noRoofSince.Remove(u.id); continue; }
            if (busy || !_noRoofSince.TryGetValue(u.id, out float since)) { _noRoofSince[u.id] = Time.unscaledTime; continue; }
            if (Time.unscaledTime - since < RoofGraceSeconds || !ServiceLocator.TryGet<MoneyService>(out var money) || money == null) continue;
            int pays = SellValue(u, money), number = NumberOf(u);
            Remove(u);
            _noRoofSince.Remove(u.id);
            money.Refund(pays, CoolingCommand.MoneyLine);
            SystemsLogWindow.LogWarning($"Cooling unit {number} had no building left under it and was sold for ${pays:N0}.");
        }
    }

    /// <summary>The camera looks through some of the roof: a unit standing on a see-through piece goes see-through with it.</summary>
    public static void SeeThroughWithRoof(HashSet<Renderer> ghosts)
    {
        var roof = RoofService.Instance;
        if (roof == null || ghosts.Count == 0) return;
        foreach (var v in s_views.Values)
        {
            if (v == null) continue;
            foreach (var c in Footprint(v.Record).allPositionsWithin)
            {
                var chunk = roof.ChunkRendererAt(c);
                if (chunk == null || !ghosts.Contains(chunk)) continue;
                foreach (var r in v.Renderers) ghosts.Add(r);
                break;
            }
        }
    }

    // ── alerts (called by HudAlertsRuntime every second) ─────────────────────────────────────────────────

    public static void KeepAlerts()
    {
        if (!Active) return;
        CoolingTechs.KeepAlerts();
        foreach (var u in s_state.units)
        {
            if (u.Working && RoomOfUnit(u) == null)
                HudAlerts.Keep("cooling-open-" + u.id, HudAlertLevel.Warning, $"Cooling unit {NumberOf(u)} has no closed room", "It only runs over a building with walls all round.", ViewOf(u.id)?.transform.position);
            var view = ViewOf(u.id); Vector3? at = view != null ? view.transform.position : null;
            int n = NumberOf(u);
            if (u.Stage == CoolingStage.Broken)
                HudAlerts.Keep("cooling-broken-" + u.id, HudAlertLevel.Danger, $"Cooling unit {n} broke down", u.finished
                    ? u.order != 0 ? "Beyond repair. A new one is on its way." : $"Beyond repair. Replace it for ${CoolingRules.Price:N0} or remove it, in the Cooling widget."
                    : u.order != 0 ? "The room is warming up. A tech is coming." : $"The room is warming up. A repair costs ${CoolingRules.RepairPrice:N0}, in the Cooling widget.", at);
            else if (u.order != 0) continue;
            else if (u.Overdue)
                HudAlerts.Keep("cooling-late-" + u.id, HudAlertLevel.Danger, $"Cooling unit {n}: maintenance overdue",
                    $"It can break down any day now. Maintenance costs ${CoolingRules.ServicePrice:N0}.", at);
            else if (u.Working && u.hoursLeft <= CoolingRules.ServiceSoonHours)
                HudAlerts.Keep("cooling-soon-" + u.id, HudAlertLevel.Warning, $"Cooling unit {n} needs maintenance",
                    $"Due within {CoolingRules.ServiceSoonHours:0} running hours. It costs ${CoolingRules.ServicePrice:N0}.", at);
        }
    }

    // ── save ─────────────────────────────────────────────────────────────────────────────────────────────

    public static CoolingState Capture()
    {
        s_state.rooms.Clear(); s_state.cold.Clear();
        foreach (var r in CooledRooms()) s_state.rooms.Add(new CoolingRoomRecord { x = r.anchor.x, y = r.anchor.y, temp = r.temp, setpoint = r.setpoint });
        foreach (var kv in s_cold) s_state.cold.Add(new PalletCold { id = kv.Key, credit = kv.Value });
        return s_state;
    }

    /// <summary>After the walls and the roof of the save stand.</summary>
    public static void Restore(CoolingState saved)
    {
        Clear();
        if (saved == null) return;
        s_state = JsonUtility.FromJson<CoolingState>(JsonUtility.ToJson(saved));   // a copy: the same save may be loaded twice
        s_state.units ??= new(); s_state.rooms ??= new(); s_state.cold ??= new(); s_state.ladders ??= new();
        foreach (var u in s_state.units)
            if (!u.Working && u.Stage != CoolingStage.Broken && u.order == 0) { u.order = u.stage; u.outside = true; u.due = 0; }   // before 2026-12-25 work went on without anybody there
        foreach (var c in s_state.cold) if (!string.IsNullOrEmpty(c.id)) s_cold[c.id] = c.credit;
        s_fromSave = true;
        var roof = RoofService.Instance;
        foreach (var u in s_state.units) MakeView(u);
        RoofLadders.Restore();
        if (roof != null && roof.Built) FindRooms(roof);
    }
}
