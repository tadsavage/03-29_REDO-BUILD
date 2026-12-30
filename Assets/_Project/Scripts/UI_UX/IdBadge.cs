using System;
using GameCore.TitleMenu;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>The look of every ID badge (Mr Savage, 2026-12-30): an off-white plastic card with a punched slot, hanging on a lanyard.
/// <see cref="BossCard"/> and <see cref="EmployeeInfoUI"/> fill it, so the two always match.</summary>
public static class IdBadge
{
    public const float Width = 300f, CardTop = 50f, Margin = 22f, Left = 476f, Top = 56f;   // panel pixels; Left = beside the side dock, Top = under the top bar
    private const float Corner = 16f, Thick = 5f;                                         // Thick = the edge of the plastic
    public const float PhotoHeight = 195f;
    private static readonly Rect Slot = new Rect(Width / 2f - 29f, 13f, 58f, 13f);

    static readonly Color Face = new Color32(246, 243, 234, 255);
    static readonly Color Side = new Color32(178, 169, 150, 255);
    public static readonly Color Navy = new Color32(27, 45, 71, 255);
    public static readonly Color Ink = new Color32(32, 41, 54, 255);
    public static readonly Color Muted = new Color32(108, 104, 92, 255);
    public static readonly Color Hair = new Color32(217, 211, 196, 255);
    static readonly Color Orange = new Color32(226, 116, 32, 255);
    static readonly Color OrangeLit = new Color32(240, 136, 52, 255);
    static readonly Color OrangeDark = new Color32(170, 80, 16, 255);
    public static readonly Color Backdrop = new Color32(188, 203, 220, 255);

    // ─── Parts ────────────────────────────────────────────────────────────────────────────────────────
    /// <summary>Turns root into a badge: lanyard and card swing together from the top bar. Returns the card to fill.</summary>
    public static VisualElement Dress(VisualElement root)
    {
        root.Clear();
        root.pickingMode = PickingMode.Ignore;
        var s = root.style;
        s.position = Position.Absolute;
        s.top = Top; s.left = Left; s.bottom = s.right = StyleKeyword.Auto;
        s.width = Width; s.height = StyleKeyword.Auto;
        s.paddingTop = CardTop; s.paddingBottom = s.paddingLeft = s.paddingRight = 0f;
        s.backgroundColor = Color.clear;
        Border(root, 0f, Color.clear);
        s.transformOrigin = new TransformOrigin(Length.Percent(50f), 0f);

        var card = new VisualElement { pickingMode = PickingMode.Position };
        card.style.paddingTop = 38f;
        card.style.paddingBottom = 16f;
        card.style.flexShrink = 0f;
        card.generateVisualContent += DrawPlastic;
        root.Add(card);

        var lanyard = new VisualElement { name = "lanyard", pickingMode = PickingMode.Ignore };
        lanyard.style.position = Position.Absolute;
        lanyard.style.left = 0f; lanyard.style.top = 0f; lanyard.style.width = Width; lanyard.style.height = 90f;
        lanyard.generateVisualContent += DrawLanyard;
        root.Add(lanyard);
        return card;
    }

    /// <summary>The printed band across the card: whose company it is, and what the person does there.</summary>
    public static VisualElement Header(string job, out Label jobLabel)
    {
        var band = new VisualElement();
        band.style.backgroundColor = Navy;
        band.style.borderBottomWidth = 3f;
        band.style.borderBottomColor = Orange;
        band.style.paddingTop = 7f; band.style.paddingBottom = 6f;
        band.style.flexShrink = 0f;
        string company = CompanyBrand.Name();
        var l = Text(company, CompanyBrand.FitSize(company, 19, 18f, 13), Color.white, true);
        l.style.letterSpacing = 1.5f;
        band.Add(l);
        jobLabel = Text(job, 11, new Color32(255, 178, 104, 255), true);
        jobLabel.style.letterSpacing = 5f;
        band.Add(jobLabel);
        return band;
    }

