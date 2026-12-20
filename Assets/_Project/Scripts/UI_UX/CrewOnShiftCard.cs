using System;
using GameCore.Inventory;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// The Scheduler crew strip's hover card (Tad, 2026-12-19): who is on shift in one half hour, one compact cell per role. Each cell has
/// a SHINGLED stack of icons (one per person on shift, full colour, overlapping) with grey see-through icons tucked underneath at the
/// end for the workers the booked trailers need but the shift lacks (DockStaffing.IdealFor), then the count ("3/5", red when short)
/// and the role. Icons are drawn in code (Painter2D), so they take any colour and need no texture in a build.
/// </summary>
public static class CrewOnShiftCard
{
    static readonly Color CardBg = new Color(0.07f, 0.10f, 0.14f, 1f);
    static readonly Color TextMain = new Color(0.90f, 0.94f, 0.97f);
    static readonly Color TextDim = new Color(0.62f, 0.70f, 0.78f);
    static readonly Color Rule = new Color(0.36f, 0.55f, 0.70f, 0.35f);
    static readonly Color ShortRed = new Color(0.98f, 0.38f, 0.35f);

    // Role colours (Tad: reach truck white, dock stocker red, pallet jack light greyish yellow).
    static readonly Color ReachTruckCol = new Color(0.95f, 0.96f, 0.97f);
    static readonly Color SelectorCol = new Color(0.86f, 0.82f, 0.60f);
    static readonly Color DockStockerCol = new Color(0.90f, 0.27f, 0.25f);
    static readonly Color ReceiverCol = new Color(0.30f, 0.80f, 0.55f);
    static readonly Color BuyerCol = new Color(0.96f, 0.60f, 0.25f);
    static readonly Color SecurityCol = new Color(0.97f, 0.80f, 0.25f);

    static readonly Color Ghost = new Color(0.86f, 0.89f, 0.93f, 0.40f);   // a worker the load needs and the shift lacks

    public const float Width = 400f;

    public static VisualElement Build(int day, int block)
    {
        var slot = DockStaffing.SlotAt(day, block);
        var c = slot.Crew;
        var ideal = DockStaffing.IdealFor(slot);

        var root = new VisualElement();
        root.pickingMode = PickingMode.Ignore;
        root.style.width = Width - 22;

        int end = Mathf.Min(block + 1, DockScheduleService.BlocksPerDay);
        string endLabel = end >= DockScheduleService.BlocksPerDay ? "24:00" : DockScheduleService.BlockLabel(end);
        root.Add(Text($"CREW ON SHIFT: {DockScheduleService.BlockLabel(block)} - {endLabel} ({GameWeek.Label(day)})", 13, TextMain, true));
        root.Add(Divider());

        var grid = new VisualElement();
        grid.pickingMode = PickingMode.Ignore;
        grid.style.flexDirection = FlexDirection.Row;
        grid.style.flexWrap = Wrap.Wrap;
        grid.Add(RoleCell(Forklift, ReachTruckCol, c.ReachTrucks, ideal.ReachTrucks, "Reach Truck"));
        grid.Add(RoleCell(PalletJack, SelectorCol, c.Selectors, ideal.Selectors, "Order Selector"));
        grid.Add(RoleCell(Forklift, DockStockerCol, c.DockStockers, ideal.DockStockers, "Dock Stocker"));
        grid.Add(RoleCell(Receiver, ReceiverCol, c.Receivers, ideal.Receivers, "Receiver"));
        grid.Add(RoleCell(Clipboard, BuyerCol, c.Buyers, 0, "Buyer"));
        grid.Add(RoleCell(Badge, SecurityCol, c.Security, 0, "Security"));
        root.Add(grid);
        return root;
    }

    // ── pieces ────────────────────────────────────────────────────────────────────────────────────

    static Label Text(string s, int size, Color col, bool bold)
    {
        var l = new Label(s);
        l.pickingMode = PickingMode.Ignore;
        l.style.color = col;
        l.style.marginLeft = l.style.marginRight = 0;
        l.style.paddingLeft = l.style.paddingRight = 0;
        ReadableFont.Apply(l, bold, size);
        return l;
    }

    static VisualElement Divider()
    {
        var d = new VisualElement();
        d.pickingMode = PickingMode.Ignore;
        d.style.height = 1;
        d.style.marginTop = 6; d.style.marginBottom = 6;
        d.style.backgroundColor = Rule;
        return d;
    }

