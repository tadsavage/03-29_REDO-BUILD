using System;
using UnityEngine;
using UnityEngine.UIElements;
using GameCore.Hud;

/// <summary>Where a HUD card lives: loose over the game, in the bottom bar, or on the left side strip.</summary>
public enum HudPlace { Floating = 0, Tray = 1, Side = 2 }

/// <summary>
/// Drag-in / drag-out behaviour shared by every widget that can live in the bottom widget tray
/// (BuildMenuUI.WidgetTray): the dev HUD (FPS/graphics), the systems log, the mini dock schedule and the
/// player score box.
///
/// <para>The tray has three dock zones - LEFT, CENTER and RIGHT (BuildMenuUI.TrayZone). Left-press and
/// drag a docked card a few pixels and it lifts out of its slot (a blue ghost holds the slot); carry it
/// anywhere over the tray and the ghost follows into whichever third of the tray the card is over, at
/// the position among that zone's cards; let go to dock it there. Let go away from the tray and it stays
/// floating where it was dropped. A card keeps its docked look while it is still over the tray and only
/// switches to its floating look once it is carried clear of it.</para>
///
/// <para>The LEFT SIDE STRIP (<see cref="SideDock"/>, 2026-12-22) is the third home: carry a card over it and a ghost shows where it
/// will slot in. There the strip owns the card's frame, place and dragging; pulling it off hands the drag back to this class.</para>
///
/// <para>Docked/floating, the zone and the floating position persist in PlayerPrefs under the card's
/// key. Each widget supplies its own look for the two states through <c>applyLayout(docked)</c>.</para>
///
/// <para>Pickability: RaycastController.Start() sets every UIDocument root's direct children to
/// PickingMode.Ignore once at scene start, which silently made a floating card undraggable (the reason
/// the FPS card "wouldn't move at all", 2026-11-08). The card re-asserts its picking mode every 250 ms.</para>
/// </summary>
public sealed class DockableHudCard
{
    public const int ZoneLeft = 0, ZoneCenter = 1, ZoneRight = 2;

    /// <summary>Pixels a docked card has to be dragged before it lifts out of its slot, so a plain
    /// click (or double-click) on a docked card never disturbs it.</summary>
    private const float DetachThreshold = 6f;

    private readonly VisualElement _card;
    private readonly Func<VisualElement> _floatRoot;
    private readonly Action<bool> _applyLayout;
    private readonly string _prefKey;
    private readonly int _defaultZone;
    private readonly bool _defaultDocked;
    private readonly Vector2 _defaultFloatPos;
    private readonly bool _pickableWhenFloating;
    private readonly DraggableWindow _dragger;
    private VisualElement _ghost;
    private bool _lookDocked, _overSide;

    /// <summary>Every live card, for the "is the pointer over the HUD" test.</summary>
    public static readonly System.Collections.Generic.List<DockableHudCard> All = new System.Collections.Generic.List<DockableHudCard>();
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => All.Clear();

    public HudPlace Place { get; private set; }
    public string PrefKey => _prefKey;
    /// <summary>Tab, title and size for the side strip. Set before <see cref="Restore"/>; without it the card cannot go there.</summary>
    public HudSideInfo Side;
    /// <summary>The widget's look for each place. Replaces the docked / floating callback when set.</summary>
    public Action<HudPlace> ApplyPlace;

    /// <summary>True while the card is in the bottom bar.</summary>
    public bool Docked => Place == HudPlace.Tray;
    public int Zone { get; private set; }
    public VisualElement Card => _card;
    public DraggableWindow Dragger => _dragger;

    /// <summary>True once the player has dropped this card somewhere off the tray at least once.</summary>
    public bool HasSavedFloatPosition => PlayerPrefs.HasKey(_prefKey + "_X");

    /// <summary>Fired after the card docks (true) or settles floating (false) at the end of a drag.</summary>
    public event Action<bool> DockChanged;

