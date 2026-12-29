using System;
using System.Collections.Generic;
using System.Linq;
using GameCore.Economy;
using GameCore.Inventory;
using GameCore.Services;
using UnityEngine;
using UnityEngine.UIElements;
using K = StaffUIKit;

/// <summary>
/// The Buyer at work: an animated card that plays when "BUY IT FOR ME" is pressed on the Scheduler.
/// She "calls" each vendor, keys the lines in one by one (a fill bar and the cases count up, the running total ticks), places the
/// purchase order and stamps it. Every line that lands rings a cha-ching and floats its cost up off the card; the vendor's and the
/// item's icons pop as money moves.
/// The real purchase orders are raised as each vendor's stamp lands, through <see cref="OrderBuyPlanner.Place"/>, so the Purchasing
/// screen, Item Listing and cash all agree afterwards. Nothing modal: the card sits over the Scheduler and closes itself.
/// (2026-12-13: drawn twice as big, Tad asked for it to be easier to read and more fun.)
/// </summary>
public static class BuyerShow
{
    private static VisualElement s_card;

    // Everything is drawn at this multiple of the old card (Tad: "double the size").
    private const int Z = 2;

    private static readonly Color SpendRed = new Color(0.93f, 0.27f, 0.22f);

    /// <summary>True while her card is up: the plan is made at the click but the POs land step by step, so a second click now would
    /// plan the same shortfall again (nothing is "inbound" yet) and order it twice.</summary>
    public static bool Busy => s_card != null && s_card.parent != null;

    // "Pause game while buying" (Tad, 2026-12-15): a checkbox beside DONE, remembered between sessions. While her card is up and it is
    // ticked the game clock stands still; closing the card (or un-ticking) gives the game its old speed back.
    private const string PausePref = "BuyerShow.PauseWhileBuying";
    private static bool s_pausedByUs;
    private static float s_speedBefore = 1f;

    private static void ApplyPause(bool want)
    {
        if (want)
        {
            if (s_pausedByUs || Time.timeScale <= 0f) return;   // already stopped (by us, or by the player's own pause)
            s_speedBefore = Time.timeScale;
            Time.timeScale = 0f;
            s_pausedByUs = true;
        }
        else if (s_pausedByUs)
        {
            s_pausedByUs = false;
            if (Time.timeScale <= 0f) Time.timeScale = Mathf.Max(0.01f, s_speedBefore);   // untouched since we paused it
        }
    }

