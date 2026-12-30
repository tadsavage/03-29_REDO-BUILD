using System.Collections.Generic;
using GameCore.Economy;
using GameCore.Services;
using UnityEngine;

/// <summary>
/// Donuts, pizza and family day in the running game (2026-12-23), bought from Staff > Treats (<see cref="TreatsUI"/>). Donuts and pizza are for
/// whoever is at work, family day is for everyone on the books. Pizza also sends the floor crew to the break room for 15 minutes once
/// their job in hand is done. Off in HAL blocks.
/// </summary>
public static class TreatService
{
    private static TreatLog s_log = new TreatLog();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        s_log = new TreatLog();
        UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnScene;
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnScene;
    }

    private static void OnScene(UnityEngine.SceneManagement.Scene s, UnityEngine.SceneManagement.LoadSceneMode m) => s_log = new TreatLog();   // new company; a save puts its own back

    public static TreatLog Capture() => s_log;

    public static void Restore(TreatLog log) =>
        s_log = log != null && log.lastDay?.Length == 3 && log.repeats?.Length == 3 ? log : new TreatLog();

    public static string Name(Treat t) => t switch { Treat.Donuts => "Donuts and coffee", Treat.Pizza => "Pizza party", _ => "Family day" };

    public static int RepeatNow(Treat t) => TreatRules.RepeatNow(s_log, t, GameWeek.Today);
    public static int FreshOn(Treat t) => s_log.lastDay[(int)t] + TreatRules.FreshAfterDays;

    /// <summary>The people who would get something out of it right now.</summary>
    public static List<EmployeeIdentity> Guests(Treat t)
    {
        var list = new List<EmployeeIdentity>();
        if (EmployeeRegistry.Instance == null) return list;
        foreach (var e in EmployeeRegistry.Instance.All)
        {
            if (e == null || e.Record == null || e.SystemManaged || JobTalkService.HasQuit(e.Record)) continue;
            bool onBooks = e.Record.status == EmploymentStatus.Active || e.Record.status == EmploymentStatus.OnLeave;
            if (t == Treat.FamilyDay ? onBooks : ShiftDutyService.IsOnProperty(e) && !AccidentService.IsDown(e)) list.Add(e);
        }
        return list;
    }

    /// <summary>Null = go ahead, otherwise why not.</summary>
    public static string WhyNot(Treat t)
    {
        if (!EmployeeFeelings.Active) return "Not while HAL is running the place.";
        if (Guests(t).Count == 0) return t == Treat.FamilyDay ? "You have no crew yet." : "Nobody is at work right now.";
        if (t == Treat.Pizza && !BreakService.AnyRoom()) return "Needs a break room to eat in.";
        if (!ServiceLocator.TryGet(out MoneyService money) || !money.CanAfford(TreatRules.Cost(t))) return "You can't afford it.";
        return null;
    }

    public static bool Buy(Treat t)
    {
        if (WhyNot(t) != null || !ServiceLocator.TryGet(out MoneyService money)) return false;
        var guests = Guests(t);
        int repeat = RepeatNow(t);
        money.Deduct(TreatRules.Cost(t), FinanceCategory.CrewTreats);
        TreatRules.Bought(s_log, t, GameWeek.Today);
        if (t == Treat.Pizza) BossFile.BoughtPizza();

        var lift = TreatRules.Lift(t);
        int party = 0;
        foreach (var e in guests)
        {
            var r = e.Record;
            float share = TreatRules.Share(t, repeat, EmployeeFeelings.Paid(r));
            EmployeeFeelings.Add(r, Feeling.Appreciated, lift.appreciated * share);
            EmployeeFeelings.Add(r, Feeling.Fun, lift.fun * share);
            EmployeeMorale.AddMood(r, lift.mood * share);
            EmployeeMorale.Change(r, lift.morale * share, Name(t));
            if (t == Treat.Pizza && BreakService.SendOnBreak(e, BreakKind.Pizza, out _)) party++;
            var body = e.GetComponent<EmployeeBodyLanguage>();
            if (repeat < 2 && body != null && body.CanReact()) body.PlayClip(MoodClipKind.Celebrate, Random.Range(2.5f, 4f));
        }
        CrewRemarks.Thank(guests, t, repeat);
        if (t != Treat.FamilyDay) Intercom.Say(t == Treat.Donuts ? Intercom.Donuts : Intercom.Pizza);

        string who = guests.Count == 1 ? "1 person" : $"{guests.Count} people";
        SystemsLogWindow.Log($"{Name(t)} for {who}, ${TreatRules.Cost(t):N0}." + (party > 0 ? $" {party} worker(s) head to the break room after their current job." : "")
            + (repeat == 1 ? " It's a bit soon after the last one: half the effect." : repeat > 1 ? " They're sick of it: hardly any effect." : ""));
        return true;
    }
}
