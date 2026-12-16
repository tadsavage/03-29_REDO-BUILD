# Phase 1: Clock, Shifts, Hourly Tick, Morale Ledger Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Employees' fatigue and morale update every game hour from the game clock, with morale driven by a per-employee ledger of effects, and an understaffed shift is flagged and charged.

**Architecture:** Pure logic (shift hours, fatigue math, ledger math, staffing check) lives in a new dependency-free assembly `GameCore.Stats` so EditMode tests can reach it, since the project has no other asmdefs. Thin Unity-side classes (`StatTuning`, `MoraleService`, `EmployeeStatSystem`, `StaffingMonitor`) call that logic and talk through the existing `EventManager` / `ServiceLocator`.

**Tech Stack:** Unity 6, C#, Unity Test Framework (EditMode, NUnit), `JsonUtility` for saves.

**Spec:** `docs/superpowers/specs/2026-12-15-morale-ledger-design.md` (sections 1 to 11 and 12.3 first bullet. Section 12.1 and 12.2 are later phases, not this plan.)

## Global Constraints

- Shift hours (tunable): Day 06–14, Evening 14–22, Night 22–06. `WorkShift.Flexible` means unscheduled.
- Evening morale penalty is exactly `eveningPenaltyMultiplier` (default 0.5) times the Night penalty.
- Game day-of-week: `(day - 1) % 7`, 0 = Monday. The clock starts at Day 1 (`GameContext` calls `new SimulationTimeService(1, 8, 0)`).
- Event ids follow `GameEvents` const-string style, payloads are plain classes or structs under `GameCore.Events.Payloads`.
- No magic numbers in code: every rate, threshold and penalty comes from `StatTuning`.
- Old saves must load: a null `moraleEffects` list is treated as empty everywhere.
- Rats, parking, fights, break room, buying are out of scope. Accidents in this plan are a preview only: no injury, no sent-home, no damage (spec 12.5).
- Unity cannot run in the cloud session. Tasks marked **(Editor)** need the user to run Test Runner or Play Mode.

## Plan decisions (fill gaps the spec left open)

- Morale baseline is 50. Target = clamp(baseline + sum of live steady and timed effects, 0, 100).
- Morale moves toward target by at most `maxMoraleStepPerHour` (default 2) per hour. One-shots apply instantly then are dropped.
- A Night shift that starts on day D runs until 06:00 on day D+1 and counts as day D's shift.
- Understaffed stress applies to every employee currently on shift while any shift that day has zero scheduled employees.
- Old per-day constants convert to per-hour by dividing by 8 (an 8-hour shift): work 15/8, overtime 25/8, rest 20/24 off shift.
- Placeholder defaults: night morale effect -4, understaffed stress -3, short-notice -5 for 24 hours, understaffed penalty $500 per unstaffed shift per day.

## Review Focus

- Accident roll with zero or one on-shift employee (two-person accidents must be skipped) and with the chance never exceeding 1 (Task 8).
- A Night shift crossing midnight: hour 02 on Tuesday belongs to Monday's Night shift (Task 1).
- The game skipping several hours in one update, or a paused game: no hour is double-ticked or lost (Task 5).
- Old saves with no `moraleEffects` field, or an empty list (Task 4).
- One employee in a role or zero employees: pay fairness must not divide by zero (Task 5).
- The same `sourceId` added twice must replace, not stack (Task 2). Morale must stay within 0 to 100 (Task 2).
- Employees on leave, injured, or terminated must not gain skill or count as staffing (Task 5, Task 6).

---

## File Structure

New (all under `Assets/_Project/Scripts/Actors/EmployeeSystem/Stats/`):
- `GameCore.Stats.asmdef` — dependency-free assembly, auto-referenced.
- `ShiftClock.cs` — shift hours, on-shift test, day-of-week from game day.
- `MoraleEffect.cs`, `MoraleLedger.cs` — effect data and pure ledger math.
- `StatRates.cs` — plain serializable struct of all rates, passed into pure logic.
- `StatMath.cs` — per-hour fatigue, skill, pay fairness, short-notice math.
- `StaffingCheck.cs` — finds unstaffed shifts from per-shift counts.
- `StatTuning.cs` — ScriptableObject that produces a `StatRates`. (Assembly-CSharp)
- `MoraleService.cs` — `Add`/`SetSteady`/`Remove` per record, publishes events. (Assembly-CSharp)
- `StaffingMonitor.cs` — hourly staffing check, toast, daily penalty. (Assembly-CSharp)

