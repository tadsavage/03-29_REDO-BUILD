# Second Floor Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Let the player buy a second floor by the square, put rooms on it, and have people reach them by stairs.

**Architecture:** A second `PlacementGrid` (level 1) holds what stands upstairs; `SceneLookup.Grid` stays the ground grid, so existing callers do not change. Each floor has its own finalizer, validator and placing states, so commands keep the grid they were made with and undo works from either view. Railings, wall height and stair openings are derived, never saved.

**Tech Stack:** Unity 6 URP, C#, UI Toolkit, AI Navigation, NUnit EditMode tests.

**Spec:** `docs/superpowers/specs/2026-12-24-second-floor-design.md`

## Global Constraints

- Deck surface 4.64 m above the ground floor, thickness 0.25 m, clear height underneath 4.39 m.
- Tallest thing allowed under a deck: 4.2 m. Walls 3.3 m upstairs, 4.3 m under a deck.
- Deck $250 a square, industrial stair $12,000, spiral $7,500. Room prices and sizes unchanged.
- Refusal text upstairs: "That stays on the ground floor".
- Old saves load unchanged (every new saved field defaults to 0). Nothing of this in HAL blocks.
- Machines never go upstairs.
- Never edit scripts during Play. After each compile: newest `Library/ScriptAssemblies/GameCore.Simulation.dll` newer than the edits and 0 `error CS` in `Logs/Editor.log`.
- Back up `Assets/_Saves` before any Play test and put it back after.
- **No commits** unless Mr Savage asks; each task ends with a passing test run instead.
- Item ids: 1002 Deck, 1003 Industrial Stair, 1004 Spiral Stair.

Tests run through the Unity test runner (EditMode, assembly `GameCore.EditModeTests`), filtered by class name. Script paths below are relative to `Assets/_Project/Scripts/`; tests go in `Assets/_Project/Tests/EditMode/`.

## Review Focus

1. Undo pressed after switching floors: undoes on the floor where it was done (Task 4).
2. A save made while looking at the 2nd floor: loads whole, looking at Ground (Task 2).
3. Someone standing exactly under their upstairs seat: has not arrived (Task 7).
4. A stair sold while people are upstairs with no other stair: refused if a room needs it, else they are set down (Task 5).
5. A deck laid over an existing full-height room: its walls drop; selling the deck raises them again (Task 6).

---

### Task 1: The rules

**Files:** Create `Building/SecondFloor/SecondFloorRules.cs`; Test `SecondFloorRulesTests.cs`

**Produces** (static class, no scene access):
- `const float Rise = 4.64f, Thickness = 0.25f, TallestUnder = 4.2f, UpperWall = 3.3f, UnderWall = 4.3f; const int DeckPrice = 250, DeckId = 1002, IndustrialId = 1003, SpiralId = 1004`
- `static bool IsStair(int id)`, `static int StairPrice(int id)`
- `static Vector2Int Turn(Vector2Int o, int turns)`: clockwise, `(x, y) -> (y, -x)` per turn
- `static Vector2Int[] StairSquares(int id, Vector2Int root, int turns)`
- `static Vector2Int[] StairExits(int id, Vector2Int root, int turns)`: squares that must be deck (any one)
- `static Vector2Int[] StairFoot(int id, Vector2Int root, int turns)`: squares outside where people step on (any one free)
- `static HashSet<(Vector2Int cell, Vector2Int side)> Railings(ISet<Vector2Int> deck, ISet<Vector2Int> exits, ISet<Vector2Int> stairSquares)`: every deck side with no deck beyond it, except from an exit square onto a stair square
- `static HashSet<Vector2Int> Reachable(ISet<Vector2Int> deck, IEnumerable<Vector2Int> exits, IReadOnlyList<RectInt> rooms)`: flood in four directions over deck squares outside every room
- `static bool AllServed(ISet<Vector2Int> deck, IEnumerable<Vector2Int> exits, IReadOnlyList<(RectInt rect, Vector2Int door)> rooms)`: every room square is deck, and `RoomRules.Outside(rect, door)` is reachable

