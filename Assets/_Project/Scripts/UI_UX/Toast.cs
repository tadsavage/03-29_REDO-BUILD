using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using GameCore.TitleMenu;
using GameCore.Hud;

/// <summary>
/// The toast: a clipboard with the message written on it in marker. It drops in from the top under the top bar, the nail catches it
/// with a jerk, it swings and comes to rest, and is pulled up again after 7 seconds. A click plucks it off the nail: it drops off
/// the screen and a few loose sheets flutter away. Messages close together each get a clipboard of their own: the new one drops in
/// among the others, which slide aside (never more than ClipboardMotion.Most). Writing = black and red marker (ClipboardInk). Motion = ClipboardMotion, pictures =
/// Art/Tools/toast_clipboard.py. Everything runs on real time, so it looks the same paused and at 10x.
/// </summary>
public class UIToast : MonoBehaviour
{
    /// <summary>Sorting order of the toast's own document. Above every panel, including the windows
    /// that deliberately outrank the HUD (see UILayers).</summary>
    public const float ToastSortingOrder = 1000100f;

    private const float Stay = 7f;                          // seconds it hangs, every message (Mr Savage, 2026-12-29)
    private const int Sheets = 3;                           // that come loose when it is plucked
    private const float SheetW = 108f * Big, SheetH = 134f * Big;
    private const float Big = 1.25f;                        // the one number for its size (Mr Savage: 25% bigger than the first one)
    private const float BoardW = 280f * Big, BoardH = 380f * Big;
    private const float HoleX = 140f * Big, HoleY = 22f * Big;          // the hole it hangs by
    private const float PaperX = 48f * Big, PaperY = 82f * Big, PaperW = 184f * Big, PaperH = 240f * Big;   // the paper: where there is room to write
    private const float NailSize = 24f * Big, NailGap = 24f * Big;      // the nail sits this far under the top bar
    private const int MaxFont = 45, MinFont = 15;
    // the strip of masking tape on the clip, drawn into the picture: its middle, and the room to write the owner's name
    private const float TapeX = 140f * Big, TapeY = 54f * Big, TapeW = 52f * Big, TapeH = 28f * Big;
    private const int MaxNameFont = 30;
    private const float EyeDistance = 1000f;                // nearer = more perspective when it turns
    private const float Thick = 12f;                        // of the board, seen from the side
    private const string MarkerFont = "Resource_Fonts/PermanentMarker-Regular";
    private static readonly Color Ink = new Color(0.09f, 0.09f, 0.13f);

    private enum Phase { Hanging, Leaving, Falling }

    /// <summary>One clipboard with its nail.</summary>
    private class Card
    {
        public VisualElement board, nail;
        public Label text, name;
        public string message;
        public Phase phase;
        public float timer;                 // seconds left on screen
        public float clock;                 // seconds since it was let go
        public float leaving;               // seconds since it was pulled up
        public float falling, side, fromX, fromY, fromTilt;     // plucked
        public float x, speed;              // where its nail is, from the middle of the screen, and how fast it is sliding
        public float turn;                  // degrees about its upright axis, as drawn
    }

    private class Sheet { public VisualElement e; public float t, side, seed, x, y; }
    private static readonly List<Sheet> _sheets = new List<Sheet>();
    private static readonly List<Card> _cards = new List<Card>();     // all of them on screen, oldest first
    private static readonly List<Card> _row = new List<Card>();       // the hanging ones, left to right

    private static VisualElement _root, _topBar;
    private static Label _ruler;            // never seen: it stays at MaxFont and is only there to measure with
    private static GameObject _layer;
    private static Texture2D _picture, _nailPicture;

    private void Awake()
    {
        var doc = GetComponent<UIDocument>();
        var root = doc != null ? doc.rootVisualElement : null;
        if (root == null)
        {
            Debug.LogError($"[UIToast] No UIDocument with a root on GameObject '{gameObject.name}'.", this);
            enabled = false;
            return;
        }
        // This is the HUD document (top bar + the panels built into it), NOT the toast's layer. Kept high because the
        // panels built into this document have to cover the bottom bar.
        doc.sortingOrder = UILayers.Hud;
        root.pickingMode = PickingMode.Ignore;
        _topBar = root.Q("TopBar");
        BuildLayer(doc.panelSettings);
    }

