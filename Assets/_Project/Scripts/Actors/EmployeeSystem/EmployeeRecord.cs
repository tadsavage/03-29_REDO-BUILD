// METADATA file_path: Assets/1. Scripts/7. EmployeeSystem/EmployeeRecord.cs
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// ─── Employment status ────────────────────────────────────────────────────────
public enum EmploymentStatus
{
    Active,       // Working normally
    OnLeave,      // Scheduled time off
    Injured,      // Hurt — cannot work
    Suspended,    // Disciplinary hold
    Terminated,   // Fired
    Resigned,     // Quit
    Deceased,     // Gone for good
    MedicallyRetired   // Hurt too badly to work again
}

/// <summary>How an injury ends when they will not be back. Set at the accident; they leave the staff list once they are off the property.</summary>
public enum InjuryFate { Recovers, OutForGood, Died }

// ─── Work schedule ────────────────────────────────────────────────────────────
public enum WorkShift
{
    Day,          // 08:00 – 16:00
    Evening,      // 16:00 – 00:00
    Night,        // 00:00 – 08:00
    Flexible      // No fixed shift
}

[Serializable]
public class EmployeeRecord : ISerializationCallbackReceiver
{
    // Saves written before the old "Loader" role was retired hold its integer value (3) — turn it into
    // DockStockerOperator the moment the record is read, so no code ever sees a role that no longer exists.
    public void OnBeforeSerialize() { }
    public void OnAfterDeserialize() { role = role.Normalize(); }

    // ─── Identity ─────────────────────────────────────────────────────────────
    public string employeeGuid;
    public string employeeName;
    public string employeeId;
    public string employeeIdPrefix;
    public EmployeeGender gender;

    // ─── Role ─────────────────────────────────────────────────────────────────
    public EmployeeRole role; // = EmployeeRole.OrderSelector;

    /// <summary>Current job assignment chosen via the Actions dropdown. Defaults to Patrol
    /// (value 0) for legacy records/saves predating this field.</summary>
    public EmployeeAssignment currentAssignment;

    // ─── Stats (0–100) ────────────────────────────────────────────────────────
    public float fatigue;
    public float safety;
    public float morale;
    public float skill;
    /// <summary>1 to 20 (GrowthRules). The skill number above is worked out from it.</summary>
    public int   skillLevel;
    /// <summary>Experience toward the next level and the skills learned with the points (2026-12-25).</summary>
    public EmployeeGrowth growth = new EmployeeGrowth();
    /// <summary>Accident risk 0-100: work fills it, rest empties it (AccidentService, 2026-12-22).</summary>
    public float accidentRisk;
    /// <summary>Coffees the player sent them for since they came in: each helps less.</summary>
    public int   coffeesThisShift;
    /// <summary>Recovered from an injury and not greeted yet: the crew does when they are back at work.</summary>
    public bool  welcomeBack;

    // ─── Asset keys ───────────────────────────────────────────────────────────
    public string avatarResourceKey;
    public string jobIconResourceKey;

    // ─── Employment status ────────────────────────────────────────────────────
    public EmploymentStatus status;

    // ─── Salary & wages ───────────────────────────────────────────────────────
    /// <summary>Hourly wage in dollars.</summary>
    public float hourlyWage;

    /// <summary>Total wages paid out to this employee (lifetime, for accounting).</summary>
    public float totalWagesPaid;

    // ─── Dates (stored as ISO-8601 strings for JSON serialisation) ────────────
    /// <summary>Date the employee was hired. Set once at generation time.</summary>
    public string hireDateIso;

    /// <summary>Date the employee left (terminated/resigned/deceased). Empty while active.</summary>
    public string separationDateIso;

    // ─── Schedule ─────────────────────────────────────────────────────────────
    public WorkShift shift;

    /// <summary>Days the employee is scheduled to work. Bit-flags: 0=Sun,1=Mon,...,6=Sat.</summary>
    public int scheduledDaysMask;

    // ─── Injury ───────────────────────────────────────────────────────────────
    public bool  isInjured;

    /// <summary>Human-readable description of the injury (e.g. "Forklift incident").</summary>
    public string injuryDescription;

    /// <summary>Number of in-game days remaining before the employee can return to work.</summary>
    public int   injuryRecoveryDaysLeft;
    public InjuryFate injuryFate;

