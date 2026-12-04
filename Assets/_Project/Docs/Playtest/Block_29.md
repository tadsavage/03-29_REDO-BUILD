# Playtest block 29 — days 1–4

## Score: **96.2 (+8.8)** / 100

| Component | Weight | This block |
|---|---|---|
| On-time (out 100% over 64 plt, 7 shipped, 0 fined | in 100%, 32 of 32 POs at a door on time) | 10% | 100.0 (0.0) |
| Fill rate | 10% | 100.0 (+1.0) |
| Throughput (72 plt vs target 36) | 10% | 100.0 (0.0) |
| Revenue ($157,848) | not scored | 100.0 (0.0) |
| Net Profit (+83,861) | 10% | 100.0 (0.0) |
| Cash health (floor $15,000) | 0% | 100.0 (0.0) |
| Reliability (bugs) | 50% | 92.3 (+17.3) |
| Reputation (0 to 247) | 10% | 100.0 (0.0) |

Orders shipped **7**, late/fined **0**, pallets shipped **72**. Cash $176,375 → $143,922 (-32,453). Stock at cost $0 → $116,314 (offsets stock bought in Net Profit).
Bot did: 5 contracts signed, 36 dock bookings, 7 orders released, 32 POs, 0 rush POs.

## Where the money went

Income **$157,848**. Expenses **$190,301** (stock bought shows as Inventory). Loan principal repaid **$0** (debt, not an expense).

| Income | $ |
|---|---|
| Case Pick | 154,436 |
| Handling | 3,412 |

| Expense | $ |
|---|---|
| Inventory | 182,151 |
| Wages | 3,128 |
| Maintenance | 2,808 |
| Groundskeeping | 1,094 |
| Lease / Mortgage | 1,026 |
| Pallet Lease and Repair | 63 |
| Loss Prevention | 31 |

## Change since last block
- Fixed / no longer seen: **1**
  - DOOR-DEADLOCK|OG# is Loading but door #'s truck has waited # min with no one loading it. | lane #A: 
- New this block: **1**
  - WARN|[OrderSelectionTaskDriver] 'Employee_Kenneth Martinez' made no progress on order OG# for # game minutes - handing the task back to the queue.

## Bugs found (1 distinct, 1 incidents)

| Incidents | Bug |
|---|---|
| 1 | WARN — [OrderSelectionTaskDriver] 'Employee_Kenneth Martinez' made no progress on order OG# for # game minutes - handing the task back to the queue. |

## Present when the block started (0, not in the score, but they DO count against the step 1 gate)

_Leftovers from the loaded save, seen in the first 15 game minutes. Real save/load bugs: kept out of the score so blocks stay comparable, but a save that loads with them fails the gate until they are fixed._


## First sightings (with stack traces)

- **WARN** (day 2): [OrderSelectionTaskDriver] 'Employee_Kenneth Martinez' made no progress on order OG2348 for 10 game minutes - handing the task back to the queue.

