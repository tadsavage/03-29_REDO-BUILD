# HUD Phase 1: Department Dock Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Replace the auto-hiding Tool Bars rail with an always-visible department dock (keys 1-7, B, `), and slim the top bar to money plate + clock + 4 speeds.

**Architecture:** `HudCatalog` is plain data (departments, actions, keys) built against an `IHudActions` bridge, so it is testable without a scene. `DepartmentDockLayout` draws the catalog in the bottom tray's centre zone with a card tray above. The real bridge `HudActionsRuntime` calls the existing windows (UIKeyBindingManager slots, ToolsWindowController, BuildMenuUI). A B or C layout later is another presenter over the same catalog.

**Tech Stack:** Unity 6000.6, UI Toolkit (programmatic, inline + USS), Input System, NUnit EditMode tests (`GameCore.EditModeTests`, references `GameCore.Simulation`).

**Spec:** `docs/superpowers/specs/2026-12-20-hud-redesign-design.md`

## Global Constraints

- Never edit scripts during Play. Compile gate: `Library/ScriptAssemblies/GameCore.Simulation.dll` newer than the edited `.cs`, then 0 errors.
- No `FindObjectsByType` / `FindAnyObjectByType` in per-frame paths; badge polling runs at most 4 times a second on cached refs.
- Static state resets in a `SubsystemRegistration` hook.
- Runtime-loaded assets live under `Resources/` (icons: `Resources/UI/Icons/<folder>/<file>`, loaded with `IconSkin.Get`).
- Clicking a dock button or card calls exactly what the old button called, so exclusivity, Tab-closes-all and the Shift Manager unsaved prompt still apply.
- Fonts: Work Sans for labels (`ReadableFont`), Lilita One allowed for titles only.
- Never commit unasked.

## Review Focus

1. A digit pressed while a text field has focus (search box in Purchasing): must type, not switch departments (`UIModalGuard.IsCapturing` / focused TextField).
2. A player save with old custom rebinds (PlayerPrefs `Key_HiringBoard = Digit2`): after migration, 2 opens Purchasing only, never Hiring too.
3. Department key while its window was closed by Tab or its own X: the dock's lit state and tray must follow (poll the is-open checks, not only clicks).
4. HAL blocks set speed 3/5/8 by code: the speed buttons must show no lit button rather than a wrong one, and nothing resets the speed.
5. Screen widths 1280-3840: the dock, tray and right-zone cards must not overlap (check at 1920x1080 and 2560x1440).

---

### Task 1: HudCatalog data and tests

**Files:**
- Create: `Assets/_Project/Scripts/UI_UX/Hud/HudCatalog.cs`
- Create: `Assets/_Project/Tests/EditMode/HudCatalogTests.cs`

**Interfaces:**
- Produces:
  - `public interface IHudActions { void Open(string actionId); bool IsOpen(string actionId); int Badge(string actionId); }`
  - `public sealed class HudAction { public string Id, Label, Subtitle, IconFolder, IconFile; }`
  - `public sealed class HudDepartment { public string Id, Label, IconFolder, IconFile; public Key Hotkey; public bool DevOnly; public IReadOnlyList<HudAction> Actions; }`
  - `public static class HudCatalog { public static IReadOnlyList<HudDepartment> Departments { get; } public static HudDepartment Find(string id); }`