Offsets at turn 0. Industrial: flight `x 0..1, y 0..4`, landing `x -2..1, y 5..6`, exits `(-3,5) (-3,6)`, foot `(0,-1) (1,-1)`. Spiral (root = middle): `x -1..1, y -1..1`, exits `(2,1) (1,2)`, foot `(2,-1) (2,0) (1,-2)`.

- [ ] **Step 1: Write the failing tests**

```csharp
public class SecondFloorRulesTests
{
    static HashSet<Vector2Int> Block(int x, int y, int w, int h)
    { var s = new HashSet<Vector2Int>(); for (int i = 0; i < w; i++) for (int j = 0; j < h; j++) s.Add(new(x + i, y + j)); return s; }
    static readonly Vector2Int[] None = new Vector2Int[0];
    static readonly RectInt Room = new(5, 5, 5, 5);
    static readonly Vector2Int Door = new(7, 5);              // leads out to (7,4)

    [Test] public void Industrial_Is18Squares_LeftExit()
    {
        Assert.AreEqual(18, SecondFloorRules.StairSquares(1003, Vector2Int.zero, 0).Distinct().Count());
        CollectionAssert.AreEquivalent(new[] { new Vector2Int(-3, 5), new Vector2Int(-3, 6) }, SecondFloorRules.StairExits(1003, Vector2Int.zero, 0));
        CollectionAssert.AreEquivalent(new[] { new Vector2Int(5, 3), new Vector2Int(6, 3) }, SecondFloorRules.StairExits(1003, Vector2Int.zero, 1));
    }
    [Test] public void Spiral_IsThreeByThree() => Assert.AreEqual(9, SecondFloorRules.StairSquares(1004, Vector2Int.zero, 2).Distinct().Count());
    [TestCase(1003)] [TestCase(1004)] public void ExitsAndFoot_AreOutsideTheStair(int id)
    {
        for (int t = 0; t < 4; t++)
        {
            var own = SecondFloorRules.StairSquares(id, new(9, 9), t);
            Assert.IsEmpty(own.Intersect(SecondFloorRules.StairExits(id, new(9, 9), t)));
            Assert.IsEmpty(own.Intersect(SecondFloorRules.StairFoot(id, new(9, 9), t)));
        }
    }
    [Test] public void Railings_RunRoundTheEdge() => Assert.AreEqual(10, SecondFloorRules.Railings(Block(0, 0, 3, 2), new HashSet<Vector2Int>(), new HashSet<Vector2Int>()).Count);
    [Test] public void Railings_OpenAtTheStair()
    {
        var r = SecondFloorRules.Railings(Block(0, 0, 3, 2), new HashSet<Vector2Int> { new(2, 0) }, new HashSet<Vector2Int> { new(3, 0) });
        Assert.AreEqual(9, r.Count);
        Assert.IsFalse(r.Contains((new Vector2Int(2, 0), Vector2Int.right)));
    }
    [Test] public void Room_NeedsAStair()
    {
        var deck = Block(0, 0, 12, 12); var rooms = new[] { (Room, Door) };
        Assert.IsFalse(SecondFloorRules.AllServed(deck, None, rooms));
        Assert.IsTrue(SecondFloorRules.AllServed(deck, new[] { new Vector2Int(0, 0) }, rooms));
        Assert.IsFalse(SecondFloorRules.AllServed(deck, new[] { new Vector2Int(40, 0) }, rooms));   // exit not on the deck
    }
    [Test] public void Room_NeedsItsSquares()
    {
        var deck = Block(0, 0, 12, 12); deck.Remove(new(9, 9));
        Assert.IsFalse(SecondFloorRules.AllServed(deck, new[] { new Vector2Int(0, 0) }, new[] { (Room, Door) }));
    }
    [Test] public void WayIn_DoesNotCrossAnotherRoom()
    {
        var deck = Block(0, 0, 12, 12);
        var wall = (new RectInt(0, 2, 12, 2), new Vector2Int(3, 2));   // right across the deck
        Assert.IsFalse(SecondFloorRules.AllServed(deck, new[] { new Vector2Int(0, 0) }, new[] { (Room, Door), wall }));
    }
}
```

