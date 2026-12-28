# Handoff: Uncle Tug's warehouse, steps 2 and 3 (2026-12-27, 7 pm)

Mr Savage approved: fix the `WallHeights` test (and never bring it up again), the rusty look, Furgy the corgi. Design: `docs/superpowers/specs/2026-12-27-tug-warehouse-design.md`. His two pictures: `docs/Campaign/tug_warehouse_roof.jpg`, `tug_warehouse_open.jpg`.

> **DONE 2026-12-27 (night):** steps 2 and 3 are in the project (branch `feat/tug-warehouse-look`). The project files are newer than the copies in `docs/Campaign/tug_step2_staged/`: do not install those again. Current state: CLAUDE.md. The rest of this file is history.

## State
- **Step 1 (the building itself): done**, seen in Play, not committed. Section in CLAUDE.md.
- **Steps 2 and 3: written, NOT in the project yet, never run in Unity.** All of it is in `docs/Campaign/tug_step2_staged/`. The game code compiled outside Unity (0 errors); the new tests, the test fix and the shader have not been compiled or run at all.

## What is staged
- `stage/Assets/_Project/Scripts/Gameplay/Campaign/`: `TugLook` (old pieces carry "tug" in `PlacedObject.customData`, so it is saved; bought pieces stay clean; the dock door is known by its place), `TugRoof` (pitched roof over the flat one, comes off when the outside walls change or something stands on the roof), `TugYard` (junk, spawns Furgy), `TugDog`, `TugDogRules`.
- `stage/Assets/_Project/Resources/Campaign/Look/`: shader `TugOld`, pictures, `Furgy.fbx`, `TugJunk.fbx`, barks. `stage/Assets/_Project/Tests/EditMode/TugLookTests.cs`.
- `stage/Art/Tools/`: the generators `tug_look.py`, `furgy.py`, `tug_junk.py`, `furgy_bark.py`.
- `apply.js`: the edits to eight existing files (PlacementSystem, WallConnectivityManager, RoofService, RoofDecor, WallSeeThrough, TugWarehouse, TugWarehousePlan, and `RoomLevelTests` = the WallHeights fix: the test was out of date, the game is right).

## Exact next steps
1. At the time of writing Unity belongs to session local_52975370 (HAL block 49, no edits under Assets until it says done; report = `Assets/_Project/Docs/Playtest/Block_49.md`). Then GAME THEORY has its reputation change (one compile + tests). Then this.
2. Play stopped. From the project folder, Git Bash: `cp -r docs/Campaign/tug_step2_staged/stage/* .`, then `G="$PWD/Assets/_Project" node docs/Campaign/tug_step2_staged/apply.js` (dry run, must say 8 files), then the same with ` go` at the end.
3. In Unity, import settings: `TugAsphalt` and `TugFloor` sRGB OFF (the shader takes 0.5 as "unchanged"); `Furgy.png` and `TugJunk.png` point filter, no compression, no mipmaps; walls and front max size 4096.
4. Make four materials in `Resources/Campaign/Look/` (the code loads them by name, they do not exist yet): `TugRoofMetal` (URP Lit, TugRoof.png, two-sided, smoothness 0.15), `TugRoofTrim` (URP Lit, plain dark blue-grey, two-sided), `Furgy`, `TugJunk` (URP Lit with their pictures).
5. Compile, all EditMode tests.
6. Back up `Assets/_Saves` (or the save folder in use), `Metrics`, the Playtest folder and `ProjectSettings/TimeManager.asset`. New company in Play, Tools > Campaign > Build Tug's Warehouse, then Store As Tug's Starting Save. The stored `TugWarehouse.json` in the project is still the one WITHOUT the look.
7. Look at it: outside, inside, walls half and lowered, three roof modes, zoomed in, night, save + load. Furgy: size, which way the nose points, legs, sleeping place (`TugWarehousePlan.DogBed` is a guess beside the shack), barking at a truck, stepping aside, greeting in V. At least one delivery and one pickup on the new asphalt with junk and weeds there. Frame time.
8. Restore his files, update CLAUDE.md and the design, send him pictures.

## Not tested
Everything in steps 2 and 3 in Unity. From step 1: trucks on the asphalt, a natural day with shifts and breaks. The game does not start in this building yet (campaign start, tutorial, phone and the second door are later work).

## Uncommitted files of this session
`Scripts/Gameplay/Campaign/` (TugWarehouse, TugWarehousePlan), `Resources/Campaign/`, `Tests/EditMode/TugWarehousePlanTests.cs` (each with .meta), `Scripts/Gameplay/WallVisibilityManager.cs`, the two `2026-12-27-tug-warehouse-*` files in `docs/superpowers/specs/`, the Tug section in CLAUDE.md (that file also holds other sessions' sections), this file and `docs/Campaign/tug_step2_staged/`. Everything else uncommitted belongs to other sessions or is test-block output. Commit only when Mr Savage says so.
