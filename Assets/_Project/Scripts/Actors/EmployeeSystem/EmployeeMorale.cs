using UnityEngine;

/// <summary>
/// One door for every per-person morale change (Tad, 2026-12-10): it clamps, applies the Thick Skinned / Sensitive trait to
/// losses, floats "+2 morale" (green) / "-2 morale" (red) over the person's head and plays MoraleUp / MoraleDown.
/// Also owns the slow background mood (<see cref="EmployeeRecord.moodBalance"/>) and the silent hourly drift of base
/// morale toward it. Numbers: Docs/Shifts_Morale_Traits_Design.md.
/// </summary>
public static class EmployeeMorale
{
    public static readonly Color UpColor = new Color(0.30f, 0.86f, 0.37f);
    public static readonly Color DownColor = new Color(0.93f, 0.27f, 0.22f);

    public const float DriftPerHour = 0.4f;
    public const float DriftCentre = 50f;
    public const float DriftMoodWeight = 0.35f;

    public const string SoundUp = "MoraleUp";
    public const string SoundDown = "MoraleDown";

    private static float s_lastSoundAt = -10f;
    private const float SoundGap = 0.18f;   // a whole-crew change plays one chime, not twelve

    /// <summary>Changes morale by <paramref name="delta"/> (losses scaled by the Skin trait). Returns the change actually made.</summary>
    public static float Change(EmployeeRecord r, float delta, string reason, bool show = true)
    {
        if (r == null || Mathf.Approximately(delta, 0f)) return 0f;
        if (delta < 0f) delta *= EmployeeTraits.MoraleLossFactor(r);
        float before = r.morale;
        r.morale = Mathf.Clamp(r.morale + delta, 0f, 100f);
        float applied = r.morale - before;
        if (show && Mathf.Abs(applied) >= 0.5f)
        {
            int n = Mathf.RoundToInt(applied);
            if (n == 0) n = applied > 0 ? 1 : -1;
            Float(Find(r), n > 0 ? $"+{n} morale" : $"{n} morale", n > 0 ? UpColor : DownColor);
            PlaySound(n > 0);
        }
        if (!string.IsNullOrEmpty(reason) && Mathf.Abs(applied) >= 0.5f)
            Debug.Log($"[EmployeeMorale] {r.employeeName}: {applied:+0.#;-0.#} morale ({reason}) -> {r.morale:0}");
        return applied;
    }

    public static float Change(EmployeeIdentity e, float delta, string reason, bool show = true) => Change(e?.Record, delta, reason, show);

    /// <summary>Floats a short coloured line over the person's head (same look as the money popups).</summary>
    public static void Float(EmployeeIdentity e, string text, Color color)
    {
        if (e == null || !e.isActiveAndEnabled) return;
        if (!IsVisible(e)) return;   // at home: nobody to float over
        FloatingMoneyText.ShowText(e.transform.position + Vector3.up * 2.3f, text, color);
    }

    private static bool IsVisible(EmployeeIdentity e)
    {
        // ANY drawn part counts: the first renderer is often the hidden logic-only worker mesh under the modular avatar
        // (2026-12-15), which used to swallow the "+2 morale" text for those people.
        var rends = e.GetComponentsInChildren<Renderer>();
        if (rends.Length == 0) return true;
        foreach (var rend in rends) if (rend.enabled && rend.gameObject.activeInHierarchy) return true;
        return false;
    }

    private static void PlaySound(bool up)
    {
        if (Time.unscaledTime - s_lastSoundAt < SoundGap) return;
        s_lastSoundAt = Time.unscaledTime;
        string name = up ? SoundUp : SoundDown;
        if (AudioManager.Has(name)) AudioManager.Play(name);
    }

    public static EmployeeIdentity Find(EmployeeRecord r)
    {
        if (r == null || EmployeeRegistry.Instance == null || string.IsNullOrEmpty(r.employeeGuid)) return null;
        return EmployeeRegistry.Instance.GetByGuid(r.employeeGuid);
    }

    // ── Background mood ───────────────────────────────────────────────────────────────────────────────────

    /// <summary>Things that move the slow mood meter a lot. Hooks only: none of these events exist in the game yet.</summary>
    public enum MoodEvent { Raise, Promotion, PizzaParty, CoworkerDeath, Discipline }

    public static float MoodEventSize(MoodEvent ev) => ev switch
    {
        MoodEvent.Raise => 15f,
        MoodEvent.Promotion => 20f,
        MoodEvent.PizzaParty => 6f,
        MoodEvent.CoworkerDeath => -25f,
        MoodEvent.Discipline => -12f,
        _ => 0f,
    };

    /// <summary>Applies a big life event: moves the mood meter and gives an immediate morale bump of a third of it.</summary>
    public static void ApplyMoodEvent(EmployeeRecord r, MoodEvent ev)
    {
        if (r == null) return;
        float size = MoodEventSize(ev);
        AddMood(r, size);
        Change(r, size / 3f, ev.ToString());
    }

    public static void AddMood(EmployeeRecord r, float amount)
    {
        if (r == null) return;
        if (amount > 0f) amount *= EmployeeTraits.MoodGainFactor(r);
        else amount *= EmployeeTraits.MoodLossFactor(r);
        r.moodBalance = Mathf.Clamp(r.moodBalance + amount, -100f, 100f);
    }

    /// <summary>End of a game day: a good day at work nudges the mood up, a bad one down (Docs table).</summary>
    public static void DailyMood(EmployeeRecord r, bool worked)
    {
        if (r == null) return;
        float m = r.morale;
        float step;
        if (worked)
            step = m >= 70f ? 3f : m >= 55f ? 1f : m >= 45f ? 0f : m >= 30f ? -1f : -3f;
        else
            step = m >= 40f ? 1f : 0f;
        if (!Mathf.Approximately(step, 0f)) AddMood(r, step);
    }

    /// <summary>Where base morale settles: the average of the five feelings (<see cref="EmployeeFeelings"/>). HAL blocks keep the old
    /// rule, 50 + 0.35 x mood (15..85).</summary>
    public static float DriftTarget(EmployeeRecord r) => r != null && EmployeeFeelings.Active ? EmployeeFeelings.Target(r) : Mathf.Clamp(DriftCentre + DriftMoodWeight * (r?.moodBalance ?? 0f), 0f, 100f);

    /// <summary>Once a game hour, silently: morale moves 0.4 toward <see cref="DriftTarget"/>.</summary>
    public static void HourlyDrift(EmployeeRecord r)
    {
        if (r == null) return;
        r.morale = Mathf.MoveTowards(r.morale, DriftTarget(r), DriftPerHour);
    }

    /// <summary>"Content", "Fed up" ... for the mood meter.</summary>
    public static string MoodWord(float mood) =>
        mood >= 60f ? "Thriving" : mood >= 25f ? "Content" : mood > -25f ? "Steady" : mood > -60f ? "Fed up" : "Miserable";
}
