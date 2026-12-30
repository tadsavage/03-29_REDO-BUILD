using System.Linq;
using GameCore.Hud;
using GameCore.Inventory;
using GameCore.Labor;
using GameCore.Services;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

/// <summary>
/// Click a stock pallet and its own label opens beside it: item art on a wooden pallet, the vendor, how full it is, a status stamp, where it is
/// and where it goes, the order that has it, and its Load ID as a barcode (look A, picked by Mr Savage 2026-12-23). One card at a time; it follows
/// the pallet and stays live. X, Escape, Tab, a right-click on it, the same pallet again or a click elsewhere closes it. Never pauses.
/// Pallets already picked for an order keep <see cref="OrderPalletCard"/>. The wording is in <see cref="PalletCardText"/>.
/// </summary>
public class PalletCard : MonoBehaviour
{
    private const float Width = 420f, RefreshSeconds = 0.25f;
    private static readonly Color32 Navy = new(0x12, 0x1A, 0x24, 255), Rim = new(0x5C, 0x9B, 0xC4, 255), Strip = new(0x1E, 0x28, 0x34, 255),
        Paper = new(0xF3, 0xEA, 0xD6, 255), Ink = new(0x1B, 0x24, 0x30, 255), Faint = new(0x7B, 0x6C, 0x50, 255), Sub = new(0x8F, 0xB0, 0xC8, 255),
        Soft = new(0xA9, 0xBF, 0xD0, 255), Off = new(0x96, 0xAA, 0xBA, 255), Orange = new(0xF0, 0x7E, 0x2D, 255), OrderBg = new(0x8A, 0x46, 0x14, 255),
        Wood = new(0xC9, 0x9A, 0x5F, 255), WoodMid = new(0xB5, 0x85, 0x4C, 255), WoodDark = new(0x8F, 0x66, 0x38, 255), Tape = new(0xEA, 0xD2, 0xA8, 255);

    private static PalletCard _instance;
    private static int _clickFrame = -1;   // the frame a pallet took the click: that press is not a "click elsewhere"

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { _instance = null; _clickFrame = -1; }

    public static bool IsOpen => _instance != null && _instance.Showing;

    private GameObject _pallet;
    private VisualElement _card, _art, _box, _vendorArt, _vendorNone, _fill, _stamp, _arrow, _order;
    private Label _name, _item, _vendor, _cases, _of, _stampText, _say, _here, _hereSub, _to, _toSub, _job, _orderNo, _customer, _due, _load, _date;
    private Button _dump;
    private System.Action _dumpDo;
    private Barcode _bars;
    private EmployeeInfoUI _infoUI;
    private PlacementStateMachine _tools;
    private Camera _cam;
    private float _nextRefresh;
    private Vector2 _drag;
    private bool _dragging;

    private bool Showing => _pallet != null && _card != null && _card.panel != null && _card.style.display == DisplayStyle.Flex;

    /// <summary>A click on a stock pallet: opens its card, switches to it, or closes it when it is the one already open.</summary>
    public static void Click(GameObject pallet)
    {
        if (pallet == null) return;
        _clickFrame = Time.frameCount;
        if (_instance == null) _instance = new GameObject("PalletCard").AddComponent<PalletCard>();
        if (_instance.Showing && _instance._pallet == pallet) Close();
        else _instance.Open(pallet);
    }

    public static void Close()
    {
        if (!IsOpen) { if (_instance != null) _instance._pallet = null; return; }
        _instance.Hide();
        HudFx.Sound("UI_Close");
    }

    private void Open(GameObject pallet)
    {
        if (_card != null && _card.panel == null) { _card.RemoveFromHierarchy(); _card = null; }   // the HUD rebuilt its tree: start fresh on the live one
        if (_card == null && !Build()) return;
        _pallet = pallet;
        _drag = Vector2.zero;
        _dragging = false;
        _stampText.text = "";
        _card.style.display = DisplayStyle.Flex;
        _card.BringToFront();
        Refresh();
        Place();
        HudFx.Sound("UIClick");
        HudFx.Pop(_card, 1.05f, 180);
    }

