# Playtest block 33 — days 1–4

## Score: **96.2 (+3.3)** / 100

| Component | Weight | This block |
|---|---|---|
| On-time (out 100% over 39 plt, 6 shipped, 0 fined | in 100%, 27 of 27 POs at a door on time) | 10% | 100.0 (0.0) |
| Fill rate | 10% | 100.0 (0.0) |
| Throughput (49 plt vs target 36) | 10% | 100.0 (0.0) |
| Revenue ($108,267) | not scored | 100.0 (0.0) |
| Net Profit (+57,237) | 10% | 100.0 (0.0) |
| Cash health (floor $15,000) | 0% | 100.0 (0.0) |
| Reliability (bugs) | 50% | 92.3 (+6.6) |
| Reputation (0 to 199) | 10% | 100.0 (0.0) |

Orders shipped **6**, late/fined **0**, pallets shipped **49**. Cash $176,375 → $136,052 (-40,323). Stock at cost $0 → $97,560 (offsets stock bought in Net Profit).
Bot did: 6 contracts signed, 31 dock bookings, 6 orders released, 29 POs, 0 rush POs.

## Where the money went

Income **$108,267**. Expenses **$148,590** (stock bought shows as Inventory). Loan principal repaid **$0** (debt, not an expense).

| Income | $ |
|---|---|
| Case Pick | 105,584 |
| Handling | 2,683 |

| Expense | $ |
|---|---|
| Inventory | 140,440 |
| Wages | 3,128 |
| Maintenance | 2,808 |
| Groundskeeping | 1,094 |
| Lease / Mortgage | 1,026 |
| Pallet Lease and Repair | 63 |
| Loss Prevention | 31 |

## Change since last block
- Fixed / no longer seen: **1**
  - WARN|[OrderSelectionTaskDriver] 'Employee_Kenneth Martinez' made no progress on order OG# for # game minutes - staging the # case(s) picked and freeing the rest.
- New this block: **0**

## Bugs found (1 distinct, 1 incidents)

| Incidents | Bug |
|---|---|
| 1 | WARN — [OrderSelectionTaskDriver] 'Employee_Kenneth Martinez' made no progress on order OG# for # game minutes - handing the task back to the queue. |

## Present when the block started (0, not in the score, but they DO count against the step 1 gate)

_Leftovers from the loaded save, seen in the first 15 game minutes. Real save/load bugs: kept out of the score so blocks stay comparable, but a save that loads with them fails the gate until they are fixed._


## First sightings (with stack traces)

- **WARN** (day 2): [OrderSelectionTaskDriver] 'Employee_Kenneth Martinez' made no progress on order OG4030 for 10 game minutes - handing the task back to the queue.

