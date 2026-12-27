using UnityEngine;
using UnityEngine.AI;
using GameCore.Services;
using GameCore.Labor;
using GameCore.Inventory;

namespace GameCore.Actors
{
    /// <summary>
    /// Drives the "Go Receive Inbound" assignment for a dynamically-assigned employee — there is no
    /// dedicated Receiver prefab (RF gun + clipboard are equipped/unequipped by ReceivingEquipmentService
    /// instead). Added by EmployeeAssignmentService when an employee is assigned ReceiveInbound, removed
    /// when reassigned elsewhere.
    ///
    /// While idle, polls WorkQueueSystem for a Receive task once per second. On claiming one, walks the
    /// employee to the pallet via AiNavigation.SeekPosition (NOT a second NavMeshAgent — see that
    /// method's comment) and hands off to ReceiverReceivingWorkflow for the animation/fill-bar/data
    /// portion once arrived. Returns to normal patrol between tasks and whenever none are available —
    /// per design this employee stays assigned and keeps polling even with an empty queue.
    /// </summary>
    public class ReceivingTaskDriver : MonoBehaviour
    {
        private const float TaskPollInterval = 1f;

        // Sides are the pallet's own LOCAL right/left, not a hardcoded world axis — pallets are now
        // rotated to match each dock's lane direction (see TrailerOffloadController.DropPallet), and
        // docks can face either world axis depending on which wall they're on. A fixed Vector3.right/
        // left only happened to line up with "beside" the pallet at docks whose lane runs one
        // particular way; at the other orientation it landed the receiver in front of/behind it,
        // in the dock stocker's fork path. Local right/left is always perpendicular to the pallet's
        // own facing, regardless of which way that dock's lane runs.
        private const float StandoffDistance = 1.75f; // offset from the pallet's pivot, per Tad
        private const float NavSampleRadius = 1f;

        // How long to idle near the dock waiting for the next pallet before giving up and
        // resuming normal patrol — a safety valve in case MoreReceivingWorkExpected() guesses
        // wrong (e.g. the truck that looked docked departs without producing another task).
        private const float MaxHoldDuration = 20f;

        private AiNavigation _nav;
        private ReceiverReceivingWorkflow _workflow;
        private WorkQueueSystem _workQueue;
        private int _agentAreaMask = NavMesh.AllAreas;
        private int _agentTypeId;

        private float _pollTimer;
        private bool _taskInProgress;
        private EmployeeIdentity _identity;

        /// <summary>Between pallets (BreakService waits for this).</summary>
        public bool IsIdle => !_taskInProgress && (_workflow == null || !_workflow.IsBusy);

        /// <summary>How long _taskInProgress may disagree with the workflow's real state before the
        /// watchdog in Update() treats it as a stuck flag and recovers. Generous enough to cover the
        /// legitimate window between claiming a task and the workflow actually starting (the receiver
        /// still has to walk to the pallet first).</summary>
        private const float StuckFlagTimeout = 12f;
        private float _stuckFlagSeconds;

        /// <summary>
        /// The task claimed by the most recent TryClaimNextReceiveTask, held until the workflow
        /// reports it done.
        ///
        /// Exists so the deadlock watchdog can HAND THE TASK BACK. Before this the driver kept no
        /// reference to what it had claimed — the task went straight into a lambda — so recovering
        /// from a stuck flag un-wedged the employee and silently orphaned the work: the task stayed
        /// Assigned to her forever while she stood idle, and GetPendingTasksForRole only ever returns
        /// Available, so she could never see it again. Observed live: two Receive tasks Assigned for
        /// 250s with _taskInProgress=false and the workflow Idle.
        /// </summary>
        private WorkTask _claimedTask;
        private bool _holdingNearDock;
        /// <summary>Standing by at the dock: a truck there still has pallets to come.</summary>
        public bool WaitingAtDock => _holdingNearDock;
        private float _holdTimer;

        // The lane (door+letter, e.g. "1A") this receiver is currently working through. Sticky across
        // claims so a lane empties from its EXIT end inward (position 6, then 5, 4, 3, 2, 1) instead of
        // whichever pallet happens to be nearest — set the first time a lane is picked, cleared once
        // that lane has no pending Receive tasks left, per Tad's spec.
        private string _currentLaneKey;