    public static VisualElement Photo()
    {
        var photo = new VisualElement();
        var s = photo.style;
        s.width = 172f; s.height = PhotoHeight;
        s.alignSelf = Align.Center;
        s.flexShrink = 0f;
        s.marginTop = 14f;
        s.overflow = Overflow.Hidden;
        s.backgroundColor = Backdrop;
        s.backgroundSize = new BackgroundSize(BackgroundSizeType.Cover);
        s.backgroundPositionX = new BackgroundPosition(BackgroundPositionKeyword.Center);
        s.backgroundPositionY = new BackgroundPosition(BackgroundPositionKeyword.Center);
        s.backgroundRepeat = new BackgroundRepeat(Repeat.NoRepeat, Repeat.NoRepeat);
        Round(photo, 6f);
        Border(photo, 1.5f, new Color32(150, 146, 134, 255));

        // light falling across the laminate
        var gloss = new VisualElement { pickingMode = PickingMode.Ignore };
        gloss.style.position = Position.Absolute;
        gloss.style.left = gloss.style.right = gloss.style.top = gloss.style.bottom = 0f;
        gloss.generateVisualContent += ctx =>
        {
            var r = gloss.contentRect;
            Streak(ctx, r, r.width * 0.86f, r.width * 0.26f, 0.13f);
            Streak(ctx, r, r.width * 1.20f, r.width * 0.07f, 0.10f);
        };
        photo.Add(gloss);
        return photo;
    }

    public static Label Name()
    {
        var name = Text("", 28, Ink, true);
        name.style.marginTop = 10f;
        return name;
    }

    /// <summary>Long names are written smaller, so they stay on one line.</summary>
    public static void SetName(Label label, string who)
    {
        label.text = who;
        label.style.fontSize = CompanyBrand.FitSize(who, 28, 15f, 16);
    }

    public static Label Number(string badgeNo)
    {
        var number = Text("BADGE #  " + badgeNo, 13, Muted, true);
        number.style.letterSpacing = 1f;
        number.style.marginTop = 1f;
        return number;
    }

    /// <summary>The small orange button.</summary>
    public static Button Button(string text, Action click)
    {
        var b = new Button(click) { text = text, focusable = false };   // not focusable: GlobalButtonUX would leave it blue
        ReadableFont.Apply(b, bold: true, size: 14);
        var s = b.style;
        s.height = 28f;
        s.marginTop = s.marginBottom = s.marginLeft = s.marginRight = 0f;
        s.paddingTop = s.paddingBottom = s.paddingLeft = s.paddingRight = 0f;
        s.unityTextAlign = TextAnchor.MiddleCenter;
        s.color = Color.white;
        s.backgroundColor = Orange;
        Border(b, 0f, OrangeDark);
        s.borderBottomWidth = 3f;
        Round(b, 7f);
        b.RegisterCallback<PointerEnterEvent>(_ => b.style.backgroundColor = OrangeLit);
        b.RegisterCallback<PointerLeaveEvent>(_ => b.style.backgroundColor = Orange);
        return b;
    }

    public static Button CloseButton(Action click)
    {
        var close = new Button(click) { text = "✕", focusable = false };
        var s = close.style;
        s.position = Position.Absolute;
        s.top = 7f; s.right = 8f; s.width = 25f; s.height = 25f;
        s.marginTop = s.marginBottom = s.marginLeft = s.marginRight = 0f;
        s.paddingTop = s.paddingBottom = s.paddingLeft = s.paddingRight = 0f;
        s.fontSize = 14f;
        s.unityTextAlign = TextAnchor.MiddleCenter;
        s.backgroundColor = Color.clear;
        s.color = Muted;
        Border(close, 0f, Color.clear);
        Round(close, 12.5f);
        close.RegisterCallback<PointerEnterEvent>(_ => { close.style.backgroundColor = (Color)new Color32(200, 60, 60, 255); close.style.color = Color.white; });
        close.RegisterCallback<PointerLeaveEvent>(_ => { close.style.backgroundColor = Color.clear; close.style.color = Muted; });
        return close;
    }