    private void Hide()
    {
        _pallet = null;
        _dragging = false;
        if (_card != null) _card.style.display = DisplayStyle.None;
    }

    private void OnDestroy() { _card?.RemoveFromHierarchy(); if (_instance == this) _instance = null; }

    private void LateUpdate()
    {
        if (_card == null || _card.style.display != DisplayStyle.Flex) return;
        if (_pallet == null || !_pallet.activeInHierarchy || _card.panel == null) { Hide(); return; }

        if (_tools == null) _tools = FindAnyObjectByType<PlacementStateMachine>();
        if (_tools != null && !(_tools.CurrentState is IdleState)) { Hide(); return; }   // building / moving: the clicks belong to that

        if (WorldClickPick.LeftClick && _clickFrame != Time.frameCount && !UIInputGuard.IsPointerOverUIToolkit()) { Close(); return; }

        // It became order freight while the card was open: that pallet's own card is the order card.
        var outbound = _pallet.GetComponent<OutboundPalletBuilder>();
        if (outbound != null && !string.IsNullOrEmpty(outbound.OrderId)) { Hide(); OrderPalletCard.Pin(outbound, false); return; }

        if (Time.unscaledTime >= _nextRefresh) Refresh();
        Place();
    }

    // ── What it says ─────────────────────────────────────────────────────────

    private void Refresh()
    {
        _nextRefresh = Time.unscaledTime + RefreshSeconds;
        ServiceLocator.TryGet(out InventoryService inv);
        ServiceLocator.TryGet(out OrderService orders);

        var link = _pallet.GetComponent<PalletMasterLink>();
        var record = link != null ? inv?.GetPallet(link.PalletId) : null;
        var data = _pallet.GetComponent<PalletData>();
        var builder = _pallet.GetComponent<PalletBuilder>();

        string skuId = record?.SkuId ?? (data != null ? data.ItemNumber : null);
        var sku = !string.IsNullOrEmpty(skuId) ? inv?.GetSkuData(skuId) : null;
        if (sku == null) sku = DockPalletUtility.GetSkuForPallet(_pallet);
        if (string.IsNullOrEmpty(skuId) && sku != null) skuId = sku.ItemNumber.ToString();
        int cases = record != null ? record.Quantity : data != null ? data.CaseQuantity : builder != null ? builder.TotalCases : 0;
        int full = sku != null && sku.Ti > 0 && sku.Hi > 0 ? sku.Ti * sku.Hi : 0;

        _name.text = sku != null && !string.IsNullOrEmpty(sku.ItemDescription) ? sku.ItemDescription : cases > 0 ? "Unknown item" : "Empty pallet";
        _item.text = string.IsNullOrEmpty(skuId) ? "No item number" : sku != null ? $"Item {skuId} · {CommodityRules.Name(sku.Commodity)}" : $"Item {skuId}";
        var icon = sku != null ? sku.Icon : null;
        Picture(_art, icon);
        _box.style.display = icon == null ? DisplayStyle.Flex : DisplayStyle.None;

        var vendor = record != null ? VendorRegistry.Load()?.GetById(record.VendorId) : null;
        Picture(_vendorArt, vendor != null ? vendor.Icon : null);
        _vendorNone.style.display = vendor != null && vendor.Icon != null ? DisplayStyle.None : DisplayStyle.Flex;
        _vendor.text = vendor != null ? vendor.DisplayName
                     : record != null && record.VendorId == ShipmentService.RushSupplierId ? "Rush Courier" : "Not recorded";

        _cases.text = cases.ToString();
        _of.text = full > 0 && cases <= full ? $"of {full} cases" : cases == 1 ? "case" : "cases";
        _fill.style.width = Length.Percent(full > 0 ? Mathf.Clamp01(cases / (float)full) * 100f : cases > 0 ? 100f : 0f);

        var f = Facts(record, out var task);
        _date.text = SpoilageService.Active && record != null && sku != null && cases > 0 ? SpoilageRules.CardLine(record.ExpirationDayNumber, SpoilageService.Today, f.Rotten)
            + (!f.Rotten && CoolingService.IsCold(_pallet.transform.position) ? ", in the cold" : "") : "";
        if (_date.text != "" && !f.Rotten && ColdChain.Needs(sku.Commodity))
            _date.text += "\n" + ColdChain.CardLine(CoolingService.TempAt(_pallet.transform.position), record.WarmHours, record.ColdHours);
        _date.style.whiteSpace = WhiteSpace.Normal;
        _date.style.display = _date.text != "" && !f.Rotten ? DisplayStyle.Flex : DisplayStyle.None;
        _date.style.color = record != null && record.ExpirationDayNumber >= 0 && SpoilageRules.DaysLeft(record.ExpirationDayNumber, SpoilageService.Today) <= 1 ? (Color)new Color32(0xB8, 0x2A, 0x1E, 255) : (Color)Ink;
        DumpButton(record, f);
        string stamp = PalletCardText.Stamp(f);
        if (_stampText.text != stamp)
        {
            bool changed = _stampText.text != "";
            _stampText.text = stamp;
            var c = f.Rotten ? (Color)new Color32(0xB8, 0x2A, 0x1E, 255) : StampColor(f.State);
            _stampText.style.color = c;
            Border(_stamp, 3, c);
            if (changed) HudFx.Pop(_stamp, 1.35f);   // stamped again: the status changed while you watch
        }
        _say.text = PalletCardText.Sentence(f);

        var here = PalletCardText.Here(f);
        _here.text = here.title; _hereSub.text = here.sub;
        var going = PalletCardText.Going(f);
        _to.text = going.title; _toSub.text = going.sub;
        bool moving = going.job != null;
        _to.style.color = moving ? Color.white : (Color)Off;
        _arrow.style.display = moving ? DisplayStyle.Flex : DisplayStyle.None;
        _job.text = going.job ?? "";

        var order = ClaimedBy(orders, record, f, task, out int more);
        _order.style.display = order != null ? DisplayStyle.Flex : DisplayStyle.None;
        if (order != null)
        {
            _orderNo.text = string.IsNullOrEmpty(order.OrderNumber) ? "Order" : order.OrderNumber;
            _customer.text = more > 0 ? $"{order.CustomerName}  +{more} more order{(more == 1 ? "" : "s")}" : order.CustomerName;
            _due.text = Due(order);
        }

        string load = record?.LoadId;
        _load.text = string.IsNullOrEmpty(load) ? "No Load ID yet" : $"Load {load}";
        _bars.Code = string.IsNullOrEmpty(load) ? "" : load;
    }