    /// <summary>The toast has a document of its own, above every window. It must be a ROOT object: a UIDocument under another
    /// one is nested inside that one's document and its sortingOrder counts for nothing. Configured before it is switched on.</summary>
    private static void BuildLayer(PanelSettings settings)
    {
        if (_layer != null) Destroy(_layer);
        _layer = new GameObject("[ToastLayer]");
        _layer.SetActive(false);
        var doc = _layer.AddComponent<UIDocument>();
        doc.panelSettings = settings;
        doc.sortingOrder = ToastSortingOrder;
        _layer.SetActive(true);

        var root = doc.rootVisualElement;
        root.pickingMode = PickingMode.Ignore;
        _root = root;
        Forget();

        _picture = Resources.Load<Texture2D>("Toast/Clipboard");
        _nailPicture = Resources.Load<Texture2D>("Toast/ClipboardNail");

        _ruler = Writing(root);
        _ruler.style.fontSize = MaxFont;
        _ruler.style.visibility = Visibility.Hidden;
    }

    private static void Forget() { _sheets.Clear(); _cards.Clear(); _row.Clear(); }

    private static Card NewCard()
    {
        var c = new Card();
        c.board = Box(_root, BoardW, BoardH);
        c.board.generateVisualContent += ctx => DrawBoard(ctx, c);
        c.board.style.transformOrigin = new TransformOrigin(HoleX, HoleY);
        c.board.usageHints = UsageHints.DynamicTransform;
        c.board.RegisterCallback<PointerDownEvent>(evt => OnClick(evt, c));

        c.text = Writing(c.board);
        c.text.enableRichText = true;        // red marker

        c.name = Writing(c.board);           // whose clipboard it is
        c.name.style.left = TapeX - TapeW * 0.5f; c.name.style.top = TapeY - TapeH * 0.5f; c.name.style.width = TapeW; c.name.style.height = TapeH;
        c.name.style.whiteSpace = WhiteSpace.NoWrap;
        c.name.style.rotate = new Rotate(-2f);   // as crooked as the tape

        c.nail = Box(_root, NailSize, NailSize);
        c.nail.style.backgroundImage = _nailPicture;
        return c;
    }

    /// <summary>The picture as a sheet in space, turned about the upright line through the hole: the near side comes out a
    /// little taller, the side of the board shows there, and it is a shade darker while it faces away from the light.</summary>
    private static void DrawBoard(MeshGenerationContext ctx, Card c)
    {
        if (_picture == null) return;
        float sin = Mathf.Sin(c.turn * Mathf.Deg2Rad), cos = Mathf.Cos(c.turn * Mathf.Deg2Rad);
        Vector3 At(float x, float y, float back)
        {
            float k = EyeDistance / (EyeDistance + (x - HoleX) * sin + back * cos);
            return new Vector3(HoleX + ((x - HoleX) * cos - back * sin) * k, HoleY + (y - HoleY) * k, Vertex.nearZ);
        }

        if (Mathf.Abs(c.turn) > 0.05f)
        {
            float x = (sin > 0f ? 10.5f : 269.5f) * Big, top = 47f * Big, foot = 359f * Big;    // the near edge, without the round corners
            Vector3 a = At(x, top, 0f), b = At(x, foot, 0f), e = At(x, top, Thick), d = At(x, foot, Thick);
            Quad(ctx.Allocate(4, 6), sin > 0f ? e : a, sin > 0f ? a : e, sin > 0f ? b : d, sin > 0f ? d : b, new Color32(74, 43, 22, 255));
        }

        const int N = 8;
        var mesh = ctx.Allocate((N + 1) * (N + 1), N * N * 6, _picture);
        byte light = (byte)(255f * (1f - Mathf.Max(0f, sin) * 0.45f));
        var tint = new Color32(light, light, light, 255);
        for (int j = 0; j <= N; j++)
            for (int i = 0; i <= N; i++)
            {
                float u = i / (float)N, v = j / (float)N;
                var region = mesh.uvRegion;
                mesh.SetNextVertex(new Vertex { position = At(u * BoardW, v * BoardH, 0f), tint = tint,
                    uv = new Vector2(region.x + u * region.width, region.y + (1f - v) * region.height) });
            }
        for (int j = 0; j < N; j++)
            for (int i = 0; i < N; i++)
            {
                int p = j * (N + 1) + i, q = p + N + 1;
                foreach (int n in new[] { p, p + 1, q + 1, p, q + 1, q }) mesh.SetNextIndex((ushort)n);
            }
    }

    private static void Quad(MeshWriteData mesh, Vector3 topLeft, Vector3 topRight, Vector3 footRight, Vector3 footLeft, Color32 colour)
    {
        foreach (var p in new[] { topLeft, topRight, footRight, footLeft }) mesh.SetNextVertex(new Vertex { position = p, tint = colour });
        foreach (int n in new[] { 0, 1, 2, 0, 2, 3 }) mesh.SetNextIndex((ushort)n);
    }