New (Task 8): `.../Stats/AccidentMath.cs`, `AccidentCatalog.cs` (ScriptableObject, Assembly-CSharp), `AccidentPreview.cs`.

Modified: `EmployeeRecord.cs`, `EmployeeStatSystem.cs`, `EmployeeScheduleManager.cs`, `GameEvents.cs`, `GameContext.cs`, `CLAUDE.md`.

Tests: `Assets/_Project/Tests/EditMode/GameCore.Stats.Tests.asmdef` plus one test file per task below.

---

### Task 1: Assemblies and ShiftClock

**Files:**
- Create: `.../Stats/GameCore.Stats.asmdef`, `.../Stats/ShiftClock.cs`
- Create: `Assets/_Project/Tests/EditMode/GameCore.Stats.Tests.asmdef`, `Assets/_Project/Tests/EditMode/ShiftClockTests.cs`
- Modify: `EmployeeRecord.cs` (fix the `WorkShift` comment hours to 06–14 / 14–22 / 22–06)

**Interfaces:**
- Produces: `namespace GameCore.Stats; public enum ShiftKind { Day, Evening, Night }`; `public static class ShiftClock` with `int DayOfWeek(int gameDay)`, `bool IsOnShift(ShiftKind shift, int hour)`, `ShiftKind? ShiftForHour(int hour)`, `int ScheduledDayForHour(ShiftKind shift, int hour, int gameDay)`, `int StartHour(ShiftKind)`, `int EndHour(ShiftKind)`. Hours are fixed defaults here. Task 3 makes them tunable by passing `ShiftHours` (struct with three start hours).
- The asmdef `GameCore.Stats` has no references and `autoReferenced: true`. The test asmdef references `GameCore.Stats`, `UnityEngine.TestRunner`, `UnityEditor.TestRunner`, includes only the `Editor` platform.

- [ ] **Step 1: Write failing tests** in `ShiftClockTests.cs`: `DayOfWeek(1)==0`, `DayOfWeek(8)==0`, `DayOfWeek(7)==6`; `IsOnShift(Night, 23)`, `IsOnShift(Night, 2)`, `!IsOnShift(Night, 6)`, `IsOnShift(Day, 6)`, `!IsOnShift(Day, 14)`, `IsOnShift(Evening, 14)`; `ScheduledDayForHour(Night, 2, gameDay: 9) == 8` (after midnight belongs to the previous day), `ScheduledDayForHour(Night, 23, 9) == 9`, `ScheduledDayForHour(Day, 7, 9) == 9`.
- [ ] **Step 2:** Create both asmdefs and run EditMode tests **(Editor)**. Expected: tests fail to compile or fail (`ShiftClock` missing).
- [ ] **Step 3:** Implement `ShiftClock` with the signatures above. Night wraps midnight (`hour >= 22 || hour < 6`).
- [ ] **Step 4:** Run the tests **(Editor)**. Expected: all pass.
- [ ] **Step 5:** Commit: `git add Assets/_Project/Scripts/Actors/EmployeeSystem/Stats Assets/_Project/Tests && git commit -m "Add GameCore.Stats assembly and ShiftClock"`.

### Task 2: MoraleEffect and MoraleLedger

**Files:** Create `.../Stats/MoraleEffect.cs`, `.../Stats/MoraleLedger.cs`, `Tests/EditMode/MoraleLedgerTests.cs`.

**Interfaces:**
- Produces: `[Serializable] public class MoraleEffect { public string sourceId; public float value; public MoraleEffectKind kind; public long expiresAtMinute; }`; `public enum MoraleEffectKind { Steady, Timed, OneShot }`; `public static class MoraleLedger` with `void Add(ref List<MoraleEffect> effects, MoraleEffect e)` (creates the list if null, replaces any effect with the same `sourceId`), `bool Remove(List<MoraleEffect> effects, string sourceId)`, `float Target(List<MoraleEffect> effects, long nowMinute, float baseline)`, `float Tick(ref List<MoraleEffect> effects, float morale, long nowMinute, float baseline, float maxStepPerHour)`.

