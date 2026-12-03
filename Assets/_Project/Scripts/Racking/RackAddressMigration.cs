using System.Collections.Generic;
using UnityEngine;
using GameCore.Inventory;
using GameCore.Labor;
using GameCore.Services;

/// <summary>
/// Moves every piece of address-keyed slot state from old rack addresses to new ones in ONE batch, for a renumber
/// INSIDE an aisle (AisleInitializer.RenumberAisle, when a rack is prepended at the low-bay end of a live aisle).
///
/// Why a batch and not AisleRenameService's slot-by-slot move: inside one aisle the old and new names overlap
/// (bay 12 becomes 14 while bay 14 becomes 16), so moving one slot at a time would write 12's stock onto 14's key and
/// then carry it on to 16. Here everything is read first, every old key is cleared, then every new key is written.
///
/// Block 24 (2026-12-02): a rack placed mid-block at the low end of aisle 01 renumbered every bay, but the slot status,
/// pick faces and tasks stayed on the OLD names. Ten real pallets read "Occupied but no pallet standing there" and were
/// released, and the next putaway to "01-14-C0" was seated on a slot that already held a pallet (OVERLAP at 01-12-A0).
///
/// In-flight work (a reach truck already carrying a pallet to a slot) must hold the slot OBJECT, not its name: the
/// LocationData stays with the physical slot and is renamed here, so <c>slot.Address</c> is always current
/// (ReachTruckOperator.SlotName).
/// </summary>
public static class RackAddressMigration
{
    /// <summary>Applies one simultaneous rename. <paramref name="map"/> is old address -> new address (identity entries are
    /// ignored); <paramref name="slotByOld"/> is each old address's LocationData (contents stay on the same slot object).
    /// Returns how many addresses moved.</summary>
    public static int ApplyBatch(Dictionary<string, string> map, Dictionary<string, LocationData> slotByOld)
    {
        var moves = new Dictionary<string, string>();
        foreach (var kv in map)
            if (!string.IsNullOrEmpty(kv.Key) && !string.IsNullOrEmpty(kv.Value) && kv.Key != kv.Value)
                moves[kv.Key] = kv.Value;
        if (moves.Count == 0) return 0;

        // 1. Read everything under the old names.
        var status = new Dictionary<string, LocationStatus>();
        var sku = new Dictionary<string, string>();
        foreach (var old in moves.Keys)
        {
            status[old] = LocationStatusRegistry.Get(old);
            string s = SlotAssignmentService.GetSku(old);
            if (!string.IsNullOrEmpty(s)) sku[old] = s;
        }

        // 2. Clear every old name.
        foreach (var old in moves.Keys)
        {
            LocationStatusRegistry.Release(old);
            SlotAssignmentService.Clear(old);
        }

        // 3. Write every new name.
        foreach (var kv in moves)
        {
            string old = kv.Key, now = kv.Value;
            if (status[old] != LocationStatus.Available) LocationStatusRegistry.Set(now, status[old]);
            bool isPickNow = IsPickAddress(now);
            if (sku.TryGetValue(old, out var s) && isPickNow) SlotAssignmentService.Assign(now, s);

            LocationData slot = null;
            slotByOld?.TryGetValue(old, out slot);
            if (slot != null)
            {
                slot.Initialize(now, isPickNow ? LocationType.Pick : LocationType.Reserve);
                if (!string.IsNullOrEmpty(slot.PalletId))
                {
                    var link = PalletMasterLink.Find(slot.PalletId);
                    var pd = link != null ? link.GetComponent<PalletData>() : null;
                    if (pd != null) pd.SetLocation(pd.CurrentLocation, now);
                }
            }
        }

        // 4. Work Queue tasks (Putaway destination, Replenish source/destination, PalletPick source). Through a temporary
        //    name so a task already moved from 12 to 14 is not then moved on to 16 by the 14 -> 16 pair.
        if (ServiceLocator.TryGet<WorkQueueSystem>(out var wq) && wq != null)
        {
            const string tmp = "\u0001mig:";
            foreach (var task in wq.Tasks)
            {
                foreach (var kv in moves) task.RenameLocationReferences(kv.Key, tmp + kv.Value);
                foreach (var kv in moves) task.RenameLocationReferences(tmp + kv.Value, kv.Value);
            }
        }

        LocationRegistry.ForceRecompute();
        SlotRegistry.ForceRecompute();
        Debug.Log($"[RackAddressMigration] Moved slot status, stock, pick faces and tasks of {moves.Count} rack address(es) to their new names.");
        return moves.Count;
    }

    // Same rule as SlotRegistry.TryParseAddress: only level "0" is a pick slot.
    private static bool IsPickAddress(string address)
    {
        var parts = address.Split('-');
        return parts.Length == 3 && parts[2].Length == 2 && parts[2][0] == '0';
    }
}
