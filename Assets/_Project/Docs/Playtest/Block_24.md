# Playtest block 24 — days 1–4

## Score: **85.0 (-15.0)** / 100

| Component | Weight | This block |
|---|---|---|
| On-time (out 100% over 38 plt, 5 shipped, 0 fined | in 100%, 33 of 33 POs at a door on time) | 10% | 100.0 (0.0) |
| Fill rate | 10% | 96.8 (-3.2) |
| Throughput (43 plt vs target 36) | 10% | 100.0 (0.0) |
| Revenue ($125,290) | not scored | 100.0 (0.0) |
| Net Profit (+80,506) | 10% | 100.0 (0.0) |
| Cash health (floor $15,000) | 0% | 100.0 (0.0) |
| Reliability (bugs) | 50% | 70.6 (-29.4) |
| Reputation (0 to 199) | 10% | 100.0 (0.0) |

Orders shipped **5**, late/fined **0**, pallets shipped **43**. Cash $178,075 → $143,031 (-35,044). Stock at cost $0 → $114,700 (offsets stock bought in Net Profit).
Bot did: 5 contracts signed, 35 dock bookings, 5 orders released, 32 POs, 0 rush POs.

## Where the money went

Income **$125,290**. Expenses **$160,334** (stock bought shows as Inventory). Loan principal repaid **$0** (debt, not an expense).

| Income | $ |
|---|---|
| Case Pick | 121,050 |
| Handling | 4,240 |

| Expense | $ |
|---|---|
| Inventory | 151,358 |
| Wages | 3,128 |
| Maintenance | 2,784 |
| Groundskeeping | 1,094 |
| Lease / Mortgage | 1,026 |
| Racking | 850 |
| Pallet Lease and Repair | 63 |
| Loss Prevention | 31 |

## Change since last block
- Fixed / no longer seen: **0**
- New this block: **3**
  - OVERLAP| Pallet_#_Slot#_Tier# & Pallet_#_Slot#_Tier# @(#, #)
  - WARN|[OrderSelectionTaskDriver] 'Employee_Kenneth Martinez' made no progress on order OG# for # game minutes - handing the task back to the queue.
  - WARN|[OrderSelectionTaskDriver] 'Employee_Gloria Walker' made no progress on order OG# for # game minutes - staging the # case(s) picked and freeing the rest.

## Bugs found (3 distinct, 3 incidents)

| Incidents | Bug |
|---|---|
| 1 | OVERLAP —  Pallet_#_Slot#_Tier# & Pallet_#_Slot#_Tier# @(#, #) |
| 1 | WARN — [OrderSelectionTaskDriver] 'Employee_Kenneth Martinez' made no progress on order OG# for # game minutes - handing the task back to the queue. |
| 1 | WARN — [OrderSelectionTaskDriver] 'Employee_Gloria Walker' made no progress on order OG# for # game minutes - staging the # case(s) picked and freeing the rest. |

## Present when the block started (0, not in the score, but they DO count against the step 1 gate)

_Leftovers from the loaded save, seen in the first 15 game minutes. Real save/load bugs: kept out of the score so blocks stay comparable, but a save that loads with them fails the gate until they are fixed._


## First sightings (with stack traces)

- **WARN** (day 2): [OrderSelectionTaskDriver] 'Employee_Kenneth Martinez' made no progress on order OG2292 for 10 game minutes - handing the task back to the queue.
- **WARN** (day 3): [OrderSelectionTaskDriver] 'Employee_Gloria Walker' made no progress on order OG3297 for 10 game minutes - staging the 45 case(s) picked and freeing the rest.
- **OVERLAP** (day 3): OVERLAP Pallet_00_Slot0_Tier0 & Pallet_04_Slot4_Tier0 @(22, 82)  <<HISTORY: d2 23:36 Putaway task created (STG2E-3->) by ReceiverReceivingWorkflow.CreatePutawayTask | d2 23:36 Receive task Assigned->Complete by WorkQueueSystem.CompleteTask | d2 23:47 Putaway task Available->Assigned by WorkQueueSystem.TryClaimSpecificTask | d2 23:52 moved (42, 87)->(-1, -1) by InventoryService.MovePallet | d2 23:57 moved (-1, -1)->(22, 82) by InventoryService.MovePallet | d2 23:57 Putaway task Assigned->Complete by WorkQueueSystem.CompleteTask>>  <<HISTORY: d3 19:16 Putaway task created (STG1E-1->) by ReceiverReceivingWorkflow.CreatePutawayTask | d3 19:16 Receive task Assigned->Complete by WorkQueueSystem.CompleteTask | d3 19:36 Putaway task Available->Assigned by WorkQueueSystem.TryClaimSpecificTask | d3 19:41 moved (50, 86)->(-1, -1) by InventoryService.MovePallet | d3 19:47 moved (-1, -1)->(22, 82) by InventoryService.MovePallet | d3 19:47 Putaway task Assigned->Complete by WorkQueueSystem.CompleteTask>>

