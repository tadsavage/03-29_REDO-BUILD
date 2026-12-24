using UnityEngine;
using UnityEngine.UIElements;

/// <summary>The flag over the first square of a room being drawn (its name and price) and the line at the top that says what to do.</summary>
public class RoomBuildUI : MonoBehaviour
{
    VisualElement _flag;
    Label _title, _price, _hint;
    float _shown;
    bool _visible;

    public static RoomBuildUI Create()
    {
        var go = new GameObject("RoomBuildUI");
        go.SetActive(false);
        var doc = go.AddComponent<UIDocument>();
        doc.panelSettings = SharedPanelSettings.Find();
        doc.sortingOrder = 999998;   // under the HUD
        var ui = go.AddComponent<RoomBuildUI>();
        go.SetActive(true);
        ui.Build(doc.rootVisualElement);
        return ui;
    }

    void Build(VisualElement root)
    {
        root.pickingMode = PickingMode.Ignore;

        _hint = Text(root, 24, false, Color.white);
        _hint.style.position = Position.Absolute;
        _hint.style.top = 96; _hint.style.alignSelf = Align.Center;
        Box(_hint, new Color(0.07f, 0.13f, 0.24f, 0.95f), new Color(0.29f, 0.60f, 0.85f), 10);

        // Card on a pole; the pole's foot stands on the square.
        _flag = new VisualElement { pickingMode = PickingMode.Ignore };
        _flag.style.position = Position.Absolute;
        _flag.style.alignItems = Align.FlexStart;
        _flag.style.display = DisplayStyle.None;
        var card = new VisualElement { pickingMode = PickingMode.Ignore };
        Box(card, new Color(0.07f, 0.13f, 0.24f, 0.96f), new Color(1f, 0.79f, 0.16f), 8);
        _title = Text(card, 24, true, Color.white);
        _price = Text(card, 30, true, new Color(1f, 0.82f, 0.25f));
        var pole = new VisualElement { pickingMode = PickingMode.Ignore };
        pole.style.width = 5; pole.style.height = 70;
        pole.style.backgroundColor = new Color(1f, 0.79f, 0.16f);
        _flag.Add(card); _flag.Add(pole);
        _flag.style.translate = new Translate(0, Length.Percent(-100));
        root.Add(_flag);
    }

    static Label Text(VisualElement parent, int size, bool bold, Color color)
    {
        var l = new Label { pickingMode = PickingMode.Ignore };
        ReadableFont.Apply(l, bold, size);
        l.style.color = color;
        l.style.marginTop = l.style.marginBottom = 0;
        parent.Add(l);
        return l;
    }

    static void Box(VisualElement el, Color back, Color edge, int round)
    {
        el.style.backgroundColor = back;
        el.style.borderTopColor = el.style.borderBottomColor = el.style.borderLeftColor = el.style.borderRightColor = edge;
        el.style.borderTopWidth = el.style.borderBottomWidth = el.style.borderLeftWidth = el.style.borderRightWidth = 3;
        el.style.borderTopLeftRadius = el.style.borderTopRightRadius = el.style.borderBottomLeftRadius = el.style.borderBottomRightRadius = round;
        el.style.paddingLeft = el.style.paddingRight = 14;
        el.style.paddingTop = el.style.paddingBottom = 6;
    }

    public void Hint(string text) => _hint.text = text;

    public void HideFlag() { _flag.style.display = DisplayStyle.None; _visible = false; }

    /// <summary>Shows the flag over a world point. The price counts toward the new figure; a problem turns it red and says why.</summary>
    public void Flag(string title, int price, string problem, Vector3 world)
    {
        var cam = Camera.main;
        var panel = _flag.panel;
        if (cam == null || panel == null || cam.WorldToViewportPoint(world).z <= 0f) { _flag.style.display = DisplayStyle.None; return; }
        if (!_visible) { _shown = price; _visible = true; }
        _shown = Mathf.MoveTowards(_shown, price, Mathf.Max(4000f, Mathf.Abs(price - _shown) * 10f) * Time.unscaledDeltaTime);
        _title.text = title;
        _price.text = (price == 0 ? "Free (stored)" : "$" + Mathf.RoundToInt(_shown).ToString("N0")) + (problem != null ? "\n<size=20>" + problem + "</size>" : "");
        _price.style.color = problem != null ? new Color(1f, 0.38f, 0.32f) : new Color(1f, 0.82f, 0.25f);
        var at = RuntimePanelUtils.CameraTransformWorldToPanel(panel, world, cam);
        _flag.style.left = at.x - 2; _flag.style.top = at.y;
        _flag.style.display = DisplayStyle.Flex;
    }
}
