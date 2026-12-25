using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Cheap stand-ins for <c>Object.FindObjectsByType</c> / <c>FindAnyObjectByType</c> on the busy types.
///
/// WHY: every whole-scene search costs ~5 ms on a dev PC (the warehouse scene holds ~13k objects; 2026-12-17 busy-shift
/// profile), and the pallet / grid lookups run inside offload, putaway, loading and the 3-minute order upkeep. Several of
/// them in one frame made 20-100 ms hitches.
///
/// <see cref="SceneRegistry{T}"/> holds every instance from Awake to OnDestroy; <see cref="SceneRegistry{T}.Active"/>
/// returns those whose GameObject is active in the hierarchy, which is what <c>FindObjectsByType&lt;T&gt;()</c>
/// (FindObjectsInactive.Exclude) returned. A component's own enabled flag is ignored, as it was. Order is not defined,
/// as it was not before (FindObjectsSortMode.None).
/// </summary>
public static class SceneRegistry<T> where T : Component
{
    static readonly List<T> s_items = new List<T>();
    static readonly HashSet<T> s_set = new HashSet<T>();

    public static void Add(T item)
    {
        if (item != null && s_set.Add(item)) s_items.Add(item);
    }

    public static void Remove(T item)
    {
        if (item != null && s_set.Remove(item)) s_items.Remove(item);
    }

    /// <summary>Every live instance on an active GameObject, as a fresh array (safe to modify the scene while iterating).</summary>
    public static T[] Active()
    {
        // Outside Play (Editor tools) Awake does not run on scene objects, so the list would be empty: search instead.
        if (!Application.isPlaying) return Object.FindObjectsByType<T>(FindObjectsInactive.Exclude);
        var result = new List<T>(s_items.Count);
        for (int i = s_items.Count - 1; i >= 0; i--)
        {
            var it = s_items[i];
            if (it == null) { s_set.Remove(it); s_items.RemoveAt(i); continue; }   // destroyed without OnDestroy (scene unload edge cases)
            if (it.gameObject.activeInHierarchy) result.Add(it);
        }
        return result.ToArray();
    }

    /// <summary>Domain Reload is off for Play entry, so statics survive between Play sessions: start each one empty.</summary>
    internal static void Clear() { s_items.Clear(); s_set.Clear(); }
}

/// <summary>Resets the registries and the cached grid at the start of every Play session.</summary>
public static class SceneLookup
{
    static PlacementGrid s_grid, s_upper;

    /// <summary>The scene's PlacementGrid, found once and kept (it lives for the whole session). Same object
    /// <c>FindAnyObjectByType&lt;PlacementGrid&gt;()</c> returned.</summary>
    public static PlacementGrid Grid
    {
        get
        {
            if (s_grid == null) s_grid = Search<PlacementGrid>(g => g.Level == 0);
            return s_grid;
        }
    }

    /// <summary>The second floor's grid, or null while there is none. <see cref="Grid"/> is always the ground floor's.</summary>
    public static PlacementGrid Upper
    {
        get
        {
            if (s_upper == null && !Application.isPlaying) s_upper = Search<PlacementGrid>(g => g.Level == 1);
            return s_upper;
        }
        internal set => s_upper = value;
    }

    public static PlacementGrid On(int level) => level == 0 ? Grid : Upper;

    /// <summary>Each floor has its own finalizer and validator: a plain scene search could return either.</summary>
    public static PlacementFinalizer Finalizer(int level = 0) => Search<PlacementFinalizer>(f => LevelOf(f.Grid) == level);
    public static PlacementValidator Validator(int level = 0) => Search<PlacementValidator>(v => LevelOf(v.Grid) == level);

    static int LevelOf(PlacementGrid g) => g != null ? g.Level : 0;

    static T Search<T>(System.Predicate<T> wanted) where T : Component
    {
        foreach (var t in Object.FindObjectsByType<T>()) if (wanted(t)) return t;
        return null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        s_grid = s_upper = null;
        SceneRegistry<GameCore.Inventory.PalletData>.Clear();
        SceneRegistry<GameCore.Inventory.PalletMasterLink>.Clear();
        SceneRegistry<OutboundPalletBuilder>.Clear();
    }
}