    /// <summary>Rotten: send it to the dumpster. Already on the list with no dumpster ordered: call the waste company.</summary>
    private void DumpButton(PalletMasterRecord record, PalletFacts f)
    {
        bool listed = f.Task == WorkTaskType.Dump, call = listed && f.DumpDoor == 0;
        bool show = f.Rotten && (call || (!listed && f.Spot != PalletSpot.Forks && f.Spot != PalletSpot.Trailer));
        _dump.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
        if (!show) return;
        string no = call ? null : WasteService.WhyNotDump(record);
        _dump.text = no ?? (call ? "Order a dumpster" : "Dump it");
        _dump.SetEnabled(no == null);
        if (call) _dumpDo = WasteUI.Open;
        else _dumpDo = () => { WasteService.Dump(record, WasteService.WhereIs(record)); HudFx.Sound("UIClick"); Refresh(); };
    }

    private PalletFacts Facts(PalletMasterRecord record, out WorkTask task)
    {
        var f = new PalletFacts { State = PalletLifecycleResolver.Resolve(_pallet), Rotten = SpoilageService.IsRotten(record), Burnt = record != null && FireService.IsBurnt(record.PalletId), Rats = record != null && PestService.IsRuined(record.PalletId), DumpDoor = WasteService.Door, DumpReady = WasteService.Stage == DumpsterStage.Here };
        if (f.Rotten && !f.Burnt && !f.Rats && record != null)
        {
            f.Frozen = SpoilageService.IsFrozen(record);
            f.ColdWhy = ColdChain.Verdict(record.WarmHours, record.ColdHours);
        }
        task = null;
        if (record != null && ServiceLocator.TryGet(out WorkQueueSystem queue) && queue != null)
            foreach (var t in queue.Tasks)
            {
                if (t.PalletId != record.PalletId || t.Status == WorkTaskStatus.Complete || t.Status == WorkTaskStatus.Cancelled) continue;
                if (t.Type != WorkTaskType.Receive && t.Type != WorkTaskType.Putaway && t.Type != WorkTaskType.Replenish && t.Type != WorkTaskType.PalletPick && t.Type != WorkTaskType.Dump) continue;
                if (task == null || (t.Status == WorkTaskStatus.Assigned && task.Status != WorkTaskStatus.Assigned)) task = t;
            }
        if (task != null)
        {
            f.Task = task.Type;
            f.TaskStatus = task.Status;
            f.To = task.ToLocation;
            f.Worker = NameOf(EmployeeRegistry.Instance != null ? EmployeeRegistry.Instance.GetByGuid(task.AssignedToEmployeeGuid) : null);
        }

        var pos = _pallet.transform.position;
        var machine = _pallet.GetComponentInParent<MHEOperatorSlot>();
        if (machine != null)
        {
            f.Spot = PalletSpot.Forks;
            var battery = machine.GetComponent<EquipmentBattery>();
            string kind = battery != null ? battery.KindName : "MACHINE";
            f.Machine = kind.Substring(0, 1) + kind.Substring(1).ToLowerInvariant();
            f.Driver = NameOf(machine.CurrentOperator);
        }
        else if (_pallet.GetComponentInParent<TruckController>() != null) f.Spot = PalletSpot.Trailer;
        else if (!PalletLifecycleResolver.IsAtRest(_pallet.transform)) f.Spot = PalletSpot.Forks;
        else
        {
            // Rack levels share x and z: the height has to match too.
            LocationData slot = null; float best = 0.9f * 0.9f;
            foreach (var l in LocationRegistry.All)
            {
                if (l == null) continue;
                var d = l.WorldPosition - pos;
                if (Mathf.Abs(d.y) > 0.8f) continue;
                float sq = d.x * d.x + d.z * d.z;
                if (sq < best) { best = sq; slot = l; }
            }
            var grid = SceneLookup.Grid;
            if (slot != null) { f.Spot = slot.Type == LocationType.Pick ? PalletSpot.PickFace : PalletSpot.Rack; f.SpotCode = slot.Address; }
            else if (grid != null && LaneNamingService.TryGetSlot(grid.WorldToCell(pos), out var lane)) { f.Spot = PalletSpot.Lane; f.SpotCode = lane.Name; }
        }
        return f;
    }

