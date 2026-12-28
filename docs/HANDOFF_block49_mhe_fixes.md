# Handoff: HAL block 49 and the machine / crew fixes (2026-12-27)

**DONE 2026-12-27 19:50.** Block 49 = 83.2, fixes confirmed and committed (3ce1eab92); result in CLAUDE.md, section 2026-12-05 NIGHT. The rest of this file is how it stood during the block.

## State
- Block 49 started 18:42:58, 3x, 3 days, from save window Slot 2 (`slot_1_data.json`), planner off. Expected end about 20:00; Play stops by itself.
- NO script edits and nobody in Unity until it is over. Waiting for it: "GAME THEORY" (reputation change) and "Game design progress" (Uncle Tug's warehouse). Tell both when it is done.
- What the block tests: the four fixes below. Details: CLAUDE.md, section "PASS-OFF 2026-12-05 NIGHT", bullets dated 2026-12-27.

## Done, tested in Play, NOT committed (Mr Savage has not been asked yes / no yet)
1. False "two legs at once" warnings: `MheTravel.cs`, `EquipmentBattery.cs`, `ReachTruckOperator.cs`, `ReachTruckOperator.Travel.cs`, `OrderSelectionTaskDriver.PalletJack.cs`, `DockEquipmentCommandeerRegistry.cs`, `MaintenanceService.cs`.
2. Crew frozen after a slow load: `ShiftDutyService.cs`, new `LoadHold.cs`, `LoadHoldTests.cs`.
3. HAL's rescue for drivers: `PlaytestBot.cs` (`EnsureOperatorsBoarded`).
4. Machines never through people's doors: `NavMeshManager.cs`, `PeopleDoor` in `LoadHold.cs`.
Also CLAUDE.md. EditMode 922/923 (the old `WallHeights`).
Not mine, also uncommitted: `SkillTreeUI.cs`, `SkillBook.cs`, `SkillBookTests.cs` (SUBMIT / BANK 'EM), `WallVisibilityManager.cs`, `Gameplay/Campaign/`, `TugWarehousePlanTests.cs`.

## When the block is over: compare
Report: `Assets/_Project/Docs/Playtest/Block_49.md` + `BugLog_Block_49.md`. Log: `Logs/Editor.log` from line 146181.
| | Block 46 | Block 48 | Block 49 should be |
|---|---|---|---|
| Score | 89.6 | 76.7 | - |
| "two legs at once" | 20 | 0 | 0 |
| Reach truck jobs ("STARTING task") | 248 | 241 | about the same (0 = crew not working, invalid) |
| Stalled drives | 5 | 23, of which 13 at the people's door (9.9, 40.4) | 0 at the door |
Block 48 also: reliability 54.5, 9 shipped, 3 fined, 88 pallets, +$121,968. One block proves little: the same start has swung 7 points and more. Block 47 (56.7) is INVALID (crew never worked).
Changed since block 48 besides the fixes: racks stay visible with lowered walls, possibly the other sessions' door and hangout work. Nothing on reputation yet.

## Clean up afterwards
- Settings in memory (`PlaytestBotSettings`): startFromSlot 1, buildOnly true, pauseAtBlockEnd true. `PlaytestBot.AutoObserveSuppressed` false, `DailyObjectivesHud.SuppressRecap` false.
- Backup from before the block: `C:\Users\MURILLO\AppData\Local\Temp\claude\s\715112102977\scratchpad\pre_block49` (`_Saves`, `Playtest`, Metrics, TimeManager.asset). Put back autosaves, `BugLog_Block_1006.md`, `player_metrics.json`, TimeManager; remove a new `avatar_unlocks.json`. Keep Block_49 files, scoreboard, `bot_metrics.json`, `bot_block_49.json`.

## Open
- Why the door let forklifts through in block 48: not found (the new rule stops it anyway). A machine through the maintenance shop door since the rule: not seen.
- Ask him: commit the fixes? Mark block 47 as invalid in the score list?
