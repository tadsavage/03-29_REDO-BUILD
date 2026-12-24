using System.Collections;
using GameCore.Inventory;
using GameCore.Labor;
using UnityEngine;
using UnityEngine.AI;

namespace GameCore.Actors
{
    /// <summary>The Dump job (2026-12-23): fetch a rotten pallet from its rack slot, lane or the floor, and throw it out of the open dock door
    /// into the dumpster (<see cref="WasteService"/>). The pick-up halves are the ones a pallet pick uses.</summary>
    public partial class ReachTruckOperator
    {
        private const float DumpStage = 3.4f, DumpStand = 2.3f, DumpReach = 2.0f;

        private enum DumpFrom { Nowhere, Rack, Lane, Floor }

        /// <summary>Where the pallet really stands now; it may have moved since the job was made.</summary>
        private DumpFrom DumpSource(string palletId, Transform pallet, out LocationData slot, out int door, out string lane)
        {
            slot = null; door = 0; lane = null;
            if (pallet == null || !PalletLifecycleResolver.IsAtRest(pallet)) return DumpFrom.Nowhere;
            foreach (var l in LocationRegistry.All)
                if (l != null && l.PalletId == palletId && PalletStandsAt(pallet, l) && Mathf.Abs(l.WorldPosition.y - pallet.position.y) < 0.8f) { slot = l; return DumpFrom.Rack; }
            if (_inventoryService != null && _inventoryService.TryGetPalletSlot(palletId, out var at) && TryParseLaneName(at.Name, out door, out lane)
                && LaneNamingService.TryGetLaneGeometry(door, lane, out _)) return DumpFrom.Lane;
            return DumpFrom.Floor;
        }

        /// <summary>Can this job be started right now? Cancels it when the pallet no longer exists.</summary>
        private bool DumpClaimable(WorkTask t)
        {
            var link = PalletMasterLink.Find(t.PalletId);
            if (link == null || _inventoryService?.GetPallet(t.PalletId) == null) { t.Status = WorkTaskStatus.Cancelled; return false; }
            if (!WasteService.MayStart()) return false;
            var from = DumpSource(t.PalletId, link.transform, out _, out int door, out string lane);
            return from != DumpFrom.Nowhere && (from != DumpFrom.Lane || IsPalletAccessible(t.PalletId, door, lane));
        }

        private IEnumerator DumpRoutine(WorkTask task)
        {
            _carryOriginValid = false;
            string id = task.PalletId;
            var link = PalletMasterLink.Find(id);
            Transform pallet = link != null ? link.transform : null;
            var from = DumpSource(id, pallet, out var slot, out int door, out string lane);
            if (from == DumpFrom.Nowhere || !WasteService.TakesPallet())
            {
                yield return AbortRoutine(task, null, null);
                yield break;
            }

            _carryOriginPos = pallet.position; _carryOriginRot = pallet.rotation; _carryOriginValid = true;
            bool got = false;
            if (from == DumpFrom.Rack) yield return PickupFromReserve(slot.Address, pallet, r => got = r);
            else yield return DumpPickupFromGround(pallet, id, from == DumpFrom.Lane, door, lane, r => got = r);

            if (!got || pallet == null)
            {
                Debug.LogWarning($"[ReachTruckOperator] Dump {task.TaskId}: could not pick up {id} ({from}). Trying again later.");
                if (pallet != null && pallet.IsChildOf(transform)) ReleaseCarriedPalletToOrigin(pallet);
                yield return AbortRoutine(task, null, null);
                yield break;
            }
            if (from == DumpFrom.Rack)
            {
                slot.Release();
                _carrySourceAddress = slot.Address; _carrySourceSlot = slot;
            }

            var obstacle = pallet.GetComponent<NavMeshObstacle>(); if (obstacle != null) obstacle.enabled = false;
            _inventoryService?.MovePallet(id, new Vector2Int(-1, -1));
            var placed = pallet.GetComponent<PlacedObject>(); if (placed != null) placed.enabled = false;
            yield return RetractForks(_forks, _forkRestLocalZ);
            yield return LiftForks(_forks, ForkTravelHeight);
            if (from == DumpFrom.Lane && LaneNamingService.TryGetLaneGeometry(door, lane, out var geo))
            {
                yield return ReverseToPoint(transform, new Vector3(geo.ExitPoint.x, transform.position.y, geo.ExitPoint.z));
                ReleaseLaneLock();
            }
            yield return DumpDelivery(task, pallet);
        }

