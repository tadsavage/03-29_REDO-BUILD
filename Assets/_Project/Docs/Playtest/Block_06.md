# Playtest block 6 — days 4–7

## Score: **39.6 (-20.8)** / 100

| Component | Weight | This block |
|---|---|---|
| On-time (out 34% over 78 plt, 10 shipped, 9 fined | in 65%, 17 of 26 POs at a door on time) | 10% | 49.9 (-32.7) |
| Fill rate | 10% | 77.5 (-12.0) |
| Throughput (78 plt vs target 36) | 10% | 100.0 (0.0) |
| Revenue ($179,077) | not scored | 100.0 (0.0) |
| Net Profit (+80,812) | 10% | 100.0 (0.0) |
| Cash health (floor $15,000) | 0% | 100.0 (0.0) |
| Reliability (bugs) | 50% | 12.7 (-22.6) |
| Reputation (164 to 137) | 10% | 5.0 (-50.0) |

Orders shipped **10**, late/fined **9**, pallets shipped **78**. Cash $122,950 → $211,059 (+88,109). Stock at cost $62,109 → $54,812 (offsets stock bought in Net Profit).
Bot did: 1 contracts signed, 34 dock bookings, 9 orders released, 26 POs, 0 rush POs.

## Where the money went

Income **$179,077**. Expenses **$90,968** (stock bought shows as Inventory). Loan principal repaid **$0** (debt, not an expense).

| Income | $ |
|---|---|
| Case Pick | 172,923 |
| Handling | 6,154 |

| Expense | $ |
|---|---|
| Inventory | 67,351 |
| Fines | 14,013 |
| Wages | 3,456 |
| Maintenance | 3,320 |
| Groundskeeping | 1,268 |
| Lease / Mortgage | 1,056 |
| Transportation | 396 |
| Pallet Lease and Repair | 72 |
| Loss Prevention | 36 |

## Late orders - state when it came due
- 6 x inbound PO got a door late
- 5 x loaded but the truck had not left
- 2 x still being picked
- 1 x staged but no trailer loaded it

