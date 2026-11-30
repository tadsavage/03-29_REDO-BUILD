# Playtest block 8 — days 4–7

## Score: **74.5 (+7.1)** / 100

| Component | Weight | This block |
|---|---|---|
| On-time (out 92% over 85 plt, 10 shipped, 3 fined | in 100%, 28 of 28 POs at a door on time) | 10% | 95.9 (+12.2) |
| Fill rate | 10% | 87.9 (+5.1) |
| Throughput (85 plt vs target 36) | 10% | 100.0 (0.0) |
| Revenue ($242,366) | not scored | 100.0 (0.0) |
| Net Profit (+148,315) | 10% | 100.0 (0.0) |
| Cash health (floor $15,000) | 0% | 100.0 (0.0) |
| Reliability (bugs) | 50% | 52.2 (+10.8) |
| Reputation (164 to 254) | 10% | 100.0 (0.0) |

Orders shipped **10**, late/fined **3**, pallets shipped **85**. Cash $122,950 → $266,253 (+143,303). Stock at cost $62,109 → $67,121 (offsets stock bought in Net Profit).
Bot did: 3 contracts signed, 29 dock bookings, 9 orders released, 28 POs, 0 rush POs.

## Where the money went

Income **$242,366**. Expenses **$99,063** (stock bought shows as Inventory). Loan principal repaid **$0** (debt, not an expense).

| Income | $ |
|---|---|
| Case Pick | 235,525 |
| Handling | 6,841 |

| Expense | $ |
|---|---|
| Inventory | 81,361 |
| Fines | 8,098 |
| Wages | 3,456 |
| Maintenance | 3,320 |
| Groundskeeping | 1,268 |
| Lease / Mortgage | 1,056 |
| Transportation | 396 |
| Pallet Lease and Repair | 72 |
| Loss Prevention | 36 |

## Late orders - state when it came due
- 1 x loaded but the truck had not left
- 1 x never released