        private void Awake()
        {
            _nav = GetComponent<AiNavigation>();
            _workflow = GetComponent<ReceiverReceivingWorkflow>();
            if (_workflow == null)
                _workflow = gameObject.AddComponent<ReceiverReceivingWorkflow>();

            var agent = GetComponent<NavMeshAgent>();
            if (agent != null) { _agentAreaMask = agent.areaMask; _agentTypeId = agent.agentTypeID; }

            _workflow.OnWorkflowComplete += HandleWorkflowComplete;
            _workflow.OnWorkflowCancelled += HandleWorkflowCancelled;
            ServiceLocator.TryGet(out _workQueue);
        }

        private void OnDestroy()
        {
            if (_workflow != null)
            {
                _workflow.OnWorkflowComplete -= HandleWorkflowComplete;
                _workflow.OnWorkflowCancelled -= HandleWorkflowCancelled;
            }

            // A receiver who is fired, or wiped by a scene clear, must not take her claim with her.
            // Without this the task stays Assigned to an employee who no longer exists — unclaimable
            // by anyone, and invisible to every other receiver.
            ReleaseClaimedTask("receiver removed");
        }

        private void Update()
        {
            if (_nav == null) return;

            // ── Deadlock watchdog (self-healing) ──────────────────────────────────────────────────
            // _taskInProgress is cleared by HandleWorkflowComplete, which relies on the workflow's
            // OnWorkflowComplete event landing. If that event is ever missed — the workflow returns
            // to Idle by some other path, the subscription isn't live at that instant, or the seek
            // callback that starts it never fires — this flag sticks TRUE forever. Update() then
            // returns on the very first line every frame: the receiver never claims another task,
            // never patrols, and AiNavigation's taskBusy stays set so it won't re-dispatch her
            // either. Observed live: a Receiver stood motionless inside a rack indefinitely with
            // _taskInProgress=true while her workflow read Idle with no current task.
            //
            // So verify the flag against the workflow's real state rather than trusting it.
            // A receiver still WALKING to the pallet has the flag set and an idle workflow by design (the workflow only starts on
            // arrival), and a long walk takes longer than the timeout at higher game speeds. Only count the time once the walk is over
            // (block 11: this misfired ~25 times per receiver, cancelling every long approach and restarting it).
            if (_taskInProgress && _workflow != null && !_workflow.IsBusy && !_nav.IsSeekingTask)
            {
                _stuckFlagSeconds += Time.deltaTime;
                if (_stuckFlagSeconds >= StuckFlagTimeout)
                {
                    Debug.LogWarning($"[ReceivingTaskDriver] {name}: task flagged in-progress but the " +
                        $"workflow is Idle — clearing the stale flag and resuming (deadlock recovered).");
                    _stuckFlagSeconds = 0f;
                    // Release the claim BEFORE clearing the flag. Recovering the employee without
                    // giving the task back just moves the deadlock from her to the queue: she goes
                    // back to polling, the task stays Assigned, and GetPendingTasksForRole (Available
                    // only) can never show it to her again. That is the exact state this was found in.
                    ReleaseClaimedTask("receiver deadlock recovery");
                    _taskInProgress = false;
                    _holdingNearDock = false;
                    _nav.SetTaskBusy(false);
                    _nav.Patrol();
                }
            }
            else
            {
                _stuckFlagSeconds = 0f;
            }

            if (_taskInProgress) return;
            if (BreakService.IsOnBreak(_identity ??= GetComponent<EmployeeIdentity>())) return;   // break called: no new work, no patrol

            if (_holdingNearDock)
            {
                _holdTimer += Time.deltaTime;
                if (_holdTimer >= MaxHoldDuration)
                {
                    // Nothing showed up in time — whatever we thought was still docked must have
                    // left without producing another task. Stop blocking patrol indefinitely.
                    _holdingNearDock = false;
                    _nav.SetTaskBusy(false);
                    _nav.Patrol();
                }
            }

            if (_workQueue == null)
            {
                ServiceLocator.TryGet(out _workQueue);
                if (_workQueue == null) return;
            }

            _pollTimer -= Time.deltaTime;
            if (_pollTimer > 0f) return;
            _pollTimer = TaskPollInterval;

            if (!TryClaimNextReceiveTask(out var task, out var palletTransform))
                return;

            HangoutService.StopFor(_identity);
            _holdingNearDock = false;
            _taskInProgress = true;
            _claimedTask = task;
            _nav.SetTaskBusy(true);
            var standPosition = GetStandPosition(palletTransform, out _standRange);
            // The workflow only starts inside this arrival callback, so every way a seek can fail to
            // arrive — AiNavigation.SeekPosition silently no-oping on an already-set _seekingTask, a
            // NavMesh rebake knocking the agent off mid-leg, patrol hijacking the destination — leaves
            // the task claimed with nothing running. That is what the watchdog above now cleans up.
            //
            // CancelSeekPosition() first: SeekPosition's own guard (`if (_seekingTask) return;`) is a
            // silent no-op when a stale seek is still flagged from a previous claim/rebake — no
            // destination is (re)issued and the arrival callback never fires, so the employee just
            // keeps doing whatever AiNavigation was already doing (reads as "still patrolling") until
            // whatever set the stale flag eventually resolves on its own. Same fix already applied to
            // ReachTruckOperator/TrailerOffloadController for the identical landmine — this call site
            // never got it.
            _nav.CancelSeekPosition();
            _nav.SeekPosition(standPosition, () => OnArrivedAtStandPosition(task, palletTransform, 0));
        }