    /// <param name="card">The widget's root element (moved between the tray and <paramref name="floatRoot"/>).</param>
    /// <param name="handle">Where a press starts a drag (presses on descendants bubble up to it).</param>
    /// <param name="floatRoot">The full-screen element a floating card is parented to.</param>
    /// <param name="applyLayout">Applies the widget's own docked (true) / floating (false) look. Position,
    /// left/top and the parent are this class's job and are set after it runs.</param>
    /// <param name="pickableWhenFloating">False for a card that should be click-through while floating
    /// (only its pickable children - e.g. a title bar - start a drag then).</param>
    public DockableHudCard(VisualElement card, VisualElement handle, Func<VisualElement> floatRoot, string prefKey,
                           int defaultZone, bool defaultDocked, Vector2 defaultFloatPos, Action<bool> applyLayout,
                           bool pickableWhenFloating, params VisualElement[] excluded)
    {
        _card = card;
        _floatRoot = floatRoot;
        _prefKey = prefKey;
        _defaultZone = defaultZone;
        _defaultDocked = defaultDocked;
        _defaultFloatPos = defaultFloatPos;
        _applyLayout = applyLayout ?? (_ => { });
        _pickableWhenFloating = pickableWhenFloating;
        Zone = defaultZone;

        _dragger = new DraggableWindow(card, handle, null, excluded);
        _dragger.OnDragStart += OnDragStart;
        _dragger.OnDragMove += OnDragMove;
        _dragger.OnDragEnd += OnDragEnd;

        card.schedule.Execute(KeepPickable).Every(250);
        All.RemoveAll(c => c._prefKey == prefKey);
        All.Add(this);
    }

    /// <summary>Floating, on screen, solid, and under this panel point.</summary>
    public bool FloatsOver(Vector2 panelPoint) => Place == HudPlace.Floating && _pickableWhenFloating && _card.panel != null
        && _card.resolvedStyle.display != DisplayStyle.None && _card.worldBound.Contains(panelPoint);

    /// <summary>False only while the card sits behind the side strip.</summary>
    public bool OnScreen => Place != HudPlace.Side || (SideDock.Current != null && SideDock.Current.IsOpen(this));

    private void Look(HudPlace place)
    {
        _lookDocked = place != HudPlace.Floating;
        if (ApplyPlace != null) ApplyPlace(place); else _applyLayout(_lookDocked);
        _dragger.Enabled = place != HudPlace.Side;
    }

    // ── Side strip ───────────────────────────────────────────────────

    private HudPlace SavedPlace()
    {
        if (PlayerPrefs.HasKey(_prefKey + "_Place")) return (HudPlace)Mathf.Clamp(PlayerPrefs.GetInt(_prefKey + "_Place"), 0, 2);
        if (Side != null && Side.DefaultSide) return HudPlace.Side;   // moved to the strip once, 2026-12-22
        if (PlayerPrefs.HasKey(_prefKey + "_Floating")) return PlayerPrefs.GetInt(_prefKey + "_Floating") == 1 ? HudPlace.Floating : HudPlace.Tray;
        return _defaultDocked ? HudPlace.Tray : HudPlace.Floating;
    }

    private void SettleInSide()
    {
        Place = HudPlace.Side;
        Look(HudPlace.Side);
        _card.style.opacity = StyleKeyword.Null;
        _card.style.position = Position.Relative;
        _card.style.left = _card.style.top = _card.style.right = _card.style.bottom = StyleKeyword.Null;
        _card.style.marginLeft = _card.style.marginRight = _card.style.marginTop = _card.style.marginBottom = 0;
        if (Side.Fill)
        {
            _card.style.width = StyleKeyword.Auto; _card.style.height = StyleKeyword.Auto;
            _card.style.flexGrow = 1; _card.style.flexShrink = 1; _card.style.alignSelf = Align.Stretch;
        }
        KeepPickable();
    }

    private void LeaveSideStyles()
    {
        _card.style.flexGrow = StyleKeyword.Null; _card.style.flexShrink = StyleKeyword.Null; _card.style.alignSelf = StyleKeyword.Null;
        _card.style.width = StyleKeyword.Null; _card.style.height = StyleKeyword.Null;
    }

    /// <summary>Puts a loose card (back) on the strip, slid out.</summary>
    public void SendToSide()
    {
        var side = SideDock.Current;
        if (side == null || Side == null || Place == HudPlace.Side) return;
        side.ShowGhost(this, _card.worldBound.center.y);
        side.DropGhost(this);
        SettleInSide(); Save(); DockChanged?.Invoke(true);
    }

