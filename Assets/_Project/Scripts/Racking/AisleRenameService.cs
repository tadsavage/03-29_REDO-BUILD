using TMPro;
using UnityEngine;
using GameCore.Inventory;
using GameCore.Labor;
using GameCore.Services;

/// <summary>
/// Applies an aisle rename/reconfigure (new aisle number and/or new per-level Pick/Reserve scheme)
/// submitted from RackSetupUI's EDIT mode to every LIVE rack already tagged with the old aisle
/// number — including racks currently holding pallets. Re-derives each slot's address exactly the
/// way AisleInitializer's initial commit does (same bay number + LocationNameGenerator.LevelChar
/// formula, just with the new aisle number / designations), then migrates every piece of
/// address-keyed state that would otherwise go stale:
///   - LocationStatusRegistry (the actual source of truth PutawayLogic queries)
///   - SlotAssignmentService (SKU -> pick-slot address)
///   - the physical pallets' own PalletData.LocationName
///   - any Work Queue task still referencing the old address (Putaway/Replenish/PalletPick)
///
/// A slot that flips from Pick to Reserve simply drops its SlotAssignmentService entry — the SKU
/// that lived there surfaces through the existing "no pick slot assigned" warnings
/// (SchedulerPanel/ContractsPanel/WorldHoverPopupUI) until a manager reassigns it. Bay numbers,
/// travel direction, and aisle-facing are never touched — those are geometry-derived and settled
/// at first commit; only the human-readable address (and, incidentally, Pick/Reserve identity)
/// ever changes on a rename.
/// </summary>
public static class AisleRenameService
{
    /// <summary>Renames every live rack slot tagged with <paramref name="oldAisle"/> to
    /// <paramref name="newAisle"/>, re-deriving each level's Pick/Reserve char from
    /// <paramref name="newDesignations"/>. Returns the number of slot addresses actually changed.</summary>
    public static int Rename(int oldAisle, int newAisle, string[] newDesignations)
    {
        // Collect every old -> new move first and apply them in ONE batch (RackAddressMigration).
        // Moving slot by slot broke a Pick/Reserve change inside one aisle: level 1 "1" -> "A" wrote
        // onto the key level 2 still held ("A" -> "B"), so level 2 then carried level 1's records.
        var renames = new System.Collections.Generic.Dictionary<string, string>();
        var slotByOld = new System.Collections.Generic.Dictionary<string, LocationData>();

        foreach (var po in PlacedObjectRegistry.GetSnapshot())
        {
            if (po == null || !po.isRackLive) continue;
            if (po.data == null || po.data.category != "Racking") continue;
            if (po.rackAisle != oldAisle) continue;

            string newLevelChar = LocationNameGenerator.LevelChar(po.rackLevelIndex, newDesignations);

            // Touch every label (front AND rear) like AisleInitializer.SetRackLabels does — only the
            // currently-ACTIVE face is tracked by any registry, but keeping both faces' text in sync
            // means a later face-flip (ConfigureFaces) never uncovers a stale address.
            foreach (var tmp in po.GetComponentsInChildren<TextMeshPro>(true))
            {
                string oldAddress = tmp.text;
                if (string.IsNullOrEmpty(oldAddress)) continue;

                string positionDigit = oldAddress.Substring(oldAddress.Length - 1);
                string newAddress = $"{newAisle:D2}-{po.rackBay:D2}-{newLevelChar}{positionDigit}";

                tmp.text = newAddress;
                var location = tmp.transform.parent != null ? tmp.transform.parent.Find(oldAddress) : null;
                if (location != null) location.name = newAddress;
                if (newAddress == oldAddress) continue;
                if (!tmp.gameObject.activeInHierarchy) continue; // hidden face carries no real state

                renames[oldAddress] = newAddress;
                if (LocationRegistry.TryGet(oldAddress, out var slot) && slot != null)
                    slotByOld[oldAddress] = slot;
            }

            po.rackAisle = newAisle;
            po.rackLevelChar = newLevelChar;
        }

        // Status, pick faces, the pallets' own location names and Work Queue tasks move together; a
        // slot that stops being Pick drops its SKU (flagged by the "no pick slot assigned" warnings).
        // Also forces LocationRegistry / SlotRegistry to rebuild now.
        RackAddressMigration.ApplyBatch(renames, slotByOld);
        return renames.Count;
    }
}
