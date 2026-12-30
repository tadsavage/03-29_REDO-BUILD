using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>An employee's ID badge: click somebody. Same plastic card as the boss's (<see cref="IdBadge"/>, 2026-12-30) with their bars, mood, skills
/// and actions. Drag it by the printed band; X or a right-click closes it.</summary>
public class EmployeeInfoUI : MonoBehaviour
{
    [Header("Data")]
    [SerializeField] private EmployeeData _employeeData;

    [Header("Role")]
    [SerializeField] private RoleIconLibrary _roleIconLibrary;

    [Header("References")]
    private VisualElement _panel;
    private Button _closeButton;
    private Label _nameLabel;
    private Label _idLabel;

    // Avatar
    private VisualElement _avatarElement;
    private VisualElement _jobIconElement;

    // Actions dropdown (same capability as the roster card). Built in code so the info card
    // gets it without a UXML change. Choices are rebuilt per-employee in RefreshActionsDropdown
    // (Patrol + Terminate are universal, plus one role-specific assignment if the role has one).
    // Only Terminate closes the card.
    private DropdownField _actionsDropdown;
    private const string ActionDefault     = "Actions";
    private const string ActionLocate      = "Locate";
    private const string ActionPatrol      = "Patrol";
    private const string ActionAskOvertime = "Ask to Work OT";
    private const string ActionSendHome    = "Send Home";
    private const string ActionPimpEmployee = "Pimp My Employee";
    private const string ActionChangeBattery = "Change Battery";
    private const string ActionSwitchMachines = "Switch Machines";
    private const string ActionTerminate   = "Terminate";

    // Stat bars
    private VisualElement _fatigueBar;
    private VisualElement _riskBar;
    private Label _riskValue;
    private VisualElement _moraleBar;
    private VisualElement _skillBar;

    private Label _fatigueValue;
    private Label _moraleValue;
    private Label _skillValue;
    private Label _skillLevelLabel;
    private Label _statusLabel;

    // Runtime-only display data for record-based Show() path.
    // Avoids reusing (and potentially corrupting) a serialized asset-instance _employeeData.
    private EmployeeData _recordDisplayData;

    // Role displayed in the current panel (set by both Show() paths).
    private EmployeeRole _displayRole;

    // Scene object backing the currently-displayed employee (resolved from the registry by
    // GUID). Drives the shift-click "highlight + camera focus" on the avatar. Null if the
    // displayed employee has no live scene instance (e.g. the dummy EmployeeData fallback).
    private EmployeeIdentity _currentIdentity;

    private bool _isVisible = false;

    // ────────── Dragging ──────────
    private VisualElement _headerRow;
    private bool _isDragging;
    private Vector2 _pointerStart;   // pointer position (panel coords) at drag start
    private Vector2 _panelStart;     // panel top-left (panel coords) at drag start
    private Vector2? _customPosition;
    private int _capturedPointerId = -1;


    public void Init(UIDocument hudDocument)
    {
        if (hudDocument == null) return;

        var root = hudDocument.rootVisualElement;
        var panel = root?.Q<VisualElement>("employee-info-panel");
        if (panel == null)
        {
            Debug.LogError("[EmployeeInfoUI] employee-info-panel not found in HUD UXML.");
            return;
        }

        // Clean up previous event registrations if already initialized to avoid duplicate callbacks
        if (_panel != null)
        {
            if (_closeButton != null)
                _closeButton.clicked -= Hide;
            if (_headerRow != null)
                _headerRow.UnregisterCallback<PointerDownEvent>(OnHeaderPointerDown);
            if (_avatarElement != null)
                _avatarElement.UnregisterCallback<PointerDownEvent>(OnAvatarPointerDown);
            _panel.UnregisterCallback<PointerMoveEvent>(OnPanelPointerMove);
            _panel.UnregisterCallback<PointerUpEvent>(OnPanelPointerUp);
            _panel.UnregisterCallback<PointerDownEvent>(OnPanelRightClick);

            // Drop any actions dropdown from a previous Init/panel so we don't duplicate it.
            if (_actionsDropdown != null)
            {
                _actionsDropdown.RemoveFromHierarchy();
                _actionsDropdown = null;
            }
        }

        _panel = panel;
        _panel.RegisterCallback<PointerDownEvent>(OnPanelRightClick);   // right-click anywhere on the card closes it, like the trailer card
        BuildBadge();
        _panel.schedule.Execute(() => { if (_employeeData == null) return; RefreshRisk(); RefreshStatus(); }).Every(500);

        _headerRow.RegisterCallback<PointerDownEvent>(OnHeaderPointerDown);
        _panel.RegisterCallback<PointerMoveEvent>(OnPanelPointerMove);
        _panel.RegisterCallback<PointerUpEvent>(OnPanelPointerUp);
        // Shift-click the portrait → outline the employee in the world + make them the
        // camera focal point. Plain clicks on the avatar do nothing.
        _avatarElement.RegisterCallback<PointerDownEvent>(OnAvatarPointerDown);
        _actionsDropdown.RegisterValueChangedCallback(OnActionSelected);

        // Start hidden
        Hide();
    }

