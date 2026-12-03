# Playtest block 23 — days 1–4

## Score: **100.0 (+17.3)** / 100

| Component | Weight | This block |
|---|---|---|
| On-time (out 100% over 28 plt, 5 shipped, 0 fined | in 100%, 30 of 30 POs at a door on time) | 10% | 100.0 (0.0) |
| Fill rate | 10% | 100.0 (+1.3) |
| Throughput (46 plt vs target 36) | 10% | 100.0 (+5.6) |
| Revenue ($103,906) | not scored | 100.0 (0.0) |
| Net Profit (+34,430) | 10% | 100.0 (0.0) |
| Cash health (floor $15,000) | 0% | 100.0 (0.0) |
| Reliability (bugs) | 50% | 100.0 (+33.3) |
| Reputation (0 to 222) | 10% | 100.0 (0.0) |

Orders shipped **5**, late/fined **0**, pallets shipped **46**. Cash $178,075 → $101,939 (-76,136). Stock at cost $0 → $110,566 (offsets stock bought in Net Profit).
Bot did: 5 contracts signed, 33 dock bookings, 6 orders released, 30 POs, 0 rush POs.

## Where the money went

Income **$103,906**. Expenses **$180,042** (stock bought shows as Inventory). Loan principal repaid **$0** (debt, not an expense).

| Income | $ |
|---|---|
| Case Pick | 102,044 |
| Handling | 1,862 |

| Expense | $ |
|---|---|
| Inventory | 171,918 |
| Wages | 3,128 |
| Maintenance | 2,782 |
| Groundskeeping | 1,094 |
| Lease / Mortgage | 1,026 |
| Pallet Lease and Repair | 63 |
| Loss Prevention | 31 |

