# Maintenance Shop Round 1 Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** A drag-out Maintenance Shop with mechanics who repair worn-out machines and do PMs, plus an outside mechanic for players without a shop.

**Architecture:** Each machine gets a `MachineCondition` (damage and state) next to its `EquipmentBattery`. The gates that already keep people off a flat machine also keep them off a broken one. `MaintenanceService` decides who fixes what; `MaintenanceRules` holds every number. The shop is a new `RoomType` in the drag-out room system.

**Tech Stack:** Unity 6 (URP), C#, UI Toolkit built in code, NavMesh, NUnit EditMode tests.

**Spec:** `docs/superpowers/specs/2026-12-24-maintenance-shop-design.md` (Round 1 and "For every round")

## Global Constraints

- Shop: 8x8 or bigger counting walls, $30,000 at 8x8, $200 for each extra square, ground floor only. Door 3 squares wide. Bay 3x3. One more bay for every 40 extra squares, 3 at most.
- Wear: +0.8 for every game hour of driving. Amber from 60, red and smoking from 85, breaks at 100.
- A breaking machine first finishes the pallet on its forks at a crawl. A pallet is never lost.
- Parts: jack $150, dock stocker $600, reach truck $1,200. Bay time: 1, 2, 3 h. Outside mechanic: $450, $1,800, $3,600, arrives in 3 to 6 h. PM parts: $50, $100, $150; 1 h.
- PM setting: off, 3, 7 or 14 days. Starts at 7. No shop means no PMs.
- Mechanic wage $22 to $34 an hour. Money line "Maintenance".
- Off in HAL blocks (`AccidentService.Active`). The game never pauses. No modal windows.
- Old saves: machines start with a random 0 to 30 damage.
- Machines travel only through `MheTravel.Leg / Turn / Straight`. No other travel loop.
- Commit nothing unasked: no commit steps below. The folder holds uncommitted work from another session (second floor walls): add to those files, revert nothing.
- Never edit scripts during Play. After each edit: `refresh_unity`, 0 `error CS` in `Logs/Editor.log`, `GameCore.Simulation.dll` newer than the `.cs`.
- "Run tests" below = `run_tests` (EditMode) over the Unity bridge. Before Play tests, back up `Assets/_Saves` and put it back after.

## Review Focus

1. A machine sold, or its shop sold, during a repair: the mechanic goes back to work, no error, no leftover job (Task 5).
2. Save and load at every stage: waiting, limping, in the bay, outside mechanic ordered. The job starts again and nothing is charged twice (Tasks 3, 6).
3. The mechanic's shift ends, or they get hurt, while driving a machine: the machine never blocks an aisle for good (Task 5).
4. The only dock stocker breaks halfway through a trailer: the pallet in hand lands, the rest of the trailer waits and resumes after the repair (Task 3).
5. A jack breaks with a half-picked order: the freight gets staged and the order still completes (Task 3).

## Files

Create in `Assets/_Project/Scripts/Gameplay/Maintenance/`:
- `MaintenanceRules.cs`: every number and decision, no scene access.
- `MachineCondition.cs`: damage and state of one machine, smoke and squeak.
- `MaintenanceService.cs`: job list, mechanics, PM planning, money, alerts, saving.
- `MaintenanceService.Outside.cs`: the outside mechanic's visit.
- `MaintenanceShop.cs`: one built shop: its bays and stand points.
- `MaintenanceUI.cs`: the window.

Also create `Building/Rooms/Editor/RoomPieceBuilder.Shop.cs`, `Art/Tools/shop_art.py`, and in `Tests/EditMode/`: `MaintenanceRulesTests.cs`, `ShopRoomTests.cs`.

---

### Task 1: Prove that machines can use a bay (nothing kept)

Do this before any art. It decides whether the bay works at all.

- [x] **Step 1:** In Play on slot 3, use `execute_code` to place ordinary walls as an 8x8 room with a 3-square gap in one side, on free floor off the lanes and aisles. Wait for the NavMesh rebuild.
- [x] **Step 2:** For one jack, one reach truck and one dock stocker, 10 times each: `MheTravel.Leg` to 3 m outside the gap, `Turn` to face in, `Straight` to the bay's middle, `Straight` back out. Log arrivals, failures and any `[MheTravel]` or `MHEBoundary` line. Take a screenshot of each machine in the bay.
- [x] **Step 3:** Decide:
  - 9 of 10 or better for all three: go on.
  - Otherwise put the bay's middle one square closer to the door and test again.
  - If it still fails: stop and tell Mr Savage. The way out is fixing machines where they stand.
