using System.Collections.Generic;
using GameCore.Economy;
using GameCore.Services;
using UnityEngine;

/// <summary>Why someone is off the floor: the normal break, or something the player sent them for (2026-12-22).</summary>
public enum BreakKind { Normal, Coffee, LieDown, FirstAid, Party, Pizza }

/// <summary>
/// The RISK gauge (Mr Savage, 2026-12-22): <see cref="EmployeeRecord.accidentRisk"/>, 0-100. Working fills it (faster when worn out, unhappy,
/// on a machine or in overtime; a careful person slower), rest empties it. Numbers: <see cref="AccidentRules"/>.
/// The accidents themselves: AccidentService.Scene.cs.
/// Floor crew only, and off in HAL blocks, like breaks.
/// </summary>
public partial class AccidentService : MonoBehaviour
{
    public const string ActionCoffee = "Get a Coffee";
    public const string ActionLieDown = "Lie Down (1 h)";

    private static AccidentService s_instance;
    /// <summary>People seen at work, so that going home counts once (someone loaded while at home was already credited).</summary>
    private readonly HashSet<EmployeeIdentity> _atWork = new();
    private long _lastMinute = -1;
    private float _tick;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { s_instance = null; s_scenes.Clear(); s_limping.Clear(); s_cam = null; s_greet = null; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        if (s_instance != null) return;
        var go = new GameObject("AccidentService");
        DontDestroyOnLoad(go);
        s_instance = go.AddComponent<AccidentService>();
    }

    private void OnDestroy() { if (_life != null) _life.OnRecovered -= Recovered; if (s_instance == this) s_instance = null; }

    public static bool Active
    {
        get
        {
            var bot = GameCore.Diagnostics.PlaytestBot.Instance;
            return bot == null || !bot.Running || bot.ObserveOnly;
        }
    }

    // ── gauge ─────────────────────────────────────────────────────────────────────────────────────────────

    public static void AddRisk(EmployeeRecord r, float delta)
    {
        if (r != null && Active) r.accidentRisk = Mathf.Clamp(r.accidentRisk + delta, 0f, 100f);
    }

    private void Update()
    {
        _tick -= Time.unscaledDeltaTime;
        if (_tick > 0f) return;
        _tick = 0.25f;
        TickScenes();

        ServiceLocator.TryGet(out SimulationTimeService clock);
        if (clock == null || EmployeeRegistry.Instance == null) return;
        long now = clock.TotalMinutesElapsed;
        if (_lastMinute < 0 || now < _lastMinute || now - _lastMinute > 24 * 60) { _lastMinute = now; _atWork.Clear(); _workedSinceRoll.Clear(); }   // first tick / loaded save
        long from = _lastMinute;
        _lastMinute = now;
        if (!Active || now == from) return;

        _atWork.RemoveWhere(e => e == null);
        foreach (var e in EmployeeRegistry.Instance.All)
        {
            if (!BreakService.IsFloorCrew(e) || e.SystemManaged) continue;
            var r = e.Record;
            if (ShiftDutyService.IsHome(e))
            {
                if (_atWork.Remove(e)) { AddRisk(r, -AccidentRules.NightOff); r.coffeesThisShift = 0; }
                continue;
            }
            _atWork.Add(e);
            if (ShiftDutyService.IsOffDuty(e) || BreakService.TryGetRestEnd(e, out _)) continue;   // driving in, at the time clock, leaving, resting: not working
            int minutes = 0, overtime = 0;
            for (long m = from; m < now; m++)
            {
                if (!ShiftClock.ShouldBeWorking(r, m)) continue;
                if (ShiftClock.InOvertime(r, m)) overtime++; else minutes++;
            }
            bool machine = e.AssignedSlot != null;
            float gain = 0f;
            if (minutes > 0) gain += minutes / 60f * AccidentRules.HourGain(r.fatigue, r.morale, r.safety, machine, false);
            if (overtime > 0) gain += overtime / 60f * AccidentRules.HourGain(r.fatigue, r.morale, r.safety, machine, true);
            if (gain > 0f) AddRisk(r, gain * SupervisorService.RiskFactor(r) * GrowthRules.Risk(r.skillLevel) * SkillEffects.Down(r, "basics.safety_nerd", 0.10f) * TraitEffects.Risk(r));
            if (minutes + overtime > 0) RollFor(e, minutes + overtime, now - from);
        }
    }

    /// <summary>Midnight, before the day's minutes are reset: a whole day off wipes the gauge.</summary>
    public static void DayEnded(EmployeeRecord r, bool scheduled)
    {
        if (r == null || !Active) return;
        if (!scheduled) r.coffeesThisShift = 0;   // never goes home, so midnight is their new shift
        else if (r.minutesWorkedToday == 0) { r.accidentRisk = 0f; r.coffeesThisShift = 0; }
    }