- [ ] **Step 2: Run `SecondFloorRulesTests`.** Expected: does not compile, `SecondFloorRules` missing.
- [ ] **Step 3: Implement `SecondFloorRules`** with the signatures above.
- [ ] **Step 4: Run it again.** Expected: all pass.

---

### Task 2: The second grid, and saving

**Files:**
- Modify: `1. FSM/Core/FSM/Math/PlacementGrid.cs`, `Gameplay/SceneRegistry.cs`, `1. FSM/Core/FSM/PlacedObject.cs`, `1. FSM/Core/FSM/Finalization/PlacementFinalizer.cs`, `1. FSM/Core/FSM/Validation/PlacementValidator.cs`, `1. FSM/Core/Managers/SaveLoad/SaveData.cs`, `.../PlacementSystem.cs`, `1. FSM/Core/Managers/NavMeshManager.cs`, `Building/Rooms/RoomRecord.cs`
- Create: `Building/SecondFloor/SecondFloor.cs`
- Test: `SecondFloorGridTests.cs`

**Produces:**
- `PlacementGrid`: `int Level` (0 ground), `float BaseY` (0 ground; deck surface - 0.25 upstairs). `GetCellCenter` keeps its Y as it is.
- `SceneLookup.Grid` = the level 0 grid only; `SceneLookup.Upper`; `SceneLookup.On(int level)`; `SceneLookup.Finalizer(int level)`, `SceneLookup.Validator(int level)`
- `PlacedObject.level`, `SavedObject.level`, `RoomRecord.level` (ints, default 0)
- `PlacementFinalizer.Use(PlacementGrid)`, `PlacementValidator.Use(PlacementGrid)`
- `SecondFloor` (static): `Ensure()` makes the upper grid, finalizer and validator on one runtime object, same size and origin as the ground grid; `HashSet<Vector2Int> Deck`; `bool IsUnderDeck(Vector2Int)`; `event Action Changed`; `void Touch()` rebuilds `Deck` from the upper grid and raises `Changed`

- [ ] **Step 1: Failing tests** (build two grids on GameObjects, as other grid tests do)

```csharp
[Test] public void Upstairs_StandsOnItsBase()      // floor item, objHeight 0.25, BaseY 5.5: its centre lands at 5.625
[Test] public void GroundGrid_IsUnchanged()        // same item on level 0: centre at 0.125
[Test] public void Rebuild_TakesOnlyItsOwnLevel()  // two registered objects in one square, levels 0 and 1: each grid holds one
[Test] public void Lookup_NeverReturnsTheUpperGrid()
[Test] public void OldSave_HasLevelZero() => Assert.AreEqual(0, JsonUtility.FromJson<SavedObject>("{\"id\":5,\"x\":1,\"y\":2}").level);
```

