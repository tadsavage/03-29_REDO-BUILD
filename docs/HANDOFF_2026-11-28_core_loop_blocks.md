# Handoff: core-loop HAL blocks, 2026-11-28 (evening)

Written when Tad moved to another PC. Branch `polyperfect-men`. Read this first, then the PASS-OFF sections at the top of `CLAUDE.md`.

## 1. What Tad wants (his words, paraphrased)

- A **nice clean core game loop** (roadmap step 1). Nothing to do with the tutorial: "I just want to know where we're at with the core game loop."
- After **every block**, the **single biggest issue in plain English**: what happened on the floor, what it cost, and whether it is
  (a) a real game bug, (b) a bot decision, (c) detector noise, or (d) leftover junk from the saved starting state. He wants to be more involved and
  to watch the run, because he suspects many reported "bugs" are bot/detector issues.
- **Bot issues are not his concern**: HAL forgetting to release an order, or being late loading a trailer, are bot problems. Keep HAL though: it
  could become an in-game competitor/rival later (noted in `FUTURE_IDEAS.md`, section 6).
- **Jack stalls are real bugs** (his words): a pallet jack stops in the middle of an aisle and does not move on, or struggles to reach a staging
  lane to stage a pallet.
- **Reach trucks must never drive with their forks raised** (safety violation, and it looks like a bug).
- Memory notes saved on the old PC: `feedback-plain-english-top-issue-per-block`, `feedback-reach-truck-forks-down-when-driving`
  (these live in `~/.claude/projects/.../memory/`, not in git; the rules are repeated here).

## 2. "The gate" (what I kept calling it) - REWRITTEN 2026-11-28 at Tad's request

