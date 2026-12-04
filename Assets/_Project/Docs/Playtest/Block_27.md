# Playtest block 27 — days 1–4

## Score: **92.9 (-2.9)** / 100

| Component | Weight | This block |
|---|---|---|
| On-time (out 100% over 36 plt, 5 shipped, 0 fined | in 100%, 32 of 32 POs at a door on time) | 10% | 100.0 (0.0) |
| Fill rate | 10% | 100.0 (+0.5) |
| Throughput (57 plt vs target 36) | 10% | 100.0 (+41.7) |
| Revenue ($91,621) | not scored | 100.0 (0.0) |
| Net Profit (+45,542) | 10% | 100.0 (0.0) |
| Cash health (floor $15,000) | 0% | 100.0 (0.0) |
| Reliability (bugs) | 50% | 85.7 (-14.3) |
| Reputation (0 to 214) | 10% | 100.0 (0.0) |

Orders shipped **5**, late/fined **0**, pallets shipped **57**. Cash $178,075 → $116,976 (-61,099). Stock at cost $0 → $106,641 (offsets stock bought in Net Profit).
Bot did: 4 contracts signed, 34 dock bookings, 5 orders released, 32 POs, 0 rush POs.

## Where the money went

Income **$91,621**. Expenses **$152,720** (stock bought shows as Inventory). Loan principal repaid **$0** (debt, not an expense).

| Income | $ |
|---|---|
| Case Pick | 89,897 |
| Handling | 1,724 |

| Expense | $ |
|---|---|
| Inventory | 144,596 |
| Wages | 3,128 |
| Maintenance | 2,782 |
| Groundskeeping | 1,094 |
| Lease / Mortgage | 1,026 |
| Pallet Lease and Repair | 63 |
| Loss Prevention | 31 |

## Change since last block
- Fixed / no longer seen: **0**
- New this block: **2**
  - WARN|[OrderSelectionTaskDriver] 'Employee_Gloria Walker' made no progress on order OG# for # game minutes - staging the # case(s) picked and freeing the rest.
  - WARN|[OrderSelectionTaskDriver] 'Employee_Kenneth Martinez' made no progress on order OG# for # game minutes - staging the # case(s) picked and freeing the rest.

## Bugs found (2 distinct, 2 incidents)

| Incidents | Bug |
|---|---|
| 1 | WARN — [OrderSelectionTaskDriver] 'Employee_Gloria Walker' made no progress on order OG# for # game minutes - staging the # case(s) picked and freeing the rest. |
| 1 | WARN — [OrderSelectionTaskDriver] 'Employee_Kenneth Martinez' made no progress on order OG# for # game minutes - staging the # case(s) picked and freeing the rest. |

## Present when the block started (0, not in the score, but they DO count against the step 1 gate)

_Leftovers from the loaded save, seen in the first 15 game minutes. Real save/load bugs: kept out of the score so blocks stay comparable, but a save that loads with them fails the gate until they are fixed._


## First sightings (with stack traces)

- **WARN** (day 3): [OrderSelectionTaskDriver] 'Employee_Gloria Walker' made no progress on order OG3333 for 10 game minutes - staging the 3 case(s) picked and freeing the rest.
- **WARN** (day 3): [OrderSelectionTaskDriver] 'Employee_Kenneth Martinez' made no progress on order OG3329 for 10 game minutes - staging the 77 case(s) picked and freeing the rest.

