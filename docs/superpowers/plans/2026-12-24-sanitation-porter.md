# Sanitation part 1 (porter, Sanitation Jack, litter) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Crews drop litter, a porter on a Sanitation Jack collects it, and it leaves through trash cans and yard dumpsters.

**Architecture:** `LitterRules` holds every number and decision without touching the scene. `LitterService` owns the pieces on the floor, `TrashBin` is the content of any can, dumpster or jack bin, and `PorterService` drives the porter. All machine driving goes through `MheTravel`; mopping stays in `CleanupService`.

**Tech Stack:** Unity 6 URP, C#, NUnit EditMode tests (`Assets/_Project/Tests/EditMode`). Python is not on PATH on this PC: textures (sticker, stencil numbers, lettering) are painted in the C# builder.

**Spec:** `docs/superpowers/specs/2026-12-24-sanitation-porter-design.md`

Paths below are under `Assets/_Project/Scripts/` unless they start with `Assets/`, `Art/` or `docs/`. "Sanitation/" means `Gameplay/Sanitation/`.

## Global Constraints

- **Do not start until the skylights work is finished and committed.** It is uncommitted in this folder and shares `SaveData.cs`, `PlacementSystem.cs`, `PlacementStateMachine.cs`, `BuildCatalog.cs`, the item registry and `Main.unity`.
- Commit nothing unless Mr Savage asks. Each task ends with a checkpoint instead of a commit.
- Never edit scripts while Unity is in Play. After each edit: the newest `Library/ScriptAssemblies/GameCore.Simulation.dll` must be newer than the `.cs`, and `Logs/Editor.log` must have 0 `error CS`.
- Item ids: 1005 Sanitation Jack, 1006 Plastic Dumpster, 1007 Wood Dumpster, 1008 Garbage Dumpster. Check they are still free first. Trash cans are the existing 36 and 67.
- Prices: jack $1,900 and $8 an hour; dumpster $400 and $2 an hour. Capacity: jack 20, dumpster 40, can 10.
- Pickup at 05:00 when at least half full: garbage costs $60, plastic earns $2 a piece, wood $3. Costs = `FinanceCategory.Sanitation`, earnings = `FinanceCategory.Recycling`.
- At most 150 pieces on the floor. Alert at 40. Trip chance 0.5%. At most 4 feeling points lost a day a person.
- Off in HAL blocks: everything asks `EmployeeFeelings.Active`.
- No new machine movement code; no `FindObjectsByType` in anything that runs often (use `SceneRegistry<T>`).
- Statics reset in a `SubsystemRegistration` hook (Domain Reload is off).
- Old saves must load without any of this data.

## Review Focus

1. The jack is sold, or its battery goes flat, with the porter on foot beside it: the porter goes back to work, nothing is stuck. (Task 5, `Next_NoJack_IsNone`; Task 8 Play check)
2. A shift ends, a break starts or the porter is hurt halfway to the dumpster: the load is still in the jack's bin, not lost or doubled. (Task 1, `Move_NeverLosesOrDoubles`; Task 6)
3. A dumpster fills up while the porter walks to it: what does not fit stays in the bin. (Task 1, `Move_StopsAtCapacity`)
4. A warehouse with regular jacks only, or Sanitation Jacks only: selectors behave exactly as before. (Task 3)
5. An old save with cleaners and no traits: loads, and each person gets the same traits every time. (Task 2, `Roll_SameGuid_SameTraits`)

---

### Task 1: Rules

**Files:**
- Create: `Sanitation/LitterRules.cs`
- Test: `Assets/_Project/Tests/EditMode/LitterRulesTests.cs`

**Interfaces, produces:**
- `enum TrashKind { Plastic, Wood, Garbage }` (saved as a number, add at the end)
- `[Serializable] class TrashLoad { int plastic, wood, garbage; int Total; int Of(TrashKind); void Add(TrashKind, int); TrashKind Most(); }`; `Most()` breaks ties in the order Garbage, Plastic, Wood
- `static class LitterRules`:
  - `float DropsPerHour(float morale)` = Lerp(1.8, 0.5, morale / 100)
  - `float Habit(string strength, string weakness)`: x0.3 for "Tidy" or "Organized", x2.5 for "Disorganized" or "Cuts Corners", both multiply
  - `float FloorChance(float morale, float habit)` = Clamp01(Lerp(0.9, 0.15, morale / 100) * habit), used only when no can is within `CanRange` = 20 m
  - `int Move(TrashLoad from, TrashLoad to, TrashKind kind, int capacity, int most)` returns how many moved
  - `(int cost, int income) Pickup(TrashKind dumpster, TrashLoad load)`: zero under 20 pieces. A garbage dumpster always costs $60, whatever is in it
  - `float HourHit(int piecesNear, float lostToday)`: 3 or more pieces within 8 m = 1 point (half Safe, half Appreciated), never past 4 a day
  - constants for the rest of the Global Constraints numbers

