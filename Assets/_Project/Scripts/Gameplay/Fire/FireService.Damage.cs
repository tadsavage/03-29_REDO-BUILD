using System.Collections.Generic;
using System.Linq;
using GameCore.Actors;
using GameCore.Economy;
using GameCore.Inventory;
using GameCore.Services;
using UnityEngine;

/// <summary>
/// What a fire ruins (contents only, Mr Savage) and what is left of it: soot for the sanitation worker, a black heap where each thing stood, stock that has to
/// go in the dumpster, and a list of what can be bought back.
/// </summary>
public partial class FireService
{
    private static readonly Dictionary<BurntThing, GameObject> s_heaps = new();
    private static Material s_char;
    private static ObjDataRegistry s_registry;

    private static ObjDataRegistry Registry { get { if (s_registry == null) { var m = FindAnyObjectByType<BuildMenuUI>(); if (m != null) s_registry = m.registry; } return s_registry; } }
    private static MoneyService Money => ServiceLocator.TryGet<MoneyService>(out var m) ? m : null;

    // ── ruining ───────────────────────────────────────────────────────────────────────────────────────────

    /// <summary>The contents of a square are lost: at half time the furniture and the low pallets, at the end the ones higher up in the rack too.</summary>
    private static void Ruin(Vector2Int c, bool all)
    {
        if (s_state.OnRoof) return;
        Vector3 at = At(c);
        if (s_pallets.TryGetValue(c, out var pallets)) foreach (var p in pallets) if (p != null && (all || p.transform.position.y - at.y < 3f)) BurnPallet(p);
        var grid = SceneLookup.On(s_state.level);
        var list = grid != null ? grid.GetObjectsInCell(c) : null;
        if (list != null)
            foreach (var o in list.ToArray())
                if (o.instance != null && o.instance.activeSelf && o.data != null && !o.isBuffer && FireRules.FuelOf(o.data.id, o.data.category) > 0f) BurnThing(o.instance, o.data, grid);
        foreach (var m in MachineCondition.All) if (m != null && m.isActiveAndEnabled && SameFloor.Distance(m.transform.position, at) < 1f && SameFloor.Is(m.transform.position, at)) m.AddDamage(35f);
    }

    private static void BurnPallet(GameObject pallet)
    {
        var link = pallet.GetComponent<PalletMasterLink>();
        if (link == null || IsBurnt(link.PalletId) || PalletLifecycleResolver.IsReservedByTask(link.PalletId, out _)) return;   // somebody is coming for it: let them
        s_state.pallets.Add(link.PalletId);
        if (!SpoilageService.IsRotten(link.PalletId) && !SpoilageService.Spoil(pallet)) s_state.pallets.Remove(link.PalletId);
    }

    private static void BurnThing(GameObject go, ObjDataSO data, PlacementGrid grid)
    {
        if (go.GetComponent<PalletBuilder>() != null || go.GetComponent<OutboundPalletBuilder>() != null || go.GetComponentInParent<MHEOperatorSlot>() != null) return;   // pallets: above
        var b = go.GetComponent<BuildingData>();
        if (b == null) return;
        var room = RoomService.All.FirstOrDefault(r => r.level == grid.Level && r.pieces.Exists(p => p.id == data.id && p.Cell == b.RootCell));
        foreach (var seat in go.GetComponentsInChildren<Seat>(true)) if (seat.Occupant != null) BreakActivity.Get(seat.Occupant)?.Abort();
        if (room != null)
        {
            // A desk and its chairs are one thing: they go together.
            var group = RoomService.Group(room, room.pieces.Find(p => p.id == data.id && p.Cell == b.RootCell));
            foreach (var p in group) Remember(Registry != null ? Registry.GetByID(p.id) : data, p.Cell, p.rot, room, p.extra);
            foreach (var p in group) if (RoomService.Find(grid, p) is { } piece) foreach (var seat in piece.GetComponentsInChildren<Seat>(true)) if (seat.Occupant != null) BreakActivity.Get(seat.Occupant)?.Abort();
            RoomService.Remove(group, grid, Money);
            room.pieces.RemoveAll(group.Contains);
            RoomService.Bind(room, grid);
            RoomService.Changed();
            return;
        }
        Remember(data, b.RootCell, Mathf.RoundToInt(b.Rotation / 90f), null, false);
        var link = go.GetComponent<PalletMasterLink>();
        if (link != null && ServiceLocator.TryGet<InventoryService>(out var inv)) inv?.DestroyPallet(link.PalletId);
        var offsets = b.Offsets ?? new[] { Vector2Int.zero };
        foreach (var o in offsets) grid.RemoveStackObject(b.RootCell + o, go, data);
        go.SetActive(false);
        Destroy(go);
        foreach (var o in offsets) grid.UpdateStackPositions(b.RootCell + o);
        if (data.hourlyCost > 0) Money?.RemoveHourlyCost(data.hourlyCost, FinanceCategory.ForHourlyCost(data.category), data.category);
        NavMeshManager.Instance?.MarkDirty();
    }

