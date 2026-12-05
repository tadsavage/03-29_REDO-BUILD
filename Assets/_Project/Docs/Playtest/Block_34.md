# Playtest block 34 — days 1–4

## Score: **96.2 (0.0)** / 100

| Component | Weight | This block |
|---|---|---|
| On-time (out 100% over 57 plt, 5 shipped, 0 fined | in 100%, 35 of 35 POs at a door on time) | 10% | 100.0 (0.0) |
| Fill rate | 10% | 100.0 (0.0) |
| Throughput (57 plt vs target 36) | 10% | 100.0 (0.0) |
| Revenue ($156,126) | not scored | 100.0 (0.0) |
| Net Profit (+62,245) | 10% | 100.0 (0.0) |
| Cash health (floor $15,000) | 0% | 100.0 (0.0) |
| Reliability (bugs) | 50% | 92.3 (0.0) |
| Reputation (0 to 241) | 10% | 100.0 (0.0) |

Orders shipped **5**, late/fined **0**, pallets shipped **57**. Cash $176,375 → $151,656 (-24,719). Stock at cost $0 → $86,964 (offsets stock bought in Net Profit).
Bot did: 5 contracts signed, 38 dock bookings, 6 orders released, 35 POs, 0 rush POs.

## Where the money went

Income **$156,126**. Expenses **$180,845** (stock bought shows as Inventory). Loan principal repaid **$0** (debt, not an expense).

| Income | $ |
|---|---|
| Case Pick | 153,192 |
| Handling | 2,934 |

| Expense | $ |
|---|---|
| Inventory | 172,695 |
| Wages | 3,128 |
| Maintenance | 2,808 |
| Groundskeeping | 1,094 |
| Lease / Mortgage | 1,026 |
| Pallet Lease and Repair | 63 |
| Loss Prevention | 31 |

## Change since last block
- Fixed / no longer seen: **1**
  - WARN|[OrderSelectionTaskDriver] 'Employee_Kenneth Martinez' made no progress on order OG# for # game minutes - handing the task back to the queue.
- New this block: **1**
  - WARN|[ReceiverReceivingWorkflow] Arrival callback fired for pallet #-cc##d#e-ba#c## but the employee is #m away (max #m) — refusing to start receiving.

## Bugs found (1 distinct, 1 incidents)

| Incidents | Bug |
|---|---|
| 1 | WARN — [ReceiverReceivingWorkflow] Arrival callback fired for pallet #-cc##d#e-ba#c## but the employee is #m away (max #m) — refusing to start receiving. |

## Present when the block started (0, not in the score, but they DO count against the step 1 gate)

_Leftovers from the loaded save, seen in the first 15 game minutes. Real save/load bugs: kept out of the score so blocks stay comparable, but a save that loads with them fails the gate until they are fixed._


## First sightings (with stack traces)

- **WARN** (day 2): [ReceiverReceivingWorkflow] Arrival callback fired for pallet 50b8571b-cc43-4d9e-ba9c-9eb13f93a011 but the employee is 24.2m away (max 4.5m) — refusing to start receiving.

