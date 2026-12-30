using System;
using System.Collections.Generic;
using System.Linq;
using GameCore.Economy;
using GameCore.Hud;
using GameCore.Services;
using UnityEngine;
using UnityEngine.UIElements;
using static JobTalkUI;

/// <summary>Maintenance > PMs (also the workbench) and Maintenance > Repair: PMs = how often every machine gets one; Repair = how damaged each
/// one is, what is wrong with it, and who fixes it (our mechanic or Crownson).
/// Own UIDocument above the HUD windows, registered as an auxiliary panel so Esc and Tab close it.</summary>
public class MaintenanceUI : MonoBehaviour, IUIPanel
{
    private static readonly Color Amber = new(1f, 0.72f, 0.25f), Track = new(0f, 0f, 0f, 0.45f);
    private static MaintenanceUI s_instance;
    private UIDocument _doc;
    private VisualElement _card;
    private Action _refresh;
    private int _count;
    private bool _repair;
    private float _tick;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => s_instance = null;

    public static bool Shown => s_instance != null && s_instance._card != null;
    public static bool ShownAs(bool repair) => Shown && s_instance._repair == repair;
    public static void Toggle() => Toggle(false);
    public static void Toggle(bool repair) { if (ShownAs(repair)) s_instance.Hide(); else Open(repair); }

    public static void Open() => Open(false);
    public static void OpenRepair() => Open(true);
    public static void Open(bool repair)
    {
        if (s_instance != null && Shown && s_instance._repair != repair) s_instance.Hide();
        if (s_instance == null)
        {
            var go = new GameObject("[MaintenanceUI]") { hideFlags = HideFlags.HideInHierarchy };
            go.SetActive(false);   // settings first, then on
            DontDestroyOnLoad(go);
            s_instance = go.AddComponent<MaintenanceUI>();
            s_instance._doc = go.AddComponent<UIDocument>();
            s_instance._doc.panelSettings = SharedPanelSettings.Find();
            s_instance._doc.sortingOrder = UILayers.WindowAboveHud + 1f;
            go.SetActive(true);
        }
        s_instance._repair = repair;
        s_instance.Show();
    }

    public bool IsOpen => _card != null;

    public void Show()
    {
        if (IsOpen) return;
        Build();
        UIKeyBindingManager.Instance?.RegisterAuxiliary(this);
        AudioManager.Play("UI_Open");
    }

    public void Hide()
    {
        if (!IsOpen) return;
        _card.RemoveFromHierarchy();
        _card = null; _refresh = null;
    }

    private void Update()
    {
        if (_card == null) return;
        if (UIModalGuard.IsBlockingWorld) { Hide(); return; }
        _tick -= Time.unscaledDeltaTime;
        if (_tick > 0f) return;
        _tick = 0.4f;
        if (_count != MachineCondition.All.Count) { _card.RemoveFromHierarchy(); Build(); return; }
        _refresh?.Invoke();
    }

