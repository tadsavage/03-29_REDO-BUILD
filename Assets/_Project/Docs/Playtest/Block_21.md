# Playtest block 21 — days 1–4

## Score: **99.4 (+3.5)** / 100

| Component | Weight | This block |
|---|---|---|
| On-time (out 100% over 46 plt, 4 shipped, 0 fined | in 100%, 30 of 30 POs at a door on time) | 10% | 100.0 (0.0) |
| Fill rate | 10% | 93.7 (-3.8) |
| Throughput (46 plt vs target 36) | 10% | 100.0 (0.0) |
| Revenue ($125,640) | not scored | 100.0 (0.0) |
| Net Profit (+80,462) | 10% | 100.0 (0.0) |
| Cash health (floor $15,000) | 0% | 100.0 (0.0) |
| Reliability (bugs) | 50% | 100.0 (+7.7) |
| Reputation (0 to 192) | 10% | 100.0 (0.0) |

Orders shipped **4**, late/fined **0**, pallets shipped **46**. Cash $178,075 → $147,137 (-30,938). Stock at cost $0 → $111,400 (offsets stock bought in Net Profit).
Bot did: 4 contracts signed, 31 dock bookings, 4 orders released, 30 POs, 0 rush POs.

## Where the money went

Income **$125,640**. Expenses **$156,578** (stock bought shows as Inventory). Loan principal repaid **$0** (debt, not an expense).

| Income | $ |
|---|---|
| Case Pick | 121,312 |
| Handling | 4,328 |

| Expense | $ |
|---|---|
| Inventory | 148,454 |
| Wages | 3,128 |
| Maintenance | 2,782 |
| Groundskeeping | 1,094 |
| Lease / Mortgage | 1,026 |
| Pallet Lease and Repair | 63 |
| Loss Prevention | 31 |

## Change since last block
- Fixed / no longer seen: **1**
  - WARN|[OrderSelectionTaskDriver] 'Employee_Kenneth Martinez' made no progress on order OG# for # game minutes - handing the task back to the queue.
- New this block: **0**

## Bugs found (0 distinct, 0 incidents)

| Incidents | Bug |
|---|---|

## Present when the block started (0, not in the score, but they DO count against the step 1 gate)

_Leftovers from the loaded save, seen in the first 15 game minutes. Real save/load bugs: kept out of the score so blocks stay comparable, but a save that loads with them fails the gate until they are fixed._


## First sightings (with stack traces)

_none_