    const float StackWidth = 78f, StackIcon = 28f, MaxStep = 12f;
    const int MaxStacked = 8;

    /// <summary>One role: the shingled icon stack, then the count ("3/5", red when short) over the role name.</summary>
    static VisualElement RoleCell(Action<Painter2D, Color> draw, Color col, int count, int ideal, string label)
    {
        int gap = Mathf.Max(0, ideal - count);
        bool isShort = gap > 0;

        var cell = new VisualElement();
        cell.pickingMode = PickingMode.Ignore;
        cell.style.flexDirection = FlexDirection.Row;
        cell.style.alignItems = Align.Center;
        cell.style.width = Length.Percent(50);
        cell.style.marginBottom = 6;

        cell.Add(Stack(draw, col, count, gap));

        var words = new VisualElement();
        words.pickingMode = PickingMode.Ignore;
        words.style.marginLeft = 6;
        var n = Text(isShort ? $"{count}/{ideal}" : count.ToString(), 18, isShort ? ShortRed : TextMain, true);
        n.style.marginBottom = -3;
        words.Add(n);
        words.Add(Text(label, 11, isShort ? ShortRed : TextDim, false));
        cell.Add(words);
        return cell;
    }

    /// <summary>The people on shift as overlapping full-colour icons (the first on top), the missing ones as grey icons tucked
    /// underneath at the end. Nobody on and nobody needed = one faint grey icon so the cell still says what the role is.</summary>
    static VisualElement Stack(Action<Painter2D, Color> draw, Color col, int count, int gap)
    {
        var box = new VisualElement();
        box.pickingMode = PickingMode.Ignore;
        box.style.width = StackWidth; box.style.height = StackIcon;
        box.style.flexShrink = 0;

        int total = count + gap;
        if (total == 0) { box.Add(Place(Icon(draw, Ghost, StackIcon, halo: false), 0f)); return box; }

        int shown = Mathf.Min(total, MaxStacked);
        int shownOn = Mathf.Min(count, shown), shownGap = shown - shownOn;
        float step = shown > 1 ? Mathf.Min(MaxStep, (StackWidth - StackIcon) / (shown - 1)) : 0f;

        // Later children draw on top: the grey ones first (underneath, rightmost first), then the crew from the end of the stack
        // back to the front, so the first icon sits on top of the pile.
        for (int i = shown - 1; i >= shownOn; i--) box.Add(Place(Icon(draw, Ghost, StackIcon, halo: false), i * step));   // no dark halo: they read as light grey
        for (int i = shownOn - 1; i >= 0; i--) box.Add(Place(Icon(draw, col, StackIcon), i * step));

        if (total > shown)
        {
            var more = Text($"+{total - shown}", 10, TextDim, true);
            more.style.position = Position.Absolute;
            more.style.right = -2; more.style.bottom = -6;
            box.Add(more);
        }
        return box;
    }

    static VisualElement Place(VisualElement icon, float x)
    {
        icon.style.position = Position.Absolute;
        icon.style.left = x; icon.style.top = 0;
        return icon;
    }

    // ── icons (drawn on a 32 x 32 grid, scaled to the element) ────────────────────────────────────

    static VisualElement Icon(Action<Painter2D, Color> draw, Color col, float size, bool halo = true)
    {
        var v = new VisualElement();
        v.pickingMode = PickingMode.Ignore;
        v.style.width = size; v.style.height = size;
        v.style.flexShrink = 0;
        v.generateVisualContent += ctx =>
        {
            var p = ctx.painter2D;
            float s = v.contentRect.width / 32f;
            if (s <= 0f) return;
            s_scale = s;
            // A dark halo (the shape drawn in the card colour, nudged around) so overlapping icons in a shingled stack stay apart.
            if (halo)
                foreach (var o in s_haloOffsets) { s_off = o * s; draw(p, CardBg); }
            s_off = Vector2.zero;
            draw(p, col);
        };
        return v;
    }

    static float s_scale = 1f;
    static Vector2 s_off;
    static readonly Vector2[] s_haloOffsets = { new(-1.4f, 0f), new(1.4f, 0f), new(0f, -1.4f), new(0f, 1.4f), new(-1f, -1f), new(1f, 1f), new(-1f, 1f), new(1f, -1f) };
    static Vector2 P(float x, float y) => new Vector2(x * s_scale, y * s_scale) + s_off;

