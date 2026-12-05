# Playtest block 32 — days 1–4

## Score: **92.9 (+12.9)** / 100

| Component | Weight | This block |
|---|---|---|
| On-time (out 100% over 40 plt, 5 shipped, 0 fined | in 100%, 31 of 31 POs at a door on time) | 10% | 100.0 (0.0) |
| Fill rate | 10% | 100.0 (0.0) |
| Throughput (75 plt vs target 36) | 10% | 100.0 (0.0) |
| Revenue ($163,251) | not scored | 100.0 (0.0) |
| Net Profit (+75,725) | 10% | 100.0 (0.0) |
| Cash health (floor $15,000) | 0% | 100.0 (0.0) |
| Reliability (bugs) | 50% | 85.7 (+25.7) |
| Reputation (0 to 233) | 10% | 100.0 (0.0) |

Orders shipped **5**, late/fined **0**, pallets shipped **75**. Cash $176,375 → $150,051 (-26,324). Stock at cost $0 → $102,049 (offsets stock bought in Net Profit).
Bot did: 5 contracts signed, 37 dock bookings, 6 orders released, 34 POs, 0 rush POs.

## Where the money went

Income **$163,251**. Expenses **$189,575** (stock bought shows as Inventory). Loan principal repaid **$0** (debt, not an expense).

| Income | $ |
|---|---|
| Case Pick | 159,407 |
| Handling | 3,844 |

| Expense | $ |
|---|---|
| Inventory | 181,425 |
| Wages | 3,128 |
| Maintenance | 2,808 |
| Groundskeeping | 1,094 |
| Lease / Mortgage | 1,026 |
| Pallet Lease and Repair | 63 |
| Loss Prevention | 31 |

