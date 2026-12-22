using System;
using System.Collections.Generic;
using System.Linq;
using GameCore.Economy;
using GameCore.Inventory;
using GameCore.Services;
using UnityEngine;
using UnityEngine.UIElements;

namespace GameCore.Hud
{
    /// <summary>What one dock door is doing right now and what comes next.</summary>
    public sealed class DoorInfo
    {
        public enum State { Empty, Waiting, Working, Ready }
        public int Door; public State Now; public bool Outbound, Late;
        public string Title = "Empty", Detail = "", NextWhat = "", NextWhen = "";
        public float Progress;          // 0..1 while a trailer is worked

        static OrderData Order(Dictionary<string, OrderData> all, string id) => id != null && all.TryGetValue(id, out var o) ? o : null;

        public static List<DoorInfo> All()
        {
            var list = new List<DoorInfo>();
            if (!ServiceLocator.TryGet<SimulationTimeService>(out var clock) || clock == null) return list;
            ServiceLocator.TryGet<DockScheduleService>(out var schedule);
            ServiceLocator.TryGet<OrderService>(out var orderService);
            int now = clock.Day * 1440 + clock.Hour * 60 + clock.Minute;
            var orders = new Dictionary<string, OrderData>();
            if (orderService != null) foreach (var o in orderService.ActiveOrders) if (o?.OrderId != null) orders[o.OrderId] = o;

            var docked = new Dictionary<int, TruckController>();
            foreach (var t in TruckController.ActiveTrucks()) { var s = t != null ? t.DockedAt : null; if (s != null) docked[s.DoorNumber] = t; }

            foreach (int door in DockSlot.All.Where(d => d != null && d.DoorNumber > 0).Select(d => d.DoorNumber).Distinct().OrderBy(d => d))
            {
                var r = new DoorInfo { Door = door };
                DockAppointment current = null;
                if (docked.TryGetValue(door, out var truck))
                {
                    r.Outbound = truck.IsOutbound;
                    if (truck.IsOutbound)
                    {
                        current = schedule != null && !string.IsNullOrEmpty(truck.OutboundAppointmentId) ? schedule.FindById(truck.OutboundAppointmentId) : null;
                        var os = current?.OrderIds?.Select(id => Order(orders, id)).Where(o => o != null).ToList() ?? new List<OrderData>();
                        int need = os.Sum(o => o.TotalUnits), got = os.Sum(o => o.TotalUnitsPicked);
                        bool loaded = os.Count > 0 && os.All(o => o.Status == OrderData.OrderStatus.Loaded);
                        r.Title = os.Count > 0 ? os[0].OrderNumber + (os.Count > 1 ? $" +{os.Count - 1}" : "") : "Outbound truck";
                        r.Progress = loaded ? 1f : need > 0 ? Mathf.Clamp01((float)got / need) : 0f;
                        r.Now = loaded ? State.Ready : State.Working;
                        r.Detail = loaded ? "Loaded, ready to go" : $"{Mathf.FloorToInt(r.Progress * 100f)}% picked";
                    }
                    else
                    {
                        r.Title = truck.AssignedShipment != null ? "PO " + truck.AssignedShipment.PONumber : "Inbound truck";
                        if (truck.AwaitingOffload) { r.Now = State.Waiting; r.Detail = "Waiting to unload"; }
                        else
                        {
                            int total = truck.TotalPalletsAtDock, left = truck.LoadContainer != null ? truck.LoadContainer.childCount : 0;
                            r.Now = State.Working;
                            r.Progress = truck.OffloadComplete ? 1f : total > 0 ? Mathf.Clamp01((total - left) / (float)total) : 0f;
                            r.Detail = truck.OffloadComplete ? "Unloaded" : total > 0 ? $"{Mathf.Max(0, total - left)} of {total} pallets off" : "Unloading";
                        }
                    }
                    if (current != null && schedule != null && !schedule.IsComplete(current) && now > schedule.DeadlineMinute(current)) { r.Late = true; r.Detail += ", late"; }
                }

                var next = schedule?.Appointments
                    .Where(a => a != null && a.DoorNumber == door && !a.Parked && !a.IsHold && !a.ClosedOut && a != current && !schedule.IsComplete(a)
                                && a.Day * 1440 + a.StartMinute + DockScheduleService.BlockMinutes > now)
                    .OrderBy(a => a.Day * 1440 + a.StartMinute).FirstOrDefault();
                if (next != null)
                {
                    r.NextWhat = next.Kind == AppointmentKind.Inbound
                        ? (string.IsNullOrEmpty(next.ShipmentPoNumber) ? "Inbound" : "PO " + next.ShipmentPoNumber)
                        : Order(orders, next.OrderIds?.FirstOrDefault())?.OrderNumber ?? next.CustomerName ?? "Outbound";
                    r.NextWhen = (next.Day == clock.Day ? "" : GameWeek.Abbr(next.Day) + " ") + $"{next.StartMinute / 60:00}:{next.StartMinute % 60:00}";
                }
                list.Add(r);
            }
            return list;
        }

