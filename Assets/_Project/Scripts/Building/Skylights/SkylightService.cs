using System.Collections.Generic;
using System.Linq;
using GameCore.Building.Roof;
using GameCore.Economy;
using GameCore.Services;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// The skylights on the roof (2026-12-24). They are not grid objects (the grid has one floor); each one leaves its squares open in the roof
/// (<see cref="RoofService.SetHoles"/>) and in the roof's shadow (<see cref="SunShade"/>), and gets a beam (<see cref="LightShafts"/>).
/// </summary>
public class SkylightService : MonoBehaviour
{
    const float RoofGraceSeconds = 6f;

    static SkylightService s_instance;
    static SkylightState s_state = new();
    static readonly Dictionary<int, Skylight> s_views = new();
    static int s_carried;                                // on the player's mouse: its hole is closed meanwhile

    readonly Dictionary<int, float> _noRoofSince = new();
    PlacementStateMachine _tools;
    float _nextCheck;
    int _roofVersion = -1;

    /// <summary>Goes up whenever a hole appears, moves or closes.</summary>
    public static int Version { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { s_instance = null; s_views.Clear(); s_state = new SkylightState(); s_carried = 0; Version = 0; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (s_instance != null) return;
        var go = new GameObject("SkylightService");
        DontDestroyOnLoad(go);
        s_instance = go.AddComponent<SkylightService>();
        SceneManager.sceneLoaded += s_instance.SceneLoaded;
    }

    void OnDestroy() { SceneManager.sceneLoaded -= SceneLoaded; if (s_instance == this) s_instance = null; }
    void SceneLoaded(Scene s, LoadSceneMode m) => Clear();

    public static void Clear()
    {
        foreach (var v in s_views.Values) if (v != null) Destroy(v.gameObject);
        s_views.Clear();
        s_state = new SkylightState();
        s_carried = 0;
        if (s_instance != null) s_instance._noRoofSince.Clear();
        Cut();
    }

    public static IReadOnlyList<SkylightRecord> Units => s_state.units;
    public static IEnumerable<Skylight> Views => s_views.Values;
    public static SkylightRecord Get(int id) => s_state.units.Find(u => u.id == id);
    public static Skylight ViewOf(int id) => s_views.TryGetValue(id, out var v) ? v : null;

    /// <summary>The ones letting light in now (not the one on the mouse).</summary>
    public static IEnumerable<SkylightRecord> Open => s_state.units.Where(u => u.id != s_carried);

    public static bool AnyRoof => RoofService.Instance is { AnyRoof: true };

    /// <summary>Is there a skylight on any of these squares?</summary>
    public static bool Covers(RectInt rect) => s_state.units.Any(u => u.Footprint.Overlaps(rect));

    public static string Problem(RectInt rect, int ignoreId = 0)
    {
        var roof = RoofService.Instance;
        if (roof == null) return "It goes on the roof";
        return SkylightRules.Problem(rect, roof.HasRoofAt, roof.HasWallAt,
            s_state.units.Where(u => u.id != ignoreId).Select(u => u.Footprint), CoolingService.Units.Select(CoolingService.Footprint));
    }

    public static SkylightRecord NewRecord(SkylightSize size, RectInt rect, int turns) =>
        new() { id = s_state.nextId++, size = (int)size, x = rect.x, y = rect.y, turns = turns & 3 };

    public static void Add(SkylightRecord u) { s_state.units.Add(u); MakeView(u); Cut(); }

    public static void Remove(SkylightRecord u)
    {
        s_state.units.Remove(u);
        if (s_views.TryGetValue(u.id, out var v)) { if (v != null) Destroy(v.gameObject); s_views.Remove(u.id); }
        Cut();
    }

    public static void Moved(SkylightRecord u) { ViewOf(u.id)?.Seat(); Cut(); }

    public static void Carry(int id) { if (s_carried == id) return; s_carried = id; Cut(); }

    static void MakeView(SkylightRecord u) { var v = Skylight.Create(u); if (v != null) s_views[u.id] = v; }

    /// <summary>Opens the roof exactly under the skylights.</summary>
    static void Cut()
    {
        Version++;
        var roof = RoofService.Instance;
        if (roof == null) return;
        var holes = new HashSet<Vector2Int>();
        foreach (var u in Open) foreach (var c in u.Footprint.allPositionsWithin) holes.Add(c);
        roof.SetHoles(holes);
    }

    void Update()
    {
        var roof = RoofService.Instance;
        if (roof == null || roof.Grid == null || !roof.Built) return;
        if (roof.Version != _roofVersion)
        {
            _roofVersion = roof.Version;
            foreach (var v in s_views.Values) if (v != null) v.Seat();   // the deck may have moved
        }
        if (Time.unscaledTime < _nextCheck) return;
        _nextCheck = Time.unscaledTime + 0.5f;
        CheckRoofs(roof);
    }

    /// <summary>A skylight whose roof is gone is sold, but not while the player still has something in hand: a wall being moved is not a wall gone.</summary>
    void CheckRoofs(RoofService roof)
    {
        if (s_state.units.Count == 0) return;
        if (_tools == null) _tools = FindAnyObjectByType<PlacementStateMachine>();
        bool busy = _tools != null && _tools.HasToolInHand;
        for (int i = s_state.units.Count - 1; i >= 0; i--)
        {
            var u = s_state.units[i];
            bool roofed = true;
            foreach (var c in u.Footprint.allPositionsWithin) if (!roof.HasRoofAt(c)) { roofed = false; break; }
            var view = ViewOf(u.id); if (view != null) view.Roofed = roofed;
            if (roofed) { _noRoofSince.Remove(u.id); continue; }
            if (busy || !_noRoofSince.TryGetValue(u.id, out float since)) { _noRoofSince[u.id] = Time.unscaledTime; continue; }
            if (Time.unscaledTime - since < RoofGraceSeconds || !ServiceLocator.TryGet<MoneyService>(out var money) || money == null) continue;
            int pays = money.CalculateRefund(SkylightRules.Price(u.Size));
            Remove(u);
            _noRoofSince.Remove(u.id);
            money.Refund(pays, SkylightCommand.MoneyLine);
            SystemsLogWindow.LogWarning($"A {SkylightRules.Name(u.Size).ToLowerInvariant()} lost the roof under it and was sold for ${pays:N0}.");
        }
    }

    /// <summary>A skylight standing on a see-through piece of roof goes see-through with it.</summary>
    public static void SeeThroughWithRoof(HashSet<Renderer> ghosts)
    {
        var roof = RoofService.Instance;
        if (roof == null || ghosts.Count == 0 || s_views.Count == 0) return;
        foreach (var v in s_views.Values)
        {
            if (v == null) continue;
            foreach (var c in v.Record.Footprint.allPositionsWithin)
            {
                var chunk = roof.ChunkRendererAt(c);
                if (chunk == null || !ghosts.Contains(chunk)) continue;
                foreach (var r in v.Renderers) ghosts.Add(r);
                break;
            }
        }
    }

    // ── save ─────────────────────────────────────────────────────────────────────────────────────────────

    public static SkylightState Capture() => s_state;

    /// <summary>After the walls and the roof of the save stand.</summary>
    public static void Restore(SkylightState saved)
    {
        Clear();
        if (saved == null) return;
        s_state = JsonUtility.FromJson<SkylightState>(JsonUtility.ToJson(saved));   // a copy: the same save may be loaded twice
        s_state.units ??= new();
        foreach (var u in s_state.units) MakeView(u);
        Cut();
    }
}