- [ ] **Step 1: Write failing tests:** (a) adding `{id:"a", value:-4, Steady}` twice leaves one effect; (b) `Target(null, 0, 50) == 50`; (c) `Target` with steady -4 and timed -5 expiring at minute 100 returns 41 at minute 50 and 46 at minute 100 (expired effect excluded at `>=`); (d) `Tick` from morale 50 with target 41 and step 2 returns 48; (e) a OneShot of +10 raises morale by 10 once and is gone from the list afterwards; (f) `Tick` result is always within 0 to 100 for an effect of -500 and for +500; (g) `JsonUtility.FromJson` of a holder class whose JSON lacks the effects field yields a null list and `Tick(ref null...)` returns morale unchanged toward baseline without throwing; (h) expired Timed effects are removed from the list by `Tick`.
- [ ] **Step 2:** Run **(Editor)**. Expected: FAIL (types missing).
- [ ] **Step 3:** Implement the signatures above. One-shots are summed into morale first, then the step toward target is applied.
- [ ] **Step 4:** Run **(Editor)**. Expected: all pass.
- [ ] **Step 5:** Commit `"Add MoraleEffect and MoraleLedger"`.

### Task 3: StatRates, StatTuning, StatMath

**Files:** Create `.../Stats/StatRates.cs`, `.../Stats/StatMath.cs`, `.../Stats/StatTuning.cs`, `Tests/EditMode/StatMathTests.cs`.

**Interfaces:**
- Consumes: `ShiftClock`, `MoraleLedger`.
- Produces: `[Serializable] public struct StatRates` with fields: `int dayStart, eveningStart, nightStart` (6, 14, 22); `float fatiguePerHourWork` (15/8), `fatiguePerHourOvertime` (25/8), `fatigueRecoverPerHourOff` (20/24), `nightFatigueMultiplier` (1.25), `consecutiveDayFatigueBonus` (0.05 per extra day, capped by `consecutiveDayCap` = 7), `skillPerHourWork` (0.5/8), `skillPerHourOvertimeBonus` (0.3/8), `safetyPerHourWork` (0.2/8), `lowMoraleSkillFloor` (0.25, XP multiplier at morale 0; 1.0 at morale 50 and above), `moraleBaseline` (50), `maxMoraleStepPerHour` (2), `nightMoraleEffect` (-4), `eveningPenaltyMultiplier` (0.5), `overtimeMoraleEffect` (-3), `understaffedStressEffect` (-3), `shortNoticeEffect` (-5), `shortNoticeDurationHours` (24), `shortNoticeThresholdHours` (12), `payFairnessScale` (10), `payFairnessMaxMagnitude` (5), `understaffedPenaltyPerShift` (500), `accidentBaseChancePerHour` (0.002), `accidentRateMultiplier` (1.0), `accidentFatigueWeight` (1.0), `accidentMoraleWeight` (0.5), `accidentsEnabled` (true).
- `StatTuning : ScriptableObject` with `[CreateAssetMenu(menuName="Game/Stat Tuning")]`, the same fields as inspector values, and `StatRates ToRates()`. `static class StatMath`: `float FatigueDelta(bool onShift, bool overtime, ShiftKind? shift, int consecutiveDays, in StatRates r)`, `float ShiftMoraleEffect(ShiftKind shift, in StatRates r)` (Night = nightMoraleEffect, Evening = nightMoraleEffect * eveningPenaltyMultiplier, Day = 0), `float PayFairnessEffect(float wage, float roleAverageWage, in StatRates r)`, `bool IsShortNotice(long nowMinute, long shiftStartMinute, in StatRates r)`, `float MoraleSkillMultiplier(float morale, in StatRates r)`.

- [ ] **Step 1: Write failing tests:** Night effect -4, Evening -2, Day 0 with defaults; Evening equals `0.5 * Night` for a custom `nightMoraleEffect` of -10 (-5); `FatigueDelta(onShift:true, overtime:false, Day, 1, r) == 15f/8`; overtime exceeds normal; Night exceeds Day by 1.25; consecutive days of 3 adds 10%, and 30 days is capped at the same as 7; off shift is negative; `PayFairnessEffect(10, 10) == 0`, `(5, 10)` is negative, `(20, 10)` is positive and never exceeds ±5, `(10, 0) == 0` (no division by zero); `IsShortNotice(now, now+11h) == true`, `(now, now+13h) == false`; `MoraleSkillMultiplier(0) == 0.25`, `(25) == 0.625`, `(50) == 1`, `(100) == 1`, and a NaN morale returns 1.
- [ ] **Step 2:** Run **(Editor)**. Expected: FAIL.
- [ ] **Step 3:** Implement. `StatTuning.ToRates()` copies fields. Create the asset `Assets/_Project/Settings/StatTuning.asset` **(Editor)** with defaults.
- [ ] **Step 4:** Run **(Editor)**. Expected: pass.
- [ ] **Step 5:** Commit `"Add StatRates, StatTuning and StatMath"`.

