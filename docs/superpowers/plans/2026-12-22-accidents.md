# Accidents Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task by task. Steps use checkbox (`- [ ]`) syntax.

**Goal:** Overworked people build up risk, can have an accident, get looked after, and come back to a cheering crew.

**Architecture:** Pure maths in `AccidentRules` (tested), one runtime service `AccidentService` that ticks per game hour and runs the scene,
and the existing services for everything else (`BreakService`, `EmployeeLifecycleService`, `EmployeeMorale`, `HudAlerts`, `MoneyService`).

**Tech Stack:** Unity 6, C#, UI Toolkit in code, NUnit EditMode tests (`Assets/_Project/Tests/EditMode`).

**Spec:** `docs/superpowers/specs/2026-12-22-accidents-design.md` (approved 2026-12-22)

## Global Constraints
- New files go in `Assets/_Project/Scripts/Actors/EmployeeSystem/`, global namespace like their neighbours.
- Off in HAL blocks (`bot.Running && !bot.ObserveOnly`), like `BreakService`. Nobody dies.
- Never edit scripts in Play. Compile gate: `Library/ScriptAssemblies/GameCore.Simulation.dll` newer than the edit, 0 `error CS` in `Logs/Editor.log`.
- Reset statics in a `SubsystemRegistration` hook (Domain Reload is off). No per-frame scene searches.
- Game minutes come from the sim clock, not `Time.deltaTime`. Text uses `ReadableFont`, never `FontStyle.Bold` with it.
- Commit only when Mr Savage says so. Leave saves, metrics, playtest docs and the WorkSans SDF asset out.

## Review Focus
- Save and load while someone is injured, lying down or in the ambulance: they must come back at home or at work, never stuck on the floor.
- An accident for a driver or a selector on a jack: no pallet, lane lock or task may be left behind.
- The shift ends, or the person is sent home or fired, between the roll and the fall: the pending accident is dropped.
- No gate, no break room, or a blocked route: the scene still ends within 60 game minutes.
- Speed 3x or a time skip (`NightSkipService`): one roll per hour worked, never a burst of accidents after a jump.

---

### Task 1: Fatigue recovers overnight - DONE 2026-12-22 (EditMode 79/79)
**Files:** Modify `EmployeeStatSystem.cs` (`DailyTick`). Test: `Tests/EditMode/FatigueTests.cs`

**Interfaces:** Produces: `EmployeeStatSystem.NightRest` = 10f (public const).

- [x] Write the tests. Records have no traits. `DailyTick(r, minutes, overtime, scheduled)`:
```csharp
// start 50, one scheduled 8 h shift: +15 - 10
Assert.AreEqual(55f, After(50f, ShiftPlan.EightHourBlock, 0, true), 0.01f);   // the block is 510 min
// a whole extra shift of overtime: +45 - 10
Assert.AreEqual(85f, After(50f, 1020, 510, true), 0.01f);
// no schedule = on the floor round the clock, never goes home: no night rest
Assert.AreEqual(65f, After(50f, 1440, 0, false), 0.01f);
// day off, unchanged
Assert.AreEqual(30f, After(50f, 0, 0, true), 0.01f);
// 8 weeks of 5 shifts + 2 days off from 20 stays under 60 all the way
```
- [x] Run them, expect the first two and the last to fail. Subtract `NightRest` after a worked, scheduled day. Run again: all pass.

### Task 2: Risk maths - DONE 2026-12-22
**Files:** Create `AccidentRules.cs`. Test: `Tests/EditMode/AccidentRulesTests.cs`

**Interfaces:** Produces:
`static float HourGain(float fatigue, float morale, float safety, bool onMachine, bool overtime)`,
`static float ChancePerHour(float risk)`, `enum AccidentSeverity { Minor, Moderate, Serious }`, `static AccidentSeverity Pick(float roll01)`,
`static (int days, int cost, float crewMorale) Outcome(AccidentSeverity s)`, `static float CoffeeRelief(int cupsThisShift)`,
consts `MissedBreak = 5, Break = 25, LieDown = 50, NightOff = 60, CrewCareful = 30, Amber = 70, Red = 90`.

- [ ] Write the tests:
```csharp
Assert.AreEqual(4f,  AccidentRules.HourGain(0, 60, 50, false, false), 0.01f);
Assert.AreEqual(12f, AccidentRules.HourGain(100, 60, 50, false, false), 0.01f);
Assert.AreEqual(18f, AccidentRules.HourGain(100, 60, 50, false, true), 0.01f);
Assert.AreEqual(23.25f, AccidentRules.HourGain(100, 30, 50, true, true), 0.01f);
Assert.AreEqual(2.8f, AccidentRules.HourGain(0, 60, 100, false, false), 0.01f);
// chance: 69.9 -> 0, 70 -> .03, 90 -> .10, 100 -> .25
// Pick: 0 and .599 Minor, .6 and .899 Moderate, .9 and 1 Serious
// Outcome: Minor (0, 0, -2), Moderate (2, 500, -4), Serious (4, 2500, -8)
// CoffeeRelief: cup 0 -> 15, 1 -> 8, 2 and up -> 0
```
- [ ] Run, see them fail to compile, implement from the spec tables, run: all pass.

