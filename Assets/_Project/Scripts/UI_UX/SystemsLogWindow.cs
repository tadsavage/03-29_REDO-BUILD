using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using UnityEngine.UIElements.Experimental;

/// <summary>
/// Scrolling "Systems Log" — a persistent, dockable readout of everything that would otherwise have
/// only flashed by in a toast. Newest entry at the TOP; older entries scroll down as new ones arrive.
/// No minimize/maximize buttons, just a close X. Built directly on <see cref="DraggableWindow"/> and
/// modeled on <see cref="DevHudWindow"/>'s drag-to-dock/drag-to-undock mechanics — Tad's explicit ask
/// ("use that as a framework because its perfect") — so it can be dragged out of the bottom bar into a
/// floating window and dragged back in exactly the same way.
///
/// Self-bootstrapping (like the other always-on hidden services in this project — DockNumberingService,
/// LaneNamingService, etc.) rather than requiring a manual scene GameObject: it spawns its own hidden
/// DontDestroyOnLoad object at scene load and borrows PanelSettings from <see cref="DevHudWindow"/>'s
/// UIDocument once that's up (same "grab an existing document's settings" trick <see cref="UIToast"/>
/// uses for its own top layer).
///
/// Toggle key: F7 (F8 is already the Dev HUD).
///
/// <para><b>Click-through by design.</b> Everything except the title bar (drag handle) and close button
/// is <see cref="PickingMode.Ignore"/> — the panel background, the scroll content, every log line. That
/// is what lets FreeLookCamera's right-drag/middle-drag orbit still work with the pointer resting over
/// the log body while it's floating in the middle of the viewport; only UIInputGuard's blanket "any
/// pickable UI Toolkit element under the cursor" check would otherwise block it (see FreeLookCamera.
/// IsPointerOverUI). Because the scroll content is Ignore, it can no longer receive UI Toolkit's own
/// WheelEvent either, so scrolling is driven manually in <see cref="Update"/> by polling raw
/// Mouse.current.scroll and testing the cursor against the panel's own worldBound — the same
/// "mouse-over-a-rect" test FreeLookCamera itself uses, not UI Toolkit's picking system.</para>
/// </summary>
public class SystemsLogWindow : MonoBehaviour
{
    private const int MaxEntries = 200;
    // Docked card fills the whole CENTER zone of the bottom tray (was 480x100; Tad, 2026-11-08: "take it from the
    // size of the red box up to the size of the green box"). Tray is 122 tall and the card keeps 4px margins top/bottom.
    // 544 = 640 less 15% (Tad, 2026-11-08: "make the message log 15% narrower while docked").
    public const float DockedCardWidth = 544f;
    public const float DockedCardMinWidth = 320f;
    private static float _dockedWidth = DockedCardWidth;
    private const float DockedCardHeight = 112f;
    // Docked body leaves room on the right for the A-/A+ buttons pinned to the card's top-right corner.
    private const float DockedBodyPaddingRight = 62f;
    // Fixed home for the log: always opens here at this size (UI reference space, 1920x1080), per Tad.
    private const float FloatingWidth = 420f;
    // A widget-sized window beside the side dock's widgets (was a 720 high column on the left edge, where the dock is now). Left / bottom edges resize it.
    private const float FloatingHeight = 380f;
    private const float FloatingLeft = 480f;
    private const float FloatingTop = 300f;
    private const float CardPadding = 12f;
    // 35% smaller than the title's 22/18 — the timestamp+message text was reading too heavy against
    // the "LOG" header at full size.
    private const float FloatingEntryFontSize = 17.55f; // same as docked; A- / A+ scale both
    private const float DockedEntryFontSize = 17.55f; // was 11.7 -- bumped 50% per Tad's explicit call
    private const float WheelScrollSpeed = 28f;

    // Matches DevHudWindow's own palette — Cell label color for message text, title color for the
    // header — so the two windows read as one family. Timestamps are yellow, same yellow FPS uses for
    // its "getting rough" mid-range reading, since they're effectively the toast's own timestamp.
    // Timestamp color never varies by category — only the message text does (see LogSystem/LogGuard).
    private static readonly Color MessageColor   = new Color(0.72f, 0.80f, 0.92f, 1f);
    private static readonly Color TitleColor     = new Color(0.6f, 0.7f, 0.85f, 1f);
    private static readonly Color TimestampColor = new Color(0.95f, 0.85f, 0.35f, 1f);
    private static readonly Color SystemColor    = new Color(0.55f, 0.90f, 0.55f, 1f); // light green
    private static readonly Color GuardColor     = new Color(0.35f, 0.60f, 0.95f, 1f); // dark blue
    private static readonly Color WarningColor   = new Color(0.75f, 0.05f, 0.05f, 1f); // blood red
    private static readonly Color RevenueColor   = new Color(0.15f, 1f, 0.25f, 1f);   // bright green
    private const float RevenueFontMultiplier = 1.35f;
    private static readonly Color HalColor = new Color(0.72f, 0.40f, 1f, 1f);          // HAL purple
    private const float HalFontMultiplier = 1f;   // same size as the other lines (Tad); still blue, bold, Orbitron
    private static Font _halFont;
    public static Font HalFont => _halFont != null ? _halFont : (_halFont = Resources.Load<Font>("Resource_Fonts/HalOrbitron"));
    private static readonly Color CelebrationColor = new Color(0.95f, 0.76f, 0.20f, 1f); // gold

    private static SystemsLogWindow _instance;
    private static readonly List<(string time, string message, Color color)> _pending = new List<(string, string, Color)>();

