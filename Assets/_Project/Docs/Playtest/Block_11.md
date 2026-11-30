# Playtest block 11 — days 4–7

## Score: **48.8 (-14.9)** / 100

| Component | Weight | This block |
|---|---|---|
| On-time (out 70% over 65 plt, 8 shipped, 9 fined | in 79%, 19 of 24 POs at a door on time) | 10% | 74.5 (-2.9) |
| Fill rate | 10% | 96.5 (+1.6) |
| Throughput (54 plt vs target 36) | 10% | 100.0 (0.0) |
| Revenue ($104,850) | not scored | 100.0 (0.0) |
| Net Profit (+3,358) | 10% | 87.3 (-12.7) |
| Cash health (floor $15,000) | 0% | 100.0 (0.0) |
| Reliability (bugs) | 50% | 25.9 (-6.9) |
| Reputation (164 to 133) | 10% | 0.0 (-100.0) |

Orders shipped **8**, late/fined **9**, pallets shipped **54**. Cash $122,950 → $115,525 (-7,425). Stock at cost $62,109 → $72,892 (offsets stock bought in Net Profit).
Bot did: 2 contracts signed, 39 dock bookings, 9 orders released, 24 POs, 0 rush POs.

## Where the money went

Income **$104,850**. Expenses **$112,275** (stock bought shows as Inventory). Loan principal repaid **$0** (debt, not an expense).

| Income | $ |
|---|---|
| Case Pick | 102,201 |
| Handling | 2,649 |

| Expense | $ |
|---|---|
| Inventory | 82,011 |
| Fines | 20,660 |
| Wages | 3,456 |
| Maintenance | 3,320 |
| Groundskeeping | 1,268 |
| Lease / Mortgage | 1,056 |
| Transportation | 396 |
| Pallet Lease and Repair | 72 |
| Loss Prevention | 36 |

## Late orders - state when it came due
- 5 x still being picked
- 4 x inbound PO got a door late
- 1 x never released
- 1 x loaded but the truck had not left
- 1 x staged but no trailer loaded it