- [x] **Step 4:** Write the result and the approach distance that worked under this task. Stop Play without saving.

**Result (2026-12-24, slot 3, 3x, crew taken out):** jack 10/10, reach truck 10/10, dock stocker 10/10. Approach 3 m outside the gap, bay middle 5 squares in from the door, 1.5 m/s in and out. Legs ended 0.23 to 0.39 m from the approach point; the straight drive corrects that. No `[MheTravel]` or `MHEBoundary` line, no outline in a wall. Not tested: with crew and traffic around.

### Task 2: The rules

**Files:** Create `MaintenanceRules.cs`, `MaintenanceRulesTests.cs`

**Interfaces, produces:**
```csharp
public enum MachineKind { PalletJack, DockStocker, ReachTruck }
// Saved as numbers: append only.
public enum MachineState { Working, Finishing, Broken, Limping, InBay, FixedOnSite, OutsideOrdered }
public enum FixJob { Repair, Pm }

public static class MaintenanceRules
{
    public const float WearPerHour = 0.8f, Amber = 60f, Red = 85f, Broken = 100f, LimpSpeed = 0.5f;
    public const int LimpMinutes = 10, PmMinutes = 60, OutsideMin = 180, OutsideMax = 360, DefaultPmDays = 7;
    public static readonly int[] PmChoices = { 0, 3, 7, 14 };
    public static float Wear(float damage, float drivenMinutes);
    public static int Parts(MachineKind k, FixJob job);
    public static int OutsidePrice(MachineKind k);
    public static int BayMinutes(MachineKind k, FixJob job, float skill, bool onSite);
    public static bool PmDue(int pmDays, long lastPm, long now);
    public static bool MayTakeForPm(bool busy, bool carrying, int otherWorkingOfKind, bool workWaiting);
    public static MachineState OnBroken(bool busy, bool carrying);
    public static MachineState AfterLoad(MachineState saved);
    public static float StartDamage(float roll01);
}
```

- [ ] **Step 1: Write the failing tests**
```csharp
[Test] public void Wear_IsPointEightAnHour_AndStopsAtAHundred()
{
    Assert.AreEqual(0.8f, MaintenanceRules.Wear(0f, 60f), 0.001f);
    Assert.AreEqual(100f, MaintenanceRules.Wear(99.9f, 600f), 0.001f);
}
[TestCase(MachineKind.PalletJack, 150, 50, 450, 60)]
[TestCase(MachineKind.DockStocker, 600, 100, 1800, 120)]
[TestCase(MachineKind.ReachTruck, 1200, 150, 3600, 180)]
public void Prices_AndTimes(MachineKind k, int parts, int pm, int outside, int minutes)
{
    Assert.AreEqual(parts, MaintenanceRules.Parts(k, FixJob.Repair));
    Assert.AreEqual(pm, MaintenanceRules.Parts(k, FixJob.Pm));
    Assert.AreEqual(outside, MaintenanceRules.OutsidePrice(k));
    Assert.AreEqual(minutes, MaintenanceRules.BayMinutes(k, FixJob.Repair, CoachRules.SkillNormal, false));
    Assert.AreEqual(minutes * 2, MaintenanceRules.BayMinutes(k, FixJob.Repair, CoachRules.SkillNormal, true));
}
[Test] public void SkilledMechanic_IsFaster() => Assert.Less(
    MaintenanceRules.BayMinutes(MachineKind.ReachTruck, FixJob.Repair, 90f, false),
    MaintenanceRules.BayMinutes(MachineKind.ReachTruck, FixJob.Repair, 20f, false));
[Test] public void PmDue_AfterTheChosenDays_NeverWhenOff()
{
    Assert.IsFalse(MaintenanceRules.PmDue(7, 0, 7 * 1440 - 1));
    Assert.IsTrue(MaintenanceRules.PmDue(7, 0, 7 * 1440));
    Assert.IsFalse(MaintenanceRules.PmDue(0, 0, 999999));
}
[TestCase(true, false, 3, false, false)]    // busy
[TestCase(false, true, 3, false, false)]    // pallet on its forks
[TestCase(false, false, 0, true, false)]    // last one of its kind, work waiting
[TestCase(false, false, 0, false, true)]
[TestCase(false, false, 1, true, true)]
public void MayTakeForPm(bool busy, bool carrying, int others, bool waiting, bool ok) =>
    Assert.AreEqual(ok, MaintenanceRules.MayTakeForPm(busy, carrying, others, waiting));
[Test] public void Breaking_FinishesTheJobFirst()
{
    Assert.AreEqual(MachineState.Finishing, MaintenanceRules.OnBroken(true, false));
    Assert.AreEqual(MachineState.Finishing, MaintenanceRules.OnBroken(false, true));
    Assert.AreEqual(MachineState.Broken, MaintenanceRules.OnBroken(false, false));
}
[TestCase(MachineState.Limping, MachineState.Broken)]
[TestCase(MachineState.InBay, MachineState.Broken)]
[TestCase(MachineState.FixedOnSite, MachineState.Broken)]
[TestCase(MachineState.OutsideOrdered, MachineState.OutsideOrdered)]
[TestCase(MachineState.Working, MachineState.Working)]
public void AfterLoad_WorkUnderWayStartsAgain(MachineState saved, MachineState now) =>
    Assert.AreEqual(now, MaintenanceRules.AfterLoad(saved));
[Test] public void OldSaves_StartBetweenZeroAndThirty()
{
    Assert.AreEqual(0f, MaintenanceRules.StartDamage(0f)); Assert.AreEqual(30f, MaintenanceRules.StartDamage(1f));
}
```
- [ ] **Step 2:** Run tests. Expected: does not compile, `MaintenanceRules` is missing.
- [ ] **Step 3:** Implement. `BayMinutes` divides by `CoachRules.SkillPace(skill)` and doubles on site. A PM is 60 minutes for every kind.
- [ ] **Step 4:** Run tests. Expected: all pass.

