using System;
using System.Collections.Generic;
using GameCore.Inventory;
using GameCore.Services;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>The row of commodity buttons over an item list: one click shows that commodity and nothing of the others. The choice
/// is remembered per screen. A red number on a button = items of that commodity that are short, so nothing hidden is forgotten.</summary>
public sealed class CommodityBar : VisualElement
{
    /// <summary>null = everything (only on screens that offer ALL).</summary>
    public Commodity? Choice { get; private set; }
    public event Action Changed;

    private readonly string _key;
    private readonly List<(Commodity? c, Button b, Label n)> _buttons = new();
    private static readonly Color Idle = new(.12f, .17f, .23f), Ink = new(.80f, .87f, .93f);

    public CommodityBar(string screen, bool withAll)
    {
        name = "CommodityBar";
        _key = "Commodity." + screen;
        style.flexDirection = FlexDirection.Row; style.flexShrink = 0; style.marginBottom = 8;
        int saved = PlayerPrefs.GetInt(_key, withAll ? -1 : 0);
        Choice = saved >= 0 && saved < CommodityRules.All.Length ? (Commodity)saved : withAll ? null : Commodity.Grocery;
        if (withAll) AddButton(null);
        foreach (var c in CommodityRules.All) AddButton(c);
        Paint();
    }

    public bool Shows(Commodity c) => Choice == null || Choice == c;
    public bool Shows(SkuData sku) => sku != null && Shows(sku.Commodity);

    public void Pick(Commodity? c, bool tell = true)
    {
        if (Choice == c) return;
        Choice = c;
        PlayerPrefs.SetInt(_key, c == null ? -1 : (int)c.Value);
        Paint();
        if (tell) Changed?.Invoke();
    }

    /// <summary>The red numbers: how many items of each commodity are short.</summary>
    public void SetShort(Func<Commodity, int> count)
    {
        foreach (var (c, _, n) in _buttons)
        {
            int k = c == null ? 0 : count(c.Value);
            n.text = k > 99 ? "99+" : k.ToString();
            n.style.display = k > 0 ? DisplayStyle.Flex : DisplayStyle.None;
        }
    }

    private void AddButton(Commodity? c)
    {
        var b = new Button { text = c == null ? "ALL" : CommodityRules.Name(c.Value).ToUpperInvariant(), focusable = false, name = "Commodity-" + (c?.ToString() ?? "All") };
        b.clicked += () => { AudioManager.Play("UIClick"); Pick(c); };
        ReadableFont.Apply(b, true, 16);
        var s = b.style;
        s.height = 36; s.minWidth = c == null ? 70 : 132; s.marginLeft = 0; s.marginRight = 6; s.marginTop = s.marginBottom = 0;
        s.paddingLeft = s.paddingRight = 16; s.flexDirection = FlexDirection.Row; s.justifyContent = Justify.Center; s.alignItems = Align.Center;
        s.borderTopLeftRadius = s.borderTopRightRadius = s.borderBottomLeftRadius = s.borderBottomRightRadius = 8;
        s.borderTopWidth = s.borderBottomWidth = s.borderLeftWidth = s.borderRightWidth = 2;
        var n = new Label { pickingMode = PickingMode.Ignore };
        ReadableFont.Apply(n, true, 13);
        n.style.position = Position.Absolute; n.style.right = 4; n.style.top = 5;
        n.style.minWidth = 20; n.style.height = 20; n.style.paddingLeft = n.style.paddingRight = 4; n.style.paddingTop = n.style.paddingBottom = 0;
        n.style.unityTextAlign = TextAnchor.MiddleCenter; n.style.color = Color.white; n.style.backgroundColor = new Color(.78f, .16f, .14f);
        n.style.borderTopLeftRadius = n.style.borderTopRightRadius = n.style.borderBottomLeftRadius = n.style.borderBottomRightRadius = 10;
        n.style.display = DisplayStyle.None;
        b.Add(n);
        if (c != null) { s.paddingLeft = 14; s.paddingRight = 34; }     // room for the red number
        Add(b);
        _buttons.Add((c, b, n));
    }

    private void Paint()
    {
        foreach (var (c, b, _) in _buttons)
        {
            bool on = Choice == c; var tint = c == null ? new Color(.45f, .52f, .60f) : CommodityRules.Tint(c.Value);
            b.style.backgroundColor = on ? tint : Idle;
            b.style.color = on ? Color.white : Ink;
            b.style.borderTopColor = b.style.borderBottomColor = b.style.borderLeftColor = b.style.borderRightColor = on ? Color.white : tint;
        }
    }

    // ── the small coloured tag beside an item ────────────────────────────────────────────────────────────
    public static Label Tag(SkuData sku, int size = 11) => Tag(sku != null ? sku.Commodity : Commodity.Grocery, size);

    public static Label Tag(Commodity c, int size = 11)
    {
        var l = new Label(CommodityRules.Name(c).ToUpperInvariant()) { name = "CommodityTag", pickingMode = PickingMode.Ignore };
        ReadableFont.Apply(l, true, size);
        l.style.color = Color.white; l.style.backgroundColor = CommodityRules.Tint(c);
        l.style.alignSelf = Align.FlexStart; l.style.flexShrink = 0; l.style.whiteSpace = WhiteSpace.NoWrap;
        l.style.marginTop = l.style.marginBottom = 1; l.style.marginLeft = 0; l.style.marginRight = 4;
        l.style.paddingLeft = l.style.paddingRight = 6; l.style.paddingTop = l.style.paddingBottom = 1;
        l.style.borderTopLeftRadius = l.style.borderTopRightRadius = l.style.borderBottomLeftRadius = l.style.borderBottomRightRadius = 5;
        l.style.unityTextAlign = TextAnchor.MiddleCenter;
        return l;
    }

    /// <summary>Tag for an item number, for lists that only know that.</summary>
    public static Label TagFor(string skuId, int size = 11)
    {
        ServiceLocator.TryGet<InventoryService>(out var inv);
        return Tag(string.IsNullOrEmpty(skuId) ? null : inv?.GetSkuData(skuId), size);
    }

    /// <summary>"Oranges · Produce": for lines that are plain text.</summary>
    public static string Named(SkuData sku) => sku == null ? "" : $"{sku.ItemDescription} · {CommodityRules.Name(sku.Commodity)}";
}
