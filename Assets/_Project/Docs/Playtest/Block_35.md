# Playtest block 35 — days 1–4

## Score: **100.0 (+3.8)** / 100

| Component | Weight | This block |
|---|---|---|
| On-time (out 100% over 37 plt, 5 shipped, 0 fined | in 100%, 27 of 27 POs at a door on time) | 10% | 100.0 (0.0) |
| Fill rate | 10% | 100.0 (0.0) |
| Throughput (37 plt vs target 36) | 10% | 100.0 (0.0) |
| Revenue ($106,574) | not scored | 100.0 (0.0) |
| Net Profit (+49,721) | 10% | 100.0 (0.0) |
| Cash health (floor $15,000) | 0% | 100.0 (0.0) |
| Reliability (bugs) | 50% | 100.0 (+7.7) |
| Reputation (0 to 206) | 10% | 100.0 (0.0) |

Orders shipped **5**, late/fined **0**, pallets shipped **37**. Cash $176,375 → $121,363 (-55,012). Stock at cost $0 → $104,733 (offsets stock bought in Net Profit).
Bot did: 4 contracts signed, 29 dock bookings, 5 orders released, 27 POs, 0 rush POs.

## Where the money went

Income **$106,574**. Expenses **$161,586** (stock bought shows as Inventory). Loan principal repaid **$0** (debt, not an expense).

| Income | $ |
|---|---|
| Case Pick | 104,649 |
| Handling | 1,925 |

| Expense | $ |
|---|---|
| Inventory | 153,436 |
| Wages | 3,128 |
| Maintenance | 2,808 |
| Groundskeeping | 1,094 |
| Lease / Mortgage | 1,026 |
| Pallet Lease and Repair | 63 |
| Loss Prevention | 31 |

## Change since last block
- Fixed / no longer seen: **1**
  - WARN|[ReceiverReceivingWorkflow] Arrival callback fired for pallet #-cc##d#e-ba#c## but the employee is #m away (max #m) — refusing to start receiving.
- New this block: **0**

## Bugs found (0 distinct, 0 incidents)

| Incidents | Bug |
|---|---|

## Present when the block started (0, not in the score, but they DO count against the step 1 gate)

_Leftovers from the loaded save, seen in the first 15 game minutes. Real save/load bugs: kept out of the score so blocks stay comparable, but a save that loads with them fails the gate until they are fixed._


## First sightings (with stack traces)

_none_

