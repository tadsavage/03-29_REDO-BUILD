using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Which floor the player looks at and builds on: 0 = ground (nothing of the second floor is drawn or clicked, only the stairs), 1 = the
/// second floor (no roof). Upstairs things are never switched off, only not drawn: a disabled object leaves the registry and the save.
/// </summary>
public class FloorView : MonoBehaviour
{
    public static int Level { get; private set; }
    public static event Action Switched;

    static FloorView s_live;
    static readonly List<GameObject> s_visitors = new();
    /// <summary>Somebody from outside (plumber, vendor): hidden while they are upstairs and the ground floor is shown.</summary>
    public static void Watch(GameObject visitor) => s_visitors.Add(visitor);

    static bool s_peek;
    static int s_soon = -1;

    /// <summary>Drawing decks or stairs from the ground floor: the deck itself is shown, nothing that stands on it.</summary>
    public static bool Peek { get => s_peek; set { if (s_peek == value) return; s_peek = value; Refresh(); } }
    public static bool DeckShown => Level == 1 || s_peek;

    const float Often = 0.25f;
    readonly List<Collider> _off = new();
    readonly HashSet<Renderer> _mine = new();
    readonly HashSet<EmployeeIdentity> _hidden = new();
    readonly List<Renderer> _renderers = new();
    readonly List<Collider> _colliders = new();
    float _next;
    PlacementStateMachine _fsm;
    WallVisibilityManager.WallVisibilityMode _walls;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { Level = 0; s_peek = false; s_soon = -1; s_live = null; Switched = null; s_visitors.Clear(); }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Boot()
    {
        var go = new GameObject("FloorView");
        DontDestroyOnLoad(go);
        s_live = go.AddComponent<FloorView>();
        go.AddComponent<DeckLook>();
        go.AddComponent<DeckColumns>();
        SecondFloor.Changed += OnChanged;
        SecondFloor.Changed += RoomService.FitHeights;
        SceneManager.sceneLoaded += (_, mode) => { if (mode == LoadSceneMode.Single) { Level = 0; s_peek = false; SecondFloor.Touch(); } };
    }

    static void OnChanged()
    {
        if (!SecondFloor.Exists) Set(0);
        Refresh();
    }

    public static void Toggle() => Set(1 - Level);

    /// <summary>Switches once nothing is in hand any more. -1 = forget a switch still waiting.</summary>
    public static void ShowSoon(int level) => s_soon = level;

    public static void Set(int level)
    {
        s_soon = -1;
        if (level == Level || (level == 1 && !SecondFloor.Exists) || s_live == null) return;
        RoomDropIn.FinishAll();
        Level = level;
        if (s_live.Fsm != null) s_live.Fsm.UseFloor(level);
        Refresh();
        Switched?.Invoke();
    }

    PlacementStateMachine Fsm => _fsm != null ? _fsm : _fsm = FindAnyObjectByType<PlacementStateMachine>();

    /// <summary>Looking at the second floor, the deck is solid: true for whatever a ray meets behind it.</summary>
    public static bool Blocks(Ray ray, float distance) => Level == 1 && DeckHit(ray, out float d, out var cell) && distance > d + 0.05f && SecondFloor.Deck.Contains(cell);

    /// <summary>Where a ray meets the height of the deck.</summary>
    public static bool DeckHit(Ray ray, out float distance, out Vector2Int cell)
    {
        distance = 0f; cell = default;
        if (SceneLookup.Upper == null || ray.direction.y > -0.001f) return false;
        distance = (SecondFloor.Top - ray.origin.y) / ray.direction.y;
        if (distance <= 0f) return false;
        cell = SceneLookup.Upper.WorldToCell(ray.GetPoint(distance));
        return true;
    }

    public static bool IsUpstairs(Vector3 feet) => feet.y > SecondFloor.HeadHeight - 1f;

    /// <summary>Is this part of the second floor: something standing on it, or somebody up there?</summary>
    public static bool OfUpstairs(Collider c)
    {
        if (c.GetComponentInParent<EmployeeIdentity>() is { } person) return IsUpstairs(person.transform.position);
        return c.GetComponentInParent<PlacedObject>() is { level: 1 };
    }