- [ ] **Step 1: Write the failing tests**

```csharp
[Test] public void Move_StopsAtCapacity() {
    var jack = new TrashLoad { plastic = 20 }; var box = new TrashLoad { plastic = 35 };
    Assert.AreEqual(5, LitterRules.Move(jack, box, TrashKind.Plastic, 40, 10));
    Assert.AreEqual(15, jack.plastic); Assert.AreEqual(40, box.plastic);
}
[Test] public void Move_NeverLosesOrDoubles() {
    var a = new TrashLoad { wood = 7, garbage = 3 }; var b = new TrashLoad();
    LitterRules.Move(a, b, TrashKind.Wood, 40, 10);
    Assert.AreEqual(10, a.Total + b.Total); Assert.AreEqual(3, a.garbage);
}
[Test] public void Habit_TidyAndSloppy() {
    Assert.AreEqual(0.3f, LitterRules.Habit("Tidy", "Stubborn"), 0.001f);
    Assert.AreEqual(2.5f, LitterRules.Habit("Reliable", "Cuts Corners"), 0.001f);
    Assert.AreEqual(1f, LitterRules.Habit(null, null), 0.001f);
}
[Test] public void Pickup_OnlyHalfFullOrMore() {
    Assert.AreEqual((0, 0), LitterRules.Pickup(TrashKind.Plastic, new TrashLoad { plastic = 19 }));
    Assert.AreEqual((0, 40), LitterRules.Pickup(TrashKind.Plastic, new TrashLoad { plastic = 20 }));
    Assert.AreEqual((0, 120), LitterRules.Pickup(TrashKind.Wood, new TrashLoad { wood = 40 }));
    Assert.AreEqual((60, 0), LitterRules.Pickup(TrashKind.Garbage, new TrashLoad { garbage = 25, plastic = 5 }));
}
[Test] public void HourHit_CappedAtFourADay() {
    Assert.AreEqual(0f, LitterRules.HourHit(2, 0f)); Assert.AreEqual(1f, LitterRules.HourHit(3, 0f));
    Assert.AreEqual(0.5f, LitterRules.HourHit(9, 3.5f), 0.001f); Assert.AreEqual(0f, LitterRules.HourHit(9, 4f));
}
[Test] public void Floor_PerShift_MatchesTheDesign() {
    // 12 people x 8 hours, a can in reach half of the time
    float Day(float morale, float habit) => 96f * 0.5f * LitterRules.DropsPerHour(morale) * LitterRules.FloorChance(morale, habit);
    Assert.That(Day(85, 1f), Is.InRange(5f, 12f));
    Assert.That(Day(50, 1f), Is.InRange(20f, 32f));
    Assert.That(Day(20, 1.35f), Is.InRange(65f, 85f));
}
```

- [ ] **Step 2:** Run EditMode `LitterRulesTests`. Expected: does not compile, `LitterRules` is missing.
- [ ] **Step 3:** Implement the interface above.
- [ ] **Step 4:** Run again. Expected: 6 passed.
- [ ] **Step 5: Checkpoint.** All EditMode tests still pass.

### Task 2: Traits stay after hiring

**Files:**
- Modify: `Actors/EmployeeSystem/EmployeeRecord.cs` (beside `traits`), `Actors/EmployeeSystem/HiringCandidateGenerator.cs:60-70`, `UI_UX/EmployeeListPanelController.cs:981` (`PersonalitySection`)
- Create: `Actors/EmployeeSystem/HireTraits.cs`
- Test: `Assets/_Project/Tests/EditMode/HireTraitsTests.cs`

**Interfaces, produces:** `EmployeeRecord.strengthWord`, `.weaknessWord` (strings, default `""`); `HireTraits.Ensure(EmployeeRecord r, IReadOnlyList<string> strengths, IReadOnlyList<string> weaknesses)`, which fills only empty ones, by a hash of `employeeGuid`; `HireTraits.HabitOf(EmployeeRecord r)`, which loads the lists through `HiringTraitLoader` and calls `LitterRules.Habit`.

