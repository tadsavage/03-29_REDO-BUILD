using System;
using System.Collections.Generic;
using GameCore.Economy;
using GameCore.Inventory;
using GameCore.Services;
using UnityEngine;

namespace GameCore.Hud
{
    /// <summary>
    /// The scene checks behind <see cref="HudAlerts"/> (HUD phase 2, 2026-12-21). Once a real second, read from registries and services only
    /// (no scene searches): trucks waiting for a door, outbound orders at risk / late, loaded trailers held at a door, injured workers, cash
    /// below the floor. Plus two one-shots from events: a fine charged, and a selector's machine that made no progress (its warning line).
    /// Self-bootstrapping; does nothing until a game is running.
    /// </summary>
    public sealed class HudAlertsRuntime : MonoBehaviour
    {
        const float TickSeconds = 1f;
        const int GateWaitMinutes = 5;
        const float BehindCallChance = 0.5f, BehindCallGapSeconds = 90f;
        readonly HashSet<string> _rolled = new HashSet<string>();
        float _nextBehindCall;
        static HudAlertsRuntime _instance;
        float _next;
        readonly Dictionary<TruckController, int> _waitingSince = new Dictionary<TruckController, int>();
        readonly Dictionary<string, OrderData> _orders = new Dictionary<string, OrderData>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (_instance != null) return;
            var go = new GameObject("[HudAlerts]") { hideFlags = HideFlags.HideInHierarchy };
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<HudAlertsRuntime>();
        }

        void OnEnable()
        {
            OrderService.OnOrderFined += OnFined;
            Application.logMessageReceived += OnLog;
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnSceneLoaded;
        }

        void OnDisable()
        {
            OrderService.OnOrderFined -= OnFined;
            Application.logMessageReceived -= OnLog;
            UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnSceneLoaded;
            if (_instance == this) _instance = null;
        }

        void OnSceneLoaded(UnityEngine.SceneManagement.Scene s, UnityEngine.SceneManagement.LoadSceneMode m) { HudAlerts.Clear(); _waitingSince.Clear(); _rolled.Clear(); _nextBehindCall = 0f; }

