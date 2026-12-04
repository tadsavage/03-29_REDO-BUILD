# Playtest block 28 — days 1–4

## Score: **87.4 (-5.5)** / 100

| Component | Weight | This block |
|---|---|---|
| On-time (out 100% over 35 plt, 4 shipped, 0 fined | in 100%, 34 of 34 POs at a door on time) | 10% | 100.0 (0.0) |
| Fill rate | 10% | 99.0 (-1.0) |
| Throughput (39 plt vs target 36) | 10% | 100.0 (0.0) |
| Revenue ($150,176) | not scored | 100.0 (0.0) |
| Net Profit (+74,599) | 10% | 100.0 (0.0) |
| Cash health (floor $15,000) | 0% | 100.0 (0.0) |
| Reliability (bugs) | 50% | 75.0 (-10.7) |
| Reputation (0 to 236) | 10% | 100.0 (0.0) |

Orders shipped **4**, late/fined **0**, pallets shipped **39**. Cash $178,075 → $128,413 (-49,662). Stock at cost $0 → $124,261 (offsets stock bought in Net Profit).
Bot did: 4 contracts signed, 36 dock bookings, 5 orders released, 34 POs, 0 rush POs.

## Where the money went

Income **$150,176**. Expenses **$199,838** (stock bought shows as Inventory). Loan principal repaid **$0** (debt, not an expense).

| Income | $ |
|---|---|
| Case Pick | 147,379 |
| Handling | 2,797 |

| Expense | $ |
|---|---|
| Inventory | 191,714 |
| Wages | 3,128 |
| Maintenance | 2,782 |
| Groundskeeping | 1,094 |
| Lease / Mortgage | 1,026 |
| Pallet Lease and Repair | 63 |
| Loss Prevention | 31 |

## Change since last block
- Fixed / no longer seen: **2**
  - WARN|[OrderSelectionTaskDriver] 'Employee_Gloria Walker' made no progress on order OG# for # game minutes - staging the # case(s) picked and freeing the rest.
  - WARN|[OrderSelectionTaskDriver] 'Employee_Kenneth Martinez' made no progress on order OG# for # game minutes - staging the # case(s) picked and freeing the rest.
- New this block: **1**
  - DOOR-DEADLOCK|OG# is Loading but door #'s truck has waited # min with no one loading it. | lane #A: 

## Bugs found (1 distinct, 1 incidents)

| Incidents | Bug |
|---|---|
| 1 | DOOR-DEADLOCK — OG# is Loading but door #'s truck has waited # min with no one loading it.  —  lane #A:  |

## Present when the block started (0, not in the score, but they DO count against the step 1 gate)

_Leftovers from the loaded save, seen in the first 15 game minutes. Real save/load bugs: kept out of the score so blocks stay comparable, but a save that loads with them fails the gate until they are fixed._


## First sightings (with stack traces)

- **DOOR-DEADLOCK** (day 3): OG3343 is Loading but door 2's truck has waited 90 min with no one loading it. | lane 2A: 

