# Playtest block 13 — days 1–4

## Score: **96.2 (+9.5)** / 100

| Component | Weight | This block |
|---|---|---|
| On-time (out 100% over 46 plt, 5 shipped, 0 fined | in 100%, 33 of 33 POs at a door on time) | 10% | 100.0 (0.0) |
| Fill rate | 10% | 100.0 (0.0) |
| Throughput (46 plt vs target 36) | 10% | 100.0 (+33.3) |
| Revenue ($145,148) | not scored | 100.0 (0.0) |
| Net Profit (+82,167) | 10% | 100.0 (0.0) |
| Cash health (floor $15,000) | 0% | 100.0 (0.0) |
| Reliability (bugs) | 50% | 92.3 (+12.3) |
| Reputation (0 to 230) | 10% | 100.0 (0.0) |

Orders shipped **5**, late/fined **0**, pallets shipped **46**. Cash $178,075 → $151,573 (-26,502). Stock at cost $0 → $108,669 (offsets stock bought in Net Profit).
Bot did: 5 contracts signed, 36 dock bookings, 6 orders released, 33 POs, 0 rush POs.

## Where the money went

Income **$145,148**. Expenses **$171,650** (stock bought shows as Inventory). Loan principal repaid **$0** (debt, not an expense).

| Income | $ |
|---|---|
| Case Pick | 141,064 |
| Handling | 4,084 |

| Expense | $ |
|---|---|
| Inventory | 163,526 |
| Wages | 3,128 |
| Maintenance | 2,782 |
| Groundskeeping | 1,094 |
| Lease / Mortgage | 1,026 |
| Pallet Lease and Repair | 63 |
| Loss Prevention | 31 |

## Change since last block
- Fixed / no longer seen: **1**
  - WARN|[OrderSelectionTaskDriver] 'Employee_Kenneth Martinez' made no progress on order OG# for # game minutes - handing the task back to the queue.
- New this block: **0**

## Bugs found (1 distinct, 1 incidents)

| Incidents | Bug |
|---|---|
| 1 | WARN — [OrderSelectionTaskDriver] 'Employee_Gloria Walker' made no progress on order OG# for # game minutes - handing the task back to the queue. |

## Present when the block started (0, not in the score, but they DO count against the step 1 gate)

_Leftovers from the loaded save, seen in the first 15 game minutes. Real save/load bugs: kept out of the score so blocks stay comparable, but a save that loads with them fails the gate until they are fixed._


## First sightings (with stack traces)

- **WARN** (day 2): [OrderSelectionTaskDriver] 'Employee_Gloria Walker' made no progress on order OG2182 for 10 game minutes - handing the task back to the queue.

