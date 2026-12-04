# Playtest block 25 — days 1–4

## Score: **100.0 (+15.0)** / 100

| Component | Weight | This block |
|---|---|---|
| On-time (out 100% over 25 plt, 5 shipped, 0 fined | in 100%, 29 of 29 POs at a door on time) | 10% | 100.0 (0.0) |
| Fill rate | 10% | 100.0 (+3.2) |
| Throughput (36 plt vs target 36) | 10% | 100.0 (0.0) |
| Revenue ($107,446) | not scored | 100.0 (0.0) |
| Net Profit (+46,438) | 10% | 100.0 (0.0) |
| Cash health (floor $15,000) | 0% | 100.0 (0.0) |
| Reliability (bugs) | 50% | 100.0 (+29.4) |
| Reputation (0 to 204) | 10% | 100.0 (0.0) |

Orders shipped **5**, late/fined **0**, pallets shipped **36**. Cash $178,075 → $130,948 (-47,127). Stock at cost $0 → $91,015 (offsets stock bought in Net Profit).

Bot did: 5 contracts signed, 32 dock bookings, 6 orders released, 29 POs, 0 rush POs.

## Where the money went

Income **$107,446**. Expenses **$154,573** (stock bought shows as Inventory). Loan principal repaid **$0** (debt, not an expense).

| Income | $ |
|---|---|
| Case Pick | 105,403 |
| Handling | 2,043 |

| Expense | $ |
|---|---|
| Inventory | 143,861 |
| Wages | 3,128 |
| Maintenance | 2,820 |
| Racking | 2,550 |

| Groundskeeping | 1,094 |
| Lease / Mortgage | 1,026 |
| Pallet Lease and Repair | 63 |
| Loss Prevention | 31 |

