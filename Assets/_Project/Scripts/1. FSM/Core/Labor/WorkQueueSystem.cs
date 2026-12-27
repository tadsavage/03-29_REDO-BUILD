using System;
using System.Collections.Generic;
using System.Linq;
using GameCore.Events;
using GameCore.Inventory;
using GameCore.Services;
using UnityEngine;

namespace GameCore.Labor
{
    /// <summary>NOTE: append new values at the END — persisted by ordinal in the save file.
    /// PalletPick moves ONE full pallet from a reserve slot straight to an outbound staging lane,
    /// for a bulk order that asked for full-pallet quantities. It's the outbound mirror of Putaway,
    /// and shares Replenish's reserve-extraction half.</summary>
    public enum WorkTaskType { Receive, Putaway, Replenish, OrderSelect, Load, PalletPick, Return, ChargeMHE, Dig, Dump }   // append only: saved as int

    /// <summary>Open: exists but not yet claimable -- OrderSelect and PalletPick tasks start here,
    /// created "in limbo" until the player releases them to a staging lane via the Work Queue panel.
    /// Available: claimable by an operator (every other task type's normal starting state, and what
    /// an Open order task becomes once released). Assigned: claimed, in progress. Complete: done.
    /// Cancelled: the work can no longer be done because the pallet it targeted was removed from
    /// inventory — kept in the list (greyed in the Work Queue panel) rather than deleted so a job that
    /// got dropped out from under an operator stays visible. NOTE: append new values at the END; these
    /// are persisted by ordinal in the save file.</summary>
    public enum WorkTaskStatus { Open, Available, Assigned, Complete, Cancelled }

    /// <summary>A single unit of warehouse work, targeted at one EmployeeRole.</summary>
    public class WorkTask
    {
        public string TaskId { get; }
        public WorkTaskType Type { get; }
        public EmployeeRole RequiredRole { get; }

        /// <summary>Open to every employee, whatever their role (ChargeMHE jobs). RequiredRole is then just a placeholder.</summary>
        public bool AnyRole { get; set; }
        public string RoleLabel => AnyRole ? "ALL" : RequiredRole.DisplayName();
        public string PalletId { get; set; }
        public string Description { get; }

        // ── Pallet plan (OrderSelect tasks) ──
        // Each case-pick task builds ONE pallet whose exact contents were fixed when the order was released ("sku:qty,sku:qty").
        // The pallet is done when those cases are on it - whatever the visual cubing says - so the number of pallets an order
        // ends as is known, and shown, from the moment it is released.
        public string PlanText { get; set; }

        /// <summary>The dock appointment this task serves - Load tasks only. The appointment id, not the door number, is what ties a
        /// Load task to its trailer and order, so two appointments at one door can never be mixed up (Tad, 2026-10-31).
        /// Null on tasks from older saves (those fall back to the door in ToLocation).</summary>
        public string AppointmentId { get; set; }
        /// <summary>1-based position of this pallet among the order's planned loose pallets, and how many there are.</summary>
        public int PlanNumber { get; set; }
        public int PlanTotal { get; set; }
        public bool HasPlan => !string.IsNullOrEmpty(PlanText);

        /// <summary>The planned lines of this pallet (sku, cases).</summary>
        public System.Collections.Generic.List<System.Collections.Generic.KeyValuePair<string, int>> PlanLines()
        {
            var list = new System.Collections.Generic.List<System.Collections.Generic.KeyValuePair<string, int>>();
            if (!HasPlan) return list;
            foreach (var part in PlanText.Split(','))
            {
                int i = part.LastIndexOf(':');
                if (i <= 0 || !int.TryParse(part.Substring(i + 1), out int q) || q <= 0) continue;
                list.Add(new System.Collections.Generic.KeyValuePair<string, int>(part.Substring(0, i), q));
            }
            return list;
        }

        /// <summary>The Description prefix that marks a SCRATCHES pick list (see OrderService.FileScratchSelect). Carried in the
        /// description, which is already saved, so it survives save/load without a new snapshot field.</summary>
        public const string ScratchPrefix = "SCRATCHES";

        /// <summary>A SCRATCHES task: the deficit left when a selector ran out of stock mid-order, picked as a brand new pick
        /// list that must be done before the truck leaves (unless the player cancels the rest of the order).</summary>
        public bool IsScratch => (Type == WorkTaskType.OrderSelect || Type == WorkTaskType.PalletPick) && Description != null && Description.StartsWith(ScratchPrefix);
        /// <summary>The Description prefix of a HOT LIST: the one pick list that collects every case an order was shorted on once the
        /// hot replenishments have refilled the pick faces (OrderService.ServiceAwaitingRestock). Carried in the description, which is
        /// already saved.</summary>
        public const string HotPrefix = "HOT LIST";
        public const int HotPriority = 900;