The step 1 pass/fail test was **my own wording from 2026-10-25** (>= 80% on time + no door deadlock + no `REPEATING` bug + profit). Tad agreed the on-time part
mostly measured the **bot**, so it was rewritten around the warehouse floor. **A block now passes when:** orders shipped, **zero door deadlocks**, **zero stuck
machines** (`REPEATING`, `VEHICLE-STATIONARY`, a machine that left the building), **zero lost pallets** (no record / no task / floating / overlap / ghost / "closed with
a pallet that never made the trailer"), and **positive profit**. **Three blocks in a row with no code change between them** closes step 1. On-time % is still in the score and
shown in the HAL summary table, but it no longer gates. Start-state leftovers from the loaded save never count. Code: `PlaytestBot.FloorBlocker` + `BlockPassed`
(`PassStreak` uses it) and the `exit` rows in `GetGoalRows` (Door deadlocks, Stuck machines, Lost pallets, Net Profit), which drive the PASSING/FAILING banner.
**Follow-up the same evening (Tad asked):** (1) the selector **"made no progress on order ... for 10 game minutes - handing the task back / staging the N cases picked"** warning
now counts as a bug (`WatchWarnings` + `FloorBlocker` -> "Stuck machines" + a reliability group "Selector jacks stuck"), so the handoff loops that held trucks at the dock in block 5 are
caught directly. (2) **Save-load leftovers are real bugs**, so they **fail the gate** even though they stay out of the score (the score stays comparable run to run): they are stored on
the block result (`PlaytestBlockResult.startStateKeys`), counted in the three gate rows with "(N from the loaded save)", and listed in the report under "Present when the block started".
Effect: a save that loads with overlapping pallets / ghost records / a phantom "occupied" slot / a machine outside the building cannot pass the gate until those load-time bugs are fixed.
Tad chose to keep the gate on the floor and not on lateness; if he wants a lateness limit back, add one row.

## 3. Results so far (3-day HAL blocks from slot 7 at 3x, planner off)

| Block | Score | Notes |
|---|---|---|
| HAL 1 | 48.8 | four trailers held for a "hot restock" 9-11 h (fixed in commit `1b8e5fb78`) |
| HAL 2 | 69.3 | only that fix changed |
| HAL 3 | 62.2 | no code change vs block 2: same start + same code swung 69.3 -> 62.2, so never judge a change from one block |
| HAL 4 | **76.2** (best) | after the stranded-Loading repair + detector fix + start-state window; door 1 no longer stuck |
| HAL 5 | 60.4 | reliability 35: jack/selector "no progress" loops, 137 travel stalls, 9 fined orders |
| HAL 6 | stopped by Tad mid-run | first block on the NEW layout (56 pick slots). `BugLog_Block_06.md` is partial |
| Player 1001 | 63.7 | first block on the new scoring (Tad's own play) |

Money is fine in every block (+$60k to +$109k, throughput 46-84 pallets vs target 36). **Reliability (bugs, 50% of the score) is what decides the
score.** Reports: `Assets/_Project/Docs/Playtest/Block_NN.md` + `BugLog_Block_NN.md` (untracked bot output on the old PC; the numbers are in the table above).

## 4. Code changed today (all compiled with 0 errors; see commits)

| Commit | Change |
|---|---|
| `5cf7160d6` | **PlaytestBot**: `CheckDoorDeadlocks` now matches an order to ITS OWN truck (appointment id via `TrailerLoadController.AppointmentOfOrder` / `FindTruckForAppointment`), not any truck at that door number (removed false OG3045/OG3054 reports). **Start-state window**: for the first 15 game minutes of a block (or before the clock exists) incidents are written to the bug log as `START-STATE ...` and listed in the report under "Present when the block started (NOT scored)" (`BeginStartStateWindow` / `InStartStateWindow` / `NoteStartState`; also re-armed when a block resumes from a save). `FUTURE_IDEAS.md`: HAL as a rival. |
| `ab822e741` | **OrderService.RepairStrandedLoading** (runs at the top of `AutoCloseLoadedOrders`, so also on the 3-minute tick): a straggling selector trip that ends after the loader finished sets a Loaded order back to Loading (`TripEndStatus`), and nothing sets it Loaded again, so the trailer sat at door 1 for ever (HAL block 4 first run, OG6056). Now: Loading + fully picked + no live task + no pallet in hand or in a lane + at least one pallet aboard -> `MarkOrderLoaded`. Log: "was left on Loading with everything picked and aboard ... marking it Loaded." (has NOT fired in any block since; the bug it fixes did not recur). |
| `e9f36e348` | **ReachTruckOperator**: `ForkTravelHeight` 0.5 -> 0.2 m; `Restore()` starts `LowerForksWhenIdle` so forks go to rest (local Y 0) after any job ends or aborts (they used to stay half up). `ReleaseCarriedPalletToOrigin`: with no remembered origin (a pallet resumed after a save/load) the pallet is seated in the first free lane slot via `MHEOperatorPersistenceService.SetDownCarriedInLane` (now `public`), instead of being left on open floor at cell (0,0) with no job (a 52-case Salt pallet was orphaned for two days). **Order selector**: a planned trip (exactly one pallet) fetches ONE empty from the chep stack and skips the walk to the fork tip; the spare is only fetched when the order's loose cases need a second pallet (`NeedsSecondPallet` in `OrderSelectionTaskDriver.ChepStack.cs`, same estimate as the Scheduler). The one-pallet part was seen working (26 trips in block 5, log line "this trip builds one pallet - taking one empty from the chep stack"); the fork and orphan fixes were NOT triggered/seen yet. |

Earlier today (already in CLAUDE.md PASS-OFF): score reset, HAL challenge from slot 7, clickable spare jack pallet (`SpareChepClick`), two-bot cleanup,
"plan dropped" fix, hot-restock slot-end fix, Reliability hover breakdown (`ba83ae142`).

## 5. Findings, ranked (plain English)

1. **Jacks and selectors stall; orders sit at the dock (REAL BUG, biggest).** Block 5: a selector's jack makes no progress for 10 game minutes, the selector
   steps off leaving cases on the jack, another selector takes it over, stalls again... OG5057 (95 loose cases) looped 12 times and held a truck at the dock
   4+ hours (29 "no progress" handbacks and 10 "taking over a jack" in the block). 137 `[MheTravel] ... stalled` lines: ~70 jacks, ~60 reach trucks; 95 of 137
   stopped MORE than 5 m short of the goal (median ~14 m); top destinations: jack staging-lane pivot (28), jack pick bay (25), battery trip (19), reach truck
   pallet-pick to lane (18), replenish reserve anchors (28). Nearly every stall has other parked/standing jacks (`PltJack_FULL(off)`) and idle employees within a
   few metres, so it looks like a **traffic jam of standing machines and people**, not a missing path. NEXT: catch the first stall live with a probe (the
   stall warning already prints a "near:" dump) and find what the leg is actually waiting on; fix that one thing; run a block.
2. **Not enough pick slots (REAL, fixed by layout).** The bot logged "6 item(s) need a pick face but no free pick slot fits" all block. Slot 7 had 176 slots = 44 pick
   (22 per aisle: only the ground level is pick) for 50 items in demand; the top-demand item without a face was SKU 801236 (Salt, 68 cases pending). Tad
   built a new aisle in slot 7: now **224 slots, 56 pick** (he made one pick level; I had suggested two pick levels = more). 99 SKUs exist in the catalog, so more
   pick slots will matter again as demand grows. Tall pallets (1.28 m, 1.43 m) need a tall pick opening (`PlaytestBot.PickFaceFits`).
3. **Hot-restock holds / "loaded but truck had not left" (mostly BOT/stock-related).** Loaded orders held for "hot restock of X (shorted cases are coming)" until the slot
   ends (rule: wait while stock is inbound). Cost reputation/fines but is a policy decision, not a stuck machine.
4. **Orders never released (BOT).** OG6086 / OG5077 were never released to the floor by HAL.
5. **Save-load leftovers (not scored now).** Overlapping pallets at cell (19,86) ("restored from save ... moved (20,86)->(19,86)"), phantom slot 01-04-01 "occupied" x25,
   a ghost record, `MHEBoundary` "drove out of the building" at load. Real save/load bugs; not fixed, only separated out of the score. The slot 7 FILE is consistent
   (every pallet record has an object); the artifacts are created while loading.
6. **Unproven**: fork lowering, orphan-pallet seating, stranded-Loading repair (did not fire again), "plan dropped".

## 6. Save slot / state (IMPORTANT for the new PC)

- **Saves are NOT in git.** They live in `%USERPROFILE%\AppData\LocalLow\SavageDev\Warehouse\Saves\`. The file for the save window's **Slot 7** is `slot_6_data.json`
  (index 6) plus `slot_6_thumb.png` and the `metadata.json` entry ("HAL challenge: start of block 1003"). **Copy these to the new PC** or HAL has nothing to start from.
- Slot 7 now = Tad's warehouse + his new aisle, **day 4 00:00, $122,950, 1121 placed objects, 224 slots (56 pick)**, saved 2026-11-28 19:55.
- **A fresh player block overwrites slot 7 at its start** (`PlaytestBot.SaveChallengeStart`). Do not start a player block before HAL has run on it. Consider copying
  `slot_6_data.json` to a backup first.
- HAL numbering: blocks 1-5 done, block 6 was stopped, so the next HAL block reuses the number 6. Player blocks start at 1002 (1001 is done).

## 7. How to run a HAL block (this PC's setup; needs the UnityMCP bridge)

1. Close Unity, `git pull` on `polyperfect-men`, open Unity, wait for the compile. `error CS` count must be 0 and
   `Library/ScriptAssemblies/GameCore.Simulation.dll` must be newer than the edited `.cs` files. On the old PC the running Editor wrote
   `%LOCALAPPDATA%\Unity\Editor\Editor.log` (the project's `Logs/Editor.log` was stale).
2. UnityMCP: `set_active_instance` if needed, then `refresh_unity` (mode force, scope all, compile request) so no second compile kills the run.
3. `execute_code` (action "execute"): load `PlaytestBotSettings` from Resources, set `startFromSlot = 7; buildOnly = false; gameSpeed = 3; pauseAtBlockEnd = true; plannerEnabled = false;`
   then `GameCore.Diagnostics.HalBuilder.SetLaunchPrefs();` then `manage_editor play`. The log shows "Block N started on day 4 at 3x".
4. A 3-day block at 3x is ~70-75 real minutes (game ends at day 7 00:00, the bot scores, writes `Block_NN.md`, pauses). **Never edit scripts while Play runs** (recompile kills the block).
5. Watch the log by line count (note `wc -l` before Play). Useful lines: `BLOCK N DONE`, `marking it Loaded`, `this trip builds one pallet`, `[MheTravel] ... stalled`, `made no progress on order`.
6. Read-only live checks via `execute_code` work while paused at the end of a block (orders, trucks, pallets, `SlotRegistry`). Fully qualified names are needed
   (`GameCore.Inventory.OrderService`, `GameCore.Services.ServiceLocator`, `GameCore.Economy.SimulationTimeService`).

## 8. Next steps, in order

1. Copy slot 7 (+ thumb + metadata entry) to the new PC and confirm it loads (F6).
2. (Done) The gate was rewritten around the floor (section 2). Check that the HAL summary window shows the new rows (Door deadlocks, Stuck machines, Lost pallets, Net Profit) and the PASSING/FAILING banner reads sensibly.
3. Re-run HAL block 6 from slot 7 (new layout) with NO code change; confirm "6 items need a pick face" is gone and look at fill rate.
4. Dig into the jack/selector stalls (section 5.1): probe the first stall live, find the blocker, fix that one thing, run a block.
5. After each block give Tad the single biggest issue in plain English (section 1).
6. Later: save-load leftovers (overlap at (19,86), phantom slot, ghost record, MHEBoundary at load); more pick slots as demand grows; staged pallets still not fully persisted.
7. Do NOT start the tutorial (step 2) or anything from `FUTURE_IDEAS.md` until step 1 is closed.

## 9. Gotchas learned this session

- Change ONE thing per block; the same code scored 69.3 then 62.2 from the same start, so single blocks are noisy.
- A running `Monitor` with a broad filter (e.g. "forks") floods notifications; keep filters narrow. Monitors expire after 30 minutes: re-arm.
- Python on this box cannot read `/tmp/...` paths that bash made; pipe the file through stdin (`cat f | python3 -c ...`).
- `execute_code` cannot reference `DockEquipmentCommandeerRegistry` (internal); `SlotAssignmentService` / `LocationStatusRegistry` / `ItemAvailability` live in `GameCore.Inventory`.
- Slot numbers: the save window shows index + 1 (Slot 7 = `slot_6_data.json`).
- The `HalAutoStart` PlayerPref is consumed when a block starts, so a normal Play afterwards does not auto-start HAL (a player block still starts in watch-only mode).
- Bot report noise (`Block_*.md`, `BugLog_*`, scoreboards, `Metrics/*.json`, portraits) is not committed with code.

## 10. Load-time bug fixed (added last)

The one start-of-block leftover in the new Slot 7 was **two real pallets saved in the same rack spot** (564219 x44 and 189432 x36 at exactly (-40.46, 3.11, 48.31); the file itself held the duplicate, left by an earlier double-booking). New `GameCore.Persistence.PalletOverlapRepair.Run()` (called at the end of the employee-respawn coroutine in `PlacementSystem`) separates any two real-SKU pallets within 0.45 m horizontally and 0.3 m vertically: the pallet the rack slot names stays, the other goes into the first free lane slot via `MHEOperatorPersistenceService.SetDownCarriedInLane`. Empty chep pallets are skipped. Seen working on Slot 7: "[PalletOverlapRepair] Two pallets were saved in the same spot ... moved pallet 057a1ca7... (44 of 564219) into lane 1A", and HAL block 6 started with no START-STATE overlap. Still unexplained: what double-booked the slot originally (a pick that aborts and returns its pallet to the origin slot after another pallet took it is the prime suspect; `ReleaseCarriedPalletToOrigin`). The phantom slot 01-04-01, ghost lane record and MHEBoundary-at-load items were from Tad's old quicksave and do not appear in the new Slot 7.

## 11. 2026-11-29: the jack / reach-truck stalls were holes in the baked floor map (blocks 6-8)

HAL blocks from Slot 7: block 6 = 39.6 (no code change; 24+ selector "no progress" handoffs, 2 door deadlocks), block 7 = 67.3, block 8 = 74.5.
- **Root cause (real bug, found live with probes):** `NavMeshManager` collected EVERY render mesh into the bake, so any pallet jack, reach truck, dock stocker,
  employee, pallet or truck standing on the floor at bake time became a solid block, a permanent hole until the next bake (the HAL runs bake ~4 times, all at
  startup). One 2.5 x 2.5 m hole at (-37.5, 51.2) in the aisle in front of bay 01-06 left a reach truck only a thin sliver along the rack face; the
  `MheTravel.Leg` rack-clearance clamp (1.15 m) fought the path on that sliver and the leg gave up (agent vel 4.0, machine moved 0.006 m a frame). A rebake with the jack gone healed it.
- **Fix 1 (block 7, +27.8):** `NavMeshManager.BuildMarkups` marks every `EquipmentBattery` and `AiNavigation` root `ignoreFromBuild`.
- **Fix 2 (block 8, +7.1):** same function also excludes pallets (`PalletMasterLink.All`, `OutboundPalletBuilder`) and `TruckController`s. Pallets already block live
  (carving obstacles). Trucks had none: `TruckController.AddNavObstacle` adds a box (body bounds, rear 0.6 m left out) with carve-only-stationary, 0.5 s.
  Also a null guard in `ReachTruckOperator` replenish fork loop (destroyed pallet threw a MissingReferenceException).
- **Still open after block 8 (74.5):** 5 selector "made no progress" handoffs; ONE lost pallet (OG8126 STAGED pallet 117 cs "never made the trailer", ORPHAN-OUTBOUND 1B-5 on day 6);
  save leftover: `Employee_Jonathan King cannot reach task position (-19.59, 1.11, 54.09)` at start. Gate still fails. OG4122 fine ($5.5k) = bot never released it.
- Probe recipe: `Application.logMessageReceived` hook on "stalled 15 s" + an `EditorApplication.update` per-frame watcher, writing to `Logs/*.txt`; sample the NavMesh grid
  with `NavMesh.SamplePosition` per agent type; list bake sources with `NavMeshBuilder.CollectSources` using the manager's own `BuildMarkups` (private, via reflection).
