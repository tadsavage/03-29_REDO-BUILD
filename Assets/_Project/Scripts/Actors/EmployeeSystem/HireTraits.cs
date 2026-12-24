using System.Collections.Generic;

/// <summary>The strength and weakness an applicant showed on the Hiring Board, kept after hiring (2026-12-24).
/// Not the same as <see cref="EmployeeTraits"/>. Staff from older saves get a pair worked out from their guid.</summary>
public static class HireTraits
{
    public static void Ensure(EmployeeRecord r) => Ensure(r, HiringTraitLoader.StrengthWords, HiringTraitLoader.WeaknessWords);

    public static void Ensure(EmployeeRecord r, IReadOnlyList<string> strengths, IReadOnlyList<string> weaknesses)
    {
        if (r == null) return;
        if (string.IsNullOrEmpty(r.strengthWord)) r.strengthWord = Pick(strengths, Hash(r.employeeGuid, 17));
        if (string.IsNullOrEmpty(r.weaknessWord)) r.weaknessWord = Pick(weaknesses, Hash(r.employeeGuid, 101));
    }

    /// <summary>How much litter they leave, 1 = normal.</summary>
    public static float HabitOf(EmployeeRecord r)
    {
        if (r == null) return 1f;
        Ensure(r);
        return LitterRules.Habit(r.strengthWord, r.weaknessWord);
    }

    private static string Pick(IReadOnlyList<string> from, uint hash)
    {
        if (from == null || from.Count == 0) return "";
        // "Safety First" also sets the safety stat on hiring: it can't be handed out later.
        for (uint i = 0; i < from.Count; i++)
        {
            string w = from[(int)((hash + i) % (uint)from.Count)];
            if (w != AccidentRules.SafetyFirst) return w;
        }
        return "";
    }

    // Own hash: string.GetHashCode is not the same from one run to the next.
    private static uint Hash(string s, uint seed)
    {
        uint h = 2166136261u ^ seed;
        foreach (char c in s ?? "") h = (h ^ c) * 16777619u;
        return h ^ (h >> 15);
    }
}
