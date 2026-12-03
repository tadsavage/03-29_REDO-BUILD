# Playtest block 25 — days 1–4

## Score: **99.9 (+14.9)** / 100

| Component | Weight | This block |
|---|---|---|
| On-time (out 100% over 46 plt, 5 shipped, 0 fined | in 100%, 29 of 29 POs at a door on time) | 10% | 100.0 (0.0) |
| Fill rate | 10% | 98.9 (+2.1) |
| Throughput (46 plt vs target 36) | 10% | 100.0 (0.0) |
| Revenue ($146,638) | not scored | 100.0 (0.0) |
| Net Profit (+85,234) | 10% | 100.0 (0.0) |
| Cash health (floor $15,000) | 0% | 100.0 (0.0) |
| Reliability (bugs) | 50% | 100.0 (+29.4) |
| Reputation (0 to 211) | 10% | 100.0 (0.0) |

Orders shipped **5**, late/fined **0**, pallets shipped **46**. Cash $178,075 → $168,511 (-9,564). Stock at cost $0 → $94,798 (offsets stock bought in Net Profit).
Bot did: 5 contracts signed, 32 dock bookings, 6 orders released, 29 POs, 0 rush POs.

## Where the money went

Income **$146,638**. Expenses **$156,202** (stock bought shows as Inventory). Loan principal repaid **$0** (debt, not an expense).

| Income | $ |
|---|---|
| Case Pick | 142,685 |
| Handling | 3,953 |

| Expense | $ |
|---|---|
| Inventory | 148,078 |
| Wages | 3,128 |
| Maintenance | 2,782 |
| Groundskeeping | 1,094 |
| Lease / Mortgage | 1,026 |
| Pallet Lease and Repair | 63 |
| Loss Prevention | 31 |

