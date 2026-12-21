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

    // Bottom bar buttons: button name -> icon. The icon element is the button's child with class playbar-icon.
    static readonly (string button, string folder, string file)[] BarButtons =
    {
        ("PlayBtn5", "Hud", "bar_new_item"), ("PlayBtn7", "Hud", "bar_work_queue"), ("PlayBtn8", "Hud", "bar_outbound_orders"),
        ("PlayBtn9", "Hud", "bar_inbound_orders"), ("PlayBtn0", "Hud", "bar_order_scheduler"), ("OrdersBtnItemListing", "Hud", "bar_item_listing"),
        ("ReportsBtnItemListing", "Hud", "bar_item_listing"),
        ("PlayBtn2", "Hud", "bar_hiring_board"), ("PlayBtn3", "Hud", "bar_roster"), ("PlayBtn4", "Hud", "bar_employees"), ("PlayBtn6", "Hud", "bar_shifts"),
        ("ReportsBtnFinancial", "Hud", "bar_report_financial"), ("ReportsBtnOperational", "Hud", "bar_report_operational"), ("ReportsBtnInventory", "Hud", "bar_report_capacity"),
        ("UtilBtnPalletBuilder", "Hud", "bar_pallet_builder"), ("UtilBtnItemCreator", "Hud", "bar_item_creator"), ("UtilBtnAod", "Hud", "bar_aod"),
        ("DevBtnConsole", "Tools", "dev_console"), ("DevBtnSettings", "Tools", "dev_settings"), ("DevBtnHal", "Tools", "dev_hal"), ("DevBtnBalance", "Tools", "dev_balance"),
        ("UiBtnObjectives", "Hud", "bar_objectives"), ("UiBtnStationaryMaterial", "Hud", "bar_warehouse_material"),
    };

    static readonly (string button, string file)[] RailTabs =
    {
        ("TabPlay", "tab_orders"), ("TabBuild", "tab_build"), ("TabStaff", "tab_staff"), ("TabReports", "tab_reports"),
        ("TabUtilities", "tab_utilities"), ("TabDevTools", "tab_devtools"), ("TabUiControl", "tab_uicontrol"),
    };

    /// <summary>Bottom bar + side rail tabs (BuildMenu.uxml).</summary>
    public static void ApplyBuildMenu(VisualElement root)
    {
        if (root == null) return;
        foreach (var (name, folder, file) in BarButtons)
        {
            var b = root.Q<Button>(name);
            if (b == null) continue;
            var icon = b.Q(className: "playbar-icon");
            if (icon == null && Get(folder, file) != null)
            {
                // Warehouse Material had no picture: give it the same icon box as its neighbours.
                icon = new VisualElement();
                icon.AddToClassList("buildmenu-category-icon");
                icon.AddToClassList("playbar-icon");
                b.Insert(0, icon);
            }
            Set(icon, folder, file);
        }
        foreach (var (name, file) in RailTabs)
        {
            var tab = root.Q<Button>(name);
            AddLeadingIcon(tab, "Hud", file, 30f);
            if (tab != null) tab.style.minWidth = 178;   // room for the icon + "UI CONTROL"
        }
    }

    /// <summary>Top bar: speed buttons show only their picture; MENU (ESC) gets a small icon beside its text.</summary>
    public static void ApplyTopBar(VisualElement topBar)
    {
        if (topBar == null) return;
        var speeds = new (string name, string file)[]
        {
            ("SpeedPause", "speed_pause"), ("SpeedQuarter", "speed_quarter"), ("SpeedHalf", "speed_half"), ("Speed1x", "speed_1x"),
            ("Speed2x", "speed_2x"), ("Speed3x", "speed_3x"), ("Speed5x", "speed_5x"), ("Speed8x", "speed_8x"),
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
            b.Add(icon);
        }
    }

    static string SpeedTip(string name) => name switch
    {
        "SpeedPause" => "Pause", "SpeedQuarter" => "Quarter speed", "SpeedHalf" => "Half speed", "Speed1x" => "Normal speed",
        "Speed2x" => "Double speed", "Speed3x" => "Triple speed", "Speed5x" => "5x speed", "Speed8x" => "8x speed", _ => "",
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
