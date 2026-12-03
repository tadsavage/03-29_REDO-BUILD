# Playtest block 26 — days 1–4

## Score: **95.0 (-4.8)** / 100

| Component | Weight | This block |
|---|---|---|
| On-time (out 100% over 30 plt, 5 shipped, 0 fined | in 100%, 33 of 33 POs at a door on time) | 10% | 100.0 (0.0) |
| Fill rate | 10% | 100.0 (+1.1) |
| Throughput (32 plt vs target 36) | 10% | 88.9 (-11.1) |
| Revenue ($133,303) | not scored | 100.0 (0.0) |
| Net Profit (+88,147) | 10% | 100.0 (0.0) |
| Cash health (floor $15,000) | 0% | 100.0 (0.0) |
| Reliability (bugs) | 50% | 92.3 (-7.7) |
| Reputation (0 to 225) | 10% | 100.0 (0.0) |

Orders shipped **5**, late/fined **0**, pallets shipped **32**. Cash $176,375 → $144,535 (-31,840). Stock at cost $0 → $119,987 (offsets stock bought in Net Profit).
Bot did: 4 contracts signed, 36 dock bookings, 6 orders released, 33 POs, 0 rush POs.

## Where the money went

Income **$133,303**. Expenses **$165,143** (stock bought shows as Inventory). Loan principal repaid **$0** (debt, not an expense).

| Income | $ |
|---|---|
| Case Pick | 129,314 |
| Handling | 3,989 |

| Expense | $ |
|---|---|
| Inventory | 156,993 |
| Wages | 3,128 |
| Maintenance | 2,808 |
| Groundskeeping | 1,094 |
| Lease / Mortgage | 1,026 |
| Pallet Lease and Repair | 63 |
| Loss Prevention | 31 |

## Change since last block
- Fixed / no longer seen: **0**
- New this block: **1**
  - WARN|[OrderSelectionTaskDriver] 'Employee_Kenneth Martinez': could not reach the mouth of lane #A (try #/#) - waiting, then trying again.

## Bugs found (1 distinct, 1 incidents)

| Incidents | Bug |
|---|---|
| 1 | WARN — [OrderSelectionTaskDriver] 'Employee_Kenneth Martinez': could not reach the mouth of lane #A (try #/#) - waiting, then trying again. |

## Present when the block started (0, not in the score, but they DO count against the step 1 gate)

_Leftovers from the loaded save, seen in the first 15 game minutes. Real save/load bugs: kept out of the score so blocks stay comparable, but a save that loads with them fails the gate until they are fixed._


## First sightings (with stack traces)

- **WARN** (day 3): [OrderSelectionTaskDriver] 'Employee_Kenneth Martinez': could not reach the mouth of lane 2A (try 1/4) - waiting, then trying again.