    /// <summary>The order that has this pallet: named by its pallet pick, or (a pick face) the released orders still taking cases of the item.</summary>
    private static OrderData ClaimedBy(OrderService orders, PalletMasterRecord record, PalletFacts f, WorkTask task, out int more)
    {
        more = 0;
        if (orders == null || record == null) return null;
        if (task != null && !string.IsNullOrEmpty(task.OrderId)) return orders.ActiveOrders.FirstOrDefault(o => o.OrderId == task.OrderId);
        if (f.State != PalletLifecycle.Reserved || f.Spot != PalletSpot.PickFace) return null;
        OrderData first = null;
        foreach (var o in orders.ActiveOrders)
        {
            if (o == null || !o.ReleasedToFloor || o.Status == OrderData.OrderStatus.Shipped || o.Status == OrderData.OrderStatus.Cancelled) continue;
            if (!o.LineItems.Any(li => li.SkuId == record.SkuId && orders.SelectableRemaining(o, li) > 0)) continue;
            if (first == null) first = o; else more++;
        }
        return first;
    }

    private static string Due(OrderData order)
    {
        if (ServiceLocator.TryGet(out DockScheduleService dock) && dock != null)
        {
            var appt = dock.FindForOrder(order.OrderId);
            if (appt != null) { int m = dock.DeadlineMinute(appt); return $"Due day {m / 1440}, {m % 1440 / 60:00}:{m % 60:00}"; }
        }
        return $"Due day {order.DueDay}";
    }

