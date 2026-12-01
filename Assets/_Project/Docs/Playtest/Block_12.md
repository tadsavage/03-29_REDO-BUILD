# Playtest block 12 — days 1–4

## Score: **86.7 (+37.9)** / 100

| Component | Weight | This block |
|---|---|---|
| On-time (out 100% over 24 plt, 4 shipped, 1 fined | in 100%, 31 of 31 POs at a door on time) | 10% | 100.0 (+25.5) |
| Fill rate | 10% | 100.0 (+3.5) |
| Throughput (24 plt vs target 36) | 10% | 66.7 (-33.3) |
| Revenue ($65,194) | not scored | 100.0 (0.0) |
| Net Profit (+30,546) | 10% | 100.0 (+12.7) |
| Cash health (floor $15,000) | 0% | 100.0 (0.0) |
| Reliability (bugs) | 50% | 80.0 (+54.1) |
| Reputation (0 to 205) | 10% | 100.0 (+100.0) |

Orders shipped **4**, late/fined **1**, pallets shipped **24**. Cash $178,075 → $77,400 (-100,675). Stock at cost $0 → $131,221 (offsets stock bought in Net Profit).
Bot did: 4 contracts signed, 33 dock bookings, 4 orders released, 31 POs, 0 rush POs.

## Where the money went

Income **$65,194**. Expenses **$165,869** (stock bought shows as Inventory). Loan principal repaid **$0** (debt, not an expense).

| Income | $ |
|---|---|
| Case Pick | 63,560 |
| Handling | 1,634 |

| Expense | $ |
|---|---|
| Inventory | 154,777 |
| Wages | 3,128 |
| Fines | 2,968 |
| Maintenance | 2,782 |
| Groundskeeping | 1,094 |
| Lease / Mortgage | 1,026 |
| Pallet Lease and Repair | 63 |
| Loss Prevention | 31 |

## Late orders - state when it came due
- 1 x never released

- day 4: OG3176 (Bramble & Bite Berry Co.) was never released to the floor. Fined $2,968. Lines 2, 637 cs, released=False.

## Change since last block
- Fixed / no longer seen: **15**
  - WARN|[OrderSelectionTaskDriver] 'Employee_Jonathan King' made no progress on order OG# for # game minutes - handing the task back to the queue.
  - WARN|[OrderSelectionTaskDriver] 'Employee_Jonathan King' made no progress on order OG# for # game minutes - staging the # case(s) picked and freeing the rest.
  - WARN|[OrderSelectionTaskDriver] 'Employee_Evelyn Garcia' made no progress on order OG# for # game minutes - handing the task back to the queue.
  - WARN|[OrderSelectionTaskDriver] 'Employee_Alice Beard' made no progress on order OG# for # game minutes - staging the # case(s) picked and freeing the rest.
  - WARN|[OrderSelectionTaskDriver] 'Employee_Evelyn Garcia' made no progress on order OG# for # game minutes - staging the # case(s) picked and freeing the rest.
  - WARN|[OrderSelectionTaskDriver] 'Employee_Alice Beard' made no progress on order OG# for # game minutes - handing the task back to the queue.
  - REPEATING|x# and counting: [MheTravel] 'PltJack_FULL(Clone)' bay ##: stalled # s, # m short of (#, #, #) - giving the leg up. [vel #, want #, stopped False, prio #, r #] near: agent PltJack_FULL(Clone)(off) #m r#; agent Employee_Jonathan King(off) #m r#; agent Employee_Alice Beard(off) #m r#; obstacle PltJack_FULL(Clone) #m #x#;
  - REPEATING|x# and counting: [MheTravel] 'PltJack_FULL(Clone)' bay ##: did not arrive (status PathComplete) from (#, #, #) to (#, #, #); start on mesh: True, a static query says PathComplete, agent.CalculatePath says True/PathComplete, agent pos (#, #, #), destination (#, #, #), agent on mesh: True enabled: True.
  - REPEATING|x# and counting: [OrderSelectionTaskDriver] 'Employee_Jonathan King' made no progress on order OG# for # game minutes - staging the # case(s) picked and freeing the rest.
  - REPEATING|x# and counting: [OrderSelectionTaskDriver] 'Employee_Jonathan King' leaving the pallet jack (no progress) - its # case(s) stay on the jack for the next free selector to take over (order OG#).
  - REPEATING|x# and counting: [OrderSelectionTaskDriver] 'Employee_Alice Beard' made no progress on order OG# for # game minutes - staging the # case(s) picked and freeing the rest.
  - REPEATING|x# and counting: [OrderSelectionTaskDriver] 'Employee_Alice Beard' leaving the pallet jack (no progress) - its # case(s) stay on the jack for the next free selector to take over (order OG#).
  - WARN|[OrderSelectionTaskDriver] 'Employee_Jonathan King': could not reach the mouth of lane #A (try #/#) - waiting, then trying again.
  - WARN|[OrderSelectionTaskDriver] 'Employee_Evelyn Garcia': could not reach bay ## after # tries with nothing picked - leaving the jack and handing the task back.
  - WARN|[OrderService] Order OG# closed with a IN TRANSIT pallet (# cs) that never made the trailer - not billed, returning it to stock.