## Bot actions (first 400)
- d1 signed recurring Contract_Starter
- d1 gave 31 item(s) a pick face
- d1 PO IG1498 Backdoor Bill's Overstock: 2 plt $1,532
- d1 placed parked Inbound Backdoor Bill's Overstock day 1 block 18 door 1
- d1 PO IG1499 Homestead Market Co.: 3 plt $4,465
- d1 placed parked Inbound Homestead Market Co. day 1 block 19 door 2
- d1 PO IG1500 Ambrose Fine Foods: 5 plt $10,296
- d1 placed parked Inbound Ambrose Fine Foods day 1 block 20 door 1
- d1 PO IG1501 Blue Ridge Provisions: 4 plt $6,247
- d1 signed bulk BULK_Grizzly Ridge Jerky_D1_0
- d1 placed parked Inbound Blue Ridge Provisions day 1 block 21 door 2
- d1 PO IG1502 Golden Grove Gourmet: 5 plt $6,325
- d1 topped Golden Grove Gourmet up to its 240-case minimum (275 cs)
- d1 placed parked Inbound Golden Grove Gourmet day 1 block 24 door 1
- d1 PO IG1503 Homestead Market Co.: 6 plt $4,032
- d1 placed parked Inbound Homestead Market Co. day 1 block 24 door 2
- d1 PO IG1504 Fairweather Trading Co.: 10 plt $6,154
- d1 topped Fairweather Trading Co. up to its 240-case minimum (266 cs)
- d1 placed parked Inbound Fairweather Trading Co. day 1 block 28 door 1
- d1 PO IG1505 Fairweather Trading Co.: 5 plt $6,148
- d1 topped Fairweather Trading Co. up to its 240-case minimum (244 cs)
- d1 placed parked Inbound Fairweather Trading Co. day 1 block 28 door 2
- d1 PO IG1506 Anchor Point Foods: 6 plt $3,608
- d1 placed parked Inbound Anchor Point Foods day 1 block 32 door 2
- d1 PO IG1507 Bulk Basin Foods: 12 plt $7,048
- d1 placed parked Inbound Bulk Basin Foods day 1 block 35 door 1
- d1 booked Grizzly Ridge Jerky day 2 block 10 door 2 (case-pick, 1 picklist(s) / 3 selector(s), 11 pallet pick(s) / 2 reach truck(s): stock ready hour 25 + 3.5h of work)
- d1 released 1 order(s): OG3261 (trailer 5.5 h away; 3.5 h work + 2 h)
- d2 released 1 order(s): OG2259 (trailer 6.0 h away; 4.3 h work + 2 h)
- d2 signed bulk BULK_Blocky Bakeshop_D2_0
- d2 gave 2 item(s) a pick face
- d2 PO IG2508 Fairweather Trading Co.: 6 plt $18,018
- d2 placed parked Inbound Fairweather Trading Co. day 2 block 34 door 2
- d2 PO IG2509 Bulk Basin Foods: 6 plt $3,990
- d2 placed parked Inbound Bulk Basin Foods day 2 block 38 door 2
- d2 gave 17 item(s) a pick face
- d2 PO IG2510 Coastal Cargo Exchange: 9 plt $6,036
- d2 placed parked Inbound Coastal Cargo Exchange day 2 block 41 door 1
- d2 PO IG2511 Golden Grove Gourmet: 7 plt $14,010
- d2 topped Golden Grove Gourmet up to its 240-case minimum (270 cs)
- d2 signed recurring Contract_HighVolume
- d2 placed parked Inbound Golden Grove Gourmet day 2 block 42 door 2
- d2 PO IG2512 Anchor Point Foods: 2 plt $1,536
- d2 placed parked Inbound Anchor Point Foods day 3 block 0 door 1
- d2 PO IG2513 Fairweather Trading Co.: 13 plt $9,466
- d2 placed parked Inbound Fairweather Trading Co. day 3 block 0 door 2
- d2 PO IG2514 Bulk Basin Foods: 6 plt $3,343
- d2 placed parked Inbound Bulk Basin Foods day 3 block 2 door 1
- d2 PO IG2515 Homestead Market Co.: 3 plt $3,552
- d2 placed parked Inbound Homestead Market Co. day 3 block 6 door 1
- d2 PO IG2516 Backdoor Bill's Overstock: 2 plt $2,860
- d2 placed parked Inbound Backdoor Bill's Overstock day 3 block 8 door 1
- d2 PO IG2517 Blue Ridge Provisions: 3 plt $3,510
- d2 topped Blue Ridge Provisions up to its 120-case minimum (135 cs)
- d3 placed parked Inbound Blue Ridge Provisions day 3 block 9 door 2
- d3 PO IG3518 Coastal Cargo Exchange: 7 plt $4,284
- d3 topped Coastal Cargo Exchange up to its 240-case minimum (252 cs)
- d3 placed parked Inbound Coastal Cargo Exchange day 3 block 10 door 1
- d3 booked Blocky Bakeshop day 3 block 36 door 1 (case-pick, 1 picklist(s) / 3 selector(s), 16 pallet pick(s) / 2 reach truck(s): stock ready hour 59 + 5.1h of work)
- d3 released 1 order(s): OG3265 (trailer 6.0 h away; 4.0 h work + 2 h)
- d3 released 2 order(s): OG3260 (trailer 6.5 h away; 7.3 h work + 2 h); OG3262 (trailer 7.5 h away; 8.2 h work + 2 h)
- d3 PO IG3519 Backdoor Bill's Overstock: 1 plt $256
- d3 placed parked Inbound Backdoor Bill's Overstock day 3 block 34 door 2
- d3 PO IG3520 Fairweather Trading Co.: 6 plt $7,342
- d3 topped Fairweather Trading Co. up to its 240-case minimum (294 cs)
- d3 placed parked Inbound Fairweather Trading Co. day 3 block 35 door 2
- d3 PO IG3521 Ambrose Fine Foods: 3 plt $9,324
- d3 topped Ambrose Fine Foods up to its 240-case minimum (252 cs)
- d3 placed parked Inbound Ambrose Fine Foods day 3 block 39 door 2
- d3 PO IG3522 Bulk Basin Foods: 3 plt $1,910
- d3 placed parked Inbound Bulk Basin Foods day 3 block 41 door 2
- d3 PO IG3523 Coastal Cargo Exchange: 4 plt $4,560
- d3 topped Coastal Cargo Exchange up to its 240-case minimum (240 cs)
- d3 placed parked Inbound Coastal Cargo Exchange day 3 block 43 door 2
- d3 PO IG3524 Fairweather Trading Co.: 8 plt $3,584
- d3 topped Fairweather Trading Co. up to its 240-case minimum (256 cs)
- d3 placed parked Inbound Fairweather Trading Co. day 4 block 0 door 1