    /// <summary>The strip lets go of the card in the middle of a drag: it goes on floating under the pointer.</summary>
    public void TearOff(SideDock side, int pointerId, Vector2 pointer)
    {
        side.Remove(this);
        LeaveSideStyles();
        FloatAt(Vector2.zero, true);
        var w = _card.style.width;
        float width = w.keyword == StyleKeyword.Undefined && w.value.unit == LengthUnit.Pixel && w.value.value > 40f ? w.value.value : 380f;
        var root = _floatRoot?.Invoke();
        var local = pointer - (root != null ? root.worldBound.position : Vector2.zero);
        _card.style.left = local.x - width * 0.5f;
        _card.style.top = local.y - 16f;
        _dragger.BeginDrag(pointerId, pointer);
        KeepPickable();
        side.ShowDropHint(true);
    }

    private static VisualElement Tray => BuildMenuUI.Instance != null ? BuildMenuUI.Instance.WidgetTray : null;
    private static VisualElement ZoneElement(int zone) => BuildMenuUI.Instance != null ? BuildMenuUI.Instance.TrayZone(zone) : null;

    // ── Placement ────────────────────────────────────────────────────

    /// <summary>Puts the card where the player left it last session (or its default). Needs the tray to
    /// exist to dock; returns false (and floats it) when it doesn't, so the caller can retry.</summary>
    public bool Restore()
    {
        var saved = SavedPlace();
        if (saved == HudPlace.Side && Side != null)
        {
            var side = SideDock.Current;
            if (side == null) { FloatAt(SavedOrDefaultPos(), true); return false; }
            side.Restore(this);
            SettleInSide();
            return true;
        }
        bool floating = saved == HudPlace.Floating;
        Zone = Mathf.Clamp(PlayerPrefs.GetInt(_prefKey + "_Zone", _defaultZone), ZoneLeft, ZoneRight);
        // The centre of the tray belongs to the department dock (HUD phase 1, 2026-12-20): a card saved there moves right.
        if (Zone == ZoneCenter) Zone = ZoneRight;

        if (!floating)
        {
            var zone = ZoneElement(Zone);
            if (zone == null) { FloatAt(SavedOrDefaultPos(), true); return false; }
            DockInto(zone, -1);
            return true;
        }

        FloatAt(SavedOrDefaultPos(), true);
        _card.schedule.Execute(ClampOnScreen).ExecuteLater(60);
        return true;
    }

    /// <summary>Re-docks a docked card whose tray was rebuilt (scene reload) or that isn't in it yet.</summary>
    public void EnsureInTray()
    {
        if (Place == HudPlace.Side)
        {
            var side = SideDock.Current;
            if (side != null && !side.Holds(this)) { side.Restore(this); SettleInSide(); }
            return;
        }
        if (!Docked) return;
        var zone = ZoneElement(Zone);
        if (zone == null || _card.parent == zone) return;
        DockInto(zone, -1);
    }

    /// <summary>Docks the card into <paramref name="zone"/> (one of the tray's zones), at the end when
    /// <paramref name="index"/> is negative.</summary>
    public void DockInto(VisualElement zone, int index)
    {
        if (zone == null) return;
        _card.RemoveFromHierarchy();
        if (index < 0 || index > zone.childCount) zone.Add(_card);
        else zone.Insert(index, _card);

        Place = HudPlace.Tray;
        Zone = ZoneIndexOf(zone);
        Look(HudPlace.Tray);
        _card.style.position = Position.Relative;
        _card.style.left = StyleKeyword.Null;
        _card.style.top = StyleKeyword.Null;
        _card.style.right = StyleKeyword.Null;
        _card.style.bottom = StyleKeyword.Null;
        KeepPickable();
    }

    private void FloatAt(Vector2 localPos, bool applyFloatingLook)
    {
        var root = _floatRoot?.Invoke();
        if (root == null) return;
        _card.RemoveFromHierarchy();
        root.Add(_card);
        Place = HudPlace.Floating;
        if (applyFloatingLook) Look(HudPlace.Floating);
        _card.style.position = Position.Absolute;
        _card.style.left = localPos.x;
        _card.style.top = localPos.y;
        _card.style.right = StyleKeyword.Auto;
        _card.style.bottom = StyleKeyword.Auto;
        _card.style.marginLeft = 0;
        _card.style.marginRight = 0;
        _card.style.marginTop = 0;
        _card.style.marginBottom = 0;
        KeepPickable();
    }

    private Vector2 SavedOrDefaultPos() => HasSavedFloatPosition
        ? new Vector2(PlayerPrefs.GetFloat(_prefKey + "_X"), PlayerPrefs.GetFloat(_prefKey + "_Y"))
        : _defaultFloatPos;

