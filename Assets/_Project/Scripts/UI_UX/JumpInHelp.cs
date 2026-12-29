using UnityEngine;
using UnityEngine.UIElements;

/// <summary>The card with the controls over the boss's head in Jump In (V), Mr Savage 2026-12-28. Opened and closed with
/// <see cref="GameAction.WalkHelp"/> (H); whether it is open is remembered, and the first time it is. Never takes the mouse.</summary>
public sealed class JumpInHelp
{
    private const string Pref = "JumpIn.Help";
    private const float Gap = 14f, Edge = 10f, TopBar = 54f, Aside = 110f;

    /// <summary>What the card says: keys (split by a space, each its own key cap) and what they do. A new control = one line.</summary>
    public static readonly (string keys, string does)[] Move =
    {
        ("W S", "Walk ahead / back"), ("A D", "Turn left / right"), ("Q E", "Step sideways"),
        ("SHIFT", "Hold to run"), ("SPACE", "Jump"), ("NUM_LOCK", "Keep walking"),
    };
    public static readonly (string keys, string does)[] Mouse =
    {
        ("RIGHT_MOUSE", "Hold: steer"), ("LEFT_MOUSE", "Hold: look around"), ("BOTH", "Hold: walk ahead"),
        ("WHEEL", "Zoom in / out"), ("F", "Use what is in front"), ("V", "Back to the overview"),
    };

    private readonly GameObject _go;
    private readonly VisualElement _root, _card, _tail;
    private Vector2 _at;
    private bool _placed;

    public static bool Open { get => PlayerPrefs.GetInt(Pref, 1) == 1; private set => PlayerPrefs.SetInt(Pref, value ? 1 : 0); }
    public static string KeyText => KeyBindings.KeyName(KeyBindings.Get(GameAction.WalkHelp));

    public JumpInHelp()
    {
        _go = new GameObject("[JumpInHelp]") { hideFlags = HideFlags.DontSave };
        _go.SetActive(false);                      // panel settings first, or the panel asserts
        var doc = _go.AddComponent<UIDocument>();
        doc.panelSettings = SharedPanelSettings.Find();
        doc.sortingOrder = UILayers.Hud - 1f;      // the bars and every window cover it
        _go.SetActive(true);
        _root = doc.rootVisualElement;
        _root.style.position = Position.Absolute;
        _root.style.left = _root.style.top = _root.style.right = _root.style.bottom = 0f;

        _card = new VisualElement();
        var s = _card.style;
        s.position = Position.Absolute;
        s.paddingLeft = s.paddingRight = 18f; s.paddingTop = 12f; s.paddingBottom = 12f;
        s.backgroundColor = new Color(0.05f, 0.08f, 0.15f, 0.9f);
        Round(_card, 12f);
        s.borderLeftWidth = s.borderRightWidth = s.borderTopWidth = s.borderBottomWidth = 2f;
        s.borderLeftColor = s.borderRightColor = s.borderTopColor = s.borderBottomColor = new Color(0.36f, 0.62f, 0.9f);

        var title = Text("BOSS CONTROLS", 22, true, new Color(1f, 0.8f, 0.25f));
        title.style.unityTextAlign = TextAnchor.MiddleCenter;
        title.style.marginBottom = 8f;
        _card.Add(title);
        var columns = new VisualElement();
        columns.style.flexDirection = FlexDirection.Row;
        columns.Add(Column(Move, 118f));
        var right = Column(Mouse, 146f);
        right.style.marginLeft = 26f;
        columns.Add(right);
        _card.Add(columns);
        var foot = Text(KeyText + " hides or shows this", 17, false, new Color(0.72f, 0.82f, 0.95f));
        foot.style.unityTextAlign = TextAnchor.MiddleCenter;
        foot.style.marginTop = 8f;
        _card.Add(foot);

        _tail = new VisualElement();
        _tail.style.position = Position.Absolute;
        _tail.style.width = _tail.style.height = 16f;
        _tail.style.backgroundColor = new Color(0.36f, 0.62f, 0.9f);
        _tail.style.rotate = new Rotate(45f);
        _root.Add(_tail);
        _root.Add(_card);
        _root.pickingMode = PickingMode.Ignore;
        _root.Query<VisualElement>().ForEach(e => e.pickingMode = PickingMode.Ignore);
        _root.style.visibility = Visibility.Hidden;
    }

    public void Toggle() { Open = !Open; _placed = false; }

