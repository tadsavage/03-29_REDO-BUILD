# HUD phase 3: build mode - implementation plan

> For agentic workers: executed inline (superpowers:executing-plans). Steps use checkbox syntax.

**Goal:** blueprint tint, catalogue tray (tools + chips + item grid), regrouped categories.
**Spec:** `docs/superpowers/specs/2026-12-21-hud-phase3-build-design.md`
**Tech:** Unity 6 UI Toolkit built in code, EditMode tests (NUnit).

## Global constraints
- No per-frame scene searches. Statics reset in SubsystemRegistration. Runtime assets under `Resources/`.
- Never edit scripts during Play. Compile gate: `GameCore.Simulation.dll` newer than the edited `.cs`, 0 `error CS`.
- The scene is not edited (the catalogue reads `BuildMenuUI.categories` at runtime).

## Review focus
- An item whose source category is unknown (new category added in the scene) must still appear (Decor).
- An empty group must not show a chip.
- Waypoints chip only while the dev overlay is on; switching the overlay off while Waypoints is selected falls back to the first group.
- Item click must still start placement (`OnBuildItemClicked`) exactly as before.
- Leaving build mode by a department key must hide the tray and fade the tint.

### Task 1: BuildCatalog (data)
Files: create `Scripts/UI_UX/Hud/BuildCatalog.cs`, test `Tests/EditMode/BuildCatalogTests.cs`.
Produces: `GameCore.Hud.BuildCatalog.Groups` (ordered `BuildGroup { Id, Label, DevOnly }`),
`BuildCatalog.GroupFor(string sourceCategory, string objName) -> string groupId`.
- [ ] Tests: Racking -> "racking"; Walls/ShippingDoor -> "docks"; Walls/Wall -> "walls"; Barriers/Exit Stairs -> "docks";
  Grounds 2.0/Concrete Slab -> "grounds"; Grounds 2.0/Curb -> "parking"; Flavor/Vending Machine (Red) -> "breakroom";
  Flavor/Extinguisher -> "safety"; Flavor/Fir Tree -> "decor"; Loss Prevention/Guard Shack -> "safety";
  Inventory/A Chep -> "pallets"; Vehicles/ReachTruck -> "equipment"; Waypoints/Boss WP -> "waypoints" (DevOnly);
  "Something New"/X -> "decor"; group ids unique.
- [ ] Implement, run tests, pass.

### Task 2: BuildCatalogTray (view)
Files: create `Scripts/UI_UX/Hud/BuildCatalogTray.cs`, `Resources/UI/BuildCatalog.uss`; modify `BuildMenuUI.cs`.
- Tray built into `_buildBar` (in the dock build slot): tool row (existing `UtilityRow`, restyled), chips, ScrollView grid.
- `BuildMenuUI` hides `CategoryRow` and the old submenu, feeds the tray `(categories)` and `OnBuildItemClicked`.
- Affordability from `MoneyService.CurrentCapital`, refreshed 4x a second while visible.

### Task 3: BuildModeTint
Files: create `Scripts/UI_UX/Hud/BuildModeTint.cs`. Own root UIDocument (inactive -> add -> panelSettings + sortingOrder -100 -> active),
procedural grid texture, opacity transition 0.25 s, driven by `BuildMenuUI.OnHudModeChanged`.

### Task 4: verify
Compile, EditMode tests, Play: B shows tint + tray, chips switch, item click starts placement, department key leaves build.