        void Update()
        {
            if (Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + TickSeconds;
            try { Sweep(); }
            catch (Exception e) { Debug.Log("[HudAlerts] check skipped: " + e.Message); _next = Time.unscaledTime + 5f; }
        }

        static int NowAbs(SimulationTimeService clock) => clock.Day * 1440 + clock.Hour * 60 + clock.Minute;

        /// <summary>World spot of a door (in front of its slot), or null.</summary>
        public static Vector3? DoorSpot(int door)
        {
            foreach (var d in DockSlot.All)
                if (d != null && d.DoorNumber == door) return d.transform.position;
            return null;
        }

        /// <summary>The boss on the loudspeaker about a truck that looks like it will be late: one coin toss per truck and crew.</summary>
        void CallBehind(string appointment, string clip)
        {
            if (Time.timeScale <= 0f || !EmployeeFeelings.Active || Intercom.Busy || Time.unscaledTime < _nextBehindCall) return;
            if (!_rolled.Add(appointment + clip) || UnityEngine.Random.value >= BehindCallChance) return;
            _nextBehindCall = Time.unscaledTime + BehindCallGapSeconds;
            Intercom.Say(clip);
        }

        void Sweep()
        {
            HudAlerts.Expire(Time.unscaledTime);
            if (!ServiceLocator.TryGet<SimulationTimeService>(out var clock) || clock == null) { HudAlerts.Clear(); return; }
            ServiceLocator.TryGet<MoneyService>(out var money);
            ServiceLocator.TryGet<OrderService>(out var orders);
            ServiceLocator.TryGet<DockScheduleService>(out var schedule);
            int now = NowAbs(clock);

            HudAlerts.BeginSweep();

            // Trucks parked at the wait spot with no free door.
            var trucks = TruckController.ActiveTrucks();
            var stillWaiting = new HashSet<TruckController>();
            foreach (var t in trucks)
            {
                if (t == null || t.State != TruckController.TruckState.WaitingForDoor) continue;
                stillWaiting.Add(t);
                if (!_waitingSince.TryGetValue(t, out int since)) { _waitingSince[t] = now; continue; }
                if (now - since < GateWaitMinutes) continue;
                string what = t.IsOutbound ? "outbound trailer" : (t.AssignedShipment != null ? "PO " + t.AssignedShipment.PONumber : "inbound truck");
                HudAlerts.Keep("gate:" + t.GetHashCode(), HudAlertLevel.Warning, "Truck waiting for a door",
                    $"{Cap(what)} has waited {now - since} min. Free a door or reschedule.", t.transform.position);
            }
            List<TruckController> gone = null;
            foreach (var t in _waitingSince.Keys) if (!stillWaiting.Contains(t)) (gone ??= new List<TruckController>()).Add(t);
            if (gone != null) foreach (var t in gone) _waitingSince.Remove(t);

            // Outbound orders at risk / late, and loaded trailers held at their door.
            if (schedule != null && orders != null)
            {
                _orders.Clear();
                foreach (var o in orders.ActiveOrders) if (o != null && !string.IsNullOrEmpty(o.OrderId)) _orders[o.OrderId] = o;
                var docked = new Dictionary<int, TruckController>();
                foreach (var t in trucks) { var slot = t != null ? t.DockedAt : null; if (slot != null && t.IsOutbound) docked[slot.DoorNumber] = t; }

                foreach (var a in schedule.Appointments)
                {
                    if (a == null || a.Parked || a.IsHold || a.Kind == AppointmentKind.Inbound || a.OrderIds == null || a.OrderIds.Count == 0) continue;
                    if (schedule.IsComplete(a)) continue;
                    int deadline = schedule.DeadlineMinute(a);
                    if (now > schedule.DriverGiveUpMinute(a)) continue;   // the driver has gone: nothing left to act on
                    bool anyOpen = false, allLoaded = true, stillPicking = false; string first = null;
                    foreach (var id in a.OrderIds)
                    {
                        if (!_orders.TryGetValue(id, out var o)) continue;   // shipped or cancelled
                        if (o.Status == OrderData.OrderStatus.Shipped || o.Status == OrderData.OrderStatus.Cancelled) continue;
                        anyOpen = true;
                        first ??= o.OrderNumber;
                        if (o.Status != OrderData.OrderStatus.Loaded) allLoaded = false;
                        if (o.Status is OrderData.OrderStatus.Pending or OrderData.OrderStatus.PartiallyPicked or OrderData.OrderStatus.Backorder) stillPicking = true;
                    }
                    if (!anyOpen) continue;
                    var spot = DoorSpot(a.DoorNumber);
                    string who = first + (a.OrderIds.Count > 1 ? $" (+{a.OrderIds.Count - 1})" : "");
                    if (HudAlerts.TrailerHeld(now, deadline, allLoaded, docked.ContainsKey(a.DoorNumber)))
                    {
                        HudAlerts.Keep("held:" + a.Id, HudAlertLevel.Danger, $"Trailer held at door {a.DoorNumber}",
                            $"{who} is loaded but still at the door, {now - deadline} min past its deadline.", spot);
                        continue;
                    }
                    if (!HudAlerts.OrderAtRisk(now, deadline, false)) continue;
                    if (!allLoaded) CallBehind(a.Id, stillPicking ? Intercom.SelectorsBehind : Intercom.LoadersBehind);
                    bool late = now > deadline;
                    HudAlerts.Keep("order:" + a.Id, late ? HudAlertLevel.Danger : HudAlertLevel.Warning,
                        late ? $"Order {who} is late" : $"Order {who} due in {deadline - now} min",
                        late ? $"Door {a.DoorNumber}: {now - deadline} min past its deadline. Fines are running."
                             : $"Door {a.DoorNumber}: not loaded yet. Deadline {deadline % 1440 / 60:00}:{deadline % 60:00}.", spot);
                }
            }

            // Injured workers.
            var reg = EmployeeRegistry.Instance;
            if (reg != null)
                foreach (var id in reg.All)
                {
                    var rec = id != null ? id.Record : null;
                    if (rec == null || !rec.isInjured) continue;
                    string why = string.IsNullOrEmpty(rec.injuryDescription) ? "" : rec.injuryDescription + ". ";
                    HudAlerts.Keep("hurt:" + rec.employeeGuid, HudAlertLevel.Warning, rec.injuryFate == InjuryFate.Died ? $"{rec.employeeName} died" : $"{rec.employeeName} is injured",
                        $"{why}{rec.RecoveryText}", id.transform.position);
                }

            // People about to have an accident. Two keys, so waving the amber one away does not hide the red one.
            if (reg != null && AccidentService.Active)
                foreach (var id in reg.All)
                {
                    var rec = id != null ? id.Record : null;
                    if (rec == null || rec.accidentRisk < AccidentRules.Amber || !BreakService.IsFloorCrew(id)) continue;
                    if (ShiftDutyService.IsHome(id) || BreakService.IsOnRealBreak(id)) continue;   // already getting their rest
                    bool red = rec.accidentRisk >= AccidentRules.Red;
                    HudAlerts.Keep((red ? "risk90:" : "risk:") + rec.employeeGuid, red ? HudAlertLevel.Danger : HudAlertLevel.Warning,
                        red ? $"{rec.employeeName} is about to get hurt" : $"{rec.employeeName} needs a rest",
                        $"{AccidentService.Causes(id)}. Try a coffee, a lie-down or sending them home.", id.transform.position);
                }

            // People who want a raise, look for another job or gave notice.
            JobTalkService.KeepAlerts();
            SupervisorTrouble.KeepAlerts();
            SurveyService.KeepAlerts();
            LevelUpShow.KeepAlerts();
            TraitWheel.KeepAlerts();

            // Cash below the floor.
            if (money != null && HudAlerts.CashLow(money.CurrentCapital))
                HudAlerts.Keep("cash", HudAlertLevel.Danger, "Cash is low",
                    $"${money.CurrentCapital:N0} on hand, under the ${HudAlerts.CashFloor:N0} safety floor.", null);

            SpoilageService.KeepAlerts();
            WasteService.KeepAlerts();
            CoolingService.KeepAlerts();
            MaintenanceUI.KeepAlerts();
            MessService.KeepAlerts();
            FireService.KeepAlerts();
            AwardService.KeepAlert();
            HudAlerts.EndSweep();
        }

        static string Cap(string s) => string.IsNullOrEmpty(s) ? s : char.ToUpperInvariant(s[0]) + s.Substring(1);

        static void OnFined(OrderData o, int amount)
        {
            if (o == null) return;
            Vector3? spot = null;
            if (ServiceLocator.TryGet<DockScheduleService>(out var ds) && ds != null)
                foreach (var a in ds.Appointments)
                    if (a != null && a.OrderIds != null && a.OrderIds.Contains(o.OrderId)) { spot = DoorSpot(a.DoorNumber); break; }
            HudAlerts.Raise("fine:" + o.OrderId, HudAlertLevel.Danger, $"Fined ${amount:N0}",
                $"Order {o.OrderNumber} missed its deadline.", spot);
        }

        const string StuckMark = "made no progress on order";

        static void OnLog(string msg, string stack, LogType type)
        {
            if (type != LogType.Warning || msg == null || !msg.Contains(StuckMark)) return;
            // "[OrderSelectionTaskDriver] 'Name' made no progress on order OG1234 for 10 game minutes - ..."
            string name = null, order = "";
            int q1 = msg.IndexOf('\''), q2 = q1 >= 0 ? msg.IndexOf('\'', q1 + 1) : -1;
            if (q1 >= 0 && q2 > q1) name = msg.Substring(q1 + 1, q2 - q1 - 1);
            int o = msg.IndexOf(StuckMark, StringComparison.Ordinal) + StuckMark.Length;
            int end = msg.IndexOf(' ', Math.Min(msg.Length, o + 1));
            if (end > o) order = msg.Substring(o, end - o).Trim();
            Vector3? spot = null;
            var id = name != null && EmployeeRegistry.Instance != null ? EmployeeRegistry.Instance.GetByName(name) : null;
            if (id != null) spot = id.transform.position;
            HudAlerts.Raise("stuck:" + name + order, HudAlertLevel.Warning, "Machine stuck",
                $"{name ?? "A selector"} made no progress on order {order} and handed the job back.", spot, 600f);
        }
    }
}
