# Playtest block 17 — days 1–4

## Score: **85.8 (-7.1)** / 100

| Component | Weight | This block |
|---|---|---|
| On-time (out 100% over 26 plt, 5 shipped, 0 fined | in 100%, 30 of 30 POs at a door on time) | 10% | 100.0 (0.0) |
| Fill rate | 10% | 97.6 (-2.4) |
| Throughput (27 plt vs target 36) | 10% | 75.0 (-25.0) |
| Revenue ($91,781) | not scored | 100.0 (0.0) |
| Net Profit (+49,678) | 10% | 100.0 (0.0) |
| Cash health (floor $15,000) | 0% | 100.0 (0.0) |
| Reliability (bugs) | 50% | 77.0 (-8.7) |
| Reputation (0 to 198) | 10% | 100.0 (0.0) |

Orders shipped **5**, late/fined **0**, pallets shipped **27**. Cash $178,075 → $126,725 (-51,350). Stock at cost $0 → $101,028 (offsets stock bought in Net Profit).
Bot did: 5 contracts signed, 33 dock bookings, 6 orders released, 30 POs, 0 rush POs.

## Where the money went

Income **$91,781**. Expenses **$143,131** (stock bought shows as Inventory). Loan principal repaid **$0** (debt, not an expense).

| Income | $ |
|---|---|
| Case Pick | 89,450 |
| Handling | 2,331 |

| Expense | $ |
|---|---|
| Inventory | 135,007 |
| Wages | 3,128 |
| Maintenance | 2,782 |
| Groundskeeping | 1,094 |
| Lease / Mortgage | 1,026 |
| Pallet Lease and Repair | 63 |
| Loss Prevention | 31 |

## Change since last block
- Fixed / no longer seen: **0**
- New this block: **0**

## Bugs found (2 distinct, 4 incidents)

| Incidents | Bug |
|---|---|
| 3 | WARN — [OrderSelectionTaskDriver] 'Employee_Kenneth Martinez' made no progress on order OG# for # game minutes - handing the task back to the queue. |
| 1 | WARN — [OrderSelectionTaskDriver] 'Employee_Gloria Walker' made no progress on order OG# for # game minutes - handing the task back to the queue. |

## Present when the block started (0, not in the score, but they DO count against the step 1 gate)

_Leftovers from the loaded save, seen in the first 15 game minutes. Real save/load bugs: kept out of the score so blocks stay comparable, but a save that loads with them fails the gate until they are fixed._


## First sightings (with stack traces)

- **WARN** (day 2): [OrderSelectionTaskDriver] 'Employee_Kenneth Martinez' made no progress on order OG2226 for 10 game minutes - handing the task back to the queue.
- **WARN** (day 3): [OrderSelectionTaskDriver] 'Employee_Gloria Walker' made no progress on order OG6234 for 10 game minutes - handing the task back to the queue.