## Bot actions (first 400)
- d1 signed recurring Contract_Starter
- d1 gave 28 item(s) a pick face
- d1 PO IG1463 Bulk Basin Foods: 6 plt $3,288
- d1 placed parked Inbound Bulk Basin Foods day 1 block 18 door 1
- d1 PO IG1464 Bulk Basin Foods: 4 plt $2,498
- d1 placed parked Inbound Bulk Basin Foods day 1 block 19 door 2
- d1 PO IG1465 Fairweather Trading Co.: 9 plt $6,466
- d1 topped Fairweather Trading Co. up to its 240-case minimum (281 cs)
- d1 placed parked Inbound Fairweather Trading Co. day 1 block 22 door 1
- d1 PO IG1466 Ambrose Fine Foods: 4 plt $10,200
- d1 topped Ambrose Fine Foods up to its 240-case minimum (264 cs)
- d1 signed bulk BULK_Caffeine Fiend Coffee_D1_0
- d1 placed parked Inbound Ambrose Fine Foods day 1 block 22 door 2
- d1 PO IG1467 Bulk Basin Foods: 1 plt $128
- d1 placed parked Inbound Bulk Basin Foods day 1 block 25 door 2
- d1 PO IG1468 Fairweather Trading Co.: 5 plt $8,183
- d1 topped Fairweather Trading Co. up to its 240-case minimum (291 cs)
- d1 placed parked Inbound Fairweather Trading Co. day 1 block 26 door 2
- d1 PO IG1469 Blue Ridge Provisions: 3 plt $3,810
- d1 topped Blue Ridge Provisions up to its 120-case minimum (150 cs)
- d1 placed parked Inbound Blue Ridge Provisions day 1 block 28 door 1
- d1 PO IG1470 Homestead Market Co.: 10 plt $5,700
- d1 placed parked Inbound Homestead Market Co. day 1 block 30 door 1
- d1 PO IG1471 Homestead Market Co.: 1 plt $1,920
- d1 placed parked Inbound Homestead Market Co. day 1 block 30 door 2
- d1 PO IG1472 Anchor Point Foods: 2 plt $1,216
- d1 placed parked Inbound Anchor Point Foods day 1 block 31 door 2
- d1 PO IG1473 Ambrose Fine Foods: 6 plt $17,136
- d1 placed parked Inbound Ambrose Fine Foods day 1 block 33 door 2
- d1 PO IG1474 Coastal Cargo Exchange: 4 plt $4,800
- d1 topped Coastal Cargo Exchange up to its 240-case minimum (240 cs)
- d1 placed parked Inbound Coastal Cargo Exchange day 1 block 37 door 1
- d1 PO IG1475 Backdoor Bill's Overstock: 1 plt $272
- d1 placed parked Inbound Backdoor Bill's Overstock day 1 block 37 door 2
- d1 PO IG1476 Homestead Market Co.: 1 plt $486
- d1 placed parked Inbound Homestead Market Co. day 1 block 38 door 2
- d1 booked Caffeine Fiend Coffee day 2 block 10 door 2 (case-pick, 1 picklist(s) / 3 selector(s), 15 pallet pick(s) / 2 reach truck(s): stock ready hour 23 + 5.0h of work)
- d1 PO IG1477 Golden Grove Gourmet: 6 plt $15,660
- d1 topped Golden Grove Gourmet up to its 240-case minimum (270 cs)
- d1 placed parked Inbound Golden Grove Gourmet day 1 block 39 door 2
- d1 released 1 order(s): OG2250 (trailer 7.0 h away; 5.0 h work + 2 h)
- d2 signed recurring Contract_HighVolume
- d2 gave 22 item(s) a pick face
- d2 PO IG2478 Bulk Basin Foods: 7 plt $3,262
- d2 placed parked Inbound Bulk Basin Foods day 2 block 13 door 1
- d2 PO IG2479 Ambrose Fine Foods: 6 plt $10,656
- d2 topped Ambrose Fine Foods up to its 240-case minimum (252 cs)
- d2 placed parked Inbound Ambrose Fine Foods day 2 block 18 door 1
- d2 PO IG2480 Homestead Market Co.: 3 plt $3,372
- d2 placed parked Inbound Homestead Market Co. day 2 block 21 door 2
- d2 PO IG2481 Golden Grove Gourmet: 6 plt $10,440
- d2 topped Golden Grove Gourmet up to its 240-case minimum (280 cs)
- d2 placed parked Inbound Golden Grove Gourmet day 2 block 22 door 1
- d2 PO IG2482 Backdoor Bill's Overstock: 2 plt $2,840
- d2 placed parked Inbound Backdoor Bill's Overstock day 2 block 23 door 2
- d2 PO IG2483 Fairweather Trading Co.: 9 plt $5,712
- d2 topped Fairweather Trading Co. up to its 240-case minimum (240 cs)
- d2 placed parked Inbound Fairweather Trading Co. day 2 block 25 door 2
- d2 PO IG2484 Homestead Market Co.: 1 plt $544
- d2 placed parked Inbound Homestead Market Co. day 2 block 26 door 1
- d2 PO IG2485 Anchor Point Foods: 1 plt $720
- d2 placed parked Inbound Anchor Point Foods day 2 block 27 door 1
- d2 released 1 order(s): OG2248 (trailer 6.5 h away; 4.9 h work + 2 h)
- d2 PO IG2486 Coastal Cargo Exchange: 7 plt $4,284
- d2 topped Coastal Cargo Exchange up to its 240-case minimum (252 cs)
- d2 placed parked Inbound Coastal Cargo Exchange day 2 block 28 door 1
- d2 signed bulk BULK_The Happy Herd Co._D2_1
- d2 PO IG2487 Backdoor Bill's Overstock: 6 plt $9,600
- d2 placed parked Inbound Backdoor Bill's Overstock day 2 block 34 door 2
- d2 PO IG2488 Golden Grove Gourmet: 9 plt $10,395
- d2 placed parked Inbound Golden Grove Gourmet day 2 block 38 door 2
- d2 booked The Happy Herd Co. day 3 block 12 door 1 (case-pick, 1 picklist(s) / 3 selector(s), 16 pallet pick(s) / 2 reach truck(s): stock ready hour 49 + 5.0h of work)
- d2 PO IG2489 Fairweather Trading Co.: 7 plt $5,614
- d2 topped Fairweather Trading Co. up to its 240-case minimum (261 cs)
- d2 placed parked Inbound Fairweather Trading Co. day 2 block 42 door 1
- d2 PO IG2490 Bulk Basin Foods: 1 plt $640
- d2 placed parked Inbound Bulk Basin Foods day 2 block 44 door 2
- d2 PO IG2491 Anchor Point Foods: 1 plt $672
- d2 placed parked Inbound Anchor Point Foods day 2 block 45 door 2
- d2 PO IG2492 Homestead Market Co.: 2 plt $2,158
- d2 placed parked Inbound Homestead Market Co. day 2 block 46 door 2
- d2 PO IG2493 Blue Ridge Provisions: 3 plt $3,915
- d2 topped Blue Ridge Provisions up to its 120-case minimum (135 cs)
- d2 placed parked Inbound Blue Ridge Provisions day 3 block 0 door 1
- d2 released 1 order(s): OG3253 (trailer 6.5 h away; 5.0 h work + 2 h)
- d3 released 1 order(s): OG3251 (trailer 12.5 h away; 10.9 h work + 2 h)
- d3 released 1 order(s): OG3249 (trailer 13.0 h away; 13.2 h work + 2 h)
- d3 signed bulk BULK_Neon Nectar Juice Co._D3_0
- d3 PO IG3494 Golden Grove Gourmet: 5 plt $5,500
- d3 topped Golden Grove Gourmet up to its 240-case minimum (275 cs)
- d3 placed parked Inbound Golden Grove Gourmet day 3 block 24 door 1
- d3 PO IG3495 Fairweather Trading Co.: 9 plt $4,896
- d3 placed parked Inbound Fairweather Trading Co. day 3 block 25 door 2
- d3 booked Neon Nectar Juice Co. day 4 block 6 door 1 (pallet-only, 13 pallet pick(s) / 2 reach truck(s): stock ready hour 67 + 7.8h of work)
- d3 PO IG3496 Homestead Market Co.: 1 plt $432
- d3 placed parked Inbound Homestead Market Co. day 3 block 36 door 1
- d3 PO IG3497 Fairweather Trading Co.: 6 plt $5,280
- d3 topped Fairweather Trading Co. up to its 240-case minimum (264 cs)
- d3 placed parked Inbound Fairweather Trading Co. day 3 block 37 door 1
- d3 released 1 order(s): OG5256 (trailer 6.0 h away; 4.0 h work + 2 h)