### Task 4: EmployeeRecord fields and MoraleService

**Files:** Modify `EmployeeRecord.cs`, `GameEvents.cs`; create `.../Stats/MoraleService.cs`, `Tests/EditMode/MoraleSerializationTests.cs`.

**Interfaces:**
- Consumes: `MoraleLedger`, `MoraleEffect`, `EventManager.Publish<T>`.
- Produces: on `EmployeeRecord`: `public List<MoraleEffect> moraleEffects;` and `public int consecutiveDaysWorked;` (both default to null / 0, no constructor initialisation, so old saves load with defaults). `GameEvents.Morale` with `OnEffectAdded`, `OnEffectRemoved` (strings `"Morale.OnEffectAdded"`, `"Morale.OnEffectRemoved"`), and `MoraleEffectChanged { string employeeGuid; MoraleEffect effect; }` payload under `GameCore.Events.Payloads`. `public class MoraleService : IService` with `void Add(EmployeeRecord r, MoraleEffect e)`, `void SetSteady(EmployeeRecord r, string sourceId, float value)` (value 0 removes the effect), `void Remove(EmployeeRecord r, string sourceId)`, `void HourlyTick(EmployeeRecord r, long nowMinute, in StatRates rates)`.

- [ ] **Step 1: Write failing test** in `MoraleSerializationTests.cs` (using a mirror class in the test file with the same `List<MoraleEffect>` shape, since `EmployeeRecord` lives in Assembly-CSharp): JSON `{}` deserialises to null effects; a list with one Timed effect round-trips through `JsonUtility.ToJson`/`FromJson` with every field intact.
- [ ] **Step 2:** Run **(Editor)**. Expected: pass or fail on the missing asmdef reference. Fix references if needed.
- [ ] **Step 3:** Add the record fields. Implement `MoraleService` over `MoraleLedger`; publish `OnEffectAdded` only when the effect value changed or is new, and `OnEffectRemoved` on removal or expiry.
- [ ] **Step 4:** Open the project **(Editor)**, confirm there are no compile errors, load an existing save, and confirm employees load with no errors.
- [ ] **Step 5:** Commit `"Add morale fields to EmployeeRecord and MoraleService"`.

### Task 5: Hourly tick in EmployeeStatSystem

**Files:** Modify `EmployeeStatSystem.cs`; create `Tests/EditMode/HourlyTickLogicTests.cs`.

**Interfaces:**
- Consumes: `ShiftClock`, `StatMath`, `MoraleService`, `StatTuning`, `SimulationTimeData { Hour, Minute, Day }`, `EventManager.Subscribe<SimulationTimeData>(GameEvents.Time.OnHourChanged, ...)`.
- Produces: `public void TickHour(EmployeeRecord r, int hour, int day, long nowMinute)`; removes `TickDay`, `TickDayForAll` and the per-day inspector fields (nothing else in the project calls them). Keeps `OnStatsTicked`, `OnSkillIncreased`, `OnFatigueAlert`. Add `[SerializeField] StatTuning _tuning;`.
- Pure helper in `GameCore.Stats`: `static int HoursToTick(long lastTickedAbsHour, long currentAbsHour)` returning `current - last` clamped to 0..48, so skipped hours are caught up and a paused clock ticks nothing.

- [ ] **Step 1: Write failing tests** for `HoursToTick`: same hour returns 0; next hour returns 1; a jump of 5 returns 5; a jump of 500 returns 48; a negative difference (loaded earlier save) returns 0.
- [ ] **Step 2:** Run **(Editor)**. Expected: FAIL.
- [ ] **Step 3:** Implement `HoursToTick`, then `TickHour`. Per record, skip anything that is not `Active` or `OnLeave`, and give skill only to `Active`. Determine `onShift` from `record.workSchedule.GetShift(ShiftClock.DayOfWeek(ShiftClock.ScheduledDayForHour(...)))` mapped to `ShiftKind`. Apply `FatigueDelta`, skill (multiplied by `MoraleSkillMultiplier(record.morale, rates)`) and safety per hour, update `consecutiveDaysWorked` once at the day change when the employee had any on-shift hour, then call `SetSteady` for `"shift.night"`/`"shift.evening"` (`ShiftMoraleEffect`), `"overtime"`, `"pay"` (role average computed from `EmployeeRegistry.Instance.All` for the same role, 0 when fewer than two), and finally `MoraleService.HourlyTick`. Subscribe in `OnEnable`, unsubscribe in `OnDisable`.
- [ ] **Step 4:** Run the tests **(Editor)**, then Play Mode: hire two employees, set one to Night, let the clock pass an hour, and confirm morale and fatigue change and the Console has no errors.
- [ ] **Step 5:** Commit `"Hourly stat tick driven by the game clock"`.

