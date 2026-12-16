using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// Dresses a UI Toolkit DropdownField in the HUD's own look (Mr Savage, 2026-12-16: the default white box with black text "stands
/// out of place"): dark navy field, blue rim, light Work Sans text, a blue arrow, a lighter rim on hover. The list it opens
/// (Unity's GenericDropdownMenu, added to the panel root, outside any of our style sheets) is styled inline the moment it appears.
/// </summary>
public static class HudDropdownStyle
{
    static readonly Color FieldBg = new Color(0.086f, 0.110f, 0.141f, 1f);      // rgb(22, 28, 36)
    static readonly Color FieldBgHover = new Color(0.125f, 0.165f, 0.212f, 1f);
    static readonly Color Rim = new Color(0.361f, 0.608f, 0.769f, 1f);          // rgb(92, 155, 196)
    static readonly Color RimHover = new Color(0.494f, 0.800f, 0.910f, 1f);     // rgb(126, 204, 232)
    static readonly Color Ink = new Color(0.918f, 0.957f, 1f, 1f);              // rgb(234, 244, 255)
    static readonly Color MenuBg = new Color(0.071f, 0.102f, 0.141f, 0.98f);
    static readonly Color ItemHover = new Color(0.361f, 0.608f, 0.769f, 0.25f);

    const string StyledFlag = "hud-dropdown-styled";

    public static void Apply(DropdownField dd)
    {
        if (dd == null) return;
        dd.style.height = 42f;
        dd.style.minHeight = 42f;

        var label = dd.Q<Label>(className: "unity-base-field__label");
        if (label != null && string.IsNullOrEmpty(dd.label)) label.style.display = DisplayStyle.None;

        var input = dd.Q(className: "unity-base-popup-field__input") ?? dd.Q(className: "unity-base-field__input");
        if (input != null)
        {
            input.style.backgroundColor = FieldBg;
            Rimmed(input, Rim, 2f, 8f);
            input.style.paddingLeft = 12f; input.style.paddingRight = 10f;
            input.style.marginLeft = input.style.marginRight = 0f;
            input.style.flexGrow = 1f;
        }
        var text = dd.Q<TextElement>(className: "unity-base-popup-field__text");
        if (text != null)
        {
            ReadableFont.Apply(text, size: 17);
            text.style.color = Ink;
            text.style.unityTextAlign = TextAnchor.MiddleLeft;
        }
        var arrow = dd.Q(className: "unity-base-popup-field__arrow");
        if (arrow != null)
        {
            arrow.style.unityBackgroundImageTintColor = RimHover;
            arrow.style.width = 14f; arrow.style.height = 14f;
        }

        AttachMenuSheet(dd);
        if (dd.ClassListContains(StyledFlag)) return;   // the callbacks once
        dd.AddToClassList(StyledFlag);
        dd.RegisterCallback<AttachToPanelEvent>(_ => AttachMenuSheet(dd));
        dd.RegisterCallback<PointerEnterEvent>(_ => { if (input != null) { input.style.backgroundColor = FieldBgHover; Rimmed(input, RimHover, 2f, 8f); } });
        dd.RegisterCallback<PointerLeaveEvent>(_ => { if (input != null) { input.style.backgroundColor = FieldBg; Rimmed(input, Rim, 2f, 8f); } });
        // The list opens on pointer down / click (or a key): style it as soon as it is in the panel.
        dd.RegisterCallback<PointerDownEvent>(_ => StyleMenuSoon(dd), TrickleDown.TrickleDown);
        dd.RegisterCallback<ClickEvent>(_ => StyleMenuSoon(dd), TrickleDown.TrickleDown);
        dd.RegisterCallback<KeyDownEvent>(_ => StyleMenuSoon(dd), TrickleDown.TrickleDown);
    }

    static StyleSheet s_menuSheet;

    /// <summary>The open list lives on the panel root, outside our cards: a sheet on the root reaches it wherever Unity puts it.</summary>
    static void AttachMenuSheet(VisualElement dd)
    {
        var root = dd.panel?.visualTree;
        if (root == null) return;
        if (s_menuSheet == null) s_menuSheet = Resources.Load<StyleSheet>("UI/HudDropdown");
        if (s_menuSheet != null && !root.styleSheets.Contains(s_menuSheet)) root.styleSheets.Add(s_menuSheet);
    }

    static void StyleMenuSoon(DropdownField dd)
    {
        dd.schedule.Execute(() => StyleMenus(dd)).ExecuteLater(0);
        dd.schedule.Execute(() => StyleMenus(dd)).ExecuteLater(40);
    }

    static void StyleMenus(DropdownField dd)
    {
        var root = dd.panel?.visualTree;
        if (root == null) return;
        root.Query(className: "unity-base-dropdown").ForEach(menu =>
        {
            var inner = menu.Q(className: "unity-base-dropdown__container-inner");
            if (inner != null)
            {
                inner.style.backgroundColor = MenuBg;
                Rimmed(inner, Rim, 2f, 8f);
                inner.style.paddingTop = inner.style.paddingBottom = 4f;
            }
            var outer = menu.Q(className: "unity-base-dropdown__container-outer");
            if (outer != null) { outer.style.backgroundColor = Color.clear; outer.style.borderTopWidth = outer.style.borderBottomWidth = outer.style.borderLeftWidth = outer.style.borderRightWidth = 0f; }
            menu.Query(className: "unity-base-dropdown__item").ForEach(item =>
            {
                item.style.backgroundColor = Color.clear;
                item.style.paddingTop = item.style.paddingBottom = 6f;
                item.style.paddingLeft = 6f;
                item.style.minHeight = 30f;
                var lbl = item.Q<Label>(className: "unity-base-dropdown__label") ?? item.Q<Label>();
                if (lbl != null) { ReadableFont.Apply(lbl, size: 16); lbl.style.color = Ink; }
                var check = item.Q(className: "unity-base-dropdown__checkmark");
                if (check != null) check.style.unityBackgroundImageTintColor = RimHover;
                if (item.ClassListContains(StyledFlag)) return;
                item.AddToClassList(StyledFlag);
                item.RegisterCallback<PointerEnterEvent>(_ => { item.style.backgroundColor = ItemHover; if (lbl != null) lbl.style.color = RimHover; });
                item.RegisterCallback<PointerLeaveEvent>(_ => { item.style.backgroundColor = Color.clear; if (lbl != null) lbl.style.color = Ink; });
            });
        });
    }

    static void Rimmed(VisualElement e, Color c, float w, float r)
    {
        e.style.borderTopWidth = e.style.borderBottomWidth = e.style.borderLeftWidth = e.style.borderRightWidth = w;
        e.style.borderTopColor = e.style.borderBottomColor = e.style.borderLeftColor = e.style.borderRightColor = c;
        e.style.borderTopLeftRadius = e.style.borderTopRightRadius = e.style.borderBottomLeftRadius = e.style.borderBottomRightRadius = r;
    }
}