        // The stand position is snapped onto the NavMesh (up to NavSampleRadius away from the ideal spot) and SeekPosition reports
        // arrival within about a metre of it, so a receiver can legitimately "arrive" 3-3.6 m from the pallet. The workflow refuses
        // anything past MaxReceivingDistance; before, that cancelled the task, put it back in the queue and the same receiver
        // re-claimed it straight away, over and over (block 8: 100+ times, which starved receiving and with it putaway and
        // shipping). Now the receiver walks the last stretch itself, and only after two tries is the range relaxed a little.
        private const int MaxApproachRetries = 2;
        private const float RelaxedReceivingDistance = 4.5f;

        // The receive range for the current claim: how far the chosen stand spot really is from the pallet, plus slack for the
        // NavMesh arrival tolerance (2026-11-26). A pallet deep in a lane is received from the lane's open end, which can be several
        // slots away (exit-first order leaves the outer pallets standing until a reach truck puts them away). Never less than the
        // workflow's 3 m, never more than ReceivingRangeCap: "receiving from a mile away" is still a bug (Tad).
        private float _standRange = ReceiverReceivingWorkflow.MaxReceivingDistance;
        private const float StandRangeSlack = 1.25f;
        private const float ReceivingRangeCap = 6f;

        private void OnArrivedAtStandPosition(WorkTask task, Transform palletTransform, int attempt)
        {
            if (_workflow == null) return;
            if (palletTransform == null) { _workflow.BeginReceivingAt(task, palletTransform); return; }

            Vector3 toPallet = palletTransform.position - transform.position; toPallet.y = 0f;
            if (toPallet.magnitude <= _standRange)
            {
                _workflow.BeginReceivingAt(task, palletTransform, _standRange);
                return;
            }

            if (attempt < MaxApproachRetries)
            {
                // Arrived short of the stand spot (or the lane changed under us): choose it again and walk there. The old retry aimed at
                // a point 1.5 m from the pallet "on the receiver's side", which inside a staging lane is the NEXT lane cell - exactly
                // where the dock stocker drops the next pallet, so the receiver got boxed in (four walk-outs in one run, 2026-11-26).
                Vector3 stand = GetStandPosition(palletTransform, out _standRange);
                _nav.CancelSeekPosition();
                _nav.SeekPosition(stand, () => OnArrivedAtStandPosition(task, palletTransform, attempt + 1));
                return;
            }

            // Out of tries: accept a slightly larger range rather than looping forever (still refused if the receiver is far off).
            _workflow.BeginReceivingAt(task, palletTransform, Mathf.Max(RelaxedReceivingDistance, _standRange));
        }

