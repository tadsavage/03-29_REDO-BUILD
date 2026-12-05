# Playtest block 41 — days 1–4

## Score: **49.5 (-32.1)** / 100

| Component | Weight | This block |
|---|---|---|
| On-time (out 59% over 32 plt, 6 shipped, 3 fined | in 100%, 26 of 26 POs at a door on time) | 10% | 79.7 (-20.3) |
| Fill rate | 10% | 80.6 (-19.4) |
| Throughput (29 plt vs target 36) | 10% | 80.6 (-19.4) |
| Revenue ($69,437) | not scored | 100.0 (0.0) |
| Net Profit (+17,723) | 10% | 100.0 (0.0) |
| Cash health (floor $15,000) | 0% | 100.0 (0.0) |
| Reliability (bugs) | 50% | 10.8 (-52.3) |
| Reputation (0 to 165) | 10% | 100.0 (0.0) |

Orders shipped **6**, late/fined **3**, pallets shipped **29**. Cash $450,995 → $327,360 (-123,635). Stock at cost $0 → $141,358 (offsets stock bought in Net Profit).
Bot did: 5 contracts signed, 34 dock bookings, 8 orders released, 28 POs, 0 rush POs.

## Where the money went

Income **$69,437**. Expenses **$193,072** (stock bought shows as Inventory). Loan principal repaid **$0** (debt, not an expense).

| Income | $ |
|---|---|
| Case Pick | 67,501 |
| Handling | 1,936 |

| Expense | $ |
|---|---|
| Inventory | 173,703 |
| Wages | 6,394 |
| Fines | 4,407 |
| Maintenance | 4,311 |
| Groundskeeping | 2,112 |
| Lease / Mortgage | 1,980 |
| Pallet Lease and Repair | 128 |
| Loss Prevention | 31 |
| Sanitation | 6 |

## Late orders - state when it came due
- 2 x still being picked
- 1 x loaded but the truck had not left