## Change since last block
- Fixed / no longer seen: **5**
  - WARN|[OrderSelectionTaskDriver] 'Employee_Kenneth Martinez': could not reach the mouth of lane #A (try #/#) - waiting, then trying again.
  - WARN|[OrderSelectionTaskDriver] 'Employee_Gloria Walker' made no progress on order OG# for # game minutes - handing the task back to the queue.
  - WARN|[OrderSelectionTaskDriver] 'Employee_Gloria Walker' made no progress on order OG# for # game minutes - staging the # case(s) picked and freeing the rest.
  - WARN|[OrderSelectionTaskDriver] 'Employee_Gloria Walker': could not reach the mouth of lane #A (try #/#) - waiting, then trying again.
  - WARN|[AiNavigation] Employee_Kenneth Martinez cannot reach task position at (#, #, #) (path invalid) — abandoning the walk and handing the task back.
- New this block: **2**
  - WARN|[OrderSelectionTaskDriver] 'Employee_Kenneth Martinez' made no progress on order OG# for # game minutes - staging the # case(s) picked and freeing the rest.
  - WARN|[OrderSelectionTaskDriver] 'Employee_Kenneth Martinez' made no progress on order OG# for # game minutes - handing the task back to the queue.

## Bugs found (2 distinct, 2 incidents)

| Incidents | Bug |
|---|---|
| 1 | WARN — [OrderSelectionTaskDriver] 'Employee_Kenneth Martinez' made no progress on order OG# for # game minutes - staging the # case(s) picked and freeing the rest. |
| 1 | WARN — [OrderSelectionTaskDriver] 'Employee_Kenneth Martinez' made no progress on order OG# for # game minutes - handing the task back to the queue. |

## Present when the block started (0, not in the score, but they DO count against the step 1 gate)

_Leftovers from the loaded save, seen in the first 15 game minutes. Real save/load bugs: kept out of the score so blocks stay comparable, but a save that loads with them fails the gate until they are fixed._


## First sightings (with stack traces)

- **WARN** (day 3): [OrderSelectionTaskDriver] 'Employee_Kenneth Martinez' made no progress on order OG3023 for 10 game minutes - staging the 54 case(s) picked and freeing the rest.
- **WARN** (day 3): [OrderSelectionTaskDriver] 'Employee_Kenneth Martinez' made no progress on order OG3018 for 10 game minutes - handing the task back to the queue.

## Bot actions (first 400)
- d1 signed recurring Contract_Starter
- d1 gave 31 item(s) a pick face
- d1 PO IG1316 Fairweather Trading Co.: 9 plt $7,786
- d1 placed parked Inbound Fairweather Trading Co. day 1 block 18 door 1
- d1 PO IG1317 Anchor Point Foods: 7 plt $4,648
- d1 placed parked Inbound Anchor Point Foods day 1 block 19 door 2
- d1 PO IG1318 Ambrose Fine Foods: 4 plt $9,948
- d1 topped Ambrose Fine Foods up to its 240-case minimum (276 cs)
- d1 placed parked Inbound Ambrose Fine Foods day 1 block 24 door 1
- d1 PO IG1319 Bulk Basin Foods: 10 plt $4,888
- d1 signed bulk BULK_Caffeine Fiend Coffee_D1_0
- d1 placed parked Inbound Bulk Basin Foods day 1 block 24 door 2
- d1 gave 2 item(s) a pick face
- d1 PO IG1320 Blue Ridge Provisions: 3 plt $3,705
- d1 placed parked Inbound Blue Ridge Provisions day 1 block 27 door 1
- d1 PO IG1321 Homestead Market Co.: 12 plt $12,793
- d1 placed parked Inbound Homestead Market Co. day 1 block 29 door 1
- d1 PO IG1322 Homestead Market Co.: 2 plt $3,840
- d1 placed parked Inbound Homestead Market Co. day 1 block 31 door 2
- d1 PO IG1323 Blue Ridge Provisions: 4 plt $6,571
- d1 placed parked Inbound Blue Ridge Provisions day 1 block 33 door 2
- d1 PO IG1324 Bulk Basin Foods: 1 plt $672
- d1 placed parked Inbound Bulk Basin Foods day 1 block 36 door 2
- d1 PO IG1325 Anchor Point Foods: 7 plt $3,136
- d1 placed parked Inbound Anchor Point Foods day 1 block 37 door 1
- d1 booked Caffeine Fiend Coffee day 2 block 8 door 2 (pallet-only, 16 pallet pick(s) / 2 reach truck(s): stock ready hour 24 + 3.7h of work)
- d1 released 1 order(s): OG3019 (trailer 5.5 h away; 3.7 h work + 2 h)
- d2 released 1 order(s): OG2017 (trailer 8.5 h away; 6.7 h work + 2 h)
- d2 signed bulk BULK_Grizzly Ridge Jerky_D2_0
- d2 gave 1 item(s) a pick face
- d2 PO IG2326 Coastal Cargo Exchange: 6 plt $6,840
- d2 placed parked Inbound Coastal Cargo Exchange day 2 block 34 door 2
- d2 booked Grizzly Ridge Jerky day 3 block 0 door 2 (pallet-only, 6 pallet pick(s) / 2 reach truck(s): stock ready hour 46 + 1.8h of work)
- d2 gave 10 item(s) a pick face
- d2 PO IG2327 Golden Grove Gourmet: 7 plt $12,525
- d2 topped Golden Grove Gourmet up to its 240-case minimum (255 cs)
- d2 placed parked Inbound Golden Grove Gourmet day 2 block 38 door 2
- d2 PO IG2328 Anchor Point Foods: 3 plt $1,773
- d2 placed parked Inbound Anchor Point Foods day 2 block 42 door 1
- d2 PO IG2329 Homestead Market Co.: 3 plt $3,028
- d2 placed parked Inbound Homestead Market Co. day 2 block 43 door 2
- d2 PO IG2330 Ambrose Fine Foods: 6 plt $12,720
- d2 signed recurring Contract_HighVolume
- d2 placed parked Inbound Ambrose Fine Foods day 2 block 44 door 1
- d2 gave 3 item(s) a pick face
- d2 PO IG2331 Blue Ridge Provisions: 4 plt $4,462
- d2 placed parked Inbound Blue Ridge Provisions day 2 block 45 door 2
- d2 PO IG2332 Fairweather Trading Co.: 8 plt $6,504
- d2 placed parked Inbound Fairweather Trading Co. day 3 block 0 door 1
- d2 released 1 order(s): OG4020 (trailer 3.5 h away; 1.8 h work + 2 h)
- d2 PO IG2333 Homestead Market Co.: 1 plt $608
- d2 placed parked Inbound Homestead Market Co. day 3 block 4 door 2
- d2 PO IG2334 Coastal Cargo Exchange: 6 plt $5,256
- d2 topped Coastal Cargo Exchange up to its 240-case minimum (288 cs)
- d2 placed parked Inbound Coastal Cargo Exchange day 3 block 5 door 2
- d2 PO IG2335 Anchor Point Foods: 3 plt $1,680
- d2 placed parked Inbound Anchor Point Foods day 3 block 6 door 1
- d3 PO IG3336 Bulk Basin Foods: 2 plt $664
- d3 placed parked Inbound Bulk Basin Foods day 3 block 8 door 1
- d3 PO IG3337 Backdoor Bill's Overstock: 1 plt $304
- d3 placed parked Inbound Backdoor Bill's Overstock day 3 block 9 door 2
- d3 PO IG3338 Golden Grove Gourmet: 5 plt $6,050
- d3 topped Golden Grove Gourmet up to its 240-case minimum (275 cs)
- d3 placed parked Inbound Golden Grove Gourmet day 3 block 10 door 1
- d3 released 1 order(s): OG3023 (trailer 8.0 h away; 6.1 h work + 2 h)
- d3 released 1 order(s): OG3018 (trailer 8.5 h away; 9.4 h work + 2 h)
- d3 signed bulk BULK_Puff & Stuff Pastries_D3_0
- d3 PO IG3339 Blue Ridge Provisions: 6 plt $15,834
- d3 placed parked Inbound Blue Ridge Provisions day 3 block 24 door 1
- d3 PO IG3340 Coastal Cargo Exchange: 7 plt $4,032
- d3 topped Coastal Cargo Exchange up to its 240-case minimum (252 cs)
- d3 placed parked Inbound Coastal Cargo Exchange day 3 block 25 door 2
- d3 PO IG3341 Bulk Basin Foods: 5 plt $3,675
- d3 placed parked Inbound Bulk Basin Foods day 3 block 28 door 1
- d3 booked Puff & Stuff Pastries day 4 block 0 door 1 (case-pick, 1 picklist(s) / 3 selector(s), 17 pallet pick(s) / 2 reach truck(s): stock ready hour 67 + 3.8h of work)
- d3 gave 1 item(s) a pick face
- d3 PO IG3342 Fairweather Trading Co.: 8 plt $6,588
- d3 topped Fairweather Trading Co. up to its 240-case minimum (284 cs)
- d3 placed parked Inbound Fairweather Trading Co. day 3 block 40 door 2
- d3 PO IG3343 Coastal Cargo Exchange: 5 plt $5,980
- d3 topped Coastal Cargo Exchange up to its 240-case minimum (260 cs)
- d3 placed parked Inbound Coastal Cargo Exchange day 3 block 42 door 1
- d3 gave 2 item(s) a pick face
- d3 PO IG3344 Anchor Point Foods: 5 plt $2,927
- d3 placed parked Inbound Anchor Point Foods day 4 block 0 door 2
- d3 released 1 order(s): OG4025 (trailer 5.5 h away; 3.8 h work + 2 h)
- d3 PO IG3345 Homestead Market Co.: 3 plt $2,072
- d3 placed parked Inbound Homestead Market Co. day 3 block 46 door 1
- d3 PO IG3346 Bulk Basin Foods: 5 plt $2,060
- d3 placed parked Inbound Bulk Basin Foods day 4 block 4 door 2
- d3 PO IG3347 Homestead Market Co.: 1 plt $576
- d3 placed parked Inbound Homestead Market Co. day 3 block 46 door 2
- d3 PO IG3348 Coastal Cargo Exchange: 6 plt $5,280
- d3 topped Coastal Cargo Exchange up to its 240-case minimum (264 cs)
- d3 placed parked Inbound Coastal Cargo Exchange day 4 block 8 door 2
- d3 PO IG3349 Golden Grove Gourmet: 6 plt $12,000
- d3 topped Golden Grove Gourmet up to its 240-case minimum (240 cs)
- d4 placed parked Inbound Golden Grove Gourmet day 4 block 12 door 1
