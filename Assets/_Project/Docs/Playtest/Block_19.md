# Playtest block 19 — days 1–4

## Score: **89.8 (-0.1)** / 100

| Component | Weight | This block |
|---|---|---|
| On-time (out 76% over 31 plt, 4 shipped, 1 fined | in 96%, 24 of 25 POs at a door on time) | 10% | 86.0 (-14.0) |
| Fill rate | 10% | 97.8 (-2.1) |
| Throughput (31 plt vs target 36) | 10% | 86.1 (-13.9) |
| Revenue ($115,679) | not scored | 100.0 (0.0) |
| Net Profit (+48,842) | 10% | 100.0 (0.0) |
| Cash health (floor $15,000) | 0% | 100.0 (0.0) |
| Reliability (bugs) | 50% | 85.7 (+5.7) |
| Reputation (0 to 157) | 10% | 100.0 (0.0) |

Orders shipped **4**, late/fined **1**, pallets shipped **31**. Cash $178,075 → $147,031 (-31,044). Stock at cost $0 → $79,886 (offsets stock bought in Net Profit).
Bot did: 4 contracts signed, 27 dock bookings, 5 orders released, 25 POs, 0 rush POs.

## Where the money went

Income **$115,679**. Expenses **$146,723** (stock bought shows as Inventory). Loan principal repaid **$0** (debt, not an expense).

| Income | $ |
|---|---|
| Case Pick | 112,795 |
| Handling | 2,884 |

| Expense | $ |
|---|---|
| Inventory | 135,883 |
| Wages | 3,128 |
| Maintenance | 2,782 |
| Fines | 2,716 |
| Groundskeeping | 1,094 |
| Lease / Mortgage | 1,026 |
| Pallet Lease and Repair | 63 |
| Loss Prevention | 31 |

## Late orders - state when it came due
- 1 x loaded but the truck had not left
- 1 x inbound PO got a door late

