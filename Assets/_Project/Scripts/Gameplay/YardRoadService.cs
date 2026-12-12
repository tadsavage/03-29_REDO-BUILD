using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Which ground trucks and cars may drive on: yard tiles (ObjDataSO.yardGroundOnly) and Parking pieces
/// (category "Parking"). A stretch of a truck's route over bare terrain INSIDE the placement grid is a
/// "gap". Ground outside the grid (the road beyond the lot) and placed building surfaces (a dock slab,
/// foundation, floor) are not gaps.
/// Trucks follow fixed scripted waypoints, so this does not steer them: it measures the route and the
/// spawner reports where the road is missing (TruckYardManager.ReportRouteGaps).
/// </summary>
public static class YardRoadService
{
    private const float SampleStep = 1.0f;

    private static PlacementGrid s_grid;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { s_grid = null; }

    private static PlacementGrid Grid
    {
        get
        {
            if (s_grid == null) s_grid = Object.FindFirstObjectByType<PlacementGrid>();
            return s_grid;
        }
    }

    public static bool IsVehicleSurface(ObjDataSO d) =>
        d != null && (d.yardGroundOnly || d.category == "Parking");

    private static bool IsOtherSurface(ObjDataSO d) =>
        d != null && (d.isFloor || d.category == "Foundation" || d.category == "Grounds");

    /// <summary>True if a truck/car may drive at this world position.</summary>
    public static bool IsDrivable(Vector3 world)
    {
        var grid = Grid;
        if (grid == null) return true;
        var cell = grid.WorldToCell(world);
        if (!grid.IsInsideGrid(cell)) return true;            // the road beyond the lot
        var list = grid.GetObjectsInCell(cell);
        if (list == null) return false;
        foreach (var e in list)
        {
            if (e.instance == null || !e.instance.activeSelf || e.data == null) continue;
            if (IsVehicleSurface(e.data) || IsOtherSurface(e.data)) return true;
        }
        return false;                                         // bare terrain inside the lot
    }

    /// <summary>Walks the points in order; returns the first undrivable spot, or null if the route is fully covered.</summary>
    public static Vector3? FirstGap(IList<Vector3?> route)
    {
        Vector3? prev = null;
        foreach (var p in route)
        {
            if (!p.HasValue) continue;
            if (prev.HasValue)
            {
                Vector3 a = prev.Value, b = p.Value;
                float len = Vector3.Distance(a, b);
                int n = Mathf.Max(1, Mathf.CeilToInt(len / SampleStep));
                for (int i = 0; i <= n; i++)
                {
                    Vector3 s = Vector3.Lerp(a, b, i / (float)n);
                    if (!IsDrivable(s)) return s;
                }
            }
            prev = p;
        }
        return null;
    }
}
