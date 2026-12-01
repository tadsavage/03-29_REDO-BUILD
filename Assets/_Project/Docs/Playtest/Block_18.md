# Playtest block 18 — days 1–4

## Score: **90.0 (+4.2)** / 100

| Component | Weight | This block |
|---|---|---|
| On-time (out 100% over 54 plt, 5 shipped, 0 fined | in 100%, 32 of 32 POs at a door on time) | 10% | 100.0 (0.0) |
| Fill rate | 10% | 99.9 (+2.3) |
| Throughput (54 plt vs target 36) | 10% | 100.0 (+25.0) |
| Revenue ($168,927) | not scored | 100.0 (0.0) |
| Net Profit (+96,930) | 10% | 100.0 (0.0) |
| Cash health (floor $15,000) | 0% | 100.0 (0.0) |
| Reliability (bugs) | 50% | 80.0 (+3.0) |
| Reputation (0 to 228) | 10% | 100.0 (0.0) |

Orders shipped **5**, late/fined **0**, pallets shipped **54**. Cash $178,075 → $161,365 (-16,710). Stock at cost $0 → $110,920 (offsets stock bought in Net Profit).
Bot did: 5 contracts signed, 36 dock bookings, 6 orders released, 33 POs, 0 rush POs.

## Where the money went

Income **$168,927**. Expenses **$185,637** (stock bought shows as Inventory). Loan principal repaid **$0** (debt, not an expense).

| Income | $ |
|---|---|
| Case Pick | 164,681 |
| Handling | 4,246 |

| Expense | $ |
|---|---|
| Inventory | 174,788 |
| Wages | 3,128 |
| Maintenance | 2,787 |
| Racking | 2,720 |
| Groundskeeping | 1,094 |
| Lease / Mortgage | 1,026 |
| Pallet Lease and Repair | 63 |
| Loss Prevention | 31 |

## Change since last block
- Fixed / no longer seen: **2**
  - WARN|[OrderSelectionTaskDriver] 'Employee_Kenneth Martinez' made no progress on order OG# for # game minutes - handing the task back to the queue.
  - WARN|[OrderSelectionTaskDriver] 'Employee_Gloria Walker' made no progress on order OG# for # game minutes - handing the task back to the queue.
- New this block: **1**
  - OVERLAP| Pallet_#_Slot#_Tier# & Pallet_#_Slot#_Tier# @(#, #)

## Bugs found (1 distinct, 1 incidents)

| Incidents | Bug |
|---|---|
| 1 | OVERLAP —  Pallet_#_Slot#_Tier# & Pallet_#_Slot#_Tier# @(#, #) |

## Present when the block started (0, not in the score, but they DO count against the step 1 gate)

_Leftovers from the loaded save, seen in the first 15 game minutes. Real save/load bugs: kept out of the score so blocks stay comparable, but a save that loads with them fails the gate until they are fixed._


## First sightings (with stack traces)

- **OVERLAP** (day 3): OVERLAP Pallet_01_Slot0_Tier1 & Pallet_00_Slot0_Tier0 @(22, 82)  <<HISTORY: d2 23:02 Putaway task Assigned->Complete by WorkQueueSystem.CompleteTask | d3 13:31 Replenish task created (02-01-A1->01-16-00) by ReplenishmentService.CreateReplenishTask | d3 13:32 Replenish task Available->Assigned by WorkQueueSystem.TryClaimSpecificTask | d3 13:41 moved (20, 93)->(-1, -1) by InventoryService.MovePallet | d3 13:44 moved (-1, -1)->(22, 82) by InventoryService.MovePallet | d3 13:44 Replenish task Assigned->Complete by WorkQueueSystem.CompleteTask>>  <<HISTORY: d3 12:03 picked 1 (left 79) by InventoryService.PickFromPallet | d3 12:04 picked 1 (left 78) by InventoryService.PickFromPallet | d3 12:05 picked 1 (left 77) by InventoryService.PickFromPallet | d3 12:05 picked 1 (left 76) by InventoryService.PickFromPallet | d3 12:06 picked 1 (left 75) by InventoryService.PickFromPallet | d3 12:07 picked 1 (left 74) by InventoryService.PickFromPallet>>

