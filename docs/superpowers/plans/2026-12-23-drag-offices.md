# Drag-out rooms, part 1: the Buyer's Office - Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** The player drags out a Buyer's Office, places the door, then the furniture, and the buyer works in it.

**Architecture:** Nothing is created until the last required piece is down: the outline, walls, door and furniture are ghosts. One `BuildRoomCommand` then places ordinary grid objects (so lowering, saving and walking come for free) and adds a `RoomRecord` that ties them together. Rules live in a pure class with EditMode tests.

**Tech Stack:** Unity 6, C#, existing placement FSM, NUnit EditMode tests (`Assets/_Project/Tests/EditMode`), unityMCP.

**Spec:** `docs/superpowers/specs/2026-12-23-drag-offices-design.md`. HR Office and Break Room get their own short plans after this one works.

## Global Constraints

- Sizes count the wall squares. Furniture goes only on the inside squares.
- Buyer's Office: smallest 5 x 5 (3 x 3 inside), $35,000 base + $500 per square. 6 x 5 = $50,000.
- Required, in order: door, chair, desk, plant, plant. A desk is only valid directly in front of its chair.
- Extras: water cooler $500, rug $300, plant $150, chair + desk set $2,500.
- Money is taken once, when the last required piece is down. Right-click or Esc before that cancels everything.
- Morale: +1 Appreciated per 3 squares above the smallest size, at most +10.
- Selling refunds (base + squares) x the difficulty's sell-back rate. Paid extras are kept for free re-placing.
- Walls: warehouse wall height, lower half glass, upper half the warehouse wall's material.
- Offices already in saves keep working. No resizing.
- Do not commit unless Mr Savage asks. Never edit scripts while Play is running. Back up `Assets/_Saves` before any Play test.

## Review Focus

1. Drag crosses a rack, a pallet, a person, a door or the floor edge: outline red, nothing placed, no money.
2. Room drawn against a warehouse wall: that side uses the wall (no double wall, no charge for a wall that auto-turns into a T).
3. Save, load or F9 halfway through setup: nothing half-built and nothing charged.
4. Not enough money: red outline with the price; money re-checked at the last piece.
5. Deleting or moving one wall, door or required piece of a room: it must not leave a broken office (delete sells the whole room after a confirm; walls and door do not move).

## Files

All new scripts in `Assets/_Project/Scripts/Building/Rooms/`: `RoomRules.cs` (pure), `RoomRecord.cs`, `RoomService.cs`, `BuildRoomCommand.cs`, `RoomBuildState.cs`, `Editor/RoomPieceBuilder.cs` (in the folder of the existing editor assembly if it cannot live here).

---

### Task 1: Room rules

**Files:** Create `Building/Rooms/RoomRules.cs`; test `Assets/_Project/Tests/EditMode/RoomRulesTests.cs`.

**Produces:**
```csharp
public enum RoomType { BuyerOffice }
public static class RoomRules {
  static bool Fits(RoomType t, int w, int h);                 // w,h include walls; either way round
  static int Price(RoomType t, int w, int h);
  static int MoraleBonus(RoomType t, int w, int h);
  static bool IsWall(RectInt room, Vector2Int c);             // outer ring
  static bool IsCorner(RectInt room, Vector2Int c);
  static bool DoorAllowed(RectInt room, Vector2Int c, Func<Vector2Int,bool> openFloor); // ring, not corner, openFloor just outside and inside
  static Vector2Int Inside(RectInt room, Vector2Int door);    // the square just inside
  static bool CanReach(RectInt room, Vector2Int from, Vector2Int to, ICollection<Vector2Int> blocked); // 4-way walk on inside squares
  static bool DeskAllowed(Vector2Int chair, int chairTurns, IReadOnlyList<Vector2Int> deskCells);      // desk touches the chair's front, faces it
}
```

- [ ] Write tests: `Fits` false 4x5, true 5x5 and 7x5; `Price(6,5) == 50000`, `Price(5,5) == 47500`; `MoraleBonus` 5x5 = 0, 6x5 = 1, 20x20 = 10; door refused on a corner and where outside is blocked; `CanReach` false when the inside is cut in two; `DeskAllowed` true in front, false behind and beside, for all four turns.
- [ ] Run EditMode tests; expect the new ones to fail to compile.
- [ ] Implement.
- [ ] Run EditMode tests; expect 200 old + new all passing.

### Task 2: Office wall pieces

**Files:** Create `Building/Rooms/Editor/RoomPieceBuilder.cs` (`Tools > Rooms > Build Office Pieces`); prefabs in `Prefabs/Rooms/`; SOs in `ScriptableObjects/PrefabSOs/`; registry entries.

**Produces:** ObjDataSOs `Office Wall` (965), `Office Corner` (966), `Office Door` (967): category `Walls`, cost 0, 1x1, same layer as `Wall.prefab` (that is what Raise / Lower tracks).