    private static string NameOf(EmployeeIdentity who) => who != null && who.Record != null ? who.Record.employeeName : null;

    private static Color StampColor(PalletLifecycle s) => s switch
    {
        PalletLifecycle.Unknown => new Color32(0x5F, 0x68, 0x73, 255),
        PalletLifecycle.Available => new Color32(0x2F, 0x7D, 0x3B, 255),
        PalletLifecycle.Reserved => new Color32(0xB5, 0x62, 0x1A, 255),
        _ => new Color32(0x25, 0x68, 0x9C, 255),
    };

    // ── Where it sits ────────────────────────────────────────────────────────

    /// <summary>Beside the pallet (left of it when the right side has no room), inside the screen, clear of the top bar and the dock.</summary>
    private void Place()
    {
        if (_cam == null || !_cam.isActiveAndEnabled) _cam = Camera.main;
        var panel = _card.panel;
        if (_cam == null || panel == null || _pallet == null) return;
        var world = _pallet.transform.position + Vector3.up * 0.8f;
        if (_cam.WorldToViewportPoint(world).z <= 0.2f) return;   // behind the camera: stay where it was

        Vector2 p = RuntimePanelUtils.CameraTransformWorldToPanel(panel, world, _cam);
        Vector2 edge = RuntimePanelUtils.CameraTransformWorldToPanel(panel, world + _cam.transform.right * 1.1f, _cam);
        float gap = Mathf.Max(24f, edge.x - p.x + 14f);
        float h = _card.resolvedStyle.height; if (float.IsNaN(h) || h < 1f) h = 480f;
        float pw = panel.visualTree.layout.width, ph = panel.visualTree.layout.height;
        float left = p.x + gap + Width <= pw - 8f ? p.x + gap : p.x - gap - Width;
        _card.style.left = Mathf.Clamp(left + _drag.x, 8f, Mathf.Max(8f, pw - Width - 8f));
        _card.style.top = Mathf.Clamp(p.y - h * 0.5f + _drag.y, 70f, Mathf.Max(70f, ph - h - 120f));
    }

    // ── How it is drawn ──────────────────────────────────────────────────────