        /// <summary>A hot list outranks every other task a selector can take, whatever priority the player gave the rest.</summary>
        public bool IsHot => Type == WorkTaskType.OrderSelect && Description != null && Description.StartsWith(HotPrefix);
        private WorkTaskStatus _status = WorkTaskStatus.Available;
        /// <summary>Every change of a pallet's task is written to GameCore.Diagnostics.PalletHistory, with the method that made it,
        /// so "who cancelled this pallet's putaway" has an answer.</summary>
        public WorkTaskStatus Status
        {
            get => _status;
            set
            {
                if (_status == value) return;
                var old = _status;
                _status = value;
                if (!string.IsNullOrEmpty(PalletId))
                    GameCore.Diagnostics.PalletHistory.Note(PalletId, $"{Type} task {old}->{value}", nameCaller: true);
            }
        }
        public string AssignedToEmployeeGuid { get; set; }  // for persistence and tracking

        /// <summary>Time.realtimeSinceStartup when this task was last claimed (Status set to
        /// Assigned). Used by <see cref="WorkQueueSystem.ReleaseStaleAssignments"/> to detect a
        /// claim whose owning coroutine died without ever calling CompleteTask/reverting to
        /// Pending (GameObject disabled mid-routine, employee fired/vehicle destroyed mid-task,
        /// an uncaught exception) — that task would otherwise be permanently invisible to every
        /// operator (GetPendingTasksForRole only returns Pending; the "resume mine" check only
        /// matches the exact same guid).</summary>
        public float AssignedAtRealtime { get; set; }

        /// <summary>Game minute (Time.time) the task was created, and when it was last claimed. Feeds OpsMetrics (task wait and run
        /// time by role). Tasks restored from a save get the load time as their creation stamp, so their wait is not measured.</summary>
        public float CreatedAtGame { get; set; } = Time.time;
        public float AssignedAtGame { get; set; } = -1f;

        /// <summary>Where the pallet/work starts and ends, as human location labels (e.g. "STG1A",
        /// a reserve/pick address, or a door). FromLocation is immutable once set at creation.
        /// ToLocation starts null for Putaway tasks and is assigned by PutawayLogic at RTO pickup
        /// via <see cref="AssignToLocation"/>.</summary>
        public string FromLocation { get; private set; }
        public string ToLocation { get; private set; }

        /// <summary>Assigns (or updates) the TO location. Used by PutawayLogic to lock the
        /// destination at RTO pickup time — the task is created with ToLocation null and filled
        /// in the moment the RTO physically claims the pallet.</summary>
        public void AssignToLocation(string address) => ToLocation = address;

        /// <summary>
        /// Assigns the FROM location, for PalletPick only — where the Reach Truck actually found the
        /// pallet, resolved at claim time (see <see cref="SkuId"/> for why it can't be known sooner).
        ///
        /// Guarded by type rather than left open. FromLocation is immutable for every other task
        /// because Putaway once shipped with a malformed address baked in and became permanently
        /// unclaimable; a general setter would put that back within reach. PalletPick is the one type
        /// whose source genuinely isn't decided at creation.
        /// </summary>
        /// <summary>The pallet this task picks up was physically moved to a different staging-lane
        /// slot (a dock stocker digging out an outbound pallet — TrailerLoadController.DigOut.cs), so its
        /// source address moves with it. Only accepts a lane address that actually exists ("STG" + a
        /// live LaneSlot name) and only replaces an existing "STG" source — the malformed-address
        /// failure AssignFromLocation's guard exists for can't come back through here.</summary>
        public bool RelocateStagingSource(string newStagingAddress)
        {
            if (string.IsNullOrEmpty(FromLocation) ||
                !FromLocation.StartsWith("STG", System.StringComparison.OrdinalIgnoreCase)) return false;
            if (string.IsNullOrEmpty(newStagingAddress) ||
                !newStagingAddress.StartsWith("STG", System.StringComparison.OrdinalIgnoreCase)) return false;
            string slotName = newStagingAddress.Substring(3);
            if (!LaneNamingService.AllSlotNames().Contains(slotName)) return false;
            FromLocation = newStagingAddress;
            return true;
        }

        public void AssignFromLocation(string address)
        {
            if (Type != WorkTaskType.PalletPick)
            {
                Debug.LogError($"[WorkTask] Refusing to reassign FromLocation on a {Type} task — only " +
                               $"PalletPick resolves its source after creation.");
                return;
            }
            FromLocation = address;
        }

        /// <summary>Rewrites FromLocation/ToLocation in place when a rack address they reference is
        /// renamed (see AisleRenameService). Unlike <see cref="AssignFromLocation"/>, this is NOT
        /// restricted to PalletPick — ANY task type's From/ToLocation can point into a renamed
        /// aisle (a Putaway's ToLocation, a Replenish's From/ToLocation, etc.), and a rename must
        /// not silently orphan a job already in flight.</summary>
        public void RenameLocationReferences(string oldAddress, string newAddress)
        {
            if (FromLocation == oldAddress) FromLocation = newAddress;
            if (ToLocation == oldAddress) ToLocation = newAddress;
        }