### Task 3: Machines wear, break and stop

**Files:** Create `MachineCondition.cs`. Modify `EquipmentBattery.cs`, `MHEOperatorSlot.cs`, `OrderSelectionTaskDriver.PalletJack.cs`, `TrailerLoadController.cs`, `TrailerLoadController.Blockers.cs`, `TrailerOffloadController.cs`, `EquipmentBatteryPanels.cs`

**Interfaces, produces:**
```csharp
public class MachineCondition : MonoBehaviour
{
    public static IReadOnlyList<MachineCondition> All { get; }
    public static MachineCondition Of(Component c);
    public MachineKind Kind { get; }
    public float Damage { get; }
    public MachineState State { get; }
    public bool OutOfService { get; }          // everything except Working
    public bool Paid;                          // parts for the job under way are already charged
    public long LastPm, OutsideDue;            // game minutes
    public EmployeeIdentity Mechanic;          // the only one allowed aboard while out of service
    public void AddDamage(float points);
    public void SetState(MachineState s);
    public void Fixed();                       // damage 0, Working, LastPm = now, Paid = false
    public string Save();                      // ";dmg=57.2;st=2;pm=12345;due=0;paid=1"
    public void Load(string customData);
}
```

- [ ] **Step 1:** Attach it in `EquipmentBattery.Attach`. Wear uses `EquipmentBattery.IsMoving`. `WriteCustomData` appends `Save()`, `LoadCharge` calls `Load`. With no `dmg=` in the text use `StartDamage(Random.value)` and `LastPm = now`, but 0 damage for a machine the player just bought. Damage saves on every whole point and every state change.
- [ ] **Step 2: Gates.** `MHEOperatorSlot.BatteryFlat` is also true when out of service. `AcceptsOperator` is false when out of service. `AcceptsOperatorFrom` is true for `Mechanic`. Add the same check wherever code reads `NeedsCharge` directly: `OrderSelectionTaskDriver.PalletJack.cs` (`JackOutOfPower` and the two jack searches near lines 361 and 386), `TrailerLoadController.cs:540`, `TrailerLoadController.Blockers.cs:234`. `TrailerOffloadController.OffloadRoutine` checks nothing between pallets today: add a stop next to its "operator no longer aboard" check (same `completedAllPallets = false` way out, which gives the trailer back to the next dock stocker). Without it a broken machine empties the whole trailer first.
- [ ] **Step 3: Finishing.** At 100, use `OnBroken`. While `Finishing`, `EquipmentBattery.SpeedMultiplier` is times `LimpSpeed`. When neither `IsBusy` nor `CarryingPallet`: step the driver off, `Broken`. A jack takes the existing flat-battery stop: the selector stages what is aboard, then the order gets a follow-up trip.
- [ ] **Step 4:** In `EquipmentBattery.Update`, while out of service and not `Finishing`: stop the idle, lap and charge routines, skip everything from `UpdateDriverless` to the stray-navigation check, still save and handle clicks. Otherwise it would throw the mechanic off or send a helper.
- [ ] **Step 5:** Smoke and a squeak from 85 (`RotFx` cloud as the pattern, dark gray). Condition bar on the machine card: green, amber from 60, red from 85, and the state in words.
- [ ] **Step 6: Check in Play** (set damage to 99.9 by command):
  - Reach truck in the middle of a putaway: pallet ends in its slot, then the machine stops empty.
  - The only dock stocker, halfway through a trailer: pallet lands, the rest stays. `Fixed()` by command: unloading goes on.
  - Jack with a half-picked order: freight staged, order completes with another jack.
  - Save and load while broken: still broken, still empty.
  - `[EquipmentBattery]` and `[MheTravel]` warnings: none that were not there before.

