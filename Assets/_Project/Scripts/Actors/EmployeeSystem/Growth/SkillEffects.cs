using System.Collections.Generic;
using UnityEngine;

/// <summary>The one place that turns skills into factors. What a skill touches multiplies by this; everything is 1 in HAL blocks. Skills that DO something: <see cref="SkillActions"/>.</summary>
public static class SkillEffects
{
    public static float UpBy(EmployeeRecord r, string id, float each) => 1f + each * SkillBook.Rank(r?.growth, id);
    public static float DownBy(EmployeeRecord r, string id, float each) => 1f - each * SkillBook.Rank(r?.growth, id);

    /// <summary>Points in a skill, 0 when levels are off.</summary>
    public static int Rank(EmployeeRecord r, string id) => r != null && r.growth != null && r.growth.skills != null && r.growth.skills.Count > 0 && GrowthService.Active ? SkillBook.Rank(r.growth, id) : 0;
    public static float Up(EmployeeRecord r, string id, float each) => 1f + each * Rank(r, id);
    public static float Down(EmployeeRecord r, string id, float each) => 1f - each * Rank(r, id);

    private static EmployeeRecord On(MHEOperatorSlot s) => s != null && s.CurrentOperator != null ? s.CurrentOperator.Record : null;

    /// <summary>On foot. Clipboard Sprint is time saved, so the speed goes up a little more.</summary>
    public static float Walk(EmployeeRecord r) => Up(r, "basics.quick_feet", 0.05f) / Down(r, "recv.clipboard_sprint", 0.10f) * LevelUpShow.RunFactor(r);

    /// <summary>How fast a machine drives and turns with this driver.</summary>
    public static float Drive(MHEOperatorSlot s) => s == null ? 1f : s.IsPalletJack ? Up(On(s), "sel.pedal_down", 0.05f) : Up(On(s), "reach.heavy_foot", 0.05f);

    public static float ReachForks(MHEOperatorSlot s) => Up(On(s), "reach.high_rise", 0.08f);

    /// <summary>A dock stocker at a trailer: driving, turning and forks.</summary>
    public static float Offload(Component machine) { var r = On(machine != null ? machine.GetComponentInParent<MHEOperatorSlot>() : null); return Up(r, "dock.dock_whisperer", 0.05f) * Hurry(r); }
    public static float Load(Component machine) { var r = On(machine != null ? machine.GetComponentInParent<MHEOperatorSlot>() : null); return Up(r, "dock.pallet_tetris_master", 0.05f) * Hurry(r); }
    private static float Hurry(EmployeeRecord r) => SkillActions.TruckDueSoon ? Up(r, "dock.hurry_up_offense", 0.08f) : 1f;

    /// <summary>Handling cases one by one.</summary>
    public static float Cases(EmployeeRecord r) => Up(r, "sel.fast_hands", 0.05f) * (SkillActions.OnAStreak(r) ? 1.10f : 1f);

    public static float Fatigue(EmployeeRecord r) => Down(r, "basics.coffee_powered", 0.10f) * (r != null && r.role == EmployeeRole.OrderSelector ? Down(r, "sel.strong_back", 0.10f) : 1f);

    public static float Wear(MHEOperatorSlot s) => s == null ? 1f : TraitEffects.Wear(On(s)) * (s.IsPalletJack ? 1f : Down(On(s), "reach.slick_willy", 0.15f) * Down(On(s), "dock.easy_on_the_machine", 0.15f));
    /// <summary>The two "Light on the Pedal" are the same trick on two machines: the better one counts.</summary>
    public static float Drain(MHEOperatorSlot s) { var r = On(s); return 1f / Mathf.Max(Up(r, "reach.light_on_the_pedal", 0.10f), Up(r, "dock.light_on_the_pedal", 0.10f)); }

    /// <summary>The most points anybody has in it: at work now, or just on staff.</summary>
    public static int Best(string id, bool atWork)
    {
        int best = 0;
        if (EmployeeRegistry.Instance == null || !GrowthService.Active) return 0;
        foreach (var e in EmployeeRegistry.Instance.All)
        {
            int n = e != null && !e.SystemManaged && e.Record != null ? Rank(e.Record, id) : 0;
            if (n > best && (atWork ? HrService.OnTheClock(e) : BreakService.IsFit(e))) best = n;
        }
        return best;
    }
}