## Bot actions (first 400)
- d1 signed recurring Contract_Starter
- d1 gave 19 item(s) a pick face
- d1 PO IG1611 Homestead Market Co.: 2 plt $3,096
- d1 placed parked Inbound Homestead Market Co. day 1 block 18 door 1
- d1 PO IG1612 Backdoor Bill's Overstock: 1 plt $272
- d1 placed parked Inbound Backdoor Bill's Overstock day 1 block 19 door 2
- d1 PO IG1613 Fairweather Trading Co.: 12 plt $5,376
- d1 topped Fairweather Trading Co. up to its 240-case minimum (256 cs)
- d1 placed parked Inbound Fairweather Trading Co. day 1 block 20 door 1
- d1 PO IG1614 Fairweather Trading Co.: 7 plt $6,632
- d1 topped Fairweather Trading Co. up to its 240-case minimum (288 cs)
- d1 signed bulk BULK_Odd-Shape Orchards_D1_0
- d1 placed parked Inbound Fairweather Trading Co. day 1 block 21 door 2
- d1 gave 1 item(s) a pick face
- d1 PO IG1615 Anchor Point Foods: 4 plt $2,578
- d1 placed parked Inbound Anchor Point Foods day 1 block 26 door 2
- d1 PO IG1616 Bulk Basin Foods: 11 plt $7,448
- d1 placed parked Inbound Bulk Basin Foods day 1 block 28 door 1
- d1 booked Odd-Shape Orchards day 2 block 0 door 2 (case-pick, 1 picklist(s) / 3 selector(s), 8 pallet pick(s) / 2 reach truck(s): stock ready hour 21 + 2.5h of work)
- d1 PO IG1617 Golden Grove Gourmet: 6 plt $12,795
- d1 topped Golden Grove Gourmet up to its 240-case minimum (255 cs)
- d1 placed parked Inbound Golden Grove Gourmet day 1 block 29 door 2
- d1 PO IG1618 Coastal Cargo Exchange: 7 plt $4,032
- d1 topped Coastal Cargo Exchange up to its 240-case minimum (252 cs)
- d1 placed parked Inbound Coastal Cargo Exchange day 1 block 33 door 2
- d1 PO IG1619 Bulk Basin Foods: 3 plt $1,728
- d1 placed parked Inbound Bulk Basin Foods day 1 block 35 door 1
- d1 released 1 order(s): OG3350 (trailer 4.0 h away; 2.2 h work + 2 h)
- d2 released 1 order(s): OG2348 (trailer 5.0 h away; 3.1 h work + 2 h)
- d2 signed bulk BULK_Cluck & Cover Poultry_D2_1
- d2 gave 1 item(s) a pick face
- d2 PO IG2620 Fairweather Trading Co.: 8 plt $5,120
- d2 topped Fairweather Trading Co. up to its 240-case minimum (256 cs)
- d2 placed parked Inbound Fairweather Trading Co. day 2 block 34 door 2
- d2 PO IG2621 Blue Ridge Provisions: 8 plt $9,120
- d2 placed parked Inbound Blue Ridge Provisions day 2 block 36 door 1
- d2 gave 18 item(s) a pick face
- d2 PO IG2622 Bulk Basin Foods: 10 plt $4,872
- d2 placed parked Inbound Bulk Basin Foods day 2 block 40 door 2
- d2 PO IG2623 Anchor Point Foods: 1 plt $768
- d2 placed parked Inbound Anchor Point Foods day 2 block 42 door 1
- d2 PO IG2624 Coastal Cargo Exchange: 4 plt $6,240
- d2 topped Coastal Cargo Exchange up to its 240-case minimum (280 cs)
- d2 placed parked Inbound Coastal Cargo Exchange day 2 block 43 door 1
- d2 PO IG2625 Fairweather Trading Co.: 7 plt $5,878
- d2 placed parked Inbound Fairweather Trading Co. day 3 block 0 door 1
- d2 PO IG2626 Blue Ridge Provisions: 2 plt $2,280
- d2 topped Blue Ridge Provisions up to its 120-case minimum (120 cs)
- d2 placed parked Inbound Blue Ridge Provisions day 2 block 46 door 1
- d2 booked Cluck & Cover Poultry day 3 block 16 door 2 (case-pick, 1 picklist(s) / 3 selector(s), 23 pallet pick(s) / 2 reach truck(s): stock ready hour 51 + 4.1h of work)
- d2 PO IG2627 Ambrose Fine Foods: 4 plt $12,384
- d2 topped Ambrose Fine Foods up to its 240-case minimum (288 cs)
- d2 signed recurring Contract_HighVolume
- d2 placed parked Inbound Ambrose Fine Foods day 3 block 0 door 2
- d2 gave 6 item(s) a pick face
- d2 PO IG2628 Golden Grove Gourmet: 6 plt $11,195
- d2 placed parked Inbound Golden Grove Gourmet day 3 block 3 door 2
- d2 PO IG2629 Homestead Market Co.: 4 plt $2,412
- d2 placed parked Inbound Homestead Market Co. day 3 block 5 door 1
- d2 PO IG2630 Bulk Basin Foods: 6 plt $2,812
- d2 placed parked Inbound Bulk Basin Foods day 3 block 7 door 2
- d2 PO IG2631 Coastal Cargo Exchange: 4 plt $4,560
- d2 topped Coastal Cargo Exchange up to its 240-case minimum (240 cs)
- d3 placed parked Inbound Coastal Cargo Exchange day 3 block 8 door 1
- d3 PO IG3632 Blue Ridge Provisions: 3 plt $3,540
- d3 placed parked Inbound Blue Ridge Provisions day 3 block 11 door 1
- d3 PO IG3633 Fairweather Trading Co.: 9 plt $5,316
- d3 topped Fairweather Trading Co. up to its 240-case minimum (252 cs)
- d3 placed parked Inbound Fairweather Trading Co. day 3 block 13 door 1
- d3 released 1 order(s): OG3351 (trailer 6.0 h away; 4.1 h work + 2 h)
- d3 PO IG3634 Ambrose Fine Foods: 10 plt $11,040
- d3 topped Ambrose Fine Foods up to its 240-case minimum (240 cs)
- d3 placed parked Inbound Ambrose Fine Foods day 3 block 19 door 1
- d3 PO IG3635 Anchor Point Foods: 1 plt $392
- d3 placed parked Inbound Anchor Point Foods day 3 block 11 door 2
- d3 booked Barnacle Bill's Bait & Bite day 4 block 0 door 2 (case-pick, 1 picklist(s) / 3 selector(s), 10 pallet pick(s) / 2 reach truck(s): stock ready hour 64 + 5.6h of work)
- d3 released 1 order(s): OG3354 (trailer 7.5 h away; 5.8 h work + 2 h)
- d3 released 1 order(s): OG3349 (trailer 8.0 h away; 8.0 h work + 2 h)
- d3 signed bulk BULK_Puff & Stuff Pastries_D3_0
- d3 PO IG3636 Fairweather Trading Co.: 6 plt $5,280
- d3 topped Fairweather Trading Co. up to its 240-case minimum (264 cs)
- d3 placed parked Inbound Fairweather Trading Co. day 3 block 26 door 1
- d3 PO IG3637 Golden Grove Gourmet: 6 plt $12,240
- d3 topped Golden Grove Gourmet up to its 240-case minimum (240 cs)
- d3 placed parked Inbound Golden Grove Gourmet day 3 block 30 door 1
- d3 booked Puff & Stuff Pastries day 4 block 0 door 1 (pallet-only, 9 pallet pick(s) / 2 reach truck(s): stock ready hour 68 + 2.0h of work)
- d3 gave 3 item(s) a pick face
- d3 PO IG3638 Fairweather Trading Co.: 4 plt $7,578
- d3 topped Fairweather Trading Co. up to its 240-case minimum (297 cs)
- d3 placed parked Inbound Fairweather Trading Co. day 3 block 35 door 1
- d3 PO IG3639 Bulk Basin Foods: 2 plt $1,104
- d3 placed parked Inbound Bulk Basin Foods day 3 block 38 door 1
- d3 PO IG3640 Golden Grove Gourmet: 7 plt $11,346
- d3 topped Golden Grove Gourmet up to its 240-case minimum (282 cs)
- d3 placed parked Inbound Golden Grove Gourmet day 3 block 40 door 1
- d3 released 1 order(s): OG4355 (trailer 6.5 h away; 4.8 h work + 2 h)
- d3 PO IG3641 Blue Ridge Provisions: 3 plt $3,645
- d3 topped Blue Ridge Provisions up to its 120-case minimum (135 cs)
- d3 placed parked Inbound Blue Ridge Provisions day 3 block 40 door 2
- d3 released 1 order(s): OG6356 (trailer 6.0 h away; 5.8 h work + 2 h)
- d3 PO IG3642 Ambrose Fine Foods: 3 plt $9,072
- d3 topped Ambrose Fine Foods up to its 240-case minimum (252 cs)
- d3 placed parked Inbound Ambrose Fine Foods day 3 block 42 door 2
