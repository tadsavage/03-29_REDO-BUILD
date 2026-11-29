using System.Collections.Generic;
using UnityEngine;
using GameCore.Inventory;
using GameCore.Services;

namespace GameCore.Persistence
{
    /// <summary>
    /// SAVE-LOAD SELF-HEAL (Tad, 2026-11-28: leftovers from a loaded save are real bugs). A save can carry two pallets standing in the SAME spot
    /// (the Slot 7 file had two racked pallets at exactly (-40.46, 3.11, 48.31): the overlap every HAL block reported at its start). Whatever
    /// double-booked the slot in an earlier session, a loaded game should never start with it. After the lanes exist, any two real-SKU pallets
    /// within 0.45 m of each other horizontally and 0.3 m vertically are separated: the pallet the rack slot names stays, the other is seated in the
    /// first free lane slot (<see cref="MHEOperatorPersistenceService.SetDownCarriedInLane"/>), where the normal putaway scan finds it.
    /// Empty chep pallets (no SKU) are skipped: they stack on purpose, 0.16 m apart.
    /// </summary>
    public static class PalletOverlapRepair
    {
        private const float SameSpotXZ = 0.45f;
        private const float SameSpotY = 0.3f;

        public static int Run()
        {
            if (!ServiceLocator.TryGet<InventoryService>(out var inv) || inv == null) return 0;

            var items = new List<(PalletMasterLink link, PalletMasterRecord rec)>();
            foreach (var link in PalletMasterLink.All)
            {
                if (link == null || !link.isActiveAndEnabled) continue;
                var rec = inv.GetPallet(link.PalletId);
                if (rec == null || inv.GetSkuData(rec.SkuId) == null) continue;
                items.Add((link, rec));
            }

            int moved = 0;
            var gone = new HashSet<string>();
            for (int i = 0; i < items.Count; i++)
            {
                if (gone.Contains(items[i].rec.PalletId)) continue;
                for (int j = i + 1; j < items.Count; j++)
                {
                    if (gone.Contains(items[j].rec.PalletId)) continue;
                    Vector3 a = items[i].link.transform.position, b = items[j].link.transform.position;
                    float dx = a.x - b.x, dz = a.z - b.z;
                    if (dx * dx + dz * dz > SameSpotXZ * SameSpotXZ || Mathf.Abs(a.y - b.y) > SameSpotY) continue;

                    // The slot's own record decides who stays; with no slot data, the first one stays.
                    string named = PalletNamedBySlotAt(a);
                    int mover = named == items[j].rec.PalletId ? i : j;
                    var m = items[mover];
                    if (MHEOperatorPersistenceService.SetDownCarriedInLane(inv, m.link.gameObject, m.rec, null, m.link.GetComponent<PlacedObject>()))
                    {
                        gone.Add(m.rec.PalletId);
                        moved++;
                        Debug.LogWarning($"[PalletOverlapRepair] Two pallets were saved in the same spot ({a.x:0.0}, {a.y:0.0}, {a.z:0.0}) - moved pallet {m.rec.PalletId} ({m.rec.Quantity} of {m.rec.SkuId}) into lane {m.rec.StagingLaneId}.");
                        if (mover == i) break;   // the first pallet left: nothing more to compare it with
                    }
                }
            }
            return moved;
        }

        private static string PalletNamedBySlotAt(Vector3 p)
        {
            foreach (var loc in LocationRegistry.All)
            {
                if (loc == null || string.IsNullOrEmpty(loc.PalletId)) continue;
                Vector3 lp = loc.transform.position;
                float dx = lp.x - p.x, dz = lp.z - p.z;
                if (dx * dx + dz * dz <= 0.9f * 0.9f && Mathf.Abs(lp.y - p.y) <= 0.8f) return loc.PalletId;
            }
            return null;
        }
    }
}
