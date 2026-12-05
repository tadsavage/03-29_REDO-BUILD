# Playtest block 37 — days 1–4

## Score: **45.8 (-35.7)** / 100

| Component | Weight | This block |
|---|---|---|
| On-time (out 57% over 50 plt, 3 shipped, 3 fined | in 100%, 29 of 29 POs at a door on time) | 10% | 78.4 (-20.0) |
| Fill rate | 10% | 100.0 (0.0) |
| Throughput (30 plt vs target 36) | 10% | 83.3 (-16.7) |
| Revenue ($71,750) | not scored | 100.0 (0.0) |
| Net Profit (-13,053) | 10% | 0.0 (-100.0) |
| Cash health (floor $15,000) | 0% | 100.0 (0.0) |
| Reliability (bugs) | 50% | 19.2 (-44.0) |
| Reputation (0 to 163) | 10% | 100.0 (0.0) |

Orders shipped **3**, late/fined **3**, pallets shipped **30**. Cash $340,345 → $234,705 (-105,640). Stock at cost $0 → $92,587 (offsets stock bought in Net Profit).
Bot did: 5 contracts signed, 32 dock bookings, 6 orders released, 29 POs, 0 rush POs.

## Where the money went

Income **$71,750**. Expenses **$177,390** (stock bought shows as Inventory). Loan principal repaid **$0** (debt, not an expense).

| Income | $ |
|---|---|
| Case Pick | 70,488 |
| Handling | 1,262 |

| Expense | $ |
|---|---|
| Inventory | 155,308 |
| Fines | 6,941 |
| Wages | 6,394 |
| Maintenance | 4,490 |
| Groundskeeping | 2,112 |
| Lease / Mortgage | 1,980 |
| Pallet Lease and Repair | 128 |
| Loss Prevention | 31 |
| Sanitation | 6 |

## Late orders - state when it came due
- 2 x loaded but the truck had not left
- 1 x staged but no trailer loaded it