## Bot actions (first 400)
- d1 signed recurring Contract_Starter
- d1 gave 50 item(s) a pick face
- d1 PO IG1350 Golden Grove Gourmet: 6 plt $11,035
- d1 topped Golden Grove Gourmet up to its 240-case minimum (245 cs)
- d1 placed parked Inbound Golden Grove Gourmet day 1 block 18 door 1
- d1 PO IG1351 Fairweather Trading Co.: 9 plt $6,569
- d1 placed parked Inbound Fairweather Trading Co. day 1 block 19 door 2
- d1 PO IG1352 Anchor Point Foods: 9 plt $5,666
- d1 placed parked Inbound Anchor Point Foods day 1 block 22 door 1
- d1 PO IG1353 Homestead Market Co.: 4 plt $4,281
- d1 signed bulk BULK_Mama Tomato Sauces_D1_0
- d1 placed parked Inbound Homestead Market Co. day 1 block 25 door 2
- d1 PO IG1354 Bulk Basin Foods: 8 plt $3,612
- d1 placed parked Inbound Bulk Basin Foods day 1 block 28 door 1
- d1 PO IG1355 Ambrose Fine Foods: 5 plt $11,076
- d1 topped Ambrose Fine Foods up to its 240-case minimum (252 cs)
- d1 placed parked Inbound Ambrose Fine Foods day 1 block 28 door 2
- d1 PO IG1356 Backdoor Bill's Overstock: 7 plt $10,032
- d1 placed parked Inbound Backdoor Bill's Overstock day 1 block 32 door 2
- d1 PO IG1357 Golden Grove Gourmet: 5 plt $10,320
- d1 topped Golden Grove Gourmet up to its 240-case minimum (240 cs)
- d1 placed parked Inbound Golden Grove Gourmet day 1 block 34 door 1
- d1 PO IG1358 Blue Ridge Provisions: 3 plt $3,705
- d1 topped Blue Ridge Provisions up to its 120-case minimum (165 cs)
- d1 placed parked Inbound Blue Ridge Provisions day 1 block 37 door 2
- d1 PO IG1359 Blue Ridge Provisions: 3 plt $4,235
- d1 placed parked Inbound Blue Ridge Provisions day 1 block 38 door 1
- d1 PO IG1360 Homestead Market Co.: 1 plt $1,920
- d1 placed parked Inbound Homestead Market Co. day 1 block 39 door 2
- d1 PO IG1361 Fairweather Trading Co.: 6 plt $7,988
- d1 placed parked Inbound Fairweather Trading Co. day 1 block 40 door 1
- d1 booked Mama Tomato Sauces day 2 block 10 door 2 (case-pick, 1 picklist(s) / 3 selector(s), 8 pallet pick(s) / 2 reach truck(s): stock ready hour 25 + 3.8h of work)
- d1 PO IG1362 Coastal Cargo Exchange: 6 plt $5,328
- d1 topped Coastal Cargo Exchange up to its 240-case minimum (288 cs)
- d1 placed parked Inbound Coastal Cargo Exchange day 1 block 40 door 2
- d1 released 1 order(s): OG4030 (trailer 5.5 h away; 3.8 h work + 2 h)
- d2 released 1 order(s): OG2028 (trailer 6.5 h away; 4.5 h work + 2 h)
- d2 signed recurring Contract_HighVolume
- d2 signed bulk BULK_Honest Harvest Rice_D2_0
- d2 PO IG2363 Blue Ridge Provisions: 4 plt $2,432
- d2 topped Blue Ridge Provisions up to its 120-case minimum (128 cs)
- d2 placed parked Inbound Blue Ridge Provisions day 2 block 34 door 2
- d2 PO IG2364 Homestead Market Co.: 2 plt $2,960
- d2 placed parked Inbound Homestead Market Co. day 2 block 35 door 1
- d2 PO IG2365 Backdoor Bill's Overstock: 1 plt $288
- d2 placed parked Inbound Backdoor Bill's Overstock day 2 block 37 door 1
- d2 PO IG2366 Fairweather Trading Co.: 13 plt $5,056
- d2 topped Fairweather Trading Co. up to its 240-case minimum (256 cs)
- d2 placed parked Inbound Fairweather Trading Co. day 2 block 37 door 2
- d2 PO IG2367 Bulk Basin Foods: 6 plt $1,120
- d2 placed parked Inbound Bulk Basin Foods day 2 block 39 door 1
- d2 PO IG2368 Anchor Point Foods: 2 plt $1,365
- d2 placed parked Inbound Anchor Point Foods day 2 block 43 door 1
- d2 PO IG2369 Ambrose Fine Foods: 10 plt $10,560
- d2 topped Ambrose Fine Foods up to its 240-case minimum (240 cs)
- d2 placed parked Inbound Ambrose Fine Foods day 3 block 0 door 1
- d2 PO IG2370 Backdoor Bill's Overstock: 1 plt $1,600
- d2 placed parked Inbound Backdoor Bill's Overstock day 2 block 45 door 1
- d2 booked Honest Harvest Rice day 3 block 6 door 2 (case-pick, 1 picklist(s) / 3 selector(s), 15 pallet pick(s) / 2 reach truck(s): stock ready hour 47 + 3.2h of work)
- d2 released 1 order(s): OG3033 (trailer 4.0 h away; 3.2 h work + 2 h)
- d3 released 1 order(s): OG3029 (trailer 12.0 h away; 10.3 h work + 2 h)
- d3 released 1 order(s): OG3031 (trailer 10.5 h away; 14.2 h work + 2 h)
- d3 signed bulk BULK_The Cracker Barrel Caravan_D3_0
- d3 PO IG3371 Fairweather Trading Co.: 6 plt $5,940
- d3 topped Fairweather Trading Co. up to its 240-case minimum (270 cs)
- d3 placed parked Inbound Fairweather Trading Co. day 3 block 24 door 1
- d3 booked The Cracker Barrel Caravan day 4 block 0 door 1 (pallet-only, 3 pallet pick(s) / 2 reach truck(s): stock ready hour 65 + 6.2h of work)
- d3 PO IG3372 Bulk Basin Foods: 2 plt $1,248
- d3 placed parked Inbound Bulk Basin Foods day 3 block 40 door 1
- d3 PO IG3373 Anchor Point Foods: 3 plt $1,524
- d3 placed parked Inbound Anchor Point Foods day 3 block 40 door 2
- d3 PO IG3374 Backdoor Bill's Overstock: 1 plt $256
- d3 placed parked Inbound Backdoor Bill's Overstock day 3 block 42 door 1
- d3 PO IG3375 Fairweather Trading Co.: 7 plt $6,300
- d3 topped Fairweather Trading Co. up to its 240-case minimum (252 cs)
- d3 placed parked Inbound Fairweather Trading Co. day 3 block 42 door 2
- d3 PO IG3376 Anchor Point Foods: 2 plt $1,392
- d3 placed parked Inbound Anchor Point Foods day 3 block 43 door 1
- d3 released 1 order(s): OG4036 (trailer 3.5 h away; 1.5 h work + 2 h)
- d3 signed bulk BULK_Crunch-Time Cereals_D3_2
- d3 PO IG3377 Coastal Cargo Exchange: 6 plt $8,280
- d4 placed parked Inbound Coastal Cargo Exchange day 4 block 1 door 2
- d4 PO IG4378 Fairweather Trading Co.: 8 plt $4,352
- d4 topped Fairweather Trading Co. up to its 240-case minimum (256 cs)
