# Playtest block 31 — days 1–4

## Score: **80.0 (-10.0)** / 100

| Component | Weight | This block |
|---|---|---|
| On-time (out 100% over 49 plt, 6 shipped, 0 fined | in 100%, 31 of 31 POs at a door on time) | 10% | 100.0 (0.0) |
| Fill rate | 10% | 100.0 (0.0) |
| Throughput (54 plt vs target 36) | 10% | 100.0 (0.0) |
| Revenue ($152,606) | not scored | 100.0 (0.0) |
| Net Profit (+93,491) | 10% | 100.0 (0.0) |
| Cash health (floor $15,000) | 0% | 100.0 (0.0) |
| Reliability (bugs) | 50% | 60.0 (-20.0) |
| Reputation (0 to 215) | 10% | 100.0 (0.0) |

Orders shipped **6**, late/fined **0**, pallets shipped **54**. Cash $176,375 → $177,952 (+1,577). Stock at cost $0 → $91,914 (offsets stock bought in Net Profit).
Bot did: 6 contracts signed, 35 dock bookings, 7 orders released, 31 POs, 0 rush POs.

## Where the money went

Income **$152,606**. Expenses **$151,029** (stock bought shows as Inventory). Loan principal repaid **$0** (debt, not an expense).

| Income | $ |
|---|---|
| Case Pick | 148,552 |
| Handling | 4,054 |

| Expense | $ |
|---|---|
| Inventory | 142,879 |
| Wages | 3,128 |
| Maintenance | 2,808 |
| Groundskeeping | 1,094 |
| Lease / Mortgage | 1,026 |
| Pallet Lease and Repair | 63 |
| Loss Prevention | 31 |

## Change since last block
- Fixed / no longer seen: **1**
  - WARN|[OrderSelectionTaskDriver] 'Employee_Kenneth Martinez' made no progress on order OG# for # game minutes - staging the # case(s) picked and freeing the rest.