    /// <summary>Cups past the second that still help (skill Coffee Powered).</summary>
    public static int ExtraCoffees(EmployeeRecord r) => SkillEffects.Rank(r, "basics.coffee_powered");

    /// <summary>A break taken to its end.</summary>
    public static void Rested(EmployeeIdentity e, BreakKind kind)
    {
        var r = e != null ? e.Record : null;
        if (r == null || !Active) return;
        SkillActions.EndStreak(r);
        TraitLife.Rested(e);
        float relief = kind == BreakKind.Coffee ? TraitEffects.Coffee(r, AccidentRules.CoffeeRelief(r.coffeesThisShift++, ExtraCoffees(r)))
                     : kind == BreakKind.LieDown ? AccidentRules.LieDown : AccidentRules.Break;
        if (kind == BreakKind.Coffee && r.coffeesThisShift == 1) EmployeeFeelings.Add(r, Feeling.Appreciated, 4f);   // the boss got them a coffee
        if (kind == BreakKind.Party) EmployeeFeelings.Add(r, Feeling.Fun, 6f);
        int shown = Mathf.RoundToInt(Mathf.Min(relief, r.accidentRisk));
        AddRisk(r, -relief);
        if (kind is BreakKind.Normal or BreakKind.Coffee or BreakKind.Party or BreakKind.Pizza && Random.value < AccidentRules.FoodChance(kind is BreakKind.Party or BreakKind.Pizza))
            Force(e, AccidentRules.PickFood(Random.value), food: true);
        if (kind != BreakKind.Normal && shown > 0) EmployeeMorale.Float(e, $"-{shown} risk", EmployeeMorale.UpColor);
    }

    // ── player actions ────────────────────────────────────────────────────────────────────────────────────

    /// <summary>The two rest actions of the Actions menus. False = not one of ours.</summary>
    public static bool TryAction(string action, EmployeeIdentity e)
    {
        if (action != ActionCoffee && action != ActionLieDown) return false;
        var kind = action == ActionCoffee ? BreakKind.Coffee : BreakKind.LieDown;
        string name = e != null && e.Record != null ? e.Record.employeeName : "They";
        if (!BreakService.SendOnBreak(e, kind, out string why)) { UIToast.Show($"{name} {why}", 3f); return true; }
        if (kind == BreakKind.LieDown) UIToast.Show($"{name} will lie down for an hour after this job.", 2.5f);
        else if (!TraitEffects.On(e.Record, TraitPair.Coffee, true) && AccidentRules.CoffeeRelief(e.Record.coffeesThisShift, ExtraCoffees(e.Record)) <= 0f) UIToast.Show($"{name} gets another coffee, but more caffeine won't lower their risk this shift.", 3f);
        else UIToast.Show($"{name} gets a coffee after this job.", 2.5f);
        return true;
    }

    // ── for cards and alerts ──────────────────────────────────────────────────────────────────────────────

    private static readonly Color Calm = new Color(0.36f, 0.76f, 0.82f), AmberC = new Color(1f, 0.60f, 0.16f), RedC = new Color(1f, 0.32f, 0.26f);

    public static Color RiskColor(float risk) => risk >= AccidentRules.Red ? RedC : risk >= AccidentRules.Amber ? AmberC : Calm;

    /// <summary>The care tag for someone in this job (null = nothing to show; only the people who can get hurt have one).</summary>
    public static string CareTag(EmployeeRecord r) => r != null && BreakService.IsFloorRole(r.role) ? AccidentRules.CareTag(r.safety) : null;

    public static Color CareColor(string tag) => tag == "Careless" ? AmberC : new Color(0.47f, 0.86f, 0.55f);

    /// <summary>"  ·  Careless" in its colour, to put behind a line of text ("" without a tag).</summary>
    public static string CareSuffix(EmployeeRecord r)
    {
        string tag = CareTag(r);
        return tag == null ? "" : $"  ·  <color=#{ColorUtility.ToHtmlStringRGB(CareColor(tag))}>{tag}</color>";
    }

    /// <summary>What fills this person's gauge, in a few words.</summary>
    public static string Causes(EmployeeIdentity e)
    {
        var r = e != null ? e.Record : null;
        if (r == null) return "";
        var why = new List<string>();
        if (r.fatigue >= 65f) why.Add("worn out");
        if (ShiftClock.InOvertime(r, GameWeek.NowMinute)) why.Add("on overtime");
        if (r.morale < 40f) why.Add("unhappy");
        if (r.safety < AccidentRules.CarelessBelow) why.Add("careless");
        if (why.Count == 0) why.Add("a long stretch without rest");
        string s = string.Join(", ", why);
        return char.ToUpperInvariant(s[0]) + s.Substring(1);
    }
}
