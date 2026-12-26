using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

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
    private const string ActionDefault     = "Actions...";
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
    private VisualElement _riskBar, _riskSwatch;
    private Label _riskValue, _riskName;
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

    // ────────── Resizing ──────────
    private Button _scaleBtn;
    private ResizableWindow _resizeWindow;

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
        _closeButton = _panel.Q<Button>("employee-close-btn");
        _nameLabel = _panel.Q<Label>("employee-name");
        _idLabel = _panel.Q<Label>("employee-id");
        _avatarElement = _panel.Q<VisualElement>("employee-avatar");
        _jobIconElement = _panel.Q<VisualElement>("employee-job-icon");

        _fatigueBar = _panel.Q<VisualElement>("fatigue-bar-fill");
        _riskBar = _panel.Q<VisualElement>("risk-bar-fill");
        _riskSwatch = _panel.Q<VisualElement>("risk-swatch");
        _riskName = _panel.Q<Label>("risk-name");
        _riskValue = _panel.Q<Label>("risk-value");
        _panel.schedule.Execute(() => { if (_employeeData == null) return; RefreshRisk(); RefreshStatus(); }).Every(500);
        _moraleBar = _panel.Q<VisualElement>("morale-bar-fill");
        _skillBar = _panel.Q<VisualElement>("skill-bar-fill");

        _fatigueValue = _panel.Q<Label>("fatigue-value");
        _moraleValue = _panel.Q<Label>("morale-value");
        _skillValue = _panel.Q<Label>("skill-value");
        _skillLevelLabel = _panel.Q<Label>("skill-level");
        _statusLabel = _panel.Q<Label>("employee-status");
        BuildExtraLines();

        // Add scale button for resize/maximize
        if (_closeButton != null && _headerRow != null)
        {
            _scaleBtn = new Button { text = string.Empty };
            RuntimeTooltip.Attach(_scaleBtn, "Resize window (normal / large / fill screen)");
            _scaleBtn.style.width = 28; _scaleBtn.style.height = 28;
            _scaleBtn.style.marginRight = 6;
            ResizableWindow.AddStackedSquaresGlyph(_scaleBtn, 28f, new Color(0xCF / 255f, 0xE2 / 255f, 0xF0 / 255f, 1f), isFilled: false);
            _scaleBtn.RegisterCallback<PointerEnterEvent>(_ =>
                _scaleBtn.style.backgroundColor = new StyleColor(new Color(0.35f, 0.55f, 0.95f, 0.35f)));
            _scaleBtn.RegisterCallback<PointerLeaveEvent>(_ =>
                _scaleBtn.style.backgroundColor = new StyleColor(Color.clear));
            // Insert before close button
            _headerRow.Insert(_headerRow.childCount - 1, _scaleBtn);
        }

        if (_closeButton != null)
        {
            _closeButton.clicked += Hide;
            _closeButton.clicked += () => AudioManager.Play("UIClose");

            // Red hover effect on close button
            _closeButton.RegisterCallback<PointerEnterEvent>(_ =>
            {
                _closeButton.style.backgroundColor = new StyleColor(new Color(0xE6 / 255f, 0x50 / 255f, 0x50 / 255f, 0.3f));
                _closeButton.style.color = new StyleColor(Color.white);
            });
            _closeButton.RegisterCallback<PointerLeaveEvent>(_ =>
            {
                _closeButton.style.backgroundColor = new StyleColor(new Color(1f, 1f, 1f, 0.06f));
                _closeButton.style.color = new StyleColor(new Color(0x8A / 255f, 0xAA / 255f, 0xBB / 255f, 1f));
            });
        }

        // Setup resizable window
        if (_panel != null)
        {
            _resizeWindow = new ResizableWindow(_panel, minW: 300f, minH: 250f, grip: 6f, titleInset: 36f, allowVerticalResize: true);
            if (_scaleBtn != null)
            {
                _scaleBtn.clicked += () =>
                {
                    _resizeWindow.CycleScale();
                    _resizeWindow.UpdateScaleButtonIcon(_scaleBtn, 28f, new Color(0xCF / 255f, 0xE2 / 255f, 0xF0 / 255f, 1f));
                    AudioManager.Play(_resizeWindow.IsFilled ? "UIMax" : "UIMin");
                };
            }
        }

        // ────────── Dragging Setup ──────────
        if (_panel.childCount > 0)
        {
            _headerRow = _panel.ElementAt(0);  // header row is first child
            _headerRow.RegisterCallback<PointerDownEvent>(OnHeaderPointerDown);
            _panel.RegisterCallback<PointerMoveEvent>(OnPanelPointerMove);
            _panel.RegisterCallback<PointerUpEvent>(OnPanelPointerUp);
        }

        // Shift-click the portrait → outline the employee in the world + make them the
        // camera focal point. Plain clicks on the avatar do nothing (so it never fights drag).
        if (_avatarElement != null)
            _avatarElement.RegisterCallback<PointerDownEvent>(OnAvatarPointerDown);

        // Actions dropdown. Choices depend on the displayed employee's role, so the real list
        // is populated per-Show() by RefreshActionsDropdown — this is just a placeholder until
        // then. Appended to the bottom of the card.
        _actionsDropdown = new DropdownField { name = "employee-actions" };
        _actionsDropdown.choices = new List<string> { ActionDefault };
        _actionsDropdown.SetValueWithoutNotify(ActionDefault);
        
        // Styling is largely handled by HUD.uss (#employee-actions), but we set
        // structural margins here to ensure consistency with the appended panel flow.
        _actionsDropdown.style.marginTop    = 20;
        _actionsDropdown.style.marginLeft   = 2;
        _actionsDropdown.style.marginRight  = 2;

        _actionsDropdown.RegisterValueChangedCallback(OnActionSelected);
        _panel.Add(_actionsDropdown);

        // Start hidden
        Hide();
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
        _panel.pickingMode = PickingMode.Position;
        ApplyCustomPosition();
        _isVisible = true;
    }

    public void Show(EmployeeRecord record)
    {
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
        _panel.pickingMode = PickingMode.Position;
        ApplyCustomPosition();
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
        _panel.pickingMode = PickingMode.Ignore;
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
        _panelStart = _panel.worldBound.position;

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

    // Default docking from HUD.uxml inline style on #employee-info-panel.
    private const float DefaultLeft = 476f;   // beside the side dock
    private const float DefaultBottom = 130f;

    private void ResetCustomPosition()
    {
        _customPosition = null;
        // Explicitly restore the original UXML docking (position: absolute; bottom: 130px;
        // left: 476px). We cannot rely on StyleKeyword.Null here: the defaults were authored
        // as INLINE styles in UXML, so clearing our runtime inline overrides to Null would
        // drop them to `auto` (collapsing the panel to the top-left corner) rather than
        // reverting to 130px/476px. Restoring the values explicitly is the robust fix.
        _panel.style.position = Position.Absolute;
        _panel.style.top = StyleKeyword.Auto;
        _panel.style.right = StyleKeyword.Auto;
        _panel.style.left = DefaultLeft;
        _panel.style.bottom = DefaultBottom;
    }

    private void RefreshUI()
    {
        if (_employeeData == null) return;

        if (_nameLabel != null)
            _nameLabel.text = _employeeData.employeeName.ToUpper();

        if (_idLabel != null)
            _idLabel.text = $"EMPLOYEE ID: {_employeeData.employeeId}";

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

        SetBar(_fatigueBar, _fatigueValue, _employeeData.fatigue, "~{0:F0}%");
        SetBar(_moraleBar, _moraleValue, _employeeData.morale, "~{0:F0}%");
        _shownGrowth = null;
        RefreshRisk();
        RefreshStatus();
        RefreshRoleAndPace();
        RefreshActionsDropdown();
        ApplyReadableFonts();   // the Actions dropdown is rebuilt above: its text gets the readable face too
    }

    // ── Role line (under the ID, above the picture) and work-pace line (bottom), 2026-12-16 ───────────────
    private Label _roleLabel, _paceLabel, _feelingLabel;

    private void BuildExtraLines()
    {
        if (_panel == null) return;
        _roleLabel = _panel.Q<Label>("employee-role");
        if (_roleLabel == null && _idLabel != null && _idLabel.parent != null)
        {
            _roleLabel = new Label { name = "employee-role" };
            _roleLabel.style.color = new Color(0.86f, 0.90f, 0.95f);
            _roleLabel.style.unityTextAlign = TextAnchor.UpperLeft;
            _roleLabel.style.marginTop = 1f;
            _roleLabel.pickingMode = PickingMode.Ignore;
            _idLabel.parent.Insert(_idLabel.parent.IndexOf(_idLabel) + 1, _roleLabel);
        }
        _paceLabel = _panel.Q<Label>("employee-pace");
        if (_paceLabel == null && _statusLabel != null && _statusLabel.parent != null)
        {
            _paceLabel = new Label { name = "employee-pace" };
            _paceLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
            _paceLabel.style.whiteSpace = WhiteSpace.Normal;
            _paceLabel.style.marginTop = 2f;
            _paceLabel.pickingMode = PickingMode.Ignore;
            _statusLabel.parent.Insert(_statusLabel.parent.IndexOf(_statusLabel) + 1, _paceLabel);
        }
        _feelingLabel = _panel.Q<Label>("employee-feeling");
        if (_feelingLabel == null && _paceLabel != null)
        {
            _feelingLabel = new Label { name = "employee-feeling" };
            _feelingLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
            _feelingLabel.style.whiteSpace = WhiteSpace.Normal;
            _feelingLabel.style.marginTop = 2f;
            _feelingLabel.style.color = new Color(0.86f, 0.90f, 0.95f);
            _feelingLabel.pickingMode = PickingMode.Ignore;
            _paceLabel.parent.Insert(_paceLabel.parent.IndexOf(_paceLabel) + 1, _feelingLabel);
        }
        ApplyReadableFonts();
    }

    /// <summary>Work Sans on the whole card (Lilita One is hard to read): name bold, the rest semibold.</summary>
    private void ApplyReadableFonts()
    {
        if (_panel == null) return;
        ReadableFont.ApplyAll(_panel);
        if (_closeButton != null) _closeButton.style.unityFontStyleAndWeight = FontStyle.Bold;
        ReadableFont.Apply(_nameLabel, bold: true, size: 19);
        ReadableFont.Apply(_idLabel, size: 13);
        ReadableFont.Apply(_roleLabel, size: 14);
        // Header (Mr Savage, 2026-12-16): name, ID and role centred over the text column, the ID tucked right under the name.
        foreach (var l in new[] { _nameLabel, _idLabel, _roleLabel })
        {
            if (l == null) continue;
            l.style.unityTextAlign = TextAnchor.UpperCenter;
            l.style.paddingTop = l.style.paddingBottom = 0f;
            l.style.marginTop = l.style.marginBottom = 0f;
        }
        if (_idLabel != null) _idLabel.style.marginTop = 1f;
        if (_roleLabel != null) _roleLabel.style.marginTop = 3f;
        // 25% bigger (2026-12-16): the bar values, LVL, the task line and the work pace. Whole pixel sizes; the text is SDF, so any size is crisp.
        foreach (var v in new[] { _fatigueValue, _riskValue, _moraleValue, _skillValue })
        {
            if (v == null) continue;
            ReadableFont.Apply(v, size: 15);
            v.style.width = 52f;
        }
        ReadableFont.Apply(_skillLevelLabel, bold: true, size: 28);
        ReadableFont.Apply(_statusLabel, size: 20);
        ReadableFont.Apply(_paceLabel, size: 18);
        ReadableFont.Apply(_feelingLabel, size: 14);
        HudDropdownStyle.Apply(_actionsDropdown);
    }

    // Level, experience, what they have learned and the way into the skill window (2026-12-25). Rebuilt only when something changed.
    private VisualElement _growthBox;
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
        _skillLevelLabel.text = $"LVL {r.skillLevel}";
        _growthBox?.RemoveFromHierarchy();
        _growthBox = new VisualElement { style = { flexShrink = 0f, paddingLeft = 6f, paddingRight = 6f } };
        if (r.growth.skills.Count > 0) { var l = SkillTreeUI.Learned(r, 26f); l.style.justifyContent = Justify.Center; _growthBox.Add(l); }
        var who = TraitUI.Row(r, 26f); who.style.justifyContent = Justify.Center; _growthBox.Add(who);
        _growthBox.Add(SkillTreeUI.OpenButton(r));
        _skillLevelLabel.parent.Insert(_skillLevelLabel.parent.IndexOf(_skillLevelLabel) + 1, _growthBox);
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
        if (_riskValue != null) _riskValue.style.color = c;
        if (_riskName != null) _riskName.style.color = c;
        if (_riskSwatch != null) _riskSwatch.style.backgroundColor = c;
    }

    private void RefreshRoleAndPace()
    {
        var record = _currentIdentity != null ? _currentIdentity.Record : _employeeData != null ? _employeeData.ExportToRecord() : null;
        if (_roleLabel != null) _roleLabel.text = _displayRole.DisplayName() + AccidentService.CareSuffix(record) + (_displayRole == EmployeeRole.Security ? "  ·  " + GuardPatrolRules.Name(GuardPatrolRules.Style(record)) : "") + (SupervisorService.TraitsOf(record) is { } lead ? "\n" + SupervisorRules.Describe(lead) + (lead.focus != LeadFocus.Everything ? "\nFocus: " + CoachRules.Name(lead.focus) : "") : "");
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
        if (pace != null) _paceLabel.style.color = WorkPace.For(record) < 1f ? EmployeeMorale.DownColor : EmployeeMorale.UpColor;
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