        /// <summary>The storage area (Grocery, Perishable, or Frozen) of the item being worked on,
        /// pulled from the SKU's StorageArea. Used for routing/display and downstream employee specialization.</summary>
        public PalletData.AreaCategory Area { get; }

        /// <summary>Higher value = more urgent = claimed first (see ReachTruckOperator.TryClaimAndStart
        /// and WorkQueueSystem.TryClaimNextTask). Default 100 for Putaway; Replenish tasks default to
        /// 250 (ReplenishmentService.ReplenishPriority) since an empty pick slot blocks order picking
        /// and should jump the queue ahead of routine putaways. Exists so claim ordering is real data
        /// instead of a hardcoded UI string.</summary>
        public int Priority { get; private set; }

        public const int DefaultPriority = 100;

        /// <summary>Updates this task's priority after creation -- e.g. the player reprioritizing an
        /// order from the Work Queue panel's per-row priority stepper. See
        /// WorkQueuePanel.AdjustPriorityForSelected / AdjustTaskPriority.</summary>
        public void SetPriority(int priority) => Priority = priority;

        /// <summary>OrderData.OrderId this task is for — OrderSelect tasks only. Unlike
        /// Receive/Putaway/Replenish (which move one specific pallet, hence PalletId), an Order
        /// Selector works across multiple SKUs/locations building pallets FOR an order, so there's
        /// no single relevant PalletId at claim time — PalletId stays null for this task type and
        /// the driver looks the real OrderData (LineItems, etc.) up from OrderService by this id.</summary>
        public string OrderId { get; set; }

        /// <summary>SKU this task is for — PalletPick tasks only, and the reason it exists.
        ///
        /// A PalletPick is filed the moment a bulk order arrives, but the reserve pallet it will
        /// actually take can't be chosen until the player releases the order: reserve stock moves in
        /// between (replenishment pulls pallets, putaway adds them), so a PalletId picked at creation
        /// would routinely name a pallet that has left the slot. The SKU is the durable half of the
        /// request; PalletId and FromLocation are filled in at claim time by the Reach Truck.</summary>
        public string SkuId { get; set; }

        public WorkTask(WorkTaskType type, EmployeeRole requiredRole, string palletId, string description,
            string fromLocation = null, string toLocation = null, PalletData.AreaCategory area = PalletData.AreaCategory.Grocery,
            int priority = DefaultPriority, string orderId = null, string skuId = null)
        {
            TaskId = Guid.NewGuid().ToString();
            Type = type;
            RequiredRole = requiredRole;
            PalletId = palletId;
            Description = description;
            FromLocation = fromLocation;
            ToLocation = toLocation;
            Area = area;
            Priority = priority;
            OrderId = orderId;
            SkuId = skuId;
        }
    }

    /// <summary>
    /// Central task queue for the core gameplay loop. Every warehouse action (putaway, replenishment,
    /// order selection, loading) is represented as a WorkTask targeted at an EmployeeRole. This is the
    /// critical-path system all six gameplay-loop chunks depend on — CHUNK 1 (Inbound) is the first
    /// producer (Putaway tasks created by ReceivingService); later chunks both consume these tasks
    /// (assignment/animation) and produce new ones (Replenish, OrderSelect, Load).
    ///
    /// Assignment to a specific employee/animation is NOT implemented yet — that's Chunk 2+. For now
    /// this only tracks task existence/status so the pipeline is observable and testable end-to-end.
    /// </summary>
    public class WorkQueueSystem : IService
    {
        private readonly List<WorkTask> _tasks = new();
        public IReadOnlyList<WorkTask> Tasks => _tasks;

        public static event Action<WorkTask> OnTaskCreated;
        public static event Action<WorkTask> OnTaskCompleted;

        public void Initialize()
        {
            // A WorkTask holds only a PalletId STRING, so nothing stopped it outliving the pallet it
            // pointed at. When that happened the task stayed claimable forever and got re-claimed on a
            // loop — ReleaseStaleAssignments hands a dead claim back out every ~90s — and every attempt
            // failed: "[ReceiverReceivingWorkflow] No master record for pallet ...", or worse, the Reach
            // Truck Operator recorded a rack slot as Occupied with a blank SKU and quantity 0.
            // InventoryService already announced every removal on OnPalletDestroyed; the event simply
            // had no subscribers anywhere in the project. This is that subscriber.
            InventoryService.OnPalletDestroyed += HandlePalletDestroyed;

            // THE STALE-CLAIM SWEEP IS THE QUEUE'S OWN JOB, not a tenant's.
            //
            // ReleaseStaleAssignments used to be called from exactly one place in the entire project:
            // ReachTruckOperator's poll loop. So the safety net for the WHOLE queue only existed if
            // the player happened to have a reach truck operator hired. Found live with no RTO in the
            // scene and two Receive tasks Assigned-but-abandoned for 250s — nothing was ever going to
            // release them, and the receiver polls only for Available, so she stood idle beside the
            // pallets she was supposed to be receiving.
            //
            // Hooked to the hour tick rather than a new heartbeat: the sim runs one in-game hour per
            // real minute, so this fires about every 60s against a 90s threshold — often enough to
            // recover promptly, rare enough to cost nothing.
            _eventManager = EventManager.Instance;
            _eventManager?.Subscribe<int>(GameEvents.Time.OnHourChanged, OnHourChanged);
        }