- [ ] **Step 1: Failing tests:** `Roll_SameGuid_SameTraits` (two records with guid "abc" get equal, non-empty words), `Ensure_KeepsWhatTheyWereHiredWith` ("Tidy" / "Loud" unchanged), `Ensure_NullGuid_DoesNotThrow`.
- [ ] **Step 2:** Run them. Expected: does not compile.
- [ ] **Step 3:** Implement. The generator writes both words onto the record. Do not touch the `traits` list or `EmployeeTraits`.
- [ ] **Step 4:** Staff Files > Personality shows both as chips, "+ word" and "− word", with the hiring board's tooltips. Supervisors keep their leadership chips and show these as well.
- [ ] **Step 5:** Run. Expected: 3 passed. **Checkpoint.**

### Task 3: The items, and a jack selectors leave alone

**Files:**
- Create: `Sanitation/TrashBin.cs`, `Sanitation/SanitationJack.cs`, `Gameplay/Editor/SanitationSetup.cs`
- Modify: `Actors/MHEOperatorSlot.cs:143`, `Actors/OrderSelectionTaskDriver.PalletJack.cs`, `Actors/EquipmentBattery.cs`, `1. FSM/Core/Managers/Persistence/OutboundPalletPersistence.cs:63,228`, `1. FSM/Core/Managers/SaveLoad/PlacementSystem.cs:672-674`, `1. FSM/Core/Diagnostics/PlaytestBot.cs:2073`, `Gameplay/ObjDataSO.cs`, `Gameplay/YardRoadService.cs:30`, `UI_UX/Hud/BuildCatalog.cs`

**Interfaces, produces:**
- `MHEOperatorSlot.IsSanitationJack` (has a `SanitationJack`) and `IsSelectorJack` (= `IsPalletJack && !IsSanitationJack`). `IsPalletJack` stays true for both, so size, drive pose and clearances are unchanged.
- `TrashBin : MonoBehaviour { TrashLoad load; int Capacity; TrashKind? Only; bool Full; int Take(TrashKind, int); }`, registered in `SceneRegistry<TrashBin>`; `Only` = the kind of a yard dumpster. `static TrashBin NearestCan(Vector3 at, float range)` skips full cans.
- `SanitationJack : MonoBehaviour { TrashBin Bin; Transform Broom, Mop, Bucket; }`

- [ ] **Step 1:** Replace `IsPalletJack` with `IsSelectorJack` everywhere a jack is *given to or expected from a selector*: `PalletJack.cs` lines 162, 281, 339, 354, 369, 1282, 1304, and the persistence, save and bot lines above. Leave it in clearance, travel, parking and drawing code. Read each other hit of `grep -rn IsPalletJack` and note the decision.
- [ ] **Step 2:** `EquipmentBattery`: `HelperRole` = `Sanitation` for a Sanitation Jack, so a porter is the right rider and takes it to charge. `IsBusy` for it = `PorterService.IsWorking(Slot)`: add `Sanitation/PorterService.cs` with that one method returning false; Task 5 fills it.
- [ ] **Step 3:** `yardGroundOnly` puts the dumpsters on the ground only, but `YardRoadService.IsVehicleSurface` then counts them as road. Add `ObjDataSO.standsInYard` (default false) and make that test `(d.yardGroundOnly && !d.standsInYard) || d.category == "Parking"`. In `PlacementValidator`, a `standsInYard` item is also refused on a square that already holds a solid object (`MachineClearance.IsSolidData`).
- [ ] **Step 4:** `SanitationSetup` (`Tools > Sanitation > Build Items`), re-runnable, written like `CoolingSetup`:
  - The bin after his picture: blue, wide flat rim, a stepped ledge along the side with an open fork pocket at its end, two feet, hazard sticker, white stencil number on side and end. Outside size 1.0 x 1.2 x 0.75 m so it sits on the forks.
  - Jack prefab = a copy of `Prefabs/MHE/PltJack_FULL.prefab` + bin + broom, `Resources/Bathrooms/Mop` and `Bucket` standing at the bin's front end.
  - Three dumpsters, 2 x 1 squares, the same bin style larger, lids and lettering PLASTIC / WOOD / GARBAGE in green, brown and grey.
  - Trash cans 36 and 67 get a `TrashBin` with capacity 10; both also get their prefab checked for a collider so hovering works.
  - Registry AND build menu for all four. Build menu group: jack = Equipment, dumpsters and cans = a new group "Sanitation" (`BuildCatalog.Groups` + `ByName`).