### Task 4: The room

**Files:** Modify `RoomRules.cs`, `RoomBuildState.cs`, `BuildRoomCommand.cs`, `RoomService.cs`, `BuildCatalog.cs`. Create `ShopRoomTests.cs`, `RoomPieceBuilder.Shop.cs`, `shop_art.py`, `MaintenanceShop.cs`

**Interfaces, produces:**
```csharp
// RoomType.MaintenanceShop, added at the END of the enum
public const int ShopItem = 1005, ShopDoorId = 1006, ShopDoorSideId = 1007, BayId = 1008, WorkbenchId = 1009, ToolChestId = 1010,
                 PartsShelfId = 1011, WelderId = 1012, GreaseId = 1013, TireRackId = 1014, CalendarId = 1015;
public static bool SolidWalls(RoomType t);                                  // bathrooms and the shop: never window walls
public static bool GroundOnly(RoomType t);
public static Vector2Int[] DoorCells(RoomType t, RectInt room, Vector2Int door);   // the door's middle first; one square for other rooms
public static bool CanDriveIn(RectInt room, Vector2Int door, Vector2Int bay, ICollection<Vector2Int> solid);

public class MaintenanceShop : MonoBehaviour
{
    public static IReadOnlyList<MaintenanceShop> All { get; }
    public sealed class Bay { public Vector3 Centre, Approach, MechanicSpot; public Vector3 Facing; public MachineCondition In; }
    public IReadOnlyList<Bay> Bays { get; }
    public Bay FreeBay();
    public static MaintenanceShop Of(string roomId);
}
```
The winch is part of the bay piece, with its legs at the two back corners. Each bay gets one. The walls are the bathroom's solid walls (986 to 988).