## Bot actions (first 400)
- d1 signed recurring Contract_Starter
- d1 gave 50 item(s) a pick face
- d1 PO IG1430 Backdoor Bill's Overstock: 3 plt $3,232
- d1 placed parked Inbound Backdoor Bill's Overstock day 1 block 18 door 1
- d1 PO IG1431 Homestead Market Co.: 4 plt $4,281
- d1 placed parked Inbound Homestead Market Co. day 1 block 19 door 2
- d1 PO IG1432 Ambrose Fine Foods: 5 plt $12,108
- d1 topped Ambrose Fine Foods up to its 240-case minimum (300 cs)
- d1 placed parked Inbound Ambrose Fine Foods day 1 block 20 door 1
- d1 PO IG1433 Anchor Point Foods: 9 plt $5,666
- d1 signed bulk BULK_The Big Cheese Inc._D1_0
- d1 placed parked Inbound Anchor Point Foods day 1 block 22 door 2
- d1 PO IG1434 Bulk Basin Foods: 7 plt $3,484
- d1 placed parked Inbound Bulk Basin Foods day 1 block 24 door 1
- d1 PO IG1435 Blue Ridge Provisions: 5 plt $6,855
- d1 placed parked Inbound Blue Ridge Provisions day 1 block 28 door 2
- d1 PO IG1436 Coastal Cargo Exchange: 5 plt $5,400
- d1 topped Coastal Cargo Exchange up to its 240-case minimum (252 cs)
- d1 placed parked Inbound Coastal Cargo Exchange day 1 block 29 door 1
- d1 PO IG1437 Homestead Market Co.: 2 plt $1,280
- d1 placed parked Inbound Homestead Market Co. day 1 block 32 door 2
- d1 PO IG1438 Golden Grove Gourmet: 6 plt $10,275
- d1 topped Golden Grove Gourmet up to its 240-case minimum (255 cs)
- d1 placed parked Inbound Golden Grove Gourmet day 1 block 33 door 1
- d1 PO IG1439 Fairweather Trading Co.: 10 plt $8,664
- d1 placed parked Inbound Fairweather Trading Co. day 1 block 34 door 2
- d1 booked The Big Cheese Inc. day 2 block 4 door 2 (pallet-only, 3 pallet pick(s) / 2 reach truck(s): stock ready hour 24 + 1.8h of work)
- d1 PO IG1440 Coastal Cargo Exchange: 3 plt $5,760
- d1 topped Coastal Cargo Exchange up to its 240-case minimum (240 cs)
- d1 placed parked Inbound Coastal Cargo Exchange day 1 block 37 door 1
- d1 released 1 order(s): OG4240 (trailer 3.5 h away; 1.8 h work + 2 h)
- d2 released 1 order(s): OG2238 (trailer 12.0 h away; 10.3 h work + 2 h)
- d2 PO IG2441 Bulk Basin Foods: 4 plt $1,433
- d2 placed parked Inbound Bulk Basin Foods day 2 block 36 door 2
- d2 PO IG2442 Anchor Point Foods: 2 plt $968
- d2 placed parked Inbound Anchor Point Foods day 2 block 39 door 2
- d2 PO IG2443 Blue Ridge Provisions: 2 plt $4,171
- d2 placed parked Inbound Blue Ridge Provisions day 2 block 40 door 1
- d2 PO IG2444 Ambrose Fine Foods: 4 plt $11,520
- d2 topped Ambrose Fine Foods up to its 240-case minimum (240 cs)
- d2 signed recurring Contract_HighVolume
- d2 placed parked Inbound Ambrose Fine Foods day 2 block 41 door 2
- d2 PO IG2445 Homestead Market Co.: 2 plt $1,232
- d2 placed parked Inbound Homestead Market Co. day 2 block 42 door 1
- d2 PO IG2446 Backdoor Bill's Overstock: 1 plt $272
- d2 placed parked Inbound Backdoor Bill's Overstock day 2 block 44 door 1
- d2 PO IG2447 Fairweather Trading Co.: 11 plt $5,904
- d2 topped Fairweather Trading Co. up to its 240-case minimum (254 cs)
- d2 placed parked Inbound Fairweather Trading Co. day 3 block 0 door 1
- d2 PO IG2448 Blue Ridge Provisions: 4 plt $3,714
- d2 topped Blue Ridge Provisions up to its 120-case minimum (138 cs)
- d2 placed parked Inbound Blue Ridge Provisions day 2 block 45 door 1
- d2 PO IG2449 Bulk Basin Foods: 5 plt $1,528
- d2 placed parked Inbound Bulk Basin Foods day 3 block 0 door 2
- d2 PO IG2450 Coastal Cargo Exchange: 6 plt $6,000
- d2 topped Coastal Cargo Exchange up to its 240-case minimum (264 cs)
- d2 placed parked Inbound Coastal Cargo Exchange day 3 block 4 door 2
- d2 PO IG2451 Anchor Point Foods: 3 plt $2,140
- d3 placed parked Inbound Anchor Point Foods day 3 block 7 door 1
- d3 PO IG3452 Golden Grove Gourmet: 8 plt $11,520
- d3 topped Golden Grove Gourmet up to its 240-case minimum (240 cs)
- d3 placed parked Inbound Golden Grove Gourmet day 3 block 8 door 2
- d3 PO IG3453 Ambrose Fine Foods: 10 plt $9,360
- d3 topped Ambrose Fine Foods up to its 240-case minimum (240 cs)
- d3 placed parked Inbound Ambrose Fine Foods day 3 block 9 door 1
- d3 booked Barnacle Bill's Bait & Bite day 3 block 38 door 1 (case-pick, 2 picklist(s) / 3 selector(s), 10 pallet pick(s) / 2 reach truck(s): stock ready hour 59 + 6.2h of work)
- d3 released 1 order(s): OG3243 (trailer 12.0 h away; 10.3 h work + 2 h)
- d3 released 2 order(s): OG3239 (trailer 12.5 h away; 12.6 h work + 2 h); OG4244 (trailer 14.5 h away; 15.0 h work + 2 h)
- d3 signed bulk BULK_Odd-Shape Orchards_D3_0
- d3 PO IG3454 Bulk Basin Foods: 7 plt $1,400
- d3 placed parked Inbound Bulk Basin Foods day 3 block 24 door 1
- d3 PO IG3455 Anchor Point Foods: 9 plt $5,472
- d3 placed parked Inbound Anchor Point Foods day 3 block 25 door 2
- d3 booked Odd-Shape Orchards day 4 block 14 door 2 (pallet-only, 16 pallet pick(s) / 2 reach truck(s): stock ready hour 67 + 11.6h of work)
- d3 PO IG3456 Bulk Basin Foods: 5 plt $2,326
- d3 placed parked Inbound Bulk Basin Foods day 3 block 38 door 2
- d3 PO IG3457 Homestead Market Co.: 2 plt $972
- d3 placed parked Inbound Homestead Market Co. day 3 block 35 door 1
- d3 PO IG3458 Coastal Cargo Exchange: 7 plt $4,032
- d3 topped Coastal Cargo Exchange up to its 240-case minimum (252 cs)
- d3 placed parked Inbound Coastal Cargo Exchange day 3 block 42 door 2
- d3 PO IG3459 Golden Grove Gourmet: 6 plt $12,240
- d3 topped Golden Grove Gourmet up to its 240-case minimum (240 cs)
- d3 placed parked Inbound Golden Grove Gourmet day 4 block 0 door 1
- d3 PO IG3460 Blue Ridge Provisions: 2 plt $2,280
- d3 topped Blue Ridge Provisions up to its 120-case minimum (120 cs)
- d3 placed parked Inbound Blue Ridge Provisions day 3 block 46 door 1
- d3 PO IG3461 Anchor Point Foods: 2 plt $960
- d3 placed parked Inbound Anchor Point Foods day 4 block 0 door 2
- d3 PO IG3462 Homestead Market Co.: 1 plt $544
- d3 placed parked Inbound Homestead Market Co. day 3 block 47 door 2
- d4 released 1 order(s): OG4245 (trailer 7.0 h away; 5.0 h work + 2 h)