    private void KeepPickable()
    {
        var want = Place != HudPlace.Floating || _pickableWhenFloating || _dragger.IsDragging ? PickingMode.Position : PickingMode.Ignore;
        if (_card.pickingMode != want) _card.pickingMode = want;
    }

    private void ClampOnScreen()
    {
        var root = _floatRoot?.Invoke();
        if (Place != HudPlace.Floating || root == null) return;
        float w = root.resolvedStyle.width, h = root.resolvedStyle.height;
        float cw = _card.resolvedStyle.width, ch = _card.resolvedStyle.height;
        if (float.IsNaN(w) || float.IsNaN(h) || float.IsNaN(cw) || float.IsNaN(ch) || w < 1f) return;
        // Never let a floating card sit under the tray either.
        float maxBottom = h - (Tray != null ? BuildMenuUI.BottomBarHeight : 0f);
        _card.style.left = Mathf.Clamp(_card.style.left.value.value, SideDock.Current != null ? SideDock.StripWidth + 4f : 0f, Mathf.Max(0f, w - cw));
        _card.style.top = Mathf.Clamp(_card.style.top.value.value, 0f, Mathf.Max(0f, maxBottom - ch));
    }

    // ── Drag ─────────────────────────────────────────────────────────

    private void OnDragStart()
    {
        // A docked card first moves as a relative offset inside its slot (nothing around it reflows);
        // OnDragMove lifts it out once it has really moved.
        if (Docked) _dragger.PositionMode = Position.Relative;
        KeepPickable();
    }

    private void OnDragMove()
    {
        if (Docked)
        {
            float dx = _card.style.left.keyword == StyleKeyword.Undefined ? _card.style.left.value.value : 0f;
            float dy = _card.style.top.keyword == StyleKeyword.Undefined ? _card.style.top.value.value : 0f;
            if (Mathf.Abs(dx) < DetachThreshold && Mathf.Abs(dy) < DetachThreshold) return;

            var slotZone = _card.parent;
            int slotIndex = slotZone != null ? slotZone.IndexOf(_card) : -1;
            _dragger.RebaseDuringDrag(() =>
            {
                var root = _floatRoot?.Invoke();
                if (root == null) return;
                Vector2 local = _card.worldBound.position - root.worldBound.position;
                var size = _card.worldBound.size;
                FloatAt(local, applyFloatingLook: false);   // keep the docked look while over the tray
                if (slotZone != null) ShowGhostAt(slotZone, slotIndex, size);
            }, Position.Absolute);
            if (Side != null) SideDock.Current?.ShowDropHint(true);
            return;
        }

        var side = Side != null ? SideDock.Current : null;
        if (side != null)
        {
            side.ShowDropHint(true);
            if (side.Wants(_dragger.PointerPosition, _overSide))
            {
                RemoveGhost();
                if (!_overSide) { _overSide = true; _card.style.opacity = 0.55f; }   // the ghost shows where it will slot in
                side.ShowGhost(this, _dragger.PointerPosition.y);
                return;
            }
            if (_overSide) { _overSide = false; _card.style.opacity = StyleKeyword.Null; side.HideGhost(); }
        }

        var tray = Tray;
        if (tray == null || !tray.worldBound.Overlaps(_card.worldBound))
        {
            RemoveGhost();
            if (_lookDocked) Look(HudPlace.Floating);
            return;
        }

        var zone = ZoneElement(ZoneAt(tray, _card.worldBound.center.x));
        if (zone != null) ShowGhostAt(zone, InsertIndex(zone), _card.worldBound.size);
    }

    private void OnDragEnd()
    {
        var side = SideDock.Current;
        side?.ShowDropHint(false);
        if (_overSide)
        {
            _overSide = false; _card.style.opacity = StyleKeyword.Null;
            if (side != null)
            {
                RemoveGhost();
                side.DropGhost(this);
                SettleInSide();
                HudFx.Sound("UIClick");
                Save(); DockChanged?.Invoke(true);
                return;
            }
        }
        if (Docked)
        {
            // Never moved far enough to lift out: snap back into the slot.
            _card.style.position = Position.Relative;
            _card.style.left = StyleKeyword.Null;
            _card.style.top = StyleKeyword.Null;
            _card.style.right = StyleKeyword.Null;
            _card.style.bottom = StyleKeyword.Null;
            KeepPickable();
            return;
        }

        var zone = _ghost != null ? _ghost.parent : null;
        int index = zone != null ? zone.IndexOf(_ghost) : -1;
        RemoveGhost();

        if (zone != null)
        {
            DockInto(zone, index);
            Save();
            DockChanged?.Invoke(true);
            return;
        }

        if (_lookDocked) Look(HudPlace.Floating);
        _card.schedule.Execute(() => { ClampOnScreen(); Save(); }).ExecuteLater(30);
        KeepPickable();
        DockChanged?.Invoke(false);
    }

