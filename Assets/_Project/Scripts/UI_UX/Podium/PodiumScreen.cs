using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>The words over the podium: the title, and the panel that hangs at the upper right of somebody's head.</summary>
public class PodiumScreen
{
    private static readonly Color Navy = new(0.05f, 0.08f, 0.13f, 0.94f), Tile = new(1f, 1f, 1f, 0.07f), Ink = new(0.95f, 0.97f, 1f), Dim = new(0.66f, 0.75f, 0.85f);
    private const float Width = 470f;

    private readonly VisualElement _root, _title, _panel;
    private readonly Label _big, _small;
    private float _pop;
    public bool PanelShown { get; private set; }

    private static Color Metal(int place) => place switch { 1 => new Color(1f, 0.80f, 0.28f), 2 => new Color(0.80f, 0.86f, 0.93f), 3 => new Color(0.90f, 0.58f, 0.34f), _ => new Color(0.45f, 0.70f, 0.90f) };
    private static string Place(int place) => place switch { 1 => "FIRST PLACE", 2 => "SECOND PLACE", 3 => "THIRD PLACE", 4 => "FOURTH PLACE", _ => "FIFTH PLACE" };

    public PodiumScreen(VisualElement root)
    {
        _root = root;
        root.pickingMode = PickingMode.Ignore;
        _title = new VisualElement { pickingMode = PickingMode.Ignore, style = { position = Position.Absolute, left = 0f, right = 0f, top = 70f, alignItems = Align.Center, display = DisplayStyle.None } };
        _big = Text("", 74, new Color(1f, 0.80f, 0.28f), true); _small = Text("", 28, Ink);
        foreach (var l in new[] { _big, _small }) l.style.textShadow = new TextShadow { offset = new Vector2(0f, 3f), blurRadius = 8f, color = new Color(0f, 0f, 0f, 0.7f) };
        _title.Add(_big); _title.Add(_small);
        root.Add(_title);
        _panel = new VisualElement { pickingMode = PickingMode.Ignore, style = { position = Position.Absolute, width = Width, backgroundColor = Navy, display = DisplayStyle.None, paddingLeft = 24f, paddingRight = 24f, paddingTop = 18f, paddingBottom = 20f, transformOrigin = new TransformOrigin(0f, Length.Percent(30f)) } };
        root.Add(_panel);
        var hint = Text("Click: next   ·   Esc: straight to work", 18, new Color(1f, 1f, 1f, 0.62f));
        hint.style.position = Position.Absolute; hint.style.bottom = 28f; hint.style.left = 0f; hint.style.right = 0f; hint.style.unityTextAlign = TextAnchor.MiddleCenter;
        root.Add(hint);
    }

    private static Label Text(string s, int size, Color c, bool bold = false)
    {
        var l = new Label(s) { pickingMode = PickingMode.Ignore };
        l.style.color = c; l.style.whiteSpace = WhiteSpace.Normal;
        l.style.marginLeft = l.style.marginRight = l.style.marginTop = l.style.marginBottom = l.style.paddingLeft = l.style.paddingRight = l.style.paddingTop = l.style.paddingBottom = 0f;
        ReadableFont.Apply(l, bold, size);
        return l;
    }

    /// <param name="low">At the bottom: the sign needs the top.</param>
    public void Title(string big, string small, bool low = false) { _title.style.top = low ? StyleKeyword.Auto : 70f; _title.style.bottom = low ? 70f : StyleKeyword.Auto; _big.text = big; _small.text = small; _title.style.display = DisplayStyle.Flex; }
    public void HideTitle() => _title.style.display = DisplayStyle.None;
    public void HidePanel() { PanelShown = false; _panel.style.display = DisplayStyle.None; }

    public void ShowPanel(PodiumPlace p)
    {
        Fill(Place(p.place), Metal(p.place), p.who.rec.employeeName, $"{p.who.rec.role.DisplayName()}  ·  level {Mathf.Max(1, p.who.rec.skillLevel)}", p.line);
        var tiles = new List<(string, string)>();
        if (p.who.minutes > 0) tiles.Add((p.who.minutes < 60 ? $"{p.who.minutes}m" : $"{p.who.minutes / 60f:0.#}h", "worked"));
        if (p.who.jobs > 0) tiles.Add(($"{p.who.jobs:N0}", p.who.jobs == 1 ? "job" : "jobs"));
        if (p.who.pallets > 0) tiles.Add(($"{p.who.pallets:N0}", p.who.pallets == 1 ? "pallet" : "pallets"));
        if (p.who.cases > 0) tiles.Add(($"{p.who.cases:N0}", p.who.cases == 1 ? "case" : "cases"));
        if (tiles.Count == 0) return;
        var row = new VisualElement { style = { flexDirection = FlexDirection.Row, marginTop = 16f } };
        for (int i = 0; i < tiles.Count; i++)
        {
            var t = new VisualElement { style = { flexGrow = 1f, flexBasis = 0f, backgroundColor = Tile, alignItems = Align.Center, paddingTop = 8f, paddingBottom = 8f, marginLeft = i == 0 ? 0f : 8f } };
            Round(t, 8f);
            t.Add(Text(tiles[i].Item1, 27, Ink, true)); t.Add(Text(tiles[i].Item2, 16, Dim));
            row.Add(t);
        }
        _panel.Add(row);
    }

    public void ShowRat(string line) => Fill("FIRST PLACE", Metal(1), "Some rat", "Audience", line);

    private void Fill(string place, Color metal, string name, string job, string line)
    {
        _panel.Clear();
        PanelShown = true; _pop = 0f;
        Round(_panel, 14f);
        _panel.style.borderTopWidth = 6f; _panel.style.borderTopColor = metal;
        _panel.Add(Text(place, 20, metal, true));
        _panel.Add(Text(name, 38, Ink, true));
        _panel.Add(Text(job, 19, Dim));
        var l = Text(line, 25, Ink); l.style.marginTop = 14f;
        _panel.Add(l);
        _panel.style.opacity = 0f;
        _panel.style.display = DisplayStyle.Flex;
    }

    private static void Round(VisualElement e, float r) => e.style.borderTopLeftRadius = e.style.borderTopRightRadius = e.style.borderBottomLeftRadius = e.style.borderBottomRightRadius = r;

    /// <summary>Keeps the panel beside the head, inside the screen.</summary>
    /// <param name="wide">Everybody is in the picture: higher up, clear of the faces.</param>
    public void Follow(Camera cam, Vector3 head, bool wide = false, float aside = 150f)
    {
        if (!PanelShown || _root.panel == null) return;
        _pop = Mathf.Min(1f, _pop + Time.unscaledDeltaTime / 0.28f);
        float x = _pop - 1f, s = 1f + 2.4f * x * x * x + 1.4f * x * x;
        _panel.style.opacity = Mathf.Clamp01(_pop * 2f);
        _panel.style.scale = new Scale(new Vector2(s, s));
        var at = RuntimePanelUtils.CameraTransformWorldToPanel(_root.panel, head, cam);
        float w = _root.resolvedStyle.width, h = _root.resolvedStyle.height, mine = _panel.resolvedStyle.height;
        if (float.IsNaN(w) || float.IsNaN(mine)) return;
        _panel.style.left = Mathf.Clamp(at.x + aside, 20f, Mathf.Max(20f, w - Width - 30f));
        _panel.style.top = Mathf.Clamp(at.y - (wide ? 330f : 150f), 30f, Mathf.Max(30f, h - mine - 80f));
    }
}
