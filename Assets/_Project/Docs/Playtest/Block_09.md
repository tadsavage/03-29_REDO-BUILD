# Playtest block 9 — days 4–7

## Score: **69.9 (-4.6)** / 100

| Component | Weight | This block |
|---|---|---|
| On-time (out 87% over 70 plt, 10 shipped, 3 fined | in 100%, 33 of 33 POs at a door on time) | 10% | 93.7 (-2.2) |
| Fill rate | 10% | 98.2 (+10.3) |
| Throughput (77 plt vs target 36) | 10% | 100.0 (0.0) |
| Revenue ($201,923) | not scored | 100.0 (0.0) |
| Net Profit (+141,293) | 10% | 100.0 (0.0) |
| Cash health (floor $15,000) | 0% | 100.0 (0.0) |
| Reliability (bugs) | 50% | 41.4 (-10.8) |
| Reputation (164 to 320) | 10% | 100.0 (0.0) |

Orders shipped **10**, late/fined **3**, pallets shipped **77**. Cash $122,950 → $257,833 (+134,883). Stock at cost $62,109 → $68,519 (offsets stock bought in Net Profit).
Bot did: 1 contracts signed, 36 dock bookings, 7 orders released, 33 POs, 0 rush POs.

## Where the money went

Income **$201,923**. Expenses **$67,040** (stock bought shows as Inventory). Loan principal repaid **$0** (debt, not an expense).

| Income | $ |
|---|---|
| Case Pick | 195,474 |
| Handling | 6,449 |

| Expense | $ |
|---|---|
| Inventory | 56,177 |
| Wages | 3,456 |
| Maintenance | 3,320 |
| Groundskeeping | 1,268 |
| Lease / Mortgage | 1,056 |
| Fines | 969 |
| Transportation | 686 |
| Pallet Lease and Repair | 72 |
| Loss Prevention | 36 |

## Late orders - state when it came due
- 1 x never released
- 1 x loaded but the truck had not left

