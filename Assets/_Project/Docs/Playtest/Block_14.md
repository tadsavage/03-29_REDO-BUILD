# Playtest block 14 — days 1–4

## Score: **63.4 (-32.8)** / 100

| Component | Weight | This block |
|---|---|---|
| On-time (out 54% over 60 plt, 3 shipped, 3 fined | in 93%, 28 of 30 POs at a door on time) | 10% | 73.8 (-26.2) |
| Fill rate | 10% | 100.0 (0.0) |
| Throughput (44 plt vs target 36) | 10% | 100.0 (0.0) |
| Revenue ($88,157) | not scored | 100.0 (0.0) |
| Net Profit (+3,842) | 10% | 92.7 (-7.3) |
| Cash health (floor $15,000) | 0% | 100.0 (0.0) |
| Reliability (bugs) | 50% | 33.4 (-58.9) |
| Reputation (0 to 176) | 10% | 100.0 (0.0) |

Orders shipped **3**, late/fined **3**, pallets shipped **44**. Cash $178,075 → $43,506 (-134,569). Stock at cost $0 → $134,161 (offsets stock bought in Net Profit).
Bot did: 5 contracts signed, 40 dock bookings, 6 orders released, 36 POs, 0 rush POs.

## Where the money went

Income **$88,157**. Expenses **$222,726** (stock bought shows as Inventory). Loan principal repaid **$0** (debt, not an expense).

| Income | $ |
|---|---|
| Case Pick | 86,528 |
| Handling | 1,629 |

| Expense | $ |
|---|---|
| Inventory | 203,277 |
| Fines | 7,044 |
| Racking | 4,250 |
| Wages | 3,128 |
| Maintenance | 2,813 |
| Groundskeeping | 1,094 |
| Lease / Mortgage | 1,026 |
| Pallet Lease and Repair | 63 |
| Loss Prevention | 31 |

## Late orders - state when it came due
- 2 x loaded but the truck had not left
- 1 x staged but no trailer loaded it