- day 4: OG4050 (Sneaky Pete's Seafood) was still being picked (29/41 cs). Fined $161. Lines 6, 41 cs, released=True.
- day 4: OG4051 (Sneaky Pete's Seafood) was loaded but the truck had not left. Fined $183. Lines 8, 51 cs, released=True.
- day 4: OG4055 (Barnacle Bill's Bait & Bite) was still being picked (560/631 cs). Fined $2,645. Lines 28, 631 cs, released=True.
- day 5: IG4911: inbound PO got a door late (107 min past its due time).
- day 5: IG4912: inbound PO got a door late (69 min past its due time).
- day 5: IG4910: inbound PO got a door late (183 min past its due time).
- day 5: OG5057 (Barnacle Bill's Bait & Bite) was staged but no trailer loaded it (door 2). Fined $337. Lines 13, 95 cs, released=True.
- day 5: OG5058 (Sneaky Pete's Seafood) was loaded but the truck had not left. Fined $2,034. Lines 22, 454 cs, released=True.
- day 6: OG6104 (Barnacle Bill's Bait & Bite) was loaded but the truck had not left. Fined $4,646. Lines 3, 627 cs, released=True.
- day 6: IG6921: inbound PO got a door late (142 min past its due time).
- day 6: IG6920: inbound PO got a door late (228 min past its due time).
- day 6: IG5919: inbound PO got a door late (373 min past its due time).
- day 6: OG6105 (Sneaky Pete's Seafood) was loaded but the truck had not left. Fined $2,218. Lines 22, 523 cs, released=True.
- day 6: OG6106 (Barnacle Bill's Bait & Bite) was loaded but the truck had not left. Fined $1,789. Lines 19, 470 cs, released=True.

## Change since last block
- Fixed / no longer seen: **6**
  - DOOR-DEADLOCK|OG# is Staged but door #'s truck has waited # min with no one loading it. | lane #A: lane #B: 
  - DOOR-DEADLOCK|OG# is Loading but door #'s truck has waited # min with no one loading it. | lane #A: 
  - REPEATING|x# and counting: [MheTravel] 'PltJack_FULL(Clone)' bay ##: stalled # s, # m short of (#, #, #) - giving the leg up. [vel #, want #, stopped False, prio #, r #] near: agent Employee_Evelyn Garcia(off) #m r#; agent Employee_Anna Rivers(off) #m r#; agent RT_Full(Clone)(off) #m r#; agent Employee_Hannah Finch(off) #m r#; agent Employee_Alice Beard(off) #m r#; agent PltJack_FULL(Clone)(on) #m r#; obstacle RT_Full(Clone) #m #x#;
  - REPEATING|x# and counting: [MheTravel] 'PltJack_FULL(Clone)' staging lane #A pivot point: stalled # s, # m short of (#, #, #) - giving the leg up. [vel #, want #, stopped False, prio #, r #] near: agent Employee_Alice Beard(off) #m r#;
  - WARN|[AiNavigation] Employee_Jonathan King: stuck at (#, #, #) — walking out to (#, #, #) (#m to mesh).
  - WARN|[ReceiverReceivingWorkflow] Arrival callback fired for pallet #-a#c##-b#ff## but the employee is #m away (max #m) — refusing to start receiving.
- New this block: **33**
  - WARN|[OrderSelectionTaskDriver] 'Employee_Evelyn Garcia' made no progress on order OG# for # game minutes - staging the # case(s) picked and freeing the rest.
  - WARN|[OrderSelectionTaskDriver] 'Employee_Jonathan King' made no progress on order OG# for # game minutes - staging the # case(s) picked and freeing the rest.
  - WARN|[OrderSelectionTaskDriver] 'Employee_Jonathan King' made no progress on order OG# for # game minutes - handing the task back to the queue.
  - WARN|[OrderSelectionTaskDriver] 'Employee_Evelyn Garcia' made no progress on order OG# for # game minutes - handing the task back to the queue.
  - WARN|[OrderSelectionTaskDriver] 'Employee_Alice Beard' made no progress on order OG# for # game minutes - staging the # case(s) picked and freeing the rest.
  - WARN|[OrderSelectionTaskDriver] 'Employee_Alice Beard' made no progress on order OG# for # game minutes - handing the task back to the queue.
  - DOOR-DEADLOCK|OG# is Staged but door #'s truck has waited # min with no one loading it. | lane #A: 
  - DOOR-DEADLOCK|OG# is Loading but door #'s truck has waited # min with no one loading it. | lane #B: lane #C: 
  - OVERLAP| A Chep & Pallet_#_Slot#_Tier# @(#, #)
  - WARN|[OrderSelectionTaskDriver] 'Employee_Evelyn Garcia': could not reach the mouth of lane #B (try #/#) - waiting, then trying again.
  - ERROR|[MHEBoundary] 'PltJack_FULL(Clone)' drove OUT of the building at (#, #, #) (cell (#, #)). Putting it back on its last inside spot (#, #, #). Forklifts, dock stockers and pallet jacks must stay inside.
  - WARN|[OrderSelectionTaskDriver] 'Employee_Jonathan King': could not reach the mouth of lane #B (try #/#) - waiting, then trying again.
  - WARN|[InventoryService] Lane #A claim by pallet jack PltJack_FULL(Clone) (WorkerNew, staging) was held for over #s - treating it as leaked.
  - WARN|[OrderSelectionTaskDriver] 'Employee_Alice Beard': could not reach the mouth of lane #C (try #/#) - waiting, then trying again.
  - REPEATING|x# and counting: [MheTravel] 'PltJack_FULL(Clone)' bay ##: stalled # s, # m short of (#, #, #) - giving the leg up. [vel #, want #, stopped False, prio #, r #] near: agent PltJack_FULL(Clone)(off) #m r#; agent Employee_Evelyn Garcia(on) #m r#; agent Employee_Alice Beard(off) #m r#; obstacle PltJack_FULL(Clone) #m #x#;

## Bugs found (35 distinct, 79 incidents)

| Incidents | Bug |
|---|---|
| 9 | WARN — [OrderSelectionTaskDriver] 'Employee_Evelyn Garcia' made no progress on order OG# for # game minutes - staging the # case(s) picked and freeing the rest. |
| 7 | WARN — [OrderSelectionTaskDriver] 'Employee_Jonathan King' made no progress on order OG# for # game minutes - staging the # case(s) picked and freeing the rest. |
| 6 | WARN — [OrderSelectionTaskDriver] 'Employee_Jonathan King' made no progress on order OG# for # game minutes - handing the task back to the queue. |
| 5 | WARN — [OrderSelectionTaskDriver] 'Employee_Evelyn Garcia' made no progress on order OG# for # game minutes - handing the task back to the queue. |
| 5 | WARN — [OrderSelectionTaskDriver] 'Employee_Alice Beard' made no progress on order OG# for # game minutes - staging the # case(s) picked and freeing the rest. |
| 4 | WARN — [OrderSelectionTaskDriver] 'Employee_Jonathan King': could not reach the mouth of lane #A (try #/#) - waiting, then trying again. |
| 4 | WARN — [OrderSelectionTaskDriver] 'Employee_Alice Beard': could not reach the mouth of lane #A (try #/#) - waiting, then trying again. |
| 4 | WARN — [OrderSelectionTaskDriver] 'Employee_Alice Beard' made no progress on order OG# for # game minutes - handing the task back to the queue. |
| 1 | DOOR-DEADLOCK — OG# is Staged but door #'s truck has waited # min with no one loading it.  —  lane #A:  |
| 1 | DOOR-DEADLOCK — OG# is Loading but door #'s truck has waited # min with no one loading it.  —  lane #B: lane #C:  |
| 1 | OVERLAP —  A Chep & Pallet_#_Slot#_Tier# @(#, #) |
| 3 | WARN — [OrderSelectionTaskDriver] 'Employee_Evelyn Garcia': could not reach the mouth of lane #B (try #/#) - waiting, then trying again. |
| 1 | ERROR — [MHEBoundary] 'PltJack_FULL(Clone)' drove OUT of the building at (#, #, #) (cell (#, #)). Putting it back on its last inside spot (#, #, #). Forklifts, dock stockers and pallet jacks must stay inside. |
| 2 | WARN — [OrderSelectionTaskDriver] 'Employee_Jonathan King': could not reach the mouth of lane #B (try #/#) - waiting, then trying again. |
| 2 | WARN — [InventoryService] Lane #A claim by pallet jack PltJack_FULL(Clone) (WorkerNew, staging) was held for over #s - treating it as leaked. |
| 2 | WARN — [OrderSelectionTaskDriver] 'Employee_Alice Beard': could not reach the mouth of lane #C (try #/#) - waiting, then trying again. |
| 1 | REPEATING — x# and counting: [MheTravel] 'PltJack_FULL(Clone)' bay ##: stalled # s, # m short of (#, #, #) - giving the leg up. [vel #, want #, stopped False, prio #, r #] near: agent PltJack_FULL(Clone)(off) #m r#; agent Employee_Evelyn Garcia(on) #m r#; agent Employee_Alice Beard(off) #m r#; obstacle PltJack_FULL(Clone) #m #x#; |
| 1 | REPEATING — x# and counting: [MheTravel] 'PltJack_FULL(Clone)' bay ##: did not arrive (status PathComplete) from (#, #, #) to (#, #, #); start on mesh: True, a static query says PathInvalid, agent.CalculatePath says False/PathInvalid, agent pos (#, #, #), destination (#, #, #), agent on mesh: True enabled: True. |
| 2 | WARN — [AiNavigation] Employee_Alice Beard: task target (#, #, #) only partially reachable — stopped #m short. Treating as arrived. |
| 2 | WARN — [OrderSelectionTaskDriver] 'Employee_Alice Beard': could not reach the mouth of lane #B (try #/#) - waiting, then trying again. |
| 1 | REPEATING — x# and counting: [MheTravel] 'PltJack_FULL(Clone)' staging lane #B pivot point: stalled # s, # m short of (#, #, #) - giving the leg up. [vel #, want #, stopped False, prio #, r #] near: agent Employee_Alice Beard(off) #m r#; |
| 1 | REPEATING — x# and counting: [MheTravel] 'PltJack_FULL(Clone)' staging lane #B pivot point: did not arrive (status PathComplete) from (#, #, #) to (#, #, #); start on mesh: True, a static query says PathComplete, agent.CalculatePath says True/PathComplete, agent pos (#, #, #), destination (#, #, #), agent on mesh: True enabled: True. |
| 1 | REPEATING — x# and counting: Parameter 'IsWaving' does not exist. |
| 1 | REPEATING — x# and counting: [MheTravel] 'PltJack_FULL(Clone)' staging lane #A pivot point: stalled # s, # m short of (#, #, #) - giving the leg up. [vel #, want #, stopped False, prio #, r #] near: agent PltJack_FULL(Clone)(off) #m r#; agent Employee_Jonathan King(off) #m r#; agent Employee_Evelyn Garcia(off) #m r#; agent Employee_Alice Beard(off) #m r#; agent PltJack_FULL(Clone)(off) #m r#; |
| 1 | REPEATING — x# and counting: [MheTravel] 'PltJack_FULL(Clone)' staging lane #A pivot point: did not arrive (status PathComplete) from (#, #, #) to (#, #, #); start on mesh: True, a static query says PathComplete, agent.CalculatePath says True/PathComplete, agent pos (#, #, #), destination (#, #, #), agent on mesh: True enabled: True. |
| 1 | REPEATING — x# and counting: [MheTravel] 'RT_Full(Clone)' battery trip: stalled # s, # m short of (#, #, #) - giving the leg up. [vel #, want #, stopped False, prio #, r #] near: agent Employee_Anna Rivers(off) #m r#; agent PltJack_FULL(Clone)(off) #m r#; agent Employee_Evelyn Garcia(off) #m r#; obstacle PltJack_FULL(Clone) #m #x#; |
| 1 | REPEATING — x# and counting: [MheTravel] 'RT_Full(Clone)' battery trip: did not arrive (status PathComplete) from (#, #, #) to (#, #, #); start on mesh: True, a static query says PathComplete, agent.CalculatePath says True/PathComplete, agent pos (#, #, #), destination (#, #, #), agent on mesh: True enabled: True. |
| 2 | WARN — [OrderService] Order OG# closed with a IN TRANSIT pallet (# cs) that never made the trailer - not billed, returning it to stock. |
| 1 | REPEATING — x# and counting: [OrderSelectionTaskDriver] 'Employee_Alice Beard': pallet jack could not finish 'bay ##'. |
| 1 | REPEATING — x# and counting: [OrderSelectionTaskDriver] 'Employee_Alice Beard': could not drive the jack to bay ## (try #/#) - waiting, then trying again. |
| 1 | WARN — [InventoryService] Lane #C claim by pallet jack PltJack_FULL(Clone) (WorkerNew, staging) was held for over #s - treating it as leaked. |
| 1 | WARN — [AiNavigation] Employee_Evelyn Garcia: task target (#, #, #) only partially reachable — stopped #m short. Treating as arrived. |
| 1 | WARN — [AiNavigation] Employee_Jonathan King: task target (#, #, #) only partially reachable — stopped #m short. Treating as arrived. |
| 1 | WARN — [OrderSelectionTaskDriver] 'Employee_Alice Beard': could not reach bay ## after # tries with nothing picked - leaving the jack and handing the task back. |
| 1 | WARN — [OrderSelectionTaskDriver] 'Employee_Jonathan King': could not reach the mouth of lane #C (try #/#) - waiting, then trying again. |

## Present when the block started (0, not in the score, but they DO count against the step 1 gate)

_Leftovers from the loaded save, seen in the first 15 game minutes. Real save/load bugs: kept out of the score so blocks stay comparable, but a save that loads with them fails the gate until they are fixed._


## First sightings (with stack traces)

- **WARN** (day 4): [OrderSelectionTaskDriver] 'Employee_Jonathan King': could not reach the mouth of lane 1B (try 1/4) - waiting, then trying again.
- **WARN** (day 4): [OrderSelectionTaskDriver] 'Employee_Jonathan King': could not reach the mouth of lane 1A (try 1/4) - waiting, then trying again.
- **OVERLAP** (day 4): OVERLAP A Chep & Pallet_00_Slot0_Tier0 @(22, 86)  <<HISTORY: d4 01:23 Replenish task Available->Assigned by WorkQueueSystem.TryClaimSpecificTask | d4 01:30 Replenish task Assigned->Available by ReachTruckOperator.ReleaseTaskWithBackoff | d4 01:30 Replenish task Available->Assigned by WorkQueueSystem.TryClaimSpecificTask | d4 01:37 moved (22, 86)->(-1, -1) by InventoryService.MovePallet | d4 01:42 Replenish task Assigned->Cancelled by ReachTruckOperator.ReleaseTaskWithBackoff | d4 01:43 moved (-1, -1)->(22, 86) by InventoryService.MovePallet>>  <<HISTORY: d4 05:49 Putaway task Available->Assigned by WorkQueueSystem.TryClaimSpecificTask | d4 05:56 Putaway task Assigned->Available by ReachTruckOperator.ReleaseTaskWithBackoff | d4 06:49 Putaway task Available->Assigned by WorkQueueSystem.TryClaimSpecificTask | d4 06:53 moved (47, 85)->(-1, -1) by InventoryService.MovePallet | d4 07:02 moved (-1, -1)->(22, 86) by InventoryService.MovePallet | d4 07:02 Putaway task Assigned->Complete by WorkQueueSystem.CompleteTask>>
- **WARN** (day 4): [OrderSelectionTaskDriver] 'Employee_Evelyn Garcia' made no progress on order OG4050 for 10 game minutes - handing the task back to the queue.
- **WARN** (day 4): [OrderSelectionTaskDriver] 'Employee_Alice Beard': could not reach the mouth of lane 2A (try 1/4) - waiting, then trying again.
- **WARN** (day 4): [InventoryService] Lane 2A claim by pallet jack PltJack_FULL(Clone) (WorkerNew, staging) was held for over 120s - treating it as leaked.
- **WARN** (day 4): [OrderSelectionTaskDriver] 'Employee_Evelyn Garcia' made no progress on order OG4050 for 10 game minutes - staging the 1 case(s) picked and freeing the rest.
- **WARN** (day 4): [OrderSelectionTaskDriver] 'Employee_Jonathan King' made no progress on order OG4055 for 10 game minutes - staging the 62 case(s) picked and freeing the rest.
- **WARN** (day 4): [OrderSelectionTaskDriver] 'Employee_Alice Beard' made no progress on order OG4051 for 10 game minutes - staging the 23 case(s) picked and freeing the rest.
- **WARN** (day 4): [OrderSelectionTaskDriver] 'Employee_Alice Beard': could not reach the mouth of lane 2C (try 1/4) - waiting, then trying again.
- **WARN** (day 4): [InventoryService] Lane 2C claim by pallet jack PltJack_FULL(Clone) (WorkerNew, staging) was held for over 120s - treating it as leaked.
- **WARN** (day 4): [OrderSelectionTaskDriver] 'Employee_Evelyn Garcia': could not reach the mouth of lane 1B (try 1/4) - waiting, then trying again.
- **WARN** (day 4): [OrderSelectionTaskDriver] 'Employee_Alice Beard' made no progress on order OG4051 for 10 game minutes - handing the task back to the queue.
- **WARN** (day 4): [OrderSelectionTaskDriver] 'Employee_Jonathan King' made no progress on order OG4055 for 10 game minutes - handing the task back to the queue.
- **REPEATING** (day 4): x25 and counting: [MheTravel] 'PltJack_FULL(Clone)' bay 01-06: stalled 15 s, 2.4 m short of (-42.08, 1.21, 43.70) - giving the leg up. [vel 1.61, want 1.41, stopped False, prio 48, r 1.25] near: agent PltJack_FULL(Clone)(off) 2.2m r1.25; agent Employee_Evelyn Garcia(on) 3.2m r0.25; agent Employee_Alice Beard(off) 0.0m r0.25; obstacle PltJack_FULL(Clone) 2.0m 1.4x4.0;
- **REPEATING** (day 4): x25 and counting: [MheTravel] 'PltJack_FULL(Clone)' bay 01-06: did not arrive (status PathComplete) from (-40.19, 1.11, 45.21) to (-42.08, 1.21, 43.70); start on mesh: True, a static query says PathInvalid, agent.CalculatePath says False/PathInvalid, agent pos (-40.19, 1.19, 45.21), destination (-42.30, 1.19, 43.04), agent on mesh: True enabled: True.
- **WARN** (day 4): [AiNavigation] Employee_Alice Beard: task target (-42.29, 1.11, 42.95) only partially reachable — stopped 0.19m short. Treating as arrived.
- **ERROR** (day 4): [MHEBoundary] 'PltJack_FULL(Clone)' drove OUT of the building at (-27.81, 1.11, 56.86) (cell (29, 92)). Putting it back on its last inside spot (-28.45, 1.11, 56.31). Forklifts, dock stockers and pallet jacks must stay inside.
  ```
  UnityEngine.Debug:LogError (object)
  MHEBoundary:Update () (at Assets/_Project/Scripts/Actors/MHEBoundary.cs:93)
  
  ```
- **WARN** (day 4): [OrderSelectionTaskDriver] 'Employee_Alice Beard': could not reach the mouth of lane 1B (try 1/4) - waiting, then trying again.
- **WARN** (day 4): [AiNavigation] Employee_Evelyn Garcia: task target (-19.26, 1.14, 45.66) only partially reachable — stopped 0.83m short. Treating as arrived.
- **REPEATING** (day 4): x25 and counting: [MheTravel] 'PltJack_FULL(Clone)' staging lane 1B pivot point: stalled 15 s, 23.3 m short of (-19.26, 1.19, 54.13) - giving the leg up. [vel 2.50, want 2.50, stopped False, prio 51, r 1.25] near: agent Employee_Alice Beard(off) 0.0m r0.25;
- **REPEATING** (day 4): x25 and counting: [MheTravel] 'PltJack_FULL(Clone)' staging lane 1B pivot point: did not arrive (status PathComplete) from (-40.81, 1.11, 45.20) to (-19.26, 1.19, 54.13); start on mesh: True, a static query says PathComplete, agent.CalculatePath says True/PathComplete, agent pos (-40.84, 1.19, 45.22), destination (-19.26, 1.19, 54.13), agent on mesh: True enabled: True.
- **WARN** (day 4): [AiNavigation] Employee_Jonathan King: task target (-19.26, 1.14, 45.66) only partially reachable — stopped 0.83m short. Treating as arrived.
- **REPEATING** (day 5): x25 and counting: Parameter 'IsWaving' does not exist.
- **REPEATING** (day 5): x25 and counting: [MheTravel] 'PltJack_FULL(Clone)' staging lane 2A pivot point: stalled 15 s, 37.6 m short of (-8.66, 1.19, 54.13) - giving the leg up. [vel 0.80, want 1.41, stopped False, prio 45, r 1.25] near: agent PltJack_FULL(Clone)(off) 2.7m r1.25; agent Employee_Jonathan King(off) 3.9m r0.25; agent Employee_Evelyn Garcia(off) 2.8m r0.25; agent Employee_Alice Beard(off) 0.0m r0.25; agent PltJack_FULL(Clone)(off) 3.9m r1.25;
- **REPEATING** (day 5): x25 and counting: [MheTravel] 'PltJack_FULL(Clone)' staging lane 2A pivot point: did not arrive (status PathComplete) from (-44.72, 1.11, 43.45) to (-8.66, 1.19, 54.13); start on mesh: True, a static query says PathComplete, agent.CalculatePath says True/PathComplete, agent pos (-44.72, 1.18, 43.45), destination (-8.66, 1.19, 54.13), agent on mesh: True enabled: True.
- **REPEATING** (day 5): x25 and counting: [MheTravel] 'RT_Full(Clone)' battery trip: stalled 15 s, 11.2 m short of (-52.39, 1.13, 43.01) - giving the leg up. [vel 3.30, want 2.22, stopped False, prio 52, r 1.00] near: agent Employee_Anna Rivers(off) 0.2m r0.25; agent PltJack_FULL(Clone)(off) 1.7m r1.25; agent Employee_Evelyn Garcia(off) 2.9m r0.25; obstacle PltJack_FULL(Clone) 1.9m 1.5x4.0;
- **REPEATING** (day 5): x25 and counting: [MheTravel] 'RT_Full(Clone)' battery trip: did not arrive (status PathComplete) from (-41.22, 1.11, 43.45) to (-52.39, 1.13, 43.01); start on mesh: True, a static query says PathComplete, agent.CalculatePath says True/PathComplete, agent pos (-41.22, 1.19, 43.45), destination (-52.39, 1.13, 43.01), agent on mesh: True enabled: True.
- **DOOR-DEADLOCK** (day 5): OG5057 is Staged but door 2's truck has waited 90 min with no one loading it. | lane 2A: 
- **WARN** (day 6): [OrderService] Order OG5058 closed with a IN TRANSIT pallet (51 cs) that never made the trailer - not billed, returning it to stock.
- **DOOR-DEADLOCK** (day 6): OG6104 is Loading but door 2's truck has waited 90 min with no one loading it. | lane 2B: lane 2C: 
- **WARN** (day 6): [OrderSelectionTaskDriver] 'Employee_Alice Beard': could not reach bay 01-01 after 5 tries with nothing picked - leaving the jack and handing the task back.
- **WARN** (day 6): [OrderSelectionTaskDriver] 'Employee_Jonathan King': could not reach the mouth of lane 1C (try 1/4) - waiting, then trying again.
- **REPEATING** (day 6): x25 and counting: [OrderSelectionTaskDriver] 'Employee_Alice Beard': pallet jack could not finish 'bay 01-01'.
- **REPEATING** (day 6): x25 and counting: [OrderSelectionTaskDriver] 'Employee_Alice Beard': could not drive the jack to bay 03-01 (try 1/5) - waiting, then trying again.

## Bot actions (first 400)
- d4 gave 13 item(s) a pick face
- d4 PO IG4904 Bulk Basin Foods: 1 plt $720
- d4 placed parked Inbound Bulk Basin Foods day 4 block 2 door 1
- d4 PO IG4905 Blue Ridge Provisions: 4 plt $5,041
- d4 placed parked Inbound Blue Ridge Provisions day 4 block 3 door 1
- d4 PO IG4906 Homestead Market Co.: 1 plt $540
- d4 placed parked Inbound Homestead Market Co. day 4 block 4 door 2
- d4 PO IG4907 Anchor Point Foods: 1 plt $816
- d4 placed parked Inbound Anchor Point Foods day 4 block 5 door 2
- d4 PO IG4908 Homestead Market Co.: 1 plt $576
- d4 placed parked Inbound Homestead Market Co. day 4 block 8 door 1
- d4 released 1 order(s): OG4055 (trailer 6.0 h away; 4.3 h work + 2 h)
- d4 released 2 order(s): OG4050 (trailer 5.0 h away; 5.8 h work + 2 h); OG4051 (trailer 5.0 h away; 6.2 h work + 2 h)
- d4 signed bulk BULK_Barnacle Bill's Bait & Bite_D4_0
- d4 PO IG4909 Coastal Cargo Exchange: 11 plt $14,688
- d4 placed parked Inbound Coastal Cargo Exchange day 5 block 0 door 1
- d4 PO IG4910 Backdoor Bill's Overstock: 1 plt $272
- d4 placed parked Inbound Backdoor Bill's Overstock day 4 block 43 door 1
- d4 PO IG4911 Blue Ridge Provisions: 2 plt $5,278
- d4 placed parked Inbound Blue Ridge Provisions day 4 block 43 door 2
- d4 booked Sneaky Pete's Seafood day 4 block 44 door 1 (case-pick, 1 picklist(s) / 4 selector(s), 0 pallet pick(s) / 2 reach truck(s): stock ready hour 90 + 2.9h of work)
- d4 PO IG4912 Anchor Point Foods: 3 plt $1,440
- d4 placed parked Inbound Anchor Point Foods day 4 block 45 door 1
- d4 PO IG4913 Backdoor Bill's Overstock: 1 plt $272
- d4 placed parked Inbound Backdoor Bill's Overstock day 4 block 45 door 2
- d4 placed parked Inbound Backdoor Bill's Overstock day 4 block 45 door 2
- d4 PO IG4914 Homestead Market Co.: 1 plt $540
- d4 placed parked Inbound Homestead Market Co. day 4 block 46 door 2
- d4 placed parked Inbound Coastal Cargo Exchange day 5 block 0 door 1
- d4 booked Barnacle Bill's Bait & Bite day 5 block 2 door 2 (ship-short: stock ready hour 95 + 1.5h of work)
- d4 booked Sneaky Pete's Seafood day 4 block 47 door 2 (pallet-only: stock ready hour 0 + 1.5h of work)
- d4 placed parked Inbound Homestead Market Co. day 4 block 47 door 1
- d5 PO IG5915 Anchor Point Foods: 4 plt $2,116
- d5 placed parked Inbound Anchor Point Foods day 5 block 7 door 1
- d5 booked Sneaky Pete's Seafood day 5 block 10 door 1 (pallet-only: stock ready hour 0 + 1.5h of work)
- d5 PO IG5916 Backdoor Bill's Overstock: 1 plt $304
- d5 placed parked Inbound Backdoor Bill's Overstock day 5 block 14 door 1
- d5 PO IG5917 Homestead Market Co.: 1 plt $540
- d5 placed parked Inbound Homestead Market Co. day 5 block 16 door 1
- d5 PO IG5918 Coastal Cargo Exchange: 11 plt $14,460
- d5 placed parked Inbound Coastal Cargo Exchange day 5 block 18 door 1
- d5 booked Barnacle Bill's Bait & Bite day 5 block 38 door 2 (pallet-only, 12 pallet pick(s) / 2 reach truck(s): stock ready hour 112 + 2.5h of work)
- d5 released 1 order(s): OG5057 (trailer 5.0 h away; 3.2 h work + 2 h)
- d5 released 2 order(s): OG5058 (trailer 5.5 h away; 7.0 h work + 2 h); OG6104 (trailer 7.5 h away; 6.1 h work + 2 h)
- d5 PO IG5919 Blue Ridge Provisions: 2 plt $3,151
- d5 placed parked Inbound Blue Ridge Provisions day 5 block 45 door 1
- d6 PO IG6920 Anchor Point Foods: 3 plt $1,352
- d6 placed parked Inbound Anchor Point Foods day 6 block 2 door 1
- d6 PO IG6921 Bulk Basin Foods: 3 plt $1,908
- d6 placed parked Inbound Bulk Basin Foods day 6 block 3 door 2
- d6 released 1 order(s): OG6105 (trailer 7.0 h away; 5.1 h work + 2 h)
- d6 released 2 order(s): OG6106 (trailer 5.5 h away; 5.8 h work + 2 h); OG6107 (trailer 5.5 h away; 6.2 h work + 2 h)
- d6 PO IG6922 Anchor Point Foods: 1 plt $520
- d6 placed parked Inbound Anchor Point Foods day 6 block 26 door 1
- d6 PO IG6923 Anchor Point Foods: 1 plt $440
- d6 placed parked Inbound Anchor Point Foods day 6 block 27 door 1
- d6 PO IG6924 Anchor Point Foods: 2 plt $908
- d6 placed parked Inbound Anchor Point Foods day 6 block 40 door 2
- d6 PO IG6925 Homestead Market Co.: 1 plt $486
- d6 placed parked Inbound Homestead Market Co. day 6 block 41 door 1
- d6 PO IG6926 Coastal Cargo Exchange: 5 plt $5,832
- d6 placed parked Inbound Coastal Cargo Exchange day 6 block 42 door 1
- d6 PO IG6927 Blue Ridge Provisions: 4 plt $3,503
- d6 placed parked Inbound Blue Ridge Provisions day 6 block 42 door 2
- d6 PO IG6928 Bulk Basin Foods: 2 plt $1,248
- d6 placed parked Inbound Bulk Basin Foods day 6 block 45 door 2
- d6 PO IG6929 Anchor Point Foods: 1 plt $400
- d6 placed parked Inbound Anchor Point Foods day 6 block 46 door 1