- day 5: OG4133 (Crunch-Time Cereals) was never released to the floor. Fined $420. Lines 1, 120 cs, released=False.
- day 6: OG6135 (Barnacle Bill's Bait & Bite) was loaded but the truck had not left. Fined $549. Lines 13, 114 cs, released=True.

## Change since last block
- Fixed / no longer seen: **4**
  - WARN|[OrderSelectionTaskDriver] 'Employee_Jonathan King' made no progress on order OG# for # game minutes - staging the # case(s) picked and freeing the rest.
  - ORPHAN-OUTBOUND| #B# (order ##ab#ece-a#-# gone)
  - WARN|[OrderSelectionTaskDriver] 'Employee_Alice Beard' made no progress on order OG# for # game minutes - handing the task back to the queue.
  - WARN|[OrderService] Order OG# closed with a STAGED pallet (# cs) that never made the trailer - not billed, returning it to stock.
- New this block: **6**
  - WARN|[OrderSelectionTaskDriver] 'Employee_Evelyn Garcia' made no progress on order OG# for # game minutes - staging the # case(s) picked and freeing the rest.
  - WARN|[OrderSelectionTaskDriver] 'Employee_Alice Beard' made no progress on order OG# for # game minutes - staging the # case(s) picked and freeing the rest.
  - VEHICLE-STATIONARY|PltJack_FULL(Clone) has a driver, hasn't moved in #s while # task(s) it could take wait
  - WARN|[OrderSelectionTaskDriver] 'Employee_Jonathan King': could not reach the mouth of lane #B (try #/#) - waiting, then trying again.
  - WARN|[InventoryService] Lane #B claim by pallet jack PltJack_FULL(Clone) (WorkerNew, staging) was held for over #s - treating it as leaked.
  - WARN|[InventoryService] Lane #A claim by pallet jack PltJack_FULL(Clone) (WorkerNew, staging) was held for over #s - treating it as leaked.

## Bugs found (11 distinct, 17 incidents)

| Incidents | Bug |
|---|---|
| 4 | WARN — [OrderSelectionTaskDriver] 'Employee_Evelyn Garcia': could not reach the mouth of lane #A (try #/#) - waiting, then trying again. |
| 2 | WARN — [OrderSelectionTaskDriver] 'Employee_Evelyn Garcia' made no progress on order OG# for # game minutes - staging the # case(s) picked and freeing the rest. |
| 2 | WARN — [OrderSelectionTaskDriver] 'Employee_Alice Beard' made no progress on order OG# for # game minutes - staging the # case(s) picked and freeing the rest. |
| 2 | WARN — [OrderSelectionTaskDriver] 'Employee_Jonathan King': could not reach the mouth of lane #A (try #/#) - waiting, then trying again. |
| 1 | VEHICLE-STATIONARY — PltJack_FULL(Clone) has a driver, hasn't moved in #s while # task(s) it could take wait |
| 1 | WARN — [OrderSelectionTaskDriver] 'Employee_Jonathan King': could not reach the mouth of lane #B (try #/#) - waiting, then trying again. |
| 1 | WARN — [OrderSelectionTaskDriver] 'Employee_Jonathan King' made no progress on order OG# for # game minutes - handing the task back to the queue. |
| 1 | WARN — [InventoryService] Lane #B claim by pallet jack PltJack_FULL(Clone) (WorkerNew, staging) was held for over #s - treating it as leaked. |
| 1 | WARN — [OrderSelectionTaskDriver] 'Employee_Alice Beard': could not reach the mouth of lane #B (try #/#) - waiting, then trying again. |
| 1 | WARN — [OrderSelectionTaskDriver] 'Employee_Evelyn Garcia' made no progress on order OG# for # game minutes - handing the task back to the queue. |
| 1 | WARN — [InventoryService] Lane #A claim by pallet jack PltJack_FULL(Clone) (WorkerNew, staging) was held for over #s - treating it as leaked. |

## Present when the block started (2, not in the score, but they DO count against the step 1 gate)

_Leftovers from the loaded save, seen in the first 15 game minutes. Real save/load bugs: kept out of the score so blocks stay comparable, but a save that loads with them fails the gate until they are fixed._

- NO-TASK: NO-TASK lane pallet 1A-2 sku=189432 load=8336894649  <<HISTORY: d4 00:00 restored from save at (19, 86) 36x189432 by InventoryService.RegisterPalletDirect | d4 00:00 moved (19, 86)->(34, 85) by InventoryService.MovePallet>>
- WARN: [AiNavigation] Employee_Jonathan King cannot reach task position at (-19.59, 1.11, 54.09) (path invalid) — abandoning the walk and handing the task back.

## First sightings (with stack traces)

- **WARN** (day 4): [OrderSelectionTaskDriver] 'Employee_Evelyn Garcia' made no progress on order OG4050 for 10 game minutes - staging the 9 case(s) picked and freeing the rest.
- **WARN** (day 4): [OrderSelectionTaskDriver] 'Employee_Evelyn Garcia': could not reach the mouth of lane 1A (try 1/4) - waiting, then trying again.
- **WARN** (day 4): [OrderSelectionTaskDriver] 'Employee_Jonathan King': could not reach the mouth of lane 2B (try 1/4) - waiting, then trying again.
- **WARN** (day 5): [OrderSelectionTaskDriver] 'Employee_Alice Beard' made no progress on order OG5058 for 10 game minutes - staging the 33 case(s) picked and freeing the rest.
- **WARN** (day 5): [OrderSelectionTaskDriver] 'Employee_Jonathan King' made no progress on order OG5058 for 10 game minutes - handing the task back to the queue.
- **WARN** (day 6): [InventoryService] Lane 2B claim by pallet jack PltJack_FULL(Clone) (WorkerNew, staging) was held for over 120s - treating it as leaked.
- **WARN** (day 6): [OrderSelectionTaskDriver] 'Employee_Jonathan King': could not reach the mouth of lane 2A (try 1/4) - waiting, then trying again.
- **WARN** (day 6): [OrderSelectionTaskDriver] 'Employee_Alice Beard': could not reach the mouth of lane 2B (try 1/4) - waiting, then trying again.
- **VEHICLE-STATIONARY** (day 6): PltJack_FULL(Clone) has a driver, hasn't moved in 180s while 2 task(s) it could take wait
- **WARN** (day 6): [OrderSelectionTaskDriver] 'Employee_Evelyn Garcia' made no progress on order OG6136 for 10 game minutes - handing the task back to the queue.
- **WARN** (day 6): [InventoryService] Lane 2A claim by pallet jack PltJack_FULL(Clone) (WorkerNew, staging) was held for over 120s - treating it as leaked.

## Bot actions (first 400)
- d4 gave 13 item(s) a pick face
- d4 PO IG4989 Bulk Basin Foods: 1 plt $576
- d4 placed parked Inbound Bulk Basin Foods day 4 block 2 door 1
- d4 PO IG4990 Blue Ridge Provisions: 4 plt $5,041
- d4 placed parked Inbound Blue Ridge Provisions day 4 block 3 door 1
- d4 PO IG4991 Homestead Market Co.: 1 plt $540
- d4 placed parked Inbound Homestead Market Co. day 4 block 4 door 2
- d4 PO IG4992 Anchor Point Foods: 1 plt $816
- d4 placed parked Inbound Anchor Point Foods day 4 block 5 door 2
- d4 PO IG4993 Homestead Market Co.: 1 plt $576
- d4 placed parked Inbound Homestead Market Co. day 4 block 7 door 1
- d4 released 1 order(s): OG4051 (trailer 7.5 h away; 6.5 h work + 2 h)
- d4 placed parked Inbound Halloran Household day 4 block 21 door 1
- d4 placed parked Inbound Dockside Closeouts day 4 block 21 door 2
- d4 PO IG4996 Anchor Point Foods: 1 plt $504
- d4 placed parked Inbound Anchor Point Foods day 4 block 23 door 1
- d4 signed bulk BULK_Crunch-Time Cereals_D4_0
- d4 PO IG4997 Anchor Point Foods: 3 plt $1,320
- d4 placed parked Inbound Anchor Point Foods day 4 block 43 door 1
- d4 booked Crunch-Time Cereals day 5 block 8 door 1 (pallet-only, 3 pallet pick(s) / 2 reach truck(s): stock ready hour 98 + 1.5h of work)
- d4 PO IG4998 Anchor Point Foods: 2 plt $1,148
- d4 placed parked Inbound Anchor Point Foods day 4 block 43 door 2
- d4 PO IG4999 Halloran Household: 2 plt $1,688
- d4 placed parked Inbound Halloran Household day 4 block 45 door 1
- d4 PO IG4001 Bulk Basin Foods: 2 plt $1,056
- d4 placed parked Inbound Bulk Basin Foods day 4 block 45 door 2
- d4 PO IG4002 Dockside Closeouts: 1 plt $1,260
- d4 placed parked Inbound Dockside Closeouts day 4 block 47 door 1
- d4 PO IG4003 Blue Ridge Provisions: 2 plt $3,899
- d4 placed parked Inbound Blue Ridge Provisions day 5 block 0 door 1
- d5 PO IG5004 Bulk Basin Foods: 3 plt $1,152
- d5 placed parked Inbound Bulk Basin Foods day 5 block 2 door 1
- d5 released 1 order(s): OG4133 (trailer 3.5 h away; 1.5 h work + 2 h)
- d5 PO IG5005 Halloran Household: 2 plt $1,500
- d5 placed parked Inbound Halloran Household day 5 block 3 door 2
- d5 PO IG5006 Anchor Point Foods: 2 plt $800
- d5 placed parked Inbound Anchor Point Foods day 5 block 4 door 1
- d5 released 1 order(s): OG5057 (trailer 5.0 h away; 3.3 h work + 2 h)
- d5 released 1 order(s): OG5058 (trailer 5.5 h away; 6.6 h work + 2 h)
- d5 PO IG5007 Homestead Market Co.: 1 plt $1,000
- d5 placed parked Inbound Homestead Market Co. day 5 block 34 door 2
- d5 PO IG5008 Halloran Household: 1 plt $1,210
- d5 placed parked Inbound Halloran Household day 5 block 35 door 2
- d5 PO IG5009 Bulk Basin Foods: 1 plt $480
- d5 placed parked Inbound Bulk Basin Foods day 5 block 36 door 2
- d5 PO IG5010 Halloran Household: 1 plt $456
- d5 placed parked Inbound Halloran Household day 5 block 39 door 2
- d6 PO IG6011 Bulk Basin Foods: 4 plt $1,840
- d6 placed parked Inbound Bulk Basin Foods day 6 block 2 door 1
- d6 PO IG6012 Backdoor Bill's Overstock: 1 plt $256
- d6 placed parked Inbound Backdoor Bill's Overstock day 6 block 3 door 2
- d6 PO IG6013 Anchor Point Foods: 3 plt $1,780
- d6 placed parked Inbound Anchor Point Foods day 6 block 4 door 2
- d6 PO IG6014 Halloran Household: 3 plt $3,668
- d6 placed parked Inbound Halloran Household day 6 block 5 door 1
- d6 released 2 order(s): OG6135 (trailer 5.5 h away; 3.6 h work + 2 h); OG6136 (trailer 6.5 h away; 4.9 h work + 2 h)
- d6 released 1 order(s): OG6134 (trailer 6.0 h away; 7.1 h work + 2 h)
- d6 PO IG6015 Bulk Basin Foods: 1 plt $440
- d6 placed parked Inbound Bulk Basin Foods day 6 block 26 door 1
- d6 PO IG6016 Anchor Point Foods: 1 plt $624
- d6 placed parked Inbound Anchor Point Foods day 6 block 41 door 1
- d6 PO IG6017 Dockside Closeouts: 1 plt $576
- d6 placed parked Inbound Dockside Closeouts day 6 block 41 door 2
- d6 PO IG6018 Blue Ridge Provisions: 4 plt $4,350
- d6 placed parked Inbound Blue Ridge Provisions day 6 block 42 door 1
- d6 PO IG6019 Halloran Household: 10 plt $5,735
- d6 placed parked Inbound Halloran Household day 7 block 0 door 1
- d6 PO IG6020 Anchor Point Foods: 4 plt $1,840
- d6 placed parked Inbound Anchor Point Foods day 6 block 42 door 2
- d6 PO IG6021 Bulk Basin Foods: 5 plt $2,272
- d6 placed parked Inbound Bulk Basin Foods day 7 block 0 door 2
- d6 PO IG6022 Dockside Closeouts: 2 plt $3,160
- d6 placed parked Inbound Dockside Closeouts day 6 block 45 door 1
- d6 PO IG6023 Homestead Market Co.: 1 plt $486
- d6 placed parked Inbound Homestead Market Co. day 6 block 47 door 1
- d6 PO IG6024 Backdoor Bill's Overstock: 1 plt $256
- d6 placed parked Inbound Backdoor Bill's Overstock day 6 block 47 door 2