    private UIDocument _doc;
    private VisualElement _docRoot;
    private VisualElement _panel;
    private VisualElement _titleBar;
    private Label _titleLabel;
    private Label _titleSubLabel;
    private VisualElement _headerDivider;
    private Button _closeButton;
    private Button _clearButton;
    private Button _fontDownButton;
    private Button _fontUpButton;
    // Reader-adjustable multiplier over the base entry size (header A-/A+ buttons). Header text is untouched.
    private float _fontScale = 1f;
    private const float FontScaleStep = 0.1f, FontScaleMin = 0.6f, FontScaleMax = 2.0f;
    private const float BodyAlpha = 0.1f; // log body is nearly see-through (Tad, 2026-10-17); the header stays opaque
    private ScrollView _scroll;
    private DockableHudCard _card;
    private ResizableWindow _resizeWindow;
    private bool _docked, _inSide;
    private GameCore.Hud.HudCardHeader _floatHeader;
    private VisualElement _sideTools;   // the log's buttons while it sits in the side dock's frame
    private int _unread;
    private bool _built;

    // Small persistent tab shown ONLY while the panel itself is hidden (X button, or F7). Without
    // this, closing the panel left no trace anywhere on screen — F7 still worked but nothing told a
    // player it existed, so "closed" silently meant "gone for the rest of the session" as far as
    // discoverability goes. Lives directly on _docRoot (not inside _panel or the bar), so it survives
    // regardless of docked/floating state and regardless of the panel's own visibility.
    private VisualElement _reopenTab;