    /// <summary>Every frame after the camera moved.</summary>
    /// <param name="head">Just above the top of the head or hat, world space.</param>
    /// <param name="firstPerson">Nobody to be seen: top middle of the screen then.</param>
    public void Follow(Camera camera, Vector3 head, bool firstPerson, bool hidden)
    {
        var panel = _root.panel;
        Vector2 size = _card.layout.size, screen = _root.layout.size;
        if (!Open || hidden || panel == null || camera == null || float.IsNaN(size.x) || size.x < 1f || float.IsNaN(screen.x) || screen.x < 1f)
        {
            _root.style.visibility = Visibility.Hidden;
            _placed = false;
            return;
        }
        Vector2 at = firstPerson ? new Vector2(screen.x * 0.5f, TopBar) : RuntimePanelUtils.CameraTransformWorldToPanel(panel, head, camera);
        Vector2 spot = Spot(at, size, screen, firstPerson, out bool above);
        _at = _placed ? Vector2.Lerp(_at, spot, 1f - Mathf.Exp(-18f * Mathf.Min(Time.unscaledDeltaTime, 0.1f))) : spot;
        _placed = true;
        _card.style.left = _at.x;
        _card.style.top = _at.y;
        // The corner that points at the head, half under the card.
        bool points = above && Mathf.Abs(_at.y - spot.y) < 30f;
        _tail.style.display = points ? DisplayStyle.Flex : DisplayStyle.None;
        _tail.style.left = Mathf.Clamp(at.x, _at.x + 24f, _at.x + size.x - 24f) - 8f;
        _tail.style.top = _at.y + size.y - 9f;
        _root.style.visibility = Visibility.Visible;
    }

    /// <summary>Top left corner of the card: over the head; beside it when there is no room above, so it never covers the boss.</summary>
    public static Vector2 Spot(Vector2 head, Vector2 card, Vector2 screen, bool firstPerson, out bool above)
    {
        float most = Mathf.Max(Edge, screen.x - card.x - Edge);
        float centred = Mathf.Clamp(head.x - card.x * 0.5f, Edge, most);
        above = false;
        if (firstPerson) return new Vector2(centred, TopBar);
        float y = head.y - Gap - card.y;
        above = y >= TopBar;
        if (above) return new Vector2(centred, Mathf.Min(y, screen.y - card.y - Edge));
        bool right = head.x + Aside + card.x + Edge <= screen.x;
        return new Vector2(Mathf.Clamp(right ? head.x + Aside : head.x - Aside - card.x, Edge, most), TopBar);
    }

    public void Close() { if (_go != null) Object.Destroy(_go); }

    private static VisualElement Column((string keys, string does)[] lines, float keysWide)
    {
        var column = new VisualElement();
        foreach (var (keys, does) in lines)
        {
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.height = 36f;
            row.style.flexShrink = 0f;
            var caps = new VisualElement();
            caps.style.flexDirection = FlexDirection.Row;
            caps.style.width = keysWide;
            caps.style.flexShrink = 0f;
            foreach (var key in keys.Split(' '))
            {
                var cap = Text(key.Replace('_', ' '), 17, true, new Color(0.07f, 0.1f, 0.17f));
                cap.style.unityTextAlign = TextAnchor.MiddleCenter;
                cap.style.backgroundColor = new Color(1f, 0.8f, 0.25f);
                cap.style.minWidth = 30f;
                cap.style.height = 28f;
                cap.style.paddingLeft = cap.style.paddingRight = 7f;
                cap.style.marginRight = 6f;
                Round(cap, 6f);
                caps.Add(cap);
            }
            row.Add(caps);
            var text = Text(does, 19, false, Color.white);
            text.style.whiteSpace = WhiteSpace.NoWrap;
            row.Add(text);
            column.Add(row);
        }
        return column;
    }

    private static Label Text(string text, int size, bool bold, Color colour)
    {
        var l = new Label(text);
        ReadableFont.Apply(l, bold, size);
        l.style.color = colour;
        l.style.marginLeft = l.style.marginRight = l.style.marginTop = l.style.marginBottom = 0f;
        l.style.paddingLeft = l.style.paddingRight = l.style.paddingTop = l.style.paddingBottom = 0f;
        return l;
    }

    private static void Round(VisualElement e, float r)
        => e.style.borderTopLeftRadius = e.style.borderTopRightRadius = e.style.borderBottomLeftRadius = e.style.borderBottomRightRadius = r;
}