        /// <summary>
        /// Claims the next pending Receive task using exit-first, lane-sticky ordering (per Tad's
        /// spec): stay in the lane already being worked and always take its EXIT-most (highest slot
        /// number) pallet, so a six-position lane empties 6, 5, 4, 3, 2, 1 rather than in whatever
        /// order tasks happen to be sitting in the queue. Only once the current lane has nothing
        /// pending left does it pick a new lane — whichever one's own exit-most pallet is nearest to
        /// this receiver — so it naturally moves to another door once its current one is drained.
        /// Skips (and lets the normal cleanup path handle) any task whose physical pallet is gone.
        /// </summary>
        private bool TryClaimNextReceiveTask(out WorkTask task, out Transform palletTransform)
        {
            task = null;
            palletTransform = null;

            var pending = _workQueue.GetPendingTasksForRole(EmployeeRole.Receiver);
            if (pending.Count == 0) return false;

            // Resolve each candidate's physical pallet + lane slot up front. Same self-healing the
            // old nearest-task claim did: a task whose physical pallet is gone gets completed here
            // instead of piling up in the pending list forever.
            var candidateTasks = new System.Collections.Generic.List<WorkTask>();
            var candidateTransforms = new System.Collections.Generic.List<Transform>();
            var candidateSlots = new System.Collections.Generic.List<LaneNamingService.LaneSlot>();
            var candidateHasSlot = new System.Collections.Generic.List<bool>();
            System.Collections.Generic.List<WorkTask> orphaned = null;

            foreach (var candidate in pending)
            {
                var link = PalletMasterLink.Find(candidate.PalletId);
                if (link == null)
                {
                    (orphaned ??= new System.Collections.Generic.List<WorkTask>()).Add(candidate);
                    continue;
                }

                // Deep lane pallet that cannot be reached within the receive cap yet: leave it for after the outer pallets go.
                if (StandTooFar(link.transform))
                {
                    if (s_deferredLogged.Add(candidate.PalletId))
                        Debug.Log($"[ReceivingTaskDriver] Pallet {candidate.PalletId} is too deep in its lane to receive from the lane mouth yet - waiting for the pallets in front of it to be put away.");
                    continue;
                }

                var po = link.GetComponent<PlacedObject>();
                LaneNamingService.LaneSlot slot = default;
                bool hasSlot = po != null && po.enabled
                               && LaneNamingService.TryGetSlot(new Vector2Int(po.gridX, po.gridY), out slot);

                candidateTasks.Add(candidate);
                candidateTransforms.Add(link.transform);
                candidateSlots.Add(slot);
                candidateHasSlot.Add(hasSlot);
            }

            if (orphaned != null)
            {
                foreach (var stale in orphaned)
                {
                    Debug.LogWarning($"[ReceivingTaskDriver] Pending Receive task for pallet {stale.PalletId} has no physical pallet — completing without receiving.");
                    ReceivingService.CompleteReceiveTask(stale.TaskId);
                }
            }

            if (candidateTasks.Count == 0) return false;

            int bestIndex = -1;

            // 1. Stay in the lane already being worked, if it still has a pending pallet — always the
            //    highest slot number (exit-most) among them.
            if (_currentLaneKey != null)
            {
                for (int i = 0; i < candidateTasks.Count; i++)
                {
                    if (!candidateHasSlot[i] || LaneKey(candidateSlots[i]) != _currentLaneKey) continue;
                    if (bestIndex < 0 || candidateSlots[i].Slot > candidateSlots[bestIndex].Slot) bestIndex = i;
                }
            }

            // 2. Sticky lane is drained (or none chosen yet) — pick whichever lane's own exit-most
            //    pallet is nearest to this receiver, then take THAT lane's exit-most task. Candidates
            //    with no resolvable lane slot (shouldn't normally happen for staged pallets) fall back
            //    to competing on raw nearest-distance, same as every other frontier candidate.
            if (bestIndex < 0)
            {
                Vector3 myPos = transform.position;

                // Per-lane frontier: index of the highest-slot candidate seen so far, keyed by lane.
                var frontierKeys = new System.Collections.Generic.List<string>();
                var frontierIndex = new System.Collections.Generic.List<int>();

                for (int i = 0; i < candidateTasks.Count; i++)
                {
                    if (!candidateHasSlot[i]) continue;
                    string key = LaneKey(candidateSlots[i]);
                    int existing = frontierKeys.IndexOf(key);
                    if (existing < 0)
                    {
                        frontierKeys.Add(key);
                        frontierIndex.Add(i);
                    }
                    else if (candidateSlots[i].Slot > candidateSlots[frontierIndex[existing]].Slot)
                    {
                        frontierIndex[existing] = i;
                    }
                }

                float bestSqr = float.PositiveInfinity;
                string bestKey = null;
                for (int f = 0; f < frontierIndex.Count; f++)
                {
                    int i = frontierIndex[f];
                    float sqr = (candidateTransforms[i].position - myPos).sqrMagnitude;
                    if (sqr < bestSqr) { bestSqr = sqr; bestIndex = i; bestKey = frontierKeys[f]; }
                }

                // Fallback: any candidate with no resolvable lane slot competes on raw distance too.
                for (int i = 0; i < candidateTasks.Count; i++)
                {
                    if (candidateHasSlot[i]) continue;
                    float sqr = (candidateTransforms[i].position - myPos).sqrMagnitude;
                    if (sqr < bestSqr) { bestSqr = sqr; bestIndex = i; bestKey = null; }
                }

                if (bestIndex >= 0) _currentLaneKey = bestKey;
            }

            if (bestIndex < 0) return false;

            var identity = GetComponent<EmployeeIdentity>();
            string guid = identity?.Record?.employeeGuid;
            if (string.IsNullOrEmpty(guid)) return false;

            if (!_workQueue.TryClaimSpecificTask(candidateTasks[bestIndex], guid)) return false; // lost a race

            task = candidateTasks[bestIndex];
            palletTransform = candidateTransforms[bestIndex];
            return true;
        }