        private EventManager _eventManager;

        private void OnHourChanged(string eventId, int newHour)
        {
            ReleaseStaleAssignments();
            WarnAboutUnstaffedWork(newHour);
            PruneOldFinishedTasks();
        }

        /// <summary>Roles already warned about today, so the player is told once rather than hourly.</summary>
        private readonly HashSet<EmployeeRole> _unstaffedWarned = new();
        private int _unstaffedWarnDay = -1;

        /// <summary>
        /// SAYS SO WHEN WORK CANNOT BE DONE BY ANYONE.
        ///
        /// A queue full of Available tasks and nobody employed who can take them is silent, invisible,
        /// and fatal to the loop. Observed live on a real save: an order sat Pending behind an
        /// OrderSelect task with no Order Selector on the payroll at all, while revenue for the week
        /// ran $1,300 against $38,746 of expenses. Nothing anywhere said the building had no one who
        /// could pick a case. The player's only clue was that the number never went up.
        ///
        /// Deliberately keyed on ROLE NOT HIRED rather than "task is old". A task waiting because
        /// everyone is busy is a queue working correctly; a task waiting because the role doesn't
        /// exist in the building is a dead end, and only the second one is worth interrupting for.
        /// </summary>
        private void WarnAboutUnstaffedWork(int hour)
        {
            var registry = EmployeeRegistry.Instance;
            if (registry == null) return;

            ServiceLocator.TryGet(out GameCore.Economy.SimulationTimeService clock);
            int today = clock?.Day ?? 0;
            if (today != _unstaffedWarnDay)
            {
                _unstaffedWarnDay = today;
                _unstaffedWarned.Clear();
            }

            foreach (var group in _tasks.Where(t => t.Status == WorkTaskStatus.Available && t.Type != WorkTaskType.ChargeMHE)
                                        .GroupBy(t => t.RequiredRole))
            {
                var role = group.Key;
                if (_unstaffedWarned.Contains(role)) continue;

                // IsAvailableForWork, not just Active — it also excludes the injured, and an injured
                // employee is exactly as able to clear this queue as one who was never hired.
                var staff = registry.All.Where(e => e != null && e.Record != null &&
                                                    CanServe(e.Record.role, role) &&
                                                    e.Record.IsAvailableForWork).ToList();
                if (staff.Count > 0)
                {
                    WarnIfBacklogged(role, group.Count(), staff, clock);
                    continue;
                }

                _unstaffedWarned.Add(role);
                int count = group.Count();
                UIToast.Show($"{count} job(s) waiting that only a {Pretty(role)} can do — and you " +
                             $"haven't hired one. Nothing on that queue will move until you do.", 5f);
                Debug.LogWarning($"[WorkQueueSystem] {count} Available task(s) require role {role}, " +
                                 $"which no active employee holds. That work cannot progress.");
            }
        }

        // ── Backlog warning (2026-10-22 soak) ──────────────────────────────────────────────────────
        // Staffed but swamped: 15 putaways waiting for 2 reach trucks while inbound trucks sat in the yard and the dwell clock
        // took vendor standing hour after hour, with nothing telling the player why. Says which role is the bottleneck.
        private const int BacklogPerWorker = 5;
        private const int BacklogMinimum = 8;
        private const int BacklogWarnEveryMinutes = 4 * 60;
        private readonly Dictionary<EmployeeRole, long> _backlogWarnedAt = new();

        private const float GrumbleSeconds = 7f;
        private const string DefaultGrumble = "We need help Dummy! I only have 2 speeds and your not gonna like my other speed!";

        /// <summary>What the swamped crew says over their heads (Tad, 2026-10-22). One line per role; a role without its
        /// own line uses the default. Add entries here to give a role its own complaint.</summary>
        private static readonly Dictionary<EmployeeRole, string> Grumbles = new()
        {
            { EmployeeRole.ReachTruckOperator, DefaultGrumble },
            { EmployeeRole.OrderSelector, "We're getting buried moron. You gonna pick some of these cases?" },
            { EmployeeRole.Receiver, "This dock ain't gonna clear itself! Where's our help?" },
            // Dock stockers do the loading (the old Loader role is gone).
            { EmployeeRole.DockStockerOperator, "This dock is getting stupid full, and its about to go full retard!" },
        };