## Bot actions (first 400)
- d1 signed recurring Contract_Starter
- d1 gave 35 item(s) a pick face
- d1 PO IG1391 Fairweather Trading Co.: 14 plt $10,762
- d1 placed parked Inbound Fairweather Trading Co. day 1 block 18 door 1
- d1 PO IG1392 Backdoor Bill's Overstock: 5 plt $6,632
- d1 placed parked Inbound Backdoor Bill's Overstock day 1 block 19 door 2
- d1 PO IG1393 Anchor Point Foods: 7 plt $3,808
- d1 placed parked Inbound Anchor Point Foods day 1 block 23 door 2
- d1 PO IG1394 Bulk Basin Foods: 7 plt $3,912
- d1 signed bulk BULK_The Happy Herd Co._D1_0
- d1 placed parked Inbound Bulk Basin Foods day 1 block 27 door 1
- d1 PO IG1395 Coastal Cargo Exchange: 6 plt $4,704
- d1 topped Coastal Cargo Exchange up to its 240-case minimum (264 cs)
- d1 placed parked Inbound Coastal Cargo Exchange day 1 block 28 door 2
- d1 PO IG1396 Ambrose Fine Foods: 5 plt $9,264
- d1 topped Ambrose Fine Foods up to its 240-case minimum (240 cs)
- d1 placed parked Inbound Ambrose Fine Foods day 1 block 32 door 1
- d1 PO IG1397 Homestead Market Co.: 4 plt $4,281
- d1 placed parked Inbound Homestead Market Co. day 1 block 32 door 2
- d1 PO IG1398 Coastal Cargo Exchange: 5 plt $7,020
- d1 topped Coastal Cargo Exchange up to its 240-case minimum (260 cs)
- d1 placed parked Inbound Coastal Cargo Exchange day 1 block 35 door 2
- d1 PO IG1399 Fairweather Trading Co.: 8 plt $10,091
- d1 placed parked Inbound Fairweather Trading Co. day 1 block 36 door 1
- d1 PO IG1400 Golden Grove Gourmet: 6 plt $8,540
- d1 topped Golden Grove Gourmet up to its 240-case minimum (280 cs)
- d1 placed parked Inbound Golden Grove Gourmet day 1 block 39 door 2
- d1 PO IG1401 Bulk Basin Foods: 8 plt $3,520
- d1 placed parked Inbound Bulk Basin Foods day 1 block 42 door 1
- d1 booked The Happy Herd Co. day 2 block 12 door 2 (case-pick, 1 picklist(s) / 3 selector(s), 14 pallet pick(s) / 2 reach truck(s): stock ready hour 27 + 2.5h of work)
- d2 released 1 order(s): OG4273 (trailer 4.0 h away; 2.5 h work + 2 h)
- d2 released 1 order(s): OG2271 (trailer 6.5 h away; 4.8 h work + 2 h)
- d2 gave 13 item(s) a pick face (2 more have no free pick slot)
- d2 PO IG2402 Anchor Point Foods: 2 plt $1,584
- d2 placed parked Inbound Anchor Point Foods day 2 block 36 door 2
- d2 2 item(s) need a pick face but no free pick slot fits
- d2 PO IG2403 Ambrose Fine Foods: 5 plt $11,904
- d2 topped Ambrose Fine Foods up to its 240-case minimum (264 cs)
- d2 placed parked Inbound Ambrose Fine Foods day 2 block 38 door 2
- d2 PO IG2404 Backdoor Bill's Overstock: 2 plt $1,412
- d2 placed parked Inbound Backdoor Bill's Overstock day 2 block 41 door 1
- d2 PO IG2405 Bulk Basin Foods: 6 plt $2,754
- d2 placed parked Inbound Bulk Basin Foods day 2 block 42 door 2
- d2 PO IG2406 Fairweather Trading Co.: 10 plt $5,232
- d2 topped Fairweather Trading Co. up to its 240-case minimum (240 cs)
- d2 placed parked Inbound Fairweather Trading Co. day 3 block 0 door 1
- d2 PO IG2407 Fairweather Trading Co.: 6 plt $5,016
- d2 topped Fairweather Trading Co. up to its 240-case minimum (264 cs)
- d2 signed recurring Contract_HighVolume
- d2 placed parked Inbound Fairweather Trading Co. day 2 block 43 door 1
- d2 PO IG2408 Anchor Point Foods: 3 plt $1,776
- d2 placed parked Inbound Anchor Point Foods day 2 block 46 door 2
- d2 PO IG2409 Coastal Cargo Exchange: 3 plt $5,280
- d2 topped Coastal Cargo Exchange up to its 240-case minimum (240 cs)
- d2 placed parked Inbound Coastal Cargo Exchange day 3 block 0 door 2
- d2 2 item(s) need a pick face but no free pick slot fits
- d2 PO IG2410 Fairweather Trading Co.: 15 plt $3,360
- d2 topped Fairweather Trading Co. up to its 240-case minimum (240 cs)
- d2 placed parked Inbound Fairweather Trading Co. day 3 block 2 door 2
- d2 PO IG2411 Homestead Market Co.: 1 plt $720
- d2 placed parked Inbound Homestead Market Co. day 2 block 47 door 1
- d2 PO IG2412 Bulk Basin Foods: 2 plt $1,302
- d3 placed parked Inbound Bulk Basin Foods day 3 block 7 door 1
- d3 PO IG3413 Blue Ridge Provisions: 3 plt $3,900
- d3 topped Blue Ridge Provisions up to its 120-case minimum (150 cs)
- d3 placed parked Inbound Blue Ridge Provisions day 3 block 9 door 1
- d3 PO IG3414 Golden Grove Gourmet: 6 plt $12,540
- d3 topped Golden Grove Gourmet up to its 240-case minimum (255 cs)
- d3 placed parked Inbound Golden Grove Gourmet day 3 block 11 door 1
- d3 2 item(s) need a pick face but no free pick slot fits
- d3 released 1 order(s): OG3276 (trailer 7.5 h away; 5.9 h work + 2 h)
- d3 2 item(s) need a pick face but no free pick slot fits
- d3 released 1 order(s): OG3272 (trailer 8.0 h away; 7.9 h work + 2 h)
- d3 signed bulk BULK_Grizzly Ridge Jerky_D3_0
- d3 PO IG3415 Bulk Basin Foods: 6 plt $2,640
- d3 placed parked Inbound Bulk Basin Foods day 3 block 24 door 1
- d3 2 item(s) need a pick face but no free pick slot fits
- d3 PO IG3416 Anchor Point Foods: 2 plt $1,084
- d3 placed parked Inbound Anchor Point Foods day 3 block 39 door 2
- d3 PO IG3417 Bulk Basin Foods: 3 plt $1,184
- d3 placed parked Inbound Bulk Basin Foods day 3 block 41 door 2
- d3 PO IG3418 Backdoor Bill's Overstock: 2 plt $1,336
- d3 placed parked Inbound Backdoor Bill's Overstock day 3 block 42 door 1
- d3 PO IG3419 Bulk Basin Foods: 3 plt $1,376
- d3 placed parked Inbound Bulk Basin Foods day 3 block 43 door 2
- d3 2 item(s) need a pick face but no free pick slot fits
- d3 PO IG3420 Golden Grove Gourmet: 8 plt $11,520
- d3 topped Golden Grove Gourmet up to its 240-case minimum (240 cs)
- d3 placed parked Inbound Golden Grove Gourmet day 4 block 0 door 1
- d4 2 item(s) need a pick face but no free pick slot fits
