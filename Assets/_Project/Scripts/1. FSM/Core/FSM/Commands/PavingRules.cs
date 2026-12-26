using System.Collections.Generic;
using GameCore.Economy;
using GameCore.Events;
using GameCore.Services;
using UnityEngine;

/// <summary>
/// Asphalt and the markings on it (2026-12-25). Plain asphalt goes under anything. Laid over parking, curbs or a painted
/// lane it takes them away (sold back, Undo returns them), and so does it with asphalt pieces its own size or smaller.
/// A curb laid on asphalt takes the asphalt under it, whatever its size. Markings never go on top of each other; on plain asphalt they sit
/// a hair higher (<see cref="ParkingPieceSnap"/>), so nothing ever clips.
/// </summary>
public static class PavingRules
{
    public static bool IsBlankAsphalt(ObjDataSO d) =>
        d != null && d.canOverlapBufferCells && d.objName != null && d.objName.StartsWith("Asphalt", System.StringComparison.Ordinal);

    public static bool IsCurb(ObjDataSO d) =>
        d != null && d.objName != null && d.objName.StartsWith("Curb", System.StringComparison.Ordinal);

    /// <summary>Laying one of these takes things away (<see cref="Covered"/>).</summary>
    public static bool Replaces(ObjDataSO d) => IsBlankAsphalt(d) || IsCurb(d);

    /// <summary>Paint or curbing: parking of any kind and the walkway / truck / receiving lanes.</summary>
    public static bool IsMarking(ObjDataSO d) =>
        d != null && !IsBlankAsphalt(d)
        && (d.category == "Parking" || d.objName is "Parking Lot" or "MHE Lane" or "Pedestrian Lane" or "Ship Lane");

    /// <summary>What lies on what: plain asphalt (0), then parking, curbs and lanes (1), then everything else (2).
    /// Asphalt is first down and last out.</summary>
    public static int Layer(ObjDataSO d) =>
        IsBlankAsphalt(d) ? 0 : d != null && (d.canOverlapBufferCells || IsMarking(d)) ? 1 : 2;

    static bool LiesOn(PlacementGrid.PlacedObject e, BuildingData piece) =>
        e.instance != null && e.instance.activeSelf && e.instance != piece.gameObject && !e.isBuffer && e.data != null
        && Layer(e.data) > Layer(piece.Data) && e.instance.GetComponent<EmployeeIdentity>() == null;

    /// <summary>The topmost thing on this square that has to go before this piece of paving, or null.</summary>
    public static BuildingData TopOn(PlacementGrid grid, Vector2Int cell, BuildingData piece)
    {
        var list = grid.GetObjectsInCell(cell);
        if (list == null) return null;
        for (int layer = 2; layer > Layer(piece.Data); layer--)
            for (int i = list.Count - 1; i >= 0; i--)
                if (LiesOn(list[i], piece) && Layer(list[i].data) == layer && list[i].instance.TryGetComponent<BuildingData>(out var bd)) return bd;
        return null;
    }

    /// <summary>True while anything lies on any square of this piece of paving: it cannot be deleted yet.</summary>
    public static bool HasSomethingOn(PlacementGrid grid, BuildingData piece)
    {
        if (piece == null || piece.Offsets == null || Layer(piece.Data) == 2) return false;
        foreach (var o in piece.Offsets)
        {
            var list = grid.GetObjectsInCell(piece.RootCell + o);
            if (list != null && list.Exists(e => LiesOn(e, piece))) return true;
        }
        return false;
    }

    static bool IsFoundation(ObjDataSO d) =>
        d != null && (d.category == "Foundation" || (d.objName != null && d.objName.StartsWith("Foundation", System.StringComparison.Ordinal)));

    /// <summary>What one piece of asphalt replaced: remembered so that Undo can put them back.</summary>
    public class Covered
    {
        readonly List<GameObject> _items = new();

        /// <summary>Asphalt takes every marking on its squares and every asphalt piece no larger than it; a curb takes every asphalt
        /// piece on its squares. Pieces go whole, even when only partly under. Under a foundation nothing is touched.</summary>
        public void Take(PlacementGrid grid, Vector2Int[] squares, GameObject piece, MoneyService money)
        {
            _items.Clear();
            foreach (var cell in squares)
            {
                var list = grid.GetObjectsInCell(cell);
                if (list == null || list.Exists(e => e.instance != null && e.instance.activeSelf && IsFoundation(e.data))) continue;
                foreach (var e in list)
                {
                    if (e.instance == null || e.instance == piece || !e.instance.activeSelf || _items.Contains(e.instance)) continue;
                    bool curb = piece.TryGetComponent<BuildingData>(out var mine) && IsCurb(mine.Data);
                    bool asphalt = IsBlankAsphalt(e.data) && e.instance.TryGetComponent<BuildingData>(out var bd) && (curb || bd.Offsets.Length <= squares.Length);
                    if (asphalt || (!curb && IsMarking(e.data))) _items.Add(e.instance);
                }
            }
            Remove(grid, money);
        }

        /// <summary>Takes the remembered markings away again (Redo).</summary>
        public void Remove(PlacementGrid grid, MoneyService money)
        {
            foreach (var go in _items)
            {
                var bd = go != null ? go.GetComponent<BuildingData>() : null;
                if (bd == null || bd.Data == null) continue;
                foreach (var o in bd.Offsets) grid.RemoveStackObject(bd.RootCell + o, go, bd.Data);
                EventManager.Instance?.Publish<PlacedObject>(GameEvents.Build.OnObjectDeleted, go.GetComponent<PlacedObject>());
                go.SetActive(false);
                money.Refund(money.CalculateRefund(bd.Data.cost), bd.Data.category);
                money.RemoveHourlyCost(bd.Data.hourlyCost, FinanceCategory.ForHourlyCost(bd.Data.category), bd.Data.category);
            }
            if (_items.Count > 0) NavMeshManager.Instance?.MarkDirty();
        }

        public void Restore(PlacementGrid grid, MoneyService money)
        {
            foreach (var go in _items)
            {
                var bd = go != null ? go.GetComponent<BuildingData>() : null;
                if (bd == null || bd.Data == null) continue;
                go.SetActive(true);
                for (int i = 0; i < bd.Offsets.Length; i++)
                    grid.AddStackObject(bd.RootCell + bd.Offsets[i], go, bd.Data, i >= bd.Data.CoreFootprintCellCount);
                money.Deduct(money.CalculateRefund(bd.Data.cost), bd.Data.category);
                money.AddHourlyCost(bd.Data.hourlyCost, FinanceCategory.ForHourlyCost(bd.Data.category), bd.Data.category);
                EventManager.Instance?.Publish<PlacedObject>(GameEvents.Build.OnObjectPlaced, go.GetComponent<PlacedObject>());
            }
            if (_items.Count > 0) NavMeshManager.Instance?.MarkDirty();
        }
    }
}
