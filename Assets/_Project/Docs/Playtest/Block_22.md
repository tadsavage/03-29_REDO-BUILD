# Playtest block 22 — days 1–4

## Score: **82.7 (-16.7)** / 100

| Component | Weight | This block |
|---|---|---|
| On-time (out 100% over 28 plt, 4 shipped, 0 fined | in 100%, 33 of 33 POs at a door on time) | 10% | 100.0 (0.0) |
| Fill rate | 10% | 98.7 (+5.0) |
| Throughput (34 plt vs target 36) | 10% | 94.4 (-5.6) |
| Revenue ($78,190) | not scored | 100.0 (0.0) |
| Net Profit (+22,554) | 10% | 100.0 (0.0) |
| Cash health (floor $15,000) | 0% | 100.0 (0.0) |
| Reliability (bugs) | 50% | 66.7 (-33.3) |
| Reputation (0 to 215) | 10% | 100.0 (0.0) |

Orders shipped **4**, late/fined **0**, pallets shipped **34**. Cash $178,075 → $92,924 (-85,151). Stock at cost $0 → $107,705 (offsets stock bought in Net Profit).
Bot did: 4 contracts signed, 35 dock bookings, 5 orders released, 33 POs, 0 rush POs.

## Where the money went

Income **$78,190**. Expenses **$163,341** (stock bought shows as Inventory). Loan principal repaid **$0** (debt, not an expense).

| Income | $ |
|---|---|
| Case Pick | 76,541 |
| Handling | 1,649 |

| Expense | $ |
|---|---|
| Inventory | 155,217 |
| Wages | 3,128 |
| Maintenance | 2,782 |
| Groundskeeping | 1,094 |
| Lease / Mortgage | 1,026 |
| Pallet Lease and Repair | 63 |
| Loss Prevention | 31 |

## Change since last block
- Fixed / no longer seen: **0**
- New this block: **5**
  - VEHICLE-STATIONARY|RT_Full(Clone) has a driver, hasn't moved in #s while # task(s) it could take wait
  - WARN|[OrderSelectionTaskDriver] 'Employee_Kenneth Martinez' made no progress on order OG# for # game minutes - staging the # case(s) picked and freeing the rest.
  - WARN|[OrderSelectionTaskDriver] 'Employee_Gloria Walker' made no progress on order OG# for # game minutes - staging the # case(s) picked and freeing the rest.
  - WARN|[AisleFlow] 'Employee_Gloria Walker': could not reach the aisle entry for 'bay ## (aisle circuit #/#)' - trying the direct route.
  - WARN|[InventoryService] Lane #B claim by reach truck RT_Full(Clone) (Anna Cartwright, PalletPick) was held for over #s - treating it as leaked.

## Bugs found (5 distinct, 5 incidents)

| Incidents | Bug |
|---|---|
| 1 | VEHICLE-STATIONARY — RT_Full(Clone) has a driver, hasn't moved in #s while # task(s) it could take wait |
| 1 | WARN — [OrderSelectionTaskDriver] 'Employee_Kenneth Martinez' made no progress on order OG# for # game minutes - staging the # case(s) picked and freeing the rest. |
| 1 | WARN — [OrderSelectionTaskDriver] 'Employee_Gloria Walker' made no progress on order OG# for # game minutes - staging the # case(s) picked and freeing the rest. |
| 1 | WARN — [AisleFlow] 'Employee_Gloria Walker': could not reach the aisle entry for 'bay ## (aisle circuit #/#)' - trying the direct route. |
| 1 | WARN — [InventoryService] Lane #B claim by reach truck RT_Full(Clone) (Anna Cartwright, PalletPick) was held for over #s - treating it as leaked. |

## Present when the block started (0, not in the score, but they DO count against the step 1 gate)

_Leftovers from the loaded save, seen in the first 15 game minutes. Real save/load bugs: kept out of the score so blocks stay comparable, but a save that loads with them fails the gate until they are fixed._


## First sightings (with stack traces)

- **WARN** (day 3): [OrderSelectionTaskDriver] 'Employee_Kenneth Martinez' made no progress on order OG3219 for 10 game minutes - staging the 19 case(s) picked and freeing the rest.
- **WARN** (day 3): [OrderSelectionTaskDriver] 'Employee_Gloria Walker' made no progress on order OG3215 for 10 game minutes - staging the 42 case(s) picked and freeing the rest.
- **WARN** (day 3): [AisleFlow] 'Employee_Gloria Walker': could not reach the aisle entry for 'bay 02-01 (aisle circuit 11/17)' - trying the direct route.
- **WARN** (day 3): [InventoryService] Lane 1B claim by reach truck RT_Full(Clone) (Anna Cartwright, PalletPick) was held for over 120s - treating it as leaked.
- **VEHICLE-STATIONARY** (day 4): RT_Full(Clone) has a driver, hasn't moved in 225s while 2 task(s) it could take wait

