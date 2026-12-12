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
/// The Buyer at work: a small animated card that plays when "ORDER FOR ME" is pressed on the Scheduler.
/// She "calls" each vendor, keys the lines in one by one (cases count up, the running total ticks), places the purchase order and stamps it.
/// The real purchase orders are raised as each vendor's stamp lands, through <see cref="OrderBuyPlanner.Place"/>, so the Purchasing
/// screen, Item Listing and cash all agree afterwards. Nothing modal: the card sits over the Scheduler and closes itself.
/// </summary>
public static class BuyerShow
{
    private static VisualElement s_card;

    public static void Run(VisualElement anchor, IEnumerable<string> orderIds)
    {
        if (anchor?.panel == null) return;
        if (!ServiceLocator.TryGet(out BackOfficeService office) || office == null || !office.HasBuyer) return;
        s_card?.RemoveFromHierarchy();

        int level = office.BuyerLevel;
        var overlay = new VisualElement { pickingMode = PickingMode.Position };
        s_card = overlay;
        overlay.style.position = Position.Absolute;
        overlay.style.left = overlay.style.right = overlay.style.top = overlay.style.bottom = 0;
        overlay.style.alignItems = Align.Center;
        overlay.style.justifyContent = Justify.Center;
        overlay.style.backgroundColor = new Color(0, 0, 0, 0.35f);

        var card = new VisualElement();
        card.style.width = 560;
        card.style.maxHeight = Length.Percent(88);
        card.style.backgroundColor = K.Bg;
        K.Box(card, K.Orange, 2, 14);
        K.Pad(card, 16, 20);
        overlay.Add(card);

        var head = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center } };
        var who = new VisualElement { style = { flexGrow = 1 } };
        who.Add(K.Text((office.BuyerName + " · " + BackOfficeService.BuyerTitle(level)).ToUpper() + " AT THE COMPUTER", 18, K.Title, true));
        var status = K.Text("", 13, K.Subtle);
        who.Add(status);
        head.Add(who);
        card.Add(head);
        card.Add(K.Spacer(h: 10));

        var scroll = new ScrollView(ScrollViewMode.Vertical);
        scroll.style.flexGrow = 1;
        scroll.style.flexShrink = 1;
        card.Add(scroll);
        var footer = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, marginTop = 10 } };
        var totalLabel = K.Text("", 16, K.Good, true);
        totalLabel.style.flexGrow = 1;
        footer.Add(totalLabel);
        var close = K.Primary("DONE", () => Close(overlay), 14);
        close.style.display = DisplayStyle.None;
        footer.Add(close);
        card.Add(footer);

        anchor.panel.visualTree.Add(overlay);
        UIInputGuard.RaiseToFront(overlay);

        // Not at her desk: nobody to do it. Say so on the card instead of a popup.
        if (!office.AtDesk())
        {
            status.text = office.StatusText() + ". Try again when she is back at her desk.";
            status.style.color = K.Warn;
            close.style.display = DisplayStyle.Flex;
            return;
        }

        var plan = OrderBuyPlanner.Plan(orderIds, level);
        if (plan.IsEmpty)
        {
            status.text = "Nothing to buy.";
            foreach (var n in plan.Notes) scroll.Add(K.Text(n, 14, K.Subtle));
            close.style.display = DisplayStyle.Flex;
            overlay.schedule.Execute(() => Close(overlay)).StartingIn(4000);
            return;
        }

        // ── the show: a list of timed steps ───────────────────────────────────────────────────────────
        var steps = new List<(int delayMs, Action act)>();
        int running = 0, placed = 0, failed = 0;
        steps.Add((600, () => status.text = "Checking what the order is short of..."));
        foreach (var po in plan.Pos)
        {
            var block = new VisualElement();
            block.style.backgroundColor = K.Card;
            K.Box(block, K.BlueEdge, 2, 10);
            K.Pad(block, 10, 12);
            block.style.marginBottom = 8;
            var vendorTitle = K.Text(po.VendorName, 16, K.Title, true);
            block.Add(vendorTitle);
            var poRef = po;
            steps.Add((700, () => { status.text = $"Calling {poRef.VendorName}..."; scroll.Add(block); scroll.scrollOffset = new Vector2(0, 99999); }));

            foreach (var line in po.Lines)
            {
                var l = line;
                var row = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, marginTop = 3 } };
                var name = K.Text(l.Row.Description, 13, K.Subtle);
                name.style.flexGrow = 1; name.style.flexShrink = 1; name.style.overflow = Overflow.Hidden;
                var qty = K.Text("0 cs", 13, K.Title, true);
                qty.style.width = 90; qty.style.unityTextAlign = TextAnchor.MiddleRight;
                var cost = K.Text("", 13, K.Good, true);
                cost.style.width = 90; cost.style.unityTextAlign = TextAnchor.MiddleRight;
                row.Add(name); row.Add(qty); row.Add(cost);
                steps.Add((350, () =>
                {
                    block.Add(row);
                    status.text = $"Keying in {l.Row.Description}...";
                    scroll.scrollOffset = new Vector2(0, 99999);
                    // Count the cases up over ~0.35 s.
                    int target = l.Cases, shown = 0;
                    IVisualElementScheduledItem t = null;
                    t = row.schedule.Execute(() =>
                    {
                        shown = Mathf.Min(target, shown + Mathf.Max(1, target / 8));
                        qty.text = $"{shown} cs";
                        if (shown >= target) { t.Pause(); cost.text = $"${l.Cost:N0}"; if (l.Slipped) { cost.text += "  oops"; cost.style.color = K.Warn; } }
                    }).Every(40);
                    if (l.GoodDeal || l.BadDeal)
                    {
                        name.text = $"{l.Row.Description}  ({(l.GoodDeal ? "deal -" : "bad deal +")}{Mathf.RoundToInt(Mathf.Abs(l.Deal) * 100)}%)";
                        name.style.color = l.GoodDeal ? new Color(1f, 0.55f, 0.82f) : K.Bad;
                        OrderBuyPlanner.AnnounceDeal(l, office.BuyerName, level);
                    }
                    running += l.Cost;
                    totalLabel.text = $"Running total  ${running:N0}";
                }));
            }
            if (po.PaddedToMinimum)
                steps.Add((450, () => block.Add(K.Text($"Topped up to {poRef.VendorName}'s {poRef.MinimumCases}-case minimum.", 12, K.Faint))));

            steps.Add((800, () =>
            {
                status.text = "Placing the order...";
                bool ok = OrderBuyPlanner.Place(poRef);
                var stamp = K.Text(ok ? $"PO {poRef.PoNumber} PLACED  ${poRef.Cost:N0}" : "NOT PLACED: " + poRef.Failure, 14, ok ? K.Good : K.Bad, true);
                stamp.style.marginTop = 6;
                block.Add(stamp);
                K.Box(block, ok ? K.Good : K.Bad, 2, 10);
                if (ok) placed++; else failed++;
                scroll.scrollOffset = new Vector2(0, 99999);
            }));
        }
        steps.Add((500, () =>
        {
            status.text = failed == 0 ? "All done." : $"Done, but {failed} order(s) could not be placed.";
            status.style.color = failed == 0 ? K.Good : K.Warn;
            int spent = plan.Pos.Where(p => p.PoNumber != null).Sum(p => p.Cost);
            totalLabel.text = $"{placed} purchase order(s)  ${spent:N0}";
            foreach (var n in plan.Notes) scroll.Add(K.Text(n, 12, K.Faint));
            close.style.display = DisplayStyle.Flex;
        }));

        int i = 0;
        void Next()
        {
            if (overlay.parent == null || i >= steps.Count) return;
            var (d, act) = steps[i++];
            overlay.schedule.Execute(() => { if (overlay.parent == null) return; act(); Next(); }).StartingIn(d);
        }
        Next();
    }

    private static void Close(VisualElement overlay)
    {
        overlay.RemoveFromHierarchy();
        if (s_card == overlay) s_card = null;
    }
}