- [ ] **Step 1: Write the failing tests**
```csharp
const RoomType Shop = RoomType.MaintenanceShop;
[TestCase(8, 8, true)] [TestCase(7, 9, false)] [TestCase(10, 8, true)]
public void Fits(int w, int h, bool ok) => Assert.AreEqual(ok, RoomRules.Fits(Shop, w, h));
[Test] public void Price() { Assert.AreEqual(30000, RoomRules.Price(Shop, 8, 8)); Assert.AreEqual(30000 + 16 * 200, RoomRules.Price(Shop, 10, 8)); }
[TestCase(8, 8, 1)] [TestCase(8, 13, 2)] [TestCase(12, 12, 3)] [TestCase(20, 20, 3)]
public void Bays_OneMorePerFortySquares(int w, int h, int bays) =>
    Assert.AreEqual(bays, RoomRules.Comes(Shop, w, h).Count(id => id == RoomRules.BayId));
[Test] public void Door_IsThreeWide_AndKeepsOffTheCorners()
{
    var room = new RectInt(0, 0, 8, 8);
    CollectionAssert.AreEquivalent(new[] { new Vector2Int(2, 0), new Vector2Int(3, 0), new Vector2Int(4, 0) },
        RoomRules.DoorCells(Shop, room, new Vector2Int(3, 0)));
    Assert.IsFalse(RoomRules.DoorAllowed(Shop, room, new Vector2Int(1, 0), _ => true));
    Assert.IsTrue(RoomRules.DoorAllowed(Shop, room, new Vector2Int(2, 0), _ => true));
}
[Test] public void DriveIn_NeedsThreeSquaresOfWidth()
{
    var room = new RectInt(0, 0, 8, 8); var door = new Vector2Int(3, 0); var bay = new Vector2Int(3, 5);   // bay = its middle square
    Assert.IsTrue(RoomRules.CanDriveIn(room, door, bay, new HashSet<Vector2Int>()));
    Assert.IsFalse(RoomRules.CanDriveIn(room, door, bay, new HashSet<Vector2Int> { new(3, 3) }));
}
[TestCase(8, 8)] [TestCase(8, 13)] [TestCase(12, 12)] [TestCase(16, 8)]
public void ALayoutExists_ForEverySize(int w, int h)      // same greedy search the bathroom tests use
```
- [ ] **Step 2:** Run tests. Expected: does not compile.
- [ ] **Step 3:** Implement in `RoomRules`. `DoorAllowed` gets an overload that takes the room type and asks for open floor inside and outside of all three squares. `CanDriveIn` slides a 3x3 block from the squares inside the door to the bay. `LayoutAllowed` calls it for every bay and wants the front of the workbench reachable on foot. Workbench = three wide like the counter; the other pieces are one square with their back to a wall; the calendar can be walked under.
- [ ] **Step 4:** Run tests. Expected: all pass, the old room tests too.
- [ ] **Step 5:** Building it. `BuildRoomCommand` puts `ShopDoorId` in the middle and `ShopDoorSideId` on both sides instead of walls. Refused: upstairs ("Only on the ground floor"), on a staging lane, a door on a wall shared with another room. `RoomService.SyncWindows` uses `SolidWalls` where it asks for bathrooms today. `Bind` makes the `MaintenanceShop`. Go through every other user of `IsDoor`, `Inside` and `Outside` so all three door squares count and stay free: `RoomBuildState.cs`, `RoomService.cs`, `DeckColumns.cs:73`, `SecondFloor.cs:214`.
- [ ] **Step 6:** Pieces: `Tools > Rooms > Build Shop Pieces`, from the Synty props in the project and boxes, painted by `shop_art.py` (oily concrete, bay stripes, calendar, build icon). The door piece rolls up through `RollupDoorController` for machines and people. Door sides and bay are `pathfindingClear`. Add the items to the registry, the scene's build list and `BuildCatalog` ("breakroom" group).
- [ ] **Step 7: Check in Play:** draw it with a simulated mouse at 8x8 and 12x12, sell, undo, save and load. Repeat Task 1's 10 drives with the real room. Screenshots from inside and outside.

### Task 5: Mechanics

**Files:** Create `MaintenanceService.cs`. Modify `EmployeeRole.cs`, `EmployeeGenerator.cs`, `HiringService.cs`, `ShiftDutyService.cs`, `ShiftManagerPanel.cs`, `FinanceCategory.cs`, `FinancialBreakdownPanel.cs`, `ToolHands.cs`, `SaveData.cs`, `PlacementSystem.cs`, the RolePoolConfig asset

**Interfaces, produces:**
```csharp
[Serializable] public class MaintenanceState { public int pmDays = 7; public bool boardHadMechanic; }   // SaveData.maintenance

public partial class MaintenanceService : MonoBehaviour
{
    public static bool Active { get; }                       // AccidentService.Active
    public static int PmDays { get; set; }
    public static bool IsWorking(EmployeeIdentity e);
    public static string WhyNoMechanic();                    // null when one can come
    public static bool PmNow(MachineCondition m);
    public static void RepairNext(MachineCondition m);       // front of the line; not saved
    public static string Status(MachineCondition m);         // the line for the card and the window
    public static MaintenanceState Capture();
    public static void Restore(MaintenanceState saved);
}
```

