# Playtest block 36 — days 1–4

## Score: **81.4 (-18.6)** / 100

| Component | Weight | This block |
|---|---|---|
| On-time (out 100% over 47 plt, 7 shipped, 0 fined | in 97%, 31 of 32 POs at a door on time) | 10% | 98.4 (-1.6) |
| Fill rate | 10% | 100.0 (0.0) |
| Throughput (75 plt vs target 36) | 10% | 100.0 (0.0) |
| Revenue ($138,765) | not scored | 100.0 (0.0) |
| Net Profit (+64,210) | 10% | 100.0 (0.0) |
| Cash health (floor $15,000) | 0% | 100.0 (0.0) |
| Reliability (bugs) | 50% | 63.2 (-36.8) |
| Reputation (0 to 242) | 10% | 100.0 (0.0) |

Orders shipped **7**, late/fined **0**, pallets shipped **75**. Cash $176,375 → $131,208 (-45,167). Stock at cost $0 → $109,377 (offsets stock bought in Net Profit).
Bot did: 6 contracts signed, 36 dock bookings, 7 orders released, 32 POs, 0 rush POs.

## Where the money went

Income **$138,765**. Expenses **$183,932** (stock bought shows as Inventory). Loan principal repaid **$0** (debt, not an expense).

| Income | $ |
|---|---|
| Case Pick | 136,569 |
| Handling | 2,196 |

| Expense | $ |
|---|---|
| Inventory | 175,782 |
| Wages | 3,128 |
| Maintenance | 2,808 |
| Groundskeeping | 1,094 |
| Lease / Mortgage | 1,026 |
| Pallet Lease and Repair | 63 |
| Loss Prevention | 31 |

## Late orders - state when it came due
- 1 x inbound PO got a door late

- day 2: IG2544: inbound PO got a door late (28 min past its due time).