    private void Save()
    {
        PlayerPrefs.SetInt(_prefKey + "_Place", (int)Place);
        PlayerPrefs.SetInt(_prefKey + "_Floating", Place == HudPlace.Floating ? 1 : 0);
        PlayerPrefs.SetInt(_prefKey + "_Zone", Zone);
        if (Place == HudPlace.Floating && _card.style.left.keyword == StyleKeyword.Undefined && _card.style.top.keyword == StyleKeyword.Undefined)
        {
            PlayerPrefs.SetFloat(_prefKey + "_X", _card.style.left.value.value);
            PlayerPrefs.SetFloat(_prefKey + "_Y", _card.style.top.value.value);
        }
        PlayerPrefs.Save();
    }

    // ── Zones and the ghost ──────────────────────────────────────────

    /// <summary>Which half of the tray a screen x falls in. The centre zone holds the department dock (HUD phase 1,
    /// 2026-12-20), so cards dock left or right only.</summary>
    private static int ZoneAt(VisualElement tray, float x)
    {
        var b = tray.worldBound;
        if (b.width < 1f) return ZoneLeft;
        float t = (x - b.xMin) / b.width;
        return t < 0.5f ? ZoneLeft : ZoneRight;
    }

    private static int ZoneIndexOf(VisualElement zone)
    {
        for (int z = ZoneLeft; z <= ZoneRight; z++)
            if (ZoneElement(z) == zone) return z;
        return ZoneLeft;
    }

    private int InsertIndex(VisualElement zone)
    {
        float cx = _card.worldBound.center.x;
        int index = 0;
        foreach (var child in zone.Children())
        {
            if (child == _ghost || child == _card) continue;
            if (child.resolvedStyle.display == DisplayStyle.None) { index++; continue; }
            if (cx > child.worldBound.center.x) index++;
            else break;
        }
        return index;
    }

    private void ShowGhostAt(VisualElement zone, int index, Vector2 size)
    {
        if (_ghost == null)
        {
            _ghost = new VisualElement { name = "DockGhost", pickingMode = PickingMode.Ignore };
            _ghost.style.flexShrink = 0;
            _ghost.style.alignSelf = Align.Center;
            _ghost.style.marginLeft = 8;
            _ghost.style.marginRight = 8;
            _ghost.style.backgroundColor = new Color(0.35f, 0.55f, 0.85f, 0.18f);
            var c = new Color(0.45f, 0.65f, 0.95f, 0.9f);
            _ghost.style.borderTopColor = _ghost.style.borderBottomColor = _ghost.style.borderLeftColor = _ghost.style.borderRightColor = c;
            _ghost.style.borderTopWidth = _ghost.style.borderBottomWidth = _ghost.style.borderLeftWidth = _ghost.style.borderRightWidth = 2;
            _ghost.style.borderTopLeftRadius = _ghost.style.borderTopRightRadius = _ghost.style.borderBottomLeftRadius = _ghost.style.borderBottomRightRadius = 8;
        }
        _ghost.style.width = size.x;
        _ghost.style.height = Mathf.Min(size.y, BuildMenuUI.BottomBarHeight - 8f);

        // The ghost's own presence shifts indices by one once it's in this zone; compare without it.
        int clamped = Mathf.Clamp(index, 0, zone.childCount - (_ghost.parent == zone ? 1 : 0));
        if (_ghost.parent == zone && zone.IndexOf(_ghost) == clamped) return;
        _ghost.RemoveFromHierarchy();
        zone.Insert(Mathf.Clamp(clamped, 0, zone.childCount), _ghost);
    }

    private void RemoveGhost()
    {
        if (_ghost != null && _ghost.parent != null) _ghost.RemoveFromHierarchy();
    }
}