    /// <summary>"Back in 2 days." and so on, for cards and the log.</summary>
    public string RecoveryText => injuryFate == InjuryFate.Died ? "Died on the job." : injuryFate == InjuryFate.OutForGood ? "Will never work again."
        : $"Back in {Mathf.Max(1, injuryRecoveryDaysLeft)} day{(injuryRecoveryDaysLeft > 1 ? "s" : "")}.";

    // ─── Work Schedule ────────────────────────────────────────────────────────
    /// <summary>Weekly schedule defining shifts, overtime, and availability.</summary>
    public EmployeeWorkSchedule workSchedule;

    // ─── Shifts, mood and traits (2026-12-10, Docs/Shifts_Morale_Traits_Design.md) ───
    /// <summary>The weekly plan in force. No shifts in it = unscheduled: works around the clock (the old behaviour).</summary>
    public ShiftPlan shiftPlan = new ShiftPlan();
    /// <summary>A confirmed change waiting out its 48 h notice; rules from <see cref="pendingEffectiveDay"/> on.</summary>
    public ShiftPlan pendingShiftPlan = new ShiftPlan();
    public int pendingEffectiveDay = -1;
    public ShiftPreference shiftPreference;
    public bool traitsRolled;
    /// <summary>Game day this person started (set the first time traits are rolled). Seniority and trait growth read it.</summary>
    public int hireGameDay = -1;
    /// <summary>The boss as they last saw them (BossLookRules.Memory). Empty = never took notice yet.</summary>
    public string seenBossLook = "";
    public List<TraitSlot> traits = new();
    /// <summary>The slow background mood, -100..+100. Shifts where morale settles by a tenth of this.</summary>
    public float moodBalance;
    /// <summary>Safe, schedule, appreciated, fun (2026-12-23). Base morale drifts toward their average: read them through EmployeeFeelings.</summary>
    public FeelingState feelings = new FeelingState();
    /// <summary>The drag-out office they last sat in (RoomRecord.id): a roomy one makes them feel appreciated.</summary>
    public string officeRoom = "";
    /// <summary>Raise requests and how close they are to quitting (JobTalkService, 2026-12-23).</summary>
    public JobTalk jobTalk = new JobTalk();
    /// <summary>Talks, promises and fear after a survey (SurveyService).</summary>
    public SurveyTalk surveyTalk = new SurveyTalk();
    /// <summary>Write-ups, where they stand on the ladder, and how much the crew likes them (HrService, 2026-12-23).</summary>
    public HrFile hr = new HrFile();
    /// <summary>Supervisors only: how they lead (2026-12-24). Read through SupervisorService.TraitsOf.</summary>
    public Leadership lead = new Leadership();
    /// <summary>What this person thinks of each supervisor.</summary>
    public List<BossOpinion> bossOpinions = new();
    /// <summary>Praise, lessons and coaching from supervisors. Read through SupervisorCoaching.Of.</summary>
    public Taught taught = new Taught();
    /// <summary>Asked overtime: at work from .. until these absolute game minutes (TotalMinutesElapsed).</summary>
    public long overtimeFromMinute = -1;
    public long overtimeUntilMinute = -1;
    /// <summary>Sent home early: off until this absolute game minute.</summary>
    public long sentHomeUntilMinute = -1;
    /// <summary>Minutes on duty / in overtime since the last game midnight (read by the daily stat tick).</summary>
    public int minutesWorkedToday;
    public int overtimeMinutesToday;
    /// <summary>Off-preference shifts already charged, by absolute day (so a shift costs its -2 once).</summary>
    public int lastOffPreferenceChargeDay = -1;
    /// <summary>The colour of this person's car as "#RRGGBB", rolled the first time they drive in and kept for good
    /// (EmployeeCarService.ColorFor). Empty = no car yet.</summary>
    public string carColorHex;
    /// <summary>Which guard post a Security guard on "Work at Guard Shack" holds (GuardPost): 0 = in the shack (inbound gate),
    /// 1 = out front on the outbound gate. Kept so a load puts each guard back where they were (2026-12-17).</summary>
    public int guardPostSlot;
    /// <summary>Security only (GuardStats, 2026-12-17): 1-10, 0 = not rolled yet (rolled on first read and kept).
    /// Vigilance = faster gate checks, rarely dozes; Intimidation = fired workers' gate tantrums are shorter.</summary>
    public int vigilance, intimidation;
    /// <summary>Security only: how they behave on patrol (GuardPatrolRules, 2026-12-25). None = not rolled yet.</summary>
    public GuardStyle guardStyle;
    /// <summary>When a patrolling guard last bothered this person, so nobody is bothered all day.</summary>
    public GuardHassle guardHassle = new GuardHassle();
    /// <summary>Buyer experience: one point per purchase order she places for the player. Buyer II from <see cref="BuyerService.LevelTwoAt"/> points.</summary>
    public int buyerXp;