- [ ] **Step 5:** `BuildCatalogTests`: add `GroupFor("Flavor", "Trash Can") == "sanitation"`, the same for "Garbage Can" and the three dumpsters, and `GroupFor("Vehicles", "Sanitation Jack") == "equipment"`. Run: passes.
- [ ] **Step 6: Check in Play** (work on a copy: back up `Assets/_Saves` first). Place all four. A dumpster is refused on the foundation and on a parked spot with something on it, allowed on bare ground. With one regular and one Sanitation Jack, a released case-pick order takes the regular one. With only a Sanitation Jack, the selector picks by hand as with no jack at all. Take screenshots of the jack beside the picture. **Checkpoint.**

### Task 4: Litter on the floor

**Files:**
- Create: `Sanitation/LitterService.cs`, `Sanitation/LitterView.cs`
- Modify: `Sanitation/BathroomRules.cs` (`SanitationState`), `Sanitation/MessService.cs` (`Capture`, `Restore`, `KeepAlerts`), `Actors/EmployeeSystem/BreakService.cs` (end of a break), `Gameplay/Vending/VendingService.cs` (after a buy), `Actors/ReachTruckOperator.cs:1537` (pallet set down)

**Interfaces:**
- Consumes: `LitterRules`, `HireTraits.HabitOf`, `TrashBin.NearestCan`
- Produces: `[Serializable] class Litter { int id, kind, seed; float x, y, z; }`; `SanitationState.litter` (list) and `.bins` (list of `BinSnapshot { int item; float x, y, z; TrashLoad load; }`); `LitterService.Drop(TrashKind, Vector3 at)`, `.Discard(EmployeeIdentity who, TrashKind)` (can in reach, else floor or pocket), `.Nearest(Vector3 from, TrashKind? kind)`, `.PickUp(Litter)`, `.Count`, `.CountOf(TrashKind)`

- [ ] **Step 1:** Data and save. `Capture` reads every live `TrashBin`; `Restore` gives each snapshot to the nearest bin of the same item within 1.5 m (3 m for jacks, they move). A missing list means empty.
- [ ] **Step 2:** `Drop` puts the piece on the floor beside the point, on walkable floor only, never in a staging lane cell or under a rack. At 150 pieces it does nothing.
- [ ] **Step 3:** `LitterView`: four low-poly shapes (film, can, paper, board) on one shared material, drawn with `Graphics.RenderMeshInstanced`, no GameObject per piece, no collider.
- [ ] **Step 4:** Sources. Each floor person on the clock rolls `DropsPerHour` by game minutes: garbage. End of a break and a vending buy: `Discard` garbage once. Pallet set down by a reach truck: 4% a `Drop` of wood. A `Discard` into a full can lands beside the can.
- [ ] **Step 5:** Effects once per game hour (`HourHit`, split between `Feeling.Safe` and `Feeling.Appreciated`). Walking over a piece: 0.5% `AccidentService.Force(e, Minor, "Twisted ankle", "Tripped over trash")`, once per person per piece.
- [ ] **Step 6:** Alerts through `HudAlerts.Keep`: "The floor is a mess" from 40 pieces, "A dumpster is full", "No dumpster outside", "Your porter needs a Sanitation Jack".
- [ ] **Step 7: Check in Play:** set morale to 15 for everybody, run three game hours, litter appears; place a can, drops go into it; save and load gives the same count and the same fill. Compare frame time with 0 and 150 pieces. **Checkpoint.**

### Task 5: The porter

**Files:**
- Modify: `Sanitation/PorterService.cs`, `Sanitation/CleanupService.cs` (`Staff`, `Start`), `Sanitation/ToolHands.cs` (add `Sweep`), `Actors/EmployeeSystem/BreakService.cs` (`IsFree`, `Describe`), `Actors/EmployeeSystem/EmployeeRole.cs` (`DisplayName`)
- Create: `Sanitation/PorterRules.cs`
- Test: `Assets/_Project/Tests/EditMode/PorterRulesTests.cs`

**Interfaces, produces:** `enum PorterJob { None, EmptyBin, EmptyCan, Sweep, Patrol }`; `PorterRules.Next(bool hasJack, TrashLoad bin, bool dumpsterHasRoom, TrashKind? fullCanMost, TrashLoad onFloor)` returning `(PorterJob job, TrashKind kind)`; `PorterService.IsWorking(MHEOperatorSlot)`, `.IsBusy(EmployeeIdentity)`, `.Describe(EmployeeIdentity)`, `.Release(EmployeeIdentity)`