    private VisualElement _card, _lanyard, _growthHost, _skillsSlot;
    private Label _jobLabel;
    private PalletCard.Barcode _bars;

    /// <summary>Everything on the card, top to bottom, all between the same side margins.</summary>
    private void BuildBadge()
    {
        _card = IdBadge.Dress(_panel);
        _lanyard = _panel.Q("lanyard");

        _headerRow = IdBadge.Header("", out _jobLabel);
        _jobLabel.style.letterSpacing = 3f;   // "REACH TRUCK OPERATOR" is longer than "MANAGEMENT"
        _jobIconElement = new VisualElement { pickingMode = PickingMode.Ignore };
        var i = _jobIconElement.style;
        i.position = Position.Absolute; i.left = 8f; i.top = 8f; i.width = 34f; i.height = 34f;
        i.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);
        i.backgroundRepeat = new BackgroundRepeat(Repeat.NoRepeat, Repeat.NoRepeat);
        _headerRow.Add(_jobIconElement);
        _card.Add(_headerRow);

        _card.Add(_avatarElement = IdBadge.Photo());
        _card.Add(_nameLabel = IdBadge.Name());
        _card.Add(_idLabel = IdBadge.Number(""));

        var box = new VisualElement { pickingMode = PickingMode.Ignore };
        box.style.paddingLeft = box.style.paddingRight = IdBadge.Margin;
        box.style.flexShrink = 0f;
        _card.Add(box);

        box.Add(_roleLabel = Wrapped(12, IdBadge.Muted, 2f));
        _statusLabel = IdBadge.Text("", 16, Color.white, true);
        _statusLabel.style.backgroundColor = IdBadge.Navy;
        _statusLabel.style.whiteSpace = WhiteSpace.Normal;
        _statusLabel.style.paddingTop = _statusLabel.style.paddingBottom = 5f;
        _statusLabel.style.paddingLeft = _statusLabel.style.paddingRight = 6f;
        _statusLabel.style.marginTop = 10f; _statusLabel.style.marginBottom = 7f;
        IdBadge.Round(_statusLabel, 5f);
        box.Add(_statusLabel);

        (_fatigueBar, _fatigueValue, _) = Bar(box, "Fatigue", new Color32(212, 70, 62, 255));
        (_riskBar, _riskValue, _) = Bar(box, "Risk", new Color32(60, 160, 180, 255));
        (_moraleBar, _moraleValue, _) = Bar(box, "Morale", new Color32(66, 160, 86, 255));
        (_skillBar, _skillValue, _skillLevelLabel) = Bar(box, "Level", new Color32(226, 168, 36, 255));

        box.Add(_growthHost = new VisualElement { pickingMode = PickingMode.Ignore, style = { flexShrink = 0f, marginTop = 3f } });
        box.Add(_paceLabel = Wrapped(13, IdBadge.Ink, 6f));
        box.Add(_feelingLabel = Wrapped(12, IdBadge.Muted, 2f));

        _bars = new PalletCard.Barcode(IdBadge.Ink);
        _bars.style.flexGrow = 0f; _bars.style.flexShrink = 0f; _bars.style.height = 24f; _bars.style.marginTop = 10f;
        box.Add(_bars);

        // two buttons of the same size: Skills, Actions
        var foot = new VisualElement { pickingMode = PickingMode.Ignore, style = { flexDirection = FlexDirection.Row, marginTop = 12f, flexShrink = 0f } };
        foot.Add(_skillsSlot = new VisualElement { pickingMode = PickingMode.Ignore, style = { flexGrow = 1f, flexBasis = 0f, marginRight = 8f } });
        _actionsDropdown = new DropdownField();
        _actionsDropdown.choices = new List<string> { ActionDefault };
        _actionsDropdown.SetValueWithoutNotify(ActionDefault);
        foot.Add(_actionsDropdown);
        box.Add(foot);
        DressDropdown();