### Task 3: The gauge in the game - BUILT 2026-12-22, open checks listed in CLAUDE.md
**Files:** Modify `EmployeeRecord.cs` (`public float accidentRisk; public int coffeesThisShift;`), `BreakService.cs`, `EmployeeInfoUI.cs`,
`EmployeeRosterUI.cs`, `EmployeeListPanelController.cs`, `EmployeeWorldBanners.cs`, `Hud/HudAlertsRuntime.cs`. Create `AccidentService.cs`.

**Interfaces:** Consumes Task 2. Produces: `AccidentService.AddRisk(EmployeeRecord r, float delta)` (clamped 0..100),
`BreakService.SendOnBreak(EmployeeIdentity e, BreakKind kind, out string why)` (false + a reason), `AccidentService.Rested(e, kind)` when a break is taken to its end.

- [ ] `AccidentService` (self-bootstrapping, 0.25 s tick): for every game hour a person worked (same test as `ShiftDutyService`:
  `ShiftClock.ShouldBeWorking` and not home) add `HourGain`. A clock jump of more than 2 h adds risk but rolls nothing.
- [ ] Going home after a shift: `-NightOff` and cups to 0. A full day off: 0. Rested break: `-Break`; a break skipped or no break room: `+MissedBreak`.
- [ ] Actions menus (info card and Roster): "Get a Coffee" (10 min break, `CoffeeRelief`) and "Lie Down (1 h)" (60 min, `LieDown`, `MoodClipKind.Nap` clip).
- [ ] RISK bar under SAFETY on all four cards, amber at 70, red at 90. Alerts `risk:<guid>`: Warning at 70, Danger at 90, text says the main cause.
- [ ] Check in Play: set someone to 65 by code, let hours pass, see bar and alert; a coffee and a lie-down bring it down; save, reload, same value.

### Task 4: The accident, going home, coming back - BUILT 2026-12-22
**Files:** Modify `AccidentService.cs`, `EmployeeStatSystem.cs` (daily recovery calls `EmployeeLifecycleService.Recover`, which raises `OnRecovered`), `CrewReactions.cs`.

**Interfaces:** Produces: `AccidentService.Force(EmployeeIdentity e, AccidentSeverity s)` (used for testing), `AccidentService.IsDown(EmployeeIdentity e)`.

- [x] Roll once per hour worked. A hit only sets `pending`. It happens when `BreakService.IsBetweenJobs(e)`; a driver goes through `BreakService.StepOffMachine` first.
  Dropped if the shift ends or they leave.
- [x] While down: no new work, no break, no patrol (check how `BreakService` keeps the claim loops away and use the same gate).
- [x] Play the clips by NAME through `MoodClipPlayer` (`Tripping` or `Fall Flat`, then `Laying Breathless` / `Fallen Idle` looped). Never `Pick(MoodClipKind.Hurt)`: that kind also holds zombie walks and a headshot.
- [x] Moderate and serious: `FreeLookCamera.ZoomOnto`, pause, `ConfirmationModal.ShowNotice` with who, what, days out and causes; OK restores the speed. Minor: `HudAlerts.Raise` only.
- [x] Apply `Outcome`: `Injure`, `MoneyService.Deduct` (new category, add its case in `FinanceCategory.ForGLLine`; read the `finance-system` skill), morale for everyone on site, risk 0 for them, `-CrewCareful` for the rest.
- [x] Minor: after the lie-down, limp (`Injured Walk`) to a 30 min break. Moderate and serious: `EmployeeOvertimeService.SendHome` path to their car, or on foot. An injured person is off duty until recovered.
- [x] `OnRecovered`: at their next arrival, +10 for them, +5 for everyone on site, "Welcome back!", `CrewReactions` cheer.
- [x] Check in Play with `Force`, one of each severity, on foot and on a reach truck; then save and load while injured; then recovery and return.

### Task 5: Bystanders and the party - BUILT 2026-12-22
**Files:** Modify `AccidentService.cs`.
- [x] Up to 2 people who are `IsBetweenJobs` within 25 m walk over, face them, and leave when the scene ends. Walk through `AiNavigation`, never by hand.
- [x] Party: on a return, send whoever is free on a 15 min break; in the room they play `MoodClipKind.Happy` clips. No break room: just the cheer.
- [x] Check in Play that nobody drops a task to attend.

### Task 6: Ambulance (last; leave it out if anything above is shaky) - BUILT 2026-12-22
**Files:** Create `AmbulanceService.cs`; look at `Gameplay/Parking/EmployeeCar.cs`, `EmployeeCarService.cs` for the gate route.
- [x] First check that the paramedic prefabs' rigs are Humanoid and play a walk clip. If not, use our own avatars in white.
- [x] A white `EmployeeCar` with a red stripe and blinking lights drives in, waits, two paramedics walk to the patient, stretcher (simple shapes) back to the car, out through the gate.
- [x] Hard limit 60 game minutes for the whole thing: fade the patient out, mark them home, remove car and paramedics. Never hold the gate against trucks.
- [ ] Check in Play with trucks queued at the gate, and with no gate at all.

### Final check
- [ ] All EditMode tests pass. A full 3-day player block with normal hours: orders ship, no accidents. One with daily overtime ignored: alerts come first, then accidents.
- [x] Update `Docs/Shifts_Morale_Traits_Design.md` and add a CLAUDE.md section with what was and was not seen.