- New this block: **2**
  - WARN|[OrderSelectionTaskDriver] 'Employee_Gloria Walker' made no progress on order OG# for # game minutes - handing the task back to the queue.
  - WARN|[OrderSelectionTaskDriver] 'Employee_Kenneth Martinez' made no progress on order OG# for # game minutes - handing the task back to the queue.

## Bugs found (2 distinct, 3 incidents)

| Incidents | Bug |
|---|---|
| 2 | WARN — [OrderSelectionTaskDriver] 'Employee_Gloria Walker' made no progress on order OG# for # game minutes - handing the task back to the queue. |
| 1 | WARN — [OrderSelectionTaskDriver] 'Employee_Kenneth Martinez' made no progress on order OG# for # game minutes - handing the task back to the queue. |

## Present when the block started (0, not in the score, but they DO count against the step 1 gate)

_Leftovers from the loaded save, seen in the first 15 game minutes. Real save/load bugs: kept out of the score so blocks stay comparable, but a save that loads with them fails the gate until they are fixed._


## First sightings (with stack traces)

- **WARN** (day 2): [OrderSelectionTaskDriver] 'Employee_Gloria Walker' made no progress on order OG2169 for 10 game minutes - handing the task back to the queue.
- **WARN** (day 3): [OrderSelectionTaskDriver] 'Employee_Kenneth Martinez' made no progress on order OG3173 for 10 game minutes - handing the task back to the queue.