- [ ] **Step 2: Run.** Expected: fails to compile.
- [ ] **Step 3: Grid.** In `UpdateStackPositions` add `BaseY` to every Y it writes; `GetFloorTopY` starts at `grid.BaseY` instead of 0; `RebuildFromRegistry` skips objects whose `level` differs from `Level`.
- [ ] **Step 4: Level on objects.** The finalizer stamps `po.level = _grid.Level`. `SpawnFromSave`, `ClearAll` and capture use `SceneLookup.On(level)`. Each of the three `RebuildFromRegistry` calls in `PlacementSystem` is followed by the same call on `Upper`, then `SecondFloor.Touch()`. Rooms are restored per level.
- [ ] **Step 5: Replace the scene searches** for finalizer and validator in `HalBuilder`, `HalPlanner`, `PlacementStateMachine` and `PlacementSystem:1144` with `SceneLookup.Finalizer(0)` / `Validator(0)`; with two of each in the scene a search may return either.
- [ ] **Step 6: NavMesh floor cache.** `TryAddFloorToCache` and `OnPlacedObjectUnregistered` ignore `level != 0`, so the ground under a deck keeps its mesh.
- [ ] **Step 7: Run the new tests, then all EditMode tests.** Expected: all pass, nothing older broken.
- [ ] **Step 8: Play check.** Load the newest save: same object count as before the change (compare `PlacedObjectRegistry.Count`), F5 then F9, same count and heights.

---

### Task 3: The deck

**Files:**
- Create: `Building/SecondFloor/DeckBuildState.cs`, `DeckCommand.cs` (`DeckCommand` buys squares, `SellDeckCommand` sells), `DeckLook.cs`, `Gameplay/Editor/SecondFloorSetup.cs`
- Modify: `PlacementStateMachine.cs`, `PlacementValidator.cs`, `1. FSM/Core/FSM/States/DeleteState.cs`, `UI_UX/Hud/BuildCatalog.cs`
- Test: `DeckRulesTests.cs`

**Consumes:** Tasks 1 and 2.
**Produces:**
- `Tools > Second Floor > Build Pieces` (`SecondFloorSetup.BuildAll()`), re-runnable: deck item 1002 (1 x 1, `isFloor`, objHeight 0.25, category "Floor", GL line as the other floor items), registered in `ObjDataRegistry` and the build menu
- `static string SecondFloor.DeckProblem(Vector2Int cell)`: null, "Needs a foundation under it", "Something here is too tall" or "Already there"
- `static bool SecondFloor.MayStandUnder(ObjDataSO data)`: false for category "Racking", for "Walls" that are not a `RoomRules.IsStructure` id, for `replacesWalls`, and for `objHeight` or `worldYOffset` above 4.2
- `static string SecondFloor.SellProblem(ICollection<Vector2Int> squares)`: null or "A room upstairs needs this"

- [ ] **Step 1: Failing tests** for `MayStandUnder`: pallet (0.165) yes, vending machine (2.0) yes, rack no, building wall no, office wall 965 yes, dock door no, a light hung at 5 m no.
- [ ] **Step 2: Run.** Expected: fails to compile.
- [ ] **Step 3: Implement the three rules** and call `MayStandUnder` from `PlacementValidator.IsSingleCellValid` (grid level 0, square under a deck).
- [ ] **Step 4: `DeckBuildState`.** Rectangle drag modelled on `RoomBuildState`: baby blue for good squares, red for the others, price of the good squares at the mouse. Release buys the good squares in one `DeckCommand`; not enough money = "Not enough money" and nothing bought. The deck tool always works on the ground view's squares and does not switch the view.
- [ ] **Step 5: Delete.** A swipe or click on deck squares in the 2nd view sells them in one `SellDeckCommand` at `MoneyService.SellBackRate`; `SellProblem` refuses the whole swipe with a toast. Undo restores.
- [ ] **Step 6: `DeckLook`.** Listens to `SecondFloor.Changed`. Merged meshes for beams under outer edges and yellow railings (1.05 m high, top and middle bar, posts every square) from `SecondFloorRules.Railings`. No colliders.
- [ ] **Step 7: Run all EditMode tests, then check in Play:** drag 6 x 8 over a floor with one rack in it (47 or fewer squares, rack square red), the money taken equals squares x 250, undo, redo, sell half, save + load, a rack refused underneath, a pallet accepted. Screenshot from above and from floor level.

---

### Task 4: The floor button