    private static void Remember(ObjDataSO data, Vector2Int cell, int rot, RoomRecord room, bool extra)
    {
        if (data == null || s_state.things.Exists(t => t.Cell == cell && t.id == data.id && t.level == s_state.level && !t.cleared)) return;
        s_state.things.Add(new BurntThing { id = data.id, x = cell.x, y = cell.y, rot = rot, level = s_state.level, price = FireRules.BuyBack(data.id, data.cost), room = room != null ? room.id : "", extra = extra });
        Soot(cell);      // its remains lie here, so this square has to be swept too
    }

    /// <summary>A unit that burnt is broken; the company or our own tech repairs it, the usual way.</summary>
    private static void BreakUnit()
    {
        var u = CoolingService.Get(s_state.unit);
        if (u == null || u.Stage == CoolingStage.Broken || u.Stage == CoolingStage.Replacing) return;
        u.Stage = CoolingStage.Broken; u.finished = false; u.workMinutes = 0f;
        SystemsLogWindow.LogWarning($"Cooling unit {CoolingService.NumberOf(u)} is burnt out and has to be repaired.");
    }

    // ── soot ──────────────────────────────────────────────────────────────────────────────────────────────

    private static void Soot(Vector2Int c)
    {
        if (s_state.OnRoof) return;
        var m = s_state.mess >= 0 ? MessService.Get(s_state.mess) : null;
        if (m == null) { m = MessService.Soot(c, s_state.level, s_state.where); s_state.mess = m.id; }
        else MessService.AddCell(m, c);
    }

    /// <summary>Is this the floor of the fire that is still burning? Nobody mops there yet.</summary>
    public static bool StillBurning(Mess m) => s_state.burning && m != null && m.id == s_state.mess;

    /// <summary>A sooty square was mopped (or its mess is gone): the remains on it go too.</summary>
    public static void Swept(int level, Vector2Int c) { foreach (var t in s_state.things) if (!t.cleared && t.level == level && t.Cell == c) t.cleared = true; }

    // ── remains ───────────────────────────────────────────────────────────────────────────────────────────

    private static void ClearHeaps() { foreach (var h in s_heaps.Values) if (h != null) Destroy(h); s_heaps.Clear(); }

    private static void ShowHeaps()
    {
        if (s_state.things.Count == 0 && s_heaps.Count == 0) return;
        foreach (var t in s_heaps.Keys.ToArray()) if (t.cleared || !s_state.things.Contains(t)) { if (s_heaps[t] != null) Destroy(s_heaps[t]); s_heaps.Remove(t); }
        foreach (var t in s_state.things) if (!t.cleared && !s_heaps.ContainsKey(t)) s_heaps[t] = Heap(t);
    }