## Bot actions (first 400)
- d1 signed recurring Contract_Starter
- d1 gave 33 item(s) a pick face
- d1 PO IG1451 Blue Ridge Provisions: 7 plt $10,517
- d1 placed parked Inbound Blue Ridge Provisions day 1 block 18 door 1
- d1 PO IG1452 Anchor Point Foods: 10 plt $6,120
- d1 placed parked Inbound Anchor Point Foods day 1 block 19 door 2
- d1 PO IG1453 Coastal Cargo Exchange: 6 plt $9,152
- d1 placed parked Inbound Coastal Cargo Exchange day 1 block 23 door 1
- d1 PO IG1454 Fairweather Trading Co.: 11 plt $5,532
- d1 topped Fairweather Trading Co. up to its 240-case minimum (244 cs)
- d1 placed parked Inbound Fairweather Trading Co. day 1 block 26 door 2
- d1 PO IG1455 Golden Grove Gourmet: 6 plt $12,150
- d1 topped Golden Grove Gourmet up to its 240-case minimum (270 cs)
- d1 placed parked Inbound Golden Grove Gourmet day 1 block 27 door 1
- d1 PO IG1456 Ambrose Fine Foods: 5 plt $12,108
- d1 topped Ambrose Fine Foods up to its 240-case minimum (276 cs)
- d1 placed parked Inbound Ambrose Fine Foods day 1 block 31 door 1
- d1 PO IG1457 Homestead Market Co.: 4 plt $5,137
- d1 placed parked Inbound Homestead Market Co. day 1 block 33 door 2
- d1 PO IG1458 Blue Ridge Provisions: 2 plt $2,960
- d1 placed parked Inbound Blue Ridge Provisions day 1 block 35 door 1
- d1 PO IG1459 Bulk Basin Foods: 4 plt $1,728
- d1 placed parked Inbound Bulk Basin Foods day 1 block 36 door 2
- d1 PO IG1460 Backdoor Bill's Overstock: 1 plt $272
- d1 placed parked Inbound Backdoor Bill's Overstock day 1 block 37 door 1
- d2 released 1 order(s): OG2292 (trailer 6.0 h away; 4.4 h work + 2 h)
- d2 signed bulk BULK_The Daily Grind Tofu_D2_0
- d2 gave 1 item(s) a pick face
- d2 PO IG2461 Anchor Point Foods: 2 plt $1,040
- d2 placed parked Inbound Anchor Point Foods day 2 block 34 door 2
- d2 PO IG2462 Bulk Basin Foods: 4 plt $1,760
- d2 placed parked Inbound Bulk Basin Foods day 2 block 36 door 2
- d2 gave 14 item(s) a pick face (2 more have no free pick slot)
- d2 PO IG2463 Fairweather Trading Co.: 6 plt $6,086
- d2 topped Fairweather Trading Co. up to its 240-case minimum (264 cs)
- d2 placed parked Inbound Fairweather Trading Co. day 2 block 39 door 2
- d2 2 item(s) need a pick face but no free pick slot fits
- d2 PO IG2464 Blue Ridge Provisions: 5 plt $3,000
- d2 topped Blue Ridge Provisions up to its 120-case minimum (120 cs)
- d2 placed parked Inbound Blue Ridge Provisions day 2 block 41 door 1
- d2 PO IG2465 Golden Grove Gourmet: 6 plt $9,520
- d2 topped Golden Grove Gourmet up to its 240-case minimum (250 cs)
- d2 placed parked Inbound Golden Grove Gourmet day 2 block 43 door 2
- d2 PO IG2466 Bulk Basin Foods: 4 plt $2,224
- d2 placed parked Inbound Bulk Basin Foods day 2 block 45 door 1
- d2 booked The Daily Grind Tofu day 3 block 10 door 2 (pallet-only, 6 pallet pick(s) / 2 reach truck(s): stock ready hour 51 + 1.6h of work)
- d2 PO IG2467 Anchor Point Foods: 6 plt $3,804
- d2 signed recurring Contract_HighVolume
- d2 placed parked Inbound Anchor Point Foods day 3 block 0 door 1
- d2 PO IG2468 Blue Ridge Provisions: 3 plt $3,780
- d2 topped Blue Ridge Provisions up to its 120-case minimum (135 cs)
- d2 placed parked Inbound Blue Ridge Provisions day 3 block 0 door 2
- d2 PO IG2469 Fairweather Trading Co.: 7 plt $5,184
- d2 topped Fairweather Trading Co. up to its 240-case minimum (264 cs)
- d2 placed parked Inbound Fairweather Trading Co. day 3 block 2 door 2
- d2 2 item(s) need a pick face but no free pick slot fits
- d2 PO IG2470 Bulk Basin Foods: 4 plt $1,296
- d2 placed parked Inbound Bulk Basin Foods day 3 block 4 door 1
- d2 PO IG2471 Homestead Market Co.: 5 plt $5,142
- d2 placed parked Inbound Homestead Market Co. day 3 block 7 door 1
- d2 PO IG2472 Coastal Cargo Exchange: 7 plt $4,032
- d2 topped Coastal Cargo Exchange up to its 240-case minimum (252 cs)
- d3 placed parked Inbound Coastal Cargo Exchange day 3 block 11 door 1
- d3 PO IG3473 Anchor Point Foods: 3 plt $1,860
- d3 placed parked Inbound Anchor Point Foods day 3 block 7 door 2
- d3 released 1 order(s): OG3294 (trailer 3.5 h away; 1.6 h work + 2 h)
- d3 2 item(s) need a pick face but no free pick slot fits
- d3 2 item(s) need a pick face but no free pick slot fits
- d3 released 1 order(s): OG3293 (trailer 7.0 h away; 5.1 h work + 2 h)
- d3 released 1 order(s): OG3297 (trailer 5.5 h away; 7.3 h work + 2 h)
- d3 signed bulk BULK_Sneaky Pete's Seafood_D3_0
- d3 PO IG3474 Blue Ridge Provisions: 3 plt $3,240
- d3 placed parked Inbound Blue Ridge Provisions day 3 block 24 door 1
- d3 booked Sneaky Pete's Seafood day 3 block 42 door 1 (pallet-only, 3 pallet pick(s) / 2 reach truck(s): stock ready hour 64 + 4.0h of work)
- d3 2 item(s) need a pick face but no free pick slot fits
- d3 PO IG3475 Homestead Market Co.: 1 plt $624
- d3 placed parked Inbound Homestead Market Co. day 3 block 39 door 2
- d3 PO IG3476 Fairweather Trading Co.: 12 plt $4,800
- d3 topped Fairweather Trading Co. up to its 240-case minimum (256 cs)
- d3 placed parked Inbound Fairweather Trading Co. day 3 block 40 door 2
- d3 released 1 order(s): OG6299 (trailer 3.5 h away; 1.5 h work + 2 h)
- d3 PO IG3477 Blue Ridge Provisions: 4 plt $1,792
- d3 topped Blue Ridge Provisions up to its 120-case minimum (128 cs)
- d3 placed parked Inbound Blue Ridge Provisions day 3 block 44 door 1
- d3 PO IG3478 Anchor Point Foods: 1 plt $672
- d3 placed parked Inbound Anchor Point Foods day 3 block 41 door 1
- d3 PO IG3479 Bulk Basin Foods: 1 plt $630
- d3 placed parked Inbound Bulk Basin Foods day 3 block 47 door 1
- d3 PO IG3480 Homestead Market Co.: 1 plt $1,900
- d3 placed parked Inbound Homestead Market Co. day 4 block 0 door 1
- d3 PO IG3481 Coastal Cargo Exchange: 4 plt $4,800
- d3 topped Coastal Cargo Exchange up to its 240-case minimum (240 cs)
- d3 placed parked Inbound Coastal Cargo Exchange day 4 block 0 door 2
- d3 PO IG3482 Ambrose Fine Foods: 3 plt $7,560
- d3 topped Ambrose Fine Foods up to its 240-case minimum (252 cs)
- d3 signed bulk BULK_Odd-Shape Orchards_D3_1
- d3 placed parked Inbound Ambrose Fine Foods day 4 block 1 door 1
- d3 placed parked Inbound Rush Courier day 4 block 3 door 1