- day 4: OG4050 (Sneaky Pete's Seafood) was still being picked (22/41 cs). Fined $161. Lines 6, 41 cs, released=True.
- day 4: OG4051 (Sneaky Pete's Seafood) was still being picked (42/51 cs). Fined $183. Lines 8, 51 cs, released=True.
- day 4: OG4055 (Barnacle Bill's Bait & Bite) was still being picked (563/631 cs). Fined $2,645. Lines 28, 631 cs, released=True.
- day 5: OG4154 (Bramble & Bite Berry Co.) was never released to the floor. Fined $8,815. Lines 3, 1267 cs, released=False.
- day 5: IG4071: inbound PO got a door late (188 min past its due time).
- day 5: OG5057 (Barnacle Bill's Bait & Bite) was loaded but the truck had not left. Fined $337. Lines 13, 95 cs, released=True.
- day 5: OG5058 (Sneaky Pete's Seafood) was still being picked (407/454 cs). Fined $2,034. Lines 22, 454 cs, released=True.
- day 6: OG5158 (Blocky Bakeshop) was still being picked (708/1008 cs). Fined $3,777. Lines 3, 1008 cs, released=True.
- day 6: IG6078: inbound PO got a door late (298 min past its due time).
- day 6: IG6079: inbound PO got a door late (264 min past its due time).
- day 6: IG6080: inbound PO got a door late (266 min past its due time).
- day 6: OG6157 (Barnacle Bill's Bait & Bite) was staged but no trailer loaded it (door 2). Fined $2,708. Lines 24, 532 cs, released=True.

## Change since last block
- Fixed / no longer seen: **7**
  - DOOR-DEADLOCK|OG# is Staged but door #'s truck has waited # min with no one loading it. | lane #A: lane #B: 
  - WARN|[AisleFlow] 'Employee_Evelyn Garcia': could not reach the aisle entry for 'bay ## (aisle circuit #/#)' - trying the direct route.
  - REPEATING|x# and counting: Parameter 'IsWaving' does not exist.
  - WARN|[OrderSelectionTaskDriver] 'Employee_Evelyn Garcia': could not reach the mouth of lane #B (try #/#) - waiting, then trying again.
  - WARN|[AisleFlow] 'Employee_Alice Beard': could not reach the aisle entry for 'bay ## (aisle circuit #/#)' - trying the direct route.
  - WARN|[OrderSelectionTaskDriver] 'Employee_Evelyn Garcia': could not reach the mouth of lane #A (try #/#) - waiting, then trying again.
  - WARN|[InventoryService] Lane #A claim by pallet jack PltJack_FULL(Clone) (WorkerNew, staging) was held for over #s - treating it as leaked.
- New this block: **9**
  - REPEATING|x# and counting: [MheTravel] 'PltJack_FULL(Clone)' bay ##: stalled # s, # m short of (#, #, #) - giving the leg up. [vel #, want #, stopped False, prio #, r #] near: agent PltJack_FULL(Clone)(off) #m r#; agent Employee_Jonathan King(off) #m r#; agent Employee_Alice Beard(off) #m r#; obstacle PltJack_FULL(Clone) #m #x#;
  - REPEATING|x# and counting: [MheTravel] 'PltJack_FULL(Clone)' bay ##: did not arrive (status PathComplete) from (#, #, #) to (#, #, #); start on mesh: True, a static query says PathComplete, agent.CalculatePath says True/PathComplete, agent pos (#, #, #), destination (#, #, #), agent on mesh: True enabled: True.
  - REPEATING|x# and counting: [OrderSelectionTaskDriver] 'Employee_Jonathan King' made no progress on order OG# for # game minutes - staging the # case(s) picked and freeing the rest.
  - REPEATING|x# and counting: [OrderSelectionTaskDriver] 'Employee_Jonathan King' leaving the pallet jack (no progress) - its # case(s) stay on the jack for the next free selector to take over (order OG#).
  - REPEATING|x# and counting: [OrderSelectionTaskDriver] 'Employee_Alice Beard' made no progress on order OG# for # game minutes - staging the # case(s) picked and freeing the rest.
  - REPEATING|x# and counting: [OrderSelectionTaskDriver] 'Employee_Alice Beard' leaving the pallet jack (no progress) - its # case(s) stay on the jack for the next free selector to take over (order OG#).
  - WARN|[OrderSelectionTaskDriver] 'Employee_Jonathan King': could not reach the mouth of lane #A (try #/#) - waiting, then trying again.
  - WARN|[OrderSelectionTaskDriver] 'Employee_Evelyn Garcia': could not reach bay ## after # tries with nothing picked - leaving the jack and handing the task back.
  - WARN|[OrderService] Order OG# closed with a IN TRANSIT pallet (# cs) that never made the trailer - not billed, returning it to stock.

## Bugs found (15 distinct, 39 incidents)

| Incidents | Bug |
|---|---|
| 7 | WARN — [OrderSelectionTaskDriver] 'Employee_Jonathan King' made no progress on order OG# for # game minutes - handing the task back to the queue. |
| 7 | WARN — [OrderSelectionTaskDriver] 'Employee_Jonathan King' made no progress on order OG# for # game minutes - staging the # case(s) picked and freeing the rest. |
| 6 | WARN — [OrderSelectionTaskDriver] 'Employee_Evelyn Garcia' made no progress on order OG# for # game minutes - handing the task back to the queue. |
| 4 | WARN — [OrderSelectionTaskDriver] 'Employee_Alice Beard' made no progress on order OG# for # game minutes - staging the # case(s) picked and freeing the rest. |
| 3 | WARN — [OrderSelectionTaskDriver] 'Employee_Evelyn Garcia' made no progress on order OG# for # game minutes - staging the # case(s) picked and freeing the rest. |
| 3 | WARN — [OrderSelectionTaskDriver] 'Employee_Alice Beard' made no progress on order OG# for # game minutes - handing the task back to the queue. |
| 1 | REPEATING — x# and counting: [MheTravel] 'PltJack_FULL(Clone)' bay ##: stalled # s, # m short of (#, #, #) - giving the leg up. [vel #, want #, stopped False, prio #, r #] near: agent PltJack_FULL(Clone)(off) #m r#; agent Employee_Jonathan King(off) #m r#; agent Employee_Alice Beard(off) #m r#; obstacle PltJack_FULL(Clone) #m #x#; |
| 1 | REPEATING — x# and counting: [MheTravel] 'PltJack_FULL(Clone)' bay ##: did not arrive (status PathComplete) from (#, #, #) to (#, #, #); start on mesh: True, a static query says PathComplete, agent.CalculatePath says True/PathComplete, agent pos (#, #, #), destination (#, #, #), agent on mesh: True enabled: True. |
| 1 | REPEATING — x# and counting: [OrderSelectionTaskDriver] 'Employee_Jonathan King' made no progress on order OG# for # game minutes - staging the # case(s) picked and freeing the rest. |
| 1 | REPEATING — x# and counting: [OrderSelectionTaskDriver] 'Employee_Jonathan King' leaving the pallet jack (no progress) - its # case(s) stay on the jack for the next free selector to take over (order OG#). |
| 1 | REPEATING — x# and counting: [OrderSelectionTaskDriver] 'Employee_Alice Beard' made no progress on order OG# for # game minutes - staging the # case(s) picked and freeing the rest. |
| 1 | REPEATING — x# and counting: [OrderSelectionTaskDriver] 'Employee_Alice Beard' leaving the pallet jack (no progress) - its # case(s) stay on the jack for the next free selector to take over (order OG#). |
| 1 | WARN — [OrderSelectionTaskDriver] 'Employee_Jonathan King': could not reach the mouth of lane #A (try #/#) - waiting, then trying again. |
| 1 | WARN — [OrderSelectionTaskDriver] 'Employee_Evelyn Garcia': could not reach bay ## after # tries with nothing picked - leaving the jack and handing the task back. |
| 1 | WARN — [OrderService] Order OG# closed with a IN TRANSIT pallet (# cs) that never made the trailer - not billed, returning it to stock. |

## Present when the block started (1, not in the score, but they DO count against the step 1 gate)

_Leftovers from the loaded save, seen in the first 15 game minutes. Real save/load bugs: kept out of the score so blocks stay comparable, but a save that loads with them fails the gate until they are fixed._

- WARN: [AiNavigation] Employee_Jonathan King cannot reach task position at (-19.59, 1.11, 54.09) (path invalid) — abandoning the walk and handing the task back.

## First sightings (with stack traces)

- **WARN** (day 4): [OrderSelectionTaskDriver] 'Employee_Jonathan King' made no progress on order OG4051 for 10 game minutes - handing the task back to the queue.
- **WARN** (day 4): [OrderSelectionTaskDriver] 'Employee_Evelyn Garcia' made no progress on order OG4050 for 10 game minutes - staging the 9 case(s) picked and freeing the rest.
- **WARN** (day 4): [OrderSelectionTaskDriver] 'Employee_Jonathan King' made no progress on order OG4051 for 10 game minutes - staging the 42 case(s) picked and freeing the rest.
- **WARN** (day 4): [OrderSelectionTaskDriver] 'Employee_Alice Beard' made no progress on order OG4050 for 10 game minutes - handing the task back to the queue.
- **WARN** (day 4): [OrderSelectionTaskDriver] 'Employee_Alice Beard' made no progress on order OG4050 for 10 game minutes - staging the 9 case(s) picked and freeing the rest.
- **WARN** (day 4): [OrderSelectionTaskDriver] 'Employee_Evelyn Garcia' made no progress on order OG4051 for 10 game minutes - handing the task back to the queue.
- **WARN** (day 4): [OrderSelectionTaskDriver] 'Employee_Jonathan King': could not reach the mouth of lane 1A (try 1/4) - waiting, then trying again.
- **REPEATING** (day 5): x25 and counting: [MheTravel] 'PltJack_FULL(Clone)' bay 02-06: stalled 15 s, 1.7 m short of (-28.91, 1.16, 51.51) - giving the leg up. [vel 0.20, want 2.50, stopped False, prio 50, r 0.90] near: agent PltJack_FULL(Clone)(off) 1.8m r0.90; agent Employee_Jonathan King(off) 1.8m r0.25; agent Employee_Alice Beard(off) 0.0m r0.25; obstacle PltJack_FULL(Clone) 2.2m 1.5x4.0;
- **REPEATING** (day 5): x25 and counting: [MheTravel] 'PltJack_FULL(Clone)' bay 02-06: did not arrive (status PathComplete) from (-30.55, 1.11, 51.76) to (-28.91, 1.16, 51.51); start on mesh: True, a static query says PathComplete, agent.CalculatePath says True/PathComplete, agent pos (-30.55, 1.16, 51.76), destination (-28.91, 1.16, 51.51), agent on mesh: True enabled: True.
- **WARN** (day 5): [OrderSelectionTaskDriver] 'Employee_Evelyn Garcia': could not reach bay 02-06 after 5 tries with nothing picked - leaving the jack and handing the task back.
- **REPEATING** (day 5): x25 and counting: [OrderSelectionTaskDriver] 'Employee_Jonathan King' made no progress on order OG5057 for 10 game minutes - staging the 59 case(s) picked and freeing the rest.
- **REPEATING** (day 5): x25 and counting: [OrderSelectionTaskDriver] 'Employee_Jonathan King' leaving the pallet jack (no progress) - its 59 case(s) stay on the jack for the next free selector to take over (order OG5057).
- **REPEATING** (day 6): x25 and counting: [OrderSelectionTaskDriver] 'Employee_Alice Beard' made no progress on order OG5058 for 10 game minutes - staging the 82 case(s) picked and freeing the rest.
- **REPEATING** (day 6): x25 and counting: [OrderSelectionTaskDriver] 'Employee_Alice Beard' leaving the pallet jack (no progress) - its 82 case(s) stay on the jack for the next free selector to take over (order OG5058).
- **WARN** (day 6): [OrderService] Order OG5057 closed with a IN TRANSIT pallet (20 cs) that never made the trailer - not billed, returning it to stock.

## Bot actions (first 400)
- d4 gave 13 item(s) a pick face
- d4 PO IG4064 Bulk Basin Foods: 1 plt $576
- d4 placed parked Inbound Bulk Basin Foods day 4 block 2 door 1
- d4 PO IG4065 Blue Ridge Provisions: 4 plt $5,041
- d4 placed parked Inbound Blue Ridge Provisions day 4 block 3 door 1
- d4 PO IG4066 Homestead Market Co.: 1 plt $540
- d4 placed parked Inbound Homestead Market Co. day 4 block 4 door 2
- d4 PO IG4067 Anchor Point Foods: 1 plt $816
- d4 placed parked Inbound Anchor Point Foods day 4 block 5 door 2
- d4 PO IG4068 Homestead Market Co.: 1 plt $576
- d4 placed parked Inbound Homestead Market Co. day 4 block 7 door 1
- d4 released 2 order(s): OG4051 (trailer 5.5 h away; 3.6 h work + 2 h); OG4055 (trailer 6.0 h away; 4.5 h work + 2 h)
- d4 released 1 order(s): OG4050 (trailer 5.0 h away; 7.4 h work + 2 h)
- d4 signed bulk BULK_Bramble & Bite Berry Co._D4_0
- d4 PO IG4069 Coastal Cargo Exchange: 8 plt $8,064
- d4 placed parked Inbound Coastal Cargo Exchange day 5 block 0 door 1
- d4 PO IG4070 Homestead Market Co.: 9 plt $15,732
- d4 placed parked Inbound Homestead Market Co. day 5 block 0 door 2
- d4 PO IG4071 Homestead Market Co.: 1 plt $1,672
- d4 placed parked Inbound Homestead Market Co. day 4 block 43 door 1
- d4 booked Sneaky Pete's Seafood day 4 block 44 door 1 (case-pick, 1 picklist(s) / 4 selector(s), 0 pallet pick(s) / 2 reach truck(s): stock ready hour 90 + 3.4h of work)
- d4 booked Sneaky Pete's Seafood day 4 block 45 door 2 (case-pick, 1 picklist(s) / 4 selector(s), 0 pallet pick(s) / 2 reach truck(s): stock ready hour 90 + 3.4h of work)
- d4 placed parked Inbound Homestead Market Co. day 5 block 0 door 2
- d4 booked Barnacle Bill's Bait & Bite day 5 block 6 door 1 (ship-short: stock ready hour 95 + 1.5h of work)
- d4 booked Sneaky Pete's Seafood day 4 block 47 door 1 (pallet-only: stock ready hour 0 + 1.5h of work)
- d5 booked Sneaky Pete's Seafood day 5 block 6 door 2 (pallet-only: stock ready hour 0 + 1.5h of work)
- d5 PO IG5072 Blue Ridge Provisions: 3 plt $6,238
- d5 placed parked Inbound Blue Ridge Provisions day 5 block 7 door 2
- d5 PO IG5073 Bulk Basin Foods: 1 plt $672
- d5 placed parked Inbound Bulk Basin Foods day 5 block 9 door 2
- d5 PO IG5074 Homestead Market Co.: 1 plt $486
- d5 placed parked Inbound Homestead Market Co. day 5 block 10 door 2
- d5 booked Sneaky Pete's Seafood day 5 block 11 door 2 (pallet-only: stock ready hour 0 + 1.5h of work)
- d5 booked Sneaky Pete's Seafood day 5 block 12 door 2 (pallet-only: stock ready hour 0 + 1.5h of work)
- d5 booked Sneaky Pete's Seafood day 5 block 15 door 1 (pallet-only: stock ready hour 0 + 1.5h of work)
- d5 booked Sneaky Pete's Seafood day 5 block 15 door 2 (pallet-only: stock ready hour 0 + 1.5h of work)
- d5 booked Sneaky Pete's Seafood day 5 block 21 door 1 (pallet-only: stock ready hour 0 + 1.5h of work)
- d5 signed bulk BULK_Blocky Bakeshop_D5_0
- d5 released 1 order(s): OG5057 (trailer 5.0 h away; 3.3 h work + 2 h)
- d5 PO IG5075 Anchor Point Foods: 12 plt $6,240
- d5 placed parked Inbound Anchor Point Foods day 5 block 24 door 1
- d5 released 1 order(s): OG5058 (trailer 5.5 h away; 7.1 h work + 2 h)
- d5 PO IG5076 Blue Ridge Provisions: 7 plt $6,300
- d5 placed parked Inbound Blue Ridge Provisions day 5 block 25 door 2
- d5 booked Blocky Bakeshop day 6 block 6 door 1 (pallet-only, 19 pallet pick(s) / 2 reach truck(s): stock ready hour 115 + 7.2h of work)
- d5 PO IG5077 Bulk Basin Foods: 1 plt $480
- d5 placed parked Inbound Bulk Basin Foods day 5 block 34 door 2
- d5 released 1 order(s): OG5158 (trailer 7.5 h away; 5.6 h work + 2 h)
- d5 booked Sneaky Pete's Seafood day 6 block 0 door 2 (ship-short: stock ready hour 118 + 1.5h of work)
- d6 booked Sneaky Pete's Seafood day 6 block 4 door 2 (ship-short: stock ready hour 120 + 1.5h of work)
- d6 PO IG6078 Bulk Basin Foods: 3 plt $1,384
- d6 placed parked Inbound Bulk Basin Foods day 6 block 2 door 1
- d6 PO IG6079 Anchor Point Foods: 1 plt $400
- d6 placed parked Inbound Anchor Point Foods day 6 block 3 door 2
- d6 PO IG6080 Homestead Market Co.: 1 plt $960
- d6 placed parked Inbound Homestead Market Co. day 6 block 4 door 1
- d6 released 2 order(s): OG6156 (trailer 5.5 h away; 3.6 h work + 2 h); OG6157 (trailer 6.0 h away; 4.4 h work + 2 h)
- d6 released 1 order(s): OG6155 (trailer 6.0 h away; 7.6 h work + 2 h)
- d6 PO IG6081 Blue Ridge Provisions: 4 plt $4,460
- d6 placed parked Inbound Blue Ridge Provisions day 6 block 35 door 1
- d6 PO IG6082 Homestead Market Co.: 3 plt $2,976
- d6 placed parked Inbound Homestead Market Co. day 6 block 38 door 1
- d6 PO IG6083 Fairweather Trading Co.: 9 plt $8,240
- d6 placed parked Inbound Fairweather Trading Co. day 6 block 40 door 1
- d6 PO IG6084 Anchor Point Foods: 9 plt $4,776
- d6 placed parked Inbound Anchor Point Foods day 6 block 40 door 2
- d6 PO IG6085 Bulk Basin Foods: 4 plt $1,924
- d6 placed parked Inbound Bulk Basin Foods day 7 block 0 door 1
- d6 PO IG6086 Homestead Market Co.: 4 plt $3,186
- d6 placed parked Inbound Homestead Market Co. day 7 block 0 door 2
- d6 PO IG6087 Backdoor Bill's Overstock: 1 plt $272
- d6 placed parked Inbound Backdoor Bill's Overstock day 6 block 46 door 1
- d7 booked Barnacle Bill's Bait & Bite day 7 block 3 door 1 (pallet-only: stock ready hour 0 + 1.5h of work)