    private static VisualElement Box(VisualElement parent, float w, float h)
    {
        var e = new VisualElement { pickingMode = PickingMode.Ignore };
        e.style.position = Position.Absolute;
        e.style.width = w; e.style.height = h;
        parent.Add(e);
        return e;
    }

    private static Label Writing(VisualElement parent)
    {
        var l = new Label { pickingMode = PickingMode.Ignore, enableRichText = false };
        var s = l.style;
        s.position = Position.Absolute;
        s.whiteSpace = WhiteSpace.Normal;
        s.unityTextAlign = TextAnchor.MiddleCenter;
        s.color = Ink;
        s.marginLeft = s.marginRight = s.marginTop = s.marginBottom = 0f;
        s.paddingLeft = s.paddingRight = s.paddingTop = s.paddingBottom = 0f;
        var font = Resources.Load<Font>(MarkerFont);
        if (font != null) s.unityFontDefinition = new StyleFontDefinition(FontDefinition.FromFont(font));
        parent.Add(l);
        return l;
    }

    private void OnDestroy()
    {
        if (_layer != null) Destroy(_layer);
        _layer = null; _root = _topBar = null; _ruler = null;
        Forget();
    }

    /// <summary>duration is no longer used: every message hangs for Stay seconds, or until it is clicked.</summary>
    public static void Show(string msg, float duration = 1.5f)
    {
        // Mirrored into the Systems Log regardless of whether the toast itself is ready: SystemsLogWindow.Log buffers until
        // its own UI exists, so nothing said before that point is lost.
        if (!msg.StartsWith("Profile is") && !msg.Contains("fully charged")) SystemsLogWindow.Log(msg);   // graphics-profile changes are noise in the log (Tad)

        if (_root == null || _root.panel == null) return;
        Present(msg);
    }

    private static void Present(string msg)
    {
        // The very same words again: that clipboard gets a knock and its time over, not a twin.
        foreach (var old in _row)
            if (old.message == msg)
            {
                if (old.clock >= ClipboardMotion.DropTime + ClipboardMotion.SwingTime) old.clock = ClipboardMotion.DropTime;
                old.timer = Stay + Mathf.Max(0f, ClipboardMotion.DropTime - old.clock);
                return;
            }

        // No room for another: the one that has hung longest is pulled up early.
        if (_row.Count >= ClipboardMotion.Most)
            foreach (var oldest in _cards)
                if (oldest.phase == Phase.Hanging) { PullUp(oldest); break; }

        var c = NewCard();
        c.message = msg;
        Write(c, msg);
        // Real seconds, never scaled by the game speed: it has to work while paused, which is when the quick-save toast fires.
        c.phase = Phase.Hanging;
        c.timer = Stay + ClipboardMotion.DropTime;
        int place = ClipboardMotion.Wedge(_row.Count);
        _cards.Add(c);
        _row.Insert(place, c);
        c.x = Place(place);                 // drops straight into its own place, the others slide out of its way
        Pose(c);
    }

    private static void Write(Card c, string msg)
    {
        c.text.text = ClipboardInk.Write(msg, out string plain);
        // Written uphill (nobody writes like a robot), so the block of writing is kept small enough to stay on the paper when turned.
        float angle = ClipboardMotion.WritingAngle(plain.Length);
        float tilted = Mathf.Abs(Mathf.Sin(angle * Mathf.Deg2Rad));
        float wide = PaperW * (1f - tilted * 0.7f), high = PaperH - wide * tilted;
        c.text.style.left = PaperX + (PaperW - wide) * 0.5f; c.text.style.width = wide;
        c.text.style.top = PaperY + (PaperH - high) * 0.5f; c.text.style.height = high;
        c.text.style.rotate = new Rotate(angle);
        c.text.style.fontSize = FontFor(plain, wide, high);
        c.name.text = CompanyBrand.Owner();      // asked every time: a new career can change it
        c.name.style.fontSize = NameFont(c.name.text);
    }

    private static float Place(int index)
    {
        float wide = _root.layout.width;
        return ClipboardMotion.Place(index, _row.Count, BoardW, float.IsNaN(wide) ? 1920f : wide);
    }

    private static void PullUp(Card c) { c.phase = Phase.Leaving; c.leaving = 0f; _row.Remove(c); }

    private static void Remove(Card c)
    {
        c.board.RemoveFromHierarchy();
        c.nail.RemoveFromHierarchy();
        _cards.Remove(c);
        _row.Remove(c);
    }

