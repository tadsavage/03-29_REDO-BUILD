using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace GameCore.Hud
{
    /// <summary>One line of live state for a widget: the pill on its tab, the text in its header, and whether it needs attention.</summary>
    public struct HudTabStatus { public string Pill, Line; public Color Tint; public bool Alert; }

    /// <summary>What the side dock needs to know about a card to give it a tab and a frame.</summary>
    public sealed class HudSideInfo
    {
        public string Title, IconFolder = "Hud", IconFile, Tip, OpenFullTip;
        /// <summary>Place on the strip the first time (lower = higher up).</summary>
        public int Order = 10;
        /// <summary>Starts on the strip when the player has never placed it since the strip exists.</summary>
        public bool DefaultSide, DefaultOpen = true;
        /// <summary>False = the card keeps its own fixed size and is centred in the frame.</summary>
        public bool Fill = true;
        public Func<float> PrefHeight = () => 160f;
        public float MinHeight = 130f;
        public Func<HudTabStatus> Status;
        public Action OpenFull;
        /// <summary>A drawn icon instead of the picture file (one new element per call).</summary>
        public Func<VisualElement> Icon;
        public void SetIcon(VisualElement el) { if (Icon != null) el.Add(Icon()); else IconSkin.Set(el, IconFolder, IconFile); }
        /// <summary>Extra buttons for the frame's header (the log's text size and filter).</summary>
        public VisualElement Tools;

        public float Wanted => Mathf.Max(MinHeight, PrefHeight());
    }

    /// <summary>
    /// The LEFT SIDE DOCK (Mr Savage, 2026-12-22): a slim strip down the left edge with one tab per widget. A click on a tab slides its
    /// widget out from behind the strip; drag a widget (or its tab) up and down to rearrange, pull it to the right to take it into the
    /// game view (it goes on as a normal floating <see cref="DockableHudCard"/>, which can also be dropped on the bottom bar), and drop any
    /// card on the strip to dock it here. The button at the top, or a key if the player binds one, hides / shows them all.
    /// Positions come from <see cref="SideDockLayout"/>; motion is a small spring that sleeps when everything has settled.
    /// </summary>
    public sealed class SideDock
    {
        public const float StripWidth = 54f, FrameWidth = 390f, FrameLeft = 8f;
        /// <summary>First free x beside an open widget.</summary>
        public const float OpenRight = StripWidth + FrameLeft + FrameWidth;
        public const float HeaderHeight = 32f;
        const float Top = 64f, Gap = 8f, TabSize = 44f, TabStep = 54f, TabsTop = 54f;
        const float HiddenX = -(FrameWidth + 24f);
        /// <summary>The pointer enters the dock left of the first and leaves it right of the second (a gap, so nothing flickers).</summary>
        const float EnterX = 150f, LeaveX = 206f;
        const string RememberedKey = "SideDock.Remembered";

        sealed class Slot
        {
            public DockableHudCard card;
            public VisualElement frame, body, tab, tabIcon;
            public Label status, pill;
            public bool open, dragging, tabDragging, shown, alert;
            public float desired = -1f, x = HiddenX, vx, y, vy, h, vh, ty, th, tabY, tabVy, tabTy, tabX, delayUntil, lastPref;
            public int openedAt, savedOrder;
            public string sig;
            public float Middle => ty + th * 0.5f;
        }

        public static SideDock Current => BuildMenuUI.Instance != null ? BuildMenuUI.Instance.SideDock : null;

        public VisualElement Root { get; }
        readonly VisualElement _strip, _clip, _ghost, _hint;
        readonly HudGlyph _masterGlyph;
        readonly List<Slot> _slots = new List<Slot>();
        readonly List<string> _remembered = new List<string>();
        DockableHudCard _ghostCard; int _ghostIndex; float _ghostY;
        Slot _press; Vector2 _pressPos; float _pressY; int _openCounter;
        float _lastAnim; bool _awake = true, _squeezed, _pulse, _pressFrame;

        public SideDock(VisualElement documentRoot)
        {
            Root = new VisualElement { name = "SideDock", pickingMode = PickingMode.Ignore };
            var sheet = Resources.Load<StyleSheet>("UI/SideDock");
            if (sheet != null) Root.styleSheets.Add(sheet);
            Root.AddToClassList("sd-root");
            Root.style.top = Top; Root.style.bottom = BuildMenuUI.BottomBarHeight + 6f; Root.style.width = OpenRight + 110f;

            _clip = new VisualElement { name = "SideDockWidgets", pickingMode = PickingMode.Ignore };
            _clip.AddToClassList("sd-clip"); _clip.style.left = StripWidth;
            _ghost = new VisualElement { name = "SideDockGhost", pickingMode = PickingMode.Ignore };
            _ghost.AddToClassList("sd-ghost"); _ghost.style.left = FrameLeft; _ghost.style.width = FrameWidth; _ghost.style.display = DisplayStyle.None;
            _clip.Add(_ghost);
            Root.Add(_clip);

            _strip = new VisualElement { name = "SideDockStrip", pickingMode = PickingMode.Position };
            _strip.AddToClassList("sd-strip"); _strip.style.width = StripWidth;
            var master = new Button(ToggleAll) { name = "SideDockMaster", text = "", focusable = false };
            master.AddToClassList("sd-master");
            _masterGlyph = new HudGlyph(HudGlyph.Kind.DoubleLeft, 20f, new Color(0.75f, 0.86f, 0.97f));
            master.Add(_masterGlyph);
            RuntimeTooltip.Attach(master, "Hide or show all side widgets" + (KeyBindings.Get(GameAction.SideWidgets) == UnityEngine.InputSystem.Key.None ? "" : " (" + KeyBindings.KeyName(KeyBindings.Get(GameAction.SideWidgets)) + ")"));
            _strip.Add(master);
            _hint = new VisualElement { pickingMode = PickingMode.Ignore }; _hint.AddToClassList("sd-hint");
            _hint.Add(new HudGlyph(HudGlyph.Kind.Plus, 22f, new Color(0.62f, 0.84f, 1f)));
            _strip.Add(_hint);
            _strip.RegisterCallback<WheelEvent>(e => e.StopPropagation());
            Root.Add(_strip);

            documentRoot.Insert(0, Root);   // under the report windows and the build menu that share this document
            Root.RegisterCallback<GeometryChangedEvent>(e => { if (Mathf.Abs(e.oldRect.height - e.newRect.height) > 0.5f) Relayout(); });
            // Followed from the panel, not the frame: a quick flick leaves the frame before it has moved far enough to count as a drag.
            Root.RegisterCallback<AttachToPanelEvent>(e => Listen(e.destinationPanel.visualTree, true));
            Root.RegisterCallback<DetachFromPanelEvent>(e => Listen(e.originPanel.visualTree, false));
            if (Root.panel != null) Listen(Root.panel.visualTree, true);
            Root.schedule.Execute(Animate).Every(16);
            Root.schedule.Execute(Tick).Every(500);
            foreach (var k in PlayerPrefs.GetString(RememberedKey, "").Split('|')) if (k.Length > 0) _remembered.Add(k);
        }

        float Height => float.IsNaN(Root.resolvedStyle.height) || Root.resolvedStyle.height < 50f ? 890f : Root.resolvedStyle.height;
        Slot Find(DockableHudCard c) => _slots.FirstOrDefault(s => s.card == c);
        public bool Holds(DockableHudCard c) { var s = Find(c); return s != null && c.Card.parent == s.body; }
        public bool IsOpen(DockableHudCard c) => Find(c)?.open ?? false;
        public bool AnyOpen => _slots.Any(s => s.open);

        /// <summary>Is this panel point on the strip or on a widget that is out? (World clicks and the camera stand down there.)</summary>
        public bool Covers(Vector2 p)
        {
            if (Root.panel == null) return false;
            if (_strip.worldBound.Contains(p)) return true;
            if (p.x > Root.worldBound.xMin + OpenRight + 80f) return false;
            foreach (var s in _slots) if (s.shown && s.frame.worldBound.Contains(p)) return true;
            return false;
        }

        // ── for the living dock (DockMood): where things are, and the colour of the edges ──

        public VisualElement Strip => _strip;

        /// <summary>Panel rectangles of the widgets that are out right now.</summary>
        public void OpenFrames(List<Rect> into) { foreach (var s in _slots) if (s.shown && s.x > HiddenX * 0.5f) into.Add(s.frame.worldBound); }

        public bool TabOf(string title, out Rect tab) => RectOf(title, s => s.tab, false, out tab);
        public bool FrameOf(string title, out Rect frame) => RectOf(title, s => s.frame, true, out frame);
        bool RectOf(string title, Func<Slot, VisualElement> part, bool open, out Rect r)
        {
            foreach (var s in _slots) if (s.card.Side.Title == title && (!open || s.shown)) { r = part(s).worldBound; return true; }
            r = default; return false;
        }

        /// <summary>Paints the strip's and the widgets' edges, or null = back to the stylesheet. A frame being dragged keeps its yellow.</summary>
        public void SetEdge(Color? c)
        {
            if (c == null && !_edged) return;
            _edged = c != null;
            Edge(_strip, _strip.ClassListContains("sd-strip--drop") ? null : c);
            foreach (var s in _slots) Edge(s.frame, s.dragging ? null : c);
        }
        bool _edged;
        static void Edge(VisualElement e, Color? c)
        {
            StyleColor k = c != null ? new StyleColor(c.Value) : new StyleColor(StyleKeyword.Null);
            e.style.borderTopColor = e.style.borderBottomColor = e.style.borderLeftColor = e.style.borderRightColor = k;
        }

        // ── cards coming and going ───────────────────────────────────────────

        /// <summary>Puts a card back where it was on the strip (start of a session).</summary>
        public void Restore(DockableHudCard card)
        {
            string k = card.PrefKey;
            var s = Find(card) ?? MakeSlot(card);
            s.savedOrder = PlayerPrefs.GetInt(k + "_SideOrder", card.Side.Order);
            s.desired = PlayerPrefs.GetFloat(k + "_SideY", -1f);
            _slots.Remove(s);
            int at = _slots.FindIndex(o => o.savedOrder > s.savedOrder);
            _slots.Insert(at < 0 ? _slots.Count : at, s);
            Host(s);
            if (PlayerPrefs.GetInt(k + "_SideOpen", card.Side.DefaultOpen ? 1 : 0) == 1) Open(s, 0.12f + 0.07f * s.savedOrder, evict: false);
            Relayout(); SnapTabs();
        }

        static void Host(Slot s)
        {
            s.card.Card.RemoveFromHierarchy();
            s.body.Add(s.card.Card);
        }

        /// <summary>Drops a card into the strip where the ghost is, open.</summary>
        public void DropGhost(DockableHudCard card)
        {
            int index = _ghostIndex; float y = _ghostY;
            HideGhost();
            var s = Find(card) ?? MakeSlot(card);
            _slots.Remove(s);
            _slots.Insert(Mathf.Clamp(index, 0, _slots.Count), s);
            Host(s);
            Open(s, 0f, evict: true);
            Relayout();
            s.x = 26f; s.y = y; s.h = Mathf.Max(60f, s.th);
            s.tabY = s.tabTy; s.tabVy = 0f;
            SaveAll();
            HudFx.Pop(s.tabIcon, 1.3f);
        }

        /// <summary>Takes a card off the strip. The caller gives it a new parent.</summary>
        public void Remove(DockableHudCard card)
        {
            var s = Find(card);
            if (s == null) return;
            s.frame.RemoveFromHierarchy(); s.tab.RemoveFromHierarchy();
            card.Side.Tools?.RemoveFromHierarchy();
            _slots.Remove(s);
            if (_press == s) _press = null;
            Relayout(); SaveAll();
        }

        Slot MakeSlot(DockableHudCard card)
        {
            var info = card.Side;
            var s = new Slot { card = card };

            s.frame = new VisualElement { name = "Side_" + info.Title, pickingMode = PickingMode.Position };
            s.frame.AddToClassList("sd-frame"); s.frame.style.left = FrameLeft; s.frame.style.width = FrameWidth;
            var header = new VisualElement { pickingMode = PickingMode.Position }; header.AddToClassList("sd-header"); header.style.height = HeaderHeight;
            var icon = new VisualElement { pickingMode = PickingMode.Ignore }; icon.AddToClassList("sd-header-icon"); info.SetIcon(icon);
            var title = new Label(info.Title.ToUpperInvariant()) { pickingMode = PickingMode.Ignore }; title.AddToClassList("sd-title");
            s.status = new Label { pickingMode = PickingMode.Ignore }; s.status.AddToClassList("sd-status");
            header.Add(icon); header.Add(title); header.Add(s.status);
            if (info.Tools != null) header.Add(info.Tools);
            if (info.OpenFull != null) header.Add(IconButton(HudGlyph.Kind.Expand, info.OpenFullTip ?? "Open the full window", info.OpenFull));
            header.Add(IconButton(HudGlyph.Kind.Left, "Slide back into the strip", () => Toggle(card)));
            s.body = new VisualElement { pickingMode = PickingMode.Ignore }; s.body.AddToClassList("sd-body");
            if (!info.Fill) { s.body.style.alignItems = Align.Center; s.body.style.justifyContent = Justify.Center; }
            s.frame.Add(header); s.frame.Add(s.body);
            s.frame.style.display = DisplayStyle.None;
            s.frame.RegisterCallback<PointerDownEvent>(e => PressFrame(s, e));
            // Once the frame has captured the pointer, ONLY the frame gets its events: the panel listeners (Listen) go deaf until it lets go.
            s.frame.RegisterCallback<PointerMoveEvent>(e => { if (s.dragging) MoveFrame(s, e); });
            s.frame.RegisterCallback<PointerUpEvent>(e => { if (s.dragging) EndFrameDrag(s); });
            s.frame.RegisterCallback<PointerCaptureOutEvent>(e => { if (e.target == s.frame) EndFrameDrag(s); });
            s.frame.RegisterCallback<WheelEvent>(e => e.StopPropagation());
            _clip.Add(s.frame);

            s.tab = new VisualElement { name = "Tab_" + info.Title, pickingMode = PickingMode.Position };
            s.tab.AddToClassList("sd-tab"); s.tab.style.width = s.tab.style.height = TabSize; s.tab.style.left = 4f;
            var mark = new VisualElement { pickingMode = PickingMode.Ignore }; mark.AddToClassList("sd-tab-mark"); s.tab.Add(mark);
            s.tabIcon = new VisualElement { pickingMode = PickingMode.Ignore }; s.tabIcon.AddToClassList("sd-tab-icon"); info.SetIcon(s.tabIcon);
            s.tab.Add(s.tabIcon);
            s.pill = new Label { pickingMode = PickingMode.Ignore }; s.pill.AddToClassList("sd-pill"); s.pill.style.display = DisplayStyle.None; s.tab.Add(s.pill);
            RuntimeTooltip.AttachRich(s.tab, () =>
            {
                var tip = RuntimeTooltip.PlainText($"{info.Title}: {info.Tip}\nClick to slide it in or out. Drag to move it.");
                var note = DockMood.Current?.TabNote(info.Title);
                if (note == null) return tip;
                tip.style.marginTop = 8f; note.Add(tip); return note;
            });
            s.tab.RegisterCallback<PointerDownEvent>(e => PressTab(s, e));
            s.tab.RegisterCallback<PointerMoveEvent>(e => MoveTab(s, e));
            s.tab.RegisterCallback<PointerUpEvent>(e => ReleaseTab(s, e));
            s.tab.RegisterCallback<PointerCaptureOutEvent>(_ => { if (s.tabDragging) EndTabDrag(s); });
            _strip.Add(s.tab);
            _slots.Add(s);
            return s;
        }

        public static Button IconButton(HudGlyph.Kind kind, string tip, Action onClick)
        {
            var b = new Button(onClick) { text = "", focusable = false };
            b.AddToClassList("sd-iconbtn");
            b.Add(new HudGlyph(kind, 15f, new Color(0.78f, 0.88f, 0.98f)));
            RuntimeTooltip.Attach(b, tip);
            return b;
        }

        // ── open / close ─────────────────────────────────────────────────────

        public void Toggle(DockableHudCard card)
        {
            var s = Find(card);
            if (s == null) return;
            if (s.open) { Close(s); s.delayUntil = 0f; HudFx.Sound("UI_Close"); }
            else { Open(s, 0f, evict: true); HudFx.Sound("UIClick"); HudFx.Pop(s.tabIcon, 1.18f); }
            Relayout(); SaveAll();
        }

        /// <summary>All in, or the ones that were out back out again.</summary>
        public void ToggleAll()
        {
            float now = Time.unscaledTime, d = 0f;
            if (AnyOpen)
            {
                _remembered.Clear();
                foreach (var s in _slots) if (s.open) { _remembered.Add(s.card.PrefKey); Close(s); s.delayUntil = now + d; d += 0.035f; }
                PlayerPrefs.SetString(RememberedKey, string.Join("|", _remembered));
                HudFx.Sound("UI_Close");
            }
            else
            {
                bool known = _slots.Any(s => _remembered.Contains(s.card.PrefKey));
                foreach (var s in _slots) if (!known || _remembered.Contains(s.card.PrefKey)) { Open(s, d, evict: true); d += 0.045f; }
                HudFx.Sound("UI_Open");
            }
            Relayout(); SaveAll();
        }

        void Open(Slot s, float delay, bool evict)
        {
            s.open = true; s.openedAt = ++_openCounter;
            s.delayUntil = Time.unscaledTime + delay;
            // A short screen: the widget opened longest ago slides in to make room for the new one.
            while (evict && !SideDockLayout.Fits(Height, Gap, _slots.Where(o => o.open).Select(ItemOf).ToList()))
            {
                var old = _slots.Where(o => o.open && o != s).OrderBy(o => o.openedAt).FirstOrDefault();
                if (old == null) break;
                Close(old);
            }
        }

        /// <summary>Slides a widget in. One that is being dragged is let go first, or it would keep the mouse for itself while closed.</summary>
        void Close(Slot s)
        {
            if (s.dragging) EndFrameDrag(s);
            s.open = false;
        }

        // ── layout ───────────────────────────────────────────────────────────

        static SideDockLayout.Item ItemOf(Slot s) => new SideDockLayout.Item
        { Desired = s.dragging ? -1f : s.desired, Pref = s.card.Side.Wanted, Min = s.card.Side.MinHeight, Y = s.ty, H = s.th };

        void Relayout()
        {
            var items = new List<SideDockLayout.Item>(); var owners = new List<Slot>();
            SideDockLayout.Item ghost = null;
            for (int i = 0; i <= _slots.Count; i++)
            {
                if (_ghostCard != null && i == Mathf.Min(_ghostIndex, _slots.Count))
                {
                    items.Add(ghost = new SideDockLayout.Item { Pref = _ghostCard.Side.Wanted, Min = _ghostCard.Side.MinHeight });
                    owners.Add(null);
                }
                if (i < _slots.Count && _slots[i].open) { items.Add(ItemOf(_slots[i])); owners.Add(_slots[i]); }
            }
            SideDockLayout.Solve(Height, Gap, items);
            for (int i = 0; i < items.Count; i++)
            {
                var s = owners[i];
                if (s == null) continue;
                s.ty = items[i].Y; s.th = items[i].H;
                if (!s.shown) { s.y = s.ty; s.h = s.th; s.vy = s.vh = 0f; }   // slides out at its own height, not diagonally
            }
            if (ghost != null) { _ghostY = ghost.Y; _ghost.style.top = ghost.Y; _ghost.style.height = ghost.H; }
            _ghost.style.display = ghost != null ? DisplayStyle.Flex : DisplayStyle.None;
            for (int i = 0; i < _slots.Count; i++)
            {
                _slots[i].tabTy = TabsTop + i * TabStep;
                _slots[i].tab.EnableInClassList("sd-tab--on", _slots[i].open);
            }
            _hint.style.top = TabsTop + _slots.Count * TabStep;
            _masterGlyph.Shape = AnyOpen ? HudGlyph.Kind.DoubleLeft : HudGlyph.Kind.DoubleRight;
            _awake = true;
        }

        void SnapTabs() { foreach (var s in _slots) { s.tabY = s.tabTy; s.tabVy = 0f; } }

        void SaveAll()
        {
            for (int i = 0; i < _slots.Count; i++)
            {
                var s = _slots[i]; s.savedOrder = i;
                PlayerPrefs.SetInt(s.card.PrefKey + "_SideOrder", i);
                PlayerPrefs.SetInt(s.card.PrefKey + "_SideOpen", s.open ? 1 : 0);
                PlayerPrefs.SetFloat(s.card.PrefKey + "_SideY", s.desired);
            }
            PlayerPrefs.Save();
        }

        // ── a card carried over the dock ─────────────────────────────────────

        /// <summary>Would a card let go at this pointer position dock here?</summary>
        public bool Wants(Vector2 pointer, bool alreadyOver)
        {
            var b = Root.worldBound;
            return Root.panel != null && pointer.y > b.yMin - 10f && pointer.y < b.yMax && pointer.x < b.xMin + (alreadyOver ? LeaveX : EnterX);
        }

        static List<SideDockLayout.Item> Placed(List<Slot> slots) => slots.Select(s => new SideDockLayout.Item { Y = s.ty, H = s.th }).ToList();

        public void ShowGhost(DockableHudCard card, float pointerY)
        {
            var open = _slots.Where(s => s.open).ToList();
            int k = SideDockLayout.IndexFor(pointerY - Root.worldBound.yMin, Placed(open));
            int index = k < open.Count ? _slots.IndexOf(open[k]) : _slots.Count;
            if (_ghostCard == card && _ghostIndex == index) return;
            _ghostCard = card; _ghostIndex = index;
            Relayout();
        }

        public void HideGhost()
        {
            if (_ghostCard == null) return;
            _ghostCard = null;
            Relayout();
        }

        /// <summary>Lights the strip while any card is being carried, so the player sees it can be dropped here.</summary>
        public void ShowDropHint(bool on) => _strip.EnableInClassList("sd-strip--drop", on);

        // ── dragging a widget by its frame ───────────────────────────────────

        static bool OnButton(IEventHandler target)
        {
            for (var e = target as VisualElement; e != null; e = e.parent) if (e is Button || e is Scroller) return true;
            return false;
        }

        void Listen(VisualElement tree, bool on)
        {
            tree.UnregisterCallback<PointerMoveEvent>(OnPanelMove, TrickleDown.TrickleDown);
            tree.UnregisterCallback<PointerUpEvent>(OnPanelUp, TrickleDown.TrickleDown);
            if (!on) return;
            tree.RegisterCallback<PointerMoveEvent>(OnPanelMove, TrickleDown.TrickleDown);
            tree.RegisterCallback<PointerUpEvent>(OnPanelUp, TrickleDown.TrickleDown);
        }

        void OnPanelMove(PointerMoveEvent e) { if (_press != null && _pressFrame) MoveFrame(_press, e); }

        void OnPanelUp(PointerUpEvent e)
        {
            var s = _press;
            if (s == null || !_pressFrame) return;
            EndFrameDrag(s);
        }

        void PressFrame(Slot s, PointerDownEvent e)
        {
            if (e.button != 0 || OnButton(e.target)) return;
            _press = s; _pressFrame = true; _pressPos = e.position; _pressY = s.y;
        }

        void MoveFrame(Slot s, PointerMoveEvent e)
        {
            if (_press != s) return;
            if ((e.pressedButtons & 1) == 0) { EndFrameDrag(s); return; }
            Vector2 p = e.position, d = p - _pressPos;
            if (!s.dragging)
            {
                if (d.magnitude < 6f) return;
                s.dragging = true;
                s.frame.CapturePointer(e.pointerId);
                s.frame.BringToFront(); s.frame.AddToClassList("sd-frame--drag");
                ShowDropHint(true);
            }
            if (d.x > 60f && p.x > Root.worldBound.xMin + LeaveX) { TearOff(s, e.pointerId, p, s.frame); return; }
            s.y = Mathf.Clamp(_pressY + d.y, -6f, Mathf.Max(0f, Height - s.h + 6f)); s.vy = 0f;
            s.x = Mathf.Clamp(d.x * 0.35f, -10f, 60f); s.vx = 0f;
            var others = _slots.Where(o => o.open && o != s).ToList();
            int k = SideDockLayout.IndexFor(s.y + s.h * 0.5f, Placed(others));
            MoveBefore(s, k < others.Count ? others[k] : null, others.Count > 0 ? others[others.Count - 1] : null);
            _awake = true;
        }

        /// <summary>Puts a slot in front of <paramref name="before"/>, or right behind <paramref name="last"/> when it goes to the end.</summary>
        void MoveBefore(Slot s, Slot before, Slot last)
        {
            int was = _slots.IndexOf(s);
            // Only the order among the OPEN ones matters: closed tabs in between are left alone.
            if (_slots.Skip(was + 1).FirstOrDefault(o => o.open) == before) return;
            _slots.RemoveAt(was);
            int at = before != null ? _slots.IndexOf(before) : last != null ? _slots.IndexOf(last) + 1 : _slots.Count;
            _slots.Insert(at, s);
            s.desired = -1f;
            Relayout();
        }

        void EndFrameDrag(Slot s)
        {
            if (_press == s) _press = null;
            if (!s.dragging) return;
            s.dragging = false;
            // Every way out of a drag lets go of the mouse: a capture left behind blocks the whole HUD and the camera.
            if (s.frame.HasPointerCapture(PointerId.mousePointerId)) s.frame.ReleasePointer(PointerId.mousePointerId);
            s.frame.RemoveFromClassList("sd-frame--drag");
            ShowDropHint(false);
            // Let go near its packed place: it packs. Let go lower down: it stays parked at that height.
            s.desired = -1f; Relayout();
            if (s.y > s.ty + 24f)
            {
                float want = s.y;
                s.desired = want; Relayout();
                if (s.ty < want - 24f) { s.desired = -1f; Relayout(); }   // no room to stay there: a plain reorder, not a parked widget
            }
            HudFx.Sound("UIClick");
            SaveAll();
        }

        void TearOff(Slot s, int pointerId, Vector2 pointer, VisualElement holder)
        {
            s.dragging = s.tabDragging = false; _press = null;
            if (holder.HasPointerCapture(pointerId)) holder.ReleasePointer(pointerId);
            HudFx.Sound("UIClick");
            s.card.TearOff(this, pointerId, pointer);
        }

        // ── dragging a tab ───────────────────────────────────────────────────

        void PressTab(Slot s, PointerDownEvent e)
        {
            if (e.button != 0) return;
            _press = s; _pressFrame = false; _pressPos = e.position; _pressY = s.tabY;
            s.tab.CapturePointer(e.pointerId);
            e.StopPropagation();
        }

        void MoveTab(Slot s, PointerMoveEvent e)
        {
            if (_press != s || !s.tab.HasPointerCapture(e.pointerId)) return;
            if ((e.pressedButtons & 1) == 0)   // the button came up outside the game window: let go, do not count it as a click
            {
                if (s.tabDragging) EndTabDrag(s);
                _press = null; s.tab.ReleasePointer(e.pointerId);
                return;
            }
            Vector2 p = e.position, d = p - _pressPos;
            if (!s.tabDragging)
            {
                if (d.magnitude < 6f) return;
                s.tabDragging = true; s.tab.BringToFront(); s.tab.AddToClassList("sd-tab--drag"); ShowDropHint(true);
            }
            if (p.x > Root.worldBound.xMin + LeaveX) { TearOff(s, e.pointerId, p, s.tab); return; }
            s.tabY = Mathf.Clamp(_pressY + d.y, 4f, Height - TabSize - 4f); s.tabVy = 0f; s.tabX = Mathf.Max(0f, d.x);
            int k = Mathf.Clamp(Mathf.RoundToInt((s.tabY - TabsTop) / TabStep), 0, _slots.Count - 1);
            if (k != _slots.IndexOf(s)) { _slots.Remove(s); _slots.Insert(k, s); s.desired = -1f; Relayout(); }
            _awake = true;
        }

        void ReleaseTab(Slot s, PointerUpEvent e)
        {
            if (_press != s) return;
            bool dragged = s.tabDragging;
            if (dragged) EndTabDrag(s);
            _press = null;
            if (s.tab.HasPointerCapture(e.pointerId)) s.tab.ReleasePointer(e.pointerId);
            if (!dragged) Toggle(s.card);
        }

        void EndTabDrag(Slot s)
        {
            s.tabDragging = false; _press = null;
            s.tab.RemoveFromClassList("sd-tab--drag"); ShowDropHint(false);
            Relayout(); SaveAll();
        }

        // ── motion ───────────────────────────────────────────────────────────

        /// <summary>One spring step; true while still moving.</summary>
        static bool Spring(ref float v, ref float vel, float to, float dt, float k, float c)
        {
            if (v == to && vel == 0f) return false;
            for (int i = 0; i < 4; i++) { float h = dt * 0.25f; vel += ((to - v) * k - vel * c) * h; v += vel * h; }
            if (Mathf.Abs(to - v) < 0.3f && Mathf.Abs(vel) < 6f) { v = to; vel = 0f; }
            return true;
        }

        void Animate()
        {
            float now = Time.unscaledTime, dt = Mathf.Min(0.04f, now - _lastAnim);
            _lastAnim = now;
            if (!_awake || dt <= 0f || Root.panel == null) return;
            bool busy = false;
            foreach (var s in _slots)
            {
                bool wait = now < s.delayUntil;
                if (!s.dragging && !wait)
                {
                    busy |= Spring(ref s.x, ref s.vx, s.open && !_squeezed ? 0f : HiddenX, dt, 330f, 30f);
                    busy |= Spring(ref s.y, ref s.vy, s.ty, dt, 380f, 34f);
                }
                busy |= wait | s.dragging | s.tabDragging;
                busy |= Spring(ref s.h, ref s.vh, s.th, dt, 380f, 39f);
                if (!s.tabDragging)
                {
                    busy |= Spring(ref s.tabY, ref s.tabVy, s.tabTy, dt, 420f, 32f);
                    if (s.tabX > 0f) { s.tabX = s.tabX < 0.5f ? 0f : s.tabX * Mathf.Exp(-18f * dt); busy = true; }
                }

                bool show = s.x > HiddenX + 2f;
                if (show != s.shown) { s.shown = show; s.frame.style.display = show ? DisplayStyle.Flex : DisplayStyle.None; }
                if (show)
                {
                    s.frame.style.translate = new Translate(s.x, s.y);
                    s.frame.style.height = s.h;
                    s.frame.style.opacity = Mathf.Clamp01(1.25f + s.x / FrameWidth);
                }
                s.tab.style.translate = new Translate(s.tabX, s.tabY);
            }
            _awake = busy;
        }

        // ── live state ───────────────────────────────────────────────────────

        void Tick()
        {
            if (Root.panel == null) return;
            _pulse = !_pulse;
            // Build mode on a narrow (4:3) screen: the build catalogue needs that side, so the widgets wait behind the strip.
            var hud = BuildMenuUI.Instance;
            float w = Root.parent != null ? Root.parent.resolvedStyle.width : 1920f;
            bool squeeze = hud != null && hud.CurrentMode == BuildMenuUI.HudMode.Build && w < 2f * OpenRight + 950f;
            if (squeeze != _squeezed) { _squeezed = squeeze; _awake = true; }

            bool resize = false;
            foreach (var s in _slots)
            {
                if (s.open && !s.dragging)
                {
                    float pref = s.card.Side.Wanted;
                    if (Mathf.Abs(pref - s.lastPref) > 0.5f) { s.lastPref = pref; resize = true; }
                }
                if (s.card.Side.Status == null) continue;
                HudTabStatus st;
                try { st = s.card.Side.Status(); }
                catch (Exception e) { Debug.Log("[SideDock] " + s.card.Side.Title + ": " + e.Message); continue; }
                string sig = st.Pill + "|" + st.Line + "|" + st.Tint + "|" + st.Alert;
                if (sig != s.sig)
                {
                    s.sig = sig;
                    s.status.text = st.Line ?? "";
                    s.status.style.color = st.Alert ? new Color(1f, 0.62f, 0.55f) : new Color(0.66f, 0.78f, 0.90f);
                    s.pill.text = st.Pill ?? "";
                    s.pill.style.display = string.IsNullOrEmpty(st.Pill) ? DisplayStyle.None : DisplayStyle.Flex;
                    s.pill.style.backgroundColor = st.Tint;
                    if (st.Alert && !s.alert) HudFx.Pop(s.tabIcon, 1.3f);
                    s.alert = st.Alert;
                }
                s.pill.EnableInClassList("sd-pill--pulse", s.alert && !s.open && _pulse);
            }
            if (resize) Relayout();
        }
    }
}
