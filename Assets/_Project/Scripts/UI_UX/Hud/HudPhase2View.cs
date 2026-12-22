using System.Collections.Generic;
using System.Linq;
using System.Text;
using GameCore.Economy;
using GameCore.Inventory;
using GameCore.Services;
using UnityEngine;
using UnityEngine.UIElements;

namespace GameCore.Hud
{
    /// <summary>
    /// HUD phase 2 (2026-12-21): the ALERTS bell in the top bar with its stack of cards under it (top right), and the DOOR BOARD on the
    /// right edge above the tray. Both live on the top bar's document, built in code. Clicking an alert card or a door row flies the camera
    /// there (only on a click: alerts never move the camera by themselves). Self-bootstrapping; ticks twice a real second.
    /// </summary>
    public sealed class HudPhase2View : MonoBehaviour
    {
        static readonly Color Navy = new Color(0.08f, 0.11f, 0.16f, 0.92f), Rim = new Color(0.36f, 0.61f, 0.77f, 0.9f),
                              Ink = new Color(0.93f, 0.96f, 1f), Dim = new Color(0.62f, 0.72f, 0.82f),
                              Red = new Color(0.86f, 0.20f, 0.18f), Amber = new Color(1f, 0.67f, 0.18f), Green = new Color(0.42f, 0.88f, 0.48f);
        const float StackWidth = 360f, BoardWidth = 330f;
        const int MaxCards = 5;

        static HudPhase2View _instance;
        VisualElement _root, _stack, _board, _boardRows;
        bool _stackPrimed, _boardShown, _wasBuilding;
        Button _bell; Label _bellCount, _bellText, _moneyLabel;
        bool _fontSet;
        bool _stackOpen = true;
        float _next, _nextFind;
        string _stackSig, _boardSig;
        readonly HashSet<string> _shownKeys = new HashSet<string>();
        FreeLookCamera _cam;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (_instance != null) return;
            var go = new GameObject("[HudPhase2View]") { hideFlags = HideFlags.HideInHierarchy };
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<HudPhase2View>();
        }

        void OnEnable() { HudAlerts.Changed += OnAlertsChanged; }
        void OnDisable() { HudAlerts.Changed -= OnAlertsChanged; if (_instance == this) _instance = null; }
        void OnAlertsChanged() => _stackSig = null;