    private static int NameFont(string name)
    {
        if (float.IsNaN(_ruler.layout.width)) return name.Length <= 4 ? 26 : 14;
        float w = _ruler.MeasureTextSize(name, 0f, VisualElement.MeasureMode.Undefined, 0f, VisualElement.MeasureMode.Undefined).x;
        return w <= 0f ? MaxNameFont : Mathf.Min(MaxNameFont, Mathf.FloorToInt(MaxFont * TapeW / w));
    }

    /// <summary>The biggest size at which the whole message fits on the paper.</summary>
    private static int FontFor(string msg, float wide, float high)
    {
        if (float.IsNaN(_ruler.layout.width)) return msg.Length < 60 ? 32 : msg.Length < 140 ? 25 : 18;   // first frame, nothing to measure with yet
        float word = 0f;
        foreach (var w in msg.Split(' ', '\n'))
            word = Mathf.Max(word, _ruler.MeasureTextSize(w, 0f, VisualElement.MeasureMode.Undefined, 0f, VisualElement.MeasureMode.Undefined).x);
        for (int size = MaxFont; size > MinFont; size--)
        {
            float k = size / (float)MaxFont, room = (wide - 4f) / k;
            if (word <= room && _ruler.MeasureTextSize(msg, room, VisualElement.MeasureMode.Exactly, 0f, VisualElement.MeasureMode.Undefined).y * k <= high) return size;
        }
        return MinFont;
    }

    /// <summary>Plucked. The board stays clickable until the button is let go (Update), or the same press would go on into the world.</summary>
    private static void OnClick(PointerDownEvent evt, Card c)
    {
        if (evt.button != 0 || c.phase == Phase.Falling) return;
        evt.StopPropagation();
        c.fromX = c.board.resolvedStyle.translate.x;
        c.fromY = c.board.resolvedStyle.translate.y;
        c.fromTilt = ClipboardMotion.Tilt(c.clock) + ClipboardMotion.Trail(c.speed);
        c.side = evt.localPosition.x < HoleX ? 1f : -1f;      // tips away from the side that was grabbed
        c.falling = 0f;
        c.phase = Phase.Falling;
        _row.Remove(c);                 // the others close up the gap
        HudFx.Sound("UIClick");

        float mid = _root.layout.width * 0.5f + c.x, top = c.board.resolvedStyle.top + c.fromY;
        for (int i = 0; i < Sheets; i++)
        {
            var sheet = new Sheet { side = i % 2 == 0 ? -c.side : c.side, seed = Random.value,
                x = mid + (i - 1) * PaperW * 0.3f, y = top + PaperY + PaperH * (0.3f + 0.15f * i), t = -0.06f * i };
            sheet.e = Box(_root, SheetW, SheetH);
            sheet.e.generateVisualContent += ctx => DrawSheet(ctx, sheet);
            sheet.e.style.display = DisplayStyle.None;
            _sheets.Add(sheet);
        }
    }

    private static void FlySheets(float dt)
    {
        for (int i = _sheets.Count - 1; i >= 0; i--)
        {
            var s = _sheets[i];
            if ((s.t += dt) < 0f) continue;
            ClipboardMotion.Flutter(s.t, s.side, s.seed, out var at, out _, out _, out _);
            var screen = s.e.parent.layout.size;
            float x = s.x + at.x, y = s.y + at.y;
            if (y - SheetH > screen.y || x + SheetW < 0f || x - SheetW > screen.x || s.t > 12f) { s.e.RemoveFromHierarchy(); _sheets.RemoveAt(i); continue; }
            s.e.style.display = DisplayStyle.Flex;
            s.e.style.left = x - SheetW * 0.5f; s.e.style.top = y - SheetH * 0.5f;
            s.e.MarkDirtyRepaint();
        }
    }