    // ─── Drawing ──────────────────────────────────────────────────────────────────────────────────────
    /// <summary>Soft shadow, the edge of the plastic, the face. The slot is a real hole: whatever is behind shows through it.</summary>
    private static void DrawPlastic(MeshGenerationContext ctx)
    {
        var r = ctx.visualElement.contentRect;
        var full = new Rect(0f, 0f, ctx.visualElement.layout.width, ctx.visualElement.layout.height);
        if (r.width < 1f) return;
        var p = ctx.painter2D;
        for (int i = 6; i >= 1; i--)
        {
            p.fillColor = new Color(0f, 0f, 0f, 0.07f);
            Plate(p, new Rect(-i * 1.6f + 2f, -i * 1.6f + 7f, full.width + i * 3.2f, full.height + i * 3.2f), Corner + i * 1.6f, 0f);
        }
        p.fillColor = Side;
        Plate(p, new Rect(0f, Thick, full.width, full.height), Corner, Thick);
        p.fillColor = Face;
        Plate(p, full, Corner, 0f);

        // light catches the upper rim, the slot's rim is a touch darker
        p.lineWidth = 1.5f;
        p.strokeColor = Color.white;
        p.BeginPath(); RoundRect(p, new Rect(1.2f, 1.2f, full.width - 2.4f, full.height - 2.4f), Corner - 1.2f); p.Stroke();
        p.lineWidth = 1f;
        p.strokeColor = new Color(0.35f, 0.32f, 0.26f, 0.55f);
        p.BeginPath(); RoundRect(p, Slot, Slot.height / 2f); p.Stroke();
    }

    /// <summary>One filled card outline with the slot left out, slotDown pixels lower than on the face.</summary>
    private static void Plate(Painter2D p, Rect r, float corner, float slotDown)
    {
        p.BeginPath();
        RoundRect(p, r, corner);
        RoundRect(p, new Rect(Slot.x, Slot.y + slotDown, Slot.width, Slot.height), Slot.height / 2f);
        p.Fill(FillRule.OddEven);
    }

    /// <summary>Strap, steel crimp and swivel, and the clear tab that goes through the slot.</summary>
    private static void DrawLanyard(MeshGenerationContext ctx)
    {
        var p = ctx.painter2D;
        const float x = Width / 2f;
        void Box(Color c, float left, float top, float w, float h, float round)
        {
            p.fillColor = c;
            p.BeginPath(); RoundRect(p, new Rect(left, top, w, h), round); p.Fill();
        }
        // strap
        Box(Navy, x - 12f, 0f, 24f, 20f, 0.1f);
        Box(new Color32(52, 78, 114, 255), x - 9.5f, 0f, 1.5f, 20f, 0.1f);
        Box(new Color32(52, 78, 114, 255), x + 8f, 0f, 1.5f, 20f, 0.1f);
        // clear tab, behind the swivel, down into the slot
        float into = CardTop + Slot.y + 7f;
        Box(new Color(0.86f, 0.91f, 0.95f, 0.62f), x - 8f, 32f, 16f, into - 32f, 3f);
        Box(new Color(1f, 1f, 1f, 0.55f), x - 5.5f, 35f, 2f, into - 39f, 1f);
        // steel
        p.lineWidth = 3f;
        p.strokeColor = new Color32(150, 160, 170, 255);
        p.BeginPath(); p.Arc(new Vector2(x, 31f), 5f, 0f, 360f); p.Stroke();
        Box(new Color32(134, 144, 154, 255), x - 14f, 15f, 28f, 11f, 2.5f);
        Box(new Color32(206, 213, 219, 255), x - 13f, 16f, 26f, 4f, 2f);
        // snap on the tab
        Box(new Color32(128, 138, 148, 255), x - 4.5f, 41f, 9f, 9f, 4.4f);
        Box(new Color32(222, 227, 232, 255), x - 3.5f, 41.5f, 6f, 6f, 2.9f);
    }