    private static VisualElement Line() => new() { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, flexShrink = 0f } };

    private void Build()
    {
        _refresh = null;
        var root = _doc.rootVisualElement;
        Center(root);
        root.style.paddingTop = 96f;
        root.style.paddingRight = Screen.width < Screen.height * 1.6f ? 330f : 0f;   // on a narrow screen: clear of the alert cards
        _card = Card("maintenance", 1000f);
        root.Add(_card);
        _card.Add(TitleRow(_repair ? "Repair" : "PMs", Hide));
        _count = MachineCondition.All.Count;
        if (!MaintenanceService.Active) { _card.Add(Text("Machines do not wear out during a HAL challenge.", 16, Dim)); return; }

        var state = Text("", 15, Ink, true); state.style.whiteSpace = WhiteSpace.Normal;
        _card.Add(state);
        _refresh += () =>
        {
            int bays = MaintenanceShop.All.Sum(s => s.Bays.Count), used = MaintenanceShop.All.Sum(s => s.Bays.Count(b => b.In != null)), on = MaintenanceService.Staff().Count(HrService.OnTheClock);
            string why = MaintenanceService.WhyNoMechanic();
            state.text = why ?? $"{on} mechanic{(on == 1 ? "" : "s")} on shift, {used} of {bays} bay{(bays == 1 ? "" : "s")} in use.";
            state.style.color = why != null ? Amber : Ink;
        };

        var pm = Line(); pm.style.display = _repair ? DisplayStyle.None : DisplayStyle.Flex; pm.style.marginTop = 8f; pm.style.marginBottom = 8f;
        var ask = Text("PM for every machine:", 15, Dim); ask.style.marginRight = 10f; pm.Add(ask);
        foreach (int days in MaintenanceRules.PmChoices)
        {
            var b = Btn(days == 0 ? "Off" : $"{days} days", Plain, () => { MaintenanceService.PmDays = days; Click(); _refresh?.Invoke(); });
            Small(b, 86f);
            pm.Add(b);
            _refresh += () => b.style.backgroundColor = MaintenanceService.PmDays == days ? Good : Plain;
        }
        var hint = Text("A PM sets the wear back to zero.", 13, Dim); hint.style.marginLeft = 8f; pm.Add(hint);
        _card.Add(pm);

        if (_count == 0) { _card.Add(Text("You have no machines yet.", 16, Dim)); _refresh.Invoke(); return; }
        var list = new ScrollView(ScrollViewMode.Vertical) { style = { maxHeight = 560f, flexShrink = 1f } };
        // the repair list: the forklifts first, the worst on top
        var rows = _repair ? Named().OrderBy(x => x.m.Kind == MachineKind.PalletJack ? 1 : 0).ThenByDescending(x => x.m.Damage) : Named();
        foreach (var (m, name) in rows) list.Add(Row(m, name));
        _card.Add(list);
        _refresh.Invoke();
    }

    /// <summary>"Reach truck 2": numbered in the order they were bought.</summary>
    private static IEnumerable<(MachineCondition m, string name)> Named()
    {
        var n = new Dictionary<MachineKind, int>();
        foreach (var m in MachineCondition.All.OrderBy(m => m.Kind).ToList())
        {
            n.TryGetValue(m.Kind, out int i); n[m.Kind] = ++i;
            yield return (m, (m.Kind switch { MachineKind.ReachTruck => "Reach truck", MachineKind.DockStocker => "Dock stocker", _ => "Pallet jack" }) + " " + i);
        }
    }

    private VisualElement Row(MachineCondition m, string name)
    {
        var row = Line();
        row.style.backgroundColor = RowBg; row.style.marginBottom = 4f; row.style.minHeight = 58f;
        row.style.paddingLeft = row.style.paddingRight = 10f; row.style.paddingTop = row.style.paddingBottom = 5f;

        var who = new VisualElement { style = { width = 210f, flexShrink = 0f, marginRight = 14f } };
        who.Add(Text(name, 15, Ink, true));
        var bar = new VisualElement { style = { height = 10f, marginTop = 4f, backgroundColor = Track } };
        var fill = new VisualElement { style = { height = Length.Percent(100) } };
        bar.Add(fill); who.Add(bar);
        row.Add(who);

        var words = new VisualElement { style = { flexGrow = 1f, flexShrink = 1f, flexBasis = 0f, marginRight = 8f } };
        var cond = Text("", 14, Ink, true); var what = Text("", 13, Dim); cond.style.marginTop = what.style.marginTop = 0f; cond.style.whiteSpace = what.style.whiteSpace = WhiteSpace.Normal;
        words.Add(cond); words.Add(what);
        row.Add(words);

        Button find = Btn("Find", Plain, () => { Click(); Hide(); Find(m); }), pm = null, next = null, outside = null;
        pm = Btn("PM now", Good, () => Do(MaintenanceService.PmNow(m)));
        next = Btn("Repair next", Good, () => { MaintenanceService.RepairNext(m); Do(true); });
        next = Btn("", Good, () => Do(MaintenanceService.AskRepair(m)));
        outside = Btn("", new Color(0.62f, 0.42f, 0.10f), () => Do(MaintenanceService.CallOutside(m)));
        Small(find, 62f); Small(pm, 118f); Small(next, 170f); Small(outside, 176f);
        if (_repair) { row.Add(next); row.Add(outside); } else row.Add(pm);
        row.Add(find);

        _refresh += () =>
        {
            if (m == null) return;
            bool broken = m.State == MachineState.Broken;
            Color tone = m.Damage >= MaintenanceRules.Red ? EmployeeMorale.DownColor : m.Damage >= MaintenanceRules.Amber ? Amber : EmployeeMorale.UpColor;
            fill.style.width = Length.Percent(100f - m.Damage); fill.style.backgroundColor = tone;
            cond.style.color = m.OutOfService || m.Damage >= MaintenanceRules.Red ? EmployeeMorale.DownColor : tone;
            var faults = MaintenanceRules.Faults(m.Damage, m.ForksOff);
            cond.text = _repair ? $"{Mathf.RoundToInt(m.Damage)}% damaged. " + (faults.Count > 0 ? "Broken parts: " + string.Join(", ", faults) + "." : "Nothing broken.") : m.Words();
            bool hurt = m.Damage >= 1f && m.State is MachineState.Working or MachineState.Broken && m.Mechanic == null;
            string status = MaintenanceService.Status(m), no = _repair && hurt ? MaintenanceService.WhyNoOutside(m) : null;
            what.text = status + (no != null && m.Damage >= 10f ? " Crownson: " + no : "")
                + (_repair && hurt ? $" Crownson: {MaintenanceRules.CrownsonMinutes(m.Damage) / 60}h of work, a day to get here." : "");
            Shown(pm, !m.OutOfService); Shown(next, hurt); Shown(outside, hurt);
            pm.SetEnabled(MaintenanceService.WhyNoMechanic() == null && !MaintenanceService.PmAsked(m)); pm.text = MaintenanceService.PmAsked(m) ? "Asked" : "PM now";
            bool asked = MaintenanceService.RepairAsked(m);
            next.SetEnabled(MaintenanceService.WhyNoMechanic() == null && !asked); next.text = asked ? "Asked" : $"Our mechanic ${MaintenanceRules.RepairParts(m.Kind, m.Damage):N0}";
            outside.text = $"Crownson ${MaintenanceRules.CrownsonPrice(m.Kind, m.Damage):N0}"; outside.SetEnabled(no == null);
        };
        return row;

        static void Shown(VisualElement e, bool on) => e.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
    }

    private void Do(bool ok) { AudioManager.Play(ok ? "UIClick" : "InvalidPlace"); _refresh?.Invoke(); }

    public static void Find(MachineCondition m)
    {
        if (m != null) FindAnyObjectByType<FreeLookCamera>()?.ZoomOnto(m.transform.position, 12f);
    }

    private static void Small(Button b, float width)
    {
        b.style.width = width; b.style.height = 32f; b.style.marginTop = 0f; b.style.marginRight = 5f; b.style.marginLeft = 0f; b.style.fontSize = 13f;
        b.style.paddingLeft = b.style.paddingRight = 3f; b.style.flexShrink = 0f;
    }

    private static void Click() => AudioManager.Play("UIClick");

    // ── alerts ────────────────────────────────────────────────────────────────────────────────────────────

    /// <summary>Called by the HUD every second.</summary>
    public static void KeepAlerts()
    {
        if (!MaintenanceService.Active) return;
        long now = GameWeek.NowMinute;
        foreach (var (m, name) in Named())
        {
            if (m.Battery == null) continue;
            var alert = MaintenanceRules.AlertFor(m.State, m.Damage, MaintenanceService.PmDays, m.LastPm, now);
            if (alert == MachineAlert.None) continue;
            string key = $"machine-{alert}-{m.GetHashCode()}";
            if (alert == MachineAlert.Broken) HudAlerts.Keep(key, HudAlertLevel.Danger, $"{name} broke down", MaintenanceService.Status(m), m.transform.position, OpenRepair, "Click for Repair");
            else if (alert == MachineAlert.Worn) HudAlerts.Keep(key, HudAlertLevel.Warning, $"{name} is about to break", "It smokes and squeaks. A PM makes it good again.", m.transform.position, Open, "Click for Maintenance");
            else HudAlerts.Keep(key, HudAlertLevel.Warning, $"{name}: PM overdue", MaintenanceService.Status(m), m.transform.position, Open, "Click for Maintenance");
        }
    }
}