        private void WarnIfBacklogged(EmployeeRole role, int waiting, List<EmployeeIdentity> staff, GameCore.Economy.SimulationTimeService clock)
        {
            if (clock == null || waiting < BacklogMinimum || waiting < staff.Count * BacklogPerWorker) return;
            long now = clock.TotalMinutesElapsed;
            if (_backlogWarnedAt.TryGetValue(role, out long last) && now - last < BacklogWarnEveryMinutes) return;
            _backlogWarnedAt[role] = now;

            string msg = $"{waiting} jobs are waiting for your {staff.Count} {Pretty(role)}(s) - they can't keep up. " +
                         $"Hire another {Pretty(role)}, or space out deliveries in the Scheduler.";
            UIToast.Show(msg, 5f);
            SystemsLogWindow.LogWarning(msg);

            foreach (var e in staff) EmployeeFeelings.Add(e, Feeling.Fun, -3f);   // buried in work

            // One worker speaks for the crew instead of every worker complaining at once.
            string line = Grumbles.TryGetValue(role, out var own) ? own : DefaultGrumble;
            var speaker = staff[UnityEngine.Random.Range(0, staff.Count)];
            if (speaker != null) WorldSpeechBubbles.Show(speaker.transform, line, GrumbleSeconds);
        }

        /// <summary>
        /// Can an employee of <paramref name="employeeRole"/> actually do work filed as
        /// <paramref name="requiredRole"/>?
        ///
        /// Today every task is done only by its own RequiredRole (Load tasks are filed as
        /// <see cref="EmployeeRole.DockStockerOperator"/> now that the old Loader role is gone). This is the one
        /// place to add a substitute if a controller ever learns to accept another role for a task type —
        /// the unstaffed-work warning relies on it so it only fires when something is genuinely impossible.
        /// </summary>
        private static bool CanServe(EmployeeRole employeeRole, EmployeeRole requiredRole)
            => employeeRole == requiredRole;

        /// <summary>Role name with spaces, so a toast reads "Order Selector" not "OrderSelector".</summary>
        private static string Pretty(EmployeeRole role)
            => System.Text.RegularExpressions.Regex.Replace(role.ToString(), "(?<!^)([A-Z])", " $1");

        public void Shutdown()
        {
            // OnPalletDestroyed is a STATIC event — without this unsubscribe the handler outlives the
            // service and accumulates across domain reloads / play sessions.
            InventoryService.OnPalletDestroyed -= HandlePalletDestroyed;
            _eventManager?.Unsubscribe<int>(GameEvents.Time.OnHourChanged, OnHourChanged);
            _tasks.Clear();
        }

        private void HandlePalletDestroyed(PalletMasterRecord pallet)
        {
            if (pallet != null) CancelTasksForPallet(pallet.PalletId);
        }

        /// <summary>Cancel every not-yet-finished task targeting this pallet. Called whenever the
        /// pallet's inventory record is removed (picked to empty, contaminated, or cleared wholesale by
        /// the Tools window / a save restore) so no operator can claim work that can never succeed.</summary>
        public int CancelTasksForPallet(string palletId)
        {
            if (string.IsNullOrEmpty(palletId)) return 0;

            int cancelled = 0;
            foreach (var t in _tasks)
            {
                if (t.PalletId != palletId) continue;
                if (t.Status == WorkTaskStatus.Complete || t.Status == WorkTaskStatus.Cancelled) continue;
                t.Status = WorkTaskStatus.Cancelled;
                t.AssignedToEmployeeGuid = null; // release the claim so nothing tries to "resume mine"
                cancelled++;
            }

            if (cancelled > 0)
                Debug.Log($"[WorkQueueSystem] Cancelled {cancelled} task(s) for pallet {palletId} — its inventory record was removed.");
            return cancelled;
        }

        public WorkTask CreateTask(WorkTaskType type, EmployeeRole requiredRole, string palletId, string description,
            string fromLocation = null, string toLocation = null, PalletData.AreaCategory area = PalletData.AreaCategory.Grocery,
            int priority = WorkTask.DefaultPriority, string orderId = null, string skuId = null)
        {
            // RULE: Putaway tasks can only be created for pallets that have been fully received (have PalletData).
            // They must also have a valid FromLocation (staging lane).
            if (type == WorkTaskType.Putaway)
            {
                // Reject any raw Vector2Int.ToString() leak ("(4, 7)"), not just the (0,0) origin
                // case — LaneNamingService.AddressAt() falls back to that format whenever a lane's
                // geometry hasn't (re)computed yet for the pallet's cell, and a task created with
                // that FromLocation baked in is permanently unparseable (WorkTask.FromLocation is
                // immutable) and therefore permanently unclaimable by any Reach Truck Operator.
                if (string.IsNullOrEmpty(fromLocation) || fromLocation == "STG" ||
                    fromLocation.Contains("(") || fromLocation.Contains(")"))
                {
                    Debug.LogWarning($"[WorkQueueSystem] Denying Putaway task for {palletId} - invalid FromLocation: '{fromLocation}'");
                    return null;
                }

                var link = PalletMasterLink.Find(palletId);
                if (link == null || link.GetComponent<PalletData>() == null)
                {
                    Debug.LogWarning($"[WorkQueueSystem] Denying Putaway task for {palletId} - pallet not fully received or physical link missing.");
                    return null;
                }
            }

            var task = new WorkTask(type, requiredRole, palletId, description, fromLocation, toLocation, area, priority, orderId, skuId);
            _tasks.Add(task);
            if (!string.IsNullOrEmpty(palletId))
                GameCore.Diagnostics.PalletHistory.Note(palletId, $"{type} task created ({fromLocation}->{toLocation})", nameCaller: true);
            OnTaskCreated?.Invoke(task);
            Debug.Log($"[WorkQueueSystem] + {description} (role: {requiredRole.DisplayName()}, area: {area})");
            return task;
        }