- [ ] **Step 1: The job.** `EmployeeRole.Mechanic = 15`, name "Mechanic", prefix "MECH", wage 22 to 34. Shifts like Sanitation. Wage goes to "Maintenance". Add to the tier 2 roles in the asset. `EnsureMinimumRole(Mechanic, 1)` on a new board, and once in an old save (`boardHadMechanic`). Leave mechanics out of the eviction in `EnsureMinimumRole`.
- [ ] **Step 2: Picking work**, twice a second, one job per mechanic, one mechanic per bay, nearest first: the one the player put first, broken machines in the way (`MheTravel.IsHoldingUp`), other broken machines, then PMs that are due and allowed by `MayTakeForPm`. A PM machine counts as taken from the moment it is picked. "Work waiting" = an open or available `WorkQueueSystem` task that kind of machine does.
- [ ] **Step 3: One repair.** `CrewStage.Join` to stand beside the machine, 10 game minutes at it. Leave the stage, `slot.AssignOperator(mechanic)`, `Limping`, `MheTravel.Leg` to the bay's `Approach`, `Turn`, `Straight` in. Step off, join again at `MechanicSpot`, `InBay` for `BayMinutes`, then `Fixed()`. Drive it out to 3 m past the door and step off. Parts are charged once when work in the bay starts (`Paid`). A PM is the same without the 10 minutes and at normal speed. No free bay = it waits where it stands. Two failed drives = `FixedOnSite`.
- [ ] **Step 4: Interrupted** (shift over, hurt, fired, on a break, machine sold, shop sold): step off, release bay and stage, clear `Mechanic`. A machine that was being driven or stood in a bay goes back to `Broken`, or to `Working` if it was only a PM. The next mechanic starts with it at once.
- [ ] **Step 5:** `ToolHands.Wrench(Transform tool)`, a wrench and a tool cart as props, clank sounds from `shop_art.py`, a dozen lines in the crew's tone.
- [ ] **Step 6:** Save and load through `PlacementSystem` after the rooms are back. `AfterLoad` sets the machines' states. Clear statics on a new scene.
- [ ] **Step 7: Check in Play:** a jack, a reach truck and a dock stocker repaired from start to finish; a PM by date; the last reach truck with putaways waiting is left alone; each interruption in Step 4 forced once; save and load in each state with money compared before and after.

### Task 6: The outside mechanic

**Files:** Create `MaintenanceService.Outside.cs`. Modify `RoomPieceBuilder.Shop.cs` (van)

**Interfaces, produces:** `public static string WhyNoOutside(MachineCondition m)`, `public static bool CallOutside(MachineCondition m)`

- [ ] **Step 1:** `CallOutside`: only for `Broken` and when affordable. Charge `OutsidePrice` once, `OutsideDue` = now + 180 to 360, `OutsideOrdered`. From then on our own mechanics leave that machine alone.
- [ ] **Step 2:** The visit copies `CleanupService.Plumber` / `OnScene`: van through `EmployeeCarService.TryDispatchAmbulance`, on foot to every machine that is due, work, back, off. No road for 90 minutes, no way on foot, or a visit longer than 180 minutes = repaired without the scene, with a log line.
- [ ] **Step 3: Check in Play:** one visit to a machine in an aisle, two machines in one visit, machine sold before he comes (money back), save and load with an order open (not charged again).

### Task 7: Window, alerts, notes

**Files:** Create `MaintenanceUI.cs`. Modify `HudCatalog.cs`, `HudActionsRuntime.cs`, `HudCatalogTests.cs`, `Shifts_Morale_Traits_Design.md`, `CLAUDE.md`

- [ ] **Step 1:** Staff > Maintenance, also by clicking the workbench. `VendingUI` is the pattern. Top: PM setting (Off / 3 / 7 / 14 days), mechanics on shift, bays in use. One row per machine: name, condition bar, next PM or "overdue", `Status`, and the buttons that make sense now: PM now, Repair (moves that machine to the front of the line), Outside mechanic ($). The machine card gets the Outside mechanic button too. A button that cannot work says why.
- [ ] **Step 2:** `HudAlerts.Keep`: machine broken (danger, opens the window), damage 85 or more (warning), PM overdue by a day (warning). None in HAL blocks.
- [ ] **Step 3: Check in Play** at 16:9 and 4:3 with a simulated mouse: every button, alert click, workbench click.
- [ ] **Step 4:** Run all EditMode tests. Expected: all pass.
- [ ] **Step 5:** One HAL block start: no wear, no window entries, no alerts. Then a normal game at 3x for two game days without touching it: no stuck machine, no lost pallet, frame time compared with and without `MaintenanceService`.
- [ ] **Step 6:** Write what was seen and what was NOT seen into `CLAUDE.md`, the numbers into `Shifts_Morale_Traits_Design.md`. Hand it to Mr Savage to play before round 2.
