// METADATA file_path: Assets/1. Scripts/7. EmployeeSystem/EmployeeStatSystem.cs
using System;
using UnityEngine;

/// <summary>
/// Daily tick service for employee stat changes.
/// Handles:
/// - Fatigue decay when working, replenish when resting
/// - Skill progression (only while working and not on leave)
/// - Leave status recovery (no experience gain while on leave)
/// - Overtime tracking (prevents fatigue replenish off-shift)
///
/// Must be called once per in-game day (or per game tick, depending on your game loop).
/// </summary>
public class EmployeeStatSystem : MonoBehaviour
{
    // ─── Singleton ────────────────────────────────────────────────────────────
    public static EmployeeStatSystem Instance { get; private set; }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }

    // ─── Configuration (Inspector-adjustable) ─────────────────────────────────
    /// <summary>Fatigue gained per work day (0–100 scale).</summary>
    [SerializeField]
    private float _fatiguePerWorkDay = 15f;

    /// <summary>Overtime fatigue gain is _fatiguePerWorkDay multiplied by this (2x = doubled,
    /// per the "working overtime doubles fatigue decay" rule). Replaces an earlier independent
    /// flat overtime constant so the "doubled" relationship is exact and stays exact if
    /// _fatiguePerWorkDay is retuned.</summary>
    [SerializeField]
    private float _overtimeFatigueMultiplier = 2f;

    /// <summary>Fatigue replenished per rest day (0–100 scale).</summary>
    [SerializeField]
    private float _fatigueReplenishPerRestDay = 20f;

    /// <summary>Fatigue a night at home gives back after a worked day. Without it a normal week (5 x 15 up, 2 x 20 down) climbed
    /// to 100 and stayed there (Mr Savage, 2026-12-22). Only people with a schedule go home, so only they get it.</summary>
    public const float NightRest = 10f;

    /// <summary>Skill points gained per work day (when not on leave).</summary>
    [SerializeField]
    private float _skillPointsPerWorkDay = 0.5f;

    /// <summary>Skill points gained per overtime shift (bonus).</summary>
    [SerializeField]
    private float _skillPointsPerOvertimeDay = 0.3f;

    /// <summary>Safety improvement per work day (skill-based).</summary>
    [SerializeField]
    private float _safetyPerWorkDay = 0.2f;

    // ─── Events ───────────────────────────────────────────────────────────────
    /// <summary>Daily stat tick completed for an employee.</summary>
    public event Action<EmployeeRecord> OnStatsTicked;

    /// <summary>Employee skill increased (data: skill points gained).</summary>
    public event Action<EmployeeRecord, float> OnSkillIncreased;

    /// <summary>Employee fatigue changed critically (near 100 or near 0).</summary>
    public event Action<EmployeeRecord> OnFatigueAlert;

    // ─── Public API ───────────────────────────────────────────────────────────
    /// <summary>
    /// The daily tick, run at every game midnight by <see cref="ShiftDutyService"/> for the day that just ended (2026-12-10:
    /// it used to have no caller and read the real-world weekday). Fatigue scales with the hours actually worked (overtime
    /// hours count double, Tireless / Tires Easily scale it), less a night of rest for scheduled people; a day off recovers more. Morale is no longer a flat -1 per work
    /// day: the day feeds the slow mood meter instead (<see cref="EmployeeMorale.DailyMood"/>).
    /// Unscheduled workers (no shift plan, on the floor around the clock) are counted as one standard shift a day.
    /// </summary>
    public static void DailyTick(EmployeeRecord record, int workedMinutes, int overtimeMinutes, bool scheduled)
    {
        if (record == null) return;
        var s = Instance;
        float perDay = s != null ? s._fatiguePerWorkDay : 15f;
        float otMult = s != null ? s._overtimeFatigueMultiplier : 2f;
        float rest = s != null ? s._fatigueReplenishPerRestDay : 20f;
        float skillDay = s != null ? s._skillPointsPerWorkDay : 0.5f;
        float skillOt = s != null ? s._skillPointsPerOvertimeDay : 0.3f;
        float safetyDay = s != null ? s._safetyPerWorkDay : 0.2f;

        bool onLeave = record.status == EmploymentStatus.OnLeave;
        bool worked = !onLeave && workedMinutes >= 60;
        overtimeMinutes = Mathf.Clamp(overtimeMinutes, 0, workedMinutes);
        const float Block = ShiftPlan.EightHourBlock;

        // ─── Fatigue ──────────────────────────────────────────────────────────
        if (worked)
        {
            float shifts = scheduled ? (workedMinutes - overtimeMinutes) / Block + overtimeMinutes / Block * otMult : 1f;
            record.fatigue = Mathf.Clamp(record.fatigue + perDay * shifts * EmployeeTraits.FatigueFactor(record) - (scheduled ? NightRest : 0f), 0f, 100f);
        }
        else
            record.fatigue = Mathf.Clamp(record.fatigue - rest, 0f, 100f);

        // ─── Skill & Experience (NOT on leave) ────────────────────────────────
        if (worked)
        {
            float skillGain = overtimeMinutes > 0 ? skillDay + skillOt : skillDay;
            AddSkill(record, skillGain);
            if (s != null) s.OnSkillIncreased?.Invoke(record, skillGain);

            record.safety = Mathf.Clamp(record.safety + safetyDay * (record.skill / 100f), 0f, 100f);
        }

        // ─── Mood (the slow meter) ────────────────────────────────────────────
        EmployeeMorale.DailyMood(record, worked);

        // ─── Injury recovery ──────────────────────────────────────────────────
        if (record.isInjured && record.injuryFate == InjuryFate.Recovers && record.injuryRecoveryDaysLeft > 0)
        {
            record.injuryRecoveryDaysLeft--;
            if (record.injuryRecoveryDaysLeft <= 0)
            {
                if (EmployeeLifecycleService.Instance != null) EmployeeLifecycleService.Instance.Recover(record.employeeGuid);   // raises OnRecovered
                record.isInjured = false;
                record.injuryDescription = string.Empty;
            }
        }

        if (s != null)
        {
            s.OnStatsTicked?.Invoke(record);
            if (record.fatigue >= 95f || record.fatigue <= 5f) s.OnFatigueAlert?.Invoke(record);
        }
    }

    /// <summary>The one place where people get better: a day of work, a lesson, a mistake explained. True = reached the next level (one at a time).</summary>
    public static bool AddSkill(EmployeeRecord record, float gain)
    {
        record.skill = Mathf.Clamp(record.skill + gain, 0f, 100f);
        int threshold = 20 + record.skillLevel * 15; // 35, 50, 65, 80 for level 2, 3, 4, 5
        if (record.skill < threshold || record.skillLevel >= 5) return false;
        record.skillLevel++;
        if (Application.isPlaying) EmployeeCareer.Note(record, $"Reached level {record.skillLevel}", 1);
        return true;
    }

    /// <summary>Old entry point (Editor context menu): one standard worked day.</summary>
    public void TickDay(EmployeeRecord record) => DailyTick(record, ShiftPlan.EightHourBlock, 0, true);

    public void TickDayForAll()
    {
        var registry = EmployeeRegistry.Instance;
        if (registry == null) return;
        foreach (var identity in registry.All)
            if (identity?.Record != null) TickDay(identity.Record);
    }

    /// <summary>Today's day of the week in the OLD EmployeeWorkSchedule convention (0 = Monday .. 6 = Sunday), from the
    /// GAME day now (game day 1 is a Sunday), not the real-world weekday.</summary>
    public static int GetCurrentDayOfWeek() => (GameWeek.DayOfWeek(GameWeek.Today) + 6) % 7;

    // ─── Accessors for tuning ─────────────────────────────────────────────────
    public float GetFatiguePerWorkDay() => _fatiguePerWorkDay;
    public void SetFatiguePerWorkDay(float value) => _fatiguePerWorkDay = value;

    public float GetOvertimeFatigueMultiplier() => _overtimeFatigueMultiplier;
    public void SetOvertimeFatigueMultiplier(float value) => _overtimeFatigueMultiplier = value;

    public float GetFatigueReplenishPerRestDay() => _fatigueReplenishPerRestDay;
    public void SetFatigueReplenishPerRestDay(float value) => _fatigueReplenishPerRestDay = value;

    public float GetSkillPointsPerWorkDay() => _skillPointsPerWorkDay;
    public void SetSkillPointsPerWorkDay(float value) => _skillPointsPerWorkDay = value;

    // ─── Editor Debug ─────────────────────────────────────────────────────────
#if UNITY_EDITOR
    [ContextMenu("Tick Day for All Employees")]
    private void EditorTickDayForAll()
    {
        TickDayForAll();
        Debug.Log("[EmployeeStatSystem] Daily tick completed for all employees.");
    }
#endif
}
