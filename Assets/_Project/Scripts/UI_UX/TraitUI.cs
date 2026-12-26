using UnityEngine;
using UnityEngine.UIElements;
using static JobTalkUI;

/// <summary>How a trait looks everywhere (2026-12-26): a green or red tile with a white picture, a gold rim when it is one of the rare ones.</summary>
public static class TraitUI
{
    public static readonly Color GoodColor = new Color32(80, 200, 100, 255), BadColor = new Color32(226, 92, 84, 255), RareColor = new Color32(244, 200, 70, 255);

    public static VisualElement Tile(TraitSlot t, float size)
    {
        var c = t.good ? GoodColor : BadColor; bool rare = TraitRules.Rare(t.pair);
        var e = new VisualElement { pickingMode = PickingMode.Ignore, style = { width = size, height = size, flexShrink = 0f, alignItems = Align.Center, justifyContent = Justify.Center, backgroundColor = Color.Lerp(c, Color.black, 0.42f) } };
        Box(e, rare ? RareColor : c, size > 40f ? 3f : 2f, size * 0.18f);
        e.Add(new VisualElement { pickingMode = PickingMode.Ignore, style = { width = size * 0.66f, height = size * 0.66f, backgroundImage = SkillTreeUI.IconOf(TraitRules.Of(t.pair).icon) } });
        return e;
    }

    /// <summary>Small tiles in a row with the name and text on hover.</summary>
    public static VisualElement Row(EmployeeRecord r, float size)
    {
        var row = new VisualElement { style = { flexDirection = FlexDirection.Row, flexWrap = Wrap.Wrap, flexShrink = 0f } };
        if (r?.traits != null)
            foreach (var real in r.traits)
            {
                var t = TraitWheelUI.Seen(r, real);
                var tile = Tile(t, size); tile.pickingMode = PickingMode.Position; tile.style.marginRight = 4f; tile.style.marginTop = 4f;
                RuntimeTooltip.Attach(tile, $"{EmployeeTraits.Name(t)}: {EmployeeTraits.Description(t.pair, t.good)}");
                row.Add(tile);
            }
        return row;
    }

    /// <summary>Tile, name and text in one line.</summary>
    public static VisualElement Line(TraitSlot t, float size, int nameSize, int textSize)
    {
        var row = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, flexShrink = 0f } };
        row.Add(Tile(t, size));
        var words = new VisualElement { pickingMode = PickingMode.Ignore, style = { flexShrink = 1f, flexGrow = 1f, flexBasis = 0f, marginLeft = 9f } };
        words.Add(Text(EmployeeTraits.Name(t), nameSize, Color.Lerp(t.good ? GoodColor : BadColor, Color.white, 0.35f), true));
        if (textSize > 0) words.Add(Text(EmployeeTraits.Description(t.pair, t.good), textSize, Dim));
        row.Add(words);
        return row;
    }

    public static string Key(EmployeeRecord r)
    {
        if (r?.traits == null) return "";
        var s = new System.Text.StringBuilder();
        foreach (var real in r.traits) { var t = TraitWheelUI.Seen(r, real); s.Append((int)t.pair).Append(t.good ? '+' : '-'); }
        return s.Append(TraitWheel.Waiting(r)).ToString();
    }
}
