# Playtest block 39 — days 1–4

## Score: **92.9 (+20.5)** / 100

| Component | Weight | This block |
|---|---|---|
| On-time (out 100% over 62 plt, 6 shipped, 0 fined | in 100%, 33 of 33 POs at a door on time) | 10% | 100.0 (+10.5) |
| Fill rate | 10% | 100.0 (0.0) |
| Throughput (62 plt vs target 36) | 10% | 100.0 (0.0) |
| Revenue ($144,535) | not scored | 100.0 (0.0) |
| Net Profit (+76,667) | 10% | 100.0 (0.0) |
| Cash health (floor $15,000) | 0% | 100.0 (0.0) |
| Reliability (bugs) | 50% | 85.7 (+38.8) |
| Reputation (0 to 231) | 10% | 100.0 (0.0) |

Orders shipped **6**, late/fined **0**, pallets shipped **62**. Cash $340,345 → $312,373 (-27,972). Stock at cost $0 → $105,739 (offsets stock bought in Net Profit).
Bot did: 5 contracts signed, 36 dock bookings, 6 orders released, 33 POs, 0 rush POs.

## Where the money went

Income **$145,635**. Expenses **$173,607** (stock bought shows as Inventory). Loan principal repaid **$0** (debt, not an expense).

| Income | $ |
|---|---|
| Case Pick | 141,586 |
| Handling | 2,949 |
| Barrier | 1,100 |

| Expense | $ |
|---|---|
| Inventory | 158,466 |
| Wages | 6,394 |
| Maintenance | 4,490 |
| Groundskeeping | 2,112 |
| Lease / Mortgage | 1,980 |
| Pallet Lease and Repair | 128 |
| Loss Prevention | 31 |
| Sanitation | 6 |

## Change since last block
- Fixed / no longer seen: **5**
  - DOOR-DEADLOCK|OG# is Staged but door #'s truck has waited # min with no one loading it. | lane #A: 
  - WARN|[OrderSelectionTaskDriver] 'Employee_Mary Lopez' made no progress on order OG# for # game minutes - handing the task back to the queue.
  - WARN|[OrderSelectionTaskDriver] 'Employee_Deborah Smith' made no progress on order OG# for # game minutes - handing the task back to the queue.
  - WARN|[OrderSelectionTaskDriver] 'Employee_Deborah Smith' made no progress on order OG# for # game minutes - staging the # case(s) picked and freeing the rest.
  - WARN|[OrderSelectionTaskDriver] 'Employee_Melissa Bennett' made no progress on order OG# for # game minutes - handing the task back to the queue.
- New this block: **2**
  - WARN|[OrderSelectionTaskDriver] 'Employee_Kimberly Taylor' made no progress on order OG# for # game minutes - handing the task back to the queue.
  - WARN|[InventoryService] Lane #A claim by pallet jack PltJack_FULL(Clone) (WorkerNew, staging) was held for over #s - treating it as leaked.

## Bugs found (2 distinct, 2 incidents)

| Incidents | Bug |
|---|---|
| 1 | WARN — [OrderSelectionTaskDriver] 'Employee_Kimberly Taylor' made no progress on order OG# for # game minutes - handing the task back to the queue. |
| 1 | WARN — [InventoryService] Lane #A claim by pallet jack PltJack_FULL(Clone) (WorkerNew, staging) was held for over #s - treating it as leaked. |

## Present when the block started (0, not in the score, but they DO count against the step 1 gate)

_Leftovers from the loaded save, seen in the first 15 game minutes. Real save/load bugs: kept out of the score so blocks stay comparable, but a save that loads with them fails the gate until they are fixed._


## First sightings (with stack traces)

- **WARN** (day 2): [OrderSelectionTaskDriver] 'Employee_Kimberly Taylor' made no progress on order OG2395 for 10 game minutes - handing the task back to the queue.
- **WARN** (day 3): [InventoryService] Lane 1A claim by pallet jack PltJack_FULL(Clone) (WorkerNew, staging) was held for over 120s - treating it as leaked.