- [ ] **Step 1: Failing tests**

```csharp
static TrashLoad L(int p = 0, int w = 0, int g = 0) => new() { plastic = p, wood = w, garbage = g };
[Test] public void Next_NoJack_IsNone() => Assert.AreEqual(PorterJob.None, PorterRules.Next(false, L(), true, null, L(9)).job);
[Test] public void Next_FullBin_IsEmptied() => Assert.AreEqual((PorterJob.EmptyBin, TrashKind.Plastic), PorterRules.Next(true, L(p: 20), true, null, L(9)));
[Test] public void Next_FullBin_NoRoomOutside_IsPatrol() => Assert.AreEqual(PorterJob.Patrol, PorterRules.Next(true, L(p: 20), false, null, L(9)).job);
[Test] public void Next_FullCan_BeforeLitter() => Assert.AreEqual((PorterJob.EmptyCan, TrashKind.Garbage), PorterRules.Next(true, L(), true, TrashKind.Garbage, L(p: 9)));
[Test] public void Next_FullCanOfAnotherKind_EmptiesBinFirst() => Assert.AreEqual((PorterJob.EmptyBin, TrashKind.Wood), PorterRules.Next(true, L(w: 3), true, TrashKind.Garbage, L()));
[Test] public void Next_EmptyBin_TakesTheMostCommonKind() => Assert.AreEqual((PorterJob.Sweep, TrashKind.Plastic), PorterRules.Next(true, L(), true, null, L(5, 2, 4)));
[Test] public void Next_PartFullBin_KeepsItsKind() => Assert.AreEqual((PorterJob.Sweep, TrashKind.Wood), PorterRules.Next(true, L(w: 3), true, null, L(9, 1, 0)));
[Test] public void Next_PartFullBin_NothingOfItsKind_IsEmptied() => Assert.AreEqual((PorterJob.EmptyBin, TrashKind.Wood), PorterRules.Next(true, L(w: 3), true, null, L(9)));
[Test] public void Next_NothingToDo_IsPatrol() => Assert.AreEqual(PorterJob.Patrol, PorterRules.Next(true, L(), true, null, L()).job);
```

- [ ] **Step 2:** Run. Expected: does not compile. Implement `Next`. Run: 9 passed.
- [ ] **Step 3:** Porter loop, one job at a time: board the nearest free Sanitation Jack, `MheTravel.Leg` to beside the target, `StepOff`, walk with `WrapActing.Walk`, 2.5 s of `ToolHands.Sweep` (film, cans, paper) or a stoop (boards), piece into the bin, `StepOn`. A can: 3 s, `LitterRules.Move`.
- [ ] **Step 4:** Between two jobs the porter counts as free, so breaks, lunch, shift end, HR and injuries work as for anybody. Do not hold them with `CrewStage` for a whole shift: it blocks breaks and takes people off machines. `Release` stops the coroutine, clears tools and puts them back on foot. Call it when the jack is gone or flat.
- [ ] **Step 5:** Out of the way. Before a leg into an aisle: skip the target for 5 game minutes if another machine is working in that aisle. In an aisle: when `MheTravel.IsHoldingUp(jack, 1)`, drive out by the aisle's far end. A failed leg skips the target for 30 game minutes. Patrol = the end points of each aisle in `AisleFlow`'s direction, 10 to 20 s apart. Never stop in a `MheLaneZone` or in front of a door.
- [ ] **Step 6:** Toilets first: `CleanupService` may take a porter who is on the jack. The jack is parked with `MheParking.TryFindIdleSpot`, then the existing job runs with the mop.
- [ ] **Step 7:** `DisplayName` = "Sanitation Porter". Card texts: "Sweeping up", "Emptying a trash can", "Taking out the trash", "Making the rounds".
- [ ] **Step 8: Check in Play:** 10 pieces of two kinds and one full can. The can goes first, then one kind, then the other. A toilet clogged by `MessService.Clog` interrupts. A break and the end of a shift happen on time. **Checkpoint.**

### Task 6: Out to the dumpster, and the morning pickup

**Files:**
- Create: `Sanitation/PorterService.Dumpster.cs` (partial)
- Modify: `Sanitation/LitterService.cs` (05:00 pickup)

**Interfaces, consumes:** `TrashBin.Only`, `LitterRules.Move`, `LitterRules.Pickup`

