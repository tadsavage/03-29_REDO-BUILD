# Ammonia Cooling, Part 1: Implementation Plan

> **For agentic workers:** built natively in one session (superpowers:executing-plans). Steps use checkbox (`- [ ]`) syntax.

**Goal:** roof cooling units that chill closed rooms, cost power and upkeep, break down when neglected, and make stock last longer.

**Architecture:** a pure `CoolingRules` + `CoolingRooms` (tested) holds every number and decision. `CoolingService` steps them with the game clock and
owns units, money, alerts and saving. Units are not grid objects: `CoolingBuildState` places them on the roof deck, `CoolingUnit` draws them.

**Tech Stack:** Unity 6 URP, C#, UI Toolkit, NUnit EditMode tests.

**Spec:** `docs/superpowers/specs/2026-12-24-ammonia-cooling-design.md`

## Global Constraints
- Never edit scripts while Play is running. Never commit unasked.
- Off in HAL blocks (`AccidentService.Active` false): no bill, no breakdown, nothing kept cold.
- Alerts never pause the game. Fonts: `ReadableFont` / `hw-*` classes, never `FontStyle.Bold`.
- Values: $75,000 unit; 400 squares per unit; outside 75 F; setpoint 30-60 F, start 36; 6 F/hour; 100 kW; $0.42/kWh; service every 240 h, $3,000, 2 h;
  overdue 10% a day; 70% repairable $20,000 / 6 h; else replace $75,000 / 12 h or remove; full cold (36 F) doubles life, none from 60 F.
- Item id 985, Build > Equipment. Money line "Utilities" (constant renamed from Electricity).

## Review Focus
- The clock jumps (night skip at 100x, a load to an earlier time): every minute is simulated once, never backwards.
- A wall is picked up and put down, or undone: the unit under it survives the moment the roof is gone.
- Rooms are split or joined by a new wall: temperature and setpoint carry over.
- A broken unit is sold for the full price instead of being replaced: the sale pays what it is worth broken.
- Too little money for a repair: nothing is charged, the player is told.

## Files
- `Scripts/Gameplay/Cooling/CoolingRules.cs` (numbers, save classes, stepping of one unit and one room), `CoolingRooms.cs` (flood fill, carry over)
- `.../CoolingService.cs` (runtime, money, cold credit, alerts, save), `CoolingUnit.cs` (look, fans), `CoolingCommands.cs`, `CoolingBuildState.cs`
- `Scripts/Gameplay/Editor/CoolingSetup.cs` (mesh, texture, prefab, item, build menu); `Art/Tools/cooling_atlas.py`
- `Scripts/UI_UX/Hud/CoolingWidget.cs`; tests `Tests/EditMode/CoolingRulesTests.cs`
- Small hooks: `RoofService`, `WallSeeThrough`, `PlacementStateMachine`, `DeleteState`, `MoveState`, `PlacementSystem`, `SaveData`, `FinanceCategory`,
  `MoneyService`, `FinancialBreakdownPanel`, `HudAlertsRuntime`, `HudIcon`, `BuildMenuUI`, `PalletCard`

## Tasks
- [x] **1. Rules** `CoolingRules.LowestTemp(cells, running)`, `Step(ref temp, setpoint, cells, running, minutes)`, `Effort`, `Coldness`, `StepUnit`,
  `BreaksDown`, `AddCold(ref credit, coldness, hours)` returning extra days; `CoolingRooms.Find(walls, floor)`, `Carry(...)`. Tests for each value above.
- [x] **2. Service, money, save.** One-minute steps from `TotalMinutesElapsed`; the bill each full hour; `SaveData.cooling`.
- [x] **3. Unit and placing.** Model from the two pictures; place, move, sell, undo; shown, hidden and ghosted with the roof chunk under it.
- [x] **4. Widget and alerts.**
- [x] **5. Check** compile, all EditMode tests, Play on a copy of a save (saves backed up and put back), screenshots, save + load.
- [x] **6. Notes** CLAUDE.md section, finance and inventory skills.