        private static string LaneKey(LaneNamingService.LaneSlot slot) => $"{slot.DoorNumber}{slot.Lane}";

        /// <summary>
        /// Hands a claimed-but-unworked task back to the queue as Available so someone can pick it up
        /// again. No-op if nothing is claimed, or if the task already finished normally.
        ///
        /// Deliberately clears AssignedToEmployeeGuid too: a task left pointing at an employee who
        /// isn't working it is what resume-on-load logic reads as "mine, in progress", which would
        /// re-strand it after a save/load rather than letting anyone claim it fresh.
        /// </summary>
        private void ReleaseClaimedTask(string why)
        {
            if (_claimedTask == null) return;

            if (_claimedTask.Status == WorkTaskStatus.Assigned)
            {
                _claimedTask.Status = WorkTaskStatus.Available;
                _claimedTask.AssignedToEmployeeGuid = null;
                Debug.LogWarning($"[ReceivingTaskDriver] {name}: released Receive task for pallet " +
                                 $"{_claimedTask.PalletId} back to the queue ({why}).");
            }
            _claimedTask = null;
        }

        private void HandleWorkflowComplete()
        {
            // Finished normally — the workflow completed the task itself, so there's nothing to hand
            // back; just stop tracking it so a later watchdog pass can't "release" a done task.
            _claimedTask = null;
            _taskInProgress = false;

            if (MoreReceivingWorkExpected())
            {
                // Stay right where we are, near the dock/staging lane, instead of wandering off on
                // patrol — a dock stocker is still (or about to be) dropping more pallets, and
                // walking clear across the warehouse just to walk straight back doesn't keep up.
                // Keeping AiNavigation's task-busy flag set also stops AgentAnimation's own idle
                // wander coroutine from sending the agent off after its short idleDelay.
                _holdingNearDock = true;
                _holdTimer = 0f;
                return;
            }

            _holdingNearDock = false;
            _nav?.SetTaskBusy(false);
            // Resume the normal patrol loop between tasks — the next Update() tick will immediately
            // start polling for the next Receive task again.
            _nav?.Patrol();
        }

        /// <summary>Fired when ReceiverReceivingWorkflow aborts because the employee is too far from
        /// the pallet (either the arrival callback fired early, or something knocked them out of range
        /// mid-animation). Unlike HandleWorkflowComplete, the task was never actually finished, so it
        /// goes back to the queue (same recovery shape as the deadlock watchdog above) instead of being
        /// dropped — walking away and resuming patrol/polling switches the visible animation back to
        /// normal movement immediately, since AiNavigation drives it from here on.</summary>
        private void HandleWorkflowCancelled()
        {
            Debug.LogWarning($"[ReceivingTaskDriver] {name}: receive workflow cancelled (out of range) — releasing the task and resuming patrol.");
            ReleaseClaimedTask("employee strayed outside receiving range");
            _taskInProgress = false;
            _holdingNearDock = false;
            _nav.SetTaskBusy(false);
            _nav.Patrol();
        }