## Change since last block
- Fixed / no longer seen: **0**
- New this block: **3**
  - TRUCK-STALLED| Truck→PO_IG# state=DepartToApproach #s at (#, #, #)
  - TRUCK-STALLED| Truck→Outbound_Door# state=DepartToApproach #s at (#, #, #)
  - WARN|[AiNavigation] Employee_Mark Smith cannot reach task position at (#, #, #) (path invalid) — abandoning the walk and handing the task back.

## Bugs found (3 distinct, 3 incidents)

| Incidents | Bug |
|---|---|
| 1 | TRUCK-STALLED —  Truck→PO_IG# state=DepartToApproach #s at (#, #, #) |
| 1 | TRUCK-STALLED —  Truck→Outbound_Door# state=DepartToApproach #s at (#, #, #) |
| 1 | WARN — [AiNavigation] Employee_Mark Smith cannot reach task position at (#, #, #) (path invalid) — abandoning the walk and handing the task back. |

## Present when the block started (0, not in the score, but they DO count against the step 1 gate)

_Leftovers from the loaded save, seen in the first 15 game minutes. Real save/load bugs: kept out of the score so blocks stay comparable, but a save that loads with them fails the gate until they are fixed._


## First sightings (with stack traces)

- **WARN** (day 1): [AiNavigation] Employee_Mark Smith cannot reach task position at (2.39, 1.15, 48.31) (path invalid) — abandoning the walk and handing the task back.
- **TRUCK-STALLED** (day 2): TRUCK-STALLED Truck→PO_IG2538 state=DepartToApproach 180s at (-2.0, 0.0, 33.0)
- **TRUCK-STALLED** (day 3): TRUCK-STALLED Truck→Outbound_Door2 state=DepartToApproach 180s at (-12.6, 0.0, 33.0)

## Bot actions (first 400)
- d1 signed recurring Contract_Starter
- d1 gave 26 item(s) a pick face
- d1 PO IG1525 Coastal Cargo Exchange: 5 plt $6,608
- d1 topped Coastal Cargo Exchange up to its 240-case minimum (280 cs)
- d1 placed parked Inbound Coastal Cargo Exchange day 1 block 18 door 1
- d1 PO IG1526 Bulk Basin Foods: 4 plt $1,772
- d1 placed parked Inbound Bulk Basin Foods day 1 block 19 door 2
- d1 PO IG1527 Blue Ridge Provisions: 5 plt $4,409
- d1 placed parked Inbound Blue Ridge Provisions day 1 block 22 door 1
- d1 PO IG1528 Backdoor Bill's Overstock: 1 plt $272
- d1 signed bulk BULK_The Daily Grind Tofu_D1_0
- d1 placed parked Inbound Backdoor Bill's Overstock day 1 block 22 door 2
- d1 PO IG1529 Ambrose Fine Foods: 5 plt $10,800
- d1 topped Ambrose Fine Foods up to its 240-case minimum (240 cs)
- d1 placed parked Inbound Ambrose Fine Foods day 1 block 23 door 2
- d1 PO IG1530 Backdoor Bill's Overstock: 8 plt $13,160
- d1 placed parked Inbound Backdoor Bill's Overstock day 1 block 26 door 1
- d1 booked The Daily Grind Tofu day 1 block 44 door 1 (pallet-only, 6 pallet pick(s) / 2 reach truck(s): stock ready hour 19 + 2.0h of work)
- d1 PO IG1531 Fairweather Trading Co.: 8 plt $6,032
- d1 topped Fairweather Trading Co. up to its 240-case minimum (270 cs)
- d1 placed parked Inbound Fairweather Trading Co. day 1 block 27 door 2
- d1 PO IG1532 Bulk Basin Foods: 4 plt $2,442
- d1 placed parked Inbound Bulk Basin Foods day 1 block 32 door 1
- d1 PO IG1533 Homestead Market Co.: 2 plt $1,185
- d1 placed parked Inbound Homestead Market Co. day 1 block 33 door 2
- d1 PO IG1534 Anchor Point Foods: 2 plt $1,168
- d1 placed parked Inbound Anchor Point Foods day 1 block 35 door 1
- d1 released 1 order(s): OG2271 (trailer 4.0 h away; 2.0 h work + 2 h)
- d1 signed bulk BULK_Fizz-Pop Soda Works_D1_1
- d1 gave 2 item(s) a pick face
- d1 PO IG1535 Golden Grove Gourmet: 7 plt $14,175
- d1 placed parked Inbound Golden Grove Gourmet day 2 block 0 door 1
- d1 PO IG1536 Bulk Basin Foods: 1 plt $520
- d1 placed parked Inbound Bulk Basin Foods day 1 block 46 door 2
- d1 PO IG1537 Fairweather Trading Co.: 8 plt $4,864
- d1 topped Fairweather Trading Co. up to its 240-case minimum (256 cs)
- d1 placed parked Inbound Fairweather Trading Co. day 2 block 0 door 2
- d1 booked Fizz-Pop Soda Works day 2 block 18 door 2 (case-pick, 1 picklist(s) / 3 selector(s), 9 pallet pick(s) / 2 reach truck(s): stock ready hour 30 + 2.7h of work)
- d2 released 1 order(s): OG3272 (trailer 4.5 h away; 2.7 h work + 2 h)
- d2 released 1 order(s): OG2269 (trailer 6.0 h away; 4.2 h work + 2 h)
- d2 signed bulk BULK_The Cracker Barrel Caravan_D2_0
- d2 gave 1 item(s) a pick face
- d2 PO IG2538 Homestead Market Co.: 11 plt $20,064
- d2 signed recurring Contract_HighVolume
- d2 placed parked Inbound Homestead Market Co. day 2 block 34 door 2
- d2 gave 18 item(s) a pick face
- d2 PO IG2539 Fairweather Trading Co.: 10 plt $9,219
- d2 placed parked Inbound Fairweather Trading Co. day 2 block 35 door 1
- d2 gave 1 item(s) a pick face
- d2 PO IG2540 Bulk Basin Foods: 19 plt $9,044
- d2 placed parked Inbound Bulk Basin Foods day 3 block 0 door 1
- d2 PO IG2541 Homestead Market Co.: 6 plt $6,044
- d2 placed parked Inbound Homestead Market Co. day 2 block 41 door 2
- d2 PO IG2542 Coastal Cargo Exchange: 7 plt $4,032
- d2 topped Coastal Cargo Exchange up to its 240-case minimum (252 cs)
- d2 placed parked Inbound Coastal Cargo Exchange day 2 block 42 door 1
- d2 PO IG2543 Golden Grove Gourmet: 6 plt $10,260
- d2 placed parked Inbound Golden Grove Gourmet day 3 block 0 door 2
- d2 PO IG2544 Homestead Market Co.: 1 plt $1,672
- d2 placed parked Inbound Homestead Market Co. day 2 block 45 door 2
- d2 booked The Cracker Barrel Caravan day 3 block 10 door 2 (case-pick, 1 picklist(s) / 3 selector(s), 10 pallet pick(s) / 2 reach truck(s): stock ready hour 50 + 2.7h of work)
- d2 PO IG2545 Ambrose Fine Foods: 4 plt $11,700
- d2 topped Ambrose Fine Foods up to its 240-case minimum (312 cs)
- d2 placed parked Inbound Ambrose Fine Foods day 3 block 4 door 2
- d2 PO IG2546 Anchor Point Foods: 1 plt $720
- d2 placed parked Inbound Anchor Point Foods day 2 block 47 door 1
- d2 PO IG2547 Blue Ridge Provisions: 3 plt $3,645
- d2 topped Blue Ridge Provisions up to its 120-case minimum (135 cs)
- d3 placed parked Inbound Blue Ridge Provisions day 3 block 7 door 2
- d3 released 1 order(s): OG3273 (trailer 4.5 h away; 2.7 h work + 2 h)
- d3 PO IG3548 Fairweather Trading Co.: 15 plt $3,600
- d3 topped Fairweather Trading Co. up to its 240-case minimum (240 cs)
- d3 placed parked Inbound Fairweather Trading Co. day 3 block 13 door 1
- d3 released 1 order(s): OG3274 (trailer 7.0 h away; 5.0 h work + 2 h)
- d3 released 1 order(s): OG3270 (trailer 7.5 h away; 8.1 h work + 2 h)
- d3 signed bulk BULK_Crunch-Time Cereals_D3_0
- d3 PO IG3549 Bulk Basin Foods: 1 plt $440
- d3 placed parked Inbound Bulk Basin Foods day 3 block 24 door 1
- d3 PO IG3550 Anchor Point Foods: 6 plt $2,520
- d3 placed parked Inbound Anchor Point Foods day 3 block 25 door 1
- d3 booked Crunch-Time Cereals day 4 block 0 door 2 (pallet-only, 7 pallet pick(s) / 2 reach truck(s): stock ready hour 66 + 5.8h of work)
- d3 gave 2 item(s) a pick face
- d3 PO IG3551 Bulk Basin Foods: 1 plt $96
- d3 placed parked Inbound Bulk Basin Foods day 3 block 39 door 2
- d3 PO IG3552 Ambrose Fine Foods: 10 plt $9,840
- d3 topped Ambrose Fine Foods up to its 240-case minimum (240 cs)
- d3 placed parked Inbound Ambrose Fine Foods day 3 block 40 door 2
- d3 PO IG3553 Fairweather Trading Co.: 4 plt $7,204
- d3 topped Fairweather Trading Co. up to its 240-case minimum (263 cs)
- d3 placed parked Inbound Fairweather Trading Co. day 3 block 41 door 1
- d3 PO IG3554 Golden Grove Gourmet: 5 plt $6,050
- d3 topped Golden Grove Gourmet up to its 240-case minimum (275 cs)
- d3 placed parked Inbound Golden Grove Gourmet day 3 block 44 door 1
- d3 PO IG3555 Bulk Basin Foods: 4 plt $1,712
- d3 placed parked Inbound Bulk Basin Foods day 4 block 0 door 1
- d3 PO IG3556 Homestead Market Co.: 1 plt $513
- d3 placed parked Inbound Homestead Market Co. day 3 block 47 door 2
- d3 released 1 order(s): OG4278 (trailer 4.0 h away; 2.2 h work + 2 h)
