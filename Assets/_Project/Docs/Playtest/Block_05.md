# Playtest block 5 — days 4–7

## Score: **60.4 (-15.8)** / 100

| Component | Weight | This block |
|---|---|---|
| On-time (out 70% over 66 plt, 8 shipped, 9 fined | in 95%, 21 of 22 POs at a door on time) | 10% | 82.6 (-9.1) |
| Fill rate | 10% | 89.5 (+7.6) |
| Throughput (66 plt vs target 36) | 10% | 100.0 (0.0) |
| Revenue ($190,329) | not scored | 100.0 (0.0) |
| Net Profit (+108,176) | 10% | 100.0 (0.0) |
| Cash health (floor $15,000) | 0% | 100.0 (0.0) |
| Reliability (bugs) | 50% | 35.3 (-35.3) |
| Reputation (164 to 167) | 10% | 55.0 (+20.0) |

Orders shipped **8**, late/fined **9**, pallets shipped **66**. Cash $147,650 → $258,407 (+110,757). Stock at cost $62,109 → $59,528 (offsets stock bought in Net Profit).
Bot did: 1 contracts signed, 22 dock bookings, 8 orders released, 22 POs, 0 rush POs.

## Where the money went

Income **$190,329**. Expenses **$79,572** (stock bought shows as Inventory). Loan principal repaid **$0** (debt, not an expense).

| Income | $ |
|---|---|
| Case Pick | 183,996 |
| Handling | 6,333 |

| Expense | $ |
|---|---|
| Inventory | 57,810 |
| Fines | 12,656 |
| Wages | 3,456 |
| Maintenance | 3,060 |
| Groundskeeping | 1,138 |
| Lease / Mortgage | 948 |
| Transportation | 396 |
| Pallet Lease and Repair | 72 |
| Loss Prevention | 36 |

## Late orders - state when it came due
- 6 x loaded but the truck had not left
- 1 x inbound PO got a door late
- 1 x staged but no trailer loaded it
- 1 x still loading