    public static void Run(VisualElement anchor, IEnumerable<string> orderIds)
    {
        if (anchor?.panel == null) return;
        var availability = BuyerService.Check();
        if (!availability.Ok) return;   // the Scheduler button already told the player why
        if (Busy) { UIToast.Show("She's still on the phone - wait for her to finish.", 2f); return; }
        var buyer = availability.Buyer.Record;
        string buyerName = buyer.employeeName;

        int level = BuyerService.Level(buyer);
        var overlay = new VisualElement { pickingMode = PickingMode.Position };
        s_card = overlay;
        overlay.style.position = Position.Absolute;
        overlay.style.left = overlay.style.right = overlay.style.top = overlay.style.bottom = 0;
        overlay.style.alignItems = Align.Center;
        overlay.style.justifyContent = Justify.Center;
        overlay.style.backgroundColor = new Color(0, 0, 0, 0.35f);

        var card = new VisualElement();
        card.style.width = 560 * Z;
        card.style.maxHeight = Length.Percent(92);
        card.style.backgroundColor = K.Bg;
        K.Box(card, K.Orange, 2 * Z, 14 * Z);
        K.Pad(card, 16 * Z, 20 * Z);
        overlay.Add(card);

        var head = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center } };
        var who = new VisualElement { style = { flexGrow = 1 } };
        who.Add(K.Text((buyerName + " · " + BuyerService.Title(level)).ToUpper() + " AT THE COMPUTER", 18 * Z, K.Title, true));
        var status = K.Text("", 13 * Z, K.Subtle);
        who.Add(status);
        head.Add(who);
        card.Add(head);
        card.Add(K.Spacer(h: 10 * Z));

        var scroll = new ScrollView(ScrollViewMode.Vertical);
        scroll.style.flexGrow = 1;
        scroll.style.flexShrink = 1;
        card.Add(scroll);

        // Overall progress: the running total against everything she is about to spend.
        var overallTrack = MakeBar(out var overallFill, 14 * Z, K.Good);
        overallTrack.style.marginTop = 10 * Z;
        card.Add(overallTrack);

        var footer = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, marginTop = 8 * Z } };
        var totalLabel = K.Text("", 16 * Z, K.Good, true);
        totalLabel.style.flexGrow = 1;
        footer.Add(totalLabel);
        var pauseBox = new Toggle("Pause game while buying") { value = PlayerPrefs.GetInt(PausePref, 0) == 1 };
        pauseBox.style.marginRight = 14 * Z;
        pauseBox.style.flexShrink = 0;
        pauseBox.style.height = 28 * Z;
        pauseBox.style.marginTop = pauseBox.style.marginBottom = 0;
        pauseBox.style.alignItems = Align.Center;
        pauseBox.style.whiteSpace = WhiteSpace.NoWrap;
        pauseBox.style.fontSize = 13 * Z;
        pauseBox.style.color = K.Subtle;
        if (pauseBox.labelElement != null) { pauseBox.labelElement.style.color = K.Subtle; pauseBox.labelElement.style.minWidth = 0; pauseBox.labelElement.style.whiteSpace = WhiteSpace.NoWrap; pauseBox.labelElement.style.unityTextAlign = TextAnchor.MiddleLeft; pauseBox.labelElement.style.marginTop = pauseBox.labelElement.style.marginBottom = 0; pauseBox.labelElement.style.paddingTop = pauseBox.labelElement.style.paddingBottom = 0;pauseBox.labelElement.style.fontSize = 13 * Z; }
        pauseBox.RegisterValueChangedCallback(e => { PlayerPrefs.SetInt(PausePref, e.newValue ? 1 : 0); ApplyPause(e.newValue); });
        footer.Add(pauseBox);
        ApplyPause(pauseBox.value);
        // DONE is ALWAYS on screen (2026-12-15, Tad: the card got stuck open with no way out). Grey until she has placed every order,
        // then green; clicking it closes the card. Clicking the dim area outside the card (or Escape) also closes it, and finishes any
        // orders she had not got to yet in one go, so nothing is left half bought.
        var GreyBg = new Color(0.30f, 0.31f, 0.34f); var GreyText = new Color(0.58f, 0.60f, 0.64f);
        var GreenBg = new Color(0.18f, 0.62f, 0.30f); var GreenEdge = new Color(0.30f, 0.80f, 0.42f);
        var close = K.Text("DONE", 14 * Z, GreyText, true);
        close.style.unityTextAlign = TextAnchor.MiddleCenter;
        close.style.backgroundColor = GreyBg;
        close.style.height = 28 * Z; close.style.minWidth = 90 * Z;
        close.style.paddingLeft = close.style.paddingRight = 16 * Z;
        K.Box(close, new Color(0.42f, 0.43f, 0.47f), 2, 7 * Z);
        close.pickingMode = PickingMode.Position;
        footer.Add(close);
        card.Add(footer);
        bool allDone = false, dismissed = false;
        bool waiting = false;      // true while the "too small an order" question is up: the show holds until it is answered
        bool fastForward = false;  // true while the rest of the show is played instantly (closed early): no questions, small orders are left for the player
        VisualElement askPanel = null;
        BuyPo askedPo = null;      // the PO the open question is about
        Action resume = null;     // set below: carries on with the next step after a question is answered
        Action runRest = null;   // set below: plays every step that has not run yet, instantly
        void MarkDone()
        {
            allDone = true;
            close.style.backgroundColor = GreenBg;
            close.style.color = Color.white;
            K.Box(close, GreenEdge, 2, 7 * Z);
        }
        void Dismiss(string why = "")
        {
            if (dismissed) return;
            dismissed = true;
            Debug.LogWarning($"[BuyerShow] card closed ({why}); finished={allDone}");
            fastForward = true;
            if (askPanel != null) { askPanel.RemoveFromHierarchy(); askPanel = null; waiting = false; if (askedPo != null) askedPo.LeftForManual = true; askedPo = null; }   // an unanswered question = left for the player
            try { runRest?.Invoke(); } catch (Exception ex) { Debug.LogWarning("[BuyerShow] finishing the order on close failed: " + ex.Message); }
            Close(overlay);
        }
        close.RegisterCallback<PointerUpEvent>(e => { if (allDone) { Dismiss("DONE clicked"); e.StopPropagation(); } });
        overlay.RegisterCallback<PointerDownEvent>(e => { if (e.target == overlay) { Dismiss("clicked outside the card"); e.StopPropagation(); } });
        overlay.focusable = true;
        overlay.RegisterCallback<KeyDownEvent>(e => { if (e.keyCode == KeyCode.Escape) { Dismiss("Escape"); e.StopPropagation(); } });
        overlay.schedule.Execute(() => overlay.Focus()).StartingIn(50);

        anchor.panel.visualTree.Add(overlay);
        UIInputGuard.RaiseToFront(overlay);

        var plan = OrderBuyPlanner.Plan(orderIds, level);
        if (plan.IsEmpty)
        {
            status.text = "Nothing to buy.";
            foreach (var n in plan.Notes) scroll.Add(K.Text(n, 14 * Z, K.Subtle));
            MarkDone();
            overlay.schedule.Execute(() => Dismiss("nothing to buy")).StartingIn(4000);
            return;
        }

        // ── the show: a list of timed steps ───────────────────────────────────────────────────────────
        var steps = new List<(int delayMs, Action act)>();
        int running = 0, placed = 0, failed = 0, chings = 0, left = 0;
        int planTotal = Mathf.Max(1, plan.TotalCost);
        var registry = VendorRegistry.Load();
        steps.Add((600, () => status.text = "Checking what the order is short of..."));
        foreach (var po in plan.Pos)
        {
            var block = new VisualElement();
            block.style.backgroundColor = K.Card;
            K.Box(block, K.BlueEdge, 2 * Z, 10 * Z);
            K.Pad(block, 10 * Z, 12 * Z);
            block.style.marginBottom = 8 * Z;

            // Vendor header: its logo (pops as money moves) and name.
            var vendorRow = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center } };
            var vendorIcon = MakeIcon(registry != null ? registry.GetById(po.VendorId)?.Icon : null, 48 * Z);
            vendorRow.Add(vendorIcon);
            var vendorTitle = K.Text(po.VendorName, 16 * Z, K.Title, true);
            vendorTitle.style.marginLeft = 10 * Z;
            vendorRow.Add(vendorTitle);
            // The trailer for this PO fills up as each line is keyed in (the same truck graphic as the Purchasing screen, drawn double).
            var spacer = new VisualElement { style = { flexGrow = 1 } };
            vendorRow.Add(spacer);
            var truck = PurchasingPanel.BuildTruckFillBar(out var truckFill);
            truck.style.transformOrigin = new TransformOrigin(Length.Percent(100f), Length.Percent(50f), 0f);
            truck.style.scale = new StyleScale(new Scale(new Vector3(Z, Z, 1f)));
            truck.style.marginLeft = 0;
            truck.style.marginRight = 6 * Z;
            truck.style.marginTop = truck.style.marginBottom = 14 * Z;   // layout still sees the small box; leave room for the big one
            vendorRow.Add(truck);
            float truckWidth = (PurchasingPanel.TruckBoxRightFrac - PurchasingPanel.TruckBoxLeftFrac) * PurchasingPanel.TruckFillBarWidth;
            float truckSlots = Mathf.Max(1, TruckController.PalletSlotCount);
            int palletsSoFar = 0;
            block.Add(vendorRow);
            var poRef = po;
            steps.Add((800, () =>
            {
                status.text = $"Calling {poRef.VendorName}...";
                scroll.Add(block);
                Bulge(vendorIcon, 1.35f);
                scroll.scrollOffset = new Vector2(0, 99999);
            }));

            foreach (var line in po.Lines)
            {
                var l = line;
                int palletsBefore = palletsSoFar;
                palletsSoFar += l.Pallets;
                var row = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, marginTop = 6 * Z } };
                var itemIcon = MakeIcon(l.Row.Icon, 28 * Z);
                itemIcon.style.marginRight = 8 * Z;
                var name = K.Text(l.Row.Sku != null ? CommodityBar.Named(l.Row.Sku) : l.Row.Description, 13 * Z, K.Subtle);
                name.style.flexGrow = 1; name.style.flexShrink = 1; name.style.overflow = Overflow.Hidden;
                var lineBar = MakeBar(out var lineFill, 10 * Z, K.Good);
                lineBar.style.width = 70 * Z;
                lineBar.style.flexShrink = 0;
                lineBar.style.marginLeft = lineBar.style.marginRight = 6 * Z;
                var qty = K.Text("0 cs", 13 * Z, K.Title, true);
                qty.style.width = 64 * Z; qty.style.flexShrink = 0; qty.style.unityTextAlign = TextAnchor.MiddleRight;
                var cost = K.Text("", 13 * Z, K.Good, true);
                cost.style.width = 110 * Z; cost.style.flexShrink = 0; cost.style.unityTextAlign = TextAnchor.MiddleRight;
                row.Add(itemIcon); row.Add(name); row.Add(lineBar); row.Add(qty); row.Add(cost);
                steps.Add((800, () =>
                {
                    block.Add(row);
                    status.text = $"Keying in {l.Row.Description}...";
                    scroll.scrollOffset = new Vector2(0, 99999);
                    Bulge(itemIcon, 1.4f);
                    // Count the cases up (and fill the bar with them) over ~0.6 s.
                    int target = Mathf.Max(1, l.Cases), shown = 0;
                    IVisualElementScheduledItem t = null;
                    t = row.schedule.Execute(() =>
                    {
                        shown = Mathf.Min(target, shown + Mathf.Max(1, target / 14));
                        qty.text = $"{shown} cs";
                        lineFill.style.width = Length.Percent(100f * shown / target);
                        truckFill.style.width = Mathf.Clamp01((palletsBefore + l.Pallets * (shown / (float)target)) / truckSlots) * truckWidth;
                        if (shown >= target)
                        {
                            t.Pause();
                            cost.text = $"${l.Cost:N0}";
                            if (l.Slipped) { cost.text += "  oops"; cost.style.color = K.Warn; }
                            // The money moves: cha-ching, the numbers float up, both icons pop.
                            ChaChing(chings++);
                            Bulge(itemIcon, 1.5f);
                            Bulge(vendorIcon, 1.25f);
                            FloatMoney(overlay, cost, $"-${l.Cost:N0}", SpendRed);
                        }
                    }).Every(40);
                    if (l.GoodDeal || l.BadDeal)
                    {
                        name.text = $"{l.Row.Description}  ({(l.GoodDeal ? "deal -" : "bad deal +")}{Mathf.RoundToInt(Mathf.Abs(l.Deal) * 100)}%)";
                        name.style.color = l.GoodDeal ? new Color(1f, 0.55f, 0.82f) : K.Bad;
                        OrderBuyPlanner.AnnounceDeal(l, buyerName, level);
                    }
                    running += l.Cost;
                    totalLabel.text = $"Running total  ${running:N0}";
                    overallFill.style.width = Length.Percent(Mathf.Clamp01(running / (float)planTotal) * 100f);
                }));
            }
            if (po.PaddedToMinimum)
                steps.Add((450, () => block.Add(K.Text($"Topped up to {poRef.VendorName}'s {poRef.MinimumCases}-case minimum.", 12 * Z, K.Faint))));

            steps.Add((900, () =>
            {
                void PlaceNow(bool rush)
                {
                    status.text = rush ? "Placing the rush order..." : "Placing the order...";
                    poRef.Rush = rush;
                    bool ok = OrderBuyPlanner.Place(poRef);
                    bool booked = ok && OrderBuyPlanner.BookAtOrderDoor(poRef);
                    var stamp = K.Text(ok ? $"{(rush ? "RUSH " : "")}PO {poRef.PoNumber} PLACED  ${poRef.Cost:N0}" : "NOT PLACED: " + poRef.Failure, 14 * Z, ok ? K.Good : K.Bad, true);
                    stamp.style.marginTop = 6 * Z;
                    block.Add(stamp);
                    K.Box(block, ok ? K.Good : K.Bad, 2 * Z, 10 * Z);
                    if (ok)
                    {
                        placed++; BuyerService.AddExperience(buyer);
                        ChaChing(chings++ + 2);
                        Bulge(vendorIcon, 1.7f);
                        Bulge(stamp, 1.2f);
                        FloatMoney(overlay, stamp, $"-${poRef.Cost:N0}", SpendRed, big: true);
                        var slot = K.Text(booked ? $"Booked: {poRef.Booking}" : "Left in the unscheduled pool: " + poRef.BookingFailure, 12 * Z, booked ? K.Good : K.Warn);
                        block.Add(slot);
                        SystemsLogWindow.Log(booked
                            ? $"Buyer {(rush ? "rushed" : "booked")} PO {poRef.PoNumber} at {poRef.Booking}."
                            : $"Buyer could not slot PO {poRef.PoNumber}: {poRef.BookingFailure}", new Color(1f, 0.45f, 0.78f));
                    }
                    else failed++;
                    scroll.scrollOffset = new Vector2(0, 99999);
                }

                void LeaveForManual(bool explain)
                {
                    poRef.LeftForManual = true; left++;
                    K.Box(block, K.Warn, 2 * Z, 10 * Z);
                    if (explain) block.Add(K.Text($"Too small for {poRef.VendorName} to release ({poRef.TotalCases} cases, ${poRef.Cost:N0}). Left for you to order by hand.", 12 * Z, K.Warn));
                    scroll.scrollOffset = new Vector2(0, 99999);
                }

                if (!poRef.BelowMinimum) { PlaceNow(false); return; }
                if (fastForward) { LeaveForManual(true); return; }

                // Under the vendor's minimum even after topping it up: she cannot order it. Ask the player. The show holds until they answer.
                status.text = "She can't order this one...";
                waiting = true; askedPo = poRef;
                var dim = new VisualElement { pickingMode = PickingMode.Position };
                dim.style.position = Position.Absolute;
                dim.style.left = dim.style.right = dim.style.top = dim.style.bottom = 0;
                dim.style.alignItems = Align.Center; dim.style.justifyContent = Justify.Center;
                dim.style.backgroundColor = new Color(0, 0, 0, 0.55f);
                dim.RegisterCallback<PointerDownEvent>(e => e.StopPropagation());
                var ask = new VisualElement();
                ask.style.width = 440 * Z;
                ask.style.backgroundColor = K.Bg;
                K.Box(ask, K.Orange, 2 * Z, 12 * Z);
                K.Pad(ask, 16 * Z, 18 * Z);
                ask.Add(K.Text("TOO SMALL AN ORDER", 17 * Z, K.Title, true));
                ask.Add(K.Spacer(h: 8 * Z));
                var m1 = K.Text($"{buyerName} cannot order this quantity. It is too small an order.", 14 * Z, K.Title);
                var minParts = new List<string>();
                if (poRef.MinimumCases > 0) minParts.Add($"{poRef.MinimumCases:N0} cases");
                if (poRef.MinimumDollars > 0) minParts.Add($"${poRef.MinimumDollars:N0}");
                var m2 = K.Text($"{poRef.VendorName} needs at least {string.Join(" and ", minParts)} to dispatch a load; this one is {poRef.TotalCases:N0} cases (${poRef.Cost:N0}).", 13 * Z, K.Subtle);
                var m3 = K.Text($"Should {buyerName} put in a rush order, or would you like to order manually?", 14 * Z, K.Title);
                foreach (var m in new[] { m1, m2, m3 }) { m.style.whiteSpace = WhiteSpace.Normal; m.style.marginBottom = 8 * Z; ask.Add(m); }
                var btns = new VisualElement { style = { flexDirection = FlexDirection.Row, justifyContent = Justify.FlexEnd, marginTop = 6 * Z } };
                var rushBtn = K.Primary("RUSH ORDER", () =>
                {
                    if (askPanel == null) return;
                    askPanel.RemoveFromHierarchy(); askPanel = null; askedPo = null; waiting = false;
                    PlaceNow(true);
                    resume?.Invoke();
                }, 14 * Z);
                var manualBtn = K.Primary("CREATE MANUAL ORDER", () =>
                {
                    if (askPanel == null) return;
                    askPanel.RemoveFromHierarchy(); askPanel = null; askedPo = null; waiting = false;
                    LeaveForManual(false);
                    Dismiss("manual order chosen");
                    OpenPurchasing();
                }, 14 * Z);
                rushBtn.style.marginRight = 10 * Z;
                btns.Add(rushBtn); btns.Add(manualBtn);
                ask.Add(btns);
                dim.Add(ask);
                overlay.Add(dim);
                askPanel = dim;
                UIInputGuard.RaiseToFront(overlay);
            }));
        }
        steps.Add((600, () =>
        {
            status.text = failed == 0 && left == 0 ? "All done." : left > 0 ? $"Done. {left} order(s) left for you to order by hand." : $"Done, but {failed} order(s) could not be placed.";
            status.style.color = failed == 0 && left == 0 ? K.Good : K.Warn;
            int spent = plan.Pos.Where(p => p.PoNumber != null).Sum(p => p.Cost);
            totalLabel.text = $"{placed} purchase order(s)  ${spent:N0}";
            overallFill.style.width = Length.Percent(100f);
            foreach (var n in plan.Notes) scroll.Add(K.Text(n, 12 * Z, K.Faint));
            MarkDone();
        }));

        int i = 0;
        // One step, never allowed to break the chain: an exception in a step used to stop everything after it, so DONE never came.
        void RunStep(Action act)
        {
            try { act(); }
            catch (Exception ex) { Debug.LogWarning("[BuyerShow] a step failed, carrying on: " + ex.Message); }
        }
        runRest = () => { while (i < steps.Count) { var (_, a) = steps[i++]; RunStep(a); } };
        void Next()
        {
            if (dismissed || i >= steps.Count) return;
            var (d, act) = steps[i++];
            overlay.schedule.Execute(() => { if (dismissed) return; RunStep(act); if (!waiting) Next(); }).StartingIn(d);
        }
        resume = Next;
        Next();
    }

    private static void Close(VisualElement overlay)
    {
        overlay.RemoveFromHierarchy();
        if (s_card == overlay) s_card = null;
        ApplyPause(false);   // give the game its speed back if the "pause while buying" box had stopped it
    }

    /// <summary>Closes the buying card's world and opens the Purchasing screen (key 9) so the player can order by hand.</summary>
    private static void OpenPurchasing()
    {
        var topBar = UnityEngine.Object.FindAnyObjectByType<TopBarUI>();
        var purchasing = topBar != null ? topBar.PurchasingPanel : null;
        if (purchasing == null) { UIToast.Show("Couldn't open purchasing — the panel isn't loaded."); return; }
        UIKeyBindingManager.Instance?.CloseAll();
        purchasing.Show();
    }

    // ── fun ───────────────────────────────────────────────────────────────────────────────────────────

    /// <summary>A rounded track with a fill that grows left to right (set <c>fill.style.width</c> as a percent).</summary>
    private static VisualElement MakeBar(out VisualElement fill, float height, Color fillColor)
    {
        var track = new VisualElement();
        track.style.height = height;
        track.style.backgroundColor = new Color(0f, 0f, 0f, 0.35f);
        track.style.borderTopLeftRadius = track.style.borderTopRightRadius = track.style.borderBottomLeftRadius = track.style.borderBottomRightRadius = height / 2f;
        track.style.overflow = Overflow.Hidden;
        fill = new VisualElement();
        fill.style.height = height;
        fill.style.width = Length.Percent(0f);
        fill.style.backgroundColor = fillColor;
        fill.style.borderTopLeftRadius = fill.style.borderTopRightRadius = fill.style.borderBottomLeftRadius = fill.style.borderBottomRightRadius = height / 2f;
        fill.style.transitionProperty = new StyleList<StylePropertyName>(new List<StylePropertyName> { new StylePropertyName("width") });
        fill.style.transitionDuration = new StyleList<TimeValue>(new List<TimeValue> { new TimeValue(0.12f, TimeUnit.Second) });
        track.Add(fill);
        return track;
    }

    private static VisualElement MakeIcon(Sprite sprite, float size)
    {
        var icon = new VisualElement();
        icon.style.width = size; icon.style.height = size;
        icon.style.flexShrink = 0;
        if (sprite != null) icon.style.backgroundImage = new StyleBackground(sprite);
        icon.style.unityBackgroundImageTintColor = Color.white;
        icon.style.borderTopLeftRadius = icon.style.borderTopRightRadius = icon.style.borderBottomLeftRadius = icon.style.borderBottomRightRadius = size * 0.18f;
        icon.style.transitionProperty = new StyleList<StylePropertyName>(new List<StylePropertyName> { new StylePropertyName("scale") });
        icon.style.transitionDuration = new StyleList<TimeValue>(new List<TimeValue> { new TimeValue(0.16f, TimeUnit.Second) });
        icon.style.transitionTimingFunction = new StyleList<EasingFunction>(new List<EasingFunction> { new EasingFunction(EasingMode.EaseOutBack) });
        return icon;
    }

    /// <summary>Pops an element up to <paramref name="peak"/> times its size, then settles back (it springs, thanks to its scale transition).</summary>
    private static void Bulge(VisualElement el, float peak)
    {
        if (el == null) return;
        el.style.transitionProperty = new StyleList<StylePropertyName>(new List<StylePropertyName> { new StylePropertyName("scale") });
        el.style.transitionDuration = new StyleList<TimeValue>(new List<TimeValue> { new TimeValue(0.16f, TimeUnit.Second) });
        el.style.transitionTimingFunction = new StyleList<EasingFunction>(new List<EasingFunction> { new EasingFunction(EasingMode.EaseOutBack) });
        el.style.scale = new StyleScale(new Scale(new Vector3(peak, peak, 1f)));
        el.schedule.Execute(() => el.style.scale = new StyleScale(new Scale(Vector3.one))).StartingIn(190);
    }

    /// <summary>A "$" figure that floats up off an element and fades (spent money is red, like the world's floating money text).</summary>
    private static void FloatMoney(VisualElement overlay, VisualElement from, string text, Color color, bool big = false)
    {
        if (overlay == null || from == null || overlay.parent == null) return;
        var label = K.Text(text, (big ? 26 : 20) * Z, color, true);
        label.pickingMode = PickingMode.Ignore;
        label.style.position = Position.Absolute;
        label.style.whiteSpace = WhiteSpace.NoWrap;
        label.style.textShadow = new TextShadow { offset = new Vector2(0, 2), blurRadius = 2, color = new Color(0, 0, 0, 0.8f) };
        var c = overlay.WorldToLocal(from.worldBound.center);
        label.style.left = c.x - 60 * Z;
        label.style.top = c.y - 14 * Z;
        label.style.opacity = 1f;
        label.style.transitionProperty = new StyleList<StylePropertyName>(new List<StylePropertyName> { new StylePropertyName("translate"), new StylePropertyName("opacity") });
        label.style.transitionDuration = new StyleList<TimeValue>(new List<TimeValue> { new TimeValue(1.2f, TimeUnit.Second), new TimeValue(1.2f, TimeUnit.Second) });
        label.style.transitionTimingFunction = new StyleList<EasingFunction>(new List<EasingFunction> { new EasingFunction(EasingMode.EaseOut), new EasingFunction(EasingMode.EaseIn) });
        overlay.Add(label);
        label.schedule.Execute(() =>
        {
            label.style.translate = new StyleTranslate(new Translate(0, -(big ? 130 : 90) * Z));
            label.style.opacity = 0f;
        }).StartingIn(30);
        label.schedule.Execute(() => label.RemoveFromHierarchy()).StartingIn(1300);
    }

    // ── cha-ching ─────────────────────────────────────────────────────────────────────────────────────
    // No cash-register sound ships with the game, so it is built in code: a short "cha" click, then a two-note bell ("ching")
    // whose partials ring and decay. Three versions, each a little higher, so a run of lines climbs.

    private static AudioClip[] s_chings;

    private static void ChaChing(int index)
    {
        if (s_chings == null) s_chings = new[] { MakeChing(1f), MakeChing(1.12f), MakeChing(1.26f) };
        AudioManager.PlayClip(s_chings[Mathf.Abs(index) % s_chings.Length], 0.7f);
    }

    private static AudioClip MakeChing(float pitch)
    {
        const int rate = 44100;
        int n = (int)(rate * 0.75f);
        var data = new float[n];
        var rng = new System.Random(7);
        double f1 = 1568.0 * pitch, f2 = 2093.0 * pitch;   // G6 then C7
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)rate;
            float s = 0f;
            // "cha": a 35 ms burst of noise through a quick decay
            if (t < 0.035f) s += ((float)rng.NextDouble() * 2f - 1f) * 0.45f * Mathf.Exp(-t * 90f);
            // "ching": two struck bell notes (fundamental + inharmonic partial), the second a beat later
            if (t >= 0.04f)
            {
                float a = t - 0.04f;
                s += Mathf.Sin((float)(2 * Math.PI * f1 * a)) * 0.45f * Mathf.Exp(-a * 7f);
                s += Mathf.Sin((float)(2 * Math.PI * f1 * 2.76 * a)) * 0.18f * Mathf.Exp(-a * 11f);
            }
            if (t >= 0.11f)
            {
                float a = t - 0.11f;
                s += Mathf.Sin((float)(2 * Math.PI * f2 * a)) * 0.45f * Mathf.Exp(-a * 6f);
                s += Mathf.Sin((float)(2 * Math.PI * f2 * 2.76 * a)) * 0.16f * Mathf.Exp(-a * 10f);
            }
            data[i] = Mathf.Clamp(s, -1f, 1f);
        }
        var clip = AudioClip.Create("ChaChing", n, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }
}