- day 4: OG4055 (Barnacle Bill's Bait & Bite) was loaded but the truck had not left. Fined $2,645. Lines 28, 631 cs, released=True.
- day 5: OG4122 (Grizzly Ridge Jerky) was never released to the floor. Fined $5,453. Lines 3, 637 cs, released=False.

## Change since last block
- Fixed / no longer seen: **8**
  - EXCEPTION|MissingReferenceException: The object of type 'UnityEngine.Transform' has been destroyed but you are still trying to access it.
  - VEHICLE-STATIONARY|RT_Full(Clone) has a driver, hasn't moved in #s while # task(s) it could take wait
  - WARN|[OrderSelectionTaskDriver] 'Employee_Alice Beard' made no progress on order OG# for # game minutes - staging the # case(s) picked and freeing the rest.
  - WARN|[OrderSelectionTaskDriver] 'Employee_Jonathan King': could not reach the mouth of lane #C (try #/#) - waiting, then trying again.
  - WARN|[InventoryService] Lane #C claim by pallet jack PltJack_FULL(Clone) (WorkerNew, staging) was held for over #s - treating it as leaked.
  - WARN|[OrderSelectionTaskDriver] 'Employee_Evelyn Garcia' made no progress on order OG# for # game minutes - staging the # case(s) picked and freeing the rest.
  - WARN|[InventoryService] Lane #B claim by pallet jack PltJack_FULL(Clone) (WorkerNew, staging) was held for over #s - treating it as leaked.
  - WARN|[InventoryService] Lane #B claim by reach truck RT_Full(Clone) (Hannah Finch, PalletPick) was held for over #s - treating it as leaked.
- New this block: **5**
  - ORPHAN-OUTBOUND| #B# (order ##ab#ece-a#-# gone)
  - WARN|[OrderSelectionTaskDriver] 'Employee_Evelyn Garcia' made no progress on order OG# for # game minutes - handing the task back to the queue.
  - WARN|[OrderSelectionTaskDriver] 'Employee_Jonathan King': could not reach the mouth of lane #A (try #/#) - waiting, then trying again.
  - WARN|[OrderSelectionTaskDriver] 'Employee_Evelyn Garcia': could not reach the mouth of lane #A (try #/#) - waiting, then trying again.
  - WARN|[OrderService] Order OG# closed with a STAGED pallet (# cs) that never made the trailer - not billed, returning it to stock.

## Bugs found (9 distinct, 10 incidents)

| Incidents | Bug |
|---|---|
| 2 | WARN — [OrderSelectionTaskDriver] 'Employee_Jonathan King' made no progress on order OG# for # game minutes - staging the # case(s) picked and freeing the rest. |
| 1 | ORPHAN-OUTBOUND —  #B# (order ##ab#ece-a#-# gone) |
| 1 | WARN — [OrderSelectionTaskDriver] 'Employee_Alice Beard': could not reach the mouth of lane #B (try #/#) - waiting, then trying again. |
| 1 | WARN — [OrderSelectionTaskDriver] 'Employee_Evelyn Garcia' made no progress on order OG# for # game minutes - handing the task back to the queue. |
| 1 | WARN — [OrderSelectionTaskDriver] 'Employee_Jonathan King': could not reach the mouth of lane #A (try #/#) - waiting, then trying again. |
| 1 | WARN — [OrderSelectionTaskDriver] 'Employee_Alice Beard' made no progress on order OG# for # game minutes - handing the task back to the queue. |
| 1 | WARN — [OrderSelectionTaskDriver] 'Employee_Evelyn Garcia': could not reach the mouth of lane #A (try #/#) - waiting, then trying again. |
| 1 | WARN — [OrderService] Order OG# closed with a STAGED pallet (# cs) that never made the trailer - not billed, returning it to stock. |
| 1 | WARN — [OrderSelectionTaskDriver] 'Employee_Jonathan King' made no progress on order OG# for # game minutes - handing the task back to the queue. |

## Present when the block started (1, not in the score, but they DO count against the step 1 gate)

_Leftovers from the loaded save, seen in the first 15 game minutes. Real save/load bugs: kept out of the score so blocks stay comparable, but a save that loads with them fails the gate until they are fixed._

- WARN: [AiNavigation] Employee_Jonathan King cannot reach task position at (-19.59, 1.11, 54.09) (path invalid) — abandoning the walk and handing the task back.

## First sightings (with stack traces)

- **WARN** (day 4): [OrderSelectionTaskDriver] 'Employee_Jonathan King' made no progress on order OG4051 for 10 game minutes - staging the 15 case(s) picked and freeing the rest.
- **WARN** (day 4): [OrderSelectionTaskDriver] 'Employee_Alice Beard': could not reach the mouth of lane 2B (try 1/4) - waiting, then trying again.
- **WARN** (day 4): [OrderSelectionTaskDriver] 'Employee_Evelyn Garcia' made no progress on order OG4050 for 10 game minutes - handing the task back to the queue.
- **WARN** (day 4): [OrderSelectionTaskDriver] 'Employee_Jonathan King': could not reach the mouth of lane 2A (try 1/4) - waiting, then trying again.
- **WARN** (day 4): [OrderSelectionTaskDriver] 'Employee_Alice Beard' made no progress on order OG4050 for 10 game minutes - handing the task back to the queue.
- **WARN** (day 5): [OrderSelectionTaskDriver] 'Employee_Evelyn Garcia': could not reach the mouth of lane 2A (try 1/4) - waiting, then trying again.
- **WARN** (day 6): [OrderService] Order OG8126 closed with a STAGED pallet (117 cs) that never made the trailer - not billed, returning it to stock.
- **ORPHAN-OUTBOUND** (day 6): ORPHAN-OUTBOUND 1B-5 (order 059f5426-02ab-4ece-a942-fc55111e9448 gone)
- **WARN** (day 6): [OrderSelectionTaskDriver] 'Employee_Jonathan King' made no progress on order OG6123 for 10 game minutes - handing the task back to the queue.

## Bot actions (first 400)
- d4 gave 13 item(s) a pick face
- d4 PO IG4956 Bulk Basin Foods: 1 plt $576
- d4 placed parked Inbound Bulk Basin Foods day 4 block 2 door 1
- d4 PO IG4957 Blue Ridge Provisions: 4 plt $5,041
- d4 placed parked Inbound Blue Ridge Provisions day 4 block 3 door 1
- d4 PO IG4958 Homestead Market Co.: 1 plt $540
- d4 placed parked Inbound Homestead Market Co. day 4 block 4 door 2
- d4 PO IG4959 Anchor Point Foods: 1 plt $816
- d4 placed parked Inbound Anchor Point Foods day 4 block 5 door 2
- d4 PO IG4960 Homestead Market Co.: 1 plt $576
- d4 placed parked Inbound Homestead Market Co. day 4 block 7 door 1
- d4 released 2 order(s): OG4051 (trailer 5.5 h away; 3.5 h work + 2 h); OG4055 (trailer 6.0 h away; 4.4 h work + 2 h)
- d4 released 1 order(s): OG4050 (trailer 5.0 h away; 7.0 h work + 2 h)
- d4 PO IG4961 Anchor Point Foods: 1 plt $504
- d4 placed parked Inbound Anchor Point Foods day 4 block 28 door 1
- d4 signed bulk BULK_Grizzly Ridge Jerky_D4_0
- d4 PO IG4962 Fairweather Trading Co.: 10 plt $10,122
- d4 placed parked Inbound Fairweather Trading Co. day 5 block 0 door 1
- d4 PO IG4963 Anchor Point Foods: 6 plt $4,224
- d4 placed parked Inbound Anchor Point Foods day 4 block 43 door 1
- d4 PO IG4964 Anchor Point Foods: 2 plt $1,440
- d4 placed parked Inbound Anchor Point Foods day 4 block 43 door 2
- d4 PO IG4965 Bulk Basin Foods: 1 plt $700
- d4 placed parked Inbound Bulk Basin Foods day 4 block 45 door 2
- d4 PO IG4966 Homestead Market Co.: 1 plt $1,920
- d4 placed parked Inbound Homestead Market Co. day 4 block 46 door 2
- d5 PO IG5967 Blue Ridge Provisions: 5 plt $8,674
- d5 placed parked Inbound Blue Ridge Provisions day 5 block 2 door 2
- d5 PO IG5968 Homestead Market Co.: 1 plt $1,040
- d5 placed parked Inbound Homestead Market Co. day 5 block 6 door 2
- d5 PO IG5969 Bulk Basin Foods: 2 plt $640
- d5 placed parked Inbound Bulk Basin Foods day 5 block 7 door 1
- d5 PO IG5970 Anchor Point Foods: 1 plt $520
- d5 placed parked Inbound Anchor Point Foods day 5 block 7 door 2
- d5 signed bulk BULK_Honest Harvest Rice_D5_0
- d5 released 1 order(s): OG5057 (trailer 5.0 h away; 3.3 h work + 2 h)
- d5 PO IG5971 Fairweather Trading Co.: 9 plt $11,028
- d5 placed parked Inbound Fairweather Trading Co. day 5 block 24 door 1
- d5 released 1 order(s): OG5058 (trailer 5.5 h away; 7.1 h work + 2 h)
- d5 PO IG5972 Bulk Basin Foods: 6 plt $2,400
- d5 placed parked Inbound Bulk Basin Foods day 5 block 25 door 2
- d5 PO IG5973 Blue Ridge Provisions: 6 plt $14,742
- d5 placed parked Inbound Blue Ridge Provisions day 5 block 30 door 1
- d5 booked Honest Harvest Rice day 6 block 0 door 1 (case-pick, 1 picklist(s) / 4 selector(s), 17 pallet pick(s) / 2 reach truck(s): stock ready hour 110 + 4.7h of work)
- d5 released 1 order(s): OG8126 (trailer 5.0 h away; 3.2 h work + 2 h)
- d5 PO IG5974 Bulk Basin Foods: 1 plt $400
- d5 placed parked Inbound Bulk Basin Foods day 5 block 42 door 1
- d5 PO IG5975 Blue Ridge Provisions: 2 plt $4,550
- d5 placed parked Inbound Blue Ridge Provisions day 5 block 44 door 1
- d6 PO IG6976 Homestead Market Co.: 1 plt $1,000
- d6 placed parked Inbound Homestead Market Co. day 6 block 2 door 1
- d6 released 1 order(s): OG6123 (trailer 6.5 h away; 4.7 h work + 2 h)
- d6 released 2 order(s): OG6124 (trailer 5.0 h away; 6.2 h work + 2 h); OG6125 (trailer 6.0 h away; 6.4 h work + 2 h)
- d6 PO IG6977 Homestead Market Co.: 1 plt $1,672
- d6 placed parked Inbound Homestead Market Co. day 6 block 41 door 1
- d6 signed bulk BULK_The Daily Grind Tofu_D6_0
- d6 PO IG6978 Anchor Point Foods: 5 plt $2,716
- d6 placed parked Inbound Anchor Point Foods day 6 block 42 door 1
- d6 PO IG6979 Blue Ridge Provisions: 3 plt $2,248
- d6 placed parked Inbound Blue Ridge Provisions day 6 block 42 door 2
- d6 PO IG6980 Homestead Market Co.: 1 plt $1,760
- d6 placed parked Inbound Homestead Market Co. day 6 block 44 door 2
- d6 PO IG6981 Bulk Basin Foods: 2 plt $728
- d6 placed parked Inbound Bulk Basin Foods day 6 block 45 door 2
- d6 PO IG6982 Backdoor Bill's Overstock: 1 plt $304
- d6 placed parked Inbound Backdoor Bill's Overstock day 6 block 46 door 1
- d6 PO IG6983 Homestead Market Co.: 1 plt $480
- d6 placed parked Inbound Homestead Market Co. day 6 block 47 door 1
