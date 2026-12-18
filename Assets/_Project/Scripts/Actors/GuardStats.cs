using UnityEngine;

/// <summary>
/// The two Security-only stats (Mr Savage, 2026-12-17), 1-10, rolled once per person and kept on the record.
///  - Vigilance: how quickly the guard checks a truck or car at the gate (x1.35 slow .. x0.70 quick), and how rarely they doze at night.
///  - Intimidation: how long a fired worker dares to carry on at the gate (x1.2 .. x0.45); at 8+ they skip the rude gesture.
/// Older saves and applicants rolled before this have 0: the first read rolls a value from the person's guid and skill, so it is stable.
/// </summary>
public static class GuardStats
{
    public static int Vigilance(EmployeeRecord r)
    {
        if (r == null) return 5;
        if (r.vigilance <= 0) r.vigilance = Roll(r, 17);
        return r.vigilance;
    }

    public static int Intimidation(EmployeeRecord r)
    {
        if (r == null) return 5;
        if (r.intimidation <= 0) r.intimidation = Roll(r, 53);
        return r.intimidation;
    }

    /// <summary>Multiplier on every gate wait / look-in time: 1.35 at Vigilance 1, 0.70 at 10.</summary>
    public static float CheckTimeFactor(EmployeeRecord r) => Mathf.Lerp(1.35f, 0.70f, (Vigilance(r) - 1) / 9f);

    /// <summary>Multiplier on a fired worker's yelling at the gate: 1.2 at Intimidation 1, 0.45 at 10.</summary>
    public static float TantrumFactor(EmployeeRecord r) => Mathf.Lerp(1.2f, 0.45f, (Intimidation(r) - 1) / 9f);

    /// <summary>Chance (per idle beat, late at night) that the guard nods off: 0.45 at Vigilance 1, 0 at 10.</summary>
    public static float DozeChance(EmployeeRecord r) => Mathf.Lerp(0.45f, 0f, (Vigilance(r) - 1) / 9f);

    public static string Describe(int v) => v >= 9 ? "Elite" : v >= 7 ? "Sharp" : v >= 4 ? "Steady" : "Green";

    private static int Roll(EmployeeRecord r, int salt)
    {
        int h = salt;
        string g = string.IsNullOrEmpty(r.employeeGuid) ? r.employeeName ?? "" : r.employeeGuid;
        unchecked { foreach (char c in g) h = h * 31 + c; }
        int baseV = 1 + Mathf.Abs(h % 8);                         // 1..8
        int skillBonus = Mathf.Clamp(r.skillLevel - 1, 0, 1);      // experienced people a little better (Elite 9+ stays rare)
        return Mathf.Clamp(baseV + skillBonus, 1, 10);
    }
}