## Bot actions (first 400)
- d1 signed recurring Contract_Starter
- d1 gave 33 item(s) a pick face
- d1 PO IG1310 Homestead Market Co.: 3 plt $2,305
- d1 placed parked Inbound Homestead Market Co. day 1 block 18 door 1
- d1 PO IG1311 Golden Grove Gourmet: 5 plt $8,820
- d1 placed parked Inbound Golden Grove Gourmet day 1 block 19 door 2
- d1 PO IG1312 Ambrose Fine Foods: 3 plt $8,820
- d1 topped Ambrose Fine Foods up to its 240-case minimum (252 cs)
- d1 placed parked Inbound Ambrose Fine Foods day 1 block 20 door 1
- d1 PO IG1313 Fairweather Trading Co.: 8 plt $5,740
- d1 topped Fairweather Trading Co. up to its 240-case minimum (242 cs)
- d1 signed bulk BULK_The Cracker Barrel Caravan_D1_0
- d1 placed parked Inbound Fairweather Trading Co. day 1 block 22 door 1
- d1 gave 1 item(s) a pick face
- d1 PO IG1314 Backdoor Bill's Overstock: 2 plt $1,972
- d1 placed parked Inbound Backdoor Bill's Overstock day 1 block 23 door 2
- d1 PO IG1315 Bulk Basin Foods: 4 plt $2,312
- d1 placed parked Inbound Bulk Basin Foods day 1 block 25 door 2
- d1 PO IG1316 Anchor Point Foods: 5 plt $3,104
- d1 placed parked Inbound Anchor Point Foods day 1 block 28 door 1
- d1 PO IG1317 Fairweather Trading Co.: 15 plt $16,946
- d1 placed parked Inbound Fairweather Trading Co. day 1 block 28 door 2
- d1 PO IG1318 Homestead Market Co.: 1 plt $1,920
- d1 placed parked Inbound Homestead Market Co. day 1 block 32 door 1
- d1 PO IG1319 Anchor Point Foods: 2 plt $1,152
- d1 placed parked Inbound Anchor Point Foods day 1 block 33 door 1
- d1 PO IG1320 Blue Ridge Provisions: 10 plt $12,945
- d1 placed parked Inbound Blue Ridge Provisions day 1 block 35 door 1
- d1 PO IG1321 Coastal Cargo Exchange: 6 plt $5,328
- d1 topped Coastal Cargo Exchange up to its 240-case minimum (288 cs)
- d1 placed parked Inbound Coastal Cargo Exchange day 1 block 38 door 2
- d1 booked The Cracker Barrel Caravan day 2 block 6 door 2 (case-pick, 1 picklist(s) / 3 selector(s), 12 pallet pick(s) / 2 reach truck(s): stock ready hour 24 + 3.0h of work)
- d1 released 1 order(s): OG2239 (trailer 4.5 h away; 3.0 h work + 2 h)
- d2 released 1 order(s): OG2237 (trailer 7.0 h away; 5.1 h work + 2 h)
- d2 signed bulk BULK_Grizzly Ridge Jerky_D2_0
- d2 PO IG2322 Anchor Point Foods: 8 plt $5,760
- d2 placed parked Inbound Anchor Point Foods day 2 block 34 door 2
- d2 booked Grizzly Ridge Jerky day 3 block 4 door 2 (case-pick, 1 picklist(s) / 3 selector(s), 8 pallet pick(s) / 2 reach truck(s): stock ready hour 47 + 2.6h of work)
- d2 gave 11 item(s) a pick face
- d2 PO IG2323 Fairweather Trading Co.: 8 plt $5,614
- d2 placed parked Inbound Fairweather Trading Co. day 2 block 40 door 2
- d2 PO IG2324 Blue Ridge Provisions: 3 plt $3,420
- d2 placed parked Inbound Blue Ridge Provisions day 2 block 42 door 1
- d2 PO IG2325 Homestead Market Co.: 3 plt $4,628
- d2 signed recurring Contract_HighVolume
- d2 placed parked Inbound Homestead Market Co. day 2 block 44 door 1
- d2 gave 3 item(s) a pick face (2 more have no free pick slot)
- d2 PO IG2326 Anchor Point Foods: 9 plt $6,021
- d2 placed parked Inbound Anchor Point Foods day 3 block 0 door 1
- d2 2 item(s) need a pick face but no free pick slot fits
- d2 PO IG2327 Ambrose Fine Foods: 5 plt $10,632
- d2 topped Ambrose Fine Foods up to its 240-case minimum (240 cs)
- d2 placed parked Inbound Ambrose Fine Foods day 3 block 0 door 2
- d2 PO IG2328 Homestead Market Co.: 2 plt $1,185
- d2 placed parked Inbound Homestead Market Co. day 2 block 46 door 1
- d2 released 1 order(s): OG3240 (trailer 4.5 h away; 2.6 h work + 2 h)
- d2 PO IG2329 Bulk Basin Foods: 7 plt $3,265
- d2 placed parked Inbound Bulk Basin Foods day 3 block 6 door 1
- d2 PO IG2330 Blue Ridge Provisions: 3 plt $3,840
- d2 placed parked Inbound Blue Ridge Provisions day 3 block 10 door 2
- d2 PO IG2331 Golden Grove Gourmet: 7 plt $11,750
- d2 topped Golden Grove Gourmet up to its 240-case minimum (280 cs)
- d3 placed parked Inbound Golden Grove Gourmet day 3 block 11 door 1
- d3 2 item(s) need a pick face but no free pick slot fits
- d3 PO IG3332 Backdoor Bill's Overstock: 2 plt $544
- d3 placed parked Inbound Backdoor Bill's Overstock day 3 block 12 door 2
- d3 PO IG3333 Fairweather Trading Co.: 7 plt $5,168
- d3 topped Fairweather Trading Co. up to its 240-case minimum (272 cs)
- d3 placed parked Inbound Fairweather Trading Co. day 3 block 14 door 2
- d3 PO IG3334 Homestead Market Co.: 1 plt $1,672
- d3 placed parked Inbound Homestead Market Co. day 3 block 16 door 1
- d3 2 item(s) need a pick face but no free pick slot fits
- d3 released 1 order(s): OG3243 (trailer 10.0 h away; 8.1 h work + 2 h)
- d3 released 1 order(s): OG3238 (trailer 10.5 h away; 12.5 h work + 2 h)
- d3 2 item(s) need a pick face but no free pick slot fits
- d3 signed bulk BULK_Chubby Chipmunk Cookies_D3_0
- d3 PO IG3335 Fairweather Trading Co.: 9 plt $4,032
- d3 placed parked Inbound Fairweather Trading Co. day 3 block 24 door 1
- d3 PO IG3336 Ambrose Fine Foods: 10 plt $10,320
- d3 topped Ambrose Fine Foods up to its 240-case minimum (240 cs)
- d3 placed parked Inbound Ambrose Fine Foods day 3 block 25 door 2
- d3 booked Chubby Chipmunk Cookies day 4 block 2 door 1 (pallet-only, 11 pallet pick(s) / 2 reach truck(s): stock ready hour 67 + 5.6h of work)
- d3 PO IG3337 Anchor Point Foods: 3 plt $1,812
- d3 placed parked Inbound Anchor Point Foods day 3 block 38 door 2
- d3 PO IG3338 Fairweather Trading Co.: 6 plt $4,767
- d3 topped Fairweather Trading Co. up to its 240-case minimum (261 cs)
- d3 placed parked Inbound Fairweather Trading Co. day 3 block 40 door 2
- d3 PO IG3339 Bulk Basin Foods: 4 plt $1,651
- d3 placed parked Inbound Bulk Basin Foods day 3 block 42 door 1
- d3 PO IG3340 Homestead Market Co.: 2 plt $2,273
- d3 placed parked Inbound Homestead Market Co. day 3 block 44 door 2
- d3 PO IG3341 Golden Grove Gourmet: 6 plt $11,070
- d3 topped Golden Grove Gourmet up to its 240-case minimum (270 cs)
- d3 placed parked Inbound Golden Grove Gourmet day 4 block 0 door 2
- d3 PO IG3342 Fairweather Trading Co.: 10 plt $4,000
- d3 topped Fairweather Trading Co. up to its 240-case minimum (240 cs)
- d3 placed parked Inbound Fairweather Trading Co. day 4 block 4 door 2
- d3 released 1 order(s): OG6245 (trailer 4.0 h away; 2.2 h work + 2 h)