    static void Rect(Painter2D p, Color c, float x0, float y0, float x1, float y1)
    {
        p.fillColor = c;
        p.BeginPath();
        p.MoveTo(P(x0, y0)); p.LineTo(P(x1, y0)); p.LineTo(P(x1, y1)); p.LineTo(P(x0, y1));
        p.ClosePath();
        p.Fill();
    }

    static void Circle(Painter2D p, Color c, float x, float y, float r)
    {
        p.fillColor = c;
        p.BeginPath();
        p.Arc(P(x, y), r * s_scale, 0f, 360f);
        p.Fill();
    }

    static void Line(Painter2D p, Color c, float width, params float[] xy)
    {
        p.strokeColor = c;
        p.lineWidth = width * s_scale;
        p.lineCap = LineCap.Round;
        p.lineJoin = LineJoin.Round;
        p.BeginPath();
        p.MoveTo(P(xy[0], xy[1]));
        for (int i = 2; i + 1 < xy.Length; i += 2) p.LineTo(P(xy[i], xy[i + 1]));
        p.Stroke();
    }

    static void Wheel(Painter2D p, Color c, float x, float y, float r)
    {
        Circle(p, c, x, y, r);
        Circle(p, CardBg, x, y, r * 0.4f);
    }

    static void Forklift(Painter2D p, Color c)
    {
        Rect(p, c, 3, 15, 20, 25);                    // body
        Rect(p, c, 1, 17, 4, 25);                     // counterweight
        Line(p, c, 2f, 7, 15, 7, 5, 18, 5, 18, 15);   // overhead guard
        Rect(p, c, 21, 3, 24, 25);                    // mast
        Rect(p, c, 24, 22.5f, 31, 25);                // forks
        Wheel(p, c, 7.5f, 26.5f, 3.8f);
        Wheel(p, c, 17, 26.5f, 3.8f);
    }

    static void PalletJack(Painter2D p, Color c)
    {
        Line(p, c, 2.6f, 4, 3, 10, 3);                // grip
        Line(p, c, 2.6f, 7, 3, 11.5f, 18);            // handle
        Rect(p, c, 9, 16, 14.5f, 26);                 // pump
        Rect(p, c, 14.5f, 22, 31, 25.5f);             // forks
        Wheel(p, c, 11.5f, 27, 3f);
        Circle(p, c, 28.5f, 27.5f, 1.8f);
    }

    static void Receiver(Painter2D p, Color c)
    {
        Circle(p, c, 11, 5.5f, 3.6f);                 // head
        Rect(p, c, 7.5f, 10.5f, 14.5f, 21);           // torso
        Line(p, c, 3f, 9.5f, 21, 8, 30);              // legs
        Line(p, c, 3f, 12.5f, 21, 15.5f, 30);
        Line(p, c, 2.6f, 13.5f, 13, 20, 14.5f);       // arm out to the box
        Rect(p, c, 19, 9, 29, 19);                    // the case
        Line(p, CardBg, 1.4f, 19, 13, 29, 13);        // its tape
    }

    static void Clipboard(Painter2D p, Color c)
    {
        Rect(p, c, 6, 6, 26, 30);                     // board
        Rect(p, new Color(c.r * 0.6f, c.g * 0.6f, c.b * 0.6f), 11, 3, 21, 9);   // clip
        Line(p, CardBg, 3f, 10.5f, 18.5f, 14.5f, 23, 21.5f, 14);                 // tick
    }

    static void Badge(Painter2D p, Color c)
    {
        p.fillColor = c;
        p.BeginPath();
        p.MoveTo(P(16, 2)); p.LineTo(P(27, 6)); p.LineTo(P(26, 18)); p.LineTo(P(16, 30)); p.LineTo(P(6, 18)); p.LineTo(P(5, 6));
        p.ClosePath();
        p.Fill();
        // star
        p.fillColor = CardBg;
        p.BeginPath();
        for (int i = 0; i < 10; i++)
        {
            float r = i % 2 == 0 ? 6.2f : 2.6f;
            float a = (-90f + i * 36f) * Mathf.Deg2Rad;
            var pt = P(16 + Mathf.Cos(a) * r, 15 + Mathf.Sin(a) * r);
            if (i == 0) p.MoveTo(pt); else p.LineTo(pt);
        }
        p.ClosePath();
        p.Fill();
    }
}