        void Update()
        {
            // The board hides in build mode: the build bar and its item lists use that corner then. Checked every frame (a cheap
            // read) so the slide starts with the click, not at the next half-second tick.
            // The report windows live in this same document, under the board, and their tables run to the right edge: it makes way for them too.
            bool boardAway = (BuildMenuUI.Instance != null && BuildMenuUI.Instance.CurrentMode == BuildMenuUI.HudMode.Build) || ReportsPanelController.AnyReportOpen;
            if (boardAway != _wasBuilding) { _wasBuilding = boardAway; _next = 0f; }
            if (Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + 0.5f;
            if (!EnsureBuilt()) return;
            bool inGame = ServiceLocator.TryGet<SimulationTimeService>(out var clock) && clock != null;
            _bell.style.display = inGame ? DisplayStyle.Flex : DisplayStyle.None;
            bool showBoard = inGame && !boardAway;
            if (showBoard != _boardShown) { _boardShown = showBoard; HudFx.Slide(_board, showBoard, BoardWidth + 20f); }
            if (!_fontSet && _moneyLabel != null)
            {
                var f = _moneyLabel.resolvedStyle.unityFontDefinition;
                if (f.fontAsset != null || f.font != null) { _bellText.style.unityFontDefinition = f; _fontSet = true; }
            }
            if (!inGame) { _stack.style.display = DisplayStyle.None; return; }
            RefreshStack();
            try { RefreshBoard(clock); } catch (System.Exception e) { Debug.Log("[HudPhase2View] board: " + e.Message); }
        }

        // ── build ────────────────────────────────────────────────────────────

        bool EnsureBuilt()
        {
            if (_root != null && _root.panel != null && _bell != null && _bell.panel != null) return true;
            if (Time.unscaledTime < _nextFind) return false;
            _nextFind = Time.unscaledTime + 2f;   // never a per-frame scene search
            var tb = FindAnyObjectByType<TopBarUI>();
            var doc = tb != null ? tb.GetComponent<UIDocument>() : null;
            var docRoot = doc != null ? doc.rootVisualElement : null;
            var hudRoot = docRoot?.Q<VisualElement>("Root");
            var topBar = hudRoot?.Q<VisualElement>("TopBar");
            var menu = topBar?.Q<Button>("MainMenuButton");
            if (hudRoot == null || topBar == null || menu == null) return false;
            _root = hudRoot;
            topBar.Query<TextElement>().ForEach(t => ReadableFont.Apply(t, true));   // money, today, time, rep, menu: Work Sans
            _boardShown = false;
            _stackSig = _boardSig = null; _shownKeys.Clear();

            // Bell: a top-bar box just before MENU, with a red count.
            _bell = new Button(() => { _stackOpen = !_stackOpen; _stackSig = null; RefreshStack(); }) { name = "HudAlertBell", text = "" };
            _bell.AddToClassList("topbar-box");
            _bell.style.flexGrow = 0; _bell.style.minWidth = 150; _bell.style.flexDirection = FlexDirection.Row; _bell.style.alignItems = Align.Center;
            _bellText = new Label("ALERTS") { pickingMode = PickingMode.Ignore };
            _bellText.style.fontSize = 22; _bellText.style.color = Ink; _bellText.style.marginLeft = _bellText.style.marginRight = 0;
            _moneyLabel = topBar.Q<Label>("MoneyLabel");   // ALERTS takes the money label's face once it has resolved (Update)
            _fontSet = true; ReadableFont.Apply(_bellText, true);   // Work Sans, like the rest of the new HUD
            _bell.Add(_bellText);
            _bell.tooltip = "Problems that need you. Click a card to go there; X to dismiss. Click ALERTS to fold the list.";
            _bellCount = new Label("0") { pickingMode = PickingMode.Ignore };
            Pill(_bellCount, Red, 13); _bellCount.style.marginLeft = 6; ReadableFont.Apply(_bellCount, true);
            _bell.Add(_bellCount);
            topBar.Insert(topBar.IndexOf(menu), _bell);

            // Stack: hangs under the bell at the top right.
            _stack = new VisualElement { name = "HudAlertStack", pickingMode = PickingMode.Ignore };
            _stack.style.position = Position.Absolute; _stack.style.right = 10; _stack.style.top = 62; _stack.style.width = StackWidth;
            hudRoot.Add(_stack);

            // Door board: right edge, above the tray.
            _board = new VisualElement { name = "HudDoorBoard", pickingMode = PickingMode.Position };
            _board.style.position = Position.Absolute; _board.style.right = 10; _board.style.bottom = 140; _board.style.width = BoardWidth;
            Card(_board);
            var title = Text("DOORS", 15, Dim, true); title.style.marginBottom = 4; title.style.letterSpacing = 1.5f;
            _board.Add(title);
            _boardRows = new VisualElement { pickingMode = PickingMode.Ignore };
            _board.Add(_boardRows);
            hudRoot.Add(_board);
            _board.style.display = DisplayStyle.None;   // slides in from Update
            _board.SendToBack();
            return true;
        }

        static void Card(VisualElement e)
        {
            e.style.backgroundColor = Navy;
            e.style.borderTopWidth = e.style.borderBottomWidth = e.style.borderLeftWidth = e.style.borderRightWidth = 2;
            e.style.borderTopColor = e.style.borderBottomColor = e.style.borderLeftColor = e.style.borderRightColor = Rim;
            e.style.borderTopLeftRadius = e.style.borderTopRightRadius = e.style.borderBottomLeftRadius = e.style.borderBottomRightRadius = 10;
            e.style.paddingLeft = e.style.paddingRight = 10; e.style.paddingTop = 8; e.style.paddingBottom = 8;
        }

        static Label Text(string s, int size, Color c, bool bold = false)
        {
            var l = new Label(s) { pickingMode = PickingMode.Ignore };
            l.style.fontSize = size; l.style.color = c; l.style.whiteSpace = WhiteSpace.Normal;
            l.style.marginLeft = l.style.marginRight = l.style.marginTop = l.style.marginBottom = 0;
            l.style.paddingLeft = l.style.paddingRight = l.style.paddingTop = l.style.paddingBottom = 0;
            ReadableFont.Apply(l, bold);
            return l;
        }

        static void Pill(Label l, Color bg, int size)
        {
            l.style.backgroundColor = bg; l.style.color = Color.white; l.style.fontSize = size;
            l.style.unityFontStyleAndWeight = FontStyle.Bold; l.style.unityTextAlign = TextAnchor.MiddleCenter;
            l.style.minWidth = 22; l.style.height = 22; l.style.paddingLeft = l.style.paddingRight = 6;
            l.style.borderTopLeftRadius = l.style.borderTopRightRadius = l.style.borderBottomLeftRadius = l.style.borderBottomRightRadius = 11;
        }

        // ── alerts ───────────────────────────────────────────────────────────

        void RefreshStack()
        {
            var list = HudAlerts.Active;
            int danger = HudAlerts.DangerCount;
            _bellCount.text = list.Count.ToString();
            _bellCount.style.display = list.Count > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            _bellCount.style.backgroundColor = danger > 0 ? Red : Amber;
            _bellText.style.color = list.Count > 0 ? (danger > 0 ? new Color(1f, 0.55f, 0.5f) : Amber) : Ink;

            var sb = new StringBuilder(_stackOpen ? "o" : "c");
            foreach (var a in list) sb.Append('|').Append(a.Key).Append(a.Title).Append(a.Detail).Append((int)a.Level);
            string sig = sb.ToString();
            if (sig == _stackSig) return;
            _stackSig = sig;

            _stack.Clear();
            _stack.style.display = _stackOpen && list.Count > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            var nowKeys = new HashSet<string>();
            for (int i = 0; i < list.Count && i < MaxCards; i++)
            {
                var a = list[i];
                nowKeys.Add(a.Key);
                var card = AlertCard(a);
                _stack.Add(card);
                if (!_shownKeys.Contains(a.Key)) SlideIn(card);   // only a NEW alert slides in
            }
            if (list.Count > MaxCards)
            {
                var more = Text($"+ {list.Count - MaxCards} more", 13, Dim, true);
                more.style.alignSelf = Align.FlexEnd; more.style.marginTop = 2;
                _stack.Add(more);
            }
            // Sound + bell shake once per refresh when something NEW arrived (not for the alerts already there at start).
            bool anyNew = false, newDanger = false;
            foreach (var a in list) if (!_shownKeys.Contains(a.Key)) { anyNew = true; if (a.Level == HudAlertLevel.Danger) newDanger = true; }
            if (anyNew && _stackPrimed) { GameCore.Hud.HudFx.Sound(newDanger ? "HalAlert" : "UI_Open"); GameCore.Hud.HudFx.Shake(_bell); }
            _stackPrimed = true;
            _shownKeys.Clear(); foreach (var a in list) _shownKeys.Add(a.Key);
        }

        VisualElement AlertCard(HudAlert a)
        {
            var card = new VisualElement { pickingMode = PickingMode.Position };
            Card(card);
            card.style.marginBottom = 6; card.style.flexDirection = FlexDirection.Row;
            card.style.borderLeftWidth = 6;
            card.style.borderLeftColor = a.Level == HudAlertLevel.Danger ? Red : Amber;
            var body = new VisualElement { pickingMode = PickingMode.Ignore }; body.style.flexGrow = 1; body.style.flexShrink = 1;
            body.Add(Text(a.Title, 16, a.Level == HudAlertLevel.Danger ? new Color(1f, 0.62f, 0.58f) : Amber, true));
            if (!string.IsNullOrEmpty(a.Detail)) { var d = Text(a.Detail, 13, Ink); d.style.marginTop = 2; body.Add(d); }
            if (a.Where.HasValue) { var go = Text("Click to go there", 11, Dim); go.style.marginTop = 3; body.Add(go); }
            card.Add(body);
            string key = a.Key;
            var x = new Button(() => { GameCore.Hud.HudFx.Sound("UI_Close"); HudAlerts.Dismiss(key); }) { text = "X" };
            x.style.width = 24; x.style.height = 24; x.style.fontSize = 12; x.style.marginLeft = 6; x.style.alignSelf = Align.FlexStart;
            x.style.backgroundColor = new Color(0.25f, 0.30f, 0.38f); x.style.color = Ink;
            x.style.paddingLeft = x.style.paddingRight = x.style.paddingTop = x.style.paddingBottom = 0;
            x.tooltip = "Dismiss"; ReadableFont.Apply(x, true);
            card.Add(x);
            var where = a.Where;
            card.RegisterCallback<ClickEvent>(e => { if (e.target == x) return; if (where.HasValue) FlyTo(where.Value); });
            card.RegisterCallback<PointerEnterEvent>(_ => card.style.backgroundColor = new Color(0.12f, 0.17f, 0.24f, 0.95f));
            card.RegisterCallback<PointerLeaveEvent>(_ => card.style.backgroundColor = Navy);
            return card;
        }

        static void SlideIn(VisualElement card)
        {
            card.style.translate = new Translate(StackWidth + 20f, 0);
            card.style.opacity = 0f;
            card.experimental.animation.Start(0f, 1f, 260, (e, t) =>
            {
                float k = 1f - (1f - t) * (1f - t);   // ease out
                e.style.translate = new Translate((1f - k) * (StackWidth + 20f), 0);
                e.style.opacity = k;
            });
        }

        void FlyTo(Vector3 where)
        {
            if (_cam == null) _cam = FindAnyObjectByType<FreeLookCamera>();   // on a click only, never per frame
            if (_cam != null) _cam.ZoomOnto(where, 22f, 0.8f);
        }

        // ── door board ───────────────────────────────────────────────────────

        struct DoorRow { public int door; public string now, next; public Color nowColor; public bool alarm; }

        void RefreshBoard(SimulationTimeService clock)
        {
            ServiceLocator.TryGet<DockScheduleService>(out var schedule);
            ServiceLocator.TryGet<OrderService>(out var orderService);
            int now = clock.Day * 1440 + clock.Hour * 60 + clock.Minute;
            var orders = new Dictionary<string, OrderData>();
            if (orderService != null) foreach (var o in orderService.ActiveOrders) if (o != null && o.OrderId != null) orders[o.OrderId] = o;

            var doors = new SortedSet<int>();
            foreach (var d in DockSlot.All) if (d != null && d.DoorNumber > 0) doors.Add(d.DoorNumber);
            var docked = new Dictionary<int, TruckController>();
            foreach (var t in TruckController.ActiveTrucks()) { var s = t != null ? t.DockedAt : null; if (s != null) docked[s.DoorNumber] = t; }

            var rows = new List<DoorRow>();
            foreach (int door in doors)
            {
                var r = new DoorRow { door = door, now = "Empty", nowColor = Dim, next = "" };
                DockAppointment current = null;
                if (docked.TryGetValue(door, out var truck))
                {
                    if (truck.IsOutbound)
                    {
                        current = schedule != null && !string.IsNullOrEmpty(truck.OutboundAppointmentId) ? schedule.FindById(truck.OutboundAppointmentId) : null;
                        var os = current?.OrderIds?.Select(id => orders.TryGetValue(id, out var o) ? o : null).Where(o => o != null).ToList() ?? new List<OrderData>();
                        string name = os.Count > 0 ? os[0].OrderNumber + (os.Count > 1 ? $" +{os.Count - 1}" : "") : "Outbound";
                        int need = os.Sum(o => o.TotalUnits), got = os.Sum(o => o.TotalUnitsPicked);
                        bool loaded = os.Count > 0 && os.All(o => o.Status == OrderData.OrderStatus.Loaded);
                        r.now = loaded ? $"{name} loaded, ready to go" : $"{name} loading, {(need > 0 ? got * 100 / need : 0)}% picked";
                        r.nowColor = loaded ? Green : Ink;
                    }
                    else
                    {
                        string po = truck.AssignedShipment != null ? "PO " + truck.AssignedShipment.PONumber : "Inbound";
                        r.now = truck.AwaitingOffload ? $"{po} waiting to unload" : $"{po} unloading";
                        r.nowColor = truck.AwaitingOffload ? Amber : Ink;
                    }
                    if (current != null && schedule != null && !schedule.IsComplete(current) && now > schedule.DeadlineMinute(current))
                    { r.alarm = true; r.nowColor = new Color(1f, 0.55f, 0.5f); r.now += " (late)"; }
                }

                if (schedule != null)
                {
                    var next = schedule.Appointments
                        .Where(a => a != null && a.DoorNumber == door && !a.Parked && !a.IsHold && !a.ClosedOut && a != current && !schedule.IsComplete(a)
                                    && a.Day * 1440 + a.StartMinute + DockScheduleService.BlockMinutes > now)
                        .OrderBy(a => a.Day * 1440 + a.StartMinute).FirstOrDefault();
                    if (next != null)
                    {
                        string what = next.Kind == AppointmentKind.Inbound
                            ? (string.IsNullOrEmpty(next.ShipmentPoNumber) ? "Inbound" : "PO " + next.ShipmentPoNumber)
                            : (next.OrderIds != null && next.OrderIds.Count > 0 && orders.TryGetValue(next.OrderIds[0], out var no) ? no.OrderNumber : (next.CustomerName ?? "Outbound"));
                        string day = next.Day == clock.Day ? "" : (next.Day == clock.Day + 1 ? "tomorrow " : $"day {next.Day} ");
                        r.next = $"Next: {what}, {day}{next.StartMinute / 60:00}:{next.StartMinute % 60:00}";
                    }
                    else r.next = "Next: nothing booked";
                }
                rows.Add(r);
            }

            string sig = string.Join("|", rows.Select(r => $"{r.door}:{r.now}:{r.next}:{r.alarm}"));
            if (sig == _boardSig) return;
            _boardSig = sig;
            _boardRows.Clear();
            if (rows.Count == 0) { _boardRows.Add(Text("No dock doors built yet.", 13, Dim)); return; }
            foreach (var r in rows) _boardRows.Add(DoorRowView(r));
        }

        VisualElement DoorRowView(DoorRow r)
        {
            var row = new VisualElement { pickingMode = PickingMode.Position };
            row.style.flexDirection = FlexDirection.Row; row.style.alignItems = Align.Center;
            row.style.paddingTop = row.style.paddingBottom = 4; row.style.paddingLeft = 4;
            row.style.borderTopLeftRadius = row.style.borderTopRightRadius = row.style.borderBottomLeftRadius = row.style.borderBottomRightRadius = 6;
            if (r.alarm) row.style.backgroundColor = new Color(0.45f, 0.08f, 0.08f, 0.6f);
            var num = Text(r.door.ToString(), 18, Color.white, true);
            Pill(num, r.alarm ? Red : new Color(0.20f, 0.32f, 0.48f), 15); num.style.width = 30; num.style.height = 30; num.style.marginRight = 8;
            row.Add(num);
            var col = new VisualElement { pickingMode = PickingMode.Ignore }; col.style.flexGrow = 1; col.style.flexShrink = 1;
            col.Add(Text(r.now, 14, r.nowColor, true));
            if (!string.IsNullOrEmpty(r.next)) col.Add(Text(r.next, 12, Dim));
            row.Add(col);
            row.tooltip = $"Door {r.door}: click to go there.";
            int door = r.door;
            row.RegisterCallback<ClickEvent>(_ => { var spot = HudAlertsRuntime.DoorSpot(door); if (spot.HasValue) FlyTo(spot.Value); });
            row.RegisterCallback<PointerEnterEvent>(_ => { if (!r.alarm) row.style.backgroundColor = new Color(1f, 1f, 1f, 0.06f); });
            row.RegisterCallback<PointerLeaveEvent>(_ => row.style.backgroundColor = r.alarm ? new Color(0.45f, 0.08f, 0.08f, 0.6f) : Color.clear);
            return row;
        }
    }
}