        public Color Tint => Late ? HudWidget.Red : Now switch
        {
            State.Ready => HudWidget.Green, State.Waiting => HudWidget.Amber, State.Working => Outbound ? HudWidget.Blue : new Color(0.86f, 0.55f, 0.36f), _ => HudWidget.Slate,
        };
    }

    /// <summary>The doors manager: every dock door as a little roll-up door in the colour of what it is doing, how far along the trailer is, and
    /// the next booking. A click flies the camera to the door. Took over from the DOORS board of HUD phase 2.</summary>
    public sealed class DoorsWidget : HudWidget
    {
        sealed class Row { public VisualElement root, plate, fill, bar, truck; public Label tag, title, detail, nextWhen, nextWhat; }

        const float RowStep = 61f;
        List<DoorInfo> _doors = new List<DoorInfo>();
        readonly Dictionary<int, Row> _rows = new Dictionary<int, Row>();
        ScrollView _scroll; Label _empty;

        protected override float TrayWidth => 26f + 72f * Mathf.Clamp(_doors.Count, 2, 4);

        public DoorsWidget(Func<VisualElement> floatRoot) : base("HudCard_Doors", new HudSideInfo
        {
            Title = "Doors", Icon = () => new HudIcon(HudIcon.Kind.RollDoor), Order = 0, Tip = "what every dock door is doing now",
            OpenFull = () => UIKeyBindingManager.Instance?.ToggleUI(0), OpenFullTip = "Open the dock appointments", MinHeight = 150f,
        }, floatRoot, new Vector2(480f, 90f))
        {
            Dock.Side.PrefHeight = () => SideDock.HeaderHeight + 14f + RowStep * Mathf.Clamp(_doors.Count, 2, 5);
        }

        protected override void Collect()
        {
            _doors = DoorInfo.All();
            Dock.Side.MinHeight = SideDock.HeaderHeight + 14f + RowStep * Mathf.Clamp(_doors.Count, 2, 3);   // never a door cut in half
        }

        protected override HudTabStatus Status()
        {
            int busy = _doors.Count(d => d.Now != DoorInfo.State.Empty), late = _doors.Count(d => d.Late);
            return new HudTabStatus
            {
                Pill = late > 0 ? late + "!" : busy > 0 ? busy.ToString() : "", Tint = late > 0 ? Red : new Color(0.20f, 0.48f, 0.80f), Alert = late > 0,
                Line = _doors.Count == 0 ? "" : late > 0 ? (late == 1 ? "1 truck late" : late + " trucks late") : $"{busy} of {_doors.Count} in use",
            };
        }

        protected override void Build(HudPlace place)
        {
            _rows.Clear();
            bool tray = place == HudPlace.Tray;
            if (tray) { var t = new Label("DOORS") { pickingMode = PickingMode.Ignore }; t.AddToClassList("hw-traytitle"); Body.Add(t); }
            _scroll = new ScrollView(tray ? ScrollViewMode.Horizontal : ScrollViewMode.Vertical)
            { verticalScrollerVisibility = ScrollerVisibility.Hidden, horizontalScrollerVisibility = ScrollerVisibility.Hidden };
            _scroll.style.flexGrow = 1; _scroll.style.flexShrink = 1;
            Body.Add(_scroll);
            _empty = Text(Body, 14f, Dim, false, "No dock doors built yet.");
            _empty.style.position = Position.Absolute; _empty.style.left = _empty.style.right = 0; _empty.style.top = _empty.style.bottom = 0;
            _empty.style.unityTextAlign = TextAnchor.MiddleCenter;
        }

        VisualElement Plate(VisualElement parent, int door)
        {
            var plate = Box("dw-plate", parent);
            for (int i = 1; i < 5; i++) { var rib = Box("dw-rib", plate); rib.style.top = i * 8f; }
            var n = new Label(door.ToString()) { pickingMode = PickingMode.Ignore }; n.AddToClassList("dw-num"); plate.Add(n);
            return plate;
        }