- New this block: **3**
  - WARN|[OrderSelectionTaskDriver] 'Employee_Kenneth Martinez': could not reach the mouth of lane #A (try #/#) - waiting, then trying again.
  - WARN|[OrderSelectionTaskDriver] 'Employee_Gloria Walker': could not reach the mouth of lane #A (try #/#) - waiting, then trying again.
  - WARN|[AiNavigation] Employee_Kenneth Martinez cannot reach task position at (#, #, #) (path invalid) — abandoning the walk and handing the task back.

## Bugs found (5 distinct, 8 incidents)

| Incidents | Bug |
|---|---|
| 2 | WARN — [OrderSelectionTaskDriver] 'Employee_Kenneth Martinez': could not reach the mouth of lane #A (try #/#) - waiting, then trying again. |
| 2 | WARN — [OrderSelectionTaskDriver] 'Employee_Gloria Walker' made no progress on order OG# for # game minutes - handing the task back to the queue. |
| 2 | WARN — [OrderSelectionTaskDriver] 'Employee_Gloria Walker' made no progress on order OG# for # game minutes - staging the # case(s) picked and freeing the rest. |
| 1 | WARN — [OrderSelectionTaskDriver] 'Employee_Gloria Walker': could not reach the mouth of lane #A (try #/#) - waiting, then trying again. |
| 1 | WARN — [AiNavigation] Employee_Kenneth Martinez cannot reach task position at (#, #, #) (path invalid) — abandoning the walk and handing the task back. |

## Present when the block started (0, not in the score, but they DO count against the step 1 gate)

_Leftovers from the loaded save, seen in the first 15 game minutes. Real save/load bugs: kept out of the score so blocks stay comparable, but a save that loads with them fails the gate until they are fixed._


## First sightings (with stack traces)

- **WARN** (day 2): [OrderSelectionTaskDriver] 'Employee_Gloria Walker': could not reach the mouth of lane 2A (try 1/4) - waiting, then trying again.
- **WARN** (day 2): [OrderSelectionTaskDriver] 'Employee_Kenneth Martinez': could not reach the mouth of lane 2A (try 1/4) - waiting, then trying again.
- **WARN** (day 3): [OrderSelectionTaskDriver] 'Employee_Gloria Walker' made no progress on order OG3006 for 10 game minutes - handing the task back to the queue.
- **WARN** (day 3): [OrderSelectionTaskDriver] 'Employee_Gloria Walker' made no progress on order OG3006 for 10 game minutes - staging the 1 case(s) picked and freeing the rest.
- **WARN** (day 3): [AiNavigation] Employee_Kenneth Martinez cannot reach task position at (-17.73, 1.11, 43.70) (path invalid) — abandoning the walk and handing the task back.

## Bot actions (first 400)
- d1 signed recurring Contract_Starter
- d1 gave 50 item(s) a pick face
- d1 PO IG1285 Fairweather Trading Co.: 9 plt $6,713
- d1 placed parked Inbound Fairweather Trading Co. day 1 block 18 door 1
- d1 PO IG1286 Coastal Cargo Exchange: 4 plt $5,616
- d1 topped Coastal Cargo Exchange up to its 240-case minimum (256 cs)
- d1 placed parked Inbound Coastal Cargo Exchange day 1 block 19 door 2
- d1 PO IG1287 Ambrose Fine Foods: 5 plt $10,296
- d1 topped Ambrose Fine Foods up to its 240-case minimum (240 cs)
- d1 placed parked Inbound Ambrose Fine Foods day 1 block 22 door 2
- d1 PO IG1288 Anchor Point Foods: 9 plt $5,666
- d1 signed bulk BULK_Bramble & Bite Berry Co._D1_0
- d1 placed parked Inbound Anchor Point Foods day 1 block 24 door 1
- d1 PO IG1289 Homestead Market Co.: 4 plt $4,338
- d1 placed parked Inbound Homestead Market Co. day 1 block 26 door 2
- d1 PO IG1290 Fairweather Trading Co.: 5 plt $7,846
- d1 topped Fairweather Trading Co. up to its 240-case minimum (270 cs)
- d1 placed parked Inbound Fairweather Trading Co. day 1 block 29 door 2
- d1 PO IG1291 Golden Grove Gourmet: 5 plt $9,405
- d1 placed parked Inbound Golden Grove Gourmet day 1 block 30 door 1
- d1 booked Bramble & Bite Berry Co. day 1 block 44 door 1 (pallet-only, 1 pallet pick(s) / 2 reach truck(s): stock ready hour 20 + 1.5h of work)
- d1 PO IG1292 Bulk Basin Foods: 8 plt $4,140
- d1 placed parked Inbound Bulk Basin Foods day 1 block 33 door 2
- d1 PO IG1293 Backdoor Bill's Overstock: 3 plt $3,232
- d1 placed parked Inbound Backdoor Bill's Overstock day 1 block 34 door 1
- d1 PO IG1294 Fairweather Trading Co.: 5 plt $6,060
- d1 topped Fairweather Trading Co. up to its 240-case minimum (244 cs)
- d1 placed parked Inbound Fairweather Trading Co. day 1 block 36 door 1
- d1 PO IG1295 Blue Ridge Provisions: 3 plt $3,810
- d1 topped Blue Ridge Provisions up to its 120-case minimum (150 cs)
- d1 placed parked Inbound Blue Ridge Provisions day 1 block 39 door 2
- d1 PO IG1296 Bulk Basin Foods: 1 plt $128
- d1 placed parked Inbound Bulk Basin Foods day 1 block 40 door 1
- d1 released 1 order(s): OG4007 (trailer 3.5 h away; 1.5 h work + 2 h)
- d1 signed bulk BULK_The Happy Herd Co._D1_1
- d1 PO IG1297 Fairweather Trading Co.: 10 plt $5,472
- d1 placed parked Inbound Fairweather Trading Co. day 2 block 0 door 1
- d1 PO IG1298 Backdoor Bill's Overstock: 7 plt $1,904
- d1 placed parked Inbound Backdoor Bill's Overstock day 2 block 0 door 2
- d1 booked The Happy Herd Co. day 2 block 22 door 2 (case-pick, 1 picklist(s) / 3 selector(s), 16 pallet pick(s) / 2 reach truck(s): stock ready hour 31 + 3.9h of work)
- d2 released 1 order(s): OG2005 (trailer 15.0 h away; 13.2 h work + 2 h)
- d2 released 1 order(s): OG2008 (trailer 8.5 h away; 15.5 h work + 2 h)
- d2 signed bulk BULK_Fizz-Pop Soda Works_D2_0
- d2 PO IG2299 Anchor Point Foods: 6 plt $2,688
- d2 signed recurring Contract_HighVolume
- d2 placed parked Inbound Anchor Point Foods day 2 block 34 door 2
- d2 booked Fizz-Pop Soda Works day 3 block 0 door 1 (pallet-only, 6 pallet pick(s) / 2 reach truck(s): stock ready hour 46 + 1.9h of work)
- d2 PO IG2300 Backdoor Bill's Overstock: 1 plt $1,080
- d2 placed parked Inbound Backdoor Bill's Overstock day 2 block 38 door 2
- d2 PO IG2301 Fairweather Trading Co.: 9 plt $6,103
- d2 placed parked Inbound Fairweather Trading Co. day 2 block 39 door 2
- d2 PO IG2302 Ambrose Fine Foods: 4 plt $10,128
- d2 topped Ambrose Fine Foods up to its 240-case minimum (264 cs)
- d2 placed parked Inbound Ambrose Fine Foods day 2 block 40 door 1
- d2 PO IG2303 Anchor Point Foods: 8 plt $4,232
- d2 placed parked Inbound Anchor Point Foods day 3 block 0 door 2
- d2 PO IG2304 Bulk Basin Foods: 4 plt $1,712
- d2 placed parked Inbound Bulk Basin Foods day 2 block 43 door 1
- d2 PO IG2305 Golden Grove Gourmet: 7 plt $13,640
- d2 topped Golden Grove Gourmet up to its 240-case minimum (260 cs)
- d2 placed parked Inbound Golden Grove Gourmet day 3 block 4 door 1
- d2 released 1 order(s): OG4009 (trailer 3.5 h away; 1.9 h work + 2 h)
- d2 PO IG2306 Backdoor Bill's Overstock: 1 plt $1,400
- d2 placed parked Inbound Backdoor Bill's Overstock day 2 block 45 door 2
- d2 PO IG2307 Homestead Market Co.: 1 plt $624
- d2 placed parked Inbound Homestead Market Co. day 2 block 47 door 1
- d3 released 1 order(s): OG3006 (trailer 13.0 h away; 11.5 h work + 2 h)
- d3 released 1 order(s): OG3010 (trailer 11.5 h away; 15.2 h work + 2 h)
- d3 signed bulk BULK_Chubby Chipmunk Cookies_D3_0
- d3 PO IG3308 Fairweather Trading Co.: 15 plt $3,600
- d3 topped Fairweather Trading Co. up to its 240-case minimum (240 cs)
- d3 placed parked Inbound Fairweather Trading Co. day 3 block 24 door 1
- d3 booked Chubby Chipmunk Cookies day 4 block 6 door 1 (pallet-only, 9 pallet pick(s) / 2 reach truck(s): stock ready hour 68 + 7.0h of work)
- d3 PO IG3309 Anchor Point Foods: 2 plt $1,538
- d3 placed parked Inbound Anchor Point Foods day 3 block 39 door 2
- d3 PO IG3310 Ambrose Fine Foods: 4 plt $11,520
- d3 topped Ambrose Fine Foods up to its 240-case minimum (240 cs)
- d3 placed parked Inbound Ambrose Fine Foods day 3 block 40 door 1
- d3 PO IG3311 Fairweather Trading Co.: 7 plt $4,128
- d3 topped Fairweather Trading Co. up to its 240-case minimum (242 cs)
- d3 placed parked Inbound Fairweather Trading Co. day 3 block 41 door 2
- d3 PO IG3312 Bulk Basin Foods: 2 plt $1,400
- d3 placed parked Inbound Bulk Basin Foods day 3 block 43 door 1
- d3 PO IG3313 Backdoor Bill's Overstock: 1 plt $1,400
- d3 placed parked Inbound Backdoor Bill's Overstock day 3 block 45 door 1
- d3 PO IG3314 Homestead Market Co.: 1 plt $540
- d3 placed parked Inbound Homestead Market Co. day 3 block 46 door 1
- d3 PO IG3315 Blue Ridge Provisions: 2 plt $2,520
- d3 topped Blue Ridge Provisions up to its 120-case minimum (120 cs)
- d3 placed parked Inbound Blue Ridge Provisions day 3 block 46 door 2
- d3 released 1 order(s): OG4014 (trailer 4.0 h away; 2.4 h work + 2 h)