    private bool Build()
    {
        if (_infoUI == null) _infoUI = FindAnyObjectByType<EmployeeInfoUI>();
        var host = _infoUI != null ? _infoUI.HudRoot : null;
        if (host == null) return false;

        _card = new VisualElement { name = "pallet-card", pickingMode = PickingMode.Position };
        _card.style.position = Position.Absolute;
        _card.style.width = Width;
        _card.style.backgroundColor = (Color)Navy;
        Pad(_card, 14, 14);
        Border(_card, 3, Rim);
        Round(_card, 10);
        _card.style.display = DisplayStyle.None;
        _card.RegisterCallback<PointerDownEvent>(e =>
        {
            if (e.button == 1) Close();
            else if (e.button == 0 && !(e.target is Button)) { _dragging = true; _card.CapturePointer(e.pointerId); }
            e.StopPropagation();
        });
        _card.RegisterCallback<PointerMoveEvent>(e => { if (_dragging) { _drag += (Vector2)e.deltaPosition; Place(); e.StopPropagation(); } });
        _card.RegisterCallback<PointerUpEvent>(e => { _dragging = false; if (_card.HasPointerCapture(e.pointerId)) _card.ReleasePointer(e.pointerId); });
        _card.RegisterCallback<PointerCaptureOutEvent>(_ => _dragging = false);

        // Name + X
        var head = Row(_card, Align.FlexStart);
        var titles = Col(head); titles.style.flexGrow = 1; titles.style.flexShrink = 1;
        _name = Text(titles, 25, Color.white, true);
        _item = Text(titles, 14, Sub, false);
        var x = new Button(Close) { text = "X", focusable = false };
        x.style.width = 30; x.style.height = 28; x.style.flexShrink = 0;
        x.style.marginLeft = 10; x.style.marginRight = x.style.marginTop = x.style.marginBottom = 0;
        Pad(x, 0, 0); Border(x, 0, Color.clear); Round(x, 4);
        x.style.backgroundColor = new Color(0.8f, 0.13f, 0.13f); x.style.color = Color.white;
        ReadableFont.Apply(x, true, 15);
        head.Add(x);

        // The paper label
        var label = Row(_card, Align.FlexStart);
        label.style.backgroundColor = (Color)Paper; label.style.marginTop = 10; Pad(label, 12, 12); Round(label, 6);
        var left = Col(label); left.style.width = 158; left.style.alignItems = Align.Center; left.style.flexShrink = 0; left.style.marginRight = 12;
        _art = new VisualElement { pickingMode = PickingMode.Ignore };
        _art.style.width = _art.style.height = 140; _art.style.flexShrink = 0; _art.style.marginBottom = -4;
        left.Add(_art);
        _box = Drawing(_art, 140, 140, DrawBox);
        Drawing(left, 158, 19, DrawWood);

        var info = Col(label); info.style.flexGrow = 1; info.style.flexShrink = 1; info.style.flexBasis = 0;
        var vend = Row(info, Align.Center);
        vend.style.minHeight = 54;
        _vendorArt = new VisualElement { pickingMode = PickingMode.Ignore };
        _vendorArt.style.width = _vendorArt.style.height = 52; _vendorArt.style.flexShrink = 0; _vendorArt.style.marginRight = 8;
        vend.Add(_vendorArt);
        _vendorNone = Drawing(_vendorArt, 52, 52, DrawDashedRing);
        var q = Text(_vendorNone, 24, new Color32(0x8C, 0x7B, 0x5C, 255), true);
        q.text = "?"; q.style.unityTextAlign = TextAnchor.MiddleCenter; q.style.width = 52; q.style.height = 52;
        var vt = Col(vend); vt.style.flexShrink = 1; vt.style.flexGrow = 1; vt.style.flexBasis = 0;
        Text(vt, 11, Faint, false).text = "SUPPLIED BY";
        _vendor = Text(vt, 15, Ink, true);

        var qty = Row(info, Align.FlexEnd); qty.style.marginTop = 4;
        _cases = Text(qty, 30, Ink, true); _cases.style.marginBottom = -4;
        _of = Text(qty, 14, Ink, false); _of.style.marginLeft = 6; _of.style.marginBottom = 1;
        var track = new VisualElement { pickingMode = PickingMode.Ignore };
        track.style.height = 8; track.style.flexShrink = 0; track.style.marginTop = 4; track.style.overflow = Overflow.Hidden;
        track.style.backgroundColor = (Color)new Color32(0xD8, 0xCB, 0xAD, 255); Round(track, 4);
        info.Add(track);
        _fill = new VisualElement { pickingMode = PickingMode.Ignore };
        _fill.style.height = 8; _fill.style.backgroundColor = (Color)new Color32(0x3F, 0x7F, 0xAE, 255);
        track.Add(_fill);
        _date = Text(info, 14, Ink, true); _date.style.marginTop = 7;
        _stamp = new VisualElement { pickingMode = PickingMode.Ignore };
        _stamp.style.alignSelf = Align.FlexStart; _stamp.style.marginTop = 12; Pad(_stamp, 9, 2); Round(_stamp, 5);
        _stamp.style.rotate = new Rotate(-4f);
        info.Add(_stamp);
        _stampText = Text(_stamp, 17, Ink, true); _stampText.style.whiteSpace = WhiteSpace.NoWrap;

        _say = Text(_card, 15, new Color32(0xDC, 0xE8, 0xF2, 255), false);
        _say.style.marginTop = 11; _say.style.marginBottom = 11; _say.style.marginLeft = 2;

        _dump = new Button(() => _dumpDo?.Invoke()) { focusable = false };
        _dump.style.height = 38; _dump.style.flexShrink = 0; _dump.style.marginLeft = _dump.style.marginRight = _dump.style.marginTop = 0; _dump.style.marginBottom = 11;
        Pad(_dump, 12, 0); Border(_dump, 0, Color.clear); Round(_dump, 6);
        _dump.style.backgroundColor = (Color)new Color32(0x4C, 0x7A, 0x1C, 255); _dump.style.color = Color.white;
        ReadableFont.Apply(_dump, true, 17);
        _card.Add(_dump);

        // Here now -> going to
        var route = Row(_card, Align.FlexStart);
        route.style.backgroundColor = (Color)Strip; Pad(route, 12, 10); Round(route, 6);
        (_here, _hereSub) = Stop(route, "HERE NOW", TextAnchor.UpperLeft);
        var mid = Col(route); mid.style.width = 92; mid.style.flexShrink = 0; mid.style.alignItems = Align.Center; mid.style.paddingTop = 18;
        _arrow = Col(mid); _arrow.style.alignItems = Align.Center;
        Drawing(_arrow, 84, 14, DrawArrow);
        _job = Text(_arrow, 13, new Color32(0xF0, 0xA5, 0x5B, 255), false);
        (_to, _toSub) = Stop(route, "GOING TO", TextAnchor.UpperRight);

        // The order that has it
        _order = Row(_card, Align.Center);
        _order.style.backgroundColor = (Color)OrderBg; _order.style.marginTop = 8; Pad(_order, 12, 8); Round(_order, 6);
        _orderNo = Text(_order, 19, Color.white, true); _orderNo.style.flexShrink = 0;
        _customer = Text(_order, 14, new Color32(0xFF, 0xE9, 0xD6, 255), false);
        _customer.style.flexGrow = 1; _customer.style.flexShrink = 1; _customer.style.flexBasis = 0; _customer.style.marginLeft = _customer.style.marginRight = 10;
        _due = Text(_order, 13, new Color32(0xFF, 0xE0, 0xC4, 255), false); _due.style.flexShrink = 0;

        // Load ID barcode
        var lp = Row(_card, Align.Center);
        lp.style.backgroundColor = (Color)Paper; lp.style.marginTop = 10; Pad(lp, 10, 5); Round(lp, 4);
        _bars = new Barcode(Ink); lp.Add(_bars);
        _load = Text(lp, 13, Ink, false); _load.style.flexShrink = 0; _load.style.marginLeft = 12;

        host.Add(_card);
        return true;
    }