- [ ] **Step 1:** Choose the dumpster: the right kind with room, nearest on foot; else the garbage one with room; else none (alert from Task 4). `dumpsterHasRoom` in `PorterRules.Next` is this answer.
- [ ] **Step 2:** Park the jack: take the porter's own walking path to the dumpster and use the last point on it at floor level that the jack can also reach, moved to a clear spot with `MheParking.TryFindIdleSpotNear(..., 8f, ...)`.
- [ ] **Step 3:** Two trips of up to 10 pieces: tie up a bag at the bin (a black bag; boards for wood), carry it with `ToolHands.Carry`, walk with `AiNavigation.SeekPosition`, throw it in. `LitterRules.Move` runs only when the bag goes in, so an interrupted trip leaves everything in the bin.
- [ ] **Step 4:** No path outside: warn once in the log, alert "Your porter can't reach the dumpster", try again after 60 game minutes.
- [ ] **Step 5:** At 05:00, each dumpster: `Pickup`, `MoneyService.Deduct(60, FinanceCategory.Sanitation)` or `MoneyService.AddCapital(amount, FinanceCategory.Recycling)`; empty it; one log line for all.
- [ ] **Step 6: Check in Play:** a full bin goes out in two trips; send the porter home between them and the bin still holds 10; jump the clock past 05:00 and both money lines show it; no gate or man door in the way of the walk on slot 3. **Checkpoint.**

### Task 7: Reach drivers throw their film away

**Files:**
- Create: `Actors/ReachTruckOperator.Film.cs` (partial)
- Modify: `Actors/ReachTruckOperator.Wrap.cs` (after `PalletWrap.Cut`), `Actors/ReachTruckOperator.cs:1547` (end of `DeliverPalletToRack`: `yield return TossFilm();` after the forks are down, before `Restore()`; the wrap is cut in this same routine)

**Interfaces, consumes:** `TrashBin.NearestCan`, `LitterService.Discard`, `HireTraits.HabitOf`, `RtLeg`

- [ ] **Step 1:** A cut adds one film to `_film` (at most 3) and shows a crumpled ball on the truck. In a HAL block nothing is added.
- [ ] **Step 2:** When the job has completed: with film, a can that is not full within 20 m and nothing on the forks, `RtLeg` to 2 m beside the can, throw from the seat (`WrapArms`, 0.6 s), film into the can. One try only; a failed leg or more than 8 game minutes = drive on with the film.
- [ ] **Step 3:** No can in reach: roll `FloorChance`. It lands behind the truck or stays aboard. A fourth film pushes the oldest off onto the floor.
- [ ] **Step 4:** The completed work task is already closed before this starts, so the Work Queue never waits for it. The stuck-task watchdog must not see the toss as a stalled job.
- [ ] **Step 5: Check in Play:** a restock with a can near the aisle end and one without. Time 10 restocks with and without a can: the toss adds under 10 real seconds each at 1x. **Checkpoint.**

### Task 8: Clothes, hover texts, whole check, notes

**Files:**
- Modify: `Actors/ModularAvatar/ModularAvatarAssembler.cs:1383`, `UI_UX/WorldHoverPopupUI.cs`, `Assets/_Project/Docs/Shifts_Morale_Traits_Design.md`, `CLAUDE.md`

- [ ] **Step 1:** For `EmployeeRole.Sanitation` the torso choice is only parts whose name contains "Coveralls" (all seven already allow the role), and no hat, helmet or vest. Overrides set by the player in Pimp My Employee still win. Existing cleaners change clothes on load, and their portrait is re-shot once.
- [ ] **Step 2:** Hover box on a can, dumpster or Sanitation Jack: "Garbage 6, Plastic 2 (8 of 10)"; an empty one says "Empty".
- [ ] **Step 3:** All EditMode tests pass, 0 compile errors.
- [ ] **Step 4: One whole day in Play** at 3x on a copy of slot 3, with one porter, one jack, four cans and three dumpsters. Watch the design's "Done means" list and the five Review Focus lines, including selling the jack while the porter sweeps. Compare finished tasks and `[MheTravel]` stall lines with the same day without a porter: no more stalls, no fewer tasks beyond normal scatter (two runs each).
- [ ] **Step 5:** Simulate litter for a good, average and bad crew and how many porters each needs, rules only. Put numbers and results in the design doc of the morale system.
- [ ] **Step 6:** `CLAUDE.md` section: what was built, files, numbers, seen, NOT seen.
- [ ] **Step 7:** Put back anything the test wrote: `Assets/_Saves`, `ProjectSettings/TimeManager.asset`.
