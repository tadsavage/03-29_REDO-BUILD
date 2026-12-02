# Playtest block 20 — days 1–4

## Score: **95.9 (-4.1)** / 100

| Component | Weight | This block |
|---|---|---|
| On-time (out 100% over 26 plt, 6 shipped, 0 fined | in 100%, 24 of 24 POs at a door on time) | 10% | 100.0 (0.0) |
| Fill rate | 10% | 97.5 (-2.5) |
| Throughput (37 plt vs target 36) | 10% | 100.0 (0.0) |
| Revenue ($66,041) | not scored | 100.0 (0.0) |
| Net Profit (+33,226) | 10% | 100.0 (0.0) |
| Cash health (floor $15,000) | 0% | 100.0 (0.0) |
| Reliability (bugs) | 50% | 92.3 (-7.7) |
| Reputation (0 to 159) | 10% | 100.0 (0.0) |

Orders shipped **6**, late/fined **0**, pallets shipped **37**. Cash $178,075 → $140,661 (-37,414). Stock at cost $0 → $70,640 (offsets stock bought in Net Profit).
Bot did: 5 contracts signed, 27 dock bookings, 6 orders released, 24 POs, 0 rush POs.

## Where the money went

Income **$66,041**. Expenses **$103,455** (stock bought shows as Inventory). Loan principal repaid **$0** (debt, not an expense).

| Income | $ |
|---|---|
| Case Pick | 64,692 |
| Handling | 1,349 |

| Expense | $ |
|---|---|
| Inventory | 95,331 |
| Wages | 3,128 |
| Maintenance | 2,782 |
| Groundskeeping | 1,094 |
| Lease / Mortgage | 1,026 |
| Pallet Lease and Repair | 63 |
| Loss Prevention | 31 |

## Change since last block
- Fixed / no longer seen: **0**
- New this block: **1**
  - WARN|[OrderSelectionTaskDriver] 'Employee_Kenneth Martinez' made no progress on order OG# for # game minutes - handing the task back to the queue.

## Bugs found (1 distinct, 1 incidents)

| Incidents | Bug |
|---|---|
| 1 | WARN — [OrderSelectionTaskDriver] 'Employee_Kenneth Martinez' made no progress on order OG# for # game minutes - handing the task back to the queue. |

## Present when the block started (0, not in the score, but they DO count against the step 1 gate)

_Leftovers from the loaded save, seen in the first 15 game minutes. Real save/load bugs: kept out of the score so blocks stay comparable, but a save that loads with them fails the gate until they are fixed._


## First sightings (with stack traces)

- **WARN** (day 2): [OrderSelectionTaskDriver] 'Employee_Kenneth Martinez' made no progress on order OG2260 for 10 game minutes - handing the task back to the queue.