        public List<WorkTask> GetPendingTasksForRole(EmployeeRole role)
            => _tasks.Where(t => t.RequiredRole == role && t.Status == WorkTaskStatus.Available).ToList();

        /// <summary>Claims the highest-priority available task for a role, ties broken oldest-first
        /// (OrderByDescending is a stable sort, so equal-priority tasks fall back to FIFO -- the whole
        /// queue's original behavior before priority became player-editable). Marks it Assigned.</summary>
        /// <param name="skip">Optional: an Available task this returns true for is passed over (left Available for later).</param>
        public bool TryClaimNextTask(EmployeeRole role, string employeeGuid, out WorkTask task, Func<WorkTask, bool> skip = null)
        {
            task = null;
            // A load: people are back one frame before it is known who is off shift. Someone on the way home took a job in that frame (2026-12-27).
            if (PlacementSystem.IsLoading) return false;
            if (BreakService.IsOnBreak(employeeGuid)) return false;   // break called: they finish what they have, take nothing new
            // At equal priority a Return (putting cases back on the shelf) waits behind work that
            // earns money; selectors were walking returns while customer orders went late. The player
            // can still raise a return's priority to send it first.
            task = _tasks.Where(t => t.RequiredRole == role && t.Status == WorkTaskStatus.Available && (skip == null || !skip(t)))
                         .OrderByDescending(t => t.Priority)
                         .ThenBy(t => t.IsHot ? 0 : 1)   // a hot list beats even a player-raised 900
                         .ThenBy(t => t.Type == WorkTaskType.Return ? 1 : 0)
                         .FirstOrDefault();
            if (task == null) return false;

            // DEAL PLANNED PALLETS FAR APART (Tad, 2026-11-10, fix A of JackTraffic_2026-11-10.md): an order's planned pallets are
            // consecutive stretches of ONE pick path, so selectors taking pallets 1, 2, 3 all started at the front of the same aisle
            // and drove it nose to tail. While some of the order's pallets are being picked, hand out the one furthest (by plan number,
            // i.e. along the path) from them - 1, 9, 5 rather than 1, 2, 3. Same order, priority and hotness only: never reorders
            // anything else.
            // ...AND ACROSS ORDERS BY START AISLE (Tad, 2026-11-12, "spread by start aisle"): the stress scenario (10 big orders, 3 selectors) put
            // all three selectors in the front of aisle 01 at once, because every order's first pallet starts there; 61% of the crew's held
            // time was the aisle 01 mouth. So among the equally urgent planned pallets, prefer one whose FIRST stop is in an aisle no other
            // selector's pallet started in. Order stays FIFO otherwise (aisle preference first, then the oldest order, then plan numbers
            // spread apart within that order). Unplanned tasks and everything else are untouched.
            if (task.Type == WorkTaskType.OrderSelect && task.HasPlan)
            {
                var first = task;
                var busyTasks = _tasks.Where(t => t.Type == WorkTaskType.OrderSelect && t.HasPlan && t.Status == WorkTaskStatus.Assigned).ToList();
                if (busyTasks.Count > 0)
                {
                    var busyAisles = SpreadByStartAisle ? new HashSet<int>(busyTasks.Select(StartAisle).Where(a => a >= 0)) : new HashSet<int>();
                    var busySameOrder = busyTasks.Where(t => t.OrderId == first.OrderId).Select(t => t.PlanNumber).ToList();
                    var pick = _tasks.Where(t => t.RequiredRole == role && t.Status == WorkTaskStatus.Available && t.Type == WorkTaskType.OrderSelect
                                              && t.HasPlan && t.Priority == first.Priority && t.IsHot == first.IsHot && (skip == null || !skip(t)))
                                     .OrderBy(t => busyAisles.Contains(StartAisle(t)) ? 1 : 0)                     // an aisle nobody started in first
                                     .ThenBy(t => t.OrderId == first.OrderId ? 0 : 1)                              // then the oldest order (FIFO)
                                     .ThenByDescending(t => t.OrderId == first.OrderId && busySameOrder.Count > 0
                                                            ? busySameOrder.Min(b => Math.Abs(t.PlanNumber - b)) : 0)   // far from its sibling pallets
                                     .ThenBy(t => t.PlanNumber)
                                     .FirstOrDefault();
                    if (pick != null)
                    {
                        if (pick != first)
                            Debug.Log($"[WorkQueue] dealt pallet {pick.PlanNumber} of order {pick.OrderId} (starts in aisle {StartAisle(pick):00}) instead of pallet {first.PlanNumber} of order {first.OrderId} " +
                                      $"(aisle {StartAisle(first):00}): aisles {string.Join(",", busyAisles.OrderBy(a => a).Select(a => a.ToString("00")))} already have a selector starting.");
                        task = pick;
                    }
                }
            }

            task.Status = WorkTaskStatus.Assigned;
            task.AssignedToEmployeeGuid = employeeGuid;
            task.AssignedAtRealtime = Time.realtimeSinceStartup;
            NoteClaimed(task);
            return true;
        }

