# Playtest block 10 — days 4–7

## Score: **63.6 (-6.3)** / 100

| Component | Weight | This block |
|---|---|---|
| On-time (out 59% over 70 plt, 9 shipped, 4 fined | in 96%, 25 of 26 POs at a door on time) | 10% | 77.3 (-16.4) |
| Fill rate | 10% | 94.9 (-3.3) |
| Throughput (64 plt vs target 36) | 10% | 100.0 (0.0) |
| Revenue ($179,829) | not scored | 100.0 (0.0) |
| Net Profit (+106,586) | 10% | 100.0 (0.0) |
| Cash health (floor $15,000) | 0% | 100.0 (0.0) |
| Reliability (bugs) | 50% | 32.8 (-8.6) |
| Reputation (164 to 268) | 10% | 100.0 (0.0) |

Orders shipped **9**, late/fined **4**, pallets shipped **64**. Cash $122,950 → $218,176 (+95,226). Stock at cost $62,109 → $73,469 (offsets stock bought in Net Profit).
Bot did: 1 contracts signed, 27 dock bookings, 9 orders released, 26 POs, 0 rush POs.

## Where the money went

Income **$179,829**. Expenses **$84,603** (stock bought shows as Inventory). Loan principal repaid **$0** (debt, not an expense).

| Income | $ |
|---|---|
| Case Pick | 174,707 |
| Handling | 5,122 |

| Expense | $ |
|---|---|
| Inventory | 70,004 |
| Fines | 4,995 |
| Wages | 3,456 |
| Maintenance | 3,320 |
| Groundskeeping | 1,268 |
| Lease / Mortgage | 1,056 |
| Transportation | 396 |
| Pallet Lease and Repair | 72 |
| Loss Prevention | 36 |

## Late orders - state when it came due
- 1 x never released
- 1 x staged but no trailer loaded it
- 1 x inbound PO got a door late
- 1 x loaded but the truck had not left

