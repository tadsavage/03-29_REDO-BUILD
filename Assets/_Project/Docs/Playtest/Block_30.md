# Playtest block 30 — days 1–4

## Score: **90.0 (-6.2)** / 100

| Component | Weight | This block |
|---|---|---|
| On-time (out 100% over 42 plt, 6 shipped, 0 fined | in 100%, 26 of 26 POs at a door on time) | 10% | 100.0 (0.0) |
| Fill rate | 10% | 100.0 (0.0) |
| Throughput (54 plt vs target 36) | 10% | 100.0 (0.0) |
| Revenue ($137,416) | not scored | 100.0 (0.0) |
| Net Profit (+66,502) | 10% | 100.0 (0.0) |
| Cash health (floor $15,000) | 0% | 100.0 (0.0) |
| Reliability (bugs) | 50% | 80.0 (-12.3) |
| Reputation (0 to 210) | 10% | 100.0 (0.0) |

Orders shipped **6**, late/fined **0**, pallets shipped **54**. Cash $176,375 → $143,470 (-32,905). Stock at cost $0 → $99,407 (offsets stock bought in Net Profit).
Bot did: 6 contracts signed, 30 dock bookings, 6 orders released, 28 POs, 0 rush POs.

## Where the money went

Income **$137,416**. Expenses **$170,321** (stock bought shows as Inventory). Loan principal repaid **$0** (debt, not an expense).

| Income | $ |
|---|---|
| Case Pick | 134,743 |
| Handling | 2,673 |

| Expense | $ |
|---|---|
| Inventory | 162,171 |
| Wages | 3,128 |
| Maintenance | 2,808 |
| Groundskeeping | 1,094 |
| Lease / Mortgage | 1,026 |
| Pallet Lease and Repair | 63 |
| Loss Prevention | 31 |

## Change since last block
- Fixed / no longer seen: **1**
  - WARN|[OrderSelectionTaskDriver] 'Employee_Kenneth Martinez' made no progress on order OG# for # game minutes - handing the task back to the queue.
- New this block: **3**
  - WARN|[OrderSelectionTaskDriver] 'Employee_Kenneth Martinez' made no progress on order OG# for # game minutes - staging the # case(s) picked and freeing the rest.
  - WARN|[OrderSelectionTaskDriver] 'Employee_Gloria Walker' made no progress on order OG# for # game minutes - staging the # case(s) picked and freeing the rest.
  - WARN|[OrderSelectionTaskDriver] 'Employee_Gloria Walker' made no progress on order OG# for # game minutes - handing the task back to the queue.

## Bugs found (3 distinct, 3 incidents)

| Incidents | Bug |
|---|---|
| 1 | WARN — [OrderSelectionTaskDriver] 'Employee_Kenneth Martinez' made no progress on order OG# for # game minutes - staging the # case(s) picked and freeing the rest. |
| 1 | WARN — [OrderSelectionTaskDriver] 'Employee_Gloria Walker' made no progress on order OG# for # game minutes - staging the # case(s) picked and freeing the rest. |
| 1 | WARN — [OrderSelectionTaskDriver] 'Employee_Gloria Walker' made no progress on order OG# for # game minutes - handing the task back to the queue. |

## Present when the block started (0, not in the score, but they DO count against the step 1 gate)

_Leftovers from the loaded save, seen in the first 15 game minutes. Real save/load bugs: kept out of the score so blocks stay comparable, but a save that loads with them fails the gate until they are fixed._


## First sightings (with stack traces)

- **WARN** (day 3): [OrderSelectionTaskDriver] 'Employee_Kenneth Martinez' made no progress on order OG3365 for 10 game minutes - staging the 18 case(s) picked and freeing the rest.
- **WARN** (day 3): [OrderSelectionTaskDriver] 'Employee_Gloria Walker' made no progress on order OG3360 for 10 game minutes - staging the 45 case(s) picked and freeing the rest.
- **WARN** (day 3): [OrderSelectionTaskDriver] 'Employee_Gloria Walker' made no progress on order OG3360 for 10 game minutes - handing the task back to the queue.