        /// <summary>Spread-by-start-aisle switch (dev / A-B testing with JackTrafficRecorder). OFF by default since 2026-11-12: on the clean stress slot
        /// it showed no benefit (3 runs each: picking 15% on vs 17% off, held 59% vs 47%), because the aisle 01 mouth jam it targeted was mostly an
        /// artifact of a contaminated slot; the held time is in the dock / staging corridor.</summary>
        public static bool SpreadByStartAisle = false;

        /// <summary>The aisle number (01, 02...) of the FIRST stop of a planned pallet: the pick face the selector goes to first. -1 when the plan has no
        /// stocked face (nothing to deal by).</summary>
        private static int StartAisle(WorkTask t)
        {
            if (t == null || !t.HasPlan) return -1;
            var lines = t.PlanLines();
            if (lines.Count == 0) return -1;
            var slot = OrderPickPath.ChooseSlot(lines[0].Key, lines[0].Value, out _);
            string a = slot != null ? slot.Address : null;
            return !string.IsNullOrEmpty(a) && a.Length >= 2 && int.TryParse(a.Substring(0, 2), out int aisle) ? aisle : -1;
        }

        /// <summary>Time-study stamps: how long the task waited to be claimed (OpsMetrics.TaskWait). The claim time is kept for TaskRun.</summary>
        private static void NoteClaimed(WorkTask task)
        {
            task.AssignedAtGame = Time.time;
            OpsMetrics.Record(OpsMetrics.Kind.TaskWait, task.AssignedAtGame - task.CreatedAtGame, 1, (int)task.RequiredRole);
        }

        /// <summary>Claims a specific already-known task (e.g. one a caller picked by proximity
        /// rather than FIFO order — see ReceivingTaskDriver's nearest-pallet selection). Returns
        /// false without side effects if it's not Available (still Open, or already claimed by
        /// someone else).</summary>
        public bool TryClaimSpecificTask(WorkTask task, string employeeGuid)
        {
            if (task == null || task.Status != WorkTaskStatus.Available) return false;
            if (PlacementSystem.IsLoading) return false;             // see TryClaimNextTask
            if (BreakService.IsOnBreak(employeeGuid)) return false;   // break called: no new work
            task.Status = WorkTaskStatus.Assigned;
            task.AssignedToEmployeeGuid = employeeGuid;
            task.AssignedAtRealtime = Time.realtimeSinceStartup;
            NoteClaimed(task);
            return true;
        }

        public void CompleteTask(string taskId)
        {
            var task = _tasks.FirstOrDefault(t => t.TaskId == taskId);
            if (task == null) return;
            // Time-study: claim to completion (OpsMetrics.TaskRun). Only for tasks this session saw claimed.
            if (task.AssignedAtGame >= 0f)
                OpsMetrics.Record(OpsMetrics.Kind.TaskRun, Time.time - task.AssignedAtGame, 1, (int)task.RequiredRole);
            task.Status = WorkTaskStatus.Complete;
            OnTaskCompleted?.Invoke(task);
            // An outbound task of an order that is still on the books stays in the list as Complete until the order is
            // archived (its trailer ships / is released), so 14 expected pallets always read 13 done + 1 live, never a
            // queue where the finished ones have vanished. Everything else is dropped immediately as before.
            if (!IsRetainedFinished(task)) _tasks.Remove(task);
        }

        /// <summary>Set by OrderService: true while the order still exists (not shipped / cancelled / archived).</summary>
        public Func<string, bool> IsOrderOpen;

        private bool IsRetainedFinished(WorkTask t)
        {
            if (t == null || string.IsNullOrEmpty(t.OrderId) || IsOrderOpen == null) return false;
            if (t.Type != WorkTaskType.PalletPick && t.Type != WorkTaskType.OrderSelect) return false;
            return IsOrderOpen(t.OrderId);
        }

        /// <summary>Order archived: its finished tasks have done their job as a record.</summary>
        public int RemoveFinishedForOrder(string orderId)
        {
            if (string.IsNullOrEmpty(orderId)) return 0;
            return _tasks.RemoveAll(t => t != null && t.OrderId == orderId && t.Status == WorkTaskStatus.Complete);
        }