    private static void RoundRect(Painter2D p, Rect r, float c)
    {
        c = Mathf.Min(c, r.width / 2f, r.height / 2f);
        p.MoveTo(new Vector2(r.x + c, r.y));
        p.LineTo(new Vector2(r.xMax - c, r.y));
        p.ArcTo(new Vector2(r.xMax, r.y), new Vector2(r.xMax, r.y + c), c);
        p.LineTo(new Vector2(r.xMax, r.yMax - c));
        p.ArcTo(new Vector2(r.xMax, r.yMax), new Vector2(r.xMax - c, r.yMax), c);
        p.LineTo(new Vector2(r.x + c, r.yMax));
        p.ArcTo(new Vector2(r.x, r.yMax), new Vector2(r.x, r.yMax - c), c);
        p.LineTo(new Vector2(r.x, r.y + c));
        p.ArcTo(new Vector2(r.x, r.y), new Vector2(r.x + c, r.y), c);
        p.ClosePath();
    }

    /// <summary>A slanted band of light, strongest at the top.</summary>
    private static void Streak(MeshGenerationContext ctx, Rect r, float left, float width, float alpha)
    {
        float lean = r.height * 0.45f;
        var m = ctx.Allocate(4, 6);
        void V(float x, float y, float a) => m.SetNextVertex(new Vertex { position = new Vector3(x, y, Vertex.nearZ), tint = new Color(1f, 1f, 1f, a) });
        V(left, 0f, alpha); V(left + width, 0f, alpha); V(left + width - lean, r.height, alpha * 0.15f); V(left - lean, r.height, alpha * 0.15f);
        foreach (ushort i in new ushort[] { 0, 1, 2, 0, 2, 3 }) m.SetNextIndex(i);
    }

    /// <summary>Drops in and swings out on the lanyard; real time, so also while the game is paused.</summary>
    public static void Swing(VisualElement root)
    {
        float t = 0f, last = Time.unscaledTime;
        void Pose()
        {
            float drop = 1f - Mathf.Clamp01(t / 0.22f);
            root.style.translate = new Translate(0f, -70f * drop * drop);
            root.style.rotate = new Rotate(4.5f * Mathf.Exp(-2.4f * t) * Mathf.Cos(6f * t));
        }
        Pose();
        root.schedule.Execute(() =>
        {
            if (root.style.display == DisplayStyle.None) t = 9f;   // closed again
            t += Mathf.Min(Time.unscaledTime - last, 0.05f);
            last = Time.unscaledTime;
            if (t >= 2.5f) { root.style.translate = StyleKeyword.Null; root.style.rotate = StyleKeyword.Null; }
            else Pose();
        }).Every(16).Until(() => t >= 2.5f);
    }

    public static Label Text(string text, int size, Color color, bool bold)
    {
        var l = new Label(text) { pickingMode = PickingMode.Ignore };
        ReadableFont.Apply(l, bold: bold, size: size);
        var s = l.style;
        s.color = color;
        s.unityTextAlign = TextAnchor.MiddleCenter;
        s.marginTop = s.marginBottom = s.marginLeft = s.marginRight = 0f;
        s.paddingTop = s.paddingBottom = s.paddingLeft = s.paddingRight = 0f;
        s.flexShrink = 0f;
        return l;
    }

    private static void Border(VisualElement e, float width, Color c)
    {
        e.style.borderTopWidth = e.style.borderBottomWidth = e.style.borderLeftWidth = e.style.borderRightWidth = width;
        e.style.borderTopColor = e.style.borderBottomColor = e.style.borderLeftColor = e.style.borderRightColor = c;
    }

    public static void Round(VisualElement e, float r) =>
        e.style.borderTopLeftRadius = e.style.borderTopRightRadius = e.style.borderBottomLeftRadius = e.style.borderBottomRightRadius = r;
}