- day 2: OG2196 (Sneaky Pete's Seafood) was loaded but the truck had not left. Fined $2,716. Lines 19, 480 cs, released=True.
- day 3: IG2331: inbound PO got a door late (55 min past its due time).

## Change since last block
- Fixed / no longer seen: **1**
  - OVERLAP| Pallet_#_Slot#_Tier# & Pallet_#_Slot#_Tier# @(#, #)
- New this block: **2**
  - WARN|[ReceiverReceivingWorkflow] Arrival callback fired for pallet #-f#ea#-bd### but the employee is #m away (max #m) — refusing to start receiving.
  - WARN|[OrderSelectionTaskDriver] 'Employee_Kenneth Martinez' made no progress on order OG# for # game minutes - staging the # case(s) picked and freeing the rest.

## Bugs found (2 distinct, 2 incidents)

| Incidents | Bug |
|---|---|
| 1 | WARN — [ReceiverReceivingWorkflow] Arrival callback fired for pallet #-f#ea#-bd### but the employee is #m away (max #m) — refusing to start receiving. |
| 1 | WARN — [OrderSelectionTaskDriver] 'Employee_Kenneth Martinez' made no progress on order OG# for # game minutes - staging the # case(s) picked and freeing the rest. |

## Present when the block started (0, not in the score, but they DO count against the step 1 gate)

_Leftovers from the loaded save, seen in the first 15 game minutes. Real save/load bugs: kept out of the score so blocks stay comparable, but a save that loads with them fails the gate until they are fixed._


## First sightings (with stack traces)

- **WARN** (day 1): [ReceiverReceivingWorkflow] Arrival callback fired for pallet 2bdaa80a-f4ea-4884-bd18-65ca68ba6146 but the employee is 40.6m away (max 4.5m) — refusing to start receiving.
- **WARN** (day 3): [OrderSelectionTaskDriver] 'Employee_Kenneth Martinez' made no progress on order OG3200 for 10 game minutes - staging the 25 case(s) picked and freeing the rest.

## Bot actions (first 400)
- d1 signed recurring Contract_Starter
- d1 gave 48 item(s) a pick face (2 more have no free pick slot)
- d1 PO IG1309 Bulk Basin Foods: 10 plt $5,252
- d1 placed parked Inbound Bulk Basin Foods day 1 block 18 door 1
- d1 2 item(s) need a pick face but no free pick slot fits
- d1 PO IG1310 Blue Ridge Provisions: 6 plt $8,160
- d1 placed parked Inbound Blue Ridge Provisions day 1 block 19 door 2
- d1 PO IG1311 Ambrose Fine Foods: 7 plt $15,396
- d1 placed parked Inbound Ambrose Fine Foods day 1 block 23 door 2
- d1 PO IG1312 Bulk Basin Foods: 7 plt $4,250
- d1 signed bulk BULK_Fizz-Pop Soda Works_D1_0
- d1 placed parked Inbound Bulk Basin Foods day 1 block 25 door 1
- d1 PO IG1313 Bulk Basin Foods: 5 plt $2,272
- d1 placed parked Inbound Bulk Basin Foods day 1 block 28 door 2
- d1 PO IG1314 Golden Grove Gourmet: 6 plt $13,360
- d1 topped Golden Grove Gourmet up to its 240-case minimum (275 cs)
- d1 placed parked Inbound Golden Grove Gourmet day 1 block 30 door 1
- d1 PO IG1315 Homestead Market Co.: 5 plt $4,908
- d1 placed parked Inbound Homestead Market Co. day 1 block 32 door 2
- d1 PO IG1316 Coastal Cargo Exchange: 6 plt $6,232
- d1 topped Coastal Cargo Exchange up to its 240-case minimum (280 cs)
- d1 placed parked Inbound Coastal Cargo Exchange day 1 block 34 door 1
- d1 2 item(s) need a pick face but no free pick slot fits
- d1 PO IG1317 Blue Ridge Provisions: 2 plt $2,960
- d1 placed parked Inbound Blue Ridge Provisions day 1 block 36 door 2
- d1 PO IG1318 Anchor Point Foods: 3 plt $1,936
- d1 placed parked Inbound Anchor Point Foods day 1 block 38 door 1
- d1 PO IG1319 Homestead Market Co.: 3 plt $1,888
- d1 placed parked Inbound Homestead Market Co. day 1 block 38 door 2
- d1 PO IG1320 Ambrose Fine Foods: 5 plt $10,320
- d1 topped Ambrose Fine Foods up to its 240-case minimum (240 cs)
- d1 placed parked Inbound Ambrose Fine Foods day 1 block 40 door 1
- d1 booked Fizz-Pop Soda Works day 2 block 10 door 2 (case-pick, 1 picklist(s) / 3 selector(s), 8 pallet pick(s) / 2 reach truck(s): stock ready hour 25 + 3.1h of work)
- d1 PO IG1321 Fairweather Trading Co.: 8 plt $6,073
- d1 topped Fairweather Trading Co. up to its 240-case minimum (256 cs)
- d1 placed parked Inbound Fairweather Trading Co. day 1 block 40 door 2
- d1 PO IG1322 Homestead Market Co.: 1 plt $1,840
- d1 placed parked Inbound Homestead Market Co. day 1 block 44 door 1
- d1 2 item(s) need a pick face but no free pick slot fits
- d1 PO IG1323 Backdoor Bill's Overstock: 1 plt $272
- d1 placed parked Inbound Backdoor Bill's Overstock day 1 block 45 door 1
- d1 2 item(s) need a pick face but no free pick slot fits
- d2 released 1 order(s): OG2198 (trailer 5.0 h away; 3.1 h work + 2 h)
- d2 2 item(s) need a pick face but no free pick slot fits
- d2 released 1 order(s): OG2196 (trailer 7.5 h away; 5.8 h work + 2 h)
- d2 2 item(s) need a pick face but no free pick slot fits
- d2 2 item(s) need a pick face but no free pick slot fits
- d2 signed bulk BULK_Rooted Robotics_D2_0
- d2 PO IG2324 Blue Ridge Provisions: 2 plt $2,400
- d2 topped Blue Ridge Provisions up to its 120-case minimum (120 cs)
- d2 signed recurring Contract_HighVolume
- d2 placed parked Inbound Blue Ridge Provisions day 2 block 34 door 2
- d2 PO IG2325 Fairweather Trading Co.: 8 plt $9,544
- d2 placed parked Inbound Fairweather Trading Co. day 2 block 36 door 2
- d2 PO IG2326 Bulk Basin Foods: 13 plt $7,195
- d2 placed parked Inbound Bulk Basin Foods day 3 block 0 door 1
- d2 PO IG2327 Backdoor Bill's Overstock: 1 plt $256
- d2 placed parked Inbound Backdoor Bill's Overstock day 2 block 42 door 1
- d2 booked Rooted Robotics day 4 block 0 door 1 (case-pick, 1 picklist(s) / 3 selector(s), 14 pallet pick(s) / 2 reach truck(s): stock ready hour 56 + 5.2h of work)
- d2 PO IG2328 Fairweather Trading Co.: 8 plt $6,180
- d2 topped Fairweather Trading Co. up to its 240-case minimum (274 cs)
- d2 placed parked Inbound Fairweather Trading Co. day 2 block 42 door 2
- d2 2 item(s) need a pick face but no free pick slot fits
- d2 PO IG2329 Anchor Point Foods: 2 plt $1,344
- d2 placed parked Inbound Anchor Point Foods day 2 block 43 door 1
- d2 PO IG2330 Ambrose Fine Foods: 10 plt $10,080
- d2 topped Ambrose Fine Foods up to its 240-case minimum (240 cs)
- d2 placed parked Inbound Ambrose Fine Foods day 3 block 0 door 2
- d2 PO IG2331 Blue Ridge Provisions: 3 plt $6,400
- d2 placed parked Inbound Blue Ridge Provisions day 2 block 45 door 1
- d2 PO IG2332 Golden Grove Gourmet: 5 plt $6,325
- d2 topped Golden Grove Gourmet up to its 240-case minimum (275 cs)
- d2 placed parked Inbound Golden Grove Gourmet day 3 block 7 door 2
- d3 2 item(s) need a pick face but no free pick slot fits
- d3 released 1 order(s): OG3197 (trailer 12.0 h away; 10.4 h work + 2 h)
- d3 released 1 order(s): OG3200 (trailer 10.5 h away; 12.9 h work + 2 h)
- d3 2 item(s) need a pick face but no free pick slot fits
- d3 2 item(s) need a pick face but no free pick slot fits
- d3 PO IG3333 Homestead Market Co.: 1 plt $1,040
- d3 placed parked Inbound Homestead Market Co. day 3 block 27 door 1
- d3 released 1 order(s): OG4199 (trailer 10.0 h away; 9.3 h work + 2 h)
- d3 2 item(s) need a pick face but no free pick slot fits
- d3 2 item(s) need a pick face but no free pick slot fits
