# Playtest block 16 — days 1–4

## Score: **92.9 (+5.4)** / 100

| Component | Weight | This block |
|---|---|---|
| On-time (out 100% over 28 plt, 5 shipped, 0 fined | in 100%, 31 of 31 POs at a door on time) | 10% | 100.0 (0.0) |
| Fill rate | 10% | 100.0 (0.0) |
| Throughput (38 plt vs target 36) | 10% | 100.0 (0.0) |
| Revenue ($110,300) | not scored | 100.0 (0.0) |
| Net Profit (+55,793) | 10% | 100.0 (0.0) |
| Cash health (floor $15,000) | 0% | 100.0 (0.0) |
| Reliability (bugs) | 50% | 85.7 (+10.7) |
| Reputation (0 to 225) | 10% | 100.0 (0.0) |

Orders shipped **5**, late/fined **0**, pallets shipped **38**. Cash $178,075 → $113,916 (-64,159). Stock at cost $0 → $119,952 (offsets stock bought in Net Profit).
Bot did: 5 contracts signed, 35 dock bookings, 5 orders released, 32 POs, 0 rush POs.

## Where the money went

Income **$110,300**. Expenses **$174,459** (stock bought shows as Inventory). Loan principal repaid **$0** (debt, not an expense).

| Income | $ |
|---|---|
| Case Pick | 108,283 |
| Handling | 2,017 |

| Expense | $ |
|---|---|
| Inventory | 166,335 |
| Wages | 3,128 |
| Maintenance | 2,782 |
| Groundskeeping | 1,094 |
| Lease / Mortgage | 1,026 |
| Pallet Lease and Repair | 63 |
| Loss Prevention | 31 |

## Change since last block
- Fixed / no longer seen: **2**
  - OVERLAP| Pallet_#_Slot#_Tier# & Pallet_#_Slot#_Tier# @(#, #)
  - WARN|[ReceiverReceivingWorkflow] Arrival callback fired for pallet #-d#b##bf##-# but the employee is #m away (max #m) — refusing to start receiving.
- New this block: **2**
  - WARN|[OrderSelectionTaskDriver] 'Employee_Kenneth Martinez' made no progress on order OG# for # game minutes - handing the task back to the queue.
  - WARN|[OrderSelectionTaskDriver] 'Employee_Gloria Walker' made no progress on order OG# for # game minutes - handing the task back to the queue.

## Bugs found (2 distinct, 2 incidents)

| Incidents | Bug |
|---|---|
| 1 | WARN — [OrderSelectionTaskDriver] 'Employee_Kenneth Martinez' made no progress on order OG# for # game minutes - handing the task back to the queue. |
| 1 | WARN — [OrderSelectionTaskDriver] 'Employee_Gloria Walker' made no progress on order OG# for # game minutes - handing the task back to the queue. |

## Present when the block started (0, not in the score, but they DO count against the step 1 gate)

_Leftovers from the loaded save, seen in the first 15 game minutes. Real save/load bugs: kept out of the score so blocks stay comparable, but a save that loads with them fails the gate until they are fixed._


## First sightings (with stack traces)

- **WARN** (day 3): [OrderSelectionTaskDriver] 'Employee_Kenneth Martinez' made no progress on order OG3216 for 10 game minutes - handing the task back to the queue.
- **WARN** (day 3): [OrderSelectionTaskDriver] 'Employee_Gloria Walker' made no progress on order OG3216 for 10 game minutes - handing the task back to the queue.