## Bot actions (first 400)
- d1 signed recurring Contract_Starter
- d1 gave 50 item(s) a pick face
- d1 PO IG1737 Anchor Point Foods: 9 plt $5,581
- d1 placed parked Inbound Anchor Point Foods day 1 block 18 door 1
- d1 PO IG1738 Backdoor Bill's Overstock: 3 plt $2,764
- d1 placed parked Inbound Backdoor Bill's Overstock day 1 block 19 door 2
- d1 PO IG1739 Fairweather Trading Co.: 9 plt $6,729
- d1 placed parked Inbound Fairweather Trading Co. day 1 block 20 door 3
- d1 PO IG1740 Golden Grove Gourmet: 6 plt $11,490
- d1 topped Golden Grove Gourmet up to its 240-case minimum (255 cs)
- d1 signed bulk BULK_Chubby Chipmunk Cookies_D1_0
- d1 placed parked Inbound Golden Grove Gourmet day 1 block 21 door 2
- d1 PO IG1741 Fairweather Trading Co.: 5 plt $6,051
- d1 placed parked Inbound Fairweather Trading Co. day 1 block 23 door 4
- d1 PO IG1742 Ambrose Fine Foods: 5 plt $11,220
- d1 topped Ambrose Fine Foods up to its 240-case minimum (264 cs)
- d1 placed parked Inbound Ambrose Fine Foods day 1 block 24 door 1
- d1 PO IG1743 Homestead Market Co.: 4 plt $3,808
- d1 placed parked Inbound Homestead Market Co. day 1 block 25 door 2
- d1 PO IG1744 Blue Ridge Provisions: 3 plt $3,825
- d1 topped Blue Ridge Provisions up to its 120-case minimum (165 cs)
- d1 placed parked Inbound Blue Ridge Provisions day 1 block 27 door 3
- d1 PO IG1745 Bulk Basin Foods: 17 plt $4,615
- d1 placed parked Inbound Bulk Basin Foods day 1 block 28 door 1
- d1 PO IG1746 Coastal Cargo Exchange: 5 plt $5,148
- d1 topped Coastal Cargo Exchange up to its 240-case minimum (252 cs)
- d1 placed parked Inbound Coastal Cargo Exchange day 1 block 29 door 2
- d1 PO IG1747 Coastal Cargo Exchange: 3 plt $6,000
- d1 topped Coastal Cargo Exchange up to its 240-case minimum (240 cs)
- d1 placed parked Inbound Coastal Cargo Exchange day 1 block 31 door 3
- d1 PO IG1748 Anchor Point Foods: 4 plt $3,264
- d1 placed parked Inbound Anchor Point Foods day 1 block 32 door 4
- d1 booked Chubby Chipmunk Cookies day 2 block 0 door 2 (pallet-only, 14 pallet pick(s) / 4 reach truck(s): stock ready hour 21 + 1.9h of work)
- d1 released 1 order(s): OG4397 (trailer 3.5 h away; 1.9 h work + 2 h)
- d2 released 1 order(s): OG2395 (trailer 5.0 h away; 3.5 h work + 2 h)
- d2 signed bulk BULK_Puff & Stuff Pastries_D2_0
- d2 PO IG2749 Anchor Point Foods: 11 plt $8,160
- d2 placed parked Inbound Anchor Point Foods day 2 block 34 door 2
- d2 PO IG2750 Fairweather Trading Co.: 12 plt $5,534
- d2 topped Fairweather Trading Co. up to its 240-case minimum (250 cs)
- d2 signed recurring Contract_HighVolume
- d2 placed parked Inbound Fairweather Trading Co. day 2 block 36 door 1
- d2 PO IG2751 Ambrose Fine Foods: 5 plt $12,780
- d2 topped Ambrose Fine Foods up to its 240-case minimum (288 cs)
- d2 placed parked Inbound Ambrose Fine Foods day 2 block 37 door 3
- d2 PO IG2752 Bulk Basin Foods: 4 plt $1,240
- d2 placed parked Inbound Bulk Basin Foods day 2 block 38 door 4
- d2 PO IG2753 Fairweather Trading Co.: 7 plt $4,800
- d2 topped Fairweather Trading Co. up to its 240-case minimum (244 cs)
- d2 placed parked Inbound Fairweather Trading Co. day 2 block 39 door 5
- d2 PO IG2754 Anchor Point Foods: 7 plt $4,570
- d2 placed parked Inbound Anchor Point Foods day 2 block 41 door 2
- d2 booked Puff & Stuff Pastries day 3 block 10 door 3 (case-pick, 1 picklist(s) / 5 selector(s), 17 pallet pick(s) / 4 reach truck(s): stock ready hour 50 + 2.3h of work)
- d2 PO IG2755 Backdoor Bill's Overstock: 1 plt $304
- d2 placed parked Inbound Backdoor Bill's Overstock day 2 block 42 door 3
- d2 PO IG2756 Homestead Market Co.: 2 plt $1,920
- d2 placed parked Inbound Homestead Market Co. day 2 block 43 door 3
- d2 PO IG2757 Golden Grove Gourmet: 6 plt $12,480
- d2 topped Golden Grove Gourmet up to its 240-case minimum (240 cs)
- d2 placed parked Inbound Golden Grove Gourmet day 3 block 0 door 1
- d3 released 1 order(s): OG3398 (trailer 4.0 h away; 2.3 h work + 2 h)
- d3 released 1 order(s): OG3396 (trailer 7.0 h away; 5.3 h work + 2 h)
- d3 released 1 order(s): OG3401 (trailer 5.5 h away; 7.8 h work + 2 h)
- d3 signed bulk BULK_Happy Cow Creamery_D3_0
- d3 PO IG3758 Bulk Basin Foods: 1 plt $400
- d3 placed parked Inbound Bulk Basin Foods day 3 block 24 door 1
- d3 PO IG3759 Coastal Cargo Exchange: 7 plt $4,788
- d3 topped Coastal Cargo Exchange up to its 240-case minimum (252 cs)
- d3 placed parked Inbound Coastal Cargo Exchange day 3 block 25 door 1
- d3 PO IG3760 Blue Ridge Provisions: 4 plt $4,320
- d3 placed parked Inbound Blue Ridge Provisions day 3 block 26 door 2
- d3 booked Happy Cow Creamery day 4 block 0 door 4 (case-pick, 1 picklist(s) / 5 selector(s), 11 pallet pick(s) / 4 reach truck(s): stock ready hour 66 + 5.4h of work)
- d3 PO IG3761 Fairweather Trading Co.: 8 plt $4,608
- d3 topped Fairweather Trading Co. up to its 240-case minimum (256 cs)
- d3 placed parked Inbound Fairweather Trading Co. day 3 block 34 door 3
- d3 PO IG3762 Bulk Basin Foods: 2 plt $995
- d3 placed parked Inbound Bulk Basin Foods day 3 block 35 door 4
- d3 PO IG3763 Anchor Point Foods: 3 plt $1,564
- d3 placed parked Inbound Anchor Point Foods day 3 block 36 door 5
- d3 PO IG3764 Blue Ridge Provisions: 2 plt $2,040
- d3 topped Blue Ridge Provisions up to its 120-case minimum (120 cs)
- d3 placed parked Inbound Blue Ridge Provisions day 3 block 37 door 4
- d3 PO IG3765 Golden Grove Gourmet: 7 plt $9,480
- d3 topped Golden Grove Gourmet up to its 240-case minimum (285 cs)
- d3 placed parked Inbound Golden Grove Gourmet day 3 block 39 door 4
- d3 PO IG3766 Homestead Market Co.: 1 plt $624
- d3 placed parked Inbound Homestead Market Co. day 3 block 40 door 1
- d3 PO IG3767 Backdoor Bill's Overstock: 1 plt $1,500
- d3 placed parked Inbound Backdoor Bill's Overstock day 3 block 41 door 1
- d3 released 1 order(s): OG4403 (trailer 3.5 h away; 2.0 h work + 2 h)
- d3 PO IG3768 Bulk Basin Foods: 2 plt $584
- d3 placed parked Inbound Bulk Basin Foods day 3 block 43 door 1
- d3 PO IG3769 Fairweather Trading Co.: 7 plt $5,280
- d3 topped Fairweather Trading Co. up to its 240-case minimum (240 cs)
- d3 placed parked Inbound Fairweather Trading Co. day 4 block 0 door 1