- day 2: OG2373 (Sneaky Pete's Seafood) was loaded but the truck had not left. Fined $2,189. Lines 50, 521 cs, released=True.
- day 3: OG3379 (Barnacle Bill's Bait & Bite) was loaded but the truck had not left. Fined $2,031. Lines 50, 470 cs, released=True.
- day 3: OG3374 (Sneaky Pete's Seafood) was staged but no trailer loaded it (door 1). Fined $2,721. Lines 28, 531 cs, released=True.

## Change since last block
- Fixed / no longer seen: **3**
  - TRUCK-STALLED| Truck→PO_IG# state=DepartToApproach #s at (#, #, #)
  - TRUCK-STALLED| Truck→Outbound_Door# state=DepartToApproach #s at (#, #, #)
  - WARN|[AiNavigation] Employee_Mark Smith cannot reach task position at (#, #, #) (path invalid) — abandoning the walk and handing the task back.
- New this block: **24**
  - WARN|[OrderSelectionTaskDriver] 'Employee_Mary Lopez' made no progress on order OG# for # game minutes - handing the task back to the queue.
  - WARN|[OrderSelectionTaskDriver] 'Employee_Deborah Smith' made no progress on order OG# for # game minutes - handing the task back to the queue.
  - WARN|[OrderSelectionTaskDriver] 'Employee_Kimberly Taylor' made no progress on order OG# for # game minutes - handing the task back to the queue.
  - WARN|[OrderSelectionTaskDriver] 'Employee_Melissa Bennett' made no progress on order OG# for # game minutes - handing the task back to the queue.
  - DOOR-DEADLOCK|OG# is Staged but door #'s truck has waited # min with no one loading it. | lane #A: 
  - DOOR-DEADLOCK|OG# is Staged but door #'s truck has waited # min with no one loading it. | lane #A: lane #B: 
  - REPEATING|x# and counting: [MheTravel] 'RT_Full(Clone)' battery trip: stalled # s, # m short of (#, #, #) - giving the leg up. [vel #, want #, stopped False, prio #, r #] near: agent Employee_Donald Martinez(off) #m r#;
  - REPEATING|x# and counting: [MheTravel] 'RT_Full(Clone)' battery trip: did not arrive (status PathComplete) from (#, #, #) to (#, #, #); start on mesh: True, a static query says PathComplete, agent.CalculatePath says True/PathComplete, agent pos (#, #, #), destination (#, #, #), agent on mesh: True enabled: True.
  - REPEATING|x# and counting: [MheTravel] 'PltJack_FULL(Clone)' bay ## (aisle circuit #/#): stalled # s, # m short of (#, #, #) - giving the leg up. [vel #, want #, stopped False, prio #, r #] near: agent Employee_Kimberly Taylor(off) #m r#; agent Employee_Melissa Bennett(on) #m r#;
  - REPEATING|x# and counting: [MheTravel] 'PltJack_FULL(Clone)' bay ## (aisle circuit #/#): did not arrive (status PathComplete) from (#, #, #) to (#, #, #); start on mesh: True, a static query says PathComplete, agent.CalculatePath says True/PathComplete, agent pos (#, #, #), destination (#, #, #), agent on mesh: True enabled: True.
  - REPEATING|x# and counting: [AisleFlow] 'Employee_Kimberly Taylor': could not finish circuit point #/# for 'bay ##' - carrying on.
  - WARN|[OrderSelectionTaskDriver] 'Employee_Kimberly Taylor' made no progress on order OG# for # game minutes - staging the # case(s) picked and freeing the rest.
  - VEHICLE-STATIONARY|PltJack_FULL(Clone) has a driver, hasn't moved in #s while # task(s) it could take wait
  - WARN|[OrderSelectionTaskDriver] 'Employee_Deborah Smith' made no progress on order OG# for # game minutes - staging the # case(s) picked and freeing the rest.
  - WARN|[OrderSelectionTaskDriver] 'Employee_Mary Lopez' made no progress on order OG# for # game minutes - staging the # case(s) picked and freeing the rest.

## Bugs found (24 distinct, 44 incidents)

| Incidents | Bug |
|---|---|
| 6 | WARN — [OrderSelectionTaskDriver] 'Employee_Mary Lopez' made no progress on order OG# for # game minutes - handing the task back to the queue. |
| 5 | WARN — [OrderSelectionTaskDriver] 'Employee_Deborah Smith' made no progress on order OG# for # game minutes - handing the task back to the queue. |
| 5 | WARN — [OrderSelectionTaskDriver] 'Employee_Kimberly Taylor' made no progress on order OG# for # game minutes - handing the task back to the queue. |
| 5 | WARN — [OrderSelectionTaskDriver] 'Employee_Melissa Bennett' made no progress on order OG# for # game minutes - handing the task back to the queue. |
| 1 | DOOR-DEADLOCK — OG# is Staged but door #'s truck has waited # min with no one loading it.  —  lane #A:  |
| 1 | DOOR-DEADLOCK — OG# is Staged but door #'s truck has waited # min with no one loading it.  —  lane #A: lane #B:  |
| 1 | REPEATING — x# and counting: [MheTravel] 'RT_Full(Clone)' battery trip: stalled # s, # m short of (#, #, #) - giving the leg up. [vel #, want #, stopped False, prio #, r #] near: agent Employee_Donald Martinez(off) #m r#; |
| 1 | REPEATING — x# and counting: [MheTravel] 'RT_Full(Clone)' battery trip: did not arrive (status PathComplete) from (#, #, #) to (#, #, #); start on mesh: True, a static query says PathComplete, agent.CalculatePath says True/PathComplete, agent pos (#, #, #), destination (#, #, #), agent on mesh: True enabled: True. |
| 1 | REPEATING — x# and counting: [MheTravel] 'PltJack_FULL(Clone)' bay ## (aisle circuit #/#): stalled # s, # m short of (#, #, #) - giving the leg up. [vel #, want #, stopped False, prio #, r #] near: agent Employee_Kimberly Taylor(off) #m r#; agent Employee_Melissa Bennett(on) #m r#; |
| 1 | REPEATING — x# and counting: [MheTravel] 'PltJack_FULL(Clone)' bay ## (aisle circuit #/#): did not arrive (status PathComplete) from (#, #, #) to (#, #, #); start on mesh: True, a static query says PathComplete, agent.CalculatePath says True/PathComplete, agent pos (#, #, #), destination (#, #, #), agent on mesh: True enabled: True. |
| 1 | REPEATING — x# and counting: [AisleFlow] 'Employee_Kimberly Taylor': could not finish circuit point #/# for 'bay ##' - carrying on. |
| 2 | WARN — [OrderSelectionTaskDriver] 'Employee_Kimberly Taylor' made no progress on order OG# for # game minutes - staging the # case(s) picked and freeing the rest. |
| 1 | VEHICLE-STATIONARY — PltJack_FULL(Clone) has a driver, hasn't moved in #s while # task(s) it could take wait |
| 2 | WARN — [OrderSelectionTaskDriver] 'Employee_Deborah Smith' made no progress on order OG# for # game minutes - staging the # case(s) picked and freeing the rest. |
| 2 | WARN — [OrderSelectionTaskDriver] 'Employee_Mary Lopez' made no progress on order OG# for # game minutes - staging the # case(s) picked and freeing the rest. |
| 1 | REPEATING — x# and counting: [MheTravel] 'PltJack_FULL(Clone)' chep stack (empty pallets): stalled # s, # m short of (#, #, #) - giving the leg up. [vel #, want #, stopped False, prio #, r #] near: agent Employee_Melissa Bennett(off) #m r#; |
| 1 | REPEATING — x# and counting: [MheTravel] 'PltJack_FULL(Clone)' chep stack (empty pallets): did not arrive (status PathComplete) from (#, #, #) to (#, #, #); start on mesh: True, a static query says PathComplete, agent.CalculatePath says True/PathComplete, agent pos (#, #, #), destination (#, #, #), agent on mesh: True enabled: True. |
| 1 | WARN — [OrderSelectionTaskDriver] 'Employee_Mary Lopez': could not reach the mouth of lane #A (try #/#) - waiting, then trying again. |
| 1 | WARN — [ReceiverReceivingWorkflow] Arrival callback fired for pallet #-fbda#-ab### but the employee is #m away (max #m) — refusing to start receiving. |
| 1 | WARN — [AisleFlow] 'Employee_Kimberly Taylor': could not reach the aisle entry for 'bay ##' - trying the direct route. |
| 1 | WARN — [ReceiverReceivingWorkflow] Arrival callback fired for pallet ###dd#c### but the employee is #m away (max #m) — refusing to start receiving. |
| 1 | WARN — [OrderSelectionTaskDriver] 'Employee_Kimberly Taylor': could not reach the mouth of lane #A (try #/#) - waiting, then trying again. |
| 1 | WARN — [InventoryService] Lane #A claim by pallet jack PltJack_FULL(Clone) (WorkerNew, staging) was held for over #s - treating it as leaked. |
| 1 | WARN — [OrderSelectionTaskDriver] 'Employee_Melissa Bennett' made no progress on order OG# for # game minutes - staging the # case(s) picked and freeing the rest. |

## Present when the block started (0, not in the score, but they DO count against the step 1 gate)

_Leftovers from the loaded save, seen in the first 15 game minutes. Real save/load bugs: kept out of the score so blocks stay comparable, but a save that loads with them fails the gate until they are fixed._


## First sightings (with stack traces)

- **REPEATING** (day 2): x25 and counting: [MheTravel] 'RT_Full(Clone)' battery trip: stalled 15 s, 10.5 m short of (-0.71, 1.20, 53.61) - giving the leg up. [vel 4.00, want 4.00, stopped False, prio 60, r 1.00] near: agent Employee_Donald Martinez(off) 0.2m r0.25;
- **REPEATING** (day 2): x25 and counting: [MheTravel] 'RT_Full(Clone)' battery trip: did not arrive (status PathComplete) from (9.74, 1.11, 54.53) to (-0.71, 1.20, 53.61); start on mesh: True, a static query says PathComplete, agent.CalculatePath says True/PathComplete, agent pos (9.74, 1.17, 54.53), destination (-0.71, 1.20, 53.61), agent on mesh: True enabled: True.
- **WARN** (day 2): [OrderSelectionTaskDriver] 'Employee_Mary Lopez' made no progress on order OG2373 for 10 game minutes - handing the task back to the queue.
- **WARN** (day 2): [OrderSelectionTaskDriver] 'Employee_Deborah Smith' made no progress on order OG2373 for 10 game minutes - handing the task back to the queue.
- **REPEATING** (day 2): x25 and counting: [MheTravel] 'PltJack_FULL(Clone)' bay 02-03 (aisle circuit 10/13): stalled 15 s, 26.6 m short of (-13.96, 1.18, 42.45) - giving the leg up. [vel 2.50, want 2.50, stopped False, prio 44, r 0.90] near: agent Employee_Kimberly Taylor(off) 0.0m r0.25; agent Employee_Melissa Bennett(on) 1.2m r0.25;
- **REPEATING** (day 2): x25 and counting: [MheTravel] 'PltJack_FULL(Clone)' bay 02-03 (aisle circuit 10/13): did not arrive (status PathComplete) from (9.74, 1.11, 54.48) to (-13.96, 1.18, 42.45); start on mesh: True, a static query says PathComplete, agent.CalculatePath says True/PathComplete, agent pos (9.74, 1.17, 54.48), destination (-13.96, 1.18, 42.45), agent on mesh: True enabled: True.
- **REPEATING** (day 2): x25 and counting: [AisleFlow] 'Employee_Kimberly Taylor': could not finish circuit point 12/13 for 'bay 02-03' - carrying on.
- **WARN** (day 2): [OrderSelectionTaskDriver] 'Employee_Kimberly Taylor' made no progress on order OG2373 for 10 game minutes - handing the task back to the queue.
- **WARN** (day 2): [OrderSelectionTaskDriver] 'Employee_Mary Lopez': could not reach the mouth of lane 1A (try 1/4) - waiting, then trying again.
- **WARN** (day 2): [OrderSelectionTaskDriver] 'Employee_Melissa Bennett' made no progress on order OG2373 for 10 game minutes - handing the task back to the queue.
- **WARN** (day 2): [ReceiverReceivingWorkflow] Arrival callback fired for pallet a3b4fec8-fbda-4167-ab59-886a285b4475 but the employee is 26.5m away (max 4.5m) — refusing to start receiving.
- **DOOR-DEADLOCK** (day 3): OG2373 is Staged but door 1's truck has waited 90 min with no one loading it. | lane 1A: 
- **WARN** (day 3): [OrderSelectionTaskDriver] 'Employee_Kimberly Taylor' made no progress on order OG3379 for 10 game minutes - staging the 3 case(s) picked and freeing the rest.
- **VEHICLE-STATIONARY** (day 3): PltJack_FULL(Clone) has a driver, hasn't moved in 180s while 3 task(s) it could take wait
- **WARN** (day 3): [AisleFlow] 'Employee_Kimberly Taylor': could not reach the aisle entry for 'bay 01-04' - trying the direct route.
- **WARN** (day 3): [ReceiverReceivingWorkflow] Arrival callback fired for pallet 7f2f7edd-9101-43dd-8c72-175b177a518a but the employee is 17.1m away (max 4.5m) — refusing to start receiving.
- **WARN** (day 3): [OrderSelectionTaskDriver] 'Employee_Kimberly Taylor': could not reach the mouth of lane 3A (try 1/4) - waiting, then trying again.
- **WARN** (day 3): [InventoryService] Lane 3A claim by pallet jack PltJack_FULL(Clone) (WorkerNew, staging) was held for over 120s - treating it as leaked.
- **WARN** (day 3): [OrderSelectionTaskDriver] 'Employee_Deborah Smith' made no progress on order OG3379 for 10 game minutes - staging the 3 case(s) picked and freeing the rest.
- **WARN** (day 3): [OrderSelectionTaskDriver] 'Employee_Mary Lopez' made no progress on order OG3379 for 10 game minutes - staging the 3 case(s) picked and freeing the rest.
- **WARN** (day 3): [OrderSelectionTaskDriver] 'Employee_Melissa Bennett' made no progress on order OG3379 for 10 game minutes - staging the 3 case(s) picked and freeing the rest.
- **DOOR-DEADLOCK** (day 3): OG3374 is Staged but door 1's truck has waited 90 min with no one loading it. | lane 1A: lane 1B: 
- **REPEATING** (day 3): x25 and counting: [MheTravel] 'PltJack_FULL(Clone)' chep stack (empty pallets): stalled 15 s, 6.8 m short of (3.41, 1.20, 52.11) - giving the leg up. [vel 0.60, want 0.60, stopped False, prio 56, r 0.90] near: agent Employee_Melissa Bennett(off) 0.0m r0.25;
- **REPEATING** (day 3): x25 and counting: [MheTravel] 'PltJack_FULL(Clone)' chep stack (empty pallets): did not arrive (status PathComplete) from (9.83, 1.11, 54.49) to (3.41, 1.20, 52.11); start on mesh: True, a static query says PathComplete, agent.CalculatePath says True/PathComplete, agent pos (9.83, 1.17, 54.49), destination (3.41, 1.20, 52.11), agent on mesh: True enabled: True.

## Bot actions (first 400)
- d1 signed recurring Contract_Starter
- d1 gave 50 item(s) a pick face
- d1 PO IG1673 Fairweather Trading Co.: 11 plt $7,657
- d1 placed parked Inbound Fairweather Trading Co. day 1 block 18 door 1
- d1 PO IG1674 Anchor Point Foods: 9 plt $5,581
- d1 placed parked Inbound Anchor Point Foods day 1 block 19 door 2
- d1 PO IG1675 Homestead Market Co.: 5 plt $4,868
- d1 placed parked Inbound Homestead Market Co. day 1 block 20 door 3
- d1 PO IG1676 Golden Grove Gourmet: 5 plt $9,480
- d1 topped Golden Grove Gourmet up to its 240-case minimum (240 cs)
- d1 signed bulk BULK_Honest Harvest Rice_D1_0
- d1 placed parked Inbound Golden Grove Gourmet day 1 block 21 door 4
- d1 PO IG1677 Fairweather Trading Co.: 13 plt $9,367
- d1 placed parked Inbound Fairweather Trading Co. day 1 block 23 door 5
- d1 PO IG1678 Coastal Cargo Exchange: 5 plt $5,148
- d1 topped Coastal Cargo Exchange up to its 240-case minimum (252 cs)
- d1 placed parked Inbound Coastal Cargo Exchange day 1 block 24 door 3
- d1 PO IG1679 Ambrose Fine Foods: 6 plt $14,520
- d1 placed parked Inbound Ambrose Fine Foods day 1 block 25 door 1
- d1 PO IG1680 Backdoor Bill's Overstock: 3 plt $2,764
- d1 placed parked Inbound Backdoor Bill's Overstock day 1 block 27 door 2
- d1 PO IG1681 Blue Ridge Provisions: 3 plt $3,825
- d1 placed parked Inbound Blue Ridge Provisions day 1 block 28 door 3
- d1 PO IG1682 Bulk Basin Foods: 14 plt $6,319
- d1 placed parked Inbound Bulk Basin Foods day 1 block 29 door 1
- d1 PO IG1683 Coastal Cargo Exchange: 7 plt $14,000
- d1 placed parked Inbound Coastal Cargo Exchange day 1 block 31 door 2
- d1 booked Honest Harvest Rice day 2 block 2 door 2 (pallet-only, 18 pallet pick(s) / 4 reach truck(s): stock ready hour 22 + 2.0h of work)
- d1 released 1 order(s): OG2375 (trailer 4.0 h away; 2.0 h work + 2 h)
- d2 released 1 order(s): OG2373 (trailer 7.0 h away; 5.5 h work + 2 h)
- d2 signed bulk BULK_Twisted Twine Pasta_D2_0
- d2 PO IG2684 Coastal Cargo Exchange: 7 plt $4,284
- d2 topped Coastal Cargo Exchange up to its 240-case minimum (252 cs)
- d2 placed parked Inbound Coastal Cargo Exchange day 2 block 34 door 2
- d2 booked Twisted Twine Pasta day 3 block 2 door 2 (pallet-only, 4 pallet pick(s) / 4 reach truck(s): stock ready hour 47 + 1.5h of work)
- d2 PO IG2685 Homestead Market Co.: 1 plt $1,748
- d2 placed parked Inbound Homestead Market Co. day 2 block 36 door 3
- d2 PO IG2686 Backdoor Bill's Overstock: 4 plt $4,308
- d2 placed parked Inbound Backdoor Bill's Overstock day 2 block 37 door 3
- d2 PO IG2687 Fairweather Trading Co.: 7 plt $5,918
- d2 topped Fairweather Trading Co. up to its 240-case minimum (242 cs)
- d2 signed recurring Contract_HighVolume
- d2 placed parked Inbound Fairweather Trading Co. day 2 block 38 door 4
- d2 PO IG2688 Bulk Basin Foods: 5 plt $2,073
- d2 placed parked Inbound Bulk Basin Foods day 2 block 39 door 1
- d2 PO IG2689 Coastal Cargo Exchange: 4 plt $5,912
- d2 topped Coastal Cargo Exchange up to its 240-case minimum (264 cs)
- d2 placed parked Inbound Coastal Cargo Exchange day 2 block 41 door 2
- d2 PO IG2690 Golden Grove Gourmet: 7 plt $12,840
- d2 topped Golden Grove Gourmet up to its 240-case minimum (240 cs)
- d2 placed parked Inbound Golden Grove Gourmet day 2 block 42 door 3
- d2 PO IG2691 Bulk Basin Foods: 3 plt $1,600
- d2 placed parked Inbound Bulk Basin Foods day 2 block 43 door 1
- d2 released 1 order(s): OG5376 (trailer 3.5 h away; 1.5 h work + 2 h)
- d2 PO IG2692 Blue Ridge Provisions: 3 plt $3,570
- d2 placed parked Inbound Blue Ridge Provisions day 2 block 45 door 1
- d2 PO IG2693 Fairweather Trading Co.: 11 plt $5,088
- d2 topped Fairweather Trading Co. up to its 240-case minimum (256 cs)
- d2 placed parked Inbound Fairweather Trading Co. day 3 block 0 door 1
- d2 PO IG2694 Anchor Point Foods: 1 plt $720
- d2 placed parked Inbound Anchor Point Foods day 2 block 47 door 1
- d2 PO IG2695 Homestead Market Co.: 1 plt $1,040
- d3 placed parked Inbound Homestead Market Co. day 3 block 1 door 2
- d3 PO IG3696 Ambrose Fine Foods: 4 plt $14,160
- d3 topped Ambrose Fine Foods up to its 240-case minimum (240 cs)
- d3 placed parked Inbound Ambrose Fine Foods day 3 block 2 door 3
- d3 PO IG3697 Bulk Basin Foods: 1 plt $630
- d3 placed parked Inbound Bulk Basin Foods day 3 block 3 door 4
- d3 PO IG3698 Backdoor Bill's Overstock: 1 plt $256
- d3 placed parked Inbound Backdoor Bill's Overstock day 3 block 5 door 2
- d3 released 1 order(s): OG3379 (trailer 7.0 h away; 5.1 h work + 2 h)
- d3 released 1 order(s): OG3374 (trailer 7.5 h away; 8.6 h work + 2 h)
- d3 signed bulk BULK_Crunch-Time Cereals_D3_0
- d3 PO IG3699 Bulk Basin Foods: 7 plt $2,800
- d3 placed parked Inbound Bulk Basin Foods day 3 block 24 door 1
- d3 PO IG3700 Fairweather Trading Co.: 8 plt $4,352
- d3 topped Fairweather Trading Co. up to its 240-case minimum (256 cs)
- d3 placed parked Inbound Fairweather Trading Co. day 3 block 25 door 2
- d3 booked Crunch-Time Cereals day 4 block 4 door 4 (case-pick, 1 picklist(s) / 5 selector(s), 11 pallet pick(s) / 4 reach truck(s): stock ready hour 67 + 6.5h of work)
- d3 PO IG3701 Bulk Basin Foods: 1 plt $480
- d3 placed parked Inbound Bulk Basin Foods day 3 block 37 door 2
- d3 released 1 order(s): OG6381 (trailer 4.0 h away; 2.3 h work + 2 h)
