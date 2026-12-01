# Playtest block 15 — days 1–4

## Score: **87.5 (+24.1)** / 100

| Component | Weight | This block |
|---|---|---|
| On-time (out 100% over 33 plt, 5 shipped, 0 fined | in 100%, 33 of 33 POs at a door on time) | 10% | 100.0 (+26.2) |
| Fill rate | 10% | 100.0 (0.0) |
| Throughput (40 plt vs target 36) | 10% | 100.0 (0.0) |
| Revenue ($99,696) | not scored | 100.0 (0.0) |
| Net Profit (+40,090) | 10% | 100.0 (+7.3) |
| Cash health (floor $15,000) | 0% | 100.0 (0.0) |
| Reliability (bugs) | 50% | 75.0 (+41.6) |
| Reputation (0 to 230) | 10% | 100.0 (0.0) |

Orders shipped **5**, late/fined **0**, pallets shipped **40**. Cash $178,075 → $96,139 (-81,936). Stock at cost $0 → $121,126 (offsets stock bought in Net Profit).
Bot did: 5 contracts signed, 36 dock bookings, 6 orders released, 33 POs, 0 rush POs.

## Where the money went

Income **$99,696**. Expenses **$181,632** (stock bought shows as Inventory). Loan principal repaid **$0** (debt, not an expense).

| Income | $ |
|---|---|
| Case Pick | 97,710 |
| Handling | 1,986 |

| Expense | $ |
|---|---|
| Inventory | 172,404 |
| Wages | 3,304 |
| Maintenance | 2,810 |
| Groundskeeping | 1,094 |
| Lease / Mortgage | 1,026 |
| Vehicles | 900 |
| Pallet Lease and Repair | 63 |
| Loss Prevention | 31 |

