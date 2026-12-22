using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Stacking for hand-placed cases and pallets (category "Inventory").
///
/// PlacementGrid.UpdateStackPositions deliberately never moves Inventory: real pallets own their exact height, and
/// objHeight is only a flat placeholder for them. That also meant nothing lifted a hand-placed case onto the one below it,
/// so every item in a cell sat at floor height, inside the others (found 2026-12-21). Placing, moving, deleting and the
/// ghost ask here instead, and get the REAL top of what stands in the cell.
/// </summary>
public static class InventoryStacking
{
    public static bool Applies(ObjDataSO data) => data != null && data.category == "Inventory";

    /// <summary>World Y where an inventory item put into this cell rests: on top of whatever stands there, else on the floor.
    /// A cell with a rack keeps the plain floor height (rack levels are the warehouse's business, not hand stacking).</summary>
    public static float RestY(PlacementGrid grid, Vector2Int cell, GameObject ignore = null)
    {
        float top = PlacementFinalizer.GetFloorTopY(grid, cell);
        var list = grid.GetObjectsInCell(cell);
        if (list == null || HasRack(list)) return top;

        foreach (var e in list)
        {
            if (e.instance == null || e.instance == ignore || !e.instance.activeSelf || e.data == null || e.isBuffer) continue;
            if (!e.data.isStackable || e.data.isFloor || e.data.canOverlapBufferCells) continue;
            if (e.data.category == "Foundation" || e.data.category == "Grounds") continue;
            if (Applies(e.data) && !StandsInCell(grid, cell, e.instance)) continue;   // e.g. riding a machine, still registered here
            top = Mathf.Max(top, TopOf(e.instance));
        }
        return top;
    }

    /// <summary>The cell of the case / pallet under the cursor. The normal hover cell is where the mouse ray meets the GROUND,
    /// which is behind anything tall, so pointing at a stack used to aim at the cell behind it.</summary>
    public static bool TryGetHoveredStackCell(PlacementGrid grid, GameObject hit, ObjDataSO placing, out Vector2Int cell)
    {
        cell = default;
        if (hit == null || !Applies(placing) || !placing.isStackable) return false;

        for (Transform t = hit.transform; t != null; t = t.parent)
        {
            var po = t.GetComponent<PlacedObject>();
            if (po == null || !Applies(po.data)) continue;
            var c = grid.WorldToCell(t.position);
            var list = grid.GetObjectsInCell(c);
            if (list == null || HasRack(list)) continue;
            foreach (var e in list)
                if (e.instance == t.gameObject) { cell = c; return true; }
        }
        return false;
    }

    /// <summary>Items resting above <paramref name="removed"/> drop by the gap it leaves. Returns what moved, for undo.</summary>
    public static List<(GameObject go, float drop)> SettleAbove(PlacementGrid grid, Vector2Int cell, GameObject removed)
    {
        var moved = new List<(GameObject, float)>();
        var list = grid.GetObjectsInCell(cell);
        if (list == null || removed == null || HasRack(list)) return moved;

        float bottom = removed.transform.position.y, next = float.MaxValue;
        var above = new List<GameObject>();
        foreach (var e in list)
        {
            if (e.instance == null || e.instance == removed || !e.instance.activeSelf || !Applies(e.data)) continue;
            if (!StandsInCell(grid, cell, e.instance)) continue;
            float y = e.instance.transform.position.y;
            if (y <= bottom + 0.05f) continue;
            above.Add(e.instance);
            next = Mathf.Min(next, y);
        }
        foreach (var go in above) { Shift(go, bottom - next); moved.Add((go, next - bottom)); }
        if (moved.Count > 0) Physics.SyncTransforms();
        return moved;
    }

    /// <summary>Undo of <see cref="SettleAbove"/>. Anything that has left the cell since is left alone.</summary>
    public static void RaiseBack(PlacementGrid grid, Vector2Int cell, List<(GameObject go, float drop)> moved)
    {
        if (moved == null || moved.Count == 0) return;
        foreach (var (go, drop) in moved)
            if (go != null && go.activeSelf && StandsInCell(grid, cell, go)) Shift(go, drop);
        moved.Clear();
        Physics.SyncTransforms();
    }

    private static void Shift(GameObject go, float dy)
    {
        go.transform.position += Vector3.up * dy;
        var po = go.GetComponent<PlacedObject>();
        if (po != null && po.worldSpaceYHeight > 0f) po.UpdateWorldHeight(go.transform.position.y);
    }

    private static bool HasRack(List<PlacementGrid.PlacedObject> list)
    {
        foreach (var e in list)
            if (e.instance != null && e.instance.activeSelf && !e.isBuffer && e.data != null && e.data.category == "Racking") return true;
        return false;
    }

    private static bool StandsInCell(PlacementGrid grid, Vector2Int cell, GameObject go)
    {
        Vector3 c = grid.GetCellCenter(cell), p = go.transform.position;
        float reach = grid.CellSize * 0.75f;
        return Mathf.Abs(p.x - c.x) < reach && Mathf.Abs(p.z - c.z) < reach;
    }

    private static float TopOf(GameObject go)
    {
        float top = go.transform.position.y;
        foreach (var r in go.GetComponentsInChildren<MeshRenderer>())
            if (r.enabled && r.GetComponent<TMPro.TMP_Text>() == null) top = Mathf.Max(top, r.bounds.max.y);
        return top;
    }
}