- day 2: OG2193 (Sneaky Pete's Seafood) was staged but no trailer loaded it (door 1). Fined $2,916. Lines 29, 566 cs, released=True.
- day 3: OG3199 (Barnacle Bill's Bait & Bite) was loaded but the truck had not left. Fined $2,025. Lines 50, 470 cs, released=True.
- day 3: OG3194 (Sneaky Pete's Seafood) was loaded but the truck had not left. Fined $2,103. Lines 50, 471 cs, released=True.

## Change since last block
- Fixed / no longer seen: **0**
- New this block: **7**
  - DOOR-DEADLOCK|OG# is Staged but door #'s truck has waited # min with no one loading it. | lane #A: lane #B: 
  - WARN|[OrderSelectionTaskDriver] 'Employee_Kenneth Martinez' made no progress on order OG# for # game minutes - handing the task back to the queue.
  - OVERLAP| Pallet_#_Slot#_Tier# & Pallet_#_Slot#_Tier# @(#, #)
  - REPEATING|x# and counting: [MheTravel] 'PltJack_FULL(Clone)' bay ## (aisle circuit #/#): stalled # s, # m short of (#, #, #) - giving the leg up. [vel #, want #, stopped False, prio #, r #] near: agent Employee_Gloria Walker(off) #m r#; agent PltJack_FULL(Clone)(on) #m r#; agent Employee_Kenneth Martinez(off) #m r#;
  - REPEATING|x# and counting: [MheTravel] 'PltJack_FULL(Clone)' bay ## (aisle circuit #/#): did not arrive (status PathPartial) from (#, #, #) to (#, #, #); start on mesh: True, a static query says PathPartial, agent.CalculatePath says True/PathPartial, agent pos (#, #, #), destination (#, #, #), agent on mesh: True enabled: True.
  - REPEATING|x# and counting: [AisleFlow] 'Employee_Gloria Walker': could not finish circuit point #/# for 'bay ##' - carrying on.
  - WARN|[AiNavigation] Employee_Justin Jackson: task target (#, #, #) only partially reachable — stopped #m short. Treating as arrived.

## Bugs found (8 distinct, 12 incidents)

| Incidents | Bug |
|---|---|
| 3 | DOOR-DEADLOCK — OG# is Staged but door #'s truck has waited # min with no one loading it.  —  lane #A: lane #B:  |
| 3 | WARN — [OrderSelectionTaskDriver] 'Employee_Kenneth Martinez' made no progress on order OG# for # game minutes - handing the task back to the queue. |
| 1 | OVERLAP —  Pallet_#_Slot#_Tier# & Pallet_#_Slot#_Tier# @(#, #) |
| 1 | REPEATING — x# and counting: [MheTravel] 'PltJack_FULL(Clone)' bay ## (aisle circuit #/#): stalled # s, # m short of (#, #, #) - giving the leg up. [vel #, want #, stopped False, prio #, r #] near: agent Employee_Gloria Walker(off) #m r#; agent PltJack_FULL(Clone)(on) #m r#; agent Employee_Kenneth Martinez(off) #m r#; |
| 1 | REPEATING — x# and counting: [MheTravel] 'PltJack_FULL(Clone)' bay ## (aisle circuit #/#): did not arrive (status PathPartial) from (#, #, #) to (#, #, #); start on mesh: True, a static query says PathPartial, agent.CalculatePath says True/PathPartial, agent pos (#, #, #), destination (#, #, #), agent on mesh: True enabled: True. |
| 1 | REPEATING — x# and counting: [AisleFlow] 'Employee_Gloria Walker': could not finish circuit point #/# for 'bay ##' - carrying on. |
| 1 | WARN — [OrderSelectionTaskDriver] 'Employee_Gloria Walker' made no progress on order OG# for # game minutes - handing the task back to the queue. |
| 1 | WARN — [AiNavigation] Employee_Justin Jackson: task target (#, #, #) only partially reachable — stopped #m short. Treating as arrived. |

## Present when the block started (0, not in the score, but they DO count against the step 1 gate)

_Leftovers from the loaded save, seen in the first 15 game minutes. Real save/load bugs: kept out of the score so blocks stay comparable, but a save that loads with them fails the gate until they are fixed._


## First sightings (with stack traces)

- **WARN** (day 2): [OrderSelectionTaskDriver] 'Employee_Gloria Walker' made no progress on order OG2193 for 10 game minutes - handing the task back to the queue.
- **WARN** (day 2): [OrderSelectionTaskDriver] 'Employee_Kenneth Martinez' made no progress on order OG2193 for 10 game minutes - handing the task back to the queue.
- **OVERLAP** (day 2): OVERLAP Pallet_07_Slot5_Tier1 & Pallet_01_Slot0_Tier1 @(31, 87)  <<HISTORY: d1 11:07 Putaway task created (STG1E-2->) by ReceiverReceivingWorkflow.CreatePutawayTask | d1 11:07 Receive task Assigned->Complete by WorkQueueSystem.CompleteTask | d1 11:53 Putaway task Available->Assigned by WorkQueueSystem.TryClaimSpecificTask | d1 11:56 moved (50, 87)->(-1, -1) by InventoryService.MovePallet | d1 12:01 moved (-1, -1)->(32, 87) by InventoryService.MovePallet | d1 12:01 Putaway task Assigned->Complete by WorkQueueSystem.CompleteTask>>  <<HISTORY: d2 19:48 Putaway task created (STG2E-6->) by ReceiverReceivingWorkflow.CreatePutawayTask | d2 19:48 Receive task Assigned->Complete by WorkQueueSystem.CompleteTask | d2 19:54 Putaway task Available->Assigned by WorkQueueSystem.TryClaimSpecificTask | d2 19:57 moved (42, 90)->(-1, -1) by InventoryService.MovePallet | d2 20:01 moved (-1, -1)->(32, 87) by InventoryService.MovePallet | d2 20:01 Putaway task Assigned->Complete by WorkQueueSystem.CompleteTask>>
- **DOOR-DEADLOCK** (day 3): OG2193 is Staged but door 1's truck has waited 90 min with no one loading it. | lane 1A: lane 1B: 
- **WARN** (day 3): [AiNavigation] Employee_Justin Jackson: task target (1.04, 2.30, 50.96) only partially reachable — stopped 1.13m short. Treating as arrived.
- **REPEATING** (day 3): x25 and counting: [MheTravel] 'PltJack_FULL(Clone)' bay 02-03 (aisle circuit 7/7): stalled 15 s, 5.1 m short of (-43.52, 1.11, 54.94) - giving the leg up. [vel 1.29, want 0.63, stopped False, prio 50, r 0.90] near: agent Employee_Gloria Walker(off) 0.0m r0.25; agent PltJack_FULL(Clone)(on) 1.7m r0.90; agent Employee_Kenneth Martinez(off) 1.7m r0.25;
- **REPEATING** (day 3): x25 and counting: [MheTravel] 'PltJack_FULL(Clone)' bay 02-01 (aisle circuit 4/4): did not arrive (status PathPartial) from (-40.01, 1.11, 54.94) to (-43.52, 1.11, 54.94); start on mesh: True, a static query says PathPartial, agent.CalculatePath says True/PathPartial, agent pos (-40.01, 1.16, 54.94), destination (-40.61, 1.16, 54.94), agent on mesh: True enabled: True.
- **REPEATING** (day 3): x25 and counting: [AisleFlow] 'Employee_Gloria Walker': could not finish circuit point 4/4 for 'bay 02-01' - carrying on.

## Bot actions (first 400)
- d1 signed recurring Contract_Starter
- d1 gave 48 item(s) a pick face (2 more have no free pick slot)
- d1 PO IG1178 Golden Grove Gourmet: 6 plt $10,560
- d1 placed parked Inbound Golden Grove Gourmet day 1 block 18 door 1
- d1 2 item(s) need a pick face but no free pick slot fits
- d1 PO IG1179 Blue Ridge Provisions: 7 plt $8,703
- d1 placed parked Inbound Blue Ridge Provisions day 1 block 19 door 2
- d1 PO IG1180 Bulk Basin Foods: 8 plt $3,924
- d1 placed parked Inbound Bulk Basin Foods day 1 block 22 door 1
- d1 PO IG1181 Ambrose Fine Foods: 6 plt $13,236
- d1 signed bulk BULK_Honest Harvest Rice_D1_0
- d1 placed parked Inbound Ambrose Fine Foods day 1 block 24 door 2
- d1 PO IG1182 Coastal Cargo Exchange: 6 plt $6,696
- d1 placed parked Inbound Coastal Cargo Exchange day 1 block 28 door 1
- d1 PO IG1183 Fairweather Trading Co.: 10 plt $7,889
- d1 placed parked Inbound Fairweather Trading Co. day 1 block 28 door 2
- d1 PO IG1184 Anchor Point Foods: 4 plt $2,704
- d1 placed parked Inbound Anchor Point Foods day 1 block 32 door 1
- d1 PO IG1185 Homestead Market Co.: 14 plt $9,411
- d1 placed parked Inbound Homestead Market Co. day 1 block 35 door 1
- d1 PO IG1186 Anchor Point Foods: 17 plt $12,186
- d1 placed parked Inbound Anchor Point Foods day 1 block 35 door 2
- d1 booked Honest Harvest Rice day 2 block 12 door 2 (case-pick, 1 picklist(s) / 3 selector(s), 21 pallet pick(s) / 2 reach truck(s): stock ready hour 26 + 3.8h of work)
- d1 2 item(s) need a pick face but no free pick slot fits
- d1 PO IG1187 Blue Ridge Provisions: 2 plt $2,960
- d1 placed parked Inbound Blue Ridge Provisions day 1 block 44 door 1
- d1 PO IG1188 Backdoor Bill's Overstock: 1 plt $272
- d1 placed parked Inbound Backdoor Bill's Overstock day 1 block 46 door 1
- d1 2 item(s) need a pick face but no free pick slot fits
- d2 released 1 order(s): OG3195 (trailer 5.5 h away; 3.8 h work + 2 h)
- d2 2 item(s) need a pick face but no free pick slot fits
- d2 2 item(s) need a pick face but no free pick slot fits
- d2 released 1 order(s): OG2193 (trailer 6.0 h away; 4.1 h work + 2 h)
- d2 2 item(s) need a pick face but no free pick slot fits
- d2 signed bulk BULK_The Big Cheese Inc._D2_0
- d2 2 item(s) need a pick face but no free pick slot fits
- d2 PO IG2189 Bulk Basin Foods: 2 plt $1,536
- d2 placed parked Inbound Bulk Basin Foods day 2 block 34 door 2
- d2 PO IG2190 Fairweather Trading Co.: 8 plt $4,864
- d2 topped Fairweather Trading Co. up to its 240-case minimum (256 cs)
- d2 placed parked Inbound Fairweather Trading Co. day 2 block 36 door 2
- d2 PO IG2191 Golden Grove Gourmet: 6 plt $11,610
- d2 topped Golden Grove Gourmet up to its 240-case minimum (270 cs)
- d2 placed parked Inbound Golden Grove Gourmet day 2 block 42 door 1
- d2 PO IG2192 Fairweather Trading Co.: 8 plt $6,504
- d2 topped Fairweather Trading Co. up to its 240-case minimum (284 cs)
- d2 signed recurring Contract_HighVolume
- d2 placed parked Inbound Fairweather Trading Co. day 2 block 42 door 2
- d2 PO IG2193 Anchor Point Foods: 5 plt $3,448
- d2 placed parked Inbound Anchor Point Foods day 3 block 0 door 1
- d2 PO IG2194 Bulk Basin Foods: 3 plt $2,112
- d2 placed parked Inbound Bulk Basin Foods day 2 block 46 door 1
- d2 booked The Big Cheese Inc. day 3 block 12 door 1 (case-pick, 1 picklist(s) / 3 selector(s), 8 pallet pick(s) / 2 reach truck(s): stock ready hour 51 + 2.7h of work)
- d2 PO IG2195 Coastal Cargo Exchange: 3 plt $5,760
- d2 topped Coastal Cargo Exchange up to its 240-case minimum (240 cs)
- d2 placed parked Inbound Coastal Cargo Exchange day 3 block 0 door 2
- d2 PO IG2196 Homestead Market Co.: 2 plt $2,000
- d2 placed parked Inbound Homestead Market Co. day 3 block 2 door 2
- d2 PO IG2197 Blue Ridge Provisions: 4 plt $5,220
- d2 placed parked Inbound Blue Ridge Provisions day 3 block 4 door 1
- d2 PO IG2198 Fairweather Trading Co.: 10 plt $5,760
- d2 topped Fairweather Trading Co. up to its 240-case minimum (240 cs)
- d2 placed parked Inbound Fairweather Trading Co. day 3 block 4 door 2
- d2 PO IG2199 Golden Grove Gourmet: 5 plt $6,050
- d2 topped Golden Grove Gourmet up to its 240-case minimum (275 cs)
- d3 placed parked Inbound Golden Grove Gourmet day 3 block 7 door 1
- d3 PO IG3200 Backdoor Bill's Overstock: 1 plt $288
- d3 placed parked Inbound Backdoor Bill's Overstock day 3 block 11 door 1
- d3 released 1 order(s): OG4196 (trailer 4.5 h away; 2.7 h work + 2 h)
- d3 PO IG3201 Blue Ridge Provisions: 3 plt $3,780
- d3 topped Blue Ridge Provisions up to its 120-case minimum (135 cs)
- d3 placed parked Inbound Blue Ridge Provisions day 3 block 11 door 2
- d3 booked Barnacle Bill's Bait & Bite day 3 block 40 door 2 (case-pick, 2 picklist(s) / 3 selector(s), 10 pallet pick(s) / 2 reach truck(s): stock ready hour 58 + 4.3h of work)
- d3 released 1 order(s): OG3199 (trailer 9.5 h away; 8.0 h work + 2 h)
- d3 released 2 order(s): OG3194 (trailer 10.0 h away; 15.0 h work + 2 h); OG4200 (trailer 13.0 h away; 11.3 h work + 2 h)
- d3 PO IG3202 Golden Grove Gourmet: 6 plt $12,000
- d3 topped Golden Grove Gourmet up to its 240-case minimum (240 cs)
- d3 placed parked Inbound Golden Grove Gourmet day 3 block 21 door 1
- d3 PO IG3203 Golden Grove Gourmet: 8 plt $12,480
- d3 topped Golden Grove Gourmet up to its 240-case minimum (240 cs)
- d3 placed parked Inbound Golden Grove Gourmet day 3 block 22 door 2
- d3 signed bulk BULK_The Happy Herd Co._D3_0
- d3 PO IG3204 Anchor Point Foods: 3 plt $2,016
- d3 placed parked Inbound Anchor Point Foods day 3 block 25 door 1
- d3 PO IG3205 Fairweather Trading Co.: 9 plt $7,920
- d3 placed parked Inbound Fairweather Trading Co. day 3 block 27 door 1
- d3 PO IG3206 Coastal Cargo Exchange: 10 plt $6,120
- d3 placed parked Inbound Coastal Cargo Exchange day 3 block 40 door 1
- d3 PO IG3207 Fairweather Trading Co.: 6 plt $5,280
- d3 topped Fairweather Trading Co. up to its 240-case minimum (264 cs)
- d3 placed parked Inbound Fairweather Trading Co. day 4 block 0 door 1
- d3 PO IG3208 Bulk Basin Foods: 1 plt $700
- d3 placed parked Inbound Bulk Basin Foods day 3 block 38 door 2
- d3 PO IG3209 Homestead Market Co.: 3 plt $3,824
- d3 placed parked Inbound Homestead Market Co. day 4 block 0 door 2
- d3 PO IG3210 Anchor Point Foods: 3 plt $1,928
- d3 placed parked Inbound Anchor Point Foods day 4 block 2 door 2
- d3 PO IG3211 Fairweather Trading Co.: 9 plt $4,456
- d3 topped Fairweather Trading Co. up to its 240-case minimum (248 cs)
- d3 placed parked Inbound Fairweather Trading Co. day 4 block 4 door 1
- d3 PO IG3212 Golden Grove Gourmet: 5 plt $8,640
- d3 topped Golden Grove Gourmet up to its 240-case minimum (240 cs)
- d3 placed parked Inbound Golden Grove Gourmet day 4 block 2 door 2
- d3 placed parked Inbound Anchor Point Foods day 4 block 6 door 2
- d3 PO IG3213 Bulk Basin Foods: 1 plt $440
- d4 placed parked Inbound Bulk Basin Foods day 4 block 8 door 2