## Change since last block
- Fixed / no longer seen: **7**
  - DOOR-DEADLOCK|OG# is Staged but door #'s truck has waited # min with no one loading it. | lane #A: lane #B: 
  - WARN|[OrderSelectionTaskDriver] 'Employee_Kenneth Martinez' made no progress on order OG# for # game minutes - handing the task back to the queue.
  - REPEATING|x# and counting: [MheTravel] 'PltJack_FULL(Clone)' bay ## (aisle circuit #/#): stalled # s, # m short of (#, #, #) - giving the leg up. [vel #, want #, stopped False, prio #, r #] near: agent Employee_Gloria Walker(off) #m r#; agent PltJack_FULL(Clone)(on) #m r#; agent Employee_Kenneth Martinez(off) #m r#;
  - REPEATING|x# and counting: [MheTravel] 'PltJack_FULL(Clone)' bay ## (aisle circuit #/#): did not arrive (status PathPartial) from (#, #, #) to (#, #, #); start on mesh: True, a static query says PathPartial, agent.CalculatePath says True/PathPartial, agent pos (#, #, #), destination (#, #, #), agent on mesh: True enabled: True.
  - REPEATING|x# and counting: [AisleFlow] 'Employee_Gloria Walker': could not finish circuit point #/# for 'bay ##' - carrying on.
  - WARN|[OrderSelectionTaskDriver] 'Employee_Gloria Walker' made no progress on order OG# for # game minutes - handing the task back to the queue.
  - WARN|[AiNavigation] Employee_Justin Jackson: task target (#, #, #) only partially reachable — stopped #m short. Treating as arrived.
- New this block: **1**
  - WARN|[ReceiverReceivingWorkflow] Arrival callback fired for pallet #-d#b##bf##-# but the employee is #m away (max #m) — refusing to start receiving.

## Bugs found (2 distinct, 2 incidents)

| Incidents | Bug |
|---|---|
| 1 | OVERLAP —  Pallet_#_Slot#_Tier# & Pallet_#_Slot#_Tier# @(#, #) |
| 1 | WARN — [ReceiverReceivingWorkflow] Arrival callback fired for pallet #-d#b##bf##-# but the employee is #m away (max #m) — refusing to start receiving. |

## Present when the block started (0, not in the score, but they DO count against the step 1 gate)

_Leftovers from the loaded save, seen in the first 15 game minutes. Real save/load bugs: kept out of the score so blocks stay comparable, but a save that loads with them fails the gate until they are fixed._


## First sightings (with stack traces)

- **OVERLAP** (day 3): OVERLAP Pallet_05_Slot3_Tier1 & Pallet_01_Slot1_Tier0 @(22, 93)  <<HISTORY: d2 23:10 Receive task Assigned->Complete by WorkQueueSystem.CompleteTask | d3 00:08 Putaway task Available->Assigned by WorkQueueSystem.TryClaimSpecificTask | d3 00:38 moved (50, 88)->(-1, -1) by InventoryService.MovePallet | d3 00:46 moved (-1, -1)->(22, 93) by InventoryService.MovePallet | d3 00:46 Putaway task Assigned->Complete by WorkQueueSystem.CompleteTask | d3 00:48 Putaway task Complete->Available by ReachTruckOperator.ReleaseTaskWithBackoff>>  <<HISTORY: d3 17:50 Putaway task created (STG1E-4->) by ReceiverReceivingWorkflow.CreatePutawayTask | d3 17:50 Receive task Assigned->Complete by WorkQueueSystem.CompleteTask | d3 18:06 Putaway task Available->Assigned by WorkQueueSystem.TryClaimSpecificTask | d3 18:10 moved (50, 89)->(-1, -1) by InventoryService.MovePallet | d3 18:15 moved (-1, -1)->(22, 93) by InventoryService.MovePallet | d3 18:15 Putaway task Assigned->Complete by WorkQueueSystem.CompleteTask>>
- **WARN** (day 3): [ReceiverReceivingWorkflow] Arrival callback fired for pallet 16613565-d8b4-4bf6-9995-dc3ca99c8608 but the employee is 12.7m away (max 4.5m) — refusing to start receiving.

## Bot actions (first 400)
- d1 signed recurring Contract_Starter
- d1 gave 30 item(s) a pick face
- d1 PO IG1215 Golden Grove Gourmet: 6 plt $11,820
- d1 topped Golden Grove Gourmet up to its 240-case minimum (270 cs)
- d1 placed parked Inbound Golden Grove Gourmet day 1 block 18 door 1
- d1 PO IG1216 Fairweather Trading Co.: 8 plt $6,521
- d1 topped Fairweather Trading Co. up to its 240-case minimum (249 cs)
- d1 placed parked Inbound Fairweather Trading Co. day 1 block 19 door 2
- d1 PO IG1217 Bulk Basin Foods: 4 plt $1,680
- d1 placed parked Inbound Bulk Basin Foods day 1 block 22 door 1
- d1 PO IG1218 Homestead Market Co.: 4 plt $4,888
- d1 signed bulk BULK_Salty Sailor Pretzel Co._D1_0
- d1 placed parked Inbound Homestead Market Co. day 1 block 25 door 1
- d1 gave 1 item(s) a pick face
- d1 PO IG1219 Bulk Basin Foods: 13 plt $6,680
- d1 placed parked Inbound Bulk Basin Foods day 1 block 25 door 2
- d1 PO IG1220 Ambrose Fine Foods: 9 plt $13,776
- d1 placed parked Inbound Ambrose Fine Foods day 1 block 28 door 1
- d1 PO IG1221 Fairweather Trading Co.: 4 plt $7,222
- d1 topped Fairweather Trading Co. up to its 240-case minimum (246 cs)
- d1 placed parked Inbound Fairweather Trading Co. day 1 block 34 door 1
- d1 PO IG1222 Anchor Point Foods: 3 plt $1,936
- d1 placed parked Inbound Anchor Point Foods day 1 block 34 door 2
- d1 PO IG1223 Coastal Cargo Exchange: 6 plt $4,704
- d1 topped Coastal Cargo Exchange up to its 240-case minimum (264 cs)
- d1 placed parked Inbound Coastal Cargo Exchange day 1 block 36 door 2
- d1 PO IG1224 Backdoor Bill's Overstock: 2 plt $1,532
- d1 placed parked Inbound Backdoor Bill's Overstock day 1 block 37 door 1
- d1 PO IG1225 Coastal Cargo Exchange: 3 plt $5,760
- d1 topped Coastal Cargo Exchange up to its 240-case minimum (240 cs)
- d1 placed parked Inbound Coastal Cargo Exchange day 1 block 39 door 1
- d1 PO IG1226 Blue Ridge Provisions: 3 plt $3,915
- d1 topped Blue Ridge Provisions up to its 120-case minimum (135 cs)
- d1 placed parked Inbound Blue Ridge Provisions day 1 block 40 door 2
- d1 PO IG1227 Bulk Basin Foods: 1 plt $400
- d1 placed parked Inbound Bulk Basin Foods day 1 block 41 door 1
- d1 booked Salty Sailor Pretzel Co. day 2 block 8 door 2 (case-pick, 1 picklist(s) / 3 selector(s), 16 pallet pick(s) / 2 reach truck(s): stock ready hour 24 + 3.2h of work)
- d1 released 1 order(s): OG3206 (trailer 5.0 h away; 3.2 h work + 2 h)
- d2 released 1 order(s): OG2204 (trailer 6.0 h away; 4.3 h work + 2 h)
- d2 signed bulk BULK_Rooted Robotics_D2_0
- d2 PO IG2228 Fairweather Trading Co.: 7 plt $7,056
- d2 topped Fairweather Trading Co. up to its 240-case minimum (252 cs)
- d2 placed parked Inbound Fairweather Trading Co. day 2 block 34 door 2
- d2 PO IG2229 Coastal Cargo Exchange: 4 plt $4,800
- d2 topped Coastal Cargo Exchange up to its 240-case minimum (240 cs)
- d2 signed recurring Contract_HighVolume
- d2 placed parked Inbound Coastal Cargo Exchange day 2 block 39 door 2
- d2 booked Rooted Robotics day 3 block 8 door 1 (case-pick, 1 picklist(s) / 4 selector(s), 6 pallet pick(s) / 2 reach truck(s): stock ready hour 48 + 3.5h of work)
- d2 gave 17 item(s) a pick face (2 more have no free pick slot)
- d2 PO IG2230 Golden Grove Gourmet: 8 plt $12,960
- d2 topped Golden Grove Gourmet up to its 240-case minimum (240 cs)
- d2 placed parked Inbound Golden Grove Gourmet day 2 block 42 door 1
- d2 2 item(s) need a pick face but no free pick slot fits
- d2 PO IG2231 Ambrose Fine Foods: 5 plt $10,704
- d2 topped Ambrose Fine Foods up to its 240-case minimum (288 cs)
- d2 placed parked Inbound Ambrose Fine Foods day 2 block 42 door 2
- d2 PO IG2232 Fairweather Trading Co.: 10 plt $9,605
- d2 placed parked Inbound Fairweather Trading Co. day 3 block 0 door 1
- d2 PO IG2233 Bulk Basin Foods: 11 plt $5,198
- d2 placed parked Inbound Bulk Basin Foods day 3 block 0 door 2
- d2 PO IG2234 Homestead Market Co.: 2 plt $1,233
- d2 placed parked Inbound Homestead Market Co. day 2 block 46 door 2
- d2 PO IG2235 Blue Ridge Provisions: 2 plt $2,400
- d2 topped Blue Ridge Provisions up to its 120-case minimum (120 cs)
- d2 placed parked Inbound Blue Ridge Provisions day 3 block 7 door 2
- d2 released 1 order(s): OG4207 (trailer 5.5 h away; 3.5 h work + 2 h)
- d2 2 item(s) need a pick face but no free pick slot fits
- d2 PO IG2236 Backdoor Bill's Overstock: 1 plt $1,600
- d2 placed parked Inbound Backdoor Bill's Overstock day 3 block 7 door 1
- d2 PO IG2237 Anchor Point Foods: 1 plt $720
- d2 placed parked Inbound Anchor Point Foods day 3 block 9 door 2
- d3 2 item(s) need a pick face but no free pick slot fits
- d3 2 item(s) need a pick face but no free pick slot fits
- d3 released 1 order(s): OG3210 (trailer 5.5 h away; 3.6 h work + 2 h)
- d3 signed bulk BULK_Blocky Bakeshop_D3_0
- d3 released 1 order(s): OG3205 (trailer 6.0 h away; 8.1 h work + 2 h)
- d3 PO IG3238 Fairweather Trading Co.: 10 plt $4,720
- d3 topped Fairweather Trading Co. up to its 240-case minimum (240 cs)
- d3 placed parked Inbound Fairweather Trading Co. day 3 block 24 door 1
- d3 PO IG3239 Golden Grove Gourmet: 6 plt $12,000
- d3 topped Golden Grove Gourmet up to its 240-case minimum (240 cs)
- d3 placed parked Inbound Golden Grove Gourmet day 3 block 25 door 2
- d3 booked Blocky Bakeshop day 4 block 2 door 1 (pallet-only, 12 pallet pick(s) / 2 reach truck(s): stock ready hour 67 + 5.6h of work)
- d3 2 item(s) need a pick face but no free pick slot fits
- d3 PO IG3240 Bulk Basin Foods: 3 plt $1,456
- d3 placed parked Inbound Bulk Basin Foods day 3 block 34 door 2
- d3 PO IG3241 Homestead Market Co.: 1 plt $1,976
- d3 placed parked Inbound Homestead Market Co. day 3 block 35 door 1
- d3 PO IG3242 Fairweather Trading Co.: 10 plt $4,738
- d3 topped Fairweather Trading Co. up to its 240-case minimum (266 cs)
- d3 placed parked Inbound Fairweather Trading Co. day 3 block 36 door 1
- d3 PO IG3243 Ambrose Fine Foods: 4 plt $11,760
- d3 topped Ambrose Fine Foods up to its 240-case minimum (240 cs)
- d3 placed parked Inbound Ambrose Fine Foods day 3 block 37 door 2
- d3 PO IG3244 Homestead Market Co.: 3 plt $3,600
- d3 placed parked Inbound Homestead Market Co. day 3 block 40 door 2
- d3 PO IG3245 Blue Ridge Provisions: 2 plt $2,400
- d3 topped Blue Ridge Provisions up to its 120-case minimum (120 cs)
- d3 placed parked Inbound Blue Ridge Provisions day 3 block 42 door 2
- d3 2 item(s) need a pick face but no free pick slot fits
- d3 PO IG3246 Anchor Point Foods: 1 plt $672
- d3 placed parked Inbound Anchor Point Foods day 3 block 43 door 1
- d3 PO IG3247 Bulk Basin Foods: 4 plt $1,972
- d3 placed parked Inbound Bulk Basin Foods day 3 block 44 door 1
- d3 released 1 order(s): OG6212 (trailer 4.0 h away; 2.2 h work + 2 h)