## Bot actions (first 400)
- d1 signed recurring Contract_Starter
- d1 gave 50 item(s) a pick face
- d1 PO IG1643 Anchor Point Foods: 12 plt $7,404
- d1 placed parked Inbound Anchor Point Foods day 1 block 18 door 1
- d1 PO IG1644 Fairweather Trading Co.: 12 plt $8,009
- d1 placed parked Inbound Fairweather Trading Co. day 1 block 19 door 2
- d1 PO IG1645 Coastal Cargo Exchange: 5 plt $6,096
- d1 topped Coastal Cargo Exchange up to its 240-case minimum (296 cs)
- d1 placed parked Inbound Coastal Cargo Exchange day 1 block 26 door 1
- d1 PO IG1646 Backdoor Bill's Overstock: 4 plt $4,492
- d1 signed bulk BULK_The Happy Herd Co._D1_0
- d1 placed parked Inbound Backdoor Bill's Overstock day 1 block 27 door 2
- d1 PO IG1647 Blue Ridge Provisions: 3 plt $3,705
- d1 placed parked Inbound Blue Ridge Provisions day 1 block 30 door 1
- d1 PO IG1648 Golden Grove Gourmet: 6 plt $10,560
- d1 topped Golden Grove Gourmet up to its 240-case minimum (270 cs)
- d1 placed parked Inbound Golden Grove Gourmet day 1 block 30 door 2
- d1 PO IG1649 Bulk Basin Foods: 9 plt $4,364
- d1 placed parked Inbound Bulk Basin Foods day 1 block 32 door 1
- d1 PO IG1650 Homestead Market Co.: 4 plt $4,281
- d1 placed parked Inbound Homestead Market Co. day 1 block 34 door 2
- d1 PO IG1651 Ambrose Fine Foods: 5 plt $11,328
- d1 placed parked Inbound Ambrose Fine Foods day 1 block 37 door 2
- d1 PO IG1652 Coastal Cargo Exchange: 6 plt $7,116
- d1 topped Coastal Cargo Exchange up to its 240-case minimum (288 cs)
- d1 placed parked Inbound Coastal Cargo Exchange day 1 block 38 door 1
- d1 PO IG1653 Blue Ridge Provisions: 3 plt $4,235
- d1 placed parked Inbound Blue Ridge Provisions day 1 block 41 door 2
- d1 PO IG1654 Anchor Point Foods: 4 plt $2,880
- d1 placed parked Inbound Anchor Point Foods day 1 block 42 door 1
- d1 booked The Happy Herd Co. day 2 block 10 door 2 (case-pick, 1 picklist(s) / 3 selector(s), 6 pallet pick(s) / 2 reach truck(s): stock ready hour 26 + 2.6h of work)
- d2 released 1 order(s): OG4361 (trailer 4.5 h away; 2.6 h work + 2 h)
- d2 released 1 order(s): OG2359 (trailer 5.0 h away; 3.2 h work + 2 h)
- d2 signed bulk BULK_Bramble & Bite Berry Co._D2_0
- d2 PO IG2655 Anchor Point Foods: 7 plt $3,640
- d2 placed parked Inbound Anchor Point Foods day 2 block 34 door 2
- d2 PO IG2656 Coastal Cargo Exchange: 9 plt $15,840
- d2 signed recurring Contract_HighVolume
- d2 placed parked Inbound Coastal Cargo Exchange day 2 block 39 door 2
- d2 PO IG2657 Anchor Point Foods: 5 plt $2,800
- d2 placed parked Inbound Anchor Point Foods day 2 block 41 door 1
- d2 PO IG2658 Blue Ridge Provisions: 2 plt $3,000
- d2 topped Blue Ridge Provisions up to its 120-case minimum (200 cs)
- d2 placed parked Inbound Blue Ridge Provisions day 2 block 45 door 1
- d2 PO IG2659 Bulk Basin Foods: 3 plt $1,304
- d2 placed parked Inbound Bulk Basin Foods day 2 block 45 door 2
- d2 PO IG2660 Fairweather Trading Co.: 6 plt $6,750
- d2 topped Fairweather Trading Co. up to its 240-case minimum (270 cs)
- d2 placed parked Inbound Fairweather Trading Co. day 3 block 0 door 1
- d2 PO IG2661 Coastal Cargo Exchange: 3 plt $5,040
- d2 topped Coastal Cargo Exchange up to its 240-case minimum (240 cs)
- d2 placed parked Inbound Coastal Cargo Exchange day 3 block 0 door 2
- d2 booked Bramble & Bite Berry Co. day 3 block 16 door 1 (case-pick, 1 picklist(s) / 3 selector(s), 18 pallet pick(s) / 2 reach truck(s): stock ready hour 52 + 3.1h of work)
- d2 PO IG2662 Homestead Market Co.: 1 plt $1,120
- d2 placed parked Inbound Homestead Market Co. day 2 block 47 door 1
- d2 PO IG2663 Ambrose Fine Foods: 5 plt $10,728
- d2 topped Ambrose Fine Foods up to its 240-case minimum (300 cs)
- d2 placed parked Inbound Ambrose Fine Foods day 3 block 2 door 2
- d3 released 1 order(s): OG4362 (trailer 5.0 h away; 3.1 h work + 2 h)
- d3 released 1 order(s): OG3360 (trailer 9.5 h away; 7.9 h work + 2 h)
- d3 released 1 order(s): OG3365 (trailer 8.0 h away; 10.2 h work + 2 h)
- d3 signed bulk BULK_Happy Cow Creamery_D3_0
- d3 PO IG3664 Blue Ridge Provisions: 4 plt $12,376
- d3 placed parked Inbound Blue Ridge Provisions day 3 block 24 door 2
- d3 PO IG3665 Golden Grove Gourmet: 5 plt $6,600
- d3 topped Golden Grove Gourmet up to its 240-case minimum (275 cs)
- d3 placed parked Inbound Golden Grove Gourmet day 3 block 27 door 2
- d3 PO IG3666 Anchor Point Foods: 1 plt $480
- d3 placed parked Inbound Anchor Point Foods day 3 block 29 door 1
- d3 booked Happy Cow Creamery day 4 block 0 door 2 (case-pick, 1 picklist(s) / 3 selector(s), 6 pallet pick(s) / 2 reach truck(s): stock ready hour 67 + 4.5h of work)
- d3 PO IG3667 Blue Ridge Provisions: 3 plt $2,835
- d3 topped Blue Ridge Provisions up to its 120-case minimum (135 cs)
- d3 placed parked Inbound Blue Ridge Provisions day 3 block 36 door 2
- d3 PO IG3668 Anchor Point Foods: 1 plt $608
- d3 placed parked Inbound Anchor Point Foods day 3 block 38 door 2
- d3 released 1 order(s): OG6367 (trailer 3.5 h away; 1.7 h work + 2 h)
- d3 signed bulk BULK_Fizz-Pop Soda Works_D3_1
- d3 PO IG3669 Coastal Cargo Exchange: 9 plt $9,180
- d4 placed parked Inbound Coastal Cargo Exchange day 4 block 1 door 1
- d4 PO IG4670 Blue Ridge Provisions: 6 plt $5,400