- day 4: OG4050 (Sneaky Pete's Seafood) was loaded but the truck had not left. Fined $161. Lines 6, 41 cs, released=True.
- day 4: OG4051 (Sneaky Pete's Seafood) was loaded but the truck had not left. Fined $183. Lines 8, 51 cs, released=True.
- day 4: IG4882: inbound PO got a door late (16 min past its due time).
- day 4: OG4055 (Barnacle Bill's Bait & Bite) was staged but no trailer loaded it (door 2). Fined $2,645. Lines 28, 631 cs, released=True.
- day 5: OG5057 (Barnacle Bill's Bait & Bite) was loaded but the truck had not left. Fined $337. Lines 13, 95 cs, released=True.
- day 5: OG5058 (Sneaky Pete's Seafood) was loaded but the truck had not left. Fined $2,034. Lines 22, 454 cs, released=True.
- day 6: OG6097 (Barnacle Bill's Bait & Bite) was loaded but the truck had not left. Fined $2,083. Lines 19, 500 cs, released=True.
- day 6: OG6096 (Sneaky Pete's Seafood) was loaded but the truck had not left. Fined $2,667. Lines 26, 588 cs, released=True.
- day 7: OG6098 (Barnacle Bill's Bait & Bite) was still loading when it came due. Fined $2,546. Lines 22, 523 cs, released=True.

## Change since last block
- Fixed / no longer seen: **3**
  - WARN|[InventoryService] Lane #C claim by pallet jack PltJack_FULL(Clone) (WorkerNew, staging) was held for over #s - treating it as leaked.
  - WARN|[InventoryService] Lane #A claim by pallet jack PltJack_FULL(Clone) (WorkerNew, staging) was held for over #s - treating it as leaked.
  - WARN|[OrderSelectionTaskDriver] 'Employee_Jonathan King': could not reach the mouth of lane #C (try #/#) - waiting, then trying again.
- New this block: **6**
  - DOOR-DEADLOCK|OG# is Staged but door #'s truck has waited # min with no one loading it. | lane #A: lane #B: 
  - DOOR-DEADLOCK|OG# is Loading but door #'s truck has waited # min with no one loading it. | lane #A: 
  - REPEATING|x# and counting: [MheTravel] 'PltJack_FULL(Clone)' bay ##: stalled # s, # m short of (#, #, #) - giving the leg up. [vel #, want #, stopped False, prio #, r #] near: agent Employee_Evelyn Garcia(off) #m r#; agent Employee_Anna Rivers(off) #m r#; agent RT_Full(Clone)(off) #m r#; agent Employee_Hannah Finch(off) #m r#; agent Employee_Alice Beard(off) #m r#; agent PltJack_FULL(Clone)(on) #m r#; obstacle RT_Full(Clone) #m #x#;
  - REPEATING|x# and counting: [MheTravel] 'PltJack_FULL(Clone)' staging lane #A pivot point: stalled # s, # m short of (#, #, #) - giving the leg up. [vel #, want #, stopped False, prio #, r #] near: agent Employee_Alice Beard(off) #m r#;
  - WARN|[AiNavigation] Employee_Jonathan King: stuck at (#, #, #) — walking out to (#, #, #) (#m to mesh).
  - WARN|[ReceiverReceivingWorkflow] Arrival callback fired for pallet #-a#c##-b#ff## but the employee is #m away (max #m) — refusing to start receiving.

## Bugs found (8 distinct, 11 incidents)

| Incidents | Bug |
|---|---|
| 2 | DOOR-DEADLOCK — OG# is Staged but door #'s truck has waited # min with no one loading it.  —  lane #A: lane #B:  |
| 1 | DOOR-DEADLOCK — OG# is Loading but door #'s truck has waited # min with no one loading it.  —  lane #A:  |
| 2 | WARN — [OrderSelectionTaskDriver] 'Employee_Jonathan King': could not reach the mouth of lane #A (try #/#) - waiting, then trying again. |
| 2 | WARN — [OrderSelectionTaskDriver] 'Employee_Alice Beard': could not reach the mouth of lane #A (try #/#) - waiting, then trying again. |
| 1 | REPEATING — x# and counting: [MheTravel] 'PltJack_FULL(Clone)' bay ##: stalled # s, # m short of (#, #, #) - giving the leg up. [vel #, want #, stopped False, prio #, r #] near: agent Employee_Evelyn Garcia(off) #m r#; agent Employee_Anna Rivers(off) #m r#; agent RT_Full(Clone)(off) #m r#; agent Employee_Hannah Finch(off) #m r#; agent Employee_Alice Beard(off) #m r#; agent PltJack_FULL(Clone)(on) #m r#; obstacle RT_Full(Clone) #m #x#; |
| 1 | REPEATING — x# and counting: [MheTravel] 'PltJack_FULL(Clone)' staging lane #A pivot point: stalled # s, # m short of (#, #, #) - giving the leg up. [vel #, want #, stopped False, prio #, r #] near: agent Employee_Alice Beard(off) #m r#; |
| 1 | WARN — [AiNavigation] Employee_Jonathan King: stuck at (#, #, #) — walking out to (#, #, #) (#m to mesh). |
| 1 | WARN — [ReceiverReceivingWorkflow] Arrival callback fired for pallet #-a#c##-b#ff## but the employee is #m away (max #m) — refusing to start receiving. |

## Present when the block started (1, NOT scored)

_Leftovers from the loaded save, seen in the first 15 game minutes. Real save/load problems, but not the warehouse failing during this block._

- OVERLAP: OVERLAP A Chep & A Chep @(19, 86)  <<HISTORY: d4 00:00 restored from save at (19, 86) 36x189432 by InventoryService.RegisterPalletDirect>>  <<HISTORY: d4 00:00 restored from save at (20, 86) 44x564219 by InventoryService.RegisterPalletDirect | d4 00:00 moved (20, 86)->(19, 86) by InventoryService.MovePallet>>

## First sightings (with stack traces)

- **DOOR-DEADLOCK** (day 4): OG6056 is Staged but door 1's truck has waited 90 min with no one loading it. | lane 1A: lane 1B: 
- **WARN** (day 4): [OrderSelectionTaskDriver] 'Employee_Jonathan King': could not reach the mouth of lane 2A (try 1/4) - waiting, then trying again.
- **WARN** (day 5): [AiNavigation] Employee_Jonathan King: stuck at (-38.44, 1.15, 49.35) — walking out to (-34.44, 1.15, 49.35) (3.00m to mesh).
- **DOOR-DEADLOCK** (day 5): OG5057 is Loading but door 2's truck has waited 90 min with no one loading it. | lane 2A: 
- **WARN** (day 6): [OrderSelectionTaskDriver] 'Employee_Alice Beard': could not reach the mouth of lane 1A (try 1/4) - waiting, then trying again.
- **REPEATING** (day 6): x25 and counting: [MheTravel] 'PltJack_FULL(Clone)' bay 02-02: stalled 15 s, 5.7 m short of (-36.86, 1.19, 50.41) - giving the leg up. [vel 1.41, want 2.50, stopped False, prio 51, r 1.25] near: agent Employee_Evelyn Garcia(off) 0.0m r0.25; agent Employee_Anna Rivers(off) 3.6m r0.25; agent RT_Full(Clone)(off) 3.7m r1.00; agent Employee_Hannah Finch(off) 1.8m r0.25; agent Employee_Alice Beard(off) 3.0m r0.25; agent PltJack_FULL(Clone)(on) 3.0m r1.25; obstacle RT_Full(Clone) 2.8m 1.3x3.1;
- **REPEATING** (day 6): x25 and counting: [MheTravel] 'PltJack_FULL(Clone)' staging lane 1A pivot point: stalled 15 s, 19.5 m short of (-20.59, 1.16, 54.13) - giving the leg up. [vel 0.52, want 0.52, stopped False, prio 55, r 1.25] near: agent Employee_Alice Beard(off) 0.0m r0.25;
- **WARN** (day 6): [ReceiverReceivingWorkflow] Arrival callback fired for pallet 3ab68e4a-a8c4-4495-b0ff-96b1349ae5a1 but the employee is 6.4m away (max 4.5m) — refusing to start receiving.

## Bot actions (first 400)
- d4 gave 7 item(s) a pick face (6 more have no free pick slot)
- d4 PO IG4877 Bulk Basin Foods: 1 plt $576
- d4 placed parked Inbound Bulk Basin Foods day 4 block 2 door 1
- d4 6 item(s) need a pick face but no free pick slot fits
- d4 PO IG4878 Blue Ridge Provisions: 4 plt $5,041
- d4 placed parked Inbound Blue Ridge Provisions day 4 block 3 door 1
- d4 PO IG4879 Homestead Market Co.: 1 plt $540
- d4 placed parked Inbound Homestead Market Co. day 4 block 4 door 2
- d4 PO IG4880 Anchor Point Foods: 1 plt $816
- d4 placed parked Inbound Anchor Point Foods day 4 block 5 door 2
- d4 PO IG4881 Homestead Market Co.: 1 plt $576
- d4 placed parked Inbound Homestead Market Co. day 4 block 8 door 1
- d4 6 item(s) need a pick face but no free pick slot fits
- d4 6 item(s) need a pick face but no free pick slot fits
- d4 released 1 order(s): OG4055 (trailer 6.0 h away; 4.3 h work + 2 h)
- d4 released 2 order(s): OG4050 (trailer 5.0 h away; 6.0 h work + 2 h); OG4051 (trailer 5.0 h away; 6.4 h work + 2 h)
- d4 PO IG4882 Bulk Basin Foods: 1 plt $104
- d4 placed parked Inbound Bulk Basin Foods day 4 block 32 door 1
- d4 signed bulk BULK_Honest Harvest Rice_D4_0
- d4 PO IG4883 Coastal Cargo Exchange: 6 plt $7,560
- d4 placed parked Inbound Coastal Cargo Exchange day 4 block 43 door 1
- d4 6 item(s) need a pick face but no free pick slot fits
- d4 PO IG4884 Anchor Point Foods: 1 plt $520
- d4 placed parked Inbound Anchor Point Foods day 4 block 43 door 2
- d4 PO IG4885 Bulk Basin Foods: 1 plt $200
- d4 placed parked Inbound Bulk Basin Foods day 4 block 44 door 2
- d4 6 item(s) need a pick face but no free pick slot fits
- d5 PO IG5886 Fairweather Trading Co.: 6 plt $5,768
- d5 placed parked Inbound Fairweather Trading Co. day 5 block 2 door 1
- d5 PO IG5887 Blue Ridge Provisions: 4 plt $7,984
- d5 placed parked Inbound Blue Ridge Provisions day 5 block 3 door 2
- d5 PO IG5888 Bulk Basin Foods: 6 plt $3,272
- d5 placed parked Inbound Bulk Basin Foods day 5 block 6 door 1
- d5 PO IG5889 Homestead Market Co.: 2 plt $1,580
- d5 placed parked Inbound Homestead Market Co. day 5 block 6 door 2
- d5 6 item(s) need a pick face but no free pick slot fits
- d5 PO IG5890 Homestead Market Co.: 1 plt $2,000
- d5 placed parked Inbound Homestead Market Co. day 5 block 8 door 2
- d5 PO IG5891 Backdoor Bill's Overstock: 1 plt $288
- d5 placed parked Inbound Backdoor Bill's Overstock day 5 block 9 door 2
- d5 6 item(s) need a pick face but no free pick slot fits
- d5 released 1 order(s): OG5057 (trailer 5.0 h away; 3.2 h work + 2 h)
- d5 released 1 order(s): OG5058 (trailer 5.5 h away; 6.9 h work + 2 h)
- d5 5 item(s) need a pick face but no free pick slot fits
- d5 6 item(s) need a pick face but no free pick slot fits
- d6 6 item(s) need a pick face but no free pick slot fits
- d6 released 1 order(s): OG6097 (trailer 5.0 h away; 3.0 h work + 2 h)
- d6 released 1 order(s): OG6096 (trailer 5.5 h away; 6.5 h work + 2 h)
- d6 released 1 order(s): OG6098 (trailer 8.0 h away; 6.6 h work + 2 h)
- d6 PO IG6892 Bulk Basin Foods: 1 plt $624
- d6 placed parked Inbound Bulk Basin Foods day 6 block 27 door 1
- d6 6 item(s) need a pick face but no free pick slot fits
- d6 PO IG6893 Bulk Basin Foods: 3 plt $1,216
- d6 placed parked Inbound Bulk Basin Foods day 6 block 41 door 1
- d6 PO IG6894 Homestead Market Co.: 2 plt $3,280
- d6 placed parked Inbound Homestead Market Co. day 6 block 43 door 1
- d6 PO IG6895 Golden Grove Gourmet: 6 plt $9,285
- d6 placed parked Inbound Golden Grove Gourmet day 7 block 0 door 1
- d6 PO IG6896 Bulk Basin Foods: 3 plt $1,760
- d6 placed parked Inbound Bulk Basin Foods day 6 block 45 door 1
- d6 6 item(s) need a pick face but no free pick slot fits
- d6 PO IG6897 Homestead Market Co.: 2 plt $2,192
- d6 placed parked Inbound Homestead Market Co. day 7 block 0 door 2
- d6 PO IG6898 Blue Ridge Provisions: 3 plt $2,628
- d6 placed parked Inbound Blue Ridge Provisions day 7 block 2 door 2