## Bot actions (first 400)
- d1 signed recurring Contract_Starter
- d1 gave 18 item(s) a pick face
- d1 PO IG1248 Bulk Basin Foods: 3 plt $1,404
- d1 placed parked Inbound Bulk Basin Foods day 1 block 18 door 1
- d1 PO IG1249 Backdoor Bill's Overstock: 2 plt $1,532
- d1 placed parked Inbound Backdoor Bill's Overstock day 1 block 19 door 2
- d1 PO IG1250 Ambrose Fine Foods: 7 plt $10,992
- d1 topped Ambrose Fine Foods up to its 240-case minimum (240 cs)
- d1 placed parked Inbound Ambrose Fine Foods day 1 block 20 door 1
- d1 PO IG1251 Fairweather Trading Co.: 8 plt $6,552
- d1 topped Fairweather Trading Co. up to its 240-case minimum (293 cs)
- d1 signed bulk BULK_Cluck & Cover Poultry_D1_0
- d1 placed parked Inbound Fairweather Trading Co. day 1 block 21 door 2
- d1 PO IG1252 Anchor Point Foods: 3 plt $1,936
- d1 placed parked Inbound Anchor Point Foods day 1 block 25 door 1
- d1 PO IG1253 Homestead Market Co.: 1 plt $1,120
- d1 placed parked Inbound Homestead Market Co. day 1 block 27 door 1
- d1 PO IG1254 Blue Ridge Provisions: 3 plt $3,915
- d1 topped Blue Ridge Provisions up to its 120-case minimum (135 cs)
- d1 placed parked Inbound Blue Ridge Provisions day 1 block 27 door 2
- d1 PO IG1255 Anchor Point Foods: 1 plt $520
- d1 placed parked Inbound Anchor Point Foods day 1 block 28 door 1
- d1 PO IG1256 Golden Grove Gourmet: 5 plt $6,325
- d1 topped Golden Grove Gourmet up to its 240-case minimum (275 cs)
- d1 placed parked Inbound Golden Grove Gourmet day 1 block 29 door 1
- d1 PO IG1257 Blue Ridge Provisions: 5 plt $3,120
- d1 topped Blue Ridge Provisions up to its 120-case minimum (120 cs)
- d1 placed parked Inbound Blue Ridge Provisions day 1 block 29 door 2
- d1 PO IG1258 Bulk Basin Foods: 5 plt $3,252
- d1 placed parked Inbound Bulk Basin Foods day 1 block 33 door 1
- d1 booked Cluck & Cover Poultry day 2 block 2 door 2 (case-pick, 1 picklist(s) / 3 selector(s), 5 pallet pick(s) / 2 reach truck(s): stock ready hour 22 + 2.8h of work)
- d1 released 1 order(s): OG4217 (trailer 4.5 h away; 2.8 h work + 2 h)
- d2 released 1 order(s): OG2215 (trailer 4.5 h away; 2.8 h work + 2 h)
- d2 signed bulk BULK_Blocky Bakeshop_D2_0
- d2 gave 2 item(s) a pick face
- d2 PO IG2259 Ambrose Fine Foods: 4 plt $11,424
- d2 placed parked Inbound Ambrose Fine Foods day 2 block 34 door 2
- d2 PO IG2260 Bulk Basin Foods: 3 plt $2,100
- d2 placed parked Inbound Bulk Basin Foods day 2 block 35 door 1
- d2 gave 28 item(s) a pick face (2 more have no free pick slot)
- d2 PO IG2261 Fairweather Trading Co.: 9 plt $8,085
- d2 placed parked Inbound Fairweather Trading Co. day 2 block 37 door 1
- d2 2 item(s) need a pick face but no free pick slot fits
- d2 PO IG2262 Blue Ridge Provisions: 9 plt $21,434
- d2 signed recurring Contract_HighVolume
- d2 placed parked Inbound Blue Ridge Provisions day 2 block 37 door 2
- d2 PO IG2263 Fairweather Trading Co.: 10 plt $5,040
- d2 topped Fairweather Trading Co. up to its 240-case minimum (240 cs)
- d2 placed parked Inbound Fairweather Trading Co. day 3 block 0 door 1
- d2 PO IG2264 Homestead Market Co.: 9 plt $11,890
- d2 placed parked Inbound Homestead Market Co. day 3 block 0 door 2
- d2 PO IG2265 Anchor Point Foods: 8 plt $4,844
- d2 placed parked Inbound Anchor Point Foods day 3 block 6 door 2
- d2 PO IG2266 Coastal Cargo Exchange: 5 plt $5,256
- d2 topped Coastal Cargo Exchange up to its 240-case minimum (252 cs)
- d2 placed parked Inbound Coastal Cargo Exchange day 3 block 7 door 1
- d2 2 item(s) need a pick face but no free pick slot fits
- d2 PO IG2267 Golden Grove Gourmet: 7 plt $12,810
- d2 topped Golden Grove Gourmet up to its 240-case minimum (260 cs)
- d2 placed parked Inbound Golden Grove Gourmet day 3 block 11 door 1
- d3 PO IG3268 Bulk Basin Foods: 8 plt $3,609
- d3 placed parked Inbound Bulk Basin Foods day 3 block 12 door 2
- d3 PO IG3269 Blue Ridge Provisions: 3 plt $4,355
- d3 placed parked Inbound Blue Ridge Provisions day 3 block 16 door 1
- d3 PO IG3270 Ambrose Fine Foods: 4 plt $10,800
- d3 topped Ambrose Fine Foods up to its 240-case minimum (288 cs)
- d3 placed parked Inbound Ambrose Fine Foods day 3 block 18 door 1
- d3 booked Blocky Bakeshop day 3 block 36 door 1 (pallet-only, 11 pallet pick(s) / 2 reach truck(s): stock ready hour 62 + 2.2h of work)
- d3 2 item(s) need a pick face but no free pick slot fits
- d3 released 1 order(s): OG3221 (trailer 6.5 h away; 4.8 h work + 2 h)
- d3 2 item(s) need a pick face but no free pick slot fits
- d3 released 1 order(s): OG3216 (trailer 7.0 h away; 6.8 h work + 2 h)
- d3 released 1 order(s): OG5218 (trailer 7.5 h away; 5.6 h work + 2 h)
- d3 2 item(s) need a pick face but no free pick slot fits
- d3 PO IG3271 Bulk Basin Foods: 1 plt $576
- d3 placed parked Inbound Bulk Basin Foods day 3 block 40 door 2
- d3 PO IG3272 Anchor Point Foods: 1 plt $392
- d3 placed parked Inbound Anchor Point Foods day 3 block 41 door 2
- d3 PO IG3273 Backdoor Bill's Overstock: 2 plt $512
- d3 placed parked Inbound Backdoor Bill's Overstock day 3 block 42 door 2
- d3 signed bulk BULK_The Cracker Barrel Caravan_D3_0
- d3 PO IG3274 Fairweather Trading Co.: 8 plt $6,056
- d3 topped Fairweather Trading Co. up to its 240-case minimum (240 cs)
- d3 placed parked Inbound Fairweather Trading Co. day 4 block 0 door 1
- d3 PO IG3275 Blue Ridge Provisions: 7 plt $13,909
- d3 placed parked Inbound Blue Ridge Provisions day 3 block 43 door 1
- d3 PO IG3276 Anchor Point Foods: 2 plt $1,215
- d3 placed parked Inbound Anchor Point Foods day 3 block 44 door 2
- d3 2 item(s) need a pick face but no free pick slot fits
- d3 PO IG3277 Homestead Market Co.: 1 plt $960
- d3 placed parked Inbound Homestead Market Co. day 3 block 46 door 2
- d3 PO IG3278 Backdoor Bill's Overstock: 1 plt $240
- d3 placed parked Inbound Backdoor Bill's Overstock day 3 block 47 door 2
- d3 booked The Cracker Barrel Caravan day 4 block 18 door 1 (case-pick, 1 picklist(s) / 3 selector(s), 9 pallet pick(s) / 2 reach truck(s): stock ready hour 78 + 2.2h of work)
- d3 PO IG3279 Bulk Basin Foods: 1 plt $160
- d3 placed parked Inbound Bulk Basin Foods day 4 block 0 door 2
