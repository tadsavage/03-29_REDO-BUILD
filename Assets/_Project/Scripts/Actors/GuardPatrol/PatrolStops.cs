using System.Collections.Generic;
using UnityEngine;

/// <summary>Where there is something to guard, found in the building the player made. Looked up again every now and then, for all guards together.</summary>
public static class PatrolStops
{
    private static readonly List<PlacedObject> s_racks = new(), s_barriers = new();
    private static float s_until = -1f;
    private static TruckYardManager s_yard;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { s_racks.Clear(); s_barriers.Clear(); s_until = -1f; s_yard = null; }

    private static void Look()
    {
        if (Time.unscaledTime < s_until) return;
        s_until = Time.unscaledTime + 20f;
        s_racks.Clear(); s_barriers.Clear();
        foreach (var p in PlacedObjectRegistry.All)
        {
            if (p == null || p.data == null) continue;
            if (p.data.category == "Racking") s_racks.Add(p);
            else if (p.data.objName != null && p.data.objName.Contains("Barrier") && !p.data.objName.Contains("Rollup")) s_barriers.Add(p);
        }
        if (s_yard == null) s_yard = Object.FindAnyObjectByType<TruckYardManager>();
    }

    private static PlacedObject Any(List<PlacedObject> from)
    {
        for (int i = 0; i < 5 && from.Count > 0; i++) { var p = from[Random.Range(0, from.Count)]; if (p != null && p.isActiveAndEnabled) return p; }
        return null;
    }

    public static bool AnyBarrier { get { Look(); return s_barriers.Count > 0; } }
    public static PlacedObject Barrier() { Look(); return Any(s_barriers); }
    public static PlacedObject Rack() { Look(); return Any(s_racks); }
    public static DockSlot Door() => DockSlot.All.Count > 0 ? DockSlot.All[Random.Range(0, DockSlot.All.Count)] : null;

    /// <summary>The middle of what is really there to see: many pivots sit in a corner.</summary>
    public static Vector3 Middle(Component c)
    {
        var r = c.GetComponentInChildren<Renderer>();
        return r != null ? new Vector3(r.bounds.center.x, c.transform.position.y, r.bounds.center.z) : c.transform.position;
    }

    /// <summary>Beside the guard shack, where confiscated things pile up.</summary>
    public static Vector3? Shack()
    {
        Look();
        return s_yard != null && s_yard.TryGuardAnchors(out _, out var door, out var gate, out _, out _) ? (door != null ? door : gate).position : null;
    }

    /// <summary>An ordinary stop: a place worth a look, and what to look at.</summary>
    public static bool Anywhere(out Vector3 at, out Vector3 look)
    {
        Look();
        at = look = default;
        int extra = 0; foreach (var w in PatrolWaypoint.All) extra += w.weight;
        int n = Random.Range(0, 8 + extra);
        if (n >= 8)
        {
            n -= 8;
            foreach (var w in PatrolWaypoint.All) { if ((n -= w.weight) >= 0) continue; at = w.transform.position; look = at + (w.useFacing ? w.transform.forward : w.transform.right) * 3f; return true; }
        }
        Component c = n < 4 ? Rack() : n < 6 ? Door() : n == 6 ? Barrier() : BreakRoom.All.Count > 0 ? BreakRoom.All[Random.Range(0, BreakRoom.All.Count)] : null;
        if (c == null) c = (Component)Rack() ?? Door();
        if (c == null) return false;
        look = Middle(c);
        var off = Random.insideUnitCircle.normalized * 2f;
        at = c is BreakRoom room ? room.StandPointNear(look) : look + new Vector3(off.x, 0f, off.y);
        return true;
    }
}
