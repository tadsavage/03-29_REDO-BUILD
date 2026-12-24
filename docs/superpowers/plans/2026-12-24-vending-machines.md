# Vending Machines Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task.

**Goal:** Every placed vending machine sells to the crew, is restocked by a van the player orders, and moves morale by what is in it.

**Architecture:** Pure rules (`VendingRules`) + one runtime service that finds machines in `PlacedObjectRegistry` and owns stock, money, orders and the save. The buying scene is a
step inside `BreakActivity`; the delivery uses `EmployeeCar.EmergencyRun` (as the ambulance does) and `CrewStage` for the watchers.

**Tech Stack:** Unity 6 URP, UI Toolkit in code, NUnit EditMode tests, Blender for the van.

**Spec:** `docs/superpowers/specs/2026-12-24-vending-machines-design.md`

## Global Constraints
- Off in HAL blocks (`EmployeeFeelings.Active`). Items 80, 81, 976. Six slots of 12. $40 a visit. 12 products. Watchers at most 6.
- Morale per person per day from vending stays within -4..+4.
- Other sessions work in this folder: draft and compile outside `Assets`, copy in only while Unity is not in Play and nobody is mid-edit. Commit nothing unasked.

## Review Focus
1. A machine sold, moved or undone with an order open or a buyer standing there: no lost money, nobody stuck.
2. An old save: machines there, no vending data. They start with the starter mix.
3. Saved while the van is in the yard: charged once, delivered once.
4. No gate, or the machine cannot be reached: filled without the scene.
5. Break ends while somebody is buying: item gone from hand, person back to work.

---

### Task 1: Rules
**Files:** Create `Scripts/Gameplay/Vending/VendingRules.cs`; test `Tests/EditMode/VendingRulesTests.cs`
**Produces:** `VendingProduct`, `VendingRules.Products/Find/Enjoy/PickSlot/OrderCost/Fill/Starter/NeedsStock`, saved types `VendingState`, `VendingMachineState`, `VendingSlot`, `VendingTaste`.
- [ ] Tests: junk clears more than good; favourite and boredom; daily cap; an empty machine picks -1; order cost; changing a slot drops the old stock; 14-day simulation with 20 people: junk $150 to $260 a day and Fun falls, good $25 to $70 and Fun rises
- [ ] Implement; tests pass

### Task 2: Service, money, save
**Files:** Create `VendingService.cs`; modify `FinanceCategory.cs` (income "Vending", expense "Vending Stock"), `MoneyService.IsBuildCategory`, `SaveData.vending`, `PlacementSystem` (capture + restore beside `waste`)
**Produces:** `VendingService.Machines`, `Nearest(from, e)`, `Sell(machine, slot, e)`, `Order(machine, wants, out why)`, `Capture/Restore`
- [ ] Machines keyed by grid cell only at save / load; live state on the component, so Move and undo keep it
- [ ] Order charged once; due 60 to 120 minutes later; refund of stock when the machine is gone

### Task 3: The machine and the buying scene
**Files:** Create `VendingMachine.cs` (items on shelves, glow, button, drop, stuck, sounds), `VendingVisit.cs`; modify `BreakActivity.cs` (one new step before the coffee)
- [ ] Walk, face, press, light and hum, drop, pick up, react (clip + line + number), consume, carry on with the break

### Task 4: The window
**Files:** Create `UI_UX/VendingUI.cs`; modify `HudCatalog.cs`, `HudActionsRuntime.cs`, `PlacementStateMachine.cs` (click), icon `bar_vending.png`

### Task 5: Van, vendor, watchers
**Files:** Create `VendingDelivery.cs`, `VendingVan.cs`, `Gameplay/Editor/VendingSetup.cs`, `Art/Tools/vending_van.py`; modify `EmployeeCarService.cs` (vehicle name)
- [ ] Van in, vendor with trolley to each machine due, door open, slots fill one by one, watchers cheer or groan, out again

### Task 6: Check in Play, then CLAUDE.md, `Shifts_Morale_Traits_Design.md`, finance skill