    /// <summary>Drops the hits the player cannot see on the floor being looked at; returns how many are left.</summary>
    public static int KeepVisible(Ray ray, RaycastHit[] hits, int count)
    {
        if (!SecondFloor.Exists) return count;
        int kept = 0;
        for (int i = 0; i < count; i++)
            if (hits[i].collider != null && (OfUpstairs(hits[i].collider) ? Level == 1 : !Blocks(ray, hits[i].distance))) hits[kept++] = hits[i];
        return kept;
    }

    public static void Refresh() { if (s_live != null) s_live.Apply(); }

    void Update()
    {
        if (Time.unscaledTime < _next) return;
        _next = Time.unscaledTime + Often;
        // A HAL block has no floor button: never leave the player upstairs without one.
        if (Level == 1 && GameCore.Building.Roof.RoofService.ForceHidden) Set(0);
        if (s_soon >= 0 && Fsm != null && !Fsm.HasToolInHand) Set(s_soon);
        if (SecondFloor.Exists || _hidden.Count > 0) Apply();
    }

    void Apply()
    {
        bool up = Level == 1;
        if (up) { foreach (var c in _off) if (c != null) c.enabled = true; _off.Clear(); }

        var walls = WallVisibilityManager.Instance;
        _walls = walls != null ? walls.CurrentMode : default;
        float tall = _walls == WallVisibilityManager.WallVisibilityMode.Full ? 1f : _walls == WallVisibilityManager.WallVisibilityMode.Mid ? 0.6f : 0.3f;

        if (SecondFloor.Exists)
            foreach (var p in PlacedObjectRegistry.All)
            {
                if (p == null || p.level != 1 || p.data == null) continue;
                // A room wall that is the outside of the building belongs to the building: the ground floor's wall ends under it.
                bool outer = RoomRules.IsStructure(p.data.id) && SecondFloor.Walled.Contains(new Vector2Int(p.gridX, p.gridY));
                Draw(p.gameObject, up || (s_peek && p.data.id == SecondFloorRules.DeckId) || (outer && _walls == WallVisibilityManager.WallVisibilityMode.Full));
                // Upstairs walls get shorter instead of sinking: they would come out under the deck.
                if (RoomRules.IsStructure(p.data.id))
                {
                    var size = new Vector3(1f, tall, 1f);
                    if (p.transform.localScale != size) p.transform.localScale = size;
                }
                if (up) continue;
                p.GetComponentsInChildren(_colliders);
                foreach (var c in _colliders) if (c.enabled) { c.enabled = false; _off.Add(c); }
            }

        foreach (var shell in RoomService.DrawnUpstairs()) Draw(shell, up);
        foreach (var puddle in MessService.DrawnUpstairs()) Draw(puddle, up);
        foreach (var heap in FireService.DrawnUpstairs()) Draw(heap, up);
        s_visitors.RemoveAll(v => v == null);
        foreach (var v in s_visitors) Draw(v, up || !IsUpstairs(v.transform.position) || CoolingTechs.IsOnRoof(v.transform));

        var staff = EmployeeRegistry.Instance;
        if (staff == null) return;
        foreach (var e in staff.All)
        {
            if (e == null) continue;
            bool hide = !up && IsUpstairs(e.transform.position) && !CoolingTechs.IsOnRoof(e.transform);
            if (hide) { _hidden.Add(e); Draw(e.gameObject, false); }
            else if (_hidden.Remove(e)) Draw(e.gameObject, true);
        }
        _hidden.RemoveWhere(e => e == null);
        if (_mine.Count > 0) _mine.RemoveWhere(r => r == null);
    }

    void Draw(GameObject go, bool on)
    {
        go.GetComponentsInChildren(true, _renderers);
        // Only what was hidden here comes back here: a piece still falling into place is hidden by its own show.
        foreach (var r in _renderers)
            if (!on) { if (!r.forceRenderingOff) { r.forceRenderingOff = true; _mine.Add(r); } }
            else if (_mine.Remove(r)) r.forceRenderingOff = false;
    }
}