## Bot actions (first 400)
- d1 signed recurring Contract_Starter
- d1 gave 48 item(s) a pick face (2 more have no free pick slot)
- d1 PO IG1280 Bulk Basin Foods: 7 plt $3,484
- d1 placed parked Inbound Bulk Basin Foods day 1 block 18 door 1
- d1 2 item(s) need a pick face but no free pick slot fits
- d1 PO IG1281 Bulk Basin Foods: 6 plt $3,730
- d1 placed parked Inbound Bulk Basin Foods day 1 block 19 door 2
- d1 PO IG1282 Coastal Cargo Exchange: 5 plt $6,120
- d1 placed parked Inbound Coastal Cargo Exchange day 1 block 23 door 1
- d1 PO IG1283 Fairweather Trading Co.: 9 plt $6,569
- d1 signed bulk BULK_Blocky Bakeshop_D1_0
- d1 placed parked Inbound Fairweather Trading Co. day 1 block 23 door 2
- d1 PO IG1284 Homestead Market Co.: 4 plt $4,281
- d1 placed parked Inbound Homestead Market Co. day 1 block 27 door 1
- d1 PO IG1285 Anchor Point Foods: 3 plt $1,936
- d1 placed parked Inbound Anchor Point Foods day 1 block 29 door 2
- d1 PO IG1286 Fairweather Trading Co.: 13 plt $10,955
- d1 placed parked Inbound Fairweather Trading Co. day 1 block 30 door 1
- d1 booked Blocky Bakeshop day 2 block 4 door 2 (pallet-only, 10 pallet pick(s) / 2 reach truck(s): stock ready hour 23 + 2.0h of work)
- d1 PO IG1287 Ambrose Fine Foods: 5 plt $12,108
- d1 topped Ambrose Fine Foods up to its 240-case minimum (276 cs)
- d1 placed parked Inbound Ambrose Fine Foods day 1 block 31 door 2
- d1 PO IG1288 Golden Grove Gourmet: 6 plt $10,775
- d1 topped Golden Grove Gourmet up to its 240-case minimum (265 cs)
- d1 placed parked Inbound Golden Grove Gourmet day 1 block 35 door 2
- d1 PO IG1289 Backdoor Bill's Overstock: 3 plt $3,232
- d1 placed parked Inbound Backdoor Bill's Overstock day 1 block 39 door 1
- d1 2 item(s) need a pick face but no free pick slot fits
- d1 PO IG1290 Blue Ridge Provisions: 3 plt $3,705
- d1 topped Blue Ridge Provisions up to its 120-case minimum (165 cs)
- d1 placed parked Inbound Blue Ridge Provisions day 1 block 39 door 2
- d1 2 item(s) need a pick face but no free pick slot fits
- d1 released 1 order(s): OG3228 (trailer 4.0 h away; 2.0 h work + 2 h)
- d2 2 item(s) need a pick face but no free pick slot fits
- d2 2 item(s) need a pick face but no free pick slot fits
- d2 released 1 order(s): OG2226 (trailer 10.0 h away; 8.0 h work + 2 h)
- d2 2 item(s) need a pick face but no free pick slot fits
- d2 signed bulk BULK_The Daily Grind Tofu_D2_1
- d2 2 item(s) need a pick face but no free pick slot fits
- d2 PO IG2291 Fairweather Trading Co.: 10 plt $5,216
- d2 topped Fairweather Trading Co. up to its 240-case minimum (240 cs)
- d2 placed parked Inbound Fairweather Trading Co. day 2 block 36 door 2
- d2 booked The Daily Grind Tofu day 3 block 6 door 2 (pallet-only, 2 pallet pick(s) / 2 reach truck(s): stock ready hour 49 + 1.5h of work)
- d2 PO IG2292 Anchor Point Foods: 1 plt $476
- d2 placed parked Inbound Anchor Point Foods day 2 block 40 door 1
- d2 PO IG2293 Homestead Market Co.: 1 plt $513
- d2 placed parked Inbound Homestead Market Co. day 2 block 41 door 1
- d2 PO IG2294 Bulk Basin Foods: 3 plt $1,516
- d2 placed parked Inbound Bulk Basin Foods day 2 block 42 door 1
- d2 signed recurring Contract_HighVolume
- d2 2 item(s) need a pick face but no free pick slot fits
- d2 PO IG2295 Backdoor Bill's Overstock: 1 plt $288
- d2 placed parked Inbound Backdoor Bill's Overstock day 2 block 44 door 1
- d2 PO IG2296 Anchor Point Foods: 3 plt $1,725
- d2 placed parked Inbound Anchor Point Foods day 2 block 45 door 1
- d2 PO IG2297 Bulk Basin Foods: 2 plt $744
- d2 placed parked Inbound Bulk Basin Foods day 2 block 46 door 2
- d2 PO IG2298 Blue Ridge Provisions: 3 plt $3,510
- d2 topped Blue Ridge Provisions up to its 120-case minimum (135 cs)
- d2 placed parked Inbound Blue Ridge Provisions day 3 block 0 door 1
- d2 released 1 order(s): OG4229 (trailer 3.5 h away; 1.5 h work + 2 h)
- d2 PO IG2299 Fairweather Trading Co.: 8 plt $5,688
- d2 topped Fairweather Trading Co. up to its 240-case minimum (268 cs)
- d3 placed parked Inbound Fairweather Trading Co. day 3 block 2 door 1
- d3 PO IG3300 Golden Grove Gourmet: 8 plt $12,240
- d3 topped Golden Grove Gourmet up to its 240-case minimum (240 cs)
- d3 placed parked Inbound Golden Grove Gourmet day 3 block 8 door 1
- d3 PO IG3301 Homestead Market Co.: 1 plt $1,000
- d3 placed parked Inbound Homestead Market Co. day 3 block 3 door 2
- d3 2 item(s) need a pick face but no free pick slot fits
- d3 released 1 order(s): OG3227 (trailer 10.0 h away; 8.0 h work + 2 h)
- d3 released 1 order(s): OG3232 (trailer 8.5 h away; 10.7 h work + 2 h)
- d3 2 item(s) need a pick face but no free pick slot fits
- d3 signed bulk BULK_Mama Tomato Sauces_D3_0
- d3 PO IG3302 Bulk Basin Foods: 7 plt $4,704
- d3 placed parked Inbound Bulk Basin Foods day 3 block 24 door 1
- d3 booked Mama Tomato Sauces day 4 block 2 door 1 (case-pick, 1 picklist(s) / 3 selector(s), 6 pallet pick(s) / 2 reach truck(s): stock ready hour 66 + 6.9h of work)
- d3 2 item(s) need a pick face but no free pick slot fits
- d3 PO IG3303 Golden Grove Gourmet: 6 plt $12,150
- d3 topped Golden Grove Gourmet up to its 240-case minimum (270 cs)
- d3 placed parked Inbound Golden Grove Gourmet day 3 block 34 door 2
- d3 PO IG3304 Fairweather Trading Co.: 15 plt $3,840
- d3 topped Fairweather Trading Co. up to its 240-case minimum (240 cs)
- d3 placed parked Inbound Fairweather Trading Co. day 3 block 38 door 2
- d3 PO IG3305 Bulk Basin Foods: 3 plt $1,528
- d3 placed parked Inbound Bulk Basin Foods day 3 block 40 door 1
- d3 PO IG3306 Fairweather Trading Co.: 7 plt $5,802
- d3 topped Fairweather Trading Co. up to its 240-case minimum (276 cs)
- d3 placed parked Inbound Fairweather Trading Co. day 3 block 42 door 1
- d3 2 item(s) need a pick face but no free pick slot fits
- d3 PO IG3307 Coastal Cargo Exchange: 7 plt $3,780
- d3 topped Coastal Cargo Exchange up to its 240-case minimum (252 cs)
- d3 placed parked Inbound Coastal Cargo Exchange day 4 block 0 door 2
- d3 PO IG3308 Homestead Market Co.: 1 plt $2,000
- d3 placed parked Inbound Homestead Market Co. day 3 block 47 door 1
- d3 PO IG3309 Anchor Point Foods: 2 plt $1,392
- d3 placed parked Inbound Anchor Point Foods day 4 block 0 door 1
- d3 released 1 order(s): OG6234 (trailer 4.5 h away; 2.6 h work + 2 h)
- d4 2 item(s) need a pick face but no free pick slot fits