## Bot actions (first 400)
- d1 signed recurring Contract_Starter
- d1 gave 48 item(s) a pick face (2 more have no free pick slot)
- d1 PO IG1367 Bulk Basin Foods: 7 plt $3,484
- d1 placed parked Inbound Bulk Basin Foods day 1 block 18 door 1
- d1 2 item(s) need a pick face but no free pick slot fits
- d1 PO IG1368 Bulk Basin Foods: 6 plt $3,730
- d1 placed parked Inbound Bulk Basin Foods day 1 block 19 door 2
- d1 PO IG1369 Fairweather Trading Co.: 9 plt $6,569
- d1 placed parked Inbound Fairweather Trading Co. day 1 block 23 door 1
- d1 PO IG1370 Anchor Point Foods: 3 plt $1,936
- d1 signed bulk BULK_Odd-Shape Orchards_D1_0
- d1 placed parked Inbound Anchor Point Foods day 1 block 23 door 2
- d1 PO IG1371 Golden Grove Gourmet: 6 plt $11,535
- d1 topped Golden Grove Gourmet up to its 240-case minimum (255 cs)
- d1 placed parked Inbound Golden Grove Gourmet day 1 block 25 door 2
- d1 PO IG1372 Coastal Cargo Exchange: 5 plt $6,192
- d1 topped Coastal Cargo Exchange up to its 240-case minimum (292 cs)
- d1 placed parked Inbound Coastal Cargo Exchange day 1 block 29 door 1
- d1 PO IG1373 Fairweather Trading Co.: 5 plt $7,846
- d1 topped Fairweather Trading Co. up to its 240-case minimum (270 cs)
- d1 placed parked Inbound Fairweather Trading Co. day 1 block 29 door 2
- d1 PO IG1374 Ambrose Fine Foods: 6 plt $11,424
- d1 placed parked Inbound Ambrose Fine Foods day 1 block 33 door 1
- d1 PO IG1375 Blue Ridge Provisions: 3 plt $3,810
- d1 topped Blue Ridge Provisions up to its 120-case minimum (150 cs)
- d1 placed parked Inbound Blue Ridge Provisions day 1 block 33 door 2
- d1 2 item(s) need a pick face but no free pick slot fits
- d1 PO IG1376 Blue Ridge Provisions: 2 plt $2,960
- d1 placed parked Inbound Blue Ridge Provisions day 1 block 35 door 2
- d1 PO IG1377 Homestead Market Co.: 4 plt $4,281
- d1 placed parked Inbound Homestead Market Co. day 1 block 37 door 1
- d1 PO IG1378 Backdoor Bill's Overstock: 3 plt $816
- d1 placed parked Inbound Backdoor Bill's Overstock day 1 block 37 door 2
- d1 PO IG1379 Fairweather Trading Co.: 6 plt $6,984
- d1 topped Fairweather Trading Co. up to its 240-case minimum (288 cs)
- d1 placed parked Inbound Fairweather Trading Co. day 1 block 39 door 2
- d1 PO IG1380 Bulk Basin Foods: 4 plt $2,940
- d1 placed parked Inbound Bulk Basin Foods day 1 block 40 door 1
- d1 booked Odd-Shape Orchards day 2 block 8 door 2 (case-pick, 1 picklist(s) / 3 selector(s), 8 pallet pick(s) / 2 reach truck(s): stock ready hour 25 + 2.2h of work)
- d1 2 item(s) need a pick face but no free pick slot fits
- d2 released 1 order(s): OG3262 (trailer 4.0 h away; 2.2 h work + 2 h)
- d2 2 item(s) need a pick face but no free pick slot fits
- d2 2 item(s) need a pick face but no free pick slot fits
- d2 released 1 order(s): OG2260 (trailer 10.0 h away; 8.2 h work + 2 h)
- d2 2 item(s) need a pick face but no free pick slot fits
- d2 signed bulk BULK_Honest Harvest Rice_D2_0
- d2 2 item(s) need a pick face but no free pick slot fits
- d2 PO IG2381 Bulk Basin Foods: 6 plt $2,640
- d2 placed parked Inbound Bulk Basin Foods day 2 block 34 door 2
- d2 booked Honest Harvest Rice day 3 block 0 door 2 (pallet-only, 6 pallet pick(s) / 2 reach truck(s): stock ready hour 46 + 1.6h of work)
- d2 PO IG2382 Homestead Market Co.: 1 plt $540
- d2 placed parked Inbound Homestead Market Co. day 2 block 38 door 2
- d2 PO IG2383 Backdoor Bill's Overstock: 1 plt $272
- d2 signed recurring Contract_HighVolume
- d2 placed parked Inbound Backdoor Bill's Overstock day 2 block 39 door 2
- d2 PO IG2384 Bulk Basin Foods: 3 plt $1,620
- d2 placed parked Inbound Bulk Basin Foods day 2 block 40 door 1
- d2 PO IG2385 Homestead Market Co.: 1 plt $1,000
- d2 placed parked Inbound Homestead Market Co. day 2 block 40 door 2
- d2 PO IG2386 Fairweather Trading Co.: 7 plt $5,328
- d2 topped Fairweather Trading Co. up to its 240-case minimum (240 cs)
- d2 placed parked Inbound Fairweather Trading Co. day 2 block 41 door 2
- d2 released 1 order(s): OG3263 (trailer 3.5 h away; 1.6 h work + 2 h)
- d2 2 item(s) need a pick face but no free pick slot fits
- d3 2 item(s) need a pick face but no free pick slot fits
- d3 2 item(s) need a pick face but no free pick slot fits
- d3 released 1 order(s): OG3266 (trailer 5.5 h away; 3.5 h work + 2 h)
- d3 signed bulk BULK_The Happy Herd Co._D3_0
- d3 released 1 order(s): OG3261 (trailer 6.0 h away; 5.9 h work + 2 h)
- d3 PO IG3387 Fairweather Trading Co.: 8 plt $4,096
- d3 topped Fairweather Trading Co. up to its 240-case minimum (256 cs)
- d3 placed parked Inbound Fairweather Trading Co. day 3 block 24 door 1
- d3 booked The Happy Herd Co. day 4 block 0 door 1 (case-pick, 1 picklist(s) / 3 selector(s), 6 pallet pick(s) / 2 reach truck(s): stock ready hour 66 + 5.8h of work)
- d3 2 item(s) need a pick face but no free pick slot fits
- d3 PO IG3388 Bulk Basin Foods: 1 plt $672
- d3 placed parked Inbound Bulk Basin Foods day 3 block 34 door 2
- d3 PO IG3389 Fairweather Trading Co.: 15 plt $4,128
- d3 topped Fairweather Trading Co. up to its 240-case minimum (240 cs)
- d3 placed parked Inbound Fairweather Trading Co. day 3 block 36 door 1
- d3 PO IG3390 Bulk Basin Foods: 1 plt $528
- d3 placed parked Inbound Bulk Basin Foods day 3 block 37 door 2
- d3 2 item(s) need a pick face but no free pick slot fits
- d3 released 1 order(s): OG5268 (trailer 4.0 h away; 2.2 h work + 2 h)
- d4 2 item(s) need a pick face but no free pick slot fits