## Change since last block
- Fixed / no longer seen: **3**
  - OVERLAP| Pallet_#_Slot#_Tier# & Pallet_#_Slot#_Tier# @(#, #)
  - WARN|[OrderSelectionTaskDriver] 'Employee_Kenneth Martinez' made no progress on order OG# for # game minutes - handing the task back to the queue.
  - WARN|[OrderSelectionTaskDriver] 'Employee_Gloria Walker' made no progress on order OG# for # game minutes - staging the # case(s) picked and freeing the rest.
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
- d1 gave 38 item(s) a pick face
- d1 PO IG1401 Anchor Point Foods: 10 plt $6,088
- d1 placed parked Inbound Anchor Point Foods day 1 block 18 door 1
- d1 PO IG1402 Coastal Cargo Exchange: 6 plt $6,440
- d1 placed parked Inbound Coastal Cargo Exchange day 1 block 19 door 2
- d1 PO IG1403 Ambrose Fine Foods: 5 plt $11,328
- d1 topped Ambrose Fine Foods up to its 240-case minimum (288 cs)
- d1 placed parked Inbound Ambrose Fine Foods day 1 block 23 door 2
- d1 PO IG1404 Fairweather Trading Co.: 10 plt $6,633
- d1 signed bulk BULK_Honest Harvest Rice_D1_0
- d1 placed parked Inbound Fairweather Trading Co. day 1 block 25 door 1
- d1 gave 1 item(s) a pick face
- d1 PO IG1405 Bulk Basin Foods: 7 plt $3,252
- d1 placed parked Inbound Bulk Basin Foods day 1 block 27 door 2
- d1 PO IG1406 Homestead Market Co.: 9 plt $7,641
- d1 placed parked Inbound Homestead Market Co. day 1 block 32 door 1
- d1 PO IG1407 Golden Grove Gourmet: 6 plt $10,060
- d1 topped Golden Grove Gourmet up to its 240-case minimum (260 cs)
- d1 placed parked Inbound Golden Grove Gourmet day 1 block 32 door 2
- d1 PO IG1408 Fairweather Trading Co.: 8 plt $8,774
- d1 placed parked Inbound Fairweather Trading Co. day 1 block 36 door 2
- d1 booked Honest Harvest Rice day 2 block 10 door 2 (case-pick, 1 picklist(s) / 3 selector(s), 10 pallet pick(s) / 2 reach truck(s): stock ready hour 24 + 4.3h of work)
- d1 PO IG1409 Blue Ridge Provisions: 3 plt $3,915
- d1 topped Blue Ridge Provisions up to its 120-case minimum (135 cs)
- d1 placed parked Inbound Blue Ridge Provisions day 1 block 38 door 1
- d1 PO IG1410 Blue Ridge Provisions: 2 plt $3,400
- d1 topped Blue Ridge Provisions up to its 120-case minimum (200 cs)
- d1 placed parked Inbound Blue Ridge Provisions day 1 block 40 door 1
- d1 released 1 order(s): OG3229 (trailer 6.0 h away; 4.3 h work + 2 h)
- d2 released 1 order(s): OG2227 (trailer 8.5 h away; 6.7 h work + 2 h)
- d2 signed bulk BULK_Rooted Robotics_D2_0
- d2 PO IG2411 Fairweather Trading Co.: 6 plt $5,016
- d2 topped Fairweather Trading Co. up to its 240-case minimum (264 cs)
- d2 placed parked Inbound Fairweather Trading Co. day 2 block 34 door 2
- d2 booked Rooted Robotics day 3 block 4 door 2 (case-pick, 1 picklist(s) / 3 selector(s), 3 pallet pick(s) / 2 reach truck(s): stock ready hour 46 + 3.0h of work)
- d2 gave 6 item(s) a pick face
- d2 PO IG2412 Bulk Basin Foods: 4 plt $2,209
- d2 placed parked Inbound Bulk Basin Foods day 2 block 38 door 2
- d2 PO IG2413 Anchor Point Foods: 5 plt $3,036
- d2 placed parked Inbound Anchor Point Foods day 2 block 41 door 2
- d2 PO IG2414 Ambrose Fine Foods: 4 plt $11,160
- d2 topped Ambrose Fine Foods up to its 240-case minimum (288 cs)
- d2 signed recurring Contract_HighVolume
- d2 placed parked Inbound Ambrose Fine Foods day 2 block 42 door 1
- d2 gave 3 item(s) a pick face (2 more have no free pick slot)
- d2 PO IG2415 Anchor Point Foods: 3 plt $2,027
- d2 placed parked Inbound Anchor Point Foods day 2 block 45 door 1
- d2 2 item(s) need a pick face but no free pick slot fits
- d2 PO IG2416 Bulk Basin Foods: 1 plt $440
- d2 placed parked Inbound Bulk Basin Foods day 2 block 45 door 2
- d2 PO IG2417 Golden Grove Gourmet: 6 plt $12,465
- d2 topped Golden Grove Gourmet up to its 240-case minimum (255 cs)
- d2 placed parked Inbound Golden Grove Gourmet day 3 block 0 door 1
- d2 PO IG2418 Fairweather Trading Co.: 10 plt $7,736
- d2 placed parked Inbound Fairweather Trading Co. day 3 block 4 door 1
- d2 released 1 order(s): OG3230 (trailer 5.0 h away; 3.0 h work + 2 h)
- d2 PO IG2419 Backdoor Bill's Overstock: 1 plt $256
- d2 placed parked Inbound Backdoor Bill's Overstock day 2 block 46 door 2
- d2 PO IG2420 Blue Ridge Provisions: 3 plt $3,240
- d2 placed parked Inbound Blue Ridge Provisions day 3 block 0 door 2
- d2 PO IG2421 Homestead Market Co.: 3 plt $4,992
- d3 placed parked Inbound Homestead Market Co. day 3 block 2 door 2
- d3 2 item(s) need a pick face but no free pick slot fits
- d3 PO IG3422 Coastal Cargo Exchange: 7 plt $4,284
- d3 topped Coastal Cargo Exchange up to its 240-case minimum (252 cs)
- d3 placed parked Inbound Coastal Cargo Exchange day 3 block 7 door 2
- d3 released 1 order(s): OG3233 (trailer 12.0 h away; 10.4 h work + 2 h)
- d3 released 1 order(s): OG3228 (trailer 12.5 h away; 14.0 h work + 2 h)
- d3 2 item(s) need a pick face but no free pick slot fits
- d3 2 item(s) need a pick face but no free pick slot fits
- d3 signed bulk BULK_Mama Tomato Sauces_D3_0
- d3 PO IG3423 Bulk Basin Foods: 7 plt $3,808
- d3 placed parked Inbound Bulk Basin Foods day 3 block 24 door 1
- d3 booked Mama Tomato Sauces day 4 block 4 door 2 (pallet-only, 11 pallet pick(s) / 2 reach truck(s): stock ready hour 66 + 7.7h of work)
- d3 2 item(s) need a pick face but no free pick slot fits
- d3 PO IG3424 Blue Ridge Provisions: 2 plt $2,040
- d3 topped Blue Ridge Provisions up to its 120-case minimum (120 cs)
- d3 placed parked Inbound Blue Ridge Provisions day 3 block 38 door 2
- d3 PO IG3425 Homestead Market Co.: 1 plt $486
- d3 placed parked Inbound Homestead Market Co. day 3 block 40 door 2
- d3 PO IG3426 Fairweather Trading Co.: 10 plt $4,080
- d3 topped Fairweather Trading Co. up to its 240-case minimum (240 cs)
- d3 placed parked Inbound Fairweather Trading Co. day 3 block 41 door 1
- d3 PO IG3427 Anchor Point Foods: 2 plt $1,344
- d3 placed parked Inbound Anchor Point Foods day 3 block 41 door 2
- d3 PO IG3428 Ambrose Fine Foods: 5 plt $11,256
- d3 topped Ambrose Fine Foods up to its 240-case minimum (264 cs)
- d3 placed parked Inbound Ambrose Fine Foods day 3 block 43 door 2
- d3 PO IG3429 Bulk Basin Foods: 1 plt $672
- d3 placed parked Inbound Bulk Basin Foods day 3 block 47 door 2
- d3 2 item(s) need a pick face but no free pick slot fits
- d3 released 1 order(s): OG5235 (trailer 5.5 h away; 3.8 h work + 2 h)