### Task 6: Understaffed shifts

**Files:** Create `.../Stats/StaffingCheck.cs`, `.../Stats/StaffingMonitor.cs`, `Tests/EditMode/StaffingCheckTests.cs`; modify `GameEvents.cs`.

**Interfaces:**
- Consumes: `ShiftKind`, `MoneyService.RemoveCapital(int, string)`, `UIToast` (`Assets/_Project/Scripts/UI_UX/Toast.cs`, use its existing show method), `EmployeeRegistry.All`.
- Produces: `static class StaffingCheck { static List<ShiftKind> FindUnstaffed(int dayDay, int dayEvening, int dayNight) }` taking scheduled-employee counts per shift for one day. `GameEvents.Staffing.OnShiftUnderstaffed` with payload `ShiftUnderstaffed { int day; ShiftKind shift; }`. `StaffingMonitor : MonoBehaviour` subscribes to `OnHourChanged` and `OnDayChanged`.

- [ ] **Step 1: Write failing tests:** `FindUnstaffed(1,1,1)` is empty; `(1,0,1)` returns `[Evening]`; `(0,0,0)` returns all three in order Day, Evening, Night.
- [ ] **Step 2:** Run **(Editor)**. Expected: FAIL.
- [ ] **Step 3:** Implement `StaffingCheck`, then `StaffingMonitor`: count only employees that are `Active`, not injured, and scheduled that day. At each hour change, if any shift is unstaffed, publish once per shift per day, show a toast, and call `SetSteady("understaffed", understaffedStressEffect)` on employees currently on shift (clear it when all shifts are staffed). At day change, charge `understaffedPenaltyPerShift` per unstaffed shift with reason `"Understaffed shift"`.
- [ ] **Step 4:** Run tests **(Editor)**. In Play Mode with employees only on Day shift, confirm a toast appears, the event fires once per shift per day, and money drops at midnight.
- [ ] **Step 5:** Commit `"Flag and charge understaffed shifts"`.

### Task 7: Short-notice schedule changes

**Files:** Modify `EmployeeScheduleManager.cs`.

**Interfaces:** Consumes `StatMath.IsShortNotice`, `MoraleService.Add`, `EmployeeScheduleManager.OnScheduleChanged` (read its current signature first). Produces: a Timed effect `sourceId = "schedule.shortNotice"`, `value = shortNoticeEffect`, `expiresAtMinute = now + shortNoticeDurationHours * 60`.

- [ ] **Step 1:** Read `OnScheduleChanged` and where it is raised. Subscribe a handler in `StaffingMonitor` or the stat system (no direct coupling from the schedule code to the morale code).
- [ ] **Step 2:** Compute the next start of the new shift in minutes using `ShiftClock`; if `IsShortNotice`, add the effect.
- [ ] **Step 3:** Play Mode **(Editor)**: change an employee's shift to one starting in under 12 game hours, confirm the effect appears (log it via `GameEvents.Morale.OnEffectAdded`) and expires after 24 game hours.
- [ ] **Step 4:** Commit `"Short-notice schedule change morale effect"`.

### Task 8: Accident preview (messages and sound only)

**Files:** Create `.../Stats/AccidentMath.cs`, `.../Stats/AccidentCatalog.cs`, `.../Stats/AccidentPreview.cs`, `Tests/EditMode/AccidentMathTests.cs`; modify `GameEvents.cs`.