## Change since last block
- Fixed / no longer seen: **5**
  - VEHICLE-STATIONARY|RT_Full(Clone) has a driver, hasn't moved in #s while # task(s) it could take wait
  - WARN|[OrderSelectionTaskDriver] 'Employee_Kenneth Martinez' made no progress on order OG# for # game minutes - staging the # case(s) picked and freeing the rest.
  - WARN|[OrderSelectionTaskDriver] 'Employee_Gloria Walker' made no progress on order OG# for # game minutes - staging the # case(s) picked and freeing the rest.
  - WARN|[AisleFlow] 'Employee_Gloria Walker': could not reach the aisle entry for 'bay ## (aisle circuit #/#)' - trying the direct route.
  - WARN|[InventoryService] Lane #B claim by reach truck RT_Full(Clone) (Anna Cartwright, PalletPick) was held for over #s - treating it as leaked.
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
- d1 gave 32 item(s) a pick face
- d1 PO IG1421 Fairweather Trading Co.: 7 plt $6,056
- d1 topped Fairweather Trading Co. up to its 240-case minimum (269 cs)
- d1 placed parked Inbound Fairweather Trading Co. day 1 block 18 door 1
- d1 PO IG1422 Golden Grove Gourmet: 5 plt $9,015
- d1 topped Golden Grove Gourmet up to its 240-case minimum (255 cs)
- d1 placed parked Inbound Golden Grove Gourmet day 1 block 19 door 2
- d1 PO IG1423 Anchor Point Foods: 10 plt $6,250
- d1 placed parked Inbound Anchor Point Foods day 1 block 23 door 1
- d1 PO IG1424 Homestead Market Co.: 3 plt $3,666
- d1 signed bulk BULK_Pony Express Oats_D1_0
- d1 placed parked Inbound Homestead Market Co. day 1 block 23 door 2
- d1 gave 1 item(s) a pick face
- d1 PO IG1425 Backdoor Bill's Overstock: 3 plt $3,672
- d1 placed parked Inbound Backdoor Bill's Overstock day 1 block 25 door 2
- d1 PO IG1426 Fairweather Trading Co.: 13 plt $34,625
- d1 placed parked Inbound Fairweather Trading Co. day 1 block 27 door 2
- d1 PO IG1427 Ambrose Fine Foods: 4 plt $10,200
- d1 topped Ambrose Fine Foods up to its 240-case minimum (264 cs)
- d1 placed parked Inbound Ambrose Fine Foods day 1 block 30 door 1
- d1 PO IG1428 Homestead Market Co.: 2 plt $2,433
- d1 placed parked Inbound Homestead Market Co. day 1 block 33 door 1
- d1 PO IG1429 Blue Ridge Provisions: 3 plt $3,705
- d1 topped Blue Ridge Provisions up to its 120-case minimum (165 cs)
- d1 placed parked Inbound Blue Ridge Provisions day 1 block 35 door 1
- d1 PO IG1430 Bulk Basin Foods: 10 plt $6,220
- d1 placed parked Inbound Bulk Basin Foods day 1 block 36 door 2
- d1 booked Pony Express Oats day 2 block 10 door 2 (case-pick, 1 picklist(s) / 3 selector(s), 13 pallet pick(s) / 2 reach truck(s): stock ready hour 25 + 3.4h of work)
- d2 released 1 order(s): OG2283 (trailer 5.0 h away; 3.4 h work + 2 h)
- d2 released 1 order(s): OG2281 (trailer 6.5 h away; 4.8 h work + 2 h)
- d2 signed bulk BULK_Salty Sailor Pretzel Co._D2_0
- d2 PO IG2431 Bulk Basin Foods: 7 plt $952
- d2 placed parked Inbound Bulk Basin Foods day 2 block 34 door 2
- d2 booked Salty Sailor Pretzel Co. day 3 block 2 door 2 (case-pick, 1 picklist(s) / 3 selector(s), 6 pallet pick(s) / 2 reach truck(s): stock ready hour 47 + 1.7h of work)
- d2 gave 12 item(s) a pick face
- d2 PO IG2432 Fairweather Trading Co.: 7 plt $5,375
- d2 topped Fairweather Trading Co. up to its 240-case minimum (245 cs)
- d2 placed parked Inbound Fairweather Trading Co. day 2 block 39 door 2
- d2 PO IG2433 Bulk Basin Foods: 7 plt $4,187
- d2 signed recurring Contract_HighVolume
- d2 placed parked Inbound Bulk Basin Foods day 2 block 41 door 1
- d2 gave 1 item(s) a pick face
- d2 PO IG2434 Bulk Basin Foods: 1 plt $400
- d2 placed parked Inbound Bulk Basin Foods day 2 block 44 door 2
- d2 PO IG2435 Homestead Market Co.: 3 plt $3,680
- d2 placed parked Inbound Homestead Market Co. day 2 block 45 door 2
- d2 PO IG2436 Anchor Point Foods: 2 plt $1,440
- d2 placed parked Inbound Anchor Point Foods day 2 block 46 door 1
- d2 PO IG2437 Coastal Cargo Exchange: 6 plt $5,256
- d2 topped Coastal Cargo Exchange up to its 240-case minimum (288 cs)
- d2 placed parked Inbound Coastal Cargo Exchange day 3 block 0 door 1
- d2 PO IG2438 Ambrose Fine Foods: 10 plt $10,560
- d2 topped Ambrose Fine Foods up to its 240-case minimum (240 cs)
- d2 placed parked Inbound Ambrose Fine Foods day 3 block 4 door 1
- d2 released 1 order(s): OG5284 (trailer 3.5 h away; 1.7 h work + 2 h)
- d2 PO IG2439 Backdoor Bill's Overstock: 1 plt $1,200
- d2 placed parked Inbound Backdoor Bill's Overstock day 2 block 47 door 2
- d3 signed bulk BULK_Caffeine Fiend Coffee_D3_0
- d3 released 1 order(s): OG3287 (trailer 5.0 h away; 3.3 h work + 2 h)
- d3 PO IG3440 Homestead Market Co.: 2 plt $1,248
- d3 placed parked Inbound Homestead Market Co. day 3 block 24 door 1
- d3 released 1 order(s): OG3282 (trailer 5.5 h away; 5.5 h work + 2 h)
- d3 PO IG3441 Golden Grove Gourmet: 8 plt $11,760
- d3 topped Golden Grove Gourmet up to its 240-case minimum (240 cs)
- d3 placed parked Inbound Golden Grove Gourmet day 3 block 25 door 2
- d3 PO IG3442 Backdoor Bill's Overstock: 4 plt $1,152
- d3 placed parked Inbound Backdoor Bill's Overstock day 3 block 26 door 1
- d3 booked Caffeine Fiend Coffee day 4 block 0 door 1 (case-pick, 1 picklist(s) / 3 selector(s), 11 pallet pick(s) / 2 reach truck(s): stock ready hour 67 + 4.2h of work)
- d3 gave 1 item(s) a pick face
- d3 PO IG3443 Homestead Market Co.: 2 plt $2,480
- d3 placed parked Inbound Homestead Market Co. day 3 block 34 door 2
- d3 PO IG3444 Bulk Basin Foods: 4 plt $1,712
- d3 placed parked Inbound Bulk Basin Foods day 3 block 36 door 1
- d3 gave 1 item(s) a pick face (2 more have no free pick slot)
- d3 PO IG3445 Anchor Point Foods: 4 plt $2,288
- d3 placed parked Inbound Anchor Point Foods day 3 block 36 door 2
- d3 2 item(s) need a pick face but no free pick slot fits
- d3 PO IG3446 Fairweather Trading Co.: 6 plt $5,654
- d3 topped Fairweather Trading Co. up to its 240-case minimum (255 cs)
- d3 placed parked Inbound Fairweather Trading Co. day 3 block 39 door 1
- d3 PO IG3447 Golden Grove Gourmet: 6 plt $11,940
- d3 topped Golden Grove Gourmet up to its 240-case minimum (255 cs)
- d3 placed parked Inbound Golden Grove Gourmet day 3 block 39 door 2
- d3 PO IG3448 Homestead Market Co.: 1 plt $840
- d3 placed parked Inbound Homestead Market Co. day 3 block 43 door 1
- d3 PO IG3449 Bulk Basin Foods: 2 plt $1,232
- d3 placed parked Inbound Bulk Basin Foods day 3 block 43 door 2
- d3 released 1 order(s): OG4289 (trailer 4.0 h away; 2.2 h work + 2 h)
- d3 PO IG3450 Ambrose Fine Foods: 4 plt $12,720
- d3 topped Ambrose Fine Foods up to its 240-case minimum (240 cs)
- d3 placed parked Inbound Ambrose Fine Foods day 3 block 44 door 1
- d3 2 item(s) need a pick face but no free pick slot fits
