using System.Collections.Generic;
using System.Linq;
using GameCore.Economy;
using GameCore.Hud;
using GameCore.Services;
using UnityEngine;

/// <summary>Awards and company records at midnight (2026-12-26), shown in Staff > Records &amp; Awards (<see cref="AwardsUI"/>) and in each Staff File. Off in HAL blocks.</summary>
public static class AwardService
{
    private static AwardBook s_book = new();
    public static AwardBook Book => s_book;
    public static bool Active => EmployeeFeelings.Active;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Hook()
    {
        s_book = new();
        UnityEngine.SceneManagement.SceneManager.sceneLoaded -= NewScene;     // Domain Reload is off for Play entry
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += NewScene;
    }

    // A new career starts without a load: nothing of the last company may stay.
    private static void NewScene(UnityEngine.SceneManagement.Scene s, UnityEngine.SceneManagement.LoadSceneMode mode)
    {
        if (mode != UnityEngine.SceneManagement.LoadSceneMode.Single) return;
        Restore(null); SessionLineupTracker.ResetSession();
    }

    public static AwardBook Capture() => s_book;
    public static void Restore(AwardBook saved)
    {
        s_book = saved ?? new AwardBook();
        s_book.days ??= new(); s_book.records ??= new();
    }

    /// <summary>At the day rollover, while the finished day's numbers are still on the records.</summary>
    public static void DayEnded(int day)
    {
        if (!Active || EmployeeRegistry.Instance == null) return;
        var crew = new List<PodiumPerson>();
        foreach (var e in EmployeeRegistry.Instance.All)
            if (e != null && e.Record != null && !e.SystemManaged) crew.Add(Today(e.Record, day));
        var awards = AwardRules.Of(day, crew);
        var fallen = AwardRules.Enter(s_book, day, awards, crew);
        foreach (var a in awards)
        {
            var who = crew.Find(p => p.rec.employeeGuid == a.guid);
            EmployeeCareer.Of(who.rec).awards.Add(new PersonalAward { day = day, kind = a.kind, text = a.text });
            SystemsLogWindow.Log($"{AwardRules.Title(a.kind)}: {a.name}.");
        }
        foreach (var r in fallen) SystemsLogWindow.Log($"New company record. {AwardRules.Title(r.kind)}: {AwardRules.Show(r.kind, r.value)}, {r.name}.");
        if (awards.Count > 0) s_book.newDay = day;
    }

    /// <summary>One person's numbers for the day that is still on their record.</summary>
    public static PodiumPerson Today(EmployeeRecord r, int day)
    {
        var c = EmployeeCareer.Of(r);
        return new PodiumPerson { rec = r, minutes = r.minutesWorkedToday, jobs = c.tasksToday, pallets = c.palletsToday, cases = c.casesToday, work = c.workToday, notes = c.history.Where(h => h.day == day).ToList() };
    }

    /// <summary>The morning card: until somebody looks, or until noon.</summary>
    public static void KeepAlert()
    {
        if (!Active || s_book.newDay < 0) return;
        if (!ServiceLocator.TryGet(out SimulationTimeService clock) || clock == null) return;
        if (clock.Day > s_book.newDay + 1 || clock.Hour >= 12) { s_book.newDay = -1; return; }
        var top = s_book.days.Where(a => a.day == s_book.newDay).ToList();
        if (top.Count == 0) { s_book.newDay = -1; return; }
        HudAlerts.Keep("awards", HudAlertLevel.Good, $"{AwardRules.Title(top[0].kind)}: {top[0].name}", top[0].text, null, AwardsUI.Open, "Click for records and awards");
    }
}