    /// <summary>The thing itself, black, sunk in and crooked.</summary>
    private static GameObject Heap(BurntThing t)
    {
        var data = Registry != null ? Registry.GetByID(t.id) : null;
        var go = new GameObject("Burnt " + (data != null ? data.objName : "thing"));
        CoolingUnit.NotFloor(go);
        if (data == null || data.prefab == null) return go;
        if (s_char == null) { s_char = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "Charred" }; s_char.SetColor("_BaseColor", new Color(0.125f, 0.112f, 0.10f)); s_char.SetFloat("_Smoothness", 0.12f); }
        var rng = new System.Random(t.x * 73 + t.y * 977 + t.id);
        float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        go.transform.SetPositionAndRotation(MessService.Center(t.Cell, t.level), Quaternion.Euler(R(-7f, 7f), t.rot * 90f + R(-9f, 9f), R(-7f, 7f)));
        var lossy = data.prefab.transform.worldToLocalMatrix;
        foreach (var mf in data.prefab.GetComponentsInChildren<MeshFilter>())
        {
            var mr = mf.GetComponent<MeshRenderer>();
            if (mf.sharedMesh == null || mr == null || !mr.enabled) continue;
            var part = new GameObject(mf.name, typeof(MeshFilter), typeof(MeshRenderer));
            part.transform.SetParent(go.transform, false);
            var m = lossy * mf.transform.localToWorldMatrix;
            part.transform.localPosition = m.GetColumn(3); part.transform.localRotation = m.rotation; part.transform.localScale = m.lossyScale;
            part.GetComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
            part.GetComponent<MeshRenderer>().sharedMaterials = Enumerable.Repeat(s_char, mf.sharedMesh.subMeshCount).ToArray();
        }
        go.transform.localScale = new Vector3(1.03f, R(0.42f, 0.6f), 1.03f);
        return go;
    }

    /// <summary>Remains upstairs, for FloorView.</summary>
    public static IEnumerable<GameObject> DrawnUpstairs() { foreach (var (t, h) in s_heaps) if (t.level == 1 && h != null) yield return h; }

    // ── buying it back ────────────────────────────────────────────────────────────────────────────────────

    /// <summary>What burnt, is swept up, and can be bought again.</summary>
    public static List<BurntThing> Lost()
    {
        if (!s_state.burning) foreach (var t in s_state.things) if (!t.cleared && !MessService.All.Any(m => m.IsSoot && m.level == t.level && m.cells.Contains(t.Cell))) t.cleared = true;
        s_state.things.RemoveAll(t => t.cleared && (t.room != "" && RoomService.Get(t.room) == null || t.price <= 0));
        return s_state.things.FindAll(t => t.cleared);
    }

    public static bool AllSwept => !s_state.things.Exists(t => !t.cleared);

    public static void Forget() => s_state.things.RemoveAll(t => t.cleared);

    public static int LostPrice() => Lost().Sum(t => t.price);

    /// <summary>All of it back where it stood. Squares that hold something else by now are skipped, and not paid.</summary>
    public static bool BuyBack()
    {
        var money = Money; var lost = Lost();
        if (money == null || Registry == null || lost.Count == 0 || !money.CanAfford(LostPrice())) return false;
        int paid = 0, skipped = 0;
        foreach (var level in new[] { 0, 1 })
        {
            var grid = SceneLookup.On(level); var finalizer = SceneLookup.Finalizer(level);
            if (grid == null || finalizer == null) continue;
            var rooms = new HashSet<RoomRecord>();
            foreach (var t in lost.Where(x => x.level == level))
            {
                var data = Registry.GetByID(t.id); var room = t.room != "" ? RoomService.Get(t.room) : null;
                if (data == null || !Free(grid, t, data)) { skipped++; continue; }
                var piece = new RoomRecord.Piece(t.id, t.x, t.y, t.rot, t.extra);
                if (RoomService.Place(new[] { piece }, grid, finalizer, money, Registry).Count == 0) { skipped++; continue; }
                if (room != null) { room.pieces.Add(piece); rooms.Add(room); }
                paid += t.price;
            }
            foreach (var r in rooms) RoomService.Bind(r, grid);
        }
        Forget();
        if (paid > 0) money.Deduct(paid, "Office Furniture");
        RoomService.Changed();
        FindAnyObjectByType<PlacementStateMachine>()?.History?.Clear();
        SystemsLogWindow.Log($"New things for what burnt, ${paid:N0}.{(skipped > 0 ? $" {skipped} did not fit any more." : "")}");
        return true;
    }

    private static bool Free(PlacementGrid grid, BurntThing t, ObjDataSO data)
    {
        foreach (var o in data.GetFootprintOffsets(t.rot * 90f))
        {
            var list = grid.GetObjectsInCell(t.Cell + o);
            if (list == null) return false;
            bool flat = t.id == RoomRules.RugId || t.id == RoomRules.BoardId;
            foreach (var x in list)
                if (!flat && x.data != null && !x.isBuffer && x.instance != null && x.instance.activeSelf && x.data.id != RoomRules.RugId && x.data.id != RoomRules.BoardId && MachineClearance.IsSolidData(x.data)) return false;
        }
        return true;
    }
}
