using GameCore.Hud;
using UnityEngine;

/// <summary>The bonus wheel without its window (2026-12-26): who has spins waiting, and what a spin does. The window is <see cref="TraitWheelUI"/>.</summary>
public static class TraitWheel
{
    public static int Waiting(EmployeeRecord r) => r?.growth != null && GrowthService.Active ? r.growth.spins : 0;

    public static void LeveledUp(EmployeeRecord r, int from, int to) => r.growth.spins += TraitRules.Spins(from, to);

    /// <summary>The next level that brings one, 0 = there is none.</summary>
    public static int NextAt(int level) { int n = (level / TraitRules.SpinEvery + 1) * TraitRules.SpinEvery; return n > GrowthRules.Top ? 0 : n; }

    /// <summary>One spin with this trait on the table. The result counts at once, before anything turns on screen: closing or loading does not undo it. Null = no spin left.</summary>
    public static TraitSlot Spin(EmployeeRecord r, int table)
    {
        EmployeeTraits.EnsureTraits(r);
        if (Waiting(r) <= 0 || table < 0 || table >= r.traits.Count) return null;
        r.growth.spins--;
        var old = r.traits[table];
        var won = TraitRules.Spin(r.traits, table, () => Random.value);
        r.traits[table] = won;
        EmployeeCareer.Note(r, $"Spun the wheel: {EmployeeTraits.Name(old)} out, {EmployeeTraits.Name(won)} in", won.good ? 1 : 2);
        return won;
    }

    /// <summary>Not today. The spin is gone, the traits stay.</summary>
    public static void WalkAway(EmployeeRecord r) { if (Waiting(r) > 0) r.growth.spins--; }

    public static void KeepAlerts()
    {
        if (!GrowthService.Active || EmployeeRegistry.Instance == null || LevelUpShow.Running || TraitWheelUI.Shown) return;
        foreach (var e in EmployeeRegistry.Instance.All)
        {
            var r = e != null && !e.SystemManaged ? e.Record : null;
            if (Waiting(r) > 0) HudAlerts.Keep("wheel:" + r.employeeGuid, HudAlertLevel.Good, $"{r.employeeName} has a spin on the wheel", "Swap one trait for whatever comes up. Or don't.", e.transform.position, () => TraitWheelUI.Open(r), "Click for the wheel");
        }
    }
}