    private static (Label, Label) Stop(VisualElement route, string caption, TextAnchor align)
    {
        var c = Col(route); c.style.flexGrow = 1; c.style.flexShrink = 1; c.style.flexBasis = 0;
        var cap = Text(c, 11, Sub, false); cap.text = caption; cap.style.unityTextAlign = align;
        var main = Text(c, 19, Color.white, true); main.style.unityTextAlign = align;
        var sub = Text(c, 13, Soft, false); sub.style.unityTextAlign = align;
        return (main, sub);
    }

    private static void Picture(VisualElement el, Sprite s)
    {
        if (ReferenceEquals(el.userData, s) && el.userData != null) return;
        el.userData = s;
        el.style.backgroundImage = s != null ? new StyleBackground(s) : new StyleBackground(StyleKeyword.None);
        el.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);
        el.style.backgroundRepeat = new BackgroundRepeat(Repeat.NoRepeat, Repeat.NoRepeat);
        el.style.backgroundPositionX = new BackgroundPosition(BackgroundPositionKeyword.Center);
        el.style.backgroundPositionY = new BackgroundPosition(BackgroundPositionKeyword.Bottom);
    }

    private static VisualElement Row(VisualElement parent, Align align)
    { var e = Col(parent); e.style.flexDirection = FlexDirection.Row; e.style.alignItems = align; return e; }

    private static VisualElement Col(VisualElement parent)
    { var e = new VisualElement { pickingMode = PickingMode.Ignore }; parent.Add(e); return e; }

    private static Label Text(VisualElement parent, int size, Color color, bool bold)
    {
        var l = new Label { pickingMode = PickingMode.Ignore };
        ReadableFont.Apply(l, bold, size);
        l.style.color = color; l.style.whiteSpace = WhiteSpace.Normal;
        l.style.marginLeft = l.style.marginRight = l.style.marginTop = l.style.marginBottom = 0;
        Pad(l, 0, 0);
        parent.Add(l);
        return l;
    }

    private static void Pad(VisualElement e, float x, float y)
    { e.style.paddingLeft = e.style.paddingRight = x; e.style.paddingTop = e.style.paddingBottom = y; }

    private static void Round(VisualElement e, float r)
    { e.style.borderTopLeftRadius = e.style.borderTopRightRadius = e.style.borderBottomLeftRadius = e.style.borderBottomRightRadius = r; }

    private static void Border(VisualElement e, float w, Color c)
    {
        e.style.borderTopWidth = e.style.borderBottomWidth = e.style.borderLeftWidth = e.style.borderRightWidth = w;
        e.style.borderTopColor = e.style.borderBottomColor = e.style.borderLeftColor = e.style.borderRightColor = c;
    }

    private static VisualElement Drawing(VisualElement parent, float w, float h, System.Action<Painter2D> draw)
    {
        var e = Col(parent);
        e.style.width = w; e.style.height = h; e.style.flexShrink = 0;
        e.generateVisualContent += ctx => draw(ctx.painter2D);
        return e;
    }

    private static void Poly(Painter2D p, Color c, params float[] xy)
    {
        p.fillColor = c;
        p.BeginPath();
        p.MoveTo(new Vector2(xy[0], xy[1]));
        for (int i = 2; i < xy.Length; i += 2) p.LineTo(new Vector2(xy[i], xy[i + 1]));
        p.ClosePath();
        p.Fill();
    }

    private static void Rect(Painter2D p, Color c, float x, float y, float w, float h) => Poly(p, c, x, y, x + w, y, x + w, y + h, x, y + h);

    private static void DrawWood(Painter2D p)
    {
        Rect(p, Wood, 0, 0, 158, 6);
        foreach (float x in new[] { 4f, 69f, 134f }) Rect(p, WoodDark, x, 6, 20, 8);
        Rect(p, WoodMid, 0, 14, 158, 5);
    }

    /// <summary>A plain taped cardboard box for an item without a picture.</summary>
    private static void DrawBox(Painter2D p)
    {
        Poly(p, Wood, 12, 42, 70, 16, 128, 42, 70, 68);
        Poly(p, WoodMid, 12, 42, 70, 68, 70, 136, 12, 110);
        Poly(p, new Color32(0xA3, 0x74, 0x40, 255), 70, 68, 128, 42, 128, 110, 70, 136);
        Poly(p, Tape, 36, 31, 46, 27, 104, 53, 94, 57);
        Poly(p, Tape, 94, 57, 104, 53, 104, 74, 94, 78);
    }

    private static void DrawDashedRing(Painter2D p)
    {
        p.strokeColor = new Color32(0xA8, 0x98, 0x7A, 255); p.lineWidth = 2;
        for (int a = 0; a < 360; a += 24) { p.BeginPath(); p.Arc(new Vector2(26, 26), 24, a, a + 14); p.Stroke(); }
    }

    private static void DrawArrow(Painter2D p)
    {
        for (float x = 0; x < 70; x += 11) Rect(p, Orange, x, 5.5f, 7, 3);
        Poly(p, Orange, 74, 0, 84, 7, 74, 14);
    }

    /// <summary>Bars made from the Load ID: always the same for one pallet. Decoration, not a real code. Pale while there is no Load ID.</summary>
    internal sealed class Barcode : VisualElement
    {
        private readonly Color _ink;
        private string _code = "";
        public string Code { get => _code; set { if (_code == value) return; _code = value; MarkDirtyRepaint(); } }

        public Barcode(Color ink)
        {
            _ink = ink;
            pickingMode = PickingMode.Ignore;
            style.flexGrow = 1; style.height = 22; style.overflow = Overflow.Hidden;
            generateVisualContent += ctx =>
            {
                var r = contentRect; var p = ctx.painter2D;
                string s = _code == "" ? "0" : _code;
                var c = _ink; if (_code == "") c.a = 0.18f;
                float x = 0f;
                for (int i = 0; x < r.width - 5f; i++)
                {
                    int n = s[i % s.Length] * (i + 7);
                    float w = 1.4f + n % 3;
                    Rect(p, c, x, 0, w, r.height);
                    x += w + 1.6f + (n >> 2) % 3;
                }
            };
        }
    }
}