- Department ids and keys, in order: `sales` Digit1, `purchasing` Digit2, `dock` Digit3, `inventory` Digit4, `work` Digit5, `staff` Digit6, `reports` Digit7, `build` B, `dev` Backquote (DevOnly).
- Action ids (first one per department is its key's main window): sales: `contracts`; purchasing: `purchasing`; dock: `scheduler`; inventory: `item_listing`, `new_item`, `capacity`, `pallet_builder`; work: `work_queue`; staff: `roster`, `hiring`, `staff_files`, `shifts`, `aod`; reports: `report_money`, `report_ops`; build: (none); dev: `dev_console`, `dev_settings`, `hal`, `balance`, `item_creator`, `objectives`, `warehouse_material`.
- Labels as in the spec table; icons reuse the existing `bar_*` / `dev_*` / `tab_build` files.

- [ ] **Step 1: Write the failing tests** `HudCatalogTests`: `Departments_AreInLoopOrder` (ids equal the list above), `Hotkeys_AreUnique`, `ActionIds_AreUnique`, `EveryNonBuildDepartment_HasAnAction`, `OnlyDev_IsDevOnly`, `IconFiles_ExistUnderResources` (`File.Exists($"Assets/_Project/Resources/UI/Icons/{folder}/{file}.png")` for every department and action).
- [ ] **Step 2:** Compile; run EditMode tests via `execute_code` (`TestRunnerApi.Execute` with filter `HudCatalogTests`). Expected: compile error / FAIL (types missing).
- [ ] **Step 3:** Implement `HudCatalog.cs` (static readonly list built once; no Unity scene access).
- [ ] **Step 4:** Run the tests. Expected: 6/6 PASS, and the existing Roof tests still 18/18.

### Task 2: Hotkeys for departments + migration

**Files:**
- Modify: `Assets/_Project/Scripts/UI_UX/KeyBindings.cs`
- Modify: `Assets/_Project/Tests/EditMode/HudCatalogTests.cs`

**Interfaces:**
- Consumes: `HudCatalog.Departments[i].Hotkey`.
- Produces: `GameAction.DeptSales, DeptPurchasing, DeptDock, DeptInventory, DeptWork, DeptStaff, DeptReports, BuildMode, DevOverlay` (appended to the enum); `public static void KeyBindings.MigrateToHudV2()` (runs once, PlayerPrefs flag `Keys.HudV2`, deletes `Key_<old>` for the ten old panel actions).
- Old actions `DevConsole, HiringBoard, EmployeeRoster, EmployeeList, ShiftManager, Contracts, WorkQueue, NewItem, Purchasing, Scheduler` default to `Key.None`. Their `Pressed()` call sites in `TopBarUI`, `HiringBoardUI`, `EmployeeRosterUI`, `EmployeeListPanelController`, `ToolsWindowController` then never fire; leave the calls (harmless) so a player may rebind them on the title screen.
- The new defaults must equal the catalog's hotkeys.

- [ ] **Step 1: Failing tests:** `KeyDefaults_MatchCatalog`, `KeyDefaults_HaveNoDuplicates` (ignoring `Key.None`).
- [ ] **Step 2:** Run. Expected: FAIL.
- [ ] **Step 3:** Implement; call `MigrateToHudV2()` from `KeyBindings.Get`'s first use (static ctor-style lazy flag).
- [ ] **Step 4:** Run. Expected: all HudCatalog + key tests PASS.

### Task 3: HudActionsRuntime (the bridge to real windows)

**Files:**
- Create: `Assets/_Project/Scripts/UI_UX/Hud/HudActionsRuntime.cs`
- Modify: `Assets/_Project/Scripts/UI_UX/BuildMenuUI.cs` (public `OpenReportTab(ReportsPanelController.Tab)` already exists as `OpenReport`; add `public bool IsReportTabOpen(ReportsPanelController.Tab)` if the controller exposes its tab)

**Interfaces:**
- Consumes: `IHudActions`, `UIKeyBindingManager.Instance.ToggleUI(int)` / `IsPanelOpen(int)`, `ToolsWindowController.Instance.ToggleTab(string)` / `TogglePalletBuilder()` / `IsOpen` / `ActiveTab`, `BuildMenuUI.Instance.OpenReport(tab)`, `TopBarUI.ItemCreatorPanel` / `AODPanel`, `DailyObjectivesHud.Toggle`.
- Produces: `public sealed class HudActionsRuntime : IHudActions`.
- Slot map: contracts 8, purchasing 9, scheduler 0, new_item 5, shifts 6, work_queue 7, hiring 2, roster 3, staff_files 4. Reports: report_money = Financial, report_ops = Operational, capacity = Inventory, item_listing = ItemListing.
- Badges (cheap, cached service refs, 0 when unknown): contracts = open offers (the count `OrderFlowWidget` shows), work_queue = open tasks, shifts = employees with no schedule, hiring = 0 for now. Everything else 0.

- [ ] **Step 1:** Implement. No EditMode test (needs the scene); proven in Task 6.
- [ ] **Step 2:** Compile gate. Expected: 0 errors.

### Task 4: DepartmentDockLayout presenter + USS

**Files:**
- Create: `Assets/_Project/Scripts/UI_UX/Hud/DepartmentDockLayout.cs`
- Create: `Assets/_Project/Resources/UI/HudDock.uss`

**Interfaces:**
- Consumes: `HudCatalog`, `IHudActions`, `IconSkin.Get`, `BuildMenuUI.TrayZone(1)`.
- Produces: `public sealed class DepartmentDockLayout { public DepartmentDockLayout(VisualElement trayCenter, VisualElement overlayRoot, IHudActions actions); public void Tick(); public void PressDepartment(string id); public string ActiveDepartment { get; } public bool DevVisible { get; set; } public event Action<string> DepartmentChanged; }`
- Behaviour: one button per department (icon 64 px, label under, key in the corner, red badge); `build` set apart, yellow; `dev` hidden unless `DevVisible`. `PressDepartment(id)`: same id again closes the tray (and its first window if this press opened it); otherwise shows that department's card tray and opens its first action, unless that action is already open. `build` raises `DepartmentChanged("build")` and shows no cards (Task 5 hosts the build bar). `Tick()` (called by BuildMenuUI at 4 Hz) refreshes badges and lit states from `IsOpen` / `Badge`.
- Motion (USS transitions only in this phase): hover lift + scale 1.07, press scale 0.92, tray opens with a 0.25 s rotateX/opacity transition, badge pop via a scale transition when its count goes from 0 to more.

- [ ] **Step 1:** Implement + USS.
- [ ] **Step 2:** Compile gate. Expected: 0 errors.

### Task 5: Wire the dock into BuildMenuUI; hide the rail; slim the top bar

**Files:**
- Modify: `Assets/_Project/Scripts/UI_UX/BuildMenuUI.cs`
- Modify: `Assets/_Project/Scripts/UI_UX/TopBarUI.cs`
- Modify: `Assets/_Project/Scripts/UI_UX/IconSkin.cs`
- Modify: `Assets/_Project/Scripts/UI_UX/TopHUD/TopBar.uxml` and its USS (money plate, clock)

**Interfaces:**
- Consumes: `DepartmentDockLayout`, `HudActionsRuntime`, `KeyBindings.Pressed(GameAction.Dept*)`.
- BuildMenuUI: after `BuildRailAndTray`, hide `_rail` and `_railGrip` (display none), create the dock in tray zone 1, move the mini timeline card to zone 2. Department keys polled in `Update` (skip when `UIModalGuard.IsCapturing` or a TextField has focus). `DepartmentChanged("build")` → `SetHudMode(HudMode.Build)` and reparent `_buildBar` into the dock's tray slot; leaving build puts it back and sets `HudMode.Play`. Backquote toggles `DevVisible` and the Cell/FPS card.
- TopBarUI: money plate = `MoneyLabel` + new `ProfitLabel` (`RevenueToday - ExpensesToday`, green / red with sign) + `RepStars` (5 stars from the reputation band; "New" instead of "Unknown(0)" before the first score); click opens `_breakdownPanel`; `HourlyLabel` and `SpentLabel` boxes hidden (their panels stay reachable from the plate). Clock = day, time, shift-left text + bar (from `ShiftStatusPanel`'s shift window math). Speed: Quarter, Half, 5x, 8x hidden unless dev overlay; no button lit when the scale is not one of the visible four. MENU becomes the `top_menu` icon button.

- [ ] **Step 1:** Implement BuildMenuUI wiring.
- [ ] **Step 2:** Implement TopBarUI changes.
- [ ] **Step 3:** Compile gate. Expected: 0 errors.

### Task 6: Verify in Play

- [ ] **Step 1:** Play, stop the bot (`AutoObserveSuppressed = true; StopBot()`), screenshot at 1920x1080 and 2560x1440. Expected: dock centred, no overlap with log / timeline / open orders, top bar fits on one line.
- [ ] **Step 2:** By `execute_code`, call `PressDepartment` for each id and screenshot Staff, Inventory and Build. Expected: right window opens, tray shows its cards, build bar sits above the dock and placing still works (place + undo one rack).
- [ ] **Step 3:** Each card's `Open` → `IsOpen` true for its window; Tab closes everything and the dock unlights within 0.25 s.
- [ ] **Step 4:** `SetGameSpeed(5)` → no speed lit; dev overlay on → 5x lit.
- [ ] **Step 5:** Set PlayerPrefs `Key_HiringBoard = Digit2`, clear `Keys.HudV2`, restart Play: 2 opens Purchasing only.
- [ ] **Step 6:** Stop Play; `git checkout -- Metrics/ Assets/_Project/Docs/Playtest/`. Send Mr Savage the screenshots.

### Task 7: Delete the rail

**Files:**
- Modify: `Assets/_Project/Scripts/UI_UX/BuildMenuUI.cs`, `BottomHud/BuildMenu.uxml`, `buildmenuNEW.uss`, `IconSkin.cs`

- [ ] **Step 1:** Remove the rail, grip, mode tabs, auto-hide code, `CenterRail`, and the UXML bars except the build bar (still used). Keep `HudMode` values that other code reads (`IsReportsOpen`).
- [ ] **Step 2:** Compile gate + repeat Task 6 steps 1-3. Expected: same result, 0 errors, all EditMode tests pass.
- [ ] **Step 3:** Add a short "HUD (2026-12-20)" note to CLAUDE.md Hard rules: departments live in `HudCatalog`; a new window = one catalog line + one `HudActionsRuntime` case.