        private IEnumerator DumpPickupFromGround(Transform pallet, string id, bool inLane, int door, string lane, System.Action<bool> done)
        {
            Transform front = FindDeepChild(pallet, ChepAnchorFrontName), rear = FindDeepChild(pallet, ChepAnchorRearName), anchor;
            Vector3 approach;
            if (inLane)
            {
                if (!LaneNamingService.TryGetLaneGeometry(door, lane, out var geo)) { done(false); yield break; }
                anchor = PickExitFacingAnchor(front, rear, geo.DepthAxis);
                approach = new Vector3(geo.ExitPoint.x, transform.position.y, geo.ExitPoint.z);
            }
            else
            {
                anchor = front != null && (rear == null || PlanarDist(front.position, transform.position) < PlanarDist(rear.position, transform.position)) ? front : rear;
                approach = anchor != null ? anchor.position : pallet.position;
            }
            if (anchor == null || _forks == null) { done(false); yield break; }

            bool reached = false;
            yield return RtLeg(approach, "dump: to the pallet", r => reached = r);
            if (!reached || NoOperatorAboard() || pallet == null) { done(false); yield break; }
            if (inLane)
            {
                bool mine = false;
                yield return WaitForLaneEntry(door, lane, ok => mine = ok);
                if (!mine || FindExitPallet(door, lane, out _) != pallet) { done(false); yield break; }
            }

            bool got = false;
            for (int attempt = 0; attempt < 3 && !got; attempt++)
            {
                yield return DriveToPoint(transform, anchor.position);
                if (pallet == null) { done(false); yield break; }
                yield return FaceForks(transform, Flat(pallet.position - transform.position));
                yield return LiftForksToWorldY(_forks, pallet.position.y + PalletHalfHeight);
                yield return InsertToGrab(pallet, r => got = r);
            }
            if (!got || (inLane && FindExitPallet(door, lane, out _) != pallet)) { done(false); yield break; }

            Quaternion rest = pallet.rotation;
            pallet.SetParent(_palletAnchor, worldPositionStays: false);
            pallet.localPosition = new Vector3(0f, ForkBladeHeightOffset - PalletHalfHeight - _palletAnchor.localPosition.y, 0f);
            pallet.rotation = rest;
            done(true);
        }

        /// <summary>From wherever it was picked up (or a load) to the door, and out.</summary>
        private IEnumerator DumpDelivery(WorkTask task, Transform pallet)
        {
            string id = task.PalletId;
            while (!WasteService.TakeTurn(this)) yield return new WaitForSeconds(0.5f);   // another truck is throwing one out
            var dock = WasteService.Dock;
            bool ok = false;
            if (WasteService.TakesPallet() && dock != null)
            {
                Vector3 yard = WasteTruck.Out(dock), wall = dock.transform.position;
                yield return RtLeg(wall - yard * DumpStage, "dump: to the dumpster door", r => ok = r);
                if (ok && !NoOperatorAboard() && pallet != null)
                {
                    dock.SetDoorForcedOpen(true);
                    yield return DriveToPoint(transform, wall - yard * DumpStage, PrecisePlaceThreshold);
                    yield return FaceForks(transform, yard);
                    yield return new WaitForSeconds(1f);   // the door finishes opening
                    yield return ReverseToPoint(transform, wall - yard * DumpStand);
                    yield return LiftForks(_forks, _forkRestLocalY + 0.45f);
                    yield return RetractForks(_forks, _forkRestLocalZ + _forkAxisSign * DumpReach);
                }
                else ok = false;
            }
            if (!ok || pallet == null || !WasteService.TakesPallet())
            {
                Debug.LogWarning($"[ReachTruckOperator] Dump {task.TaskId}: could not get {id} into the dumpster. Putting it back.");
                WasteService.EndTurn(this);
                if (pallet != null) ReleaseCarriedPalletToOrigin(pallet);
                yield return AbortRoutine(task, id, null);
                yield break;
            }

            // Over the edge: it slides off the forks, tips forward and lands in the next free spot.
            Vector3 outward = WasteTruck.Out(dock), start = pallet.position, end = WasteService.NextSpot();
            Quaternion upright = pallet.rotation;
            Vector3 tip = Vector3.Cross(Vector3.up, outward);
            pallet.SetParent(null, worldPositionStays: true);
            Vector3 size = pallet.localScale;
            for (float t = 0f; t < 1f && pallet != null;)
            {
                t = Mathf.Min(1f, t + Time.deltaTime / 0.85f);
                Vector3 p = Vector3.Lerp(start, end, t);
                p.y = Mathf.Lerp(start.y, end.y, t * t) + Mathf.Sin(t * Mathf.PI) * 0.25f;
                pallet.SetPositionAndRotation(p, Quaternion.AngleAxis(80f * t * t, tip) * upright);
                pallet.localScale = size * Mathf.Lerp(1f, 0.75f, t * t);
                yield return null;
            }
            RotFx.Splat(end + Vector3.up * 0.4f);
            AudioManager.Play("DiceDrop");

            // The job first, then the pallet: removing a pallet's record cancels every unfinished job on it.
            var record = _inventoryService?.GetPallet(id);
            var who = _operatorSlot != null ? _operatorSlot.CurrentOperator : null;
            _workQueue.CompleteTask(task.TaskId);
            WasteService.Dumped(record);
            _inventoryService?.DestroyPallet(id);
            if (pallet != null) Destroy(pallet.gameObject);
            _carryOriginValid = false;
            Nausea.Hauled(who);

            yield return RetractForks(_forks, _forkRestLocalZ);
            yield return DriveToPoint(transform, transform.position - outward * 1.2f);   // clear of the door
            Restore();
        }
    }
}
