# Supervisors step 1 (traits, respect and fear) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Every supervisor has two leadership traits, every worker forms an opinion of them, and both change how the floor works.

**Architecture:** `SupervisorRules` = pure numbers (tested). `SupervisorService` = static runtime, ticked by `HrService`, which already owns patrols and catching people.
State lives on `EmployeeRecord` only, so `SaveData` is not touched. Steps 2 to 4 of the spec get their own plan when their turn comes.

**Tech Stack:** Unity 6, C#, UI Toolkit, NUnit EditMode.

**Spec:** `docs/superpowers/specs/2026-12-24-supervisors-design.md`

## Global Constraints
- Off in HAL blocks (`EmployeeFeelings.Active`).
- A warehouse without a supervisor behaves exactly as before: every factor is 1.
- A trait's description names only effects that exist.
- Other sessions work in this folder: no script goes into the project while Unity is in Play, and commits name their files.

## Review Focus
- Old saves: supervisors and workers without the new fields must load and roll on first read.
- A supervisor who is fired: opinions of them go away, pace returns to normal.
- Several supervisors watching the same person: only the strongest one counts, no stacking.
- No supervisor hired: pace, mistakes, slacking unchanged.
- An opinion must stay in 0-100 whatever happens.

### Task 1: Rules
**Files:** Create `Assets/_Project/Scripts/Actors/EmployeeSystem/SupervisorRules.cs`, `Assets/_Project/Tests/EditMode/SupervisorRulesTests.cs`
**Produces:** `LeadPair`, `LeadTrait`, `Leadership`, `BossOpinion`, and on `SupervisorRules`: `Roll`, `Name`, `Description`, `RespectTarget`, `FearTarget`, `Toward`, `Change`,
`SightMeters`, `NearPace`, `AfterPace`, `SlackFactor`, `MistakeFactor`, `RiskFactor`, `LetGoChance`, `OpinionWord`.
- [ ] Tests: two traits from different pairs; experience gives more good ones; good traits earn more respect; a Hothead is feared more; opinions stay in 0-100; no opinion = factor 1; fear works only in sight; respect lasts; the feared slack more afterwards.
- [ ] Implement, run `SupervisorRulesTests`, all pass.

### Task 2: Runtime
**Files:** Create `SupervisorService.cs`, `SupervisorLines.cs` beside the rules. Modify `EmployeeRecord.cs` (`lead`, `bossOpinions`), `HrService.cs`, `WorkPace.cs`, `AccidentService.cs`.
**Produces:** `SupervisorService.TraitsOf(r)`, `Tick(now)`, `Hour(now)`, `NewDay()`, `PaceFactor(r)`, `SlackFactor(r)`, `MistakeFactor(r)`, `RiskFactor(r)`, `Sight(sup)`, `LetsItGo(sup, e, what)`, `ToldOff(sup, e)`, `Opinion(worker, sup)`, `CrewView(sup)`.
- [ ] Hook: sight range, letting things go, the telling-off, hourly chances, pace, risk.

### Task 3: Cards
**Files:** Modify `HiringBoardUI.cs`, `ApplicantPitch.cs`, `EmployeeListPanelController.cs`, `EmployeeInfoUI.cs`.
- [ ] Hiring Board: the two traits replace the generic strength / weakness chips of a supervisor, with their own pitch.
- [ ] Staff Files: a supervisor's traits and what the crew thinks; a worker's opinion of each supervisor.
- [ ] Info card: the supervisor's traits.

### Task 4: Check
- [ ] 0 compile errors, all EditMode tests pass.
- [ ] In Play: hire a supervisor, watch a patrol, a telling-off, pace with and without a boss in sight, save + load.
- [ ] Rules table in `Assets/_Project/Docs/Shifts_Morale_Traits_Design.md`.