## Bot actions (first 400)
- d1 signed recurring Contract_Starter
- d1 gave 27 item(s) a pick face
- d1 PO IG1354 Ambrose Fine Foods: 6 plt $14,016
- d1 topped Ambrose Fine Foods up to its 240-case minimum (288 cs)
- d1 placed parked Inbound Ambrose Fine Foods day 1 block 18 door 1
- d1 PO IG1355 Anchor Point Foods: 6 plt $3,756
- d1 placed parked Inbound Anchor Point Foods day 1 block 19 door 2
- d1 PO IG1356 Coastal Cargo Exchange: 5 plt $5,632
- d1 topped Coastal Cargo Exchange up to its 240-case minimum (268 cs)
- d1 placed parked Inbound Coastal Cargo Exchange day 1 block 22 door 1
- d1 PO IG1357 Backdoor Bill's Overstock: 2 plt $544
- d1 signed bulk BULK_Odd-Shape Orchards_D1_0
- d1 placed parked Inbound Backdoor Bill's Overstock day 1 block 23 door 2
- d1 gave 1 item(s) a pick face
- d1 PO IG1358 Fairweather Trading Co.: 8 plt $6,125
- d1 topped Fairweather Trading Co. up to its 240-case minimum (253 cs)
- d1 placed parked Inbound Fairweather Trading Co. day 1 block 25 door 2
- d1 PO IG1359 Bulk Basin Foods: 4 plt $1,912
- d1 placed parked Inbound Bulk Basin Foods day 1 block 26 door 1
- d1 PO IG1360 Golden Grove Gourmet: 6 plt $12,795
- d1 topped Golden Grove Gourmet up to its 240-case minimum (255 cs)
- d1 placed parked Inbound Golden Grove Gourmet day 1 block 29 door 1
- d1 PO IG1361 Homestead Market Co.: 2 plt $3,096
- d1 placed parked Inbound Homestead Market Co. day 1 block 31 door 2
- d1 PO IG1362 Bulk Basin Foods: 1 plt $576
- d1 placed parked Inbound Bulk Basin Foods day 1 block 33 door 1
- d1 PO IG1363 Fairweather Trading Co.: 8 plt $4,864
- d1 topped Fairweather Trading Co. up to its 240-case minimum (256 cs)
- d1 placed parked Inbound Fairweather Trading Co. day 1 block 33 door 2
- d1 PO IG1364 Coastal Cargo Exchange: 7 plt $13,440
- d1 placed parked Inbound Coastal Cargo Exchange day 1 block 34 door 1
- d1 PO IG1365 Backdoor Bill's Overstock: 8 plt $2,176
- d1 placed parked Inbound Backdoor Bill's Overstock day 1 block 39 door 1
- d1 booked Odd-Shape Orchards day 2 block 16 door 2 (pallet-only, 15 pallet pick(s) / 2 reach truck(s): stock ready hour 26 + 5.5h of work)
- d2 released 1 order(s): OG3216 (trailer 7.0 h away; 5.5 h work + 2 h)
- d2 released 1 order(s): OG2214 (trailer 7.0 h away; 5.3 h work + 2 h)
- d2 gave 20 item(s) a pick face (2 more have no free pick slot)
- d2 PO IG2366 Bulk Basin Foods: 7 plt $4,054
- d2 placed parked Inbound Bulk Basin Foods day 2 block 36 door 2
- d2 2 item(s) need a pick face but no free pick slot fits
- d2 PO IG2367 Fairweather Trading Co.: 5 plt $8,303
- d2 topped Fairweather Trading Co. up to its 240-case minimum (277 cs)
- d2 placed parked Inbound Fairweather Trading Co. day 2 block 41 door 2
- d2 PO IG2368 Backdoor Bill's Overstock: 2 plt $2,480
- d2 placed parked Inbound Backdoor Bill's Overstock day 2 block 42 door 1
- d2 PO IG2369 Coastal Cargo Exchange: 4 plt $5,752
- d2 topped Coastal Cargo Exchange up to its 240-case minimum (256 cs)
- d2 placed parked Inbound Coastal Cargo Exchange day 2 block 44 door 1
- d2 signed recurring Contract_HighVolume
- d2 PO IG2370 Anchor Point Foods: 2 plt $1,536
- d2 placed parked Inbound Anchor Point Foods day 2 block 45 door 2
- d2 PO IG2371 Golden Grove Gourmet: 5 plt $9,390
- d2 topped Golden Grove Gourmet up to its 240-case minimum (245 cs)
- d2 placed parked Inbound Golden Grove Gourmet day 3 block 0 door 1
- d2 PO IG2372 Blue Ridge Provisions: 3 plt $3,570
- d2 topped Blue Ridge Provisions up to its 120-case minimum (150 cs)
- d2 placed parked Inbound Blue Ridge Provisions day 3 block 0 door 2
- d2 PO IG2373 Homestead Market Co.: 2 plt $1,212
- d2 placed parked Inbound Homestead Market Co. day 3 block 2 door 2
- d2 2 item(s) need a pick face but no free pick slot fits
- d2 PO IG2374 Ambrose Fine Foods: 4 plt $10,008
- d2 topped Ambrose Fine Foods up to its 240-case minimum (264 cs)
- d2 placed parked Inbound Ambrose Fine Foods day 3 block 4 door 1
- d2 PO IG2375 Coastal Cargo Exchange: 6 plt $5,016
- d2 topped Coastal Cargo Exchange up to its 240-case minimum (264 cs)
- d2 placed parked Inbound Coastal Cargo Exchange day 3 block 4 door 2
- d2 PO IG2376 Backdoor Bill's Overstock: 1 plt $1,400
- d3 placed parked Inbound Backdoor Bill's Overstock day 3 block 7 door 1
- d3 PO IG3377 Fairweather Trading Co.: 11 plt $4,272
- d3 topped Fairweather Trading Co. up to its 240-case minimum (240 cs)
- d3 placed parked Inbound Fairweather Trading Co. day 3 block 8 door 1
- d3 PO IG3378 Anchor Point Foods: 1 plt $520
- d3 placed parked Inbound Anchor Point Foods day 3 block 8 door 2
- d3 PO IG3379 Bulk Basin Foods: 1 plt $400
- d3 placed parked Inbound Bulk Basin Foods day 3 block 9 door 2
- d3 2 item(s) need a pick face but no free pick slot fits
- d3 2 item(s) need a pick face but no free pick slot fits
- d3 released 1 order(s): OG3219 (trailer 6.0 h away; 4.1 h work + 2 h)
- d3 released 1 order(s): OG3215 (trailer 6.5 h away; 7.3 h work + 2 h)
- d3 signed bulk BULK_Chubby Chipmunk Cookies_D3_0
- d3 PO IG3380 Ambrose Fine Foods: 5 plt $8,880
- d3 topped Ambrose Fine Foods up to its 240-case minimum (240 cs)
- d3 placed parked Inbound Ambrose Fine Foods day 3 block 24 door 1
- d3 PO IG3381 Coastal Cargo Exchange: 3 plt $5,040
- d3 placed parked Inbound Coastal Cargo Exchange day 3 block 25 door 2
- d3 PO IG3382 Bulk Basin Foods: 8 plt $6,440
- d3 placed parked Inbound Bulk Basin Foods day 3 block 28 door 1
- d3 booked Chubby Chipmunk Cookies day 4 block 8 door 1 (case-pick, 1 picklist(s) / 3 selector(s), 14 pallet pick(s) / 2 reach truck(s): stock ready hour 68 + 7.0h of work)
- d3 2 item(s) need a pick face but no free pick slot fits
- d3 PO IG3383 Bulk Basin Foods: 1 plt $104
- d3 placed parked Inbound Bulk Basin Foods day 3 block 34 door 2
- d3 PO IG3384 Homestead Market Co.: 1 plt $672
- d3 placed parked Inbound Homestead Market Co. day 3 block 36 door 1
- d3 PO IG3385 Bulk Basin Foods: 4 plt $1,836
- d3 placed parked Inbound Bulk Basin Foods day 3 block 37 door 1
- d3 PO IG3386 Fairweather Trading Co.: 6 plt $5,400
- d3 topped Fairweather Trading Co. up to its 240-case minimum (270 cs)
- d3 placed parked Inbound Fairweather Trading Co. day 3 block 38 door 2
- d3 2 item(s) need a pick face but no free pick slot fits
- d3 released 1 order(s): OG4221 (trailer 6.5 h away; 4.9 h work + 2 h)
- d3 2 item(s) need a pick face but no free pick slot fits
