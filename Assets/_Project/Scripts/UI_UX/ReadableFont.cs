using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// A plain, easy-to-read UI face (Mr Savage, 2026-12-16: the cartoony Lilita One is hard to read with glasses). Work Sans, static
/// SemiBold / Bold weights (real bold strokes, no faked thickening), copied into Resources/Resource_Fonts so a build has them.
/// </summary>
public static class ReadableFont
{
    private static Font s_semi, s_bold;

    public static Font SemiBold => s_semi != null ? s_semi : (s_semi = Resources.Load<Font>("Resource_Fonts/WorkSans-SemiBold"));
    public static Font Bold => s_bold != null ? s_bold : (s_bold = Resources.Load<Font>("Resource_Fonts/WorkSans-Bold"));

    /// <summary>Puts the readable face on one element (and its size, if given). Clears any bold/italic style: the weight is in the font.</summary>
    public static void Apply(VisualElement el, bool bold = false, int size = -1)
    {
        if (el == null) return;
        var f = bold ? Bold : SemiBold;
        if (f != null) el.style.unityFontDefinition = new StyleFontDefinition(FontDefinition.FromFont(f));
        el.style.unityFontStyleAndWeight = FontStyle.Normal;
        if (size > 0) el.style.fontSize = size;
    }

    /// <summary>Every text element under <paramref name="root"/> (labels, buttons, dropdown text) gets the readable face.</summary>
    public static void ApplyAll(VisualElement root)
    {
        if (root == null) return;
        root.Query<TextElement>().ForEach(t => Apply(t));
    }
}