    private const string DockedTitle = "LOG";
    private const string FloatingSubtitle = "Drag to move, adj. size on left and bottom by dragging";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (_instance != null) return;
        var go = new GameObject("[SystemsLogWindow]");
        DontDestroyOnLoad(go);
        go.AddComponent<SystemsLogWindow>();
    }

    private void Awake()
    {
        if (_instance != null && _instance != this) { Destroy(gameObject); return; }
        _instance = this;
    }

    private void OnDestroy()
    {
        BuildMenuUI.OnActiveBarChanged -= FollowActiveBar;
        if (_instance == this) _instance = null;
    }

    /// <summary>Appends one line to the log, newest-first. Safe to call before the UI exists — buffers
    /// into <see cref="_pending"/> and flushes on first build. This is the hook <see cref="UIToast"/>
    /// calls so every toast also lands here. Hours:minutes only — seconds aren't useful here and just
    /// add noise.</summary>
    public static void Log(string message) => Log(message, MessageColor);

    /// <summary>System text — welcome/status messages (e.g. the Message of the Day). Light green.</summary>
    public static void LogSystem(string message) => Log(message, SystemColor);

    /// <summary>Money coming in (a shipped order paid out). Big, bold, bright green.</summary>
    public static void LogRevenue(string message) => Log(message, RevenueColor);

    /// <summary>A decision made by the HAL 9000 playtest bot. Bright blue, bold, a touch larger, in the Orbitron face.</summary>
    public static void LogHal(string message) => Log(message, HalColor);

    /// <summary>Guard shack announcements — inbound PO/door assignments, side lot, driver departures.
    /// Dark blue.</summary>
    public static void LogGuard(string message) => Log(message, GuardColor);

    /// <summary>Scheduler shortage warnings — order-readiness checks that found a real problem. Blood red.</summary>
    public static void LogWarning(string message) => Log(message, WarningColor);

    /// <summary>A genuine event worth making a fuss over — new Bulk/Recurring customer offers land
    /// here (see OrderArrivalService). Logs the message in gold, plays the fanfare stinger, and (only
    /// once the window itself is actually built and on screen — confetti needs a real panel rect to
    /// fall from) bursts a shower of confetti from just above the log panel down past the bottom of
    /// the screen. Silently skips the fanfare/confetti if the window isn't built yet; the message
    /// itself still buffers into _pending like any other Log call, so nothing is lost, just undecorated.</summary>
    public static void Celebrate(string message, string soundName = "Fanfare")
    {
        Log(message, CelebrationColor);
        AudioManager.Play(soundName);

        if (_instance != null && _instance._built && _instance._docRoot != null && _instance._panel != null)
            ConfettiFx.Play(_instance._docRoot, _instance._panel);
    }

    /// <summary>Core entry point — every other Log* overload funnels through this one with its own
    /// message color. Timestamp color never changes; only the message text does.</summary>
    public static void Log(string message, Color color)
    {
        if (string.IsNullOrEmpty(message)) return;
        string time = System.DateTime.Now.ToString("HH:mm");

        if (_instance != null && _instance._built)
        {
            _instance.AddEntry(time, message, color);
        }
        else
        {
            _pending.Add((time, message, color));
            if (_pending.Count > MaxEntries) _pending.RemoveAt(0);
        }
    }

    private void Update()
    {
        if (!_built) { TryBuild(); return; }

        if (Keyboard.current != null && Keyboard.current[Key.F7].wasPressedThisFrame)
            ToggleVisibility();

        if (_unread > 0 && _card.OnScreen) _unread = 0;
        PollManualWheelScroll();

        // Self-heal against RaycastController.Start()'s one-time sweep (force-sets pickingMode=Ignore
        // on every UIDocument root's direct children). This window currently escapes it purely because
        // it bootstraps after that Start() already ran — confirmed on DevHudWindow that when a window
        // builds its tab BEFORE that sweep, the explicit pickingMode=Position set at construction gets
        // silently clobbered back to Ignore regardless. Reasserting here removes the dependency on that
        // timing coincidence ever holding, at the cost of one enum comparison per frame.
        if (_reopenTab != null && _reopenTab.pickingMode != PickingMode.Position)
            _reopenTab.pickingMode = PickingMode.Position;
    }

    // ── Build / bootstrap ────────────────────────────────────────────

    private void TryBuild()
    {
        // Borrow PanelSettings from the Dev HUD's own document — it's guaranteed present in every
        // session and already wired to the right panel, so there's nothing to configure by hand.
        var source = FindAnyObjectByType<DevHudWindow>();
        var sourceDoc = source != null ? source.GetComponent<UIDocument>() : null;
        if (sourceDoc == null || sourceDoc.panelSettings == null) return;

        _doc = gameObject.AddComponent<UIDocument>();
        _doc.panelSettings = sourceDoc.panelSettings;
        _doc.sortingOrder = 100;

        _docRoot = _doc.rootVisualElement;
        if (_docRoot == null) return;
        _docRoot.pickingMode = PickingMode.Ignore;
        _showAll = PlayerPrefs.GetInt(ShowAllKey, 0) == 1;

        BuildMenuUI.OnActiveBarChanged -= FollowActiveBar;
        BuildMenuUI.OnActiveBarChanged += FollowActiveBar;

        // Starts DOCKED in the bottom widget tray (2026-11-08, Tad: "move the message log there"); drag it
        // up off the tray to float it. Falls back to floating at its home rect if the HUD isn't up.
        _docked = false;
        BuildUI(_docRoot);
        bool placed = _card.Restore();   // CENTER zone of the tray by default
        if (!placed)
            _docRoot.schedule.Execute(() => { if (!placed) placed = _card.Restore(); })
                    .Every(250).Until(() => placed);

        _built = true;

        // Flush anything logged before the UI existed, oldest first — AddEntry inserts at index 0 each
        // time, so iterating oldest→newest leaves the newest entry on top, same as if it had always
        // been live.
        foreach (var entry in _pending) AddEntry(entry.time, entry.message, entry.color);
        _pending.Clear();
    }

    /// <summary>Re-parents into whichever bar just became active — mirrors DevHudWindow.FollowActiveBar.
    /// No-op while the window has been dragged out into a floating state on purpose.</summary>
    private void FollowActiveBar(VisualElement bar)
    {
        _card?.EnsureInTray();
    }

    private void BuildUI(VisualElement root)
    {
        _panel = new VisualElement();
        _panel.style.right = 16;
        _panel.style.top = 90;
        // The only things this panel should ever intercept are the title bar (drag handle) and the
        // close button — everything else (background, scroll content, log lines) is Ignore so camera
        // orbit/pan can reach right through it. See the class doc comment.
        _panel.pickingMode = PickingMode.Ignore;

        // ── Title bar (no min/max — just the close X) ───────────────
        var titleBar = new VisualElement();
        titleBar.style.flexDirection = FlexDirection.Row;
        titleBar.style.justifyContent = Justify.Center;
        titleBar.style.alignItems = Align.Center;
        titleBar.style.paddingLeft = 10;
        titleBar.style.paddingRight = 6;
        titleBar.style.paddingTop = 5;
        titleBar.style.paddingBottom = 5;

        // "LOG" + the italic drag/resize hint are two separate labels wrapped in a row so each can have
        // its own size/weight/style — a single Label can't mix a bold headline with a half-size italic
        // tail. flexWrap lets the hint spill onto its own line without the row growing past the panel.
        // Centered on the title bar as a whole: the close button is pulled OUT of the flex flow
        // (Position.Absolute, pinned to the top-right corner) specifically so it doesn't skew this
        // row's centering the way it would if both shared the row via SpaceBetween.
        var titleTextRow = new VisualElement();
        titleTextRow.style.flexDirection = FlexDirection.Row;
        titleTextRow.style.flexWrap = Wrap.Wrap;
        titleTextRow.style.justifyContent = Justify.Center;
        titleTextRow.style.alignItems = Align.FlexEnd;
        titleTextRow.style.flexShrink = 1;
        // CLEAR and X are Position.Absolute (see below), so they contribute nothing to this row's own
        // flex sizing — without a reserved margin here, centering this row across the FULL bar width
        // let its content grow right underneath both buttons once the panel got narrow enough (CLEAR
        // overlapping "LOG", the drag hint overlapping the X). These margins carve out a safe zone
        // sized to each button's max width across both docked/floating layouts (clear is a constant
        // 46px in both; close is 30px floating / 24px docked, so 40 covers either) plus a small gap,
        // so the wrapping subtitle text (already WhiteSpace.Normal) wraps within that zone instead of
        // spilling under a button.
        titleTextRow.style.marginLeft = 158; // CLEAR + A- + A+ + FEED/ALL
        titleTextRow.style.marginRight = 40;

        var title = new Label(DockedTitle);
        title.style.color = TitleColor;
        title.style.fontSize = 22;
        ReadableFont.Apply(title, true);
        title.style.whiteSpace = WhiteSpace.NoWrap;
        title.style.marginRight = 6;

        // Floating-only hint — hidden while docked (see ApplyDockedLayout). Half the size of "LOG" and
        // italic, per Tad's ask.
        var titleSub = new Label(FloatingSubtitle);
        titleSub.style.color = TitleColor;
        titleSub.style.fontSize = 11;
        titleSub.style.unityFontStyleAndWeight = FontStyle.Italic;
        titleSub.style.whiteSpace = WhiteSpace.Normal;
        titleSub.style.flexShrink = 1;
        titleSub.style.display = DisplayStyle.None;

        titleTextRow.Add(title);
        titleTextRow.Add(titleSub);

        // Absolute, not a flex sibling of titleTextRow — pinned to the corner so it can't pull the
        // title/subtitle off-center the way sharing the row via SpaceBetween used to.
        var close = new Button(Hide) { text = "X" };
        close.style.position = Position.Absolute;
        close.style.right = 6;
        close.style.top = 5;
        close.style.fontSize = 16;
        close.style.width = 30;
        close.style.height = 30;
        close.style.paddingLeft = 0;
        close.style.paddingRight = 0;
        close.style.paddingTop = 0;
        close.style.paddingBottom = 0;
        close.style.marginLeft = 0;
        close.style.marginRight = 0;
        close.style.marginTop = 0;
        close.style.marginBottom = 0;
        close.style.backgroundColor = new Color(0.60f, 0.18f, 0.18f, 1f);
        close.style.color = Color.white;
        SetRadius(close, 3f);

        // Pinned to the top-left corner, mirroring the close button's pin to the top-right — same
        // reasoning: pulled out of the flex flow (Position.Absolute) so it can't skew titleTextRow's
        // centering. Orange/white matches the house palette used elsewhere for small utility buttons
        // (e.g. the Remove button on ShiftManagerPanel, #B5743A).
        var clear = new Button(ClearLog) { text = "CLEAR" };
        clear.style.position = Position.Absolute;
        clear.style.left = 6;
        clear.style.top = 5;
        clear.style.fontSize = 10;
        clear.style.width = 46; // fixed, constant across docked/floating — see titleTextRow's margin comment
        clear.style.height = 30;
        clear.style.paddingLeft = 6;
        clear.style.paddingRight = 6;
        clear.style.paddingTop = 0;
        clear.style.paddingBottom = 0;
        clear.style.marginLeft = 0;
        clear.style.marginRight = 0;
        clear.style.marginTop = 0;
        clear.style.marginBottom = 0;
        clear.style.backgroundColor = new Color(0.71f, 0.45f, 0.23f, 1f); // #B5743A
        clear.style.color = Color.white;
        ReadableFont.Apply(clear, true);
        SetRadius(clear, 3f);
        SetBorder(clear, Color.white, 1f);

        // Font-size A- / A+ buttons, tucked right of CLEAR. Same pinned-absolute approach as CLEAR so they
        // never skew the centred title. They resize only the log LINES, never the header.
        Button MakeFontButton(string text, float left, System.Action onClick)
        {
            var b = new Button(onClick) { text = text };
            b.style.position = Position.Absolute;
            b.style.left = left;
            b.style.top = 5;
            b.style.width = 24;
            b.style.height = 30;
            b.style.fontSize = 12;
            b.style.paddingLeft = 0; b.style.paddingRight = 0; b.style.paddingTop = 0; b.style.paddingBottom = 0;
            b.style.marginLeft = 0; b.style.marginRight = 0; b.style.marginTop = 0; b.style.marginBottom = 0;
            b.style.backgroundColor = new Color(0.20f, 0.30f, 0.46f, 1f);
            b.style.color = Color.white;
            ReadableFont.Apply(b, true);
            SetRadius(b, 3f);
            SetBorder(b, Color.white, 1f);
            return b;
        }
        var fontDown = MakeFontButton("A-", 56f, () => NudgeFontScale(-FontScaleStep));
        var fontUp = MakeFontButton("A+", 84f, () => NudgeFontScale(+FontScaleStep));

        // Floor feed (HUD phase 2, 2026-12-21): FEED shows only money, trucks / doors / orders and problems; ALL shows everything.
        _feedButton = MakeFontButton(_showAll ? "ALL" : "FEED", 112f, ToggleFeedFilter);
        _feedButton.style.width = 42; _feedButton.style.fontSize = 10;
        _feedButton.tooltip = "FEED: money, trucks, orders and problems only. ALL: every message.";
        titleBar.Add(clear);
        titleBar.Add(fontDown);
        titleBar.Add(fontUp);
        titleBar.Add(_feedButton);
        titleBar.Add(titleTextRow);
        titleBar.Add(close);

        // Thin separator between the header and the message body — same treatment as the Dev HUD's own
        // header divider (1px, faint white so it reads as light gray against the dark panel).
        var headerDivider = new VisualElement();
        headerDivider.style.height = 1;
        headerDivider.style.backgroundColor = new Color(1f, 1f, 1f, 0.14f);
        headerDivider.pickingMode = PickingMode.Ignore;

        // ── Body: a hidden-scrollbar ScrollView, newest entry inserted at index 0 ───
        var scroll = new ScrollView(ScrollViewMode.Vertical);
        scroll.verticalScrollerVisibility = ScrollerVisibility.Hidden;
        scroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
        scroll.style.flexGrow = 1;
        scroll.contentContainer.style.paddingLeft = CardPadding;
        scroll.contentContainer.style.paddingRight = CardPadding;
        scroll.contentContainer.style.paddingTop = 6;
        scroll.contentContainer.style.paddingBottom = 6;
        // Ignore, not the default — see the class doc comment. Wheel scrolling is driven manually via
        // PollManualWheelScroll instead of UI Toolkit's own WheelEvent, specifically so this doesn't
        // have to stay pickable for scrolling to work.
        scroll.pickingMode = PickingMode.Ignore;
        scroll.contentContainer.pickingMode = PickingMode.Ignore;
        scroll.contentViewport.pickingMode = PickingMode.Ignore;

        _panel.Add(titleBar);
        _panel.Add(headerDivider);
        _panel.Add(scroll);
        root.Add(_panel);

        _titleBar = titleBar;
        _titleLabel = title;
        _titleSubLabel = titleSub;
        _headerDivider = headerDivider;
        _closeButton = close;
        _clearButton = clear;
        _fontDownButton = fontDown;
        _fontUpButton = fontUp;
        _scroll = scroll;

        // Left + Bottom only — Top/Right are already spoken for (title bar drag, close button, and the
        // panel's own fixed right/width when docked). Only meaningful while floating; disabled while
        // docked (see ApplyDockedLayout) since the docked card's size is owned by the bar's layout.
        _resizeWindow = new ResizableWindow(_panel, minW: 420f, minH: 150f, grip: 10f, titleInset: 34f,
            edges: ResizableWindow.Edges.Left | ResizableWindow.Edges.Bottom);

        // Docked: no title bar, and a press ANYWHERE on the card drags it (Tad, 2026-11-08). Floating: the
        // body stays click-through for camera orbit (see the class doc), so only the title bar drags it.
        _sideTools = new VisualElement { pickingMode = PickingMode.Ignore };
        _sideTools.style.flexDirection = FlexDirection.Row; _sideTools.style.flexShrink = 0;
        var info = new GameCore.Hud.HudSideInfo
        {
            Title = "Message log", Icon = () => new GameCore.Hud.HudIcon(GameCore.Hud.HudIcon.Kind.Bubble), Order = 4, DefaultSide = true, Tip = "money, trucks and problems as they happen",
            MinHeight = 104f, PrefHeight = () => 176f, Tools = _sideTools,
            Status = () => new GameCore.Hud.HudTabStatus { Pill = _unread > 0 ? (_unread > 99 ? "99+" : _unread.ToString()) : "", Tint = new Color(0.20f, 0.48f, 0.80f) },
        };
        _floatHeader = new GameCore.Hud.HudCardHeader(info, () => _card);
        _panel.Insert(0, _floatHeader);
        _card = new DockableHudCard(_panel, _panel, () => _docRoot, "HudCard_Log",
            DockableHudCard.ZoneCenter, defaultDocked: true, defaultFloatPos: new Vector2(FloatingLeft, FloatingTop),
            applyLayout: null, pickableWhenFloating: false, close, clear, fontDown, fontUp, _feedButton, _floatHeader.Buttons[0]) { Side = info };
        _card.ApplyPlace = place =>
        {
            _docked = place != HudPlace.Floating;
            _inSide = place == HudPlace.Side;
            if (_inSide) ApplySideLayout(); else if (_docked) ApplyDockedLayout(); else ApplyFloatingLayout();
        };
        _card.Dragger.IgnorePress = target => !_docked && !IsInside(target, _floatHeader);
        ApplyFloatingLayout();
        SnapToHome();

        BuildReopenTab();
        SyncReopenTabVisibility();
    }

    /// <summary>Small always-present tab, separate from _panel entirely, so closing the log (X or F7)
    /// still leaves something on screen to bring it back with — clicking this just calls the same
    /// ToggleVisibility() F7 does. Lives on _docRoot directly rather than inside the bar, so it works
    /// the same whether the panel is currently docked or floating.</summary>
    private void BuildReopenTab()
    {
        if (_reopenTab != null || _docRoot == null) return;

        _reopenTab = new Button(ToggleVisibility) { text = "▲ LOG" };
        // Explicit, not just the Button default — see the matching comment in DevHudWindow.
        // BuildReopenTab: RaycastController.Start() does a one-time sweep that force-sets
        // pickingMode=Ignore on every UIDocument root and its direct children, and this tab currently
        // only escapes it because this window bootstraps after that sweep already ran. Asserting it
        // here removes the dependency on that timing coincidence.
        _reopenTab.pickingMode = PickingMode.Position;
        _reopenTab.style.position = Position.Absolute;
        _reopenTab.style.right = 16;
        _reopenTab.style.bottom = 130; // just above BuildMenuUI's 122px bottom bar
        _reopenTab.style.paddingLeft = 10;
        _reopenTab.style.paddingRight = 10;
        _reopenTab.style.paddingTop = 4;
        _reopenTab.style.paddingBottom = 4;
        _reopenTab.style.fontSize = 12;
        _reopenTab.style.unityFontStyleAndWeight = FontStyle.Bold;
        _reopenTab.style.color = Color.white;
        _reopenTab.style.backgroundColor = new Color(0.078f, 0.110f, 0.173f, 0.92f);
        SetBorder(_reopenTab, new Color(0.35f, 0.55f, 0.85f, 0.9f), 1f);
        SetRadius(_reopenTab, 4f);
        _reopenTab.RegisterCallback<PointerEnterEvent>(_ =>
            _reopenTab.style.backgroundColor = new Color(0.12f, 0.18f, 0.28f, 0.95f));
        _reopenTab.RegisterCallback<PointerLeaveEvent>(_ =>
            _reopenTab.style.backgroundColor = new Color(0.078f, 0.110f, 0.173f, 0.92f));

        _docRoot.Add(_reopenTab);
    }

    /// <summary>Shown exactly when the panel itself is hidden — never both at once. Reads the inline
    /// style we just set (not resolvedStyle) so this is correct the instant it's called, without
    /// waiting on a layout pass.</summary>
    private void SyncReopenTabVisibility()
    {
        if (_reopenTab == null || _panel == null) return;
        bool panelHidden = _panel.style.display == DisplayStyle.None;
        _reopenTab.style.display = panelHidden ? DisplayStyle.Flex : DisplayStyle.None;
    }

    // ── Layouts ───────────────────────────────────────────────────────

    /// <summary>Inside the side dock's frame: the frame has the title, so only the lines are drawn here and the buttons move up into it.</summary>
    private void ApplySideLayout()
    {
        ApplyDockedLayout();
        _panel.style.display = DisplayStyle.Flex;
        _panel.style.backgroundColor = Color.clear;
        SetBorder(_panel, Color.clear, 0f);
        ToolButtons(_sideTools, _fontDownButton, _fontUpButton, _feedButton);
        _scroll.contentContainer.style.paddingRight = CardPadding;
        SyncReopenTabVisibility();
    }

    /// <summary>Lines the log's buttons up in a header, in the side dock's style.</summary>
    private static void ToolButtons(VisualElement parent, params Button[] buttons)
    {
        foreach (var b in buttons)
        {
            parent.Add(b);
            b.style.position = Position.Relative;
            b.style.left = b.style.right = b.style.top = StyleKeyword.Auto;
            b.style.width = b.text.Length > 2 ? 48 : 28; b.style.height = 24; b.style.marginLeft = 4; b.style.fontSize = 12;
            SetRadius(b, 7f); SetBorder(b, Color.clear, 0f);
        }
    }

    private void ApplyFloatingLayout()
    {
        if (_panel == null) return;

        _panel.style.position = Position.Absolute;
        _panel.style.bottom = StyleKeyword.Auto;
        _panel.style.width = FloatingWidth;
        _panel.style.height = FloatingHeight;
        _panel.style.flexShrink = StyleKeyword.Null;
        _panel.style.flexDirection = FlexDirection.Column;
        _panel.style.marginLeft = 0;
        _panel.style.marginRight = 0;
        _panel.style.marginTop = 0;
        _panel.style.marginBottom = 0;
        _panel.style.overflow = Overflow.Hidden;
        _panel.style.backgroundColor = new Color(15f / 255f, 26f / 255f, 42f / 255f, 0.93f);   // the side dock's look
        SetRadius(_panel, 14f);
        SetBorder(_panel, new Color(74f / 255f, 155f / 255f, 224f / 255f), 2f);

        if (_titleBar != null)
        {
            _titleBar.style.backgroundColor = new Color(0.12f, 0.16f, 0.24f, 1f);
            _titleBar.style.borderTopLeftRadius = 6;
            _titleBar.style.borderTopRightRadius = 6;
            _titleBar.style.flexShrink = 0;
        }
        if (_titleBar != null) _titleBar.style.display = DisplayStyle.None;   // the shared card header took over (2026-12-22)
        if (_headerDivider != null) _headerDivider.style.display = DisplayStyle.None;
        _floatHeader.Shown = true;
        if (_titleLabel != null) _titleLabel.style.fontSize = 22;
        if (_titleSubLabel != null) _titleSubLabel.style.display = DisplayStyle.Flex;
        if (_closeButton != null)
        {
            _closeButton.style.width = 30;
            _closeButton.style.height = 30;
            _closeButton.style.fontSize = 16;
        }
        if (_clearButton != null)
        {
            _clearButton.style.height = 30;
            _clearButton.style.fontSize = 10;
        }
        ToolButtons(_floatHeader.Tools, _clearButton, _fontDownButton, _fontUpButton, _feedButton);
        if (_scroll != null) _scroll.contentContainer.style.paddingRight = CardPadding;

        _resizeWindow?.SetInteractable(true);

        RestyleEntries(fontSize: FloatingEntryFontSize);
    }

    /// <summary>Docked look — same fixed compact card size the Dev HUD uses, so it sits comfortably in
    /// the bar's 120px row instead of forcing it taller. Still fully scrollable inside that smaller
    /// area; the useful full-size reading view is the floating state.</summary>
    private void ApplyDockedLayout()
    {
        if (_panel == null) return;

        if (_floatHeader != null) _floatHeader.Shown = false;
        _panel.style.position = Position.Relative;
        _panel.style.left = StyleKeyword.Auto;
        _panel.style.top = StyleKeyword.Auto;
        _panel.style.right = StyleKeyword.Auto;
        _panel.style.width = _dockedWidth;
        _panel.style.height = DockedCardHeight;
        _panel.style.flexShrink = 0;
        _panel.style.flexDirection = FlexDirection.Column;
        _panel.style.marginLeft = 8;
        _panel.style.marginRight = 8;
        _panel.style.marginTop = 4;
        _panel.style.marginBottom = 4;
        _panel.style.backgroundColor = new Color(34f / 255f, 44f / 255f, 56f / 255f, BodyAlpha);
        SetBorder(_panel, new Color(1f, 1f, 1f, 0.14f), 1f);
        SetRadius(_panel, 8f);

        if (_titleBar != null)
        {
            _titleBar.style.backgroundColor = new Color(0.12f, 0.16f, 0.24f, 1f);
            _titleBar.style.borderTopLeftRadius = 8;
            _titleBar.style.borderTopRightRadius = 8;
            _titleBar.style.paddingLeft = 8;
            _titleBar.style.paddingRight = 4;
            _titleBar.style.flexShrink = 0;
        }
        // No title bar while docked (Tad, 2026-11-08): the whole card is the drag handle; F7 hides it.
        if (_titleBar != null) _titleBar.style.display = DisplayStyle.None;
        if (_headerDivider != null) _headerDivider.style.display = DisplayStyle.None;
        if (_titleLabel != null) _titleLabel.style.fontSize = 18;
        if (_titleSubLabel != null) _titleSubLabel.style.display = DisplayStyle.None;
        if (_closeButton != null)
        {
            _closeButton.style.width = 24;
            _closeButton.style.height = 24;
            _closeButton.style.fontSize = 13;
        }
        if (_clearButton != null)
        {
            _clearButton.style.height = 22;
            _clearButton.style.fontSize = 8;
        }
        PlaceFontButtons(docked: true);
        if (_scroll != null) _scroll.contentContainer.style.paddingRight = DockedBodyPaddingRight;

        // Resizing only makes sense while floating — the docked card's size is owned by ApplyDockedLayout
        // itself (fixed, reasserted on every dock), so dragging an edge here would fight that or tear the
        // panel out of the bar's flex flow via ResizableWindow's own Position.Absolute pin.
        _resizeWindow?.SetInteractable(false);

        RestyleEntries(fontSize: DockedEntryFontSize);
    }

    /// <summary>The tray narrows the docked card when the screen is too narrow for everything (BuildMenuUI.FitTray).</summary>
    public static bool IsPanel(VisualElement el) => _instance != null && el == _instance._panel;

    public static void SetDockedWidth(float width)
    {
        width = Mathf.Clamp(width, DockedCardMinWidth, DockedCardWidth);
        if (Mathf.Abs(width - _dockedWidth) < 0.5f) return;
        _dockedWidth = width;
        if (_instance != null && _instance._docked && !_instance._inSide && _instance._panel != null) _instance._panel.style.width = width;
    }

    /// <summary>The A-/A+ buttons live in the title bar while floating, but the docked card has no title bar
    /// (it is display:none), so while docked they are re-parented onto the card itself and pinned to its
    /// top-right corner. Still descendants of the panel, so DockableHudCard's drag exclusion keeps working.</summary>
    private void PlaceFontButtons(bool docked)
    {
        if (_fontDownButton == null || _fontUpButton == null || _panel == null || _titleBar == null) return;
        foreach (var b in new[] { _fontDownButton, _fontUpButton, _feedButton })   // back from the side dock's header
        { b.style.position = Position.Absolute; b.style.marginLeft = 0; b.style.width = 24; SetRadius(b, 3f); SetBorder(b, Color.white, 1f); }

        var parent = docked ? _panel : _titleBar;
        if (_fontDownButton.parent != parent) parent.Add(_fontDownButton);
        if (_fontUpButton.parent != parent) parent.Add(_fontUpButton);
        if (_feedButton != null && _feedButton.parent != parent) parent.Add(_feedButton);
        if (_feedButton != null)
        {
            _feedButton.style.left = docked ? StyleKeyword.Auto : 112f;
            _feedButton.style.right = docked ? 4f : StyleKeyword.Auto;   // docked: under A- / A+, inside the strip the text keeps clear
            _feedButton.style.top = docked ? 32f : 5f;
            _feedButton.style.width = docked ? 50f : 42f;
            _feedButton.style.height = docked ? 24f : 30f;
        }

        if (docked)
        {
            _fontDownButton.style.left = StyleKeyword.Auto;
            _fontUpButton.style.left = StyleKeyword.Auto;
            _fontDownButton.style.right = 30;
            _fontUpButton.style.right = 4;
            _fontDownButton.style.top = 4;
            _fontUpButton.style.top = 4;
            _fontDownButton.style.height = 24;
            _fontUpButton.style.height = 24;
            _fontDownButton.style.fontSize = 12;
            _fontUpButton.style.fontSize = 12;
        }
        else
        {
            _fontDownButton.style.right = StyleKeyword.Auto;
            _fontUpButton.style.right = StyleKeyword.Auto;
            _fontDownButton.style.left = 56;
            _fontUpButton.style.left = 84;
            _fontDownButton.style.top = 5;
            _fontUpButton.style.top = 5;
            _fontDownButton.style.height = 30;
            _fontUpButton.style.height = 30;
            _fontDownButton.style.fontSize = 12;
            _fontUpButton.style.fontSize = 12;
        }
    }

    private void NudgeFontScale(float delta)
    {
        _fontScale = Mathf.Clamp(_fontScale + delta, FontScaleMin, FontScaleMax);
        RestyleEntries(_docked ? DockedEntryFontSize : FloatingEntryFontSize);
    }

    private void RestyleEntries(float fontSize)
    {
        if (_scroll == null) return;
        fontSize *= _fontScale;
        foreach (var row in _scroll.contentContainer.Children())
        {
            foreach (var child in row.Children())
            {
                if (child is Label l) l.style.fontSize = fontSize * (l.userData is float m ? m : 1f);
            }
        }
    }

    // ── Entries ───────────────────────────────────────────────────────

    // ── Floor feed filter ─────────────────────────────────────────────

    private const string ShowAllKey = "SystemsLog.ShowAll";
    private static bool _showAll;   // read from PlayerPrefs in TryBuild (PlayerPrefs is not allowed in a field initializer)
    private Button _feedButton;
    private static readonly System.Text.RegularExpressions.Regex FeedWords = new System.Text.RegularExpressions.Regex(
        @"\b(truck|trailer|door|dock|gate|PO|order|OG\d+|IG\d+|shipped|ship|fine|fined|late|paid|\$)",
        System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.Compiled);

    /// <summary>The floor feed keeps money, trucks / doors / orders and problems; HAL decisions and system chatter only show under ALL.</summary>
    public static bool IsFeedLine(string message, Color color)
    {
        if (color == HalColor || color == SystemColor) return false;
        if (color == RevenueColor || color == WarningColor || color == GuardColor || color == CelebrationColor) return true;
        return !string.IsNullOrEmpty(message) && (message.Contains("$") || FeedWords.IsMatch(message));
    }

    private void ToggleFeedFilter()
    {
        _showAll = !_showAll;
        try { PlayerPrefs.SetInt(ShowAllKey, _showAll ? 1 : 0); } catch { }
        if (_feedButton != null) _feedButton.text = _showAll ? "ALL" : "FEED";
        if (_scroll == null) return;
        foreach (var row in _scroll.contentContainer.Children())
            row.style.display = _showAll || (row.userData is bool f && f) ? DisplayStyle.Flex : DisplayStyle.None;
    }

    private void AddEntry(string time, string message, Color messageColor)
    {
        if (_scroll == null) return;
        if (_card != null && !_card.OnScreen && (_showAll || IsFeedLine(message, messageColor))) _unread++;

        float fontSize = (_docked ? DockedEntryFontSize : FloatingEntryFontSize) * _fontScale;

        var row = new VisualElement();
        row.style.flexDirection = FlexDirection.Row;
        row.style.alignItems = Align.FlexStart;
        row.style.marginBottom = 2;
        row.pickingMode = PickingMode.Ignore;

        var timeLabel = new Label(time);
        timeLabel.style.color = TimestampColor;
        timeLabel.style.fontSize = fontSize;
        ReadableFont.Apply(timeLabel, true);
        timeLabel.style.marginRight = 10;
        timeLabel.style.whiteSpace = WhiteSpace.NoWrap;
        timeLabel.style.flexShrink = 0;
        timeLabel.pickingMode = PickingMode.Ignore;

        var msgLabel = new Label(message);
        msgLabel.style.color = messageColor.grayscale < 0.42f ? Color.Lerp(messageColor, Color.white, 0.42f) : messageColor;   // dark red on navy is unreadable
        ReadableFont.Apply(msgLabel, messageColor == RevenueColor);
        msgLabel.style.fontSize = fontSize;
        if (messageColor == RevenueColor)
        {
            msgLabel.userData = RevenueFontMultiplier;
            msgLabel.style.fontSize = fontSize * RevenueFontMultiplier;
        }
        if (messageColor == HalColor)
        {
            msgLabel.userData = HalFontMultiplier;
            msgLabel.style.fontSize = fontSize * HalFontMultiplier;
            msgLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            if (HalFont != null) msgLabel.style.unityFontDefinition = FontDefinition.FromFont(HalFont);
            // Black text, thick red outline (Tad, 2026-11-07; was purple on yellow). HalColor itself stays purple: it is the key that marks a HAL line.
            msgLabel.style.color = Color.black;
            msgLabel.style.unityTextOutlineWidth = 0.3f;
            msgLabel.style.unityTextOutlineColor = new StyleColor(new Color(0.9f, 0.08f, 0.08f, 1f));
        }
        msgLabel.style.whiteSpace = WhiteSpace.Normal;
        msgLabel.style.flexShrink = 1;
        msgLabel.style.flexGrow = 1;
        msgLabel.pickingMode = PickingMode.Ignore;
        if (message.Contains("<link")) MakeLinksClickable(msgLabel);

        row.Add(timeLabel);
        row.Add(msgLabel);
        row.userData = IsFeedLine(message, messageColor);
        if (!_showAll && !(bool)row.userData) row.style.display = DisplayStyle.None;

        // Only snap the view back to the newest entry if the reader was already at (or near) the top —
        // preserves scroll position for anyone deliberately reading back through older entries.
        bool wasNearTop = _scroll.scrollOffset.y <= 4f;

        _scroll.contentContainer.Insert(0, row);
        while (_scroll.contentContainer.childCount > MaxEntries)
            _scroll.contentContainer.RemoveAt(_scroll.contentContainer.childCount - 1);

        if (wasNearTop) _scroll.scrollOffset = Vector2.zero;
    }

    /// <summary>A row carrying a LogLinks hyperlink is the one exception to the log's click-through
    /// rule: its message label has to be pickable or the link-tag events never reach it. Only rows
    /// that actually contain a link pay that cost, so camera orbit still passes through every other
    /// line. Left-click only — right/middle drags over a link should still be read as camera input by
    /// the player's hand, even if this one label now swallows them.</summary>
    private static void MakeLinksClickable(Label label)
    {
        label.pickingMode = PickingMode.Position;
        label.RegisterCallback<PointerUpLinkTagEvent>(evt =>
        {
            if (evt.button != 0) return;
            evt.StopPropagation();
            CustomCursorService.SetHoveringInteractable(false);
            LogLinks.Handle(evt.linkID);
        });
        label.RegisterCallback<PointerOverLinkTagEvent>(_ => CustomCursorService.SetHoveringInteractable(true));
        label.RegisterCallback<PointerOutLinkTagEvent>(_ => CustomCursorService.SetHoveringInteractable(false));
        // Leaving the label while still over a link never raises PointerOut for the link itself.
        label.RegisterCallback<PointerLeaveEvent>(_ => CustomCursorService.SetHoveringInteractable(false));
    }

    // ── Manual wheel scroll ──────────────────────────────────────────
    // Bypasses UI Toolkit's own WheelEvent entirely — the scroll content is PickingMode.Ignore (see
    // class doc comment), so it would never receive one. Polls the raw Input System scroll value and
    // gates it on the same kind of "is the cursor over this rect" test FreeLookCamera itself uses,
    // rather than UI Toolkit picking.

    private void PollManualWheelScroll()
    {
        if (_scroll == null || _panel == null || Mouse.current == null) return;
        if (_panel.resolvedStyle.display == DisplayStyle.None || !_card.OnScreen) return;

        var panel = _panel.panel;
        if (panel == null) return;

        Vector2 screenPos = Mouse.current.position.ReadValue();
        // Input System y is up from the bottom; panels count y down from the top.
        Vector2 panelPos = RuntimePanelUtils.ScreenToPanel(panel, new Vector2(screenPos.x, Screen.height - screenPos.y));
        if (!_panel.worldBound.Contains(panelPos)) return;

        float scroll = Mouse.current.scroll.ReadValue().y;
        if (Mathf.Abs(scroll) < 0.01f) return;

        float contentHeight = _scroll.contentContainer.resolvedStyle.height;
        float viewportHeight = _scroll.contentViewport.resolvedStyle.height;
        float maxY = Mathf.Max(0f, contentHeight - viewportHeight);

        // Scrolling down (negative raw value) moves toward older entries further down the list, i.e.
        // increases the offset — matches the physical wheel direction of any ordinary scroll view.
        float newY = Mathf.Clamp(_scroll.scrollOffset.y - scroll * WheelScrollSpeed, 0f, maxY);
        _scroll.scrollOffset = new Vector2(_scroll.scrollOffset.x, newY);
    }

    private static bool IsInside(VisualElement e, VisualElement ancestor)
    {
        for (; e != null; e = e.parent) if (e == ancestor) return true;
        return false;
    }

    private void Hide()
    {
        if (_panel != null) _panel.style.display = DisplayStyle.None;
        SyncReopenTabVisibility();
    }

    /// <summary>Wipes every entry currently shown — does not affect future logging.</summary>
    private void ClearLog()
    {
        _scroll?.contentContainer.Clear();
    }

    private void ToggleVisibility()
    {
        if (_panel == null) return;
        if (_inSide) { GameCore.Hud.SideDock.Current?.Toggle(_card); return; }
        bool visible = _panel.resolvedStyle.display != DisplayStyle.None;
        _panel.style.display = visible ? DisplayStyle.None : DisplayStyle.Flex;
        if (!visible && !_docked) SnapToHome(); // reopening always returns it to its fixed spot and size
        SyncReopenTabVisibility();
    }

    /// <summary>Pins the floating panel to its fixed rect (FloatingLeft/Top/Width/Height).</summary>
    private void SnapToHome()
    {
        if (_panel == null) return;
        _panel.style.position = Position.Absolute;
        _panel.style.left = FloatingLeft;
        _panel.style.top = FloatingTop;
        _panel.style.right = StyleKeyword.Auto;
        _panel.style.bottom = StyleKeyword.Auto;
        _panel.style.width = FloatingWidth;
        _panel.style.height = FloatingHeight;
    }

    // ── Helpers ───────────────────────────────────────────────────────

    private static void SetRadius(VisualElement e, float r)
    {
        e.style.borderTopLeftRadius = r;
        e.style.borderTopRightRadius = r;
        e.style.borderBottomLeftRadius = r;
        e.style.borderBottomRightRadius = r;
    }

    private static void SetBorder(VisualElement e, Color c, float w)
    {
        e.style.borderTopColor = c;
        e.style.borderBottomColor = c;
        e.style.borderLeftColor = c;
        e.style.borderRightColor = c;
        e.style.borderTopWidth = w;
        e.style.borderBottomWidth = w;
        e.style.borderLeftWidth = w;
        e.style.borderRightWidth = w;
    }
}
