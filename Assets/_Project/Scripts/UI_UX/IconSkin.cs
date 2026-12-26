using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// The new chunky icon set (Mr Savage, 2026-12-20; made from Nano Banana sheets and 3D renders, see docs/Icon_Redo).
/// Icons live in Resources/UI/Icons/&lt;folder&gt;/&lt;file&gt;.png. This puts them on the HUD buttons by name, so the
/// UXML / USS / scene keep their old references and fall back to them if an icon file is missing.
/// </summary>
public static class IconSkin
{
    static readonly Dictionary<string, Texture2D> s_cache = new Dictionary<string, Texture2D>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => s_cache.Clear();

    /// <summary>Resources/UI/Icons/folder/file (no extension); null if missing.</summary>
    public static Texture2D Get(string folder, string file)
    {
        string key = folder + "/" + file;
        if (s_cache.TryGetValue(key, out var t)) return t;
        t = Resources.Load<Texture2D>("UI/Icons/" + key);
        s_cache[key] = t;
        return t;
    }

    /// <summary>Puts the icon on an element (full colour: clears any tint the USS gives it). False if missing.</summary>
    public static bool Set(VisualElement el, string folder, string file)
    {
        if (el == null) return false;
        var tex = Get(folder, file);
        if (tex == null) return false;
        el.style.backgroundImage = new StyleBackground(tex);
        el.style.unityBackgroundImageTintColor = Color.white;
        el.style.unityBackgroundScaleMode = ScaleMode.ScaleToFit;
        return true;
    }

    /// <summary>The bottom HUD document (BuildMenu.uxml). Its old ORDERS / STAFF / REPORTS / UTILITIES / DEV TOOLS / UI CONTROL bars and
    /// rail tabs were removed 2026-12-20 (the department dock draws its own icons from HudCatalog), so nothing here needs a skin now;
    /// kept as the hook for the build bar.</summary>
    public static void ApplyBuildMenu(VisualElement root)
    {
    }

    /// <summary>Top bar: speed buttons show only their picture; MENU (ESC) gets a small icon beside its text.</summary>
    public static void ApplyTopBar(VisualElement topBar)
    {
        if (topBar == null) return;
        var speeds = new (string name, string file)[]
        {
            ("SpeedPause", "speed_pause"), ("SpeedQuarter", "speed_quarter"), ("SpeedHalf", "speed_half"), ("Speed1x", "speed_1x"),
            ("Speed2x", "speed_2x"), ("Speed5x", "speed_5x"), ("Speed10x", "speed_10x"),
        };
        foreach (var (name, file) in speeds)
        {
            var b = topBar.Q<Button>(name);
            if (b == null || Get("Tools", file) == null || b.Q(className: "iconskin-icon") != null) continue;
            b.tooltip = string.IsNullOrEmpty(b.tooltip) ? SpeedTip(name) : b.tooltip;
            b.text = "";
            b.style.minWidth = 46; b.style.paddingLeft = 0; b.style.paddingRight = 0;
            var icon = NewIcon("Tools", file);
            icon.style.position = Position.Absolute;
            icon.style.left = 3; icon.style.right = 3; icon.style.top = 3; icon.style.bottom = 3;
            if (name == "Speed1x")      // the regular speed stands out (Mr Savage, 2026-12-26)
            {
                b.style.minWidth = 60; b.style.height = 40;
                icon.style.left = 1; icon.style.right = 1; icon.style.top = 0; icon.style.bottom = 0;
            }
            b.Add(icon);
        }
    }

    static string SpeedTip(string name) => name switch
    {
        "SpeedPause" => "Pause", "SpeedQuarter" => "Quarter speed", "SpeedHalf" => "Half speed", "Speed1x" => "Normal speed",
        "Speed2x" => "Double speed", "Speed5x" => "5x speed", "Speed10x" => "10x speed", _ => "",
    };

    /// <summary>Build-menu category card icon by its display name (Flavor, Grounds 2.0, Loss Prevention...).</summary>
    public static Texture2D Category(string displayName)
    {
        if (string.IsNullOrEmpty(displayName)) return null;
        string slug = Regex.Replace(displayName.ToLowerInvariant(), "[^a-z0-9]+", "_").Trim('_');
        if (slug == "grounds_2_0") slug = "grounds2";
        return Get("BuildCategories", "cat_" + slug);
    }

    /// <summary>Build bar tool icon by its utility id (DELETE, MOVE, UNDO, REDO, raise, lower, roof).</summary>
    public static Texture2D Tool(string utilId)
    {
        switch ((utilId ?? "").ToLowerInvariant())
        {
            case "delete": return Get("Tools", "tool_delete");
            case "move": return Get("Tools", "tool_move");
            case "undo": return Get("Tools", "tool_undo");
            case "redo": return Get("Tools", "tool_redo");
            case "raise": return Get("Tools", "tool_raise_walls");
            case "lower": return Get("Tools", "tool_lower_walls");
            case "roof": return Get("Tools", "tool_roof");
            case "floor": return Get("Tools", "floor_ground");
            case "floor2": return Get("Tools", "floor_second");
            case "corgi": return Get("Tools", "tool_corgi");
            case "save": return Get("Tools", "top_save");
            case "load": return Get("Tools", "top_load");
            default: return null;
        }
    }

    static VisualElement NewIcon(string folder, string file)
    {
        var icon = new VisualElement { pickingMode = PickingMode.Ignore };
        icon.AddToClassList("iconskin-icon");
        Set(icon, folder, file);
        return icon;
    }

    /// <summary>A text button keeps its text; the icon sits at its left edge and the text is pushed over.</summary>
    static void AddLeadingIcon(Button b, string folder, string file, float size)
    {
        if (b == null || Get(folder, file) == null || b.Q(className: "iconskin-icon") != null) return;
        var icon = NewIcon(folder, file);
        icon.style.position = Position.Absolute;
        icon.style.width = size; icon.style.height = size;
        icon.style.left = 8;
        icon.style.top = new Length(50, LengthUnit.Percent);
        icon.style.marginTop = -size * 0.5f;
        b.Add(icon);
        b.style.paddingLeft = size + 14;
    }
}
