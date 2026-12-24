using UnityEngine;
using UnityEngine.UIElements;
using K = StaffUIKit;

/// <summary>
/// The "how many hours?" prompt for Ask to Work OT (Tad, 2026-12-10): a card in the middle of the screen with three big
/// choices (2 / 4 / 6 hours). Each choice shows what it costs before you click: the morale change, until when, and the chance
/// they refuse. Its own UIDocument above the HUD, built like <see cref="ConfirmationModal"/>; the rules live in
/// <see cref="EmployeeOvertimeService"/>.
/// </summary>
public class OvertimeAskModal : MonoBehaviour
{
    private static OvertimeAskModal s_instance;

    private UIDocument _doc;
    private VisualElement _scrim;
    private Label _title, _sub, _traitLine;
    private VisualElement _choices;
    private EmployeeIdentity _who;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (s_instance != null) return;
        foreach (var orphan in Resources.FindObjectsOfTypeAll<OvertimeAskModal>())
            if (orphan != null) DestroyImmediate(orphan.gameObject);
        var go = new GameObject("[OvertimeAskModal]") { hideFlags = HideFlags.HideInHierarchy };
        go.SetActive(false);   // configure the document before it first draws (see CLAUDE.md, second UIDocument rules)
        DontDestroyOnLoad(go);
        s_instance = go.AddComponent<OvertimeAskModal>();
        s_instance._doc = go.AddComponent<UIDocument>();
        s_instance._doc.panelSettings = SharedPanelSettings.Find();
        s_instance._doc.sortingOrder = UILayers.WindowAboveHud + 8f;
        go.SetActive(true);
        s_instance.Build();
    }

    private void OnDestroy() { if (s_instance == this) s_instance = null; }

    public static bool IsOpen => s_instance != null && s_instance._scrim != null && s_instance._scrim.style.display == DisplayStyle.Flex;

    public static void Show(EmployeeIdentity who)
    {
        if (who?.Record == null) return;
        if (s_instance == null) Bootstrap();
        if (s_instance == null) return;
        if (s_instance._doc.panelSettings == null) s_instance._doc.panelSettings = SharedPanelSettings.Find();
        if (s_instance._scrim == null) s_instance.Build();
        if (s_instance._scrim == null) return;
        s_instance._who = who;
        s_instance.Fill();
        s_instance._scrim.style.display = DisplayStyle.Flex;
        if (AudioManager.Has("UI_Open")) AudioManager.Play("UI_Open");
    }

    private void Hide()
    {
        if (_scrim != null) _scrim.style.display = DisplayStyle.None;
        _who = null;
    }

    private void Update()
    {
        if (!IsOpen) return;
        var kb = UnityEngine.InputSystem.Keyboard.current;
        if (kb != null && kb.escapeKey.wasPressedThisFrame) Hide();
    }

    private void Build()
    {
        var root = _doc != null ? _doc.rootVisualElement : null;
        if (root == null) return;
        root.style.position = Position.Absolute;
        root.style.left = root.style.top = root.style.right = root.style.bottom = 0;
        root.pickingMode = PickingMode.Ignore;

        _scrim = new VisualElement();
        _scrim.style.position = Position.Absolute;
        _scrim.style.left = _scrim.style.top = _scrim.style.right = _scrim.style.bottom = 0;
        _scrim.style.backgroundColor = new Color(0f, 0f, 0f, 0.5f);
        _scrim.style.alignItems = Align.Center;
        _scrim.style.justifyContent = Justify.Center;
        _scrim.style.display = DisplayStyle.None;
        _scrim.RegisterCallback<PointerDownEvent>(evt => { if (evt.target == _scrim) Hide(); });
        root.Add(_scrim);

        var card = new VisualElement();
        card.style.width = 640;
        card.style.backgroundColor = K.Bg;
        K.Box(card, K.Orange, 3, 14);
        K.Pad(card, 22, 26);
        _scrim.Add(card);

        _title = K.Text("", 28, K.Title, true);
        _title.style.whiteSpace = WhiteSpace.Normal;
        card.Add(_title);
        _sub = K.Text("", 16, K.Subtle);
        _sub.style.marginTop = 6;
        _sub.style.whiteSpace = WhiteSpace.Normal;
        card.Add(_sub);
        _traitLine = K.Text("", 16, K.Subtle, true);
        _traitLine.style.marginTop = 8;
        _traitLine.style.whiteSpace = WhiteSpace.Normal;
        card.Add(_traitLine);

        _choices = new VisualElement();
        _choices.style.flexDirection = FlexDirection.Row;
        _choices.style.marginTop = 18;
        card.Add(_choices);

        var foot = new VisualElement();
        foot.style.flexDirection = FlexDirection.Row;
        foot.style.justifyContent = Justify.FlexEnd;
        foot.style.marginTop = 18;
        foot.Add(K.Ghost("NEVER MIND", Hide));
        card.Add(foot);
    }

    private void Fill()
    {
        var r = _who.Record;
        long now = GameWeek.NowMinute;
        long from = EmployeeOvertimeService.OvertimeStart(r, now);
        bool onShift = from > now;
        _title.text = $"Ask {r.employeeName} to work overtime?";
        _sub.text = onShift
            ? $"Their shift ends at {GameWeek.Clock((int)(from % 1440))}. Overtime runs on from there and pays 1.5x. Morale now {r.morale:0}."
            : $"They are not on the clock: overtime starts now and pays 1.5x. Morale now {r.morale:0}.";

        int attitude = EmployeeTraits.OvertimeAttitude(r);
        _traitLine.text = attitude > 0 ? "LOVES OVERTIME: happy to stay a couple of hours."
                        : attitude < 0 ? "HATES OVERTIME: takes it hard and may refuse and go home."
                        : r.morale < EmployeeOvertimeService.RefuseAnywayBelow ? "Worn down: may refuse and go home."
                        : "No strong feelings about overtime.";
        _traitLine.style.color = attitude > 0 ? K.Good : attitude < 0 || r.morale < EmployeeOvertimeService.RefuseAnywayBelow ? K.Bad : K.Subtle;

        // With a supervisor on shift it is said in person, and who that is matters (2026-12-24).
        var boss = SupervisorTalks.CanTalkTo(_who) && (!onShift || from - now > SupervisorTalkRules.BeforeShiftEnd) ? SupervisorTalks.WhoGoes(_who) : null;
        if (boss != null)
        {
            var o = SupervisorService.Opinion(r, boss.Record);
            if (attitude < 0) _traitLine.text = "HATES OVERTIME: takes it hard.";
            else if (attitude == 0 && r.morale < EmployeeOvertimeService.RefuseAnywayBelow) _traitLine.text = "Worn down: not in the mood for this.";
            _sub.text += $"\n{boss.Record.employeeName} will ask them ({SupervisorRules.Describe(SupervisorService.TraitsOf(boss.Record))}). About {boss.Record.employeeName}: {SupervisorRules.OpinionWord(o.respect, o.fear).ToLowerInvariant()}.";
        }

        _choices.Clear();
        foreach (int h in EmployeeOvertimeService.HourChoices)
        {
            int hours = h;
            float morale = EmployeeOvertimeService.MoraleFor(r, hours);
            float refuse = boss != null ? SupervisorTalkRules.TroubleChance(SupervisorTalks.Facts(_who, boss, TalkKind.Overtime, hours)) : EmployeeOvertimeService.RefuseChance(r, hours);

            var b = new Button(() => { var who = _who; Hide(); EmployeeOvertimeService.Ask(who, hours); });
            b.text = "";
            b.style.flexGrow = 1; b.style.flexBasis = 0;
            b.style.marginLeft = b.style.marginRight = 6;
            b.style.height = 150;
            b.style.flexDirection = FlexDirection.Column;
            b.style.alignItems = Align.Center;
            b.style.justifyContent = Justify.Center;
            b.style.backgroundColor = K.Card;
            K.Box(b, morale >= 0 ? K.Good : morale > -5 ? K.BlueEdge : morale > -12 ? K.Warn : K.Bad, 2, 10);
            b.RegisterCallback<PointerEnterEvent>(_ => b.style.backgroundColor = K.CardHi);
            b.RegisterCallback<PointerLeaveEvent>(_ => b.style.backgroundColor = K.Card);

            var big = K.Text($"{hours} HOURS", 26, K.Title, true);
            big.pickingMode = PickingMode.Ignore;
            b.Add(big);
            var until = K.Text($"until {GameWeek.Clock((int)((from + hours * 60L) % 1440))}", 14, K.Subtle);
            until.pickingMode = PickingMode.Ignore;
            until.style.marginTop = 2;
            b.Add(until);
            var m = K.Text($"{K.Signed(Mathf.Round(morale))} morale", 20, morale >= 0 ? K.Good : K.Bad, true);
            m.pickingMode = PickingMode.Ignore;
            m.style.marginTop = 10;
            b.Add(m);
            var risk = K.Text(refuse >= 0.005f ? $"{refuse * 100f:0}% may refuse" : boss != null ? "won't say no" : "will say yes", 13, refuse > 0.5f ? K.Bad : refuse > 0f ? K.Warn : K.Faint, true);
            risk.pickingMode = PickingMode.Ignore;
            risk.style.marginTop = 4;
            b.Add(risk);
            _choices.Add(b);
        }
    }
}