        Row MakeRow(int door)
        {
            var r = new Row();
            r.root = new VisualElement { pickingMode = PickingMode.Position };
            if (Place == HudPlace.Tray)
            {
                r.root.AddToClassList("dw-tile"); r.root.AddToClassList("hw-click");
                r.plate = Plate(r.root, door);
                r.detail = Text(r.root, 11f, Dim, true); r.detail.style.marginTop = 2;
                r.fill = Bar(r.root, 5f); r.bar = r.fill.parent; r.bar.style.width = 54;
            }
            else
            {
                r.root.AddToClassList("dw-row");
                r.plate = Plate(r.root, door);
                var mid = Box("dw-mid", r.root);
                var top = Box("hw-row", mid);
                r.tag = new Label { pickingMode = PickingMode.Ignore }; r.tag.AddToClassList("dw-tag"); top.Add(r.tag);
                r.title = Text(top, 15f, Ink, true); r.title.AddToClassList("dw-title");
                r.detail = Text(mid, 13f, Dim); r.detail.style.marginTop = 1;
                r.fill = Bar(mid, 6f); r.bar = r.fill.parent; r.bar.style.marginTop = 3;
                var next = Box("dw-next", r.root);
                Text(next, 11f, Dim, true, "NEXT");
                r.nextWhen = Text(next, 15f, Ink, true);
                r.nextWhat = Text(next, 11f, Dim); r.nextWhat.AddToClassList("dw-nextwhat");
            }
            r.root.RegisterCallback<ClickEvent>(_ =>
            {
                var spot = HudAlertsRuntime.DoorSpot(door);
                if (spot.HasValue) { HudFx.Sound("UIClick"); FlyTo(spot.Value); }
            });
            return r;
        }

        protected override void Refresh()
        {
            _empty.style.display = _doors.Count == 0 ? DisplayStyle.Flex : DisplayStyle.None;
            if (Place == HudPlace.Tray) Card.style.width = TrayWidth;
            if (_rows.Count != _doors.Count || _doors.Any(d => !_rows.ContainsKey(d.Door)))
            {
                _rows.Clear(); _scroll.Clear();
                foreach (var d in _doors) { var r = MakeRow(d.Door); _rows[d.Door] = r; _scroll.Add(r.root); }
            }
            foreach (var d in _doors)
            {
                var r = _rows[d.Door]; bool empty = d.Now == DoorInfo.State.Empty;
                r.plate.style.backgroundColor = Color.Lerp(d.Tint, new Color(0.06f, 0.10f, 0.16f), empty ? 0.55f : 0.35f);
                r.plate.style.borderTopColor = r.plate.style.borderBottomColor = r.plate.style.borderLeftColor = r.plate.style.borderRightColor = Color.Lerp(d.Tint, Color.white, empty ? 0f : 0.25f);
                bool showBar = d.Now == DoorInfo.State.Working || d.Now == DoorInfo.State.Ready;
                r.bar.style.display = showBar ? DisplayStyle.Flex : DisplayStyle.None;
                SetBar(r.fill, d.Progress, d.Tint);
                if (Place == HudPlace.Tray)
                {
                    SetText(r.detail, d.Late ? "LATE" : empty ? (d.NextWhen != "" ? d.NextWhen : "Free") : d.Now == DoorInfo.State.Ready ? "READY" : d.Now == DoorInfo.State.Waiting ? "WAITING" : $"{Mathf.FloorToInt(d.Progress * 100f)}%");
                    r.detail.style.color = empty ? Dim : Color.Lerp(d.Tint, Color.white, 0.35f);
                    continue;
                }
                r.root.EnableInClassList("dw-row--late", d.Late);
                r.tag.style.display = empty ? DisplayStyle.None : DisplayStyle.Flex;
                SetText(r.tag, d.Outbound ? "OUT" : "IN");
                r.tag.style.backgroundColor = d.Outbound ? new Color(0.18f, 0.44f, 0.74f) : new Color(0.62f, 0.36f, 0.20f);
                SetText(r.title, d.Title); r.title.style.color = empty ? Dim : Ink;
                SetText(r.detail, empty ? "Free for a truck" : d.Detail);
                r.detail.style.color = empty ? Dim : Color.Lerp(d.Tint, Color.white, 0.4f);
                SetText(r.nextWhen, d.NextWhen == "" ? "-" : d.NextWhen);
                SetText(r.nextWhat, d.NextWhat == "" ? "nothing booked" : d.NextWhat);
            }
        }
    }
}