## Bot actions (first 400)
- d1 signed recurring Contract_Starter
- d1 gave 27 item(s) a pick face
- d1 PO IG1577 Anchor Point Foods: 9 plt $5,568
- d1 placed parked Inbound Anchor Point Foods day 1 block 18 door 1
- d1 PO IG1578 Fairweather Trading Co.: 7 plt $6,048
- d1 topped Fairweather Trading Co. up to its 240-case minimum (255 cs)
- d1 placed parked Inbound Fairweather Trading Co. day 1 block 19 door 2
- d1 PO IG1579 Ambrose Fine Foods: 6 plt $13,236
- d1 placed parked Inbound Ambrose Fine Foods day 1 block 24 door 1
- d1 PO IG1580 Coastal Cargo Exchange: 4 plt $6,240
- d1 topped Coastal Cargo Exchange up to its 240-case minimum (280 cs)
- d1 placed parked Inbound Coastal Cargo Exchange day 1 block 24 door 2
- d1 PO IG1581 Golden Grove Gourmet: 5 plt $6,325
- d1 topped Golden Grove Gourmet up to its 240-case minimum (275 cs)
- d1 placed parked Inbound Golden Grove Gourmet day 1 block 27 door 2
- d1 PO IG1582 Backdoor Bill's Overstock: 2 plt $2,960
- d1 placed parked Inbound Backdoor Bill's Overstock day 1 block 28 door 1
- d1 PO IG1583 Homestead Market Co.: 2 plt $2,648
- d1 placed parked Inbound Homestead Market Co. day 1 block 30 door 1
- d1 PO IG1584 Coastal Cargo Exchange: 5 plt $7,020
- d1 topped Coastal Cargo Exchange up to its 240-case minimum (260 cs)
- d1 placed parked Inbound Coastal Cargo Exchange day 1 block 31 door 2
- d1 PO IG1585 Blue Ridge Provisions: 2 plt $2,400
- d1 topped Blue Ridge Provisions up to its 120-case minimum (120 cs)
- d1 placed parked Inbound Blue Ridge Provisions day 1 block 32 door 1
- d1 PO IG1586 Blue Ridge Provisions: 2 plt $3,611
- d1 placed parked Inbound Blue Ridge Provisions day 1 block 34 door 1
- d2 released 1 order(s): OG2338 (trailer 6.5 h away; 4.6 h work + 2 h)
- d2 signed bulk BULK_Neon Nectar Juice Co._D2_0
- d2 gave 1 item(s) a pick face
- d2 PO IG2587 Golden Grove Gourmet: 11 plt $23,265
- d2 placed parked Inbound Golden Grove Gourmet day 2 block 34 door 2
- d2 PO IG2588 Ambrose Fine Foods: 4 plt $11,520
- d2 placed parked Inbound Ambrose Fine Foods day 2 block 41 door 2
- d2 booked Neon Nectar Juice Co. day 3 block 8 door 2 (case-pick, 1 picklist(s) / 3 selector(s), 14 pallet pick(s) / 2 reach truck(s): stock ready hour 49 + 2.4h of work)
- d2 gave 20 item(s) a pick face (2 more have no free pick slot)
- d2 PO IG2589 Golden Grove Gourmet: 7 plt $12,240
- d2 topped Golden Grove Gourmet up to its 240-case minimum (240 cs)
- d2 placed parked Inbound Golden Grove Gourmet day 2 block 42 door 1
- d2 2 item(s) need a pick face but no free pick slot fits
- d2 PO IG2590 Anchor Point Foods: 8 plt $4,628
- d2 signed recurring Contract_HighVolume
- d2 placed parked Inbound Anchor Point Foods day 3 block 0 door 1
- d2 PO IG2591 Ambrose Fine Foods: 5 plt $9,876
- d2 topped Ambrose Fine Foods up to its 240-case minimum (300 cs)
- d2 placed parked Inbound Ambrose Fine Foods day 2 block 44 door 2
- d2 PO IG2592 Fairweather Trading Co.: 11 plt $5,956
- d2 placed parked Inbound Fairweather Trading Co. day 3 block 0 door 2
- d2 PO IG2593 Bulk Basin Foods: 10 plt $4,497
- d2 placed parked Inbound Bulk Basin Foods day 3 block 6 door 1
- d2 2 item(s) need a pick face but no free pick slot fits
- d2 PO IG2594 Blue Ridge Provisions: 4 plt $5,416
- d2 placed parked Inbound Blue Ridge Provisions day 3 block 13 door 1
- d2 PO IG2595 Backdoor Bill's Overstock: 2 plt $512
- d2 placed parked Inbound Backdoor Bill's Overstock day 3 block 16 door 1
- d3 released 1 order(s): OG3340 (trailer 4.0 h away; 2.4 h work + 2 h)
- d3 PO IG3596 Homestead Market Co.: 4 plt $2,974
- d3 placed parked Inbound Homestead Market Co. day 3 block 18 door 1
- d3 2 item(s) need a pick face but no free pick slot fits
- d3 PO IG3597 Coastal Cargo Exchange: 6 plt $4,476
- d3 topped Coastal Cargo Exchange up to its 240-case minimum (240 cs)
- d3 placed parked Inbound Coastal Cargo Exchange day 3 block 18 door 2
- d3 released 1 order(s): OG3343 (trailer 9.5 h away; 7.7 h work + 2 h)
- d3 PO IG3598 Anchor Point Foods: 2 plt $1,060
- d3 placed parked Inbound Anchor Point Foods day 3 block 21 door 1
- d3 released 1 order(s): OG3339 (trailer 10.0 h away; 9.8 h work + 2 h)
- d3 PO IG3599 Golden Grove Gourmet: 6 plt $10,530
- d3 topped Golden Grove Gourmet up to its 240-case minimum (270 cs)
- d3 placed parked Inbound Golden Grove Gourmet day 3 block 22 door 2
- d3 2 item(s) need a pick face but no free pick slot fits
- d3 signed bulk BULK_Happy Cow Creamery_D3_0
- d3 PO IG3600 Bulk Basin Foods: 8 plt $1,600
- d3 placed parked Inbound Bulk Basin Foods day 3 block 24 door 1
- d3 PO IG3601 Homestead Market Co.: 6 plt $6,720
- d3 placed parked Inbound Homestead Market Co. day 3 block 26 door 2
- d3 PO IG3602 Anchor Point Foods: 2 plt $1,536
- d3 placed parked Inbound Anchor Point Foods day 3 block 30 door 1
- d3 booked Happy Cow Creamery day 4 block 0 door 1 (case-pick, 1 picklist(s) / 3 selector(s), 15 pallet pick(s) / 2 reach truck(s): stock ready hour 67 + 4.7h of work)
- d3 2 item(s) need a pick face but no free pick slot fits
- d3 PO IG3603 Anchor Point Foods: 3 plt $1,910
- d3 placed parked Inbound Anchor Point Foods day 3 block 35 door 1
- d3 PO IG3604 Backdoor Bill's Overstock: 3 plt $2,736
- d3 placed parked Inbound Backdoor Bill's Overstock day 3 block 37 door 1
- d3 PO IG3605 Fairweather Trading Co.: 10 plt $4,864
- d3 topped Fairweather Trading Co. up to its 240-case minimum (256 cs)
- d3 placed parked Inbound Fairweather Trading Co. day 3 block 38 door 2
- d3 PO IG3606 Blue Ridge Provisions: 2 plt $3,729
- d3 placed parked Inbound Blue Ridge Provisions day 3 block 39 door 1
- d3 PO IG3607 Bulk Basin Foods: 4 plt $1,950
- d3 placed parked Inbound Bulk Basin Foods day 3 block 41 door 1
- d3 PO IG3608 Homestead Market Co.: 2 plt $1,792
- d3 placed parked Inbound Homestead Market Co. day 3 block 44 door 1
- d3 released 1 order(s): OG4345 (trailer 4.5 h away; 2.7 h work + 2 h)
- d3 PO IG3609 Anchor Point Foods: 3 plt $2,031
- d3 placed parked Inbound Anchor Point Foods day 3 block 45 door 2
- d3 2 item(s) need a pick face but no free pick slot fits
- d3 PO IG3610 Ambrose Fine Foods: 4 plt $9,840
- d3 topped Ambrose Fine Foods up to its 240-case minimum (240 cs)
- d3 placed parked Inbound Ambrose Fine Foods day 4 block 0 door 2