- day 5: OG4142 (Odd-Shape Orchards) was never released to the floor. Fined $600. Lines 1, 109 cs, released=False.
- day 5: OG5058 (Sneaky Pete's Seafood) was staged but no trailer loaded it (door 1). Fined $2,034. Lines 22, 454 cs, released=True.
- day 6: IG6055: inbound PO got a door late (148 min past its due time).
- day 6: OG6144 (Barnacle Bill's Bait & Bite) was loaded but the truck had not left. Fined $2,361. Lines 20, 497 cs, released=True.

## Change since last block
- Fixed / no longer seen: **5**
  - WARN|[OrderSelectionTaskDriver] 'Employee_Jonathan King': could not reach the mouth of lane #A (try #/#) - waiting, then trying again.
  - VEHICLE-STATIONARY|PltJack_FULL(Clone) has a driver, hasn't moved in #s while # task(s) it could take wait
  - WARN|[OrderSelectionTaskDriver] 'Employee_Jonathan King': could not reach the mouth of lane #B (try #/#) - waiting, then trying again.
  - WARN|[InventoryService] Lane #B claim by pallet jack PltJack_FULL(Clone) (WorkerNew, staging) was held for over #s - treating it as leaked.
  - WARN|[OrderSelectionTaskDriver] 'Employee_Alice Beard': could not reach the mouth of lane #B (try #/#) - waiting, then trying again.
- New this block: **7**
  - DOOR-DEADLOCK|OG# is Staged but door #'s truck has waited # min with no one loading it. | lane #A: lane #B: 
  - WARN|[OrderSelectionTaskDriver] 'Employee_Alice Beard' made no progress on order OG# for # game minutes - handing the task back to the queue.
  - WARN|[OrderSelectionTaskDriver] 'Employee_Jonathan King' made no progress on order OG# for # game minutes - staging the # case(s) picked and freeing the rest.
  - WARN|[AisleFlow] 'Employee_Evelyn Garcia': could not reach the aisle entry for 'bay ## (aisle circuit #/#)' - trying the direct route.
  - REPEATING|x# and counting: Parameter 'IsWaving' does not exist.
  - WARN|[OrderSelectionTaskDriver] 'Employee_Evelyn Garcia': could not reach the mouth of lane #B (try #/#) - waiting, then trying again.
  - WARN|[AisleFlow] 'Employee_Alice Beard': could not reach the aisle entry for 'bay ## (aisle circuit #/#)' - trying the direct route.

## Bugs found (13 distinct, 18 incidents)

| Incidents | Bug |
|---|---|
| 2 | DOOR-DEADLOCK — OG# is Staged but door #'s truck has waited # min with no one loading it.  —  lane #A: lane #B:  |
| 3 | WARN — [OrderSelectionTaskDriver] 'Employee_Alice Beard' made no progress on order OG# for # game minutes - handing the task back to the queue. |
| 2 | WARN — [OrderSelectionTaskDriver] 'Employee_Jonathan King' made no progress on order OG# for # game minutes - staging the # case(s) picked and freeing the rest. |
| 2 | WARN — [AisleFlow] 'Employee_Evelyn Garcia': could not reach the aisle entry for 'bay ## (aisle circuit #/#)' - trying the direct route. |
| 1 | REPEATING — x# and counting: Parameter 'IsWaving' does not exist. |
| 1 | WARN — [OrderSelectionTaskDriver] 'Employee_Evelyn Garcia': could not reach the mouth of lane #B (try #/#) - waiting, then trying again. |
| 1 | WARN — [OrderSelectionTaskDriver] 'Employee_Evelyn Garcia' made no progress on order OG# for # game minutes - staging the # case(s) picked and freeing the rest. |
| 1 | WARN — [OrderSelectionTaskDriver] 'Employee_Jonathan King' made no progress on order OG# for # game minutes - handing the task back to the queue. |
| 1 | WARN — [AisleFlow] 'Employee_Alice Beard': could not reach the aisle entry for 'bay ## (aisle circuit #/#)' - trying the direct route. |
| 1 | WARN — [OrderSelectionTaskDriver] 'Employee_Evelyn Garcia': could not reach the mouth of lane #A (try #/#) - waiting, then trying again. |
| 1 | WARN — [InventoryService] Lane #A claim by pallet jack PltJack_FULL(Clone) (WorkerNew, staging) was held for over #s - treating it as leaked. |
| 1 | WARN — [OrderSelectionTaskDriver] 'Employee_Evelyn Garcia' made no progress on order OG# for # game minutes - handing the task back to the queue. |
| 1 | WARN — [OrderSelectionTaskDriver] 'Employee_Alice Beard' made no progress on order OG# for # game minutes - staging the # case(s) picked and freeing the rest. |

## Present when the block started (1, not in the score, but they DO count against the step 1 gate)

_Leftovers from the loaded save, seen in the first 15 game minutes. Real save/load bugs: kept out of the score so blocks stay comparable, but a save that loads with them fails the gate until they are fixed._

- WARN: [AiNavigation] Employee_Jonathan King cannot reach task position at (-19.59, 1.11, 54.09) (path invalid) — abandoning the walk and handing the task back.

## First sightings (with stack traces)

- **WARN** (day 4): [OrderSelectionTaskDriver] 'Employee_Jonathan King' made no progress on order OG4051 for 10 game minutes - staging the 9 case(s) picked and freeing the rest.
- **WARN** (day 4): [OrderSelectionTaskDriver] 'Employee_Evelyn Garcia': could not reach the mouth of lane 2B (try 1/4) - waiting, then trying again.
- **WARN** (day 4): [OrderSelectionTaskDriver] 'Employee_Evelyn Garcia' made no progress on order OG4050 for 10 game minutes - staging the 9 case(s) picked and freeing the rest.
- **WARN** (day 4): [OrderSelectionTaskDriver] 'Employee_Alice Beard' made no progress on order OG4050 for 10 game minutes - handing the task back to the queue.
- **WARN** (day 5): [OrderSelectionTaskDriver] 'Employee_Jonathan King' made no progress on order OG4142 for 10 game minutes - handing the task back to the queue.
- **WARN** (day 5): [AisleFlow] 'Employee_Evelyn Garcia': could not reach the aisle entry for 'bay 02-06 (aisle circuit 3/3)' - trying the direct route.
- **WARN** (day 5): [AisleFlow] 'Employee_Alice Beard': could not reach the aisle entry for 'bay 02-01 (aisle circuit 4/6)' - trying the direct route.
- **DOOR-DEADLOCK** (day 5): OG5058 is Staged but door 1's truck has waited 90 min with no one loading it. | lane 1A: lane 1B: 
- **WARN** (day 6): [OrderSelectionTaskDriver] 'Employee_Evelyn Garcia': could not reach the mouth of lane 2A (try 1/4) - waiting, then trying again.
- **WARN** (day 6): [InventoryService] Lane 2A claim by pallet jack PltJack_FULL(Clone) (WorkerNew, staging) was held for over 120s - treating it as leaked.
- **REPEATING** (day 6): x25 and counting: Parameter 'IsWaving' does not exist.
- **WARN** (day 6): [OrderSelectionTaskDriver] 'Employee_Evelyn Garcia' made no progress on order OG6144 for 10 game minutes - handing the task back to the queue.
- **WARN** (day 6): [OrderSelectionTaskDriver] 'Employee_Alice Beard' made no progress on order OG6143 for 10 game minutes - staging the 37 case(s) picked and freeing the rest.

## Bot actions (first 400)
- d4 gave 13 item(s) a pick face
- d4 PO IG4038 Bulk Basin Foods: 1 plt $576
- d4 placed parked Inbound Bulk Basin Foods day 4 block 2 door 1
- d4 PO IG4039 Blue Ridge Provisions: 4 plt $5,041
- d4 placed parked Inbound Blue Ridge Provisions day 4 block 3 door 1
- d4 PO IG4040 Homestead Market Co.: 1 plt $540
- d4 placed parked Inbound Homestead Market Co. day 4 block 4 door 2
- d4 PO IG4041 Anchor Point Foods: 1 plt $816
- d4 placed parked Inbound Anchor Point Foods day 4 block 5 door 2
- d4 PO IG4042 Homestead Market Co.: 1 plt $576
- d4 placed parked Inbound Homestead Market Co. day 4 block 7 door 1
- d4 released 2 order(s): OG4051 (trailer 5.5 h away; 3.5 h work + 2 h); OG4055 (trailer 6.0 h away; 4.4 h work + 2 h)
- d4 released 1 order(s): OG4050 (trailer 5.0 h away; 7.1 h work + 2 h)
- d4 signed bulk BULK_Odd-Shape Orchards_D4_0
- d4 PO IG4043 Bulk Basin Foods: 3 plt $1,920
- d4 placed parked Inbound Bulk Basin Foods day 4 block 43 door 1
- d4 booked Odd-Shape Orchards day 5 block 8 door 1 (case-pick, 1 picklist(s) / 4 selector(s), 3 pallet pick(s) / 2 reach truck(s): stock ready hour 98 + 1.9h of work)
- d4 PO IG4044 Bulk Basin Foods: 1 plt $200
- d4 placed parked Inbound Bulk Basin Foods day 4 block 43 door 2
- d4 PO IG4045 Homestead Market Co.: 1 plt $1,920
- d4 placed parked Inbound Homestead Market Co. day 4 block 44 door 2
- d5 PO IG5046 Coastal Cargo Exchange: 5 plt $5,628
- d5 placed parked Inbound Coastal Cargo Exchange day 5 block 2 door 1
- d5 released 1 order(s): OG4142 (trailer 3.5 h away; 1.9 h work + 2 h)
- d5 PO IG5047 Bulk Basin Foods: 1 plt $520
- d5 placed parked Inbound Bulk Basin Foods day 5 block 3 door 2
- d5 PO IG5048 Blue Ridge Provisions: 2 plt $3,306
- d5 placed parked Inbound Blue Ridge Provisions day 5 block 4 door 2
- d5 released 1 order(s): OG5057 (trailer 5.0 h away; 3.3 h work + 2 h)
- d5 released 1 order(s): OG5058 (trailer 5.5 h away; 7.1 h work + 2 h)
- d5 PO IG5049 Fairweather Trading Co.: 7 plt $6,040
- d5 placed parked Inbound Fairweather Trading Co. day 5 block 34 door 2
- d5 PO IG5050 Bulk Basin Foods: 1 plt $640
- d5 placed parked Inbound Bulk Basin Foods day 5 block 39 door 2
- d5 PO IG5051 Blue Ridge Provisions: 2 plt $3,899
- d5 placed parked Inbound Blue Ridge Provisions day 5 block 40 door 2
- d5 PO IG5052 Homestead Market Co.: 1 plt $1,672
- d5 placed parked Inbound Homestead Market Co. day 5 block 41 door 1
- d6 PO IG6053 Bulk Basin Foods: 6 plt $2,473
- d6 placed parked Inbound Bulk Basin Foods day 6 block 2 door 1
- d6 PO IG6054 Anchor Point Foods: 1 plt $476
- d6 placed parked Inbound Anchor Point Foods day 6 block 3 door 2
- d6 released 1 order(s): OG6144 (trailer 5.0 h away; 3.3 h work + 2 h)
- d6 released 2 order(s): OG6143 (trailer 5.5 h away; 7.1 h work + 2 h); OG6145 (trailer 4.5 h away; 6.8 h work + 2 h)
- d6 PO IG6055 Bulk Basin Foods: 1 plt $416
- d6 placed parked Inbound Bulk Basin Foods day 6 block 30 door 1
- d6 PO IG6056 Blue Ridge Provisions: 3 plt $2,460
- d6 placed parked Inbound Blue Ridge Provisions day 6 block 39 door 2
- d6 PO IG6057 Homestead Market Co.: 3 plt $1,851
- d6 placed parked Inbound Homestead Market Co. day 6 block 41 door 1
- d6 PO IG6058 Golden Grove Gourmet: 8 plt $15,125
- d6 placed parked Inbound Golden Grove Gourmet day 6 block 41 door 2
- d6 PO IG6059 Backdoor Bill's Overstock: 2 plt $544
- d6 placed parked Inbound Backdoor Bill's Overstock day 6 block 43 door 1
- d6 PO IG6060 Bulk Basin Foods: 9 plt $4,247
- d6 placed parked Inbound Bulk Basin Foods day 7 block 0 door 1
- d6 PO IG6061 Homestead Market Co.: 1 plt $1,760
- d6 placed parked Inbound Homestead Market Co. day 6 block 45 door 1
- d6 PO IG6062 Anchor Point Foods: 3 plt $2,108
- d6 placed parked Inbound Anchor Point Foods day 6 block 46 door 1
- d6 PO IG6063 Blue Ridge Provisions: 4 plt $5,250
- d6 placed parked Inbound Blue Ridge Provisions day 7 block 0 door 2
