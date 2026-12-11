using System;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// House look for the staff screens built on 2026-12-10 (Shift Manager, overtime prompt, mood meter): the Scheduler's navy /
/// blue / caramel palette and Nunito Sans body font, so they read as one family. Code-built UI Toolkit, inline styles.
/// </summary>
public static class StaffUIKit
{
    public static readonly Color Bg = new Color(18f / 255f, 26f / 255f, 36f / 255f, 0.98f);
    public static readonly Color BgDeep = new Color(13f / 255f, 19f / 255f, 27f / 255f, 1f);
    public static readonly Color Card = new Color(30f / 255f, 40f / 255f, 52f / 255f, 1f);
    public static readonly Color CardHi = new Color(40f / 255f, 54f / 255f, 70f / 255f, 1f);
    public static readonly Color Border = new Color(0x5C / 255f, 0x9B / 255f, 0xC4 / 255f, 1f);
    public static readonly Color BlueEdge = new Color(0x2C / 255f, 0x5E / 255f, 0x82 / 255f, 1f);
    public static readonly Color Title = new Color(0xCF / 255f, 0xE2 / 255f, 0xF0 / 255f, 1f);
    public static readonly Color Subtle = new Color(0x7A / 255f, 0x99 / 255f, 0xB0 / 255f, 1f);
    public static readonly Color Faint = new Color(0x4D / 255f, 0x65 / 255f, 0x77 / 255f, 1f);
    public static readonly Color Orange = new Color(0xB5 / 255f, 0x74 / 255f, 0x3A / 255f, 1f);
    public static readonly Color OrangeEdge = new Color(0x7A / 255f, 0x4C / 255f, 0x22 / 255f, 1f);
    public static readonly Color OrangeHover = new Color(0xC6 / 255f, 0x7F / 255f, 0x42 / 255f, 1f);
    public static readonly Color OrangeText = new Color(0xFD / 255f, 0xE8 / 255f, 0xCC / 255f, 1f);
    public static readonly Color Good = new Color(0x7E / 255f, 0xD6 / 255f, 0x8A / 255f, 1f);
    public static readonly Color Bad = new Color(0xF0 / 255f, 0x7A / 255f, 0x6E / 255f, 1f);
    public static readonly Color Warn = new Color(0xF5 / 255f, 0xC7 / 255f, 0x3C / 255f, 1f);
    public static readonly Color Night = new Color(0x53 / 255f, 0x4A / 255f, 0xB7 / 255f, 1f);
    public static readonly Color NightText = new Color(0xAF / 255f, 0xA9 / 255f, 0xEC / 255f, 1f);
    public static readonly Color Day = new Color(0x2E / 255f, 0x8B / 255f, 0x9E / 255f, 1f);
    public static readonly Color DayText = new Color(0xBF / 255f, 0xEC / 255f, 0xF5 / 255f, 1f);

    private static UnityEngine.Font s_nunito;

    public static UnityEngine.Font Nunito()
    {
        if (s_nunito != null) return s_nunito;
#if UNITY_EDITOR
        foreach (var guid in UnityEditor.AssetDatabase.FindAssets("NunitoSans t:Font"))
        {
            string path = UnityEditor.AssetDatabase.GUIDToAssetPath(guid);
            if (path.IndexOf("Italic", StringComparison.OrdinalIgnoreCase) >= 0) continue;
            s_nunito = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.Font>(path);
            break;
        }
#else
        s_nunito = Resources.Load<UnityEngine.Font>("Resource_Fonts/NunitoSans-VariableFont_YTLC,opsz,wdth,wght");
#endif
        return s_nunito;
    }

    public static T WithFont<T>(T el, int size = -1, bool bold = false) where T : VisualElement
    {
        var f = Nunito();
        if (f != null) el.style.unityFontDefinition = new StyleFontDefinition(FontDefinition.FromFont(f));
        if (bold) el.style.unityFontStyleAndWeight = FontStyle.Bold;
        if (size > 0) el.style.fontSize = size;
        return el;
    }

    public static Label Text(string text, int size, Color color, bool bold = false)
    {
        var l = WithFont(new Label(text), size, bold);
        l.style.color = color;
        l.style.marginLeft = l.style.marginRight = l.style.marginTop = l.style.marginBottom = 0;
        l.style.paddingLeft = l.style.paddingRight = l.style.paddingTop = l.style.paddingBottom = 0;
        return l;
    }

    public static void Box(VisualElement e, Color edge, float width, float radius)
    {
        e.style.borderTopWidth = e.style.borderBottomWidth = e.style.borderLeftWidth = e.style.borderRightWidth = width;
        e.style.borderTopColor = e.style.borderBottomColor = e.style.borderLeftColor = e.style.borderRightColor = edge;
        Radius(e, radius);
    }

    public static void Radius(VisualElement e, float r)
    {
        e.style.borderTopLeftRadius = e.style.borderTopRightRadius = e.style.borderBottomLeftRadius = e.style.borderBottomRightRadius = r;
    }

    public static void Pad(VisualElement e, float v, float h)
    {
        e.style.paddingTop = e.style.paddingBottom = v;
        e.style.paddingLeft = e.style.paddingRight = h;
    }

    public static Button Primary(string text, Action onClick, int size = 16)
    {
        var b = WithFont(new Button(onClick) { text = text }, size, true);
        b.style.backgroundColor = Orange;
        b.style.color = OrangeText;
        Box(b, OrangeEdge, 2, 7);
        b.style.paddingLeft = b.style.paddingRight = 16;
        b.style.height = 38;
        b.style.marginLeft = b.style.marginRight = 0;
        b.RegisterCallback<PointerEnterEvent>(_ => { if (b.enabledSelf) b.style.backgroundColor = OrangeHover; });
        b.RegisterCallback<PointerLeaveEvent>(_ => b.style.backgroundColor = Orange);
        return b;
    }

    public static Button Ghost(string text, Action onClick, int size = 14)
    {
        var b = WithFont(new Button(onClick) { text = text }, size, true);
        b.style.backgroundColor = Color.clear;
        b.style.color = Subtle;
        Box(b, BlueEdge, 2, 7);
        b.style.paddingLeft = b.style.paddingRight = 14;
        b.style.height = 38;
        b.style.marginLeft = b.style.marginRight = 0;
        b.RegisterCallback<PointerEnterEvent>(_ => { b.style.color = Title; b.style.backgroundColor = CardHi; });
        b.RegisterCallback<PointerLeaveEvent>(_ => { b.style.color = Subtle; b.style.backgroundColor = Color.clear; });
        return b;
    }

    public static VisualElement Spacer(float w = 0f, float h = 0f, bool grow = false)
    {
        var s = new VisualElement();
        if (w > 0f) s.style.width = w;
        if (h > 0f) s.style.height = h;
        s.style.flexShrink = 0;
        if (grow) s.style.flexGrow = 1;
        return s;
    }

    public static string Signed(float v) => v > 0.05f ? $"+{v:0.#}" : v < -0.05f ? $"{v:0.#}" : "0";
}