**Files:**
- Create: `Building/SecondFloor/FloorView.cs`; tool pictures `floor_ground.png`, `floor_second.png` beside the other dock tool icons
- Modify: `PlacementStateMachine.cs`, `RaycastController.cs`, `1. FSM/Core/FSM/Preview/PreviewController.cs`, `BuildMenuUI.cs`, `DepartmentDockLayout.cs`, `Building/Roof/RoofService.cs`, `Gameplay/WallVisibilityManager.cs`

**Produces:** `FloorView.Level` (0 or 1), `FloorView.Set(int level)`, `event Action FloorView.Switched`, `FloorView.Refresh()`

- [ ] **Step 1: The tools per floor.** `PlacementStateMachine` builds its raycast, build, delete, move and room states once per level from `SceneLookup.On/Finalizer/Validator(level)` and uses the set for `FloorView.Level`. `Set` calls `CancelAll()` first, so nothing held changes floor. Decks and stairs stay on the ground set; cooling stays as it is.
- [ ] **Step 2: Which items upstairs.** In the 2nd view the build click accepts room items, room extras, vending machines and decor from the catalogue groups `breakroom` and `decor`; other items toast "That stays on the ground floor". Deck and stair items first switch the view to Ground.
- [ ] **Step 3: The mouse.** At level 1 `RaycastController` takes `HitCell` from where the ray meets the deck surface height, and `HitObject` only from objects with `level == 1` or people above 4 m. At level 0 the upstairs colliders are off.
- [ ] **Step 4: Showing and hiding.** At level 0 every renderer of level 1 objects, `DeckLook` and people standing higher than 3 m above the ground floor gets `forceRenderingOff`, and level 1 colliders are off. Stairs stay visible. Never `SetActive(false)`: that removes objects from the registry and the save. `Set` finishes running `RoomDropIn` and `PlacementDrop` shows first, because they use the same flag. People are re-judged twice a second.
- [ ] **Step 5: Roof and walls.** `RoofService.Visible` is false at level 1. `WallVisibilityManager` skips level 1 walls in its slide and its most-common-height count; upstairs walls shrink in height instead (Mid 0.6, Lowered 0.3), because sliding would push them through the deck.
- [ ] **Step 6: The button.** Tool id `floor` in a fourth quad position beside the view tools and in the build bar's tool row; lit at level 1; tooltip "Ground floor / 2nd floor". Hidden while there is no deck; selling the last deck square sets level 0.
- [ ] **Step 7: Check in Play** at 16:9 and 4:3 with a simulated mouse: switch both ways, place a plant and a vending machine upstairs, click them, **place upstairs, switch to Ground, press Undo: the upstairs item goes**, raise / lower walls on both floors, roof on and off, save in the 2nd view and load: Ground view, everything there. Screenshots of both views.

---

### Task 5: Stairs

**Files:**
- Create: `Building/SecondFloor/SecondFloorStair.cs`, `StairBuildState.cs`, `StairCommand.cs`
- Modify: `Gameplay/Editor/SecondFloorSetup.cs`, `NavMeshManager.cs`, `DeleteState.cs`, `MoveState.cs`
- Test: add to `SecondFloorRulesTests.cs`

