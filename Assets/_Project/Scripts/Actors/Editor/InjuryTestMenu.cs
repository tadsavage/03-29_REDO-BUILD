using UnityEditor;
using UnityEngine;

/// <summary>To watch each kind of accident without waiting for one (Play only): the first worker who can have it, at their next free moment.</summary>
public static class InjuryTestMenu
{
    private const string Path = "Tools/Employees/Test Accident/";

    [MenuItem(Path + "Small (limps to the break room)")] private static void Minor() => Hurt(AccidentSeverity.Minor);
    [MenuItem(Path + "Medium (goes home)")] private static void Moderate() => Hurt(AccidentSeverity.Moderate);
    [MenuItem(Path + "Serious (ambulance)")] private static void Serious() => Hurt(AccidentSeverity.Serious);
    [MenuItem(Path + "Lost limb (ambulance, half never return)")] private static void Limb() => Hurt(AccidentSeverity.LostLimb);
    [MenuItem(Path + "Death (removes them for good)")] private static void Death() => Hurt(AccidentSeverity.Fatal);
    [MenuItem(Path + "Food poisoning (goes home)")] private static void Food() => Hurt(AccidentSeverity.Moderate, true);

    [MenuItem(Path + "Small (limps to the break room)", true)]
    [MenuItem(Path + "Medium (goes home)", true)]
    [MenuItem(Path + "Serious (ambulance)", true)]
    [MenuItem(Path + "Lost limb (ambulance, half never return)", true)]
    [MenuItem(Path + "Death (removes them for good)", true)]
    [MenuItem(Path + "Food poisoning (goes home)", true)]
    private static bool CanHurt() => Application.isPlaying && EmployeeRegistry.Instance != null;

    private static void Hurt(AccidentSeverity sev, bool food = false)
    {
        foreach (var e in EmployeeRegistry.Instance.All)
            if (AccidentService.Force(e, sev, food)) { Debug.LogWarning($"[AccidentTest] {e.Record.employeeName}: {sev}, as soon as they are free."); return; }
        Debug.LogWarning("[AccidentTest] Nobody is at work right now.");
    }
}
