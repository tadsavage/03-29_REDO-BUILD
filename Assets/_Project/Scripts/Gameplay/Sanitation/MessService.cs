using System.Collections.Generic;
using GameCore.Hud;
using UnityEngine;

/// <summary>
/// Every mess on the floor (2026-12-24): one list, saved. For now only what a blocked toilet leaves; stains, spills and cobwebs become new
/// <see cref="MessKind"/>s. It spreads, people walk through it, and it goes when <see cref="CleanupService"/> has been there.
/// </summary>
public class MessService : MonoBehaviour
{
    private static MessService s_instance;
    private static SanitationState s_state = new();
    private static readonly Dictionary<int, MessView> s_views = new();
    private static readonly Dictionary<string, long> s_stepped = new();           // person + mess -> minute
    private static readonly Dictionary<string, (int day, float had)> s_today = new();
    private float _tick;
    private Footprints _prints;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { s_instance = null; s_state = new(); s_views.Clear(); s_stepped.Clear(); s_today.Clear(); }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        if (s_instance != null) return;
        var go = new GameObject("MessService");
        DontDestroyOnLoad(go);
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += (_, __) => Restore(null);
        s_instance = go.AddComponent<MessService>();
        s_instance._prints = go.AddComponent<Footprints>();
    }

    public static bool Active => EmployeeFeelings.Active;
    public static IReadOnlyList<Mess> All => s_state.messes;
    public static Mess Get(int id) => s_state.messes.Find(m => m.id == id);
    public static SanitationState Capture() { LitterService.Capture(s_state); return s_state; }

    public static void Restore(SanitationState saved)
    {
        BathroomService.Clear();
        CleanupService.Clear();
        foreach (var v in s_views.Values) if (v != null) Destroy(v.gameObject);
        s_views.Clear(); s_stepped.Clear(); s_today.Clear();
        if (s_instance != null) s_instance._prints.Clear();
        s_state = saved ?? new SanitationState();
        s_state.messes ??= new List<Mess>();
        s_state.messes.RemoveAll(m => m == null || m.cells == null || (m.cells.Count == 0 && !m.leaking));
        foreach (var b in Bathroom.All) if (b != null) RoomBound(b);
        LitterService.Restore(s_state);
    }

    // ── bathrooms ─────────────────────────────────────────────────────────────────────────────────────────

    /// <summary>A bathroom stands (again): the toilets that are still blocked are blocked.</summary>
    public static void RoomBound(Bathroom b)
    {
        foreach (var s in b.Stalls) s.Broken = false;
        foreach (var m in s_state.messes)
            if (m.leaking && m.room == b.RoomId) { var s = b.StallAt(m.Source); if (s != null) s.Broken = true; else m.leaking = false; }
    }

    public static void RoomGone(string room) { foreach (var m in s_state.messes.ToArray()) if (m.room == room) Remove(m); }

    public static Mess Clog(Bathroom b, BathroomStall stall, EmployeeIdentity who)
    {
        if (stall == null || stall.Broken) return null;
        long now = GameWeek.NowMinute;
        var m = new Mess { id = s_state.nextId++, kind = (int)MessKind.Sewage, seed = Random.Range(1, 9999), x = stall.Cell.x, y = stall.Cell.y, level = b.Level, room = b.RoomId,
            by = who != null ? who.Record.employeeName : "Somebody", leaking = true, since = now, nextSpread = now + BathroomRules.SpreadMinutes };
        m.cells.Add(m.Source);
        s_state.messes.Add(m);
        stall.Broken = true;
        Sound("Clog", stall.Bowl);
        SystemsLogWindow.Log($"{m.by} blocked a toilet. It is coming out on the floor.");
        return m;
    }

    /// <summary>A square a fire has burnt (<see cref="FireService"/>): swept like any mess, but it does not smell, spread or make anybody slip.</summary>
    public static Mess Soot(Vector2Int c, int level, string where)
    {
        var m = new Mess { id = s_state.nextId++, kind = (int)MessKind.Soot, seed = Random.Range(1, 9999), x = c.x, y = c.y, level = level, room = "", by = where, since = GameWeek.NowMinute };
        m.cells.Add(c);
        s_state.messes.Add(m);
        return m;
    }

    public static void AddCell(Mess m, Vector2Int c)
    {
        if (m.cells.Contains(c)) return;
        m.cells.Add(c);
        if (s_views.TryGetValue(m.id, out var v) && v != null) v.Refresh();
    }

    public static void Unblock(Mess m)
    {
        m.leaking = false;
        var b = Bathroom.Of(m.room); var s = b != null ? b.StallAt(m.Source) : null;
        if (s != null) { s.Broken = false; Sound("Flush", s.Bowl); }
        if (m.cells.Count == 0) Remove(m);
    }

    public static void Mop(Mess m, Vector2Int cell)
    {
        if (!m.cells.Remove(cell)) return;
        if (m.IsSoot) FireService.Swept(m.level, cell);
        if (s_views.TryGetValue(m.id, out var v) && v != null) v.Refresh();
        if (m.cells.Count == 0 && !m.leaking) Remove(m);
    }

    private static void Remove(Mess m)
    {
        s_state.messes.Remove(m);
        if (s_views.Remove(m.id, out var v) && v != null) v.DryUp();
    }

    /// <summary>No bathroom at all: the days of warning run from the day the crew starts asking (<see cref="BathroomRules.Holding"/>).</summary>
    public static void Warning(bool none, bool crewHired, bool crewOnSite, int minutes) =>
        BathroomRules.Holding(s_state, none, crewHired, crewOnSite, minutes, GameWeek.Today);
    public static int DaysLeft => BathroomRules.DaysLeft(s_state.warnedDay, GameWeek.Today);

    public static void KeepAlerts()
    {
        if (!Active) return;
        LitterService.KeepAlerts();
        if (s_state.warnedDay > 0 && BathroomService.CrewHired(out _))   // asked here too: while paused nothing clears an old save's warning
        {
            int left = DaysLeft;
            HudAlerts.Keep("no-bathroom", HudAlertLevel.Warning, left > 0 ? "The crew wants a bathroom" : "The crew is using the bushes",
                left > 0 ? $"They can hold it for {left} more day{(left == 1 ? "" : "s")}. Build > Break room & offices." : "No bathroom: they walk outside, and they hate it. Build > Break room & offices.", null);
        }
        foreach (var m in s_state.messes)
            if (m.Order == MessOrder.None)
            {
                int id = m.id;
                if (m.IsSoot)
                {
                    if (!FireService.StillBurning(m))
                        HudAlerts.Keep("mess-" + id, HudAlertLevel.Warning, "Burnt floor", $"The fire {m.by} left {m.cells.Count} black square{(m.cells.Count == 1 ? "" : "s")}.", Center(m.Source, m.level), () => MessUI.Open(id), "Click to have it cleaned");
                    continue;
                }
                HudAlerts.Keep("mess-" + id, m.cells.Count > 6 ? HudAlertLevel.Danger : HudAlertLevel.Warning, m.leaking ? "A toilet is overflowing" : "Sewage on the floor",
                    $"{m.by} did it. {m.cells.Count} square{(m.cells.Count == 1 ? "" : "s")} of floor so far.", Center(m.Source, m.level), () => MessUI.Open(id), "Click to deal with it");
            }
    }

    // ── every half second ─────────────────────────────────────────────────────────────────────────────────

    private void Update()
    {
        _tick -= Time.deltaTime;
        if (_tick > 0f) return;
        _tick = 0.3f;
        var grid = SceneLookup.Grid;
        if (grid == null || s_state.messes.Count == 0) return;
        foreach (var m in s_state.messes)
            if (!s_views.TryGetValue(m.id, out var v) || v == null) s_views[m.id] = MessView.Make(m);
        if (GameWeek.Service() == null || ShiftDutyService.Loading || !Active) return;
        long now = GameWeek.NowMinute;
        foreach (var m in s_state.messes)
        {
            if (!m.leaking || now < m.nextSpread) continue;
            m.nextSpread = now + BathroomRules.SpreadMinutes;
            float height = Center(m.Source, m.level).y;
            var floor = SceneLookup.On(m.level);
            if (floor != null && BathroomRules.Spread(m, c => Open(floor, c, height)) is { } next) { m.cells.Add(next); s_views[m.id].Refresh(); }
        }
        if (EmployeeRegistry.Instance == null) return;
        foreach (var e in EmployeeRegistry.Instance.All)
        {
            if (e == null || e.Record == null || e.SystemManaged || e.AssignedSlot != null || !e.isActiveAndEnabled || CleanupService.IsCleaning(e)) continue;
            var cell = grid.WorldToCell(e.transform.position);
            foreach (var m in s_state.messes)
                if (m.cells.Contains(cell) && Mathf.Abs(e.transform.position.y - Center(cell, m.level).y) < 0.6f) { Step(e, m, now); break; }
        }
    }

    /// <summary>Floor at the same height with nothing solid on it.</summary>
    private static bool Open(PlacementGrid grid, Vector2Int c, float height)
    {
        if (Mathf.Abs(Center(c, grid.Level).y - height) > 0.1f) return false;
        var list = grid.GetObjectsInCell(c);
        if (list == null) return false;
        foreach (var o in list) if (o.data != null && GameCore.Actors.MachineClearance.IsSolidData(o.data)) return false;
        return true;
    }

    public static Vector3 Center(Vector2Int c, int level = 0)
    {
        var grid = SceneLookup.On(level);
        if (grid == null) return Vector3.zero;
        var p = grid.GetCellCenter(c);
        p.y += PlacementFinalizer.GetFloorTopY(grid, c);
        return p;
    }

    private void Step(EmployeeIdentity e, Mess m, long now)
    {
        if (m.IsSoot) return;
        _prints.Dirty(e.transform);
        string id = e.Record.employeeGuid, key = id + m.id;
        if (string.IsNullOrEmpty(id) || (s_stepped.TryGetValue(key, out long at) && now - at < BathroomRules.StepAgainMinutes)) return;
        s_stepped[key] = now;
        var had = s_today.TryGetValue(id, out var t) && t.day == GameWeek.Today ? t.had : 0f;
        float share = BathroomRules.StepShare(had);
        s_today[id] = (GameWeek.Today, had - (BathroomRules.StepFun + BathroomRules.StepAppreciated) * share);
        if (share > 0f && TraitEffects.Stomach(e.Record) > 0f) BathroomService.Feel(e, (BathroomRules.StepFun * share, BathroomRules.StepAppreciated * share));
        BathroomService.Say(e, SanitationLines.Stepped, BathroomService.FirstName(m.by));
        Sound("Squelch", e.transform.position);
        if (Random.value < BathroomRules.SlipChance) AccidentService.Force(e, AccidentSeverity.Minor, "Sore tailbone", "Slipped in toilet water");
    }

    // ── the mouse ─────────────────────────────────────────────────────────────────────────────────────────

    /// <summary>The mess under the mouse: its puddle, or the toilet it comes from. Nothing solid may stand in front.</summary>
    public static Mess Under(Ray ray, RaycastHit[] hits, int count)
    {
        if (s_state.messes.Count == 0) return null;
        float wall = float.MaxValue;
        for (int i = 0; i < count; i++)
        {
            var c = hits[i].collider;
            if (c == null) continue;
            var stall = c.GetComponentInParent<BathroomStall>();
            if (stall != null && stall.Broken) foreach (var m in s_state.messes) if (m.leaking && m.Source == stall.Cell && Bathroom.Of(m.room)?.StallAt(m.Source) == stall) return m;
            if (stall == null && (!c.isTrigger || c.GetComponentInParent<EmployeeIdentity>() != null)) wall = Mathf.Min(wall, hits[i].distance);
        }
        var grid = SceneLookup.Grid;
        if (grid == null || ray.direction.y >= -0.01f) return null;
        foreach (var m in s_state.messes)
        {
            if (m.level == 1 && FloorView.Level == 0) continue;
            float d = (Center(m.Source, m.level).y - ray.origin.y) / ray.direction.y;
            if (FloorView.Blocks(ray, d) && m.level == 0) continue;
            if (d > 0f && d < wall + 0.4f && m.cells.Contains(grid.WorldToCell(ray.GetPoint(d)))) return m;
        }
        return null;
    }

    /// <summary>Puddles upstairs, for FloorView.</summary>
    public static IEnumerable<GameObject> DrawnUpstairs()
    {
        foreach (var m in s_state.messes) if (m.level == 1 && s_views.TryGetValue(m.id, out var v) && v != null) yield return v.gameObject;
    }

    /// <summary>A sound at a spot. With the boss on foot the camera is a few metres behind the ears: full volume reaches that far then.</summary>
    public static AudioSource Sound(string clip, Vector3 at) => Sound(Resources.Load<AudioClip>("Bathrooms/" + clip), at, 0.7f);

    /// <summary>A sound that goes round and round: whoever starts it destroys its object.</summary>
    public static AudioSource Loop(string clip, Vector3 at, float volume, float near = 1f)
    {
        var c = Resources.Load<AudioClip>("Bathrooms/" + clip);
        if (c == null) return null;
        var go = new GameObject("Bathroom loop " + clip);
        go.transform.position = at;
        var s = go.AddComponent<AudioSource>();
        s.clip = c; s.volume = volume; s.loop = true; s.spatialBlend = 1f; s.minDistance = JumpInPlayer.IsActive ? Mathf.Max(4f, near) : near;
        s.Play();
        return s;
    }

    public static AudioSource Sound(AudioClip c, Vector3 at, float volume, float near = 1f)
    {
        if (c == null) return null;
        var go = new GameObject("Bathroom sound " + c.name);
        go.transform.position = at;
        var s = go.AddComponent<AudioSource>();
        s.clip = c; s.volume = volume; s.spatialBlend = 1f; s.minDistance = JumpInPlayer.IsActive ? Mathf.Max(4f, near) : near;
        s.Play();
        Destroy(go, c.length + 0.2f);
        return s;
    }
}