        _card.Add(_closeButton = IdBadge.CloseButton(() => { Hide(); AudioManager.Play("UIClose"); }));
        _card.RegisterCallback<GeometryChangedEvent>(_ => FitHeight());
    }

    private static Label Wrapped(int size, Color color, float marginTop)
    {
        var l = IdBadge.Text("", size, color, false);
        l.style.whiteSpace = WhiteSpace.Normal;
        l.style.marginTop = marginTop;
        return l;
    }

    /// <summary>One line: name, bar, value.</summary>
    private static (VisualElement fill, Label value, Label name) Bar(VisualElement box, string name, Color color)
    {
        var row = new VisualElement { pickingMode = PickingMode.Ignore, style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, height = 21f, flexShrink = 0f } };
        var label = IdBadge.Text(name, 13, IdBadge.Ink, false);
        label.style.width = 58f;
        label.style.unityTextAlign = TextAnchor.MiddleLeft;
        row.Add(label);
        var track = new VisualElement { pickingMode = PickingMode.Ignore, style = { flexGrow = 1f, height = 10f, backgroundColor = IdBadge.Hair, overflow = Overflow.Hidden } };
        IdBadge.Round(track, 5f);
        var fill = new VisualElement { pickingMode = PickingMode.Ignore, style = { height = Length.Percent(100f), backgroundColor = color } };
        IdBadge.Round(fill, 5f);
        track.Add(fill);
        row.Add(track);
        var value = IdBadge.Text("", 13, IdBadge.Ink, true);
        value.style.width = 58f;
        value.style.unityTextAlign = TextAnchor.MiddleRight;
        row.Add(value);
        box.Add(row);
        return (fill, value, label);
    }

    private void DressDropdown()
    {
        HudDropdownStyle.Apply(_actionsDropdown);
        var s = _actionsDropdown.style;
        s.height = s.minHeight = 28f;
        s.flexGrow = 1f; s.flexBasis = 0f;
        s.marginTop = s.marginBottom = s.marginLeft = s.marginRight = 0f;
        var text = _actionsDropdown.Q<TextElement>(className: "unity-base-popup-field__text");
        if (text == null) return;
        ReadableFont.Apply(text, bold: true, size: 14);
        text.style.marginTop = text.style.marginBottom = text.style.marginLeft = text.style.marginRight = 0f;
        text.style.paddingTop = text.style.paddingBottom = text.style.paddingLeft = text.style.paddingRight = 0f;
        var input = text.parent;
        input.style.paddingTop = input.style.paddingBottom = 0f;
        input.style.paddingLeft = 12f; input.style.paddingRight = 9f;
        input.style.minHeight = 0f;
        input.style.alignItems = Align.Center;
        var arrow = _actionsDropdown.Q(className: "unity-base-popup-field__arrow");
        if (arrow != null) arrow.style.width = arrow.style.height = 11f;
    }

    /// <summary>Somebody with a lot to tell gets a smaller photo, so the card never reaches the dock.</summary>
    private void FitHeight()
    {
        if (!PanelIsLive || _card.layout.height < 1f) return;
        float room = _panel.parent.layout.height - BuildMenuUI.BottomHudReservedHeight - IdBadge.Top - IdBadge.CardTop - 12f;
        float photo = _avatarElement.layout.height;
        float want = Mathf.Clamp(photo + room - _card.layout.height, 110f, IdBadge.PhotoHeight);
        if (Mathf.Abs(want - photo) < 1f) return;
        _avatarElement.style.height = want;
        _avatarElement.style.width = Mathf.Max(130f, want * 172f / IdBadge.PhotoHeight);
    }

    /// <summary>True when the cached card is still part of a live UI panel. A UIDocument rebuilds its whole tree (new
    /// rootVisualElement, new clones of every element) when it is re-enabled or its UXML/USS is live-reloaded mid-Play; the old
    /// card then still "exists" and Show() sets it visible, but it is drawn nowhere. Tad, 2026-11-07: clicking a worker, a pallet
    /// or a machine opened nothing - the info card, the pallet cards and the battery cards (all hosted on HudRoot) were going
    /// into a detached tree.</summary>
    private bool PanelIsLive => _panel != null && _panel.panel != null;

    private void EnsureInitialized()
    {
        if (PanelIsLive) return;
        if (_panel != null) Debug.LogWarning("[EmployeeInfoUI] The HUD document was rebuilt - re-binding the employee info card to the live tree.");

        var docs = Object.FindObjectsByType<UIDocument>();
        foreach (var doc in docs)
        {
            if (doc != null && doc.rootVisualElement != null)
            {
                var panel = doc.rootVisualElement.Q<VisualElement>("employee-info-panel");
                if (panel != null)
                {
                    Init(doc);
                    return;
                }
            }
        }
    }

    public void Show(EmployeeData data = null)
    {
        EnsureInitialized();

        if (_panel == null)
        {
            Debug.LogError("[EmployeeInfoUI] _panel is null when attempting to Show. Ensure a valid HUD UIDocument is loaded.");
            return;
        }

        if (data != null)
            _employeeData = data;

        if (_employeeData == null)
        {
            Debug.LogWarning("[EmployeeInfoUI] No EmployeeData assigned.");
            return;
        }

        _displayRole = _employeeData.role;
        _employeeData.EnsureConfigured();

        // This path is the no-record fallback; try to resolve a scene object by GUID if the
        // data carries one, otherwise shift-click highlight is simply unavailable.
        _currentIdentity = (EmployeeRegistry.Instance != null && !string.IsNullOrEmpty(_employeeData.employeeId))
            ? EmployeeRegistry.Instance.GetByGuid(_employeeData.employeeId)
            : null;

        // Opening/switching the card drops any previous focus.
        DropFocus();

        RefreshUI();

        // Start live feed for animated portrait if it's a real record or has enough data
        if (EmployeePhotoBooth.Instance != null)
        {
            // We need a record for the photo booth. If we only have EmployeeData, 
            // we can export a temporary record.
            EmployeeRecord tempRecord = _employeeData.ExportToRecord();
            EmployeePhotoBooth.Instance.StartLiveFeed(tempRecord);
            
            if (_avatarElement != null && EmployeePhotoBooth.Instance.LiveRenderTexture != null)
            {
                _avatarElement.style.backgroundImage = Background.FromRenderTexture(EmployeePhotoBooth.Instance.LiveRenderTexture);
            }
        }

        _panel.style.display = DisplayStyle.Flex;
        ApplyCustomPosition();
        if (!_isVisible) IdBadge.Swing(_panel);
        _isVisible = true;
    }

    public void Show(EmployeeRecord record)
    {
        BossCard.Close();
        EnsureInitialized();

        if (_panel == null)
        {
            Debug.LogError("[EmployeeInfoUI] _panel is null when attempting to Show. Ensure a valid HUD UIDocument is loaded.");
            return;
        }

        if (record == null)
        {
            Debug.LogWarning("[EmployeeInfoUI] EmployeeRecord is null.");
            return;
        }

        // Use a dedicated runtime instance so we never corrupt a serialized asset.
        if (_recordDisplayData == null)
            _recordDisplayData = ScriptableObject.CreateInstance<EmployeeData>();

        _displayRole = record.role;
        _recordDisplayData.ApplyRecord(record);
        _recordDisplayData.SetConfigured();

        // Resolve the live scene object so shift-click on the avatar can highlight/focus it.
        _currentIdentity = EmployeeRegistry.Instance != null
            ? EmployeeRegistry.Instance.GetByGuid(record.employeeGuid)
            : null;

        // Opening/switching the card drops any previous focus (e.g. left-clicking a different
        // employee). A subsequent shift-click re-establishes it on this one.
        DropFocus();

        // Point to the runtime instance for RefreshUI
        _employeeData = _recordDisplayData;
        RefreshUI();

        // Start live feed for animated portrait
        if (EmployeePhotoBooth.Instance != null)
        {
            EmployeePhotoBooth.Instance.StartLiveFeed(record);
            if (_avatarElement != null && EmployeePhotoBooth.Instance.LiveRenderTexture != null)
            {
                _avatarElement.style.backgroundImage = Background.FromRenderTexture(EmployeePhotoBooth.Instance.LiveRenderTexture);
            }
        }

        _panel.style.display = DisplayStyle.Flex;
        ApplyCustomPosition();
        if (!_isVisible) IdBadge.Swing(_panel);
        _isVisible = true;
    }

    // Focus (world outline + camera follow) only lives while THIS card is open and showing the
    // employee. Every (re)open and every close drops the previous focus; a shift-click on the
    // portrait (or a roster shift-click) is what re-establishes it. Guarded so we never spin up
    // a highlighter just to clear nothing.
    private void DropFocus()
    {
        if (EmployeeHighlighter.HasInstance)
            EmployeeHighlighter.Instance.Clear();
    }

    private void OnPanelRightClick(PointerDownEvent evt)
    {
        if (evt.button != 1) return;
        Hide();
        evt.StopPropagation();
    }

    public void Hide()
    {
        if (_panel == null) return;

        // Card closed by any means (red X, F2 toggle, Escape, terminate) → lose focus.
        DropFocus();

        // The photo booth live feed (animated model, camera, light, mood gestures) only
        // exists to feed this card's avatar — tear it down so it isn't left running/visible
        // at the booth's position in the world once the card is closed.
        if (EmployeePhotoBooth.Instance != null)
            EmployeePhotoBooth.Instance.StopLiveFeed();

        // Release any captured pointer before hiding panel (prevents permanent input deadlock)
        if (_isDragging && _headerRow != null && _capturedPointerId >= 0)
        {
            _panel.ReleasePointer(_capturedPointerId);
            _capturedPointerId = -1;
        }
        _isDragging = false;

        _panel.style.display = DisplayStyle.None;
        ResetCustomPosition();
        _isVisible = false;
    }

    public void Toggle(EmployeeData data = null)
    {
        if (_isVisible && data == _employeeData)
            Hide();
        else
            Show(data);
    }

    public bool IsVisible => _isVisible && PanelIsLive;   // a card in a rebuilt (detached) tree is not on screen

    /// <summary>The live employee the open card is showing (null if closed / unresolved).</summary>
    public EmployeeIdentity CurrentIdentity => _isVisible ? _currentIdentity : null;

    /// <summary>The HUD document's root (parent of the info card) - EmployeeWorldBanners adds its floating banners here.</summary>
    public VisualElement HudRoot
    {
        get
        {
            EnsureInitialized();   // never hand out the root of a rebuilt (detached) HUD tree
            return PanelIsLive ? _panel.parent : null;
        }
    }

    /// <summary>The role icon the card shows in its header (null when the library has none for that role).</summary>
    public Sprite GetRoleIcon(EmployeeRole role) => _roleIconLibrary != null ? _roleIconLibrary.GetIcon(role) : null;

    // ────────── Highlight / focus ──────────

    /// <summary>Shift-click the portrait → outline this employee in the world and make the
    /// camera focus on them. Plain (non-shift) clicks are ignored.</summary>
    private void OnAvatarPointerDown(PointerDownEvent evt)
    {
        if (!evt.shiftKey) return;
        if (_currentIdentity == null) return;

        EmployeeHighlighter.Instance.FocusAndHighlight(_currentIdentity);
        evt.StopPropagation();
    }

    /// <summary>Rebuilds the dropdown's choices for the currently displayed employee: Locate + Patrol +
    /// Terminate are universal, plus one role-specific assignment (Drive Reach / Drive
    /// Dockstalker / Order Selection) if EmployeeRoleExtensions.RoleSpecificAssignment returns
    /// one for _displayRole.</summary>
    private void RefreshActionsDropdown()
    {
        if (_actionsDropdown == null) return;

        var choices = new List<string> { ActionDefault, ActionLocate, ActionPatrol };
        var roleAssignment = _displayRole.RoleSpecificAssignment();
        if (roleAssignment.HasValue)
            choices.Add(roleAssignment.Value.DisplayName());
        // Only while driving a machine (reach truck, dock stocker, or a selector riding a pallet jack).
        var driven = EquipmentBatteryPanels.BatteryOf(_currentIdentity);
        if (driven != null && driven.CanChangeBattery) choices.Add(ActionChangeBattery);
        if (driven != null && driven.CanSwitchMachines) choices.Add(ActionSwitchMachines);
        choices.Add(AccidentService.ActionCoffee);
        choices.Add(AccidentService.ActionLieDown);
        choices.Add(ActionAskOvertime);
        choices.Add(ActionSendHome);
        choices.Add(JobTalkService.ActionRaise);
        if (SurveyService.WhyNoTalk(_currentIdentity) == null) choices.Add(SurveyService.ActionTalk);
        SupervisorTalks.AddActions(_currentIdentity, choices);
        choices.Add(ActionPimpEmployee);
        choices.Add(ActionTerminate);

        _actionsDropdown.choices = choices;
        _actionsDropdown.SetValueWithoutNotify(ActionDefault);
    }

    /// <summary>Actions dropdown handler. Terminate runs the full HR/termination process and,
    /// because the person no longer works here, closes this info card. Every other action
    /// routes to EmployeeAssignmentService or EmployeeHighlighter and does NOT close the card.</summary>
    private void OnActionSelected(ChangeEvent<string> evt)
    {
        string selected = evt.newValue;

        // Reset the dropdown straight away so it never sticks on the chosen action.
        _actionsDropdown?.SetValueWithoutNotify(ActionDefault);

        if (selected == ActionDefault) return;

        var id = _currentIdentity;
        if (id == null || id.Record == null) return;

        if (selected == ActionLocate)
        {
            EmployeeHighlighter.Instance.FocusAndHighlight(id);
            return;
        }

        if (selected == ActionTerminate)
        {
            EmployeeTerminationService.Terminate(id);
            Hide(); // Terminated → they're gone from the company, so close the card.
            return;
        }

        if (selected == ActionPatrol)
        {
            EmployeeAssignmentService.Assign(id, EmployeeAssignment.Patrol);
            return;
        }

        if (selected == ActionChangeBattery)
        {
            var driven = EquipmentBatteryPanels.BatteryOf(id);
            if (driven != null && driven.CanChangeBattery) driven.RequestChangeBattery();
            else UIToast.Show("That battery can't be changed right now.");
            RefreshActionsDropdown();
            return;
        }

        if (selected == ActionSwitchMachines)
        {
            var driven = EquipmentBatteryPanels.BatteryOf(id);
            if (driven != null && driven.CanSwitchMachines) driven.RequestSwitchMachines();   // no machine free -> a speech bubble says so
            RefreshActionsDropdown();
            return;
        }

        if (AccidentService.TryAction(selected, id) || JobTalkService.TryAction(selected, id) || SurveyService.TryAction(selected, id) || SupervisorTalks.TryAction(selected, id)) return;

        if (selected == ActionAskOvertime)
        {
            EmployeeOvertimeService.AskToWorkOvertime(id);
            return;
        }

        if (selected == ActionSendHome)
        {
            EmployeeOvertimeService.SendHome(id);
            return;
        }

        if (selected == ActionPimpEmployee)
        {
            // AODPanel lives on the TopBar document (see TopBarUI.Init) — reused here rather than
            // duplicating the panel, so "browse the library" and "edit this employee" share the
            // exact same UI/rendering machinery.
            var topBar = UnityEngine.Object.FindAnyObjectByType<TopBarUI>();
            topBar?.AODPanel?.ShowForEmployee(id);
            Hide(); // AOD now covers the whole screen anyway — no point leaving this card open behind it
            return;
        }

        var roleAssignment = _displayRole.RoleSpecificAssignment();
        if (roleAssignment.HasValue && selected == roleAssignment.Value.DisplayName())
            EmployeeAssignmentService.Assign(id, roleAssignment.Value);
    }

    // ────────── Dragging ──────────

    /// <summary>Clean up registered callbacks when the component is disabled.</summary>
    private void OnDisable()
    {
        if (_headerRow != null)
            _headerRow.UnregisterCallback<PointerDownEvent>(OnHeaderPointerDown);

        if (_avatarElement != null)
            _avatarElement.UnregisterCallback<PointerDownEvent>(OnAvatarPointerDown);

        if (_panel != null)
        {
            _panel.UnregisterCallback<PointerMoveEvent>(OnPanelPointerMove);
            _panel.UnregisterCallback<PointerUpEvent>(OnPanelPointerUp);
        }
    }

    private void OnHeaderPointerDown(PointerDownEvent evt)
    {
        // Ignore clicks on the close button or its child text label
        if (IsCloseButtonOrChild(evt.target as VisualElement))
            return;

        if (_panel == null) return;
        _isDragging = true;
        _capturedPointerId = evt.pointerId;

        // evt.position is ALREADY in panel (root) coordinates — the same space as worldBound.
        // Do NOT call LocalToWorld on it; that would double-transform and break the drag.
        _pointerStart = (Vector2)evt.position;
        _panelStart = _panel.layout.position;

        // Switch to absolute positioning seeded at the panel's current on-screen position,
        // so style.left/top are interpreted as panel-space coordinates, not USS-layout offsets.
        _panel.style.position = Position.Absolute;

        // CRITICAL: the UXML inline style pins the panel with `bottom: 130px` (and `left`).
        // If we only set `top`, both `top` and `bottom` are active with no fixed height,
        // so the layout engine STRETCHES the panel vertically (top moves, bottom stays pinned).
        // Clear bottom/right so left+top are the sole position drivers during/after drag.
        _panel.style.bottom = StyleKeyword.Auto;
        _panel.style.right = StyleKeyword.Auto;

        _panel.style.left = _panelStart.x;
        _panel.style.top = _panelStart.y;
        _customPosition = _panelStart;

        _panel.CapturePointer(evt.pointerId);
    }

    private bool IsCloseButtonOrChild(VisualElement target)
    {
        while (target != null)
        {
            if (target == _closeButton)
                return true;
            target = target.parent;
        }
        return false;
    }

    private void OnPanelPointerMove(PointerMoveEvent evt)
    {
        if (!_isDragging || _panel == null) return;

        // evt.position is in panel (root) coordinates — same space as _pointerStart/_panelStart.
        // Move the panel by the same delta the pointer moved. No coordinate conversion needed.
        Vector2 delta = (Vector2)evt.position - _pointerStart;
        Vector2 newPos = _panelStart + delta;

        // Clamp against the root visual tree's logical size (the panel's own coordinate space),
        // NOT Screen.width/height which can differ under PanelSettings scaling.
        VisualElement root = _panel.panel != null ? _panel.panel.visualTree : _panel.parent;
        float boundsW = root != null ? root.layout.width : Screen.width;
        float boundsH = root != null ? root.layout.height : Screen.height;

        float panelW = _panel.layout.width;
        float panelH = _panel.layout.height;
        float maxX = Mathf.Max(0f, boundsW - panelW);
        float maxY = Mathf.Max(0f, boundsH - panelH);

        newPos.x = Mathf.Clamp(newPos.x, 0f, maxX);
        newPos.y = Mathf.Clamp(newPos.y, 0f, maxY);

        if (delta.sqrMagnitude > 16f) _lanyard.style.display = DisplayStyle.None;   // taken off its strap
        _panel.style.left = newPos.x;
        _panel.style.top = newPos.y;
        _customPosition = newPos;
    }

    private void OnPanelPointerUp(PointerUpEvent evt)
    {
        if (!_isDragging) return;
        _isDragging = false;

        if (_panel != null && _panel.HasPointerCapture(evt.pointerId))
        {
            _panel.ReleasePointer(evt.pointerId);
            _capturedPointerId = -1;
        }
    }

    private void ApplyCustomPosition()
    {
        if (_customPosition.HasValue)
        {
            // Restore a previously dragged-to position: top/left drive it, bottom/right cleared
            // (mirrors the setup in OnHeaderPointerDown to avoid vertical stretching).
            _panel.style.position = Position.Absolute;
            _panel.style.bottom = StyleKeyword.Auto;
            _panel.style.right = StyleKeyword.Auto;
            _panel.style.left = _customPosition.Value.x;
            _panel.style.top = _customPosition.Value.y;
        }
    }

    /// <summary>Back on its strap under the top bar.</summary>
    private void ResetCustomPosition()
    {
        _customPosition = null;
        _panel.style.position = Position.Absolute;
        _panel.style.bottom = _panel.style.right = StyleKeyword.Auto;
        _panel.style.left = IdBadge.Left;
        _panel.style.top = IdBadge.Top;
        if (_lanyard != null) _lanyard.style.display = DisplayStyle.Flex;
    }

    private void RefreshUI()
    {
        if (_employeeData == null) return;

        if (_nameLabel != null)
            IdBadge.SetName(_nameLabel, _employeeData.employeeName ?? "");

        if (_idLabel != null)
            _idLabel.text = $"BADGE #  {_employeeData.employeeId}";
        if (_bars != null) _bars.Code = _employeeData.employeeId ?? "";

        if (_avatarElement != null && _employeeData.avatarSprite != null)
            _avatarElement.style.backgroundImage = new StyleBackground(_employeeData.avatarSprite);

        // ── Role icon (left frame) ─────────────────────────────────────    
        if (_jobIconElement != null && _roleIconLibrary != null)
        {
            var sprite = _roleIconLibrary.GetIcon(_displayRole);
            if (sprite != null)
            {
                _jobIconElement.style.backgroundImage = new StyleBackground(sprite);
                _jobIconElement.style.display = DisplayStyle.Flex;
            }
            else
            {
                _jobIconElement.style.display = DisplayStyle.None;
            }
        }

        SetBar(_fatigueBar, _fatigueValue, _employeeData.fatigue, "{0:F0}%");
        SetBar(_moraleBar, _moraleValue, _employeeData.morale, "{0:F0}%");
        _shownGrowth = null;
        RefreshRisk();
        RefreshStatus();
        RefreshRoleAndPace();
        RefreshActionsDropdown();
    }

    private Label _roleLabel, _paceLabel, _feelingLabel;
    // the HUD's own green and red are too pale on the card
    private static readonly Color Good = new Color32(34, 116, 56, 255), Bad = new Color32(184, 46, 36, 255);

    // Level, experience, what they have learned and the way into the skill window (2026-12-25). Rebuilt only when something changed.
    private string _shownGrowth;
    private void RefreshGrowth()
    {
        var r = _currentIdentity != null ? _currentIdentity.Record : null;
        if (r == null || _panel == null || _skillLevelLabel == null) return;
        string now = $"{r.employeeGuid} {r.skillLevel} {GrowthService.XpShort(r)} {SkillBook.Spent(r.growth)} {r.growth.skills.Count} {TraitUI.Key(r)}";
        if (now == _shownGrowth) return;
        _shownGrowth = now;
        SetBar(_skillBar, _skillValue, GrowthService.Progress(r) * 100f, "{0:F0}%");
        if (_skillValue != null) _skillValue.text = GrowthService.XpShort(r);
        _skillLevelLabel.text = $"Level {r.skillLevel}";
        _growthHost.Clear();
        var tiles = SkillTreeUI.Learned(r, 26f);   // skills, then traits, in one row
        foreach (var t in new List<VisualElement>(TraitUI.Row(r, 26f).Children())) tiles.Add(t);
        tiles.style.justifyContent = Justify.Center;
        if (tiles.childCount > 0) _growthHost.Add(tiles);
        _skillsSlot.Clear();
        var skills = IdBadge.Button(SkillTreeUI.ButtonText(r), () => SkillTreeUI.Open(r));
        ReadableFont.Apply(skills, bold: true, size: 13);
        _skillsSlot.Add(skills);
    }

    /// <summary>The RISK bar moves while the card is open (the others are read when it opens).</summary>
    private void RefreshRisk()
    {
        RefreshGrowth();
        if (_riskBar == null || _panel == null) return;
        var r = _currentIdentity != null ? _currentIdentity.Record : null;
        float risk = r != null ? r.accidentRisk : 0f;
        SetBar(_riskBar, _riskValue, risk, "{0:F0}%");
        var c = AccidentService.RiskColor(risk);
        _riskBar.style.backgroundColor = c;
    }

    private void RefreshRoleAndPace()
    {
        var record = _currentIdentity != null ? _currentIdentity.Record : _employeeData != null ? _employeeData.ExportToRecord() : null;
        if (_jobLabel != null) _jobLabel.text = _displayRole.DisplayName().ToUpperInvariant();
        if (_roleLabel != null)
        {
            var lines = new List<string>();
            string care = AccidentService.CareTag(record);
            if (care != null) lines.Add($"<color=#{ColorUtility.ToHtmlStringRGB(care == "Careless" ? Bad : Good)}>{care}</color>");
            if (_displayRole == EmployeeRole.Security) lines.Add(GuardPatrolRules.Name(GuardPatrolRules.Style(record)));
            if (SupervisorService.TraitsOf(record) is { } lead)
            {
                lines.Add(SupervisorRules.Describe(lead));
                if (lead.focus != LeadFocus.Everything) lines.Add("Focus: " + CoachRules.Name(lead.focus));
            }
            lines.RemoveAll(string.IsNullOrEmpty);
            _roleLabel.text = string.Join("\n", lines);
            _roleLabel.style.display = lines.Count > 0 ? DisplayStyle.Flex : DisplayStyle.None;
        }
        if (_feelingLabel != null)
        {
            string why = EmployeeFeelings.Describe(_currentIdentity != null ? _currentIdentity.Record : null);
            if (why != null && _currentIdentity != null) why += $"\nCrew: {HrRules.LikedWord(HrService.Liked(_currentIdentity.Record)).ToLowerInvariant()}";
            _feelingLabel.text = why ?? "";
            _feelingLabel.style.display = why != null ? DisplayStyle.Flex : DisplayStyle.None;
        }
        if (_paceLabel == null) return;
        string pace = record != null ? WorkPace.Describe(record) : null;
        _paceLabel.text = pace ?? "";
        _paceLabel.style.display = pace != null ? DisplayStyle.Flex : DisplayStyle.None;
        if (pace != null) _paceLabel.style.color = WorkPace.For(record) < 1f ? Bad : Good;
    }

    private void RefreshStatus()
    {
        if (_statusLabel == null) return;

        // If we have a live scene object, use its record for the most accurate current state.
        // Otherwise fallback to the display data's record if possible.
        var record = _currentIdentity != null ? _currentIdentity.Record : _employeeData.ExportToRecord();
        if (record == null)
        {
            _statusLabel.text = "OFF-DUTY";
            return;
        }

        string statusText = "";

        // Check for suspension/termination first as they override current tasks.
        if (record.status == EmploymentStatus.Suspended || record.status == EmploymentStatus.Terminated)
        {
            statusText = "Being walked out boohoo!";
        }
        else if ((statusText = BreakService.Describe(_currentIdentity) ?? ShiftDutyService.Describe(_currentIdentity) ?? CrewStage.Describe(_currentIdentity) ?? HrService.Describe(_currentIdentity)) == null)
        {
            statusText = record.currentAssignment switch
            {
                EmployeeAssignment.ReceiveInbound   => "Receiving inbound",
                EmployeeAssignment.DriveDockstalker => "Operating DS",
                EmployeeAssignment.DriveReach       => "Operating RT",
                EmployeeAssignment.Patrol           => "Patrolling",
                EmployeeAssignment.OrderSelection   => "Selecting orders",
                EmployeeAssignment.GuardShack       => "Working the guard shack",
                _                                   => record.currentAssignment.ToString()
            };
        }

        _statusLabel.text = statusText;
    }

    private void SetBar(VisualElement bar, Label valueLabel, float pct, string format)
    {
        if (bar != null)
            bar.style.width = Length.Percent(Mathf.Clamp(pct, 0f, 100f));

        if (valueLabel != null)
            valueLabel.text = string.Format(format, pct);
    }
}