## Bot actions (first 400)
- d1 signed recurring Contract_Starter
- d1 gave 37 item(s) a pick face
- d1 PO IG1145 Bulk Basin Foods: 9 plt $4,768
- d1 placed parked Inbound Bulk Basin Foods day 1 block 18 door 1
- d1 PO IG1146 Ambrose Fine Foods: 6 plt $12,456
- d1 placed parked Inbound Ambrose Fine Foods day 1 block 19 door 2
- d1 PO IG1147 Anchor Point Foods: 4 plt $2,384
- d1 placed parked Inbound Anchor Point Foods day 1 block 23 door 2
- d1 PO IG1148 Fairweather Trading Co.: 11 plt $7,977
- d1 signed bulk BULK_Rooted Robotics_D1_0
- d1 placed parked Inbound Fairweather Trading Co. day 1 block 24 door 1
- d1 PO IG1149 Blue Ridge Provisions: 3 plt $3,810
- d1 placed parked Inbound Blue Ridge Provisions day 1 block 26 door 2
- d1 PO IG1150 Fairweather Trading Co.: 5 plt $6,148
- d1 topped Fairweather Trading Co. up to its 240-case minimum (244 cs)
- d1 placed parked Inbound Fairweather Trading Co. day 1 block 28 door 2
- d1 PO IG1151 Anchor Point Foods: 6 plt $3,482
- d1 placed parked Inbound Anchor Point Foods day 1 block 31 door 1
- d1 PO IG1152 Homestead Market Co.: 2 plt $1,185
- d1 placed parked Inbound Homestead Market Co. day 1 block 32 door 2
- d1 PO IG1153 Backdoor Bill's Overstock: 1 plt $272
- d1 placed parked Inbound Backdoor Bill's Overstock day 1 block 34 door 2
- d1 PO IG1154 Coastal Cargo Exchange: 4 plt $4,800
- d1 topped Coastal Cargo Exchange up to its 240-case minimum (240 cs)
- d1 placed parked Inbound Coastal Cargo Exchange day 1 block 35 door 1
- d1 PO IG1155 Golden Grove Gourmet: 5 plt $8,275
- d1 topped Golden Grove Gourmet up to its 240-case minimum (245 cs)
- d1 placed parked Inbound Golden Grove Gourmet day 1 block 35 door 2
- d1 PO IG1156 Fairweather Trading Co.: 10 plt $6,240
- d1 topped Fairweather Trading Co. up to its 240-case minimum (240 cs)
- d1 placed parked Inbound Fairweather Trading Co. day 1 block 38 door 1
- d1 PO IG1157 Coastal Cargo Exchange: 3 plt $5,760
- d1 topped Coastal Cargo Exchange up to its 240-case minimum (240 cs)
- d1 placed parked Inbound Coastal Cargo Exchange day 1 block 39 door 2
- d1 PO IG1158 Backdoor Bill's Overstock: 1 plt $1,700
- d1 placed parked Inbound Backdoor Bill's Overstock day 1 block 41 door 2
- d1 PO IG1159 Bulk Basin Foods: 4 plt $2,304
- d1 placed parked Inbound Bulk Basin Foods day 1 block 42 door 2
- d1 booked Rooted Robotics day 2 block 8 door 2 (pallet-only, 4 pallet pick(s) / 2 reach truck(s): stock ready hour 26 + 1.5h of work)
- d2 released 1 order(s): OG3184 (trailer 3.5 h away; 1.5 h work + 2 h)
- d2 released 1 order(s): OG2182 (trailer 6.0 h away; 4.0 h work + 2 h)
- d2 signed bulk BULK_Caffeine Fiend Coffee_D2_0
- d2 PO IG2160 Bulk Basin Foods: 9 plt $3,744
- d2 placed parked Inbound Bulk Basin Foods day 2 block 34 door 2
- d2 booked Caffeine Fiend Coffee day 3 block 4 door 2 (case-pick, 1 picklist(s) / 3 selector(s), 9 pallet pick(s) / 2 reach truck(s): stock ready hour 47 + 2.0h of work)
- d2 signed recurring Contract_HighVolume
- d2 gave 11 item(s) a pick face (2 more have no free pick slot)
- d2 PO IG2161 Homestead Market Co.: 8 plt $10,162
- d2 placed parked Inbound Homestead Market Co. day 2 block 40 door 2
- d2 2 item(s) need a pick face but no free pick slot fits
- d2 PO IG2162 Anchor Point Foods: 8 plt $4,899
- d2 placed parked Inbound Anchor Point Foods day 2 block 41 door 1
- d2 PO IG2163 Golden Grove Gourmet: 6 plt $11,340
- d2 topped Golden Grove Gourmet up to its 240-case minimum (240 cs)
- d2 placed parked Inbound Golden Grove Gourmet day 3 block 0 door 1
- d2 PO IG2164 Fairweather Trading Co.: 11 plt $10,129
- d2 placed parked Inbound Fairweather Trading Co. day 3 block 4 door 1
- d2 PO IG2165 Ambrose Fine Foods: 4 plt $11,640
- d2 topped Ambrose Fine Foods up to its 240-case minimum (288 cs)
- d2 placed parked Inbound Ambrose Fine Foods day 3 block 0 door 2
- d2 released 1 order(s): OG5185 (trailer 4.0 h away; 2.0 h work + 2 h)
- d2 PO IG2166 Bulk Basin Foods: 6 plt $2,992
- d2 placed parked Inbound Bulk Basin Foods day 3 block 11 door 1
- d2 2 item(s) need a pick face but no free pick slot fits
- d2 PO IG2167 Backdoor Bill's Overstock: 4 plt $4,000
- d2 placed parked Inbound Backdoor Bill's Overstock day 3 block 11 door 2
- d3 PO IG3168 Coastal Cargo Exchange: 7 plt $4,284
- d3 topped Coastal Cargo Exchange up to its 240-case minimum (252 cs)
- d3 placed parked Inbound Coastal Cargo Exchange day 3 block 14 door 2
- d3 2 item(s) need a pick face but no free pick slot fits
- d3 2 item(s) need a pick face but no free pick slot fits
- d3 signed bulk BULK_Sprout Scout Foods_D3_0
- d3 released 2 order(s): OG3183 (trailer 6.0 h away; 4.2 h work + 2 h); OG3188 (trailer 5.0 h away; 3.1 h work + 2 h)
- d3 PO IG3169 Bulk Basin Foods: 7 plt $4,256
- d3 placed parked Inbound Bulk Basin Foods day 3 block 24 door 1
- d3 PO IG3170 Fairweather Trading Co.: 4 plt $9,464
- d3 placed parked Inbound Fairweather Trading Co. day 3 block 25 door 2
- d3 booked Sprout Scout Foods day 4 block 0 door 1 (case-pick, 1 picklist(s) / 3 selector(s), 10 pallet pick(s) / 2 reach truck(s): stock ready hour 66 + 5.1h of work)
- d3 2 item(s) need a pick face but no free pick slot fits
- d3 PO IG3171 Fairweather Trading Co.: 9 plt $5,484
- d3 topped Fairweather Trading Co. up to its 240-case minimum (244 cs)
- d3 placed parked Inbound Fairweather Trading Co. day 3 block 39 door 2
- d3 PO IG3172 Bulk Basin Foods: 3 plt $1,155
- d3 placed parked Inbound Bulk Basin Foods day 3 block 42 door 1
- d3 PO IG3173 Homestead Market Co.: 1 plt $920
- d3 placed parked Inbound Homestead Market Co. day 3 block 44 door 1
- d3 PO IG3174 Bulk Basin Foods: 2 plt $920
- d3 placed parked Inbound Bulk Basin Foods day 3 block 45 door 1
- d3 2 item(s) need a pick face but no free pick slot fits
- d3 PO IG3175 Anchor Point Foods: 1 plt $448
- d3 placed parked Inbound Anchor Point Foods day 3 block 45 door 2
- d3 released 1 order(s): OG4190 (trailer 4.0 h away; 2.1 h work + 2 h)
- d3 PO IG3176 Backdoor Bill's Overstock: 2 plt $1,824
- d3 placed parked Inbound Backdoor Bill's Overstock day 3 block 46 door 2
- d3 PO IG3177 Fairweather Trading Co.: 8 plt $4,304
- d3 topped Fairweather Trading Co. up to its 240-case minimum (240 cs)
- d3 placed parked Inbound Fairweather Trading Co. day 4 block 0 door 2