**Consumes:** `Assets/_Project/Models/Stairs_Industrial.fbx`, `Stairs_Spiral.fbx` (Mr Savage's own exports, newer than the two in `Models/Stairs/`, which are not used; UV 1 = palette), material `AA_LowPolyCommon.mat`.
**Produces:**
- Prefabs and items 1003, 1004: `CanUseStairs` **off** (that flag means the small dock steps, whose climb is hard-coded in `AiNavigation`), `pathfindingClear` on, category "Barrier", footprint from `StairSquares`
- `SecondFloorStair`: `static IReadOnlyList<SecondFloorStair> All`, `Mesh Walk`, `Vector2Int[] Exits`
- `static string SecondFloor.StairProblem(int id, Vector2Int root, int turns)`: null, "Something is in the way", "No floor there", "The top must meet the second floor", "No room at the foot"
- `static string SecondFloor.StairSellProblem(SecondFloorStair)`: null or "A room upstairs needs this"

- [ ] **Step 1: Failing tests:** `AllServed` is still true after removing one of two exits, false after removing both.
- [ ] **Step 2: Run, then make them pass** if they do not already.
- [ ] **Step 3: Prefabs.** `SecondFloorSetup` places each model so its squares match `StairSquares` at turn 0 (industrial: climbs toward +Z, leaves to -X). Spiral: height x 0.983 plus a quarter landing plate at the top (x and z from 0 to 1.9875, 0.1 thick) with railings on its two inner sides. Click colliders are triggers.
- [ ] **Step 4: The walking surface.** `Walk` is a plain mesh, not drawn. Industrial: one slope the width of the treads from the floor to 4.64, plus the landing. Spiral: a strip of 32 steps between radius 0.35 and 1.7 rising 4.64 over one turn, plus the plate. Human agents climb up to 50 degrees; the industrial slope is about 36.
- [ ] **Step 5: NavMesh.** New `AddSecondFloorSources(sources, area, agentTypeID)`, called in both bake paths. For Human and Rat: a box per deck square (top at the deck surface) and each stair's `Walk`. For MHE: none of those, and a not-walkable box over each stair's squares.
- [ ] **Step 6: Placing and selling.** `StairBuildState`: ghost follows the mouse, R turns, a green mark on the exit squares, red with the reason when refused. Selling uses `StairSellProblem`. Move on a stair or deck toasts "Sell it and place it again". `SecondFloor.Touch()` after each change so the railing opens. When a stair or deck goes, people left upstairs without a way down are warped to the ground square below them.
- [ ] **Step 7: Check in Play.** Both stairs in all four turns: from a square in the warehouse, `NavMesh.CalculatePath` with the Human agent to a deck square is `PathComplete`; with the MHE agent it is not. Send one person up and down each stair with `SeekPosition` and photograph them mid-flight: feet on the steps within 0.15 m. Pathing on the ground under the deck still works for people and a reach truck. Sell a stair with somebody upstairs.

---

### Task 6: Rooms upstairs and lower walls

**Files:**
- Create: `Building/Rooms/RoomWallHeight.cs`
- Modify: `Building/Rooms/Editor/RoomPieceBuilder.cs`, `RoomPieceBuilder.Bathrooms.cs`, `RoomService.cs`, `RoomBuildState.cs`, `BuildRoomCommand.cs`, `1. FSM/Core/FSM/Data/BuildingData.cs`
- Test: `RoomLevelTests.cs`

**Produces:**
- `RoomWallHeight` on every wall, corner, T and door piece: children for full, 4.3 m and 3.3 m; `void Set(float height)` shows one; `float Height`
- `RoomService.At(Vector2Int cell, int level = 0)`, `IsWallOfRoom(cell, level = 0)`; `PieceOf`, `Touches`, `HoldsUpAnother` compare levels; `SyncWindows` uses level 0 rooms only
- `static float RoomService.WallHeightFor(RoomRecord room)`: 3.3 upstairs, 4.3 when any square is under a deck, else 9

- [ ] **Step 1: Failing tests:** two rooms on the same squares at levels 0 and 1 are found separately by `At`; neither holds up the other; `WallHeightFor` gives 3.3, 4.3 and 9.
- [ ] **Step 2: Run.** Expected: fails to compile.
- [ ] **Step 3: Pieces.** The builder makes the lower versions by leaving out the solid upper half and ending the glass, jambs and top rail at the given height, not by squashing: the door leaf stays 2.15 m. Bathroom pieces cut their wall mesh at that height with a flat cap. Rebuild with `Tools > Rooms > Build Office Pieces` and `Build Bathroom Pieces` (Main.unity open).
- [ ] **Step 4: Levels.** `Plan` stamps `room.level = grid.Level`. `RoomBuildState.Problem()` checks only rooms of its own level and, upstairs, adds "Must stand on the second floor" and "No stairs lead to that door" (`AllServed` with the new room, once the door is chosen). Every caller of `At` / `IsWallOfRoom` passes the level it works on.
- [ ] **Step 5: Heights.** `RoomService` sets heights on `Add`, on load and on `SecondFloor.Changed`. `BuildingData.ConfigureObstacle` uses `RoomWallHeight.Height` when present, so a 9 m block never cuts the deck above. Wall-hung pieces higher than the lower walls are checked: the cabinet over the kitchen counter must fit under 3.3 m.
- [ ] **Step 6: Run all EditMode tests, then check in Play:** all six rooms upstairs, a room under a deck, **a deck over an existing room (walls drop), sell it (walls rise)**, two rooms on the same squares on both floors, sell + undo, save + load, a deck square under a room refused for sale. Screenshots of each room upstairs with roof on, checked for walls poking through.

---

### Task 7: People and messes upstairs

**Files:**
- Create: `Actors/SameFloor.cs`; Test `SameFloorTests.cs`
- Modify: `Actors/AiNavigation.cs`, `Actors/EmployeeSystem/BreakActivity.cs`, `BreakActivity.Vending.cs`, `BreakService.cs`, `CrewStage.cs`, `HrService.Meeting.cs`, `ShiftDutyService.cs` (lines 705, 736, 775), `SupervisorTalks.cs`, `AccidentService.Scene.cs` (line 187), `Gameplay/BackOffice/BuyerService.cs`, `Gameplay/Sanitation/CleanupService.cs`, `BathroomRules.cs` (`Mess`), `MessService.cs`, `MessView.cs`

**Produces:**
- `static float SameFloor.Distance(Vector3 a, Vector3 b)`: flat distance, or `float.MaxValue` when the heights differ by 2 m or more
- `Mess.level` (int, default 0); `MessService.Center(Vector2Int c, int level = 0)`

- [ ] **Step 1: Failing tests:** `Distance((0,1,0), (3,1.2,4))` is 5; `Distance((0,1.1,0), (0,5.75,0))` is `float.MaxValue`; an old `Mess` JSON loads with level 0.
- [ ] **Step 2: Run, implement, run again.** Expected: pass.
- [ ] **Step 3: Arrival checks.** Every "are they there yet" and "how far apart" test in the files above uses `SameFloor.Distance`. Directions for facing stay flat. In `AiNavigation` the flat 1 m tests in the seek (`flatToTask`, `toTarget`) also need the same floor.
- [ ] **Step 4: Bathrooms.** Messes carry the room's level through spreading, stepping, clicking, cleaning and drawing.
- [ ] **Step 5: Check in Play,** each upstairs, one person watched from start to finish: a break (coffee, chair, back to work), punching in at an upstairs time clock, a bathroom visit, a clog cleaned, a buyer at the desk, an HR meeting, a vending purchase and a vendor delivery. Then the same break downstairs. Save + load while someone is upstairs and while someone is on a stair. Note how much of a break the walk takes and tell Mr Savage.

---

### Task 8: The whole thing in one run

- [ ] **Step 1:** All EditMode tests. Expected: all pass.
- [ ] **Step 2:** A fresh Play session on a copy of a real save: deck, stair, break room and office upstairs, then one game day at 3x with orders running. Watch for `[AiNavigation]` and `[MheTravel]` warnings that name squares under or beside the deck.
- [ ] **Step 3:** Median frame time in both views, with and without the second floor, same camera.
- [ ] **Step 4:** Load a save from before this work. Start a HAL block and check no floor button and no errors.
- [ ] **Step 5:** Put `Assets/_Saves`, `Docs/Playtest` and `ProjectSettings/TimeManager.asset` back. Add a section to `CLAUDE.md`: what was built, what was seen, what was not.
- [ ] **Step 6:** Send Mr Savage screenshots and the list of what was not seen.