**Interfaces:**
- Consumes: `StatRates`, `EmployeeRegistry.All`, `UIToast`, `AudioManager.Play(string)`.
- Produces: `[Serializable] public class AccidentEntry { string id; string template; bool needsSecondEmployee; AccidentSeverity severity; float weight; }` and `enum AccidentSeverity { Minor, Serious, Severe }`; `static class AccidentMath` with `float HourlyChance(float safety, float fatigue, float morale, in StatRates r)` (0 when `accidentsEnabled` is false, never above 1), `int PickEntry(IReadOnlyList<float> weights, float roll01)`, `string Format(string template, string a, string b)` (replaces `{A}` and `{B}`). `GameEvents.Accident.OnAccident` with payload `AccidentReported { string employeeGuid, otherGuid; string message; AccidentSeverity severity; int day; }`. `AccidentPreview : MonoBehaviour` subscribes to `OnHourChanged` and `OnDayChanged`, keeps `List<AccidentReported> log` (last 200) and `int accidentsToday`, shows a toast, plays sound `"accident_alert"`, and logs `"Accidents today: N"` at day change.
- Catalog starter entries (weights tunable): collision (needs two, Severe: "{A} ran into {B}. {A} is hurt. {B} is hurt. The accident is severe. Both were sent home pending investigation."); rack strike (Serious: "{A} hit the rack. The rack is damaged. Every location on it must be emptied to prevent a collapse."); pallet dropped (Minor: "{A} dropped a pallet. Product is scattered across the aisle."); reach truck tipped on a turn (Serious: "{A} tipped a reach truck taking a corner too fast. {A} is shaken up."); slipped on a spill (Minor: "{A} slipped on a spill and landed hard."); back strain (Minor: "{A} strained their back lifting a case."); clipped a column (Minor: "{A} clipped a support column. The column has a new dent."); backed into the dock door (Serious: "{A} backed a forklift into the dock door. The door is stuck open.").

- [ ] **Step 1: Write failing tests:** `HourlyChance(100, 0, 100, r)` is lower than `HourlyChance(0, 100, 0, r)`; `HourlyChance(0, 100, 0, r with accidentRateMultiplier 1000)` is `<= 1`; with `accidentsEnabled=false` it returns 0; `PickEntry([1,1,2], 0f) == 0`, `([1,1,2], 0.99f) == 2`, `([0,0,5], 0.1f) == 2` (zero weights never picked); `Format("{A} ran into {B}.", "Joe", "Bill") == "Joe ran into Bill."`; `Format` with a null name inserts `"someone"` instead of throwing.
- [ ] **Step 2:** Run **(Editor)**. Expected: FAIL.
- [ ] **Step 3:** Implement. In `AccidentPreview`, only `Active`, non-injured employees on shift roll. If only one is on shift, skip entries with `needsSecondEmployee`. Create `Assets/_Project/Settings/AccidentCatalog.asset` **(Editor)** with the starter entries, and add a sound named `accident_alert` to the `SoundDefinition` (use any existing clip as a placeholder until the user picks one).
- [ ] **Step 4:** Run tests **(Editor)**. Play Mode: set `accidentRateMultiplier` high, confirm toasts, sound and the inspector log appear, nobody is injured, and nobody leaves their shift.
- [ ] **Step 5:** Commit `"Accident preview: messages and sound only"`.

### Task 9: Wiring, docs and manual test pass

**Files:** Modify `GameContext.cs`, `CLAUDE.md`.

- [ ] **Step 1:** In `GameContext.Awake`, create `MoraleService` and register it with `ServiceLocator.Register<MoraleService>(...)` next to the other services. Ensure scene objects `AccidentPreview` (catalog assigned), `EmployeeStatSystem` (with the `StatTuning` asset assigned) and `StaffingMonitor` exist.
- [ ] **Step 2: Manual checklist (Editor):** (a) clock hour change ticks stats; (b) Night shift worker loses more morale than Day, Evening exactly half of Night; (c) overtime drains faster; (d) all-Day staffing triggers understaffed toast and daily charge; (e) quicksave/quickload (F5/F9) keeps effects; (f) an old save loads with no errors; (g) pausing time ticks nothing; (h) accident toasts and sound fire at a believable rate with defaults, and nobody is hurt.
- [ ] **Step 3:** Add a "Morale ledger" section to `CLAUDE.md` listing the new files, `GameEvents.Morale`, `GameEvents.Staffing`, and that other systems add morale through `MoraleService.Add`.
- [ ] **Step 4:** Commit `"Wire morale service, document Phase 1"` and push.

---

## Self-Review

- **Spec coverage:** 7.1 time → Tasks 1, 5. 7.2 states → Task 5. 7.3 ledger → Tasks 2, 4. 7.4 drivers (overtime, night, evening, pay, understaffed, short notice) → Tasks 3, 5, 6, 7. 7.5 understaffed → Task 6. 7.6 tuning → Task 3. Section 8 constraints → Global Constraints and Tasks 4, 9. Spec 12.5 accident preview → Task 8. Event on add/remove → Task 4.
- **Gaps accepted:** `StatTuning` does not absorb the old inspector fields beyond replacing them (spec section 11 open item, resolved by removal).
- **Type consistency:** `ShiftKind` (pure) is mapped from `WorkShift` (record) in one place, Task 5; `StatRates` is always passed `in`.