## Change since last block
- Fixed / no longer seen: **3**
  - OVERLAP| Pallet_#_Slot#_Tier# & Pallet_#_Slot#_Tier# @(#, #)
  - WARN|[OrderSelectionTaskDriver] 'Employee_Kenneth Martinez' made no progress on order OG# for # game minutes - handing the task back to the queue.
  - WARN|[OrderSelectionTaskDriver] 'Employee_Gloria Walker' made no progress on order OG# for # game minutes - staging the # case(s) picked and freeing the rest.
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
- d1 gave 26 item(s) a pick face
- d1 PO IG1486 Backdoor Bill's Overstock: 2 plt $2,960
- d1 placed parked Inbound Backdoor Bill's Overstock day 1 block 18 door 1
- d1 PO IG1487 Blue Ridge Provisions: 5 plt $4,961
- d1 placed parked Inbound Blue Ridge Provisions day 1 block 19 door 2
- d1 PO IG1488 Fairweather Trading Co.: 9 plt $6,740
- d1 topped Fairweather Trading Co. up to its 240-case minimum (268 cs)
- d1 placed parked Inbound Fairweather Trading Co. day 1 block 20 door 1
- d1 PO IG1489 Bulk Basin Foods: 4 plt $2,580
- d1 signed bulk BULK_The Big Cheese Inc._D1_0
- d1 placed parked Inbound Bulk Basin Foods day 1 block 23 door 2
- d1 gave 1 item(s) a pick face
- d1 PO IG1490 Bulk Basin Foods: 3 plt $1,768
- d1 placed parked Inbound Bulk Basin Foods day 1 block 26 door 1
- d1 PO IG1491 Coastal Cargo Exchange: 9 plt $10,800
- d1 placed parked Inbound Coastal Cargo Exchange day 1 block 26 door 2
- d1 PO IG1492 Ambrose Fine Foods: 6 plt $15,048
- d1 placed parked Inbound Ambrose Fine Foods day 1 block 28 door 1
- d1 booked The Big Cheese Inc. day 2 block 0 door 2 (pallet-only, 12 pallet pick(s) / 2 reach truck(s): stock ready hour 19 + 2.2h of work)
- d1 PO IG1493 Golden Grove Gourmet: 7 plt $14,250
- d1 topped Golden Grove Gourmet up to its 240-case minimum (270 cs)
- d1 placed parked Inbound Golden Grove Gourmet day 1 block 32 door 1
- d1 PO IG1494 Homestead Market Co.: 3 plt $3,320
- d1 placed parked Inbound Homestead Market Co. day 1 block 32 door 2
- d1 PO IG1495 Anchor Point Foods: 2 plt $1,440
- d1 placed parked Inbound Anchor Point Foods day 1 block 34 door 2
- d1 released 1 order(s): OG2309 (trailer 4.0 h away; 2.2 h work + 2 h)
- d2 released 1 order(s): OG2307 (trailer 5.0 h away; 3.2 h work + 2 h)
- d2 signed bulk BULK_Crunch-Time Cereals_D2_0
- d2 PO IG2496 Bulk Basin Foods: 9 plt $3,600
- d2 placed parked Inbound Bulk Basin Foods day 2 block 34 door 2
- d2 booked Crunch-Time Cereals day 3 block 2 door 2 (case-pick, 1 picklist(s) / 3 selector(s), 8 pallet pick(s) / 2 reach truck(s): stock ready hour 47 + 1.8h of work)
- d2 gave 23 item(s) a pick face
- d2 PO IG2497 Coastal Cargo Exchange: 6 plt $7,376
- d2 placed parked Inbound Coastal Cargo Exchange day 2 block 36 door 1
- d2 PO IG2498 Blue Ridge Provisions: 3 plt $3,930
- d2 topped Blue Ridge Provisions up to its 120-case minimum (139 cs)
- d2 placed parked Inbound Blue Ridge Provisions day 2 block 40 door 1
- d2 PO IG2499 Homestead Market Co.: 4 plt $4,489
- d2 placed parked Inbound Homestead Market Co. day 2 block 40 door 2
- d2 PO IG2500 Bulk Basin Foods: 9 plt $4,512
- d2 signed recurring Contract_HighVolume
- d2 placed parked Inbound Bulk Basin Foods day 2 block 42 door 1
- d2 PO IG2501 Anchor Point Foods: 2 plt $1,216
- d2 placed parked Inbound Anchor Point Foods day 2 block 43 door 2
- d2 PO IG2502 Homestead Market Co.: 2 plt $1,248
- d2 placed parked Inbound Homestead Market Co. day 2 block 45 door 2
- d2 PO IG2503 Golden Grove Gourmet: 5 plt $6,600
- d2 topped Golden Grove Gourmet up to its 240-case minimum (275 cs)
- d2 placed parked Inbound Golden Grove Gourmet day 3 block 0 door 1
- d2 released 1 order(s): OG3310 (trailer 3.5 h away; 1.8 h work + 2 h)
- d2 PO IG2504 Ambrose Fine Foods: 4 plt $10,956
- d2 placed parked Inbound Ambrose Fine Foods day 3 block 4 door 1
- d2 PO IG2505 Fairweather Trading Co.: 8 plt $6,039
- d2 topped Fairweather Trading Co. up to its 240-case minimum (254 cs)
- d2 placed parked Inbound Fairweather Trading Co. day 3 block 7 door 1
- d2 PO IG2506 Backdoor Bill's Overstock: 1 plt $272
- d2 placed parked Inbound Backdoor Bill's Overstock day 2 block 47 door 2
- d3 PO IG3507 Coastal Cargo Exchange: 5 plt $5,688
- d3 topped Coastal Cargo Exchange up to its 240-case minimum (256 cs)
- d3 placed parked Inbound Coastal Cargo Exchange day 3 block 8 door 2
- d3 PO IG3508 Backdoor Bill's Overstock: 1 plt $1,600
- d3 placed parked Inbound Backdoor Bill's Overstock day 3 block 12 door 2
- d3 PO IG3509 Bulk Basin Foods: 2 plt $1,016
- d3 placed parked Inbound Bulk Basin Foods day 3 block 13 door 1
- d3 released 1 order(s): OG3308 (trailer 7.0 h away; 5.4 h work + 2 h)
- d3 released 1 order(s): OG3313 (trailer 5.5 h away; 7.8 h work + 2 h)
- d3 signed bulk BULK_Pony Express Oats_D3_0
- d3 PO IG3510 Homestead Market Co.: 3 plt $6,156
- d3 placed parked Inbound Homestead Market Co. day 3 block 24 door 1
- d3 PO IG3511 Ambrose Fine Foods: 10 plt $9,600
- d3 topped Ambrose Fine Foods up to its 240-case minimum (240 cs)
- d3 placed parked Inbound Ambrose Fine Foods day 3 block 25 door 2
- d3 booked Pony Express Oats day 4 block 4 door 1 (case-pick, 1 picklist(s) / 3 selector(s), 6 pallet pick(s) / 2 reach truck(s): stock ready hour 67 + 6.2h of work)
- d3 PO IG3512 Fairweather Trading Co.: 8 plt $4,352
- d3 topped Fairweather Trading Co. up to its 240-case minimum (256 cs)
- d3 placed parked Inbound Fairweather Trading Co. day 3 block 34 door 2
- d3 PO IG3513 Bulk Basin Foods: 1 plt $576
- d3 placed parked Inbound Bulk Basin Foods day 3 block 40 door 2
- d3 PO IG3514 Anchor Point Foods: 1 plt $768
- d3 placed parked Inbound Anchor Point Foods day 3 block 41 door 2
- d3 released 1 order(s): OG4315 (trailer 5.0 h away; 3.5 h work + 2 h)