    /// <summary>Work record + history for the Employee List (2026-12-16). Null in older saves until first touched.</summary>
    public EmployeeCareer career = new EmployeeCareer();

    // ─── Last-known world transform (save/restore of roaming position) ────────────
    // Captured at save time so a loaded employee resumes exactly where they were instead of
    // teleporting back to the spawn point. hasSavedPosition is false for freshly hired staff
    // and for saves made before this field existed → those spawn at the spawn point.
    public float posX, posY, posZ;
    public float rotY;
    public bool  hasSavedPosition;

    // ─── MHE boarding (save/restore of operator↔vehicle pairing) ──────────────
    // Captured at save time from EmployeeIdentity.AssignedSlot's PlacedObject grid cell — the
    // vehicle's grid cell is stable across save/load (it's restored to the exact same cell via
    // the normal placedObjects pipeline), so it doubles as a durable vehicle identifier without
    // needing a new GUID system. hasBoardedVehicle false / grid -1,-1 = was on-foot at save time.
    public bool hasBoardedVehicle;
    public int  boardedVehicleGridX = -1;
    public int  boardedVehicleGridY = -1;
    public float boardedVehicleWorldX, boardedVehicleWorldY, boardedVehicleWorldZ;

    // ─── Per-employee appearance overrides ("Pimp My Employee", 2026-09-27) ───────────
    // Forces a SPECIFIC part into one of ModularAvatarAssembler.EditableOverrideKeys' cosmetic
    // categories (hair, hardhat, headphones, facial hair) instead of that category's normal random
    // roll. Deliberately scoped to cosmetics only — clothing/skin color aren't editable yet (no
    // per-part color-swap application exists at runtime). A List, not a Dictionary, because
    // Dictionary doesn't round-trip through this project's JSON save system the way a plain
    // serializable class does. Only employees someone has actually edited carry any entries here —
    // everyone else keeps rolling their normal GUID-seeded random look untouched.
    [Serializable]
    public class AvatarOverride
    {
        public string key;        // one of ModularAvatarAssembler.EditableOverrideKeys
        public string objectName; // the part's AvatarPartLibrary.Part.objectName, or "" for explicitly none/bald/removed
    }
    public List<AvatarOverride> avatarOverrides = new();

    public string GetAvatarOverride(string key) => avatarOverrides.FirstOrDefault(o => o.key == key)?.objectName;

    public void SetAvatarOverride(string key, string objectName)
    {
        var existing = avatarOverrides.FirstOrDefault(o => o.key == key);
        if (existing != null) existing.objectName = objectName;
        else avatarOverrides.Add(new AvatarOverride { key = key, objectName = objectName });
    }

    public void ClearAvatarOverride(string key) => avatarOverrides.RemoveAll(o => o.key == key);

    /// <summary>Converts to the plain dictionary ModularAvatarAssembler.Build's override
    /// parameter expects.</summary>
    public Dictionary<string, string> AvatarOverridesDict() =>
        avatarOverrides.ToDictionary(o => o.key, o => o.objectName);

    // ─── Constructor ──────────────────────────────────────────────────────────
    public EmployeeRecord()
    {
        employeeGuid = Guid.NewGuid().ToString();
        status = EmploymentStatus.Active;
        workSchedule = new EmployeeWorkSchedule();
    }

    // ─── Helpers ──────────────────────────────────────────────────────────────
    public bool IsAvailableForWork =>
        status == EmploymentStatus.Active && !isInjured;

    public EmployeeRecord Clone() => (EmployeeRecord)MemberwiseClone();
}