## Bot actions (first 400)
- d1 signed recurring Contract_Starter
- d1 gave 28 item(s) a pick face
- d1 PO IG1107 Golden Grove Gourmet: 7 plt $12,990
- d1 topped Golden Grove Gourmet up to its 240-case minimum (270 cs)
- d1 placed parked Inbound Golden Grove Gourmet day 1 block 18 door 1
- d1 PO IG1108 Fairweather Trading Co.: 10 plt $6,244
- d1 placed parked Inbound Fairweather Trading Co. day 1 block 19 door 2
- d1 PO IG1109 Anchor Point Foods: 4 plt $2,258
- d1 placed parked Inbound Anchor Point Foods day 1 block 23 door 1
- d1 PO IG1110 Bulk Basin Foods: 6 plt $2,576
- d1 placed parked Inbound Bulk Basin Foods day 1 block 26 door 1
- d1 PO IG1111 Fairweather Trading Co.: 5 plt $7,387
- d1 topped Fairweather Trading Co. up to its 240-case minimum (271 cs)
- d1 placed parked Inbound Fairweather Trading Co. day 1 block 26 door 2
- d1 PO IG1112 Coastal Cargo Exchange: 4 plt $6,240
- d1 topped Coastal Cargo Exchange up to its 240-case minimum (280 cs)
- d1 placed parked Inbound Coastal Cargo Exchange day 1 block 30 door 1
- d1 PO IG1113 Backdoor Bill's Overstock: 1 plt $272
- d1 placed parked Inbound Backdoor Bill's Overstock day 1 block 30 door 2
- d1 PO IG1114 Blue Ridge Provisions: 2 plt $2,400
- d1 topped Blue Ridge Provisions up to its 120-case minimum (120 cs)
- d1 placed parked Inbound Blue Ridge Provisions day 1 block 31 door 2
- d1 PO IG1115 Homestead Market Co.: 1 plt $1,120
- d1 placed parked Inbound Homestead Market Co. day 1 block 33 door 1
- d2 released 1 order(s): OG2169 (trailer 6.0 h away; 4.2 h work + 2 h)
- d2 gave 9 item(s) a pick face
- d2 PO IG2116 Fairweather Trading Co.: 5 plt $6,849
- d2 placed parked Inbound Fairweather Trading Co. day 2 block 36 door 2
- d2 PO IG2117 Bulk Basin Foods: 6 plt $2,800
- d2 placed parked Inbound Bulk Basin Foods day 2 block 40 door 2
- d2 PO IG2118 Homestead Market Co.: 3 plt $3,377
- d2 placed parked Inbound Homestead Market Co. day 2 block 41 door 1
- d2 PO IG2119 Golden Grove Gourmet: 6 plt $11,775
- d2 topped Golden Grove Gourmet up to its 240-case minimum (255 cs)
- d2 placed parked Inbound Golden Grove Gourmet day 2 block 43 door 1
- d2 PO IG2120 Coastal Cargo Exchange: 7 plt $4,032
- d2 topped Coastal Cargo Exchange up to its 240-case minimum (252 cs)
- d2 signed bulk BULK_Bramble & Bite Berry Co._D2_0
- d2 placed parked Inbound Coastal Cargo Exchange day 3 block 0 door 1
- d2 gave 1 item(s) a pick face
- d2 PO IG2121 Ambrose Fine Foods: 10 plt $12,600
- d2 placed parked Inbound Ambrose Fine Foods day 3 block 0 door 2
- d2 PO IG2122 Fairweather Trading Co.: 10 plt $6,000
- d2 topped Fairweather Trading Co. up to its 240-case minimum (240 cs)
- d2 placed parked Inbound Fairweather Trading Co. day 3 block 5 door 1
- d2 booked Bramble & Bite Berry Co. day 3 block 24 door 2 (case-pick, 1 picklist(s) / 3 selector(s), 9 pallet pick(s) / 2 reach truck(s): stock ready hour 57 + 2.1h of work)
- d2 signed recurring Contract_HighVolume
- d2 gave 10 item(s) a pick face (2 more have no free pick slot)
- d2 2 item(s) need a pick face but no free pick slot fits
- d2 PO IG2123 Homestead Market Co.: 3 plt $3,412
- d2 placed parked Inbound Homestead Market Co. day 3 block 7 door 2
- d2 PO IG2124 Backdoor Bill's Overstock: 2 plt $3,020
- d2 placed parked Inbound Backdoor Bill's Overstock day 3 block 9 door 2
- d3 PO IG3125 Anchor Point Foods: 3 plt $2,208
- d3 placed parked Inbound Anchor Point Foods day 3 block 11 door 2
- d3 PO IG3126 Bulk Basin Foods: 8 plt $4,472
- d3 placed parked Inbound Bulk Basin Foods day 3 block 12 door 1
- d3 PO IG3127 Golden Grove Gourmet: 5 plt $10,560
- d3 topped Golden Grove Gourmet up to its 240-case minimum (240 cs)
- d3 placed parked Inbound Golden Grove Gourmet day 3 block 13 door 2
- d3 2 item(s) need a pick face but no free pick slot fits
- d3 PO IG3128 Blue Ridge Provisions: 3 plt $3,780
- d3 topped Blue Ridge Provisions up to its 120-case minimum (135 cs)
- d3 placed parked Inbound Blue Ridge Provisions day 3 block 17 door 2
- d3 PO IG3129 Ambrose Fine Foods: 3 plt $8,568
- d3 topped Ambrose Fine Foods up to its 240-case minimum (252 cs)
- d3 placed parked Inbound Ambrose Fine Foods day 3 block 18 door 1
- d3 released 1 order(s): OG3173 (trailer 4.0 h away; 2.1 h work + 2 h)
- d3 2 item(s) need a pick face but no free pick slot fits
- d3 released 1 order(s): OG3174 (trailer 5.0 h away; 3.4 h work + 2 h)
- d3 released 1 order(s): OG3170 (trailer 5.5 h away; 6.9 h work + 2 h)
- d3 signed bulk BULK_Bramble & Bite Berry Co._D3_0
- d3 PO IG3130 Anchor Point Foods: 7 plt $4,368
- d3 placed parked Inbound Anchor Point Foods day 3 block 26 door 1
- d3 PO IG3131 Bulk Basin Foods: 8 plt $5,320
- d3 placed parked Inbound Bulk Basin Foods day 3 block 34 door 2
- d3 booked Bramble & Bite Berry Co. day 4 block 10 door 2 (case-pick, 1 picklist(s) / 3 selector(s), 15 pallet pick(s) / 2 reach truck(s): stock ready hour 71 + 5.1h of work)
- d3 2 item(s) need a pick face but no free pick slot fits
- d3 PO IG3132 Ambrose Fine Foods: 10 plt $10,560
- d3 topped Ambrose Fine Foods up to its 240-case minimum (240 cs)
- d3 placed parked Inbound Ambrose Fine Foods day 3 block 35 door 1
- d3 PO IG3133 Backdoor Bill's Overstock: 1 plt $288
- d3 placed parked Inbound Backdoor Bill's Overstock day 3 block 40 door 2
- d3 PO IG3134 Bulk Basin Foods: 5 plt $1,916
- d3 placed parked Inbound Bulk Basin Foods day 3 block 41 door 2
- d3 PO IG3135 Fairweather Trading Co.: 9 plt $5,321
- d3 topped Fairweather Trading Co. up to its 240-case minimum (269 cs)
- d3 placed parked Inbound Fairweather Trading Co. day 3 block 42 door 1
- d3 PO IG3136 Anchor Point Foods: 1 plt $392
- d3 placed parked Inbound Anchor Point Foods day 3 block 45 door 2
- d3 PO IG3137 Homestead Market Co.: 1 plt $1,672
- d3 placed parked Inbound Homestead Market Co. day 3 block 46 door 2
- d3 2 item(s) need a pick face but no free pick slot fits