        /// <summary>
        /// Self-healing sweep: any task still Assigned long after a routine could plausibly take
        /// (default 90s — a full putaway leg is normally well under 30s) gets released back to
        /// Pending so it becomes claimable again. Guards against a claim whose owning
        /// operator/coroutine died mid-task without ever calling CompleteTask or reverting to
        /// Pending itself — see the doc comment on WorkTask.AssignedAtRealtime. Cheap to call
        /// from any consumer's own poll loop (e.g. ReachTruckOperator already polls once/second).
        /// </summary>
        public void ReleaseStaleAssignments(float maxAgeSeconds = 90f)
        {
            float now = Time.realtimeSinceStartup;
            foreach (var t in _tasks)
            {
                if (t.Status != WorkTaskStatus.Assigned) continue;
                if (now - t.AssignedAtRealtime < maxAgeSeconds) continue;

                Debug.LogWarning($"[WorkQueueSystem] Releasing stale Assigned task {t.TaskId} " +
                    $"({t.Description}) — claimed by '{t.AssignedToEmployeeGuid}' {now - t.AssignedAtRealtime:F0}s ago with no completion. Reverting to Available.");
                t.Status = WorkTaskStatus.Available;
                t.AssignedToEmployeeGuid = null;
            }
        }

        // ============ PERSISTENCE (SAVE/LOAD) ============

        /// <summary>Get all tasks for persistence.</summary>
        public List<WorkTask> GetAllTasks()
        {
            return new List<WorkTask>(_tasks);
        }

        /// <summary>Finished rows (Cancelled / Complete) kept on the list for the player to read before they age out.</summary>
        private const int KeepFinishedTasks = 30;

        /// <summary>The player's "Clean Up": removes every Cancelled / Complete task from the queue. Live work is untouched.
        /// Returns how many rows went.</summary>
        public int ClearFinishedTasks()
        {
            return _tasks.RemoveAll(t => t != null && (t.Status == WorkTaskStatus.Cancelled ||
                                                       (t.Status == WorkTaskStatus.Complete && !IsRetainedFinished(t))));
        }

        /// <summary>Hourly: keep only the newest <see cref="KeepFinishedTasks"/> finished rows so a long game doesn't bury the queue
        /// in cancelled/complete history (tasks are appended, so the oldest are at the front).</summary>
        private void PruneOldFinishedTasks()
        {
            int finished = 0;
            foreach (var t in _tasks) if (t != null && (t.Status == WorkTaskStatus.Cancelled || (t.Status == WorkTaskStatus.Complete && !IsRetainedFinished(t)))) finished++;
            int drop = finished - KeepFinishedTasks;
            if (drop <= 0) return;
            _tasks.RemoveAll(t =>
            {
                if (drop <= 0 || t == null) return false;
                if (t.Status != WorkTaskStatus.Cancelled && t.Status != WorkTaskStatus.Complete) return false;
                if (IsRetainedFinished(t)) return false;
                drop--;
                return true;
            });
        }

        /// <summary>Clear all tasks (used before restoring from save).</summary>
        public void ClearAllTasks()
        {
            _tasks.Clear();
        }

        /// <summary>Register a task restored from save.</summary>
        public void RegisterRestoredTask(WorkTask task)
        {
            if (task == null) return;

            // Save/load can hand the same task back more than once during a multi-stage restore; a duplicate
            // id in the queue is the same bug class as a duplicate pallet record: the same work becomes
            // claimable twice under two different identities. Keep one canonical copy.
            if (_tasks.Any(existing => existing != null && existing.TaskId == task.TaskId))
            {
                Debug.LogWarning($"[WorkQueueSystem] Ignoring duplicate restored task {task.TaskId} ({task.Description}).");
                return;
            }

            // A saved task that points at a pallet which is no longer present in inventory can never be
            // completed. Mark it cancelled immediately so it doesn't resurrect as "live" work after load.
            // RETURNS tasks name the pallet's return id (OutboundPalletBuilder.ReturnId), never an inventory record, so they
            // must not be cancelled here - that stranded every pending return on load (2026-10-22). Tasks already finished
            // or cancelled in the save have nothing to cancel.
            if (!string.IsNullOrEmpty(task.PalletId) &&
                task.Status != WorkTaskStatus.Cancelled && task.Status != WorkTaskStatus.Complete &&
                task.Type != WorkTaskType.OrderSelect &&
                task.Type != WorkTaskType.Load &&
                task.Type != WorkTaskType.Return &&
                ServiceLocator.TryGet<InventoryService>(out var inventory) &&
                inventory.GetPallet(task.PalletId) == null)
            {
                task.Status = WorkTaskStatus.Cancelled;
                task.AssignedToEmployeeGuid = null;
                Debug.LogWarning($"[WorkQueueSystem] Restored task {task.TaskId} references missing pallet {task.PalletId}; cancelling it on load.");
            }

            _tasks.Add(task);
        }
    }
}