        /// <summary>True if a dock stocker is still (or about to be) unloading a truck, or a Receive
        /// task is already queued — either way, another pallet is likely imminent and the receiver
        /// should hold position rather than patrol away.</summary>
        private bool MoreReceivingWorkExpected()
        {
            if (_workQueue != null && _workQueue.GetPendingTasksForRole(EmployeeRole.Receiver).Count > 0)
                return true;

            foreach (var truck in TruckController.ActiveTrucks())
            {
                if (truck.State == TruckController.TruckState.Docked)
                    return true;
            }

            return false;
        }

        private PlacementGrid _grid;

        // Each receiver's current stand spot, so two receivers on one lane (stacked pallets share a cell) do not pick the same spot
        // and hold each other up (2026-11-26, run 6). An entry only counts while its receiver still has a task in progress.
        private static readonly System.Collections.Generic.Dictionary<ReceivingTaskDriver, Vector3> s_standSpots = new();
        private const float StandSpotSpacing = 0.9f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { s_standSpots.Clear(); s_deferredLogged.Clear(); s_dockedDoors.Clear(); s_nextDockedScan = 0f; }   // Domain Reload is off: statics survive between Play sessions

        private bool StandSpotTaken(Vector3 p)
        {
            foreach (var kv in s_standSpots)
            {
                if (kv.Key == null || kv.Key == this || !kv.Key._taskInProgress) continue;
                if (Flat(kv.Value - p) < StandSpotSpacing) return true;
            }
            return false;
        }

        private bool IsLaneCell(Vector3 worldPos)
        {
            if (_grid == null) _grid = SceneLookup.Grid;   // once per receiver, not per frame
            return _grid != null && LaneNamingService.TryGetSlot(_grid.WorldToCell(worldPos), out _);
        }

        private static float Flat(Vector3 v) { v.y = 0f; return v.magnitude; }

        /// <summary>A pallet (Inventory object) occupies the grid cell under this point.</summary>
        private bool LaneCellHasPallet(Vector3 worldPos)
        {
            if (_grid == null) _grid = SceneLookup.Grid;
            if (_grid == null) return true;   // unknown: treat as blocked
            var items = _grid.GetObjectsInCell(_grid.WorldToCell(worldPos));
            if (items == null) return false;
            foreach (var po in items)
                if (po.instance != null && po.data != null && po.data.category == "Inventory") return true;
            return false;
        }

        /// <summary>True when the best stand spot for this pallet is still too far to receive from (a deep lane pallet with full
        /// outer slots): it is left in the queue until the pallets in front of it are put away, instead of being claimed, refused and
        /// re-claimed in a loop.</summary>
        private bool StandTooFar(Transform palletTransform)
        {
            if (palletTransform == null) return false;
            if (!TryLaneAwareStand(palletTransform, out var stand)) return false;
            return Flat(stand - palletTransform.position) + StandRangeSlack > ReceivingRangeCap;
        }

        private static readonly System.Collections.Generic.HashSet<string> s_deferredLogged = new System.Collections.Generic.HashSet<string>();

        /// <summary>
        /// Where to stand to receive a pallet, and the receive range that spot needs (see _standRange). A receiver NEVER stands on a
        /// staging-lane cell (2026-11-26): the old rule stood on the pallet's left or right, which inside a lane is the neighbouring
        /// lane, where the dock stocker drops the next pallets - the receiver got boxed in by carving pallets ("stuck ... 12 m to mesh",
        /// a 12 m walk-out each time; in run 3 one walk-out went through the east wall and stranded him). Order: beside the pallet where
        /// that is open floor (a lane at the edge of its group), else just past the lane's open end. Pallets not in a lane keep the old rule.
        /// </summary>
        private Vector3 GetStandPosition(Transform palletTransform, out float range)
        {
            Vector3 stand = TryLaneAwareStand(palletTransform, out var laneStand) ? laneStand : GetSideStandPosition(palletTransform);
            s_standSpots[this] = stand;
            range = Mathf.Clamp(Flat(stand - palletTransform.position) + StandRangeSlack,
                                ReceiverReceivingWorkflow.MaxReceivingDistance, ReceivingRangeCap);
            return stand;
        }

        /// <summary>A margin so the door end only wins when it is clearly nearer than the spot the older rules found.</summary>
        private const float DoorEndMargin = 0.25f;