    /// <summary>A loose sheet: a piece of the clipboard picture's own lined paper, turned in space and rippling.</summary>
    private static void DrawSheet(MeshGenerationContext ctx, Sheet s)
    {
        if (_picture == null) return;
        ClipboardMotion.Flutter(s.t, s.side, s.seed, out _, out float roll, out float pitch, out float yaw);
        var turn = Quaternion.Euler(pitch, yaw, roll);
        float face = Mathf.Abs((turn * Vector3.forward).z);

        const int N = 8;
        var mesh = ctx.Allocate((N + 1) * (N + 1), N * N * 6, _picture);
        for (int j = 0; j <= N; j++)
            for (int i = 0; i <= N; i++)
            {
                float u = i / (float)N, v = j / (float)N, wave = v * 5f + u * 2f + s.t * 11f + s.seed * 6f;
                var p = turn * new Vector3((u - 0.5f) * SheetW, (v - 0.5f) * SheetH, Mathf.Sin(wave) * 9f);
                float k = EyeDistance / (EyeDistance + p.z);
                byte light = (byte)(255f * Mathf.Clamp01(0.66f + 0.3f * face + 0.1f * Mathf.Cos(wave)));
                var region = mesh.uvRegion;
                // the lined paper only, clear of the clip and the wood: x 90..470 and y 200..640 of the 560 x 760 sheet
                float tu = Mathf.Lerp(90f, 470f, u) / 560f, tv = Mathf.Lerp(200f, 640f, v) / 760f;
                mesh.SetNextVertex(new Vertex { position = new Vector3(SheetW * 0.5f + p.x * k, SheetH * 0.5f + p.y * k, Vertex.nearZ), tint = new Color32(light, light, light, 255),
                    uv = new Vector2(region.x + tu * region.width, region.y + (1f - tv) * region.height) });
            }
        for (int j = 0; j < N; j++)
            for (int i = 0; i < N; i++)
            {
                int p = j * (N + 1) + i, q = p + N + 1;
                foreach (int n in new[] { p, p + 1, q + 1, p, q + 1, q }) mesh.SetNextIndex((ushort)n);
            }
    }

    private void Update()
    {
        if (_root == null) return;
        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);    // saving freezes a frame: without this the drop would be over before it is seen
        if (_sheets.Count > 0) FlySheets(dt);
        for (int i = _cards.Count - 1; i >= 0; i--)
        {
            var c = _cards[i];
            if (c.phase == Phase.Falling)
            {
                if (Mouse.current == null || !Mouse.current.leftButton.isPressed) c.board.pickingMode = PickingMode.Ignore;
                c.falling += dt;
                float y = c.fromY + ClipboardMotion.Pluck(c.falling);
                c.board.style.translate = new Translate(c.fromX + ClipboardMotion.PluckSlide(c.falling, c.side), y);
                c.board.style.rotate = new Rotate(c.fromTilt + ClipboardMotion.PluckTilt(c.falling, c.side));
                if (c.board.resolvedStyle.top + y >= _root.layout.height + 100f) Remove(c);
                continue;
            }
            c.clock += dt;
            if (c.phase == Phase.Hanging && (c.timer -= dt) <= 0f) PullUp(c);
            else if (c.phase == Phase.Leaving && (c.leaving += dt) >= ClipboardMotion.LeaveTime) Remove(c);
        }
        for (int i = 0; i < _row.Count; i++)
            _row[i].x = Mathf.SmoothDamp(_row[i].x, Place(i), ref _row[i].speed, ClipboardMotion.SlideSmooth, Mathf.Infinity, dt);
        foreach (var c in _cards)
            if (c.phase != Phase.Falling) Pose(c);
    }

    private static void Pose(Card c)
    {
        float bar = _topBar != null && _topBar.panel != null ? _topBar.worldBound.yMax : 0f;
        float nailY = (float.IsNaN(bar) ? 0f : Mathf.Max(0f, bar)) + NailGap;
        float mid = _root.layout.width * 0.5f;
        if (float.IsNaN(mid)) return;
        c.board.pickingMode = PickingMode.Position;      // asked every time: RaycastController.Start switches it off
        c.nail.style.left = mid - NailSize * 0.5f;
        c.nail.style.top = nailY - NailSize * 0.5f;
        c.nail.style.translate = new Translate(c.x, 0f);
        c.board.style.left = mid - HoleX;
        c.board.style.top = nailY + 2f - HoleY;      // the hole rests on the nail, so the nail sits high in it

        float above = nailY + BoardH;               // from here all of it is off the screen
        c.board.style.translate = new Translate(c.x, ClipboardMotion.Drop(c.clock, above) + (c.phase == Phase.Leaving ? ClipboardMotion.Leave(c.leaving, above) : 0f));
        c.board.style.rotate = new Rotate(ClipboardMotion.Tilt(c.clock) + ClipboardMotion.Trail(c.speed));

        float turn = ClipboardMotion.Turn(c.clock);
        if (turn == c.turn) return;
        c.turn = turn;
        c.text.style.scale = c.name.style.scale = new Scale(new Vector3(Mathf.Cos(turn * Mathf.Deg2Rad), 1f, 1f));     // the writing turns along
        c.board.MarkDirtyRepaint();
    }

    /// <summary>Kept for the windows that raise themselves and then ask the toast back on top. Nothing to do any more: its
    /// document is above all of theirs.</summary>
    public static void KeepOnTop() { }
}