## Bot actions (first 400)
- d1 signed recurring Contract_Starter
- d1 gave 27 item(s) a pick face
- d1 PO IG1545 Homestead Market Co.: 2 plt $2,489
- d1 placed parked Inbound Homestead Market Co. day 1 block 18 door 1
- d1 PO IG1546 Bulk Basin Foods: 4 plt $2,268
- d1 placed parked Inbound Bulk Basin Foods day 1 block 19 door 2
- d1 PO IG1547 Bulk Basin Foods: 3 plt $1,922
- d1 placed parked Inbound Bulk Basin Foods day 1 block 20 door 1
- d1 PO IG1548 Ambrose Fine Foods: 5 plt $10,296
- d1 topped Ambrose Fine Foods up to its 240-case minimum (264 cs)
- d1 signed bulk BULK_Barnacle Bill's Bait & Bite_D1_0
- d1 placed parked Inbound Ambrose Fine Foods day 1 block 22 door 1
- d1 gave 2 item(s) a pick face
- d1 PO IG1549 Backdoor Bill's Overstock: 2 plt $2,520
- d1 placed parked Inbound Backdoor Bill's Overstock day 1 block 23 door 2
- d1 PO IG1550 Golden Grove Gourmet: 10 plt $13,625
- d1 placed parked Inbound Golden Grove Gourmet day 1 block 25 door 2
- d1 PO IG1551 Blue Ridge Provisions: 4 plt $5,550
- d1 placed parked Inbound Blue Ridge Provisions day 1 block 26 door 1
- d1 PO IG1552 Homestead Market Co.: 6 plt $5,280
- d1 placed parked Inbound Homestead Market Co. day 1 block 29 door 1
- d1 PO IG1553 Bulk Basin Foods: 2 plt $960
- d1 placed parked Inbound Bulk Basin Foods day 1 block 32 door 2
- d1 booked Barnacle Bill's Bait & Bite day 2 block 0 door 2 (case-pick, 1 picklist(s) / 3 selector(s), 12 pallet pick(s) / 2 reach truck(s): stock ready hour 20 + 3.9h of work)
- d1 PO IG1554 Fairweather Trading Co.: 8 plt $6,471
- d1 topped Fairweather Trading Co. up to its 240-case minimum (255 cs)
- d1 placed parked Inbound Fairweather Trading Co. day 1 block 33 door 1
- d1 PO IG1555 Anchor Point Foods: 2 plt $1,168
- d1 placed parked Inbound Anchor Point Foods day 1 block 34 door 2
- d1 PO IG1556 Fairweather Trading Co.: 6 plt $5,808
- d1 topped Fairweather Trading Co. up to its 240-case minimum (264 cs)
- d1 placed parked Inbound Fairweather Trading Co. day 1 block 36 door 2
- d1 released 1 order(s): OG2330 (trailer 5.5 h away; 3.9 h work + 2 h)
- d2 released 1 order(s): OG2328 (trailer 5.0 h away; 3.4 h work + 2 h)
- d2 gave 14 item(s) a pick face
- d2 PO IG2557 Blue Ridge Provisions: 2 plt $2,400
- d2 topped Blue Ridge Provisions up to its 120-case minimum (120 cs)
- d2 placed parked Inbound Blue Ridge Provisions day 2 block 36 door 1
- d2 PO IG2558 Coastal Cargo Exchange: 7 plt $4,032
- d2 topped Coastal Cargo Exchange up to its 240-case minimum (252 cs)
- d2 placed parked Inbound Coastal Cargo Exchange day 2 block 37 door 2
- d2 PO IG2559 Fairweather Trading Co.: 8 plt $5,698
- d2 topped Fairweather Trading Co. up to its 240-case minimum (270 cs)
- d2 placed parked Inbound Fairweather Trading Co. day 2 block 38 door 1
- d2 PO IG2560 Golden Grove Gourmet: 7 plt $12,780
- d2 topped Golden Grove Gourmet up to its 240-case minimum (270 cs)
- d2 signed recurring Contract_HighVolume
- d2 placed parked Inbound Golden Grove Gourmet day 2 block 42 door 2
- d2 gave 4 item(s) a pick face
- d2 PO IG2561 Homestead Market Co.: 1 plt $1,080
- d2 placed parked Inbound Homestead Market Co. day 2 block 44 door 1
- d2 PO IG2562 Fairweather Trading Co.: 6 plt $5,376
- d2 topped Fairweather Trading Co. up to its 240-case minimum (252 cs)
- d2 placed parked Inbound Fairweather Trading Co. day 3 block 0 door 1
- d2 PO IG2563 Coastal Cargo Exchange: 4 plt $4,800
- d2 topped Coastal Cargo Exchange up to its 240-case minimum (240 cs)
- d2 placed parked Inbound Coastal Cargo Exchange day 2 block 45 door 1
- d2 PO IG2564 Anchor Point Foods: 2 plt $1,244
- d2 placed parked Inbound Anchor Point Foods day 3 block 0 door 2
- d2 PO IG2565 Blue Ridge Provisions: 3 plt $3,645
- d2 topped Blue Ridge Provisions up to its 120-case minimum (135 cs)
- d2 placed parked Inbound Blue Ridge Provisions day 3 block 2 door 2
- d2 PO IG2566 Backdoor Bill's Overstock: 1 plt $288
- d2 placed parked Inbound Backdoor Bill's Overstock day 2 block 47 door 2
- d2 PO IG2567 Bulk Basin Foods: 8 plt $3,664
- d3 placed parked Inbound Bulk Basin Foods day 3 block 4 door 1
- d3 released 1 order(s): OG3329 (trailer 7.0 h away; 5.1 h work + 2 h)
- d3 released 1 order(s): OG3333 (trailer 5.5 h away; 7.2 h work + 2 h)
- d3 signed bulk BULK_Cluck & Cover Poultry_D3_0
- d3 PO IG3568 Fairweather Trading Co.: 8 plt $3,840
- d3 topped Fairweather Trading Co. up to its 240-case minimum (256 cs)
- d3 placed parked Inbound Fairweather Trading Co. day 3 block 24 door 1
- d3 PO IG3569 Blue Ridge Provisions: 4 plt $5,040
- d3 placed parked Inbound Blue Ridge Provisions day 3 block 25 door 2
- d3 booked Cluck & Cover Poultry day 4 block 0 door 1 (pallet-only, 9 pallet pick(s) / 2 reach truck(s): stock ready hour 66 + 4.5h of work)
- d3 gave 1 item(s) a pick face
- d3 PO IG3570 Blue Ridge Provisions: 2 plt $2,800
- d3 topped Blue Ridge Provisions up to its 120-case minimum (200 cs)
- d3 placed parked Inbound Blue Ridge Provisions day 3 block 34 door 2
- d3 PO IG3571 Bulk Basin Foods: 1 plt $160
- d3 placed parked Inbound Bulk Basin Foods day 3 block 36 door 2
- d3 2 item(s) need a pick face but no free pick slot fits
- d3 PO IG3572 Golden Grove Gourmet: 6 plt $10,350
- d3 topped Golden Grove Gourmet up to its 240-case minimum (285 cs)
- d3 placed parked Inbound Golden Grove Gourmet day 3 block 37 door 2
- d3 PO IG3573 Bulk Basin Foods: 6 plt $3,826
- d3 placed parked Inbound Bulk Basin Foods day 3 block 41 door 2
- d3 PO IG3574 Blue Ridge Provisions: 2 plt $2,160
- d3 topped Blue Ridge Provisions up to its 120-case minimum (120 cs)
- d3 placed parked Inbound Blue Ridge Provisions day 3 block 42 door 1
- d3 PO IG3575 Ambrose Fine Foods: 4 plt $12,480
- d3 topped Ambrose Fine Foods up to its 240-case minimum (240 cs)
- d3 placed parked Inbound Ambrose Fine Foods day 3 block 44 door 1
- d3 PO IG3576 Homestead Market Co.: 1 plt $576
- d3 placed parked Inbound Homestead Market Co. day 3 block 45 door 2
- d3 released 1 order(s): OG6335 (trailer 4.0 h away; 2.0 h work + 2 h)
- d3 2 item(s) need a pick face but no free pick slot fits