        /// <summary>True when ANY truck (inbound or outbound) is docked at this door. A docked truck means stockers and loaders are driving
        /// through the door end of every lane at that door, so a receiver must not stand there.</summary>
        private static bool AnyTruckDockedAt(int door)
        {
            // Cached for half a second: this runs for every pending pallet on every claim poll, and the scene is huge.
            if (Time.unscaledTime >= s_nextDockedScan)
            {
                s_nextDockedScan = Time.unscaledTime + 0.5f;
                s_dockedDoors.Clear();
                foreach (var truck in TruckController.ActiveTrucks())
                    if (truck != null && truck.DockedAt != null) s_dockedDoors.Add(truck.DockedAt.DoorNumber);
            }
            return s_dockedDoors.Contains(door);
        }
        private static readonly System.Collections.Generic.HashSet<int> s_dockedDoors = new System.Collections.Generic.HashSet<int>();
        private static float s_nextDockedScan;

        /// <summary>
        /// Where to stand to receive a pallet (2026-11-27, Tad approved): the stand spot the older rules choose (beside the pallet on open
        /// floor, else past the lane's OPEN end, else inside an empty lane cell) or the lane's DOOR end, whichever is nearer. A pallet in slot
        /// 1-2 then receives from about 1.5 m instead of from the far end of the lane. The door end (slot 1 -> past the lane onto the apron) is
        /// used only while NO truck is docked at that door and nothing more is due to drop in the lane. The receive cap stays 6 m.
        /// </summary>
        private bool TryLaneAwareStand(Transform palletTransform, out Vector3 stand)
        {
            bool haveCore = TryLaneAwareStandCore(palletTransform, out stand);
            var po = palletTransform != null ? palletTransform.GetComponent<PlacedObject>() : null;
            if (po == null || !LaneNamingService.TryGetSlot(new Vector2Int(po.gridX, po.gridY), out var slot)) return haveCore;
            if (!LaneNamingService.TryGetLaneGeometry(slot.DoorNumber, slot.Lane, out var geo)) return haveCore;
            if (AnyTruckDockedAt(slot.DoorNumber) || TrailerOffloadController.IsLanePendingInbound(slot.DoorNumber, slot.Lane)) return haveCore;

            Vector3 axis = geo.DepthAxis; axis.y = 0f;               // slot 1 (door) -> slot N (open floor)
            if (axis.sqrMagnitude < 0.0001f) return haveCore;
            axis.Normalize();
            Vector3 pallet = palletTransform.position;
            float cell = _grid != null ? _grid.CellSize : 1.325f;
            for (int k = 1; k <= geo.SlotCount + 2; k++)
            {
                if (IsLaneCell(pallet - axis * (cell * k))) continue;   // still inside the lane: keep walking toward the door
                Vector3 want = pallet - axis * (cell * (k - 1) + cell * 0.5f + 0.45f);   // 0.45 m past the lane edge, same as the open end
                if (NavSample.OnAgentMesh(_agentTypeId, _agentAreaMask, want, 0.6f, out var hit) && !IsLaneCell(hit.position) && !StandSpotTaken(hit.position))
                {
                    if (!haveCore || Flat(hit.position - pallet) + DoorEndMargin < Flat(stand - pallet)) { stand = hit.position; return true; }
                }
                break;   // the door end is not walkable / taken / not nearer: keep what the older rules found
            }
            return haveCore;
        }