- day 2: OG3286 (The Happy Herd Co.) was loaded but the truck had not left. Fined $2,313. Lines 3, 469 cs, released=True.
- day 2: OG2281 (Sneaky Pete's Seafood) was still being picked (0/36 cs). Fined $121. Lines 6, 36 cs, released=True.
- day 2: OG2282 (Sneaky Pete's Seafood) was still being picked (8/466 cs). Fined $1,973. Lines 50, 466 cs, released=True.

## Change since last block
- Fixed / no longer seen: **0**
- New this block: **39**
  - VEHICLE-STATIONARY|RT_Full(Clone) has a driver, hasn't moved in #s while # task(s) it could take wait
  - VEHICLE-STATIONARY|PltJack_FULL(Clone) has a driver, hasn't moved in #s while # task(s) it could take wait
  - WARN|[OrderSelectionTaskDriver] 'Employee_Mary Lopez' made no progress on order OG# for # game minutes - staging the # case(s) picked and freeing the rest.
  - OVERLAP| Pallet_#_Slot#_Tier# & Pallet_#_Slot#_Tier# @(#, #)
  - WARN|[OrderSelectionTaskDriver] 'Employee_Deborah Smith' made no progress on order OG# for # game minutes - staging the # case(s) picked and freeing the rest.
  - TRUCK-STALLED| Truck→PO_IG# state=DepartToApproach #s at (#, #, #)
  - WARN|[AiNavigation] Employee_Sam Rodriguez cannot reach task position at (#, #, #) (path invalid) — abandoning the walk and handing the task back.
  - REPEATING|x# and counting: [MheTravel] 'RT_Full(Clone)' putaway: → lane #E exit: did not arrive (status PathComplete) from (#, #, #) to (#, #, #); start on mesh: True, a static query says PathComplete, agent.CalculatePath says True/PathComplete, agent pos (#, #, #), destination (#, #, #), agent on mesh: True enabled: True.
  - REPEATING|x# and counting: [MheTravel] 'RT_Full(Clone)' putaway: → lane #E exit: stalled # s, # m short of (#, #, #) - giving the leg up. [vel #, want #, stopped False, prio #, r #] near: agent Employee_Donald Martinez(off) #m r#;
  - REPEATING|x# and counting: [MheTravel] 'RT_Full(Clone)' putaway: → lane #D exit: stalled # s, # m short of (#, #, #) - giving the leg up. [vel #, want #, stopped False, prio #, r #] near: agent Employee_Pamela White(off) #m r#;
  - REPEATING|x# and counting: [MheTravel] 'RT_Full(Clone)' putaway: → lane #D exit: did not arrive (status PathComplete) from (#, #, #) to (#, #, #); start on mesh: True, a static query says PathComplete, agent.CalculatePath says True/PathComplete, agent pos (#, #, #), destination (#, #, #), agent on mesh: True enabled: True.
  - REPEATING|x# and counting: [MheTravel] 'DS_FULL(Clone)' battery trip: stalled # s, # m short of (#, #, #) - giving the leg up. [vel #, want #, stopped False, prio #, r #] near: agent Employee_Stephen Rogers(off) #m r#;
  - REPEATING|x# and counting: [MheTravel] 'DS_FULL(Clone)' battery trip: did not arrive (status PathComplete) from (#, #, #) to (#, #, #); start on mesh: True, a static query says PathComplete, agent.CalculatePath says True/PathComplete, agent pos (#, #, #), destination (#, #, #), agent on mesh: True enabled: True.
  - WARN|[OrderSelectionTaskDriver] 'Employee_Melissa Bennett' made no progress on order OG# for # game minutes - staging the # case(s) picked and freeing the rest.
  - REPEATING|x# and counting: [MheTravel] 'RT_Full(Clone)' battery trip: stalled # s, # m short of (#, #, #) - giving the leg up. [vel #, want #, stopped False, prio #, r #] near: agent Employee_Donald Martinez(off) #m r#;

## Bugs found (45 distinct, 93 incidents)

| Incidents | Bug |
|---|---|
| 22 | VEHICLE-STATIONARY — RT_Full(Clone) has a driver, hasn't moved in #s while # task(s) it could take wait |
| 4 | VEHICLE-STATIONARY — PltJack_FULL(Clone) has a driver, hasn't moved in #s while # task(s) it could take wait |
| 7 | WARN — [OrderSelectionTaskDriver] 'Employee_Mary Lopez' made no progress on order OG# for # game minutes - staging the # case(s) picked and freeing the rest. |
| 2 | OVERLAP —  Pallet_#_Slot#_Tier# & Pallet_#_Slot#_Tier# @(#, #) |
| 4 | WARN — [OrderSelectionTaskDriver] 'Employee_Deborah Smith' made no progress on order OG# for # game minutes - staging the # case(s) picked and freeing the rest. |
| 4 | WARN — [OrderSelectionTaskDriver] 'Employee_Kimberly Taylor' made no progress on order OG# for # game minutes - staging the # case(s) picked and freeing the rest. |
| 4 | WARN — [OrderSelectionTaskDriver] 'Employee_Mary Lopez' made no progress on order OG# for # game minutes - handing the task back to the queue. |
| 1 | TRUCK-STALLED —  Truck→PO_IG# state=DepartToApproach #s at (#, #, #) |
| 3 | WARN — [OrderSelectionTaskDriver] 'Employee_Deborah Smith' made no progress on order OG# for # game minutes - handing the task back to the queue. |
| 3 | WARN — [OrderSelectionTaskDriver] 'Employee_Kimberly Taylor' made no progress on order OG# for # game minutes - handing the task back to the queue. |
| 2 | WARN — [AiNavigation] Employee_Sam Rodriguez cannot reach task position at (#, #, #) (path invalid) — abandoning the walk and handing the task back. |
| 1 | REPEATING — x# and counting: [MheTravel] 'RT_Full(Clone)' putaway: → lane #E exit: did not arrive (status PathComplete) from (#, #, #) to (#, #, #); start on mesh: True, a static query says PathComplete, agent.CalculatePath says True/PathComplete, agent pos (#, #, #), destination (#, #, #), agent on mesh: True enabled: True. |
| 1 | REPEATING — x# and counting: [MheTravel] 'RT_Full(Clone)' putaway: → lane #E exit: stalled # s, # m short of (#, #, #) - giving the leg up. [vel #, want #, stopped False, prio #, r #] near: agent Employee_Donald Martinez(off) #m r#; |
| 2 | WARN — [OrderSelectionTaskDriver] 'Employee_Kimberly Taylor': could not reach the mouth of lane #A (try #/#) - waiting, then trying again. |
| 1 | REPEATING — x# and counting: [MheTravel] 'RT_Full(Clone)' putaway: → lane #D exit: stalled # s, # m short of (#, #, #) - giving the leg up. [vel #, want #, stopped False, prio #, r #] near: agent Employee_Pamela White(off) #m r#; |
| 1 | REPEATING — x# and counting: [MheTravel] 'RT_Full(Clone)' putaway: → lane #D exit: did not arrive (status PathComplete) from (#, #, #) to (#, #, #); start on mesh: True, a static query says PathComplete, agent.CalculatePath says True/PathComplete, agent pos (#, #, #), destination (#, #, #), agent on mesh: True enabled: True. |
| 1 | REPEATING — x# and counting: [MheTravel] 'DS_FULL(Clone)' battery trip: stalled # s, # m short of (#, #, #) - giving the leg up. [vel #, want #, stopped False, prio #, r #] near: agent Employee_Stephen Rogers(off) #m r#; |
| 1 | REPEATING — x# and counting: [MheTravel] 'DS_FULL(Clone)' battery trip: did not arrive (status PathComplete) from (#, #, #) to (#, #, #); start on mesh: True, a static query says PathComplete, agent.CalculatePath says True/PathComplete, agent pos (#, #, #), destination (#, #, #), agent on mesh: True enabled: True. |
| 2 | WARN — [OrderSelectionTaskDriver] 'Employee_Melissa Bennett' made no progress on order OG# for # game minutes - staging the # case(s) picked and freeing the rest. |
| 1 | REPEATING — x# and counting: [MheTravel] 'RT_Full(Clone)' battery trip: stalled # s, # m short of (#, #, #) - giving the leg up. [vel #, want #, stopped False, prio #, r #] near: agent Employee_Donald Martinez(off) #m r#; |
| 1 | REPEATING — x# and counting: [MheTravel] 'RT_Full(Clone)' battery trip: did not arrive (status PathComplete) from (#, #, #) to (#, #, #); start on mesh: True, a static query says PathComplete, agent.CalculatePath says True/PathComplete, agent pos (#, #, #), destination (#, #, #), agent on mesh: True enabled: True. |
| 1 | REPEATING — x# and counting: [MheTravel] 'DS_FULL(Clone)' dig: → source lane #D: stalled # s, # m short of (#, #, #) - giving the leg up. [vel #, want #, stopped False, prio #, r #] near: agent Employee_Brian Barton(off) #m r#; |
| 1 | REPEATING — x# and counting: [MheTravel] 'DS_FULL(Clone)' dig: → source lane #D: did not arrive (status PathComplete) from (#, #, #) to (#, #, #); start on mesh: True, a static query says PathComplete, agent.CalculatePath says True/PathComplete, agent pos (#, #, #), destination (#, #, #), agent on mesh: True enabled: True. |
| 2 | WARN — [OrderSelectionTaskDriver] 'Employee_Melissa Bennett' made no progress on order OG# for # game minutes - handing the task back to the queue. |
| 1 | REPEATING — x# and counting: [OrderSelectionTaskDriver] 'Employee_Melissa Bennett' made no progress on order OG# for # game minutes - handing the task back to the queue. |
| 1 | REPEATING — x# and counting: [OrderSelectionTaskDriver] 'Employee_Kimberly Taylor' made no progress on order OG# for # game minutes - handing the task back to the queue. |
| 1 | REPEATING — x# and counting: [MheTravel] 'RT_Full(Clone)' deliver: → location ### anchor: did not arrive (status PathComplete) from (#, #, #) to (#, #, #); start on mesh: True, a static query says PathComplete, agent.CalculatePath says True/PathComplete, agent pos (#, #, #), destination (#, #, #), agent on mesh: True enabled: True. |
| 1 | REPEATING — x# and counting: [OrderSelectionTaskDriver] 'Employee_Mary Lopez' made no progress on order OG# for # game minutes - handing the task back to the queue. |
| 1 | REPEATING — x# and counting: [MheTravel] 'PltJack_FULL(Clone)' battery trip: stalled # s, # m short of (#, #, #) - giving the leg up. [vel #, want #, stopped False, prio #, r #] near: nothing |
| 1 | REPEATING — x# and counting: [MheTravel] 'PltJack_FULL(Clone)' battery trip: did not arrive (status PathComplete) from (#, #, #) to (#, #, #); start on mesh: True, a static query says PathComplete, agent.CalculatePath says True/PathComplete, agent pos (#, #, #), destination (#, #, #), agent on mesh: True enabled: True. |
| 1 | WARN — [ReceiverReceivingWorkflow] Arrival callback fired for pallet ##dc##a#a-a#ab## but the employee is #m away (max #m) — refusing to start receiving. |
| 1 | WARN — [AiNavigation] Employee_Abigail Gutierrez cannot reach task position at (#, #, #) (path invalid) — abandoning the walk and handing the task back. |
| 1 | WARN — [ReceiverReceivingWorkflow] Arrival callback fired for pallet ##c##eda-bac#-# but the employee is #m away (max #m) — refusing to start receiving. |
| 1 | WARN — [AiNavigation] Employee_Julie Ritter cannot reach task position at (#, #, #) (path invalid) — abandoning the walk and handing the task back. |
| 1 | WARN — [ReceiverReceivingWorkflow] Arrival callback fired for pallet ##ffc#a#### but the employee is #m away (max #m) — refusing to start receiving. |
| 1 | WARN — [ReceiverReceivingWorkflow] Arrival callback fired for pallet ###a##eb### but the employee is #m away (max #m) — refusing to start receiving. |
| 1 | WARN — [OrderService] Order OG# closed with a IN TRANSIT pallet (# cs) that never made the trailer - not billed, returning it to stock. |
| 1 | WARN — [ReceiverReceivingWorkflow] Arrival callback fired for pallet ###ce#c-# but the employee is #m away (max #m) — refusing to start receiving. |
| 1 | WARN — [ReceiverReceivingWorkflow] Arrival callback fired for pallet #-fda##e#d-a#-# but the employee is #m away (max #m) — refusing to start receiving. |
| 1 | WARN — [ReceiverReceivingWorkflow] Arrival callback fired for pallet ###dce### but the employee is #m away (max #m) — refusing to start receiving. |
| 1 | WARN — [OrderSelectionTaskDriver] 'Employee_Mary Lopez': could not reach the mouth of lane #A (try #/#) - waiting, then trying again. |
| 1 | WARN — [AisleFlow] 'Employee_Melissa Bennett': could not reach the aisle entry for 'bay ## (aisle circuit #/#)' - trying the direct route. |
| 1 | WARN — [AisleFlow] 'Employee_Mary Lopez': could not reach the aisle entry for 'bay ## (aisle circuit #/#)' - trying the direct route. |
| 1 | WARN — [OrderSelectionTaskDriver] 'Employee_Melissa Bennett': could not reach the mouth of lane #A (try #/#) - waiting, then trying again. |
| 1 | WARN — [InventoryService] Lane #A claim by pallet jack PltJack_FULL(Clone) (WorkerNew, staging) was held for over #s - treating it as leaked. |

## Present when the block started (0, not in the score, but they DO count against the step 1 gate)

_Leftovers from the loaded save, seen in the first 15 game minutes. Real save/load bugs: kept out of the score so blocks stay comparable, but a save that loads with them fails the gate until they are fixed._


## First sightings (with stack traces)

- **WARN** (day 1): [ReceiverReceivingWorkflow] Arrival callback fired for pallet c4a6db21-4dc7-4a9a-a1ab-8f115e864772 but the employee is 43.8m away (max 4.5m) — refusing to start receiving.
- **WARN** (day 1): [AiNavigation] Employee_Abigail Gutierrez cannot reach task position at (8.14, 1.23, 41.69) (path invalid) — abandoning the walk and handing the task back.
- **WARN** (day 1): [AiNavigation] Employee_Sam Rodriguez cannot reach task position at (1.04, 2.30, 43.01) (path invalid) — abandoning the walk and handing the task back.
- **TRUCK-STALLED** (day 1): TRUCK-STALLED Truck→PO_IG1562 state=DepartToApproach 270s at (40.4, 0.0, 25.1)
- **WARN** (day 1): [ReceiverReceivingWorkflow] Arrival callback fired for pallet 3d5baca5-2c84-4eda-bac9-ff5431867a87 but the employee is 22.6m away (max 4.5m) — refusing to start receiving.
- **WARN** (day 1): [AiNavigation] Employee_Julie Ritter cannot reach task position at (9.89, 1.18, 37.93) (path invalid) — abandoning the walk and handing the task back.
- **WARN** (day 1): [ReceiverReceivingWorkflow] Arrival callback fired for pallet dac5c025-1ffc-42a8-8753-368e0306ac6a but the employee is 30.6m away (max 4.5m) — refusing to start receiving.
- **WARN** (day 1): [ReceiverReceivingWorkflow] Arrival callback fired for pallet 61d61387-3215-45a5-8eb1-7f082f632286 but the employee is 26.1m away (max 4.5m) — refusing to start receiving.
- **VEHICLE-STATIONARY** (day 1): RT_Full(Clone) has a driver, hasn't moved in 180s while 42 task(s) it could take wait
- **REPEATING** (day 1): x25 and counting: [MheTravel] 'RT_Full(Clone)' putaway: → lane 1E exit: did not arrive (status PathComplete) from (-23.03, 1.11, 50.96) to (43.01, 1.16, 46.34); start on mesh: True, a static query says PathComplete, agent.CalculatePath says True/PathComplete, agent pos (-23.03, 1.11, 50.96), destination (43.01, 1.16, 46.34), agent on mesh: True enabled: True.
- **REPEATING** (day 1): x25 and counting: [MheTravel] 'RT_Full(Clone)' putaway: → lane 3E exit: stalled 15 s, 21.2 m short of (21.81, 1.19, 46.34) - giving the leg up. [vel 0.00, want 4.00, stopped False, prio 49, r 1.00] near: agent Employee_Donald Martinez(off) 0.2m r0.25;
- **WARN** (day 1): [OrderSelectionTaskDriver] 'Employee_Kimberly Taylor': could not reach the mouth of lane 3A (try 1/4) - waiting, then trying again.
- **REPEATING** (day 1): x25 and counting: [MheTravel] 'RT_Full(Clone)' putaway: → lane 5D exit: stalled 15 s, 14.4 m short of (-0.71, 1.23, 46.34) - giving the leg up. [vel 0.00, want 4.00, stopped False, prio 51, r 1.00] near: agent Employee_Pamela White(off) 0.2m r0.25;
- **REPEATING** (day 1): x25 and counting: [MheTravel] 'RT_Full(Clone)' putaway: → lane 5D exit: did not arrive (status PathComplete) from (-14.31, 1.11, 50.96) to (-0.71, 1.23, 46.34); start on mesh: True, a static query says PathComplete, agent.CalculatePath says True/PathComplete, agent pos (-14.31, 1.15, 50.96), destination (-0.71, 1.23, 46.34), agent on mesh: True enabled: True.
- **REPEATING** (day 1): x25 and counting: [MheTravel] 'DS_FULL(Clone)' battery trip: stalled 15 s, 12.6 m short of (24.46, 1.19, 46.99) - giving the leg up. [vel 0.00, want 3.00, stopped False, prio 46, r 1.25] near: agent Employee_Stephen Rogers(off) 0.4m r0.25;
- **REPEATING** (day 1): x25 and counting: [MheTravel] 'DS_FULL(Clone)' battery trip: did not arrive (status PathComplete) from (12.54, 1.11, 50.96) to (24.46, 1.19, 46.99); start on mesh: True, a static query says PathComplete, agent.CalculatePath says True/PathComplete, agent pos (12.54, 1.18, 50.96), destination (24.46, 1.19, 46.99), agent on mesh: True enabled: True.
- **WARN** (day 1): [OrderSelectionTaskDriver] 'Employee_Deborah Smith' made no progress on order OG3286 for 10 game minutes - staging the 60 case(s) picked and freeing the rest.
- **WARN** (day 1): [OrderSelectionTaskDriver] 'Employee_Kimberly Taylor' made no progress on order OG3286 for 10 game minutes - staging the 60 case(s) picked and freeing the rest.
- **WARN** (day 1): [OrderSelectionTaskDriver] 'Employee_Mary Lopez' made no progress on order OG3286 for 10 game minutes - staging the 60 case(s) picked and freeing the rest.
- **WARN** (day 2): [OrderSelectionTaskDriver] 'Employee_Melissa Bennett' made no progress on order OG3286 for 10 game minutes - staging the 60 case(s) picked and freeing the rest.
- **REPEATING** (day 2): x25 and counting: [MheTravel] 'RT_Full(Clone)' battery trip: stalled 15 s, 28.0 m short of (15.19, 1.21, 43.01) - giving the leg up. [vel 0.00, want 4.00, stopped False, prio 50, r 1.00] near: agent Employee_Donald Martinez(off) 0.2m r0.25;
- **REPEATING** (day 2): x25 and counting: [MheTravel] 'RT_Full(Clone)' battery trip: did not arrive (status PathComplete) from (43.01, 1.11, 46.34) to (15.19, 1.21, 43.01); start on mesh: True, a static query says PathComplete, agent.CalculatePath says True/PathComplete, agent pos (43.01, 1.16, 46.34), destination (15.19, 1.21, 43.01), agent on mesh: True enabled: True.
- **REPEATING** (day 2): x25 and counting: [MheTravel] 'DS_FULL(Clone)' dig: → source lane 5D: stalled 15 s, 19.3 m short of (-0.71, 1.14, 36.54) - giving the leg up. [vel 0.00, want 3.00, stopped False, prio 58, r 1.25] near: agent Employee_Brian Barton(off) 0.4m r0.25;
- **REPEATING** (day 2): x25 and counting: [MheTravel] 'DS_FULL(Clone)' dig: → source lane 5D: did not arrive (status PathComplete) from (18.56, 1.11, 36.24) to (-0.71, 1.14, 36.54); start on mesh: True, a static query says PathComplete, agent.CalculatePath says True/PathComplete, agent pos (18.56, 1.20, 36.24), destination (-0.71, 1.14, 36.54), agent on mesh: True enabled: True.
- **WARN** (day 2): [OrderSelectionTaskDriver] 'Employee_Mary Lopez' made no progress on order OG2282 for 10 game minutes - handing the task back to the queue.
- **WARN** (day 2): [OrderSelectionTaskDriver] 'Employee_Melissa Bennett' made no progress on order OG2282 for 10 game minutes - handing the task back to the queue.
- **WARN** (day 2): [OrderSelectionTaskDriver] 'Employee_Deborah Smith' made no progress on order OG2282 for 10 game minutes - handing the task back to the queue.
- **VEHICLE-STATIONARY** (day 2): PltJack_FULL(Clone) has a driver, hasn't moved in 225s while 5 task(s) it could take wait
- **WARN** (day 2): [OrderSelectionTaskDriver] 'Employee_Kimberly Taylor' made no progress on order OG2282 for 10 game minutes - handing the task back to the queue.
- **WARN** (day 2): [OrderService] Order OG3286 closed with a IN TRANSIT pallet (60 cs) that never made the trailer - not billed, returning it to stock.
- **REPEATING** (day 2): x25 and counting: [OrderSelectionTaskDriver] 'Employee_Melissa Bennett' made no progress on order OG2282 for 10 game minutes - handing the task back to the queue.
- **WARN** (day 2): [ReceiverReceivingWorkflow] Arrival callback fired for pallet 2150692d-3020-41ce-938c-a99139bfa65c but the employee is 19.2m away (max 5.012501m) — refusing to start receiving.
- **REPEATING** (day 2): x25 and counting: [OrderSelectionTaskDriver] 'Employee_Kimberly Taylor' made no progress on order OG2282 for 10 game minutes - handing the task back to the queue.
- **WARN** (day 2): [ReceiverReceivingWorkflow] Arrival callback fired for pallet 279d15ab-fda4-4e3d-a506-d0ac2fa54205 but the employee is 10.4m away (max 4.5m) — refusing to start receiving.
- **REPEATING** (day 2): x25 and counting: [MheTravel] 'RT_Full(Clone)' deliver: → location 02-02-01 anchor: did not arrive (status PathComplete) from (43.01, 1.11, 46.34) to (-22.26, 1.13, 41.69); start on mesh: True, a static query says PathComplete, agent.CalculatePath says True/PathComplete, agent pos (43.01, 1.16, 46.34), destination (-22.26, 1.13, 41.69), agent on mesh: True enabled: True.
- **REPEATING** (day 2): x25 and counting: [OrderSelectionTaskDriver] 'Employee_Mary Lopez' made no progress on order OG2282 for 10 game minutes - handing the task back to the queue.
- **WARN** (day 2): [ReceiverReceivingWorkflow] Arrival callback fired for pallet 4862e9c2-8979-4dce-8005-1a3f6b262013 but the employee is 17.5m away (max 4.5m) — refusing to start receiving.
- **REPEATING** (day 2): x25 and counting: [MheTravel] 'PltJack_FULL(Clone)' battery trip: stalled 15 s, 22.2 m short of (26.08, 1.16, 52.29) - giving the leg up. [vel 0.00, want 2.50, stopped False, prio 54, r 0.90] near: nothing
- **REPEATING** (day 2): x25 and counting: [MheTravel] 'PltJack_FULL(Clone)' battery trip: did not arrive (status PathComplete) from (3.84, 1.11, 52.20) to (26.08, 1.16, 52.29); start on mesh: True, a static query says PathComplete, agent.CalculatePath says True/PathComplete, agent pos (3.84, 1.20, 52.20), destination (26.08, 1.16, 52.29), agent on mesh: True enabled: True.
- **OVERLAP** (day 3): OVERLAP Pallet_01_Slot0_Tier1 & Pallet_02_Slot1_Tier0 @(30, 88)  <<HISTORY: d2 19:15 Putaway task created (STG4E-5->) by ReceiverReceivingWorkflow.CreatePutawayTask | d2 19:15 Receive task Assigned->Complete by WorkQueueSystem.CompleteTask | d3 02:28 Putaway task Available->Assigned by WorkQueueSystem.TryClaimSpecificTask | d3 02:35 moved (58, 83)->(-1, -1) by InventoryService.MovePallet | d3 02:54 moved (-1, -1)->(30, 88) by InventoryService.MovePallet | d3 02:54 Putaway task Assigned->Complete by WorkQueueSystem.CompleteTask>>  <<HISTORY: d1 12:13 Receive task Assigned->Complete by WorkQueueSystem.CompleteTask | d1 19:52 Putaway task Available->Assigned by WorkQueueSystem.TryClaimSpecificTask | d1 20:04 moved (58, 79)->(-1, -1) by InventoryService.MovePallet | d1 20:30 moved (-1, -1)->(30, 88) by InventoryService.MovePallet | d1 20:30 Putaway task Assigned->Complete by WorkQueueSystem.CompleteTask | d1 20:32 Putaway task Complete->Available by ReachTruckOperator.ReleaseTaskWithBackoff>>
- **WARN** (day 3): [OrderSelectionTaskDriver] 'Employee_Mary Lopez': could not reach the mouth of lane 1A (try 1/4) - waiting, then trying again.
- **WARN** (day 3): [AisleFlow] 'Employee_Melissa Bennett': could not reach the aisle entry for 'bay 02-04 (aisle circuit 7/13)' - trying the direct route.
- **WARN** (day 3): [AisleFlow] 'Employee_Mary Lopez': could not reach the aisle entry for 'bay 02-03 (aisle circuit 4/10)' - trying the direct route.
- **WARN** (day 3): [OrderSelectionTaskDriver] 'Employee_Melissa Bennett': could not reach the mouth of lane 2A (try 1/4) - waiting, then trying again.
- **WARN** (day 3): [InventoryService] Lane 3A claim by pallet jack PltJack_FULL(Clone) (WorkerNew, staging) was held for over 120s - treating it as leaked.

## Bot actions (first 400)
- d1 signed recurring Contract_Starter
- d1 gave 50 item(s) a pick face
- d1 PO IG1557 Ambrose Fine Foods: 5 plt $11,796
- d1 placed parked Inbound Ambrose Fine Foods day 1 block 18 door 1
- d1 PO IG1558 Fairweather Trading Co.: 11 plt $8,619
- d1 placed parked Inbound Fairweather Trading Co. day 1 block 19 door 2
- d1 PO IG1559 Homestead Market Co.: 4 plt $3,868
- d1 placed parked Inbound Homestead Market Co. day 1 block 20 door 3
- d1 PO IG1560 Anchor Point Foods: 13 plt $7,777
- d1 signed bulk BULK_The Happy Herd Co._D1_1
- d1 placed parked Inbound Anchor Point Foods day 1 block 21 door 4
- d1 PO IG1561 Fairweather Trading Co.: 7 plt $7,752
- d1 placed parked Inbound Fairweather Trading Co. day 1 block 23 door 1
- d1 PO IG1562 Bulk Basin Foods: 14 plt $7,971
- d1 placed parked Inbound Bulk Basin Foods day 1 block 24 door 3
- d1 PO IG1563 Coastal Cargo Exchange: 6 plt $5,832
- d1 topped Coastal Cargo Exchange up to its 240-case minimum (288 cs)
- d1 placed parked Inbound Coastal Cargo Exchange day 1 block 25 door 5
- d1 PO IG1564 Backdoor Bill's Overstock: 3 plt $2,764
- d1 placed parked Inbound Backdoor Bill's Overstock day 1 block 27 door 2
- d1 PO IG1565 Blue Ridge Provisions: 3 plt $3,825
- d1 topped Blue Ridge Provisions up to its 120-case minimum (165 cs)
- d1 placed parked Inbound Blue Ridge Provisions day 1 block 28 door 1
- d1 PO IG1566 Coastal Cargo Exchange: 3 plt $6,000
- d1 topped Coastal Cargo Exchange up to its 240-case minimum (240 cs)
- d1 placed parked Inbound Coastal Cargo Exchange day 1 block 29 door 2
- d1 PO IG1567 Golden Grove Gourmet: 6 plt $11,600
- d1 topped Golden Grove Gourmet up to its 240-case minimum (280 cs)
- d1 placed parked Inbound Golden Grove Gourmet day 1 block 31 door 1
- d1 PO IG1568 Homestead Market Co.: 2 plt $3,192
- d1 placed parked Inbound Homestead Market Co. day 1 block 32 door 2
- d1 booked The Happy Herd Co. day 2 block 0 door 3 (case-pick, 1 picklist(s) / 5 selector(s), 8 pallet pick(s) / 4 reach truck(s): stock ready hour 20 + 3.8h of work)
- d1 released 1 order(s): OG3286 (trailer 5.5 h away; 3.8 h work + 2 h)
- d2 released 1 order(s): OG2282 (trailer 8.0 h away; 6.5 h work + 2 h)
- d2 released 1 order(s): OG2281 (trailer 7.5 h away; 9.2 h work + 2 h)
- d2 signed bulk BULK_Odd-Shape Orchards_D2_0
- d2 PO IG2569 Fairweather Trading Co.: 7 plt $7,560
- d2 topped Fairweather Trading Co. up to its 240-case minimum (252 cs)
- d2 placed parked Inbound Fairweather Trading Co. day 2 block 34 door 3
- d2 booked Odd-Shape Orchards day 3 block 14 door 4 (pallet-only, 4 pallet pick(s) / 4 reach truck(s): stock ready hour 47 + 7.3h of work)
- d2 PO IG2570 Anchor Point Foods: 3 plt $1,944
- d2 placed parked Inbound Anchor Point Foods day 2 block 36 door 1
- d2 PO IG2571 Ambrose Fine Foods: 4 plt $8,904
- d2 topped Ambrose Fine Foods up to its 240-case minimum (264 cs)
- d2 placed parked Inbound Ambrose Fine Foods day 2 block 37 door 4
- d2 PO IG2572 Fairweather Trading Co.: 4 plt $7,462
- d2 topped Fairweather Trading Co. up to its 240-case minimum (286 cs)
- d2 placed parked Inbound Fairweather Trading Co. day 2 block 38 door 1
- d2 booked Sneaky Pete's Seafood day 3 block 0 door 5 (ship-short: stock ready hour 46 + 1.5h of work)
- d2 released 1 order(s): OG5287 (trailer 9.0 h away; 7.3 h work + 2 h)
- d2 booked Sneaky Pete's Seafood day 3 block 8 door 5 (case-pick, 1 picklist(s) / 5 selector(s), 0 pallet pick(s) / 4 reach truck(s): stock ready hour 47 + 4.1h of work)
- d3 booked Sneaky Pete's Seafood day 3 block 16 door 1 (case-pick, 4 picklist(s) / 5 selector(s), 1 pallet pick(s) / 4 reach truck(s): stock ready hour 48 + 8.0h of work)
- d3 released 1 order(s): OG3283 (trailer 6.5 h away; 4.7 h work + 2 h)
- d3 signed bulk BULK_Caffeine Fiend Coffee_D3_0
- d3 released 2 order(s): OG3284 (trailer 6.0 h away; 7.6 h work + 2 h); OG3285 (trailer 6.0 h away; 8.0 h work + 2 h)
- d3 PO IG3573 Anchor Point Foods: 8 plt $5,376
- d3 placed parked Inbound Anchor Point Foods day 3 block 24 door 1
- d3 PO IG3574 Bulk Basin Foods: 10 plt $6,400
- d3 placed parked Inbound Bulk Basin Foods day 3 block 25 door 2
- d3 booked Caffeine Fiend Coffee day 4 block 6 door 4 (case-pick, 1 picklist(s) / 5 selector(s), 18 pallet pick(s) / 4 reach truck(s): stock ready hour 67 + 7.6h of work)
- d3 signed recurring Contract_HighVolume
- d3 PO IG3575 Anchor Point Foods: 4 plt $1,880
- d3 placed parked Inbound Anchor Point Foods day 3 block 35 door 1
- d3 PO IG3576 Backdoor Bill's Overstock: 6 plt $4,932
- d3 placed parked Inbound Backdoor Bill's Overstock day 3 block 36 door 2
- d3 PO IG3577 Golden Grove Gourmet: 6 plt $10,245
- d3 topped Golden Grove Gourmet up to its 240-case minimum (275 cs)
- d3 placed parked Inbound Golden Grove Gourmet day 3 block 37 door 4
- d3 PO IG3578 Bulk Basin Foods: 10 plt $4,538
- d3 placed parked Inbound Bulk Basin Foods day 3 block 39 door 1
- d3 PO IG3579 Fairweather Trading Co.: 15 plt $9,666
- d3 placed parked Inbound Fairweather Trading Co. day 4 block 0 door 1
- d3 PO IG3580 Ambrose Fine Foods: 6 plt $12,348
- d3 topped Ambrose Fine Foods up to its 240-case minimum (252 cs)
- d3 placed parked Inbound Ambrose Fine Foods day 3 block 41 door 2
- d3 PO IG3581 Homestead Market Co.: 4 plt $3,693
- d3 placed parked Inbound Homestead Market Co. day 3 block 43 door 3
- d3 PO IG3582 Anchor Point Foods: 7 plt $3,732
- d3 placed parked Inbound Anchor Point Foods day 4 block 0 door 2
- d3 released 1 order(s): OG5291 (trailer 4.5 h away; 2.5 h work + 2 h)
- d3 PO IG3583 Bulk Basin Foods: 1 plt $112
- d3 placed parked Inbound Bulk Basin Foods day 3 block 47 door 1
- d3 PO IG3584 Blue Ridge Provisions: 3 plt $3,915
- d3 topped Blue Ridge Provisions up to its 120-case minimum (135 cs)
- d3 placed parked Inbound Blue Ridge Provisions day 4 block 0 door 3