- [ ] Height and thickness measured from `Wall.prefab` (`WallVisibilityManager.VisibleTopY`), not typed. Glass = `OfficeGlass.mat`; top = the wall's own material. Door: glass leaf 2.1 m, glass above it to half height, no collider or NavMesh block across the opening.
- [ ] The names are not in `WallConnectivityManager.AutoShapeNames`, so office pieces are never swapped. Warehouse `Wall`s beside them may swap: pass no charge for swaps caused by a room (`RecomputeArea` must accept `money: null`; check `ReplaceInPlace` for it).
- [ ] Verify in Play: place a row by code beside a warehouse wall; screenshot at Full, Mid and Lowered; tops level and faces flush.

### Task 3: Furniture pieces

**Files:** extend `RoomPieceBuilder.cs`.

**Produces:** SOs in category `Office Furniture` (not shown in the build catalogue): `Office Chair` (968, 1x1, the existing Computer Chair with its `Seat`), `Office Desk` (969, 2x1, desk + monitor named `Monitor` + `Keyboard` + `Mouse` + tower), `Office Plant` (970, $150), `Water Cooler` (971, $500), `Office Rug` (972, $300, walkable). Required pieces cost 0 (in the room price).

- [ ] Models and positions copied from `BackOfficeSetup.Build`. Each is an ordinary carving placeable except the rug.
- [ ] Verify: each places by code on an empty floor square and stays inside its footprint (compare renderer bounds to the cells).

### Task 4: Room record, commit, save, sell

**Files:** Create `RoomRecord.cs`, `RoomService.cs`, `BuildRoomCommand.cs`; modify `Managers/SaveLoad/SaveData.cs` (`List<RoomRecord> rooms`) and `PlacementSystem.cs`; modify `Gameplay/BackOffice/BuyerOffice.cs`.

**Produces:**
```csharp
[Serializable] class RoomRecord { string id; int type; int x, y, w, h; int paid; List<Piece> pieces; List<int> storedExtras; }  // Piece { int id, x, y, rot }
class RoomService { static IReadOnlyList<RoomRecord> All; static RoomRecord At(Vector2Int c); static void Sell(RoomRecord r); }
class BuildRoomCommand : ICommand   // Execute: place pieces, charge RoomRules.Price, register. Undo: remove and refund in full.
// BuyerOffice gains:
void Bind(Transform seat, Transform door, Seat chair, Renderer keyboard, Renderer mouse, Renderer monitor);
static BuyerOffice For(EmployeeIdentity e);   // nearest desk nobody else sits at, as HrOffice.For does
```

- [ ] Each desk set gets its own `BuyerOffice` object (seat beside the chair, door point just outside the door), rebuilt from the record after load. `BuyerService.OfficeFor` uses `BuyerOffice.For`.
- [ ] Verify in Play by code: commit a 6x5 room (money -$50,000), buyer walks in through the door and sits, save + load (with a Play restart) keeps room and money, sell refunds `50000 * SellBackRate`, undo / redo of the build returns the exact money.

### Task 5: Drawing it

**Files:** Create `RoomBuildState.cs`; modify `FSM/Controllers/PlacementStateMachine.cs` (`EnterRoom(RoomType)`) and `UI_UX/BuildMenuUI.cs` (picking item 942 calls `EnterRoom` instead of placing the fixed box).

**Consumes:** Tasks 1-4. Stages: `Drag -> Door -> Chair -> Desk -> Plant -> Plant -> commit`.

- [ ] Drag: press, drag, release. Green only if `Fits`, every square is free floor or an existing wall on the ring, nobody stands inside, and the money is there; the outline shows size and price. Release on red does nothing.
- [ ] Flag (Mr Savage): a small flag stands over the first square from the press. First line the room's name ("Buyer's Office"), under it the price, counting up and down as the drag grows and shrinks; red with the reason while it does not fit.
- [ ] Drop-in (Mr Savage): on the last piece the whole room falls a little and bounces into place, like Two Point Hospital (walls ripple round, then furniture). Positions end exact; unscaled time, so it plays while paused.
- [ ] Door, then pieces one at a time as ghosts; R / scroll turns. Red per `DoorAllowed`, `DeskAllowed`, and `CanReach(inside door -> a square beside every chair)`. A line at the top says what to place now.
- [ ] Right-click or Esc clears every ghost. Leaving the state any other way (load, another tool, build key) does the same.
- [ ] Verify in Play with simulated mouse (`IgnoreFocus`, press-drag-release): the whole flow, cancel at each stage, a red drag over a rack, a drag against a warehouse wall, F9 mid-setup. Screenshot each stage.

### Task 6: Morale, extras, delete and move

**Files:** modify `Actors/EmployeeSystem/EmployeeFeelings.cs` (Appreciated), `States/DeleteState.cs`, `States/MoveState.cs`, `RoomService.cs`, `UI_UX/Hud/BuildCatalog.cs`.

- [ ] A person whose desk is in a room gets `MoraleBonus` added to Appreciated; the tooltip says "Roomy office".
- [ ] Extras and the chair + desk set are bought from the Offices tab, only placeable inside a room, under the same red / green rules; stored extras are placed for free first.
- [ ] Delete on a wall, door or required piece: confirm "Sell the whole office for $X?"; on an extra: store it. Move: furniture only, within its room; walls and door refuse with the invalid sound.
- [ ] Verify in Play: each of those, the bonus on the buyer's Staff Files bar, then all EditMode tests. Add a short CLAUDE.md note.