        private bool TryLaneAwareStandCore(Transform palletTransform, out Vector3 stand)
        {
            stand = palletTransform.position;
            var po = palletTransform.GetComponent<PlacedObject>();
            if (po == null || !LaneNamingService.TryGetSlot(new Vector2Int(po.gridX, po.gridY), out var slot)) return false;
            if (!LaneNamingService.TryGetLaneGeometry(slot.DoorNumber, slot.Lane, out var geo)) return false;

            Vector3 pallet = palletTransform.position;
            Vector3 axis = geo.DepthAxis; axis.y = 0f;               // slot 1 (door) -> slot N (open floor)
            if (axis.sqrMagnitude < 0.0001f) return false;
            axis.Normalize();
            Vector3 lateral = Vector3.Cross(Vector3.up, axis);

            // 1) Beside the pallet, only where "beside" is open floor rather than the next lane.
            float best = float.PositiveInfinity;
            foreach (var dir in new[] { lateral, -lateral })
            {
                Vector3 want = pallet + dir * StandoffDistance;
                if (IsLaneCell(want)) continue;
                if (!NavSample.OnAgentMesh(_agentTypeId, _agentAreaMask, want, 0.6f, out var hit) || IsLaneCell(hit.position)) continue;
                if (StandSpotTaken(hit.position)) continue;   // another receiver is working from there: use the other side / the open end
                float d = Flat(hit.position - pallet);
                if (d < best) { best = d; stand = hit.position; }
            }
            if (best < float.PositiveInfinity) return true;

            // 2) The lane's open end: walk out along the lane past any pallets still standing in it (exit-first receiving leaves the
            //    outer slots full until putaway) and stand just outside the last lane cell. Stopping short of the full next cell keeps
            //    the receiver close to the lane mouth instead of out in the reach trucks' approach.
            //    Block 75 (2026-11-26): a pallet deep in a lane whose outer pallets were still standing put the mouth 5+ m away, past the
            //    receive cap, and the receiver was refused 16,783 times on one pallet. Once nothing more is due to drop in this lane, an
            //    EMPTY lane cell on the way out is a fine place to stand (the dock stocker will not drop there), so stop at the first one.
            float cell = _grid != null ? _grid.CellSize : 1.325f;
            bool laneSettled = !TrailerOffloadController.IsLanePendingInbound(slot.DoorNumber, slot.Lane);
            for (int k = 1; k <= geo.SlotCount + 2; k++)
            {
                Vector3 probe = pallet + axis * (cell * k);
                if (IsLaneCell(probe))
                {
                    if (laneSettled && !LaneCellHasPallet(probe) &&
                        NavSample.OnAgentMesh(_agentTypeId, _agentAreaMask, probe, 0.6f, out var inLane) && !StandSpotTaken(inLane.position))
                    { stand = inLane.position; return true; }
                    continue;
                }
                Vector3 want = pallet + axis * (cell * (k - 1) + cell * 0.5f + 0.45f);   // 0.45 m past the lane edge
                if (NavSample.OnAgentMesh(_agentTypeId, _agentAreaMask, want, 0.6f, out var hit) && !IsLaneCell(hit.position))
                {
                    // Taken by another receiver: step half a cell sideways along the lane mouth (still off the lane cells).
                    if (StandSpotTaken(hit.position))
                    {
                        foreach (var side in new[] { lateral, -lateral })
                        {
                            Vector3 alt = hit.position + side * (cell * 0.5f);
                            if (!IsLaneCell(alt) && !StandSpotTaken(alt) && NavSample.OnAgentMesh(_agentTypeId, _agentAreaMask, alt, 0.4f, out var altHit))
                            { stand = altHit.position; return true; }
                        }
                    }
                    stand = hit.position; return true;
                }
                break;   // the mouth itself is not walkable: let the old rule try
            }
            return false;
        }

        /// <summary>The pre-2026-11-26 rule, kept for pallets that are not on a lane cell: a point on the pallet's local +right or
        /// -right side (never its front/back, which is where the dock stocker's forks travel), preferring whichever side has no
        /// other tracked pallet nearby. Falls back to the first side whose candidate point actually resolves on the NavMesh.</summary>
        private Vector3 GetSideStandPosition(Transform palletTransform)
        {
            Vector3[] sideDirections = { palletTransform.right, -palletTransform.right };

            Vector3 fallback = palletTransform.position + sideDirections[0] * StandoffDistance;
            bool haveFallback = false;
            Vector3 best = fallback;
            float bestClearance = float.NegativeInfinity;

            foreach (var dir in sideDirections)
            {
                Vector3 candidate = palletTransform.position + dir * StandoffDistance;

                if (!NavSample.OnAgentMesh(_agentTypeId, _agentAreaMask, candidate, NavSampleRadius, out var hit))
                    continue; // not walkable at all — never pick this side
                candidate = hit.position;

                if (!haveFallback) { fallback = candidate; haveFallback = true; }

                float nearestOtherPallet = float.PositiveInfinity;
                foreach (var link in PalletMasterLink.All)
                {
                    if (link == null || link.transform == palletTransform) continue;
                    float d = Vector3.Distance(candidate, link.transform.position);
                    if (d < nearestOtherPallet) nearestOtherPallet = d;
                }

                if (nearestOtherPallet > bestClearance)
                {
                    bestClearance = nearestOtherPallet;
                    best = candidate;
                }
            }

            return haveFallback ? best : fallback;
        }
    }
}
