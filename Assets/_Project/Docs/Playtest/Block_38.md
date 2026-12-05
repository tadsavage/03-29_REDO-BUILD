# Playtest block 38 — days 1–4

## Score: **72.4 (+26.6)** / 100

| Component | Weight | This block |
|---|---|---|
| On-time (out 79% over 38 plt, 5 shipped, 1 fined | in 100%, 35 of 35 POs at a door on time) | 10% | 89.5 (+11.1) |
| Fill rate | 10% | 100.0 (0.0) |
| Throughput (38 plt vs target 36) | 10% | 100.0 (+16.7) |
| Revenue ($134,827) | not scored | 100.0 (0.0) |
| Net Profit (+68,288) | 10% | 100.0 (+100.0) |
| Cash health (floor $15,000) | 0% | 100.0 (0.0) |
| Reliability (bugs) | 50% | 46.9 (+27.7) |
| Reputation (0 to 229) | 10% | 100.0 (0.0) |

Orders shipped **5**, late/fined **1**, pallets shipped **38**. Cash $340,345 → $283,910 (-56,435). Stock at cost $0 → $125,823 (offsets stock bought in Net Profit).
Bot did: 5 contracts signed, 37 dock bookings, 5 orders released, 35 POs, 0 rush POs.

## Where the money went

Income **$135,927**. Expenses **$192,362** (stock bought shows as Inventory). Loan principal repaid **$0** (debt, not an expense).

| Income | $ |
|---|---|
| Case Pick | 131,980 |
| Handling | 2,847 |
| Barrier | 1,100 |

| Expense | $ |
|---|---|
| Inventory | 175,236 |
| Wages | 6,394 |
| Maintenance | 4,490 |
| Groundskeeping | 2,112 |
| Fines | 1,985 |
| Lease / Mortgage | 1,980 |
| Pallet Lease and Repair | 128 |
| Loss Prevention | 31 |
| Sanitation | 6 |

## Late orders - state when it came due
- 1 x staged but no trailer loaded it

- day 2: OG2384 (Sneaky Pete's Seafood) was staged but no trailer loaded it (door 1). Fined $1,985. Lines 50, 468 cs, released=True.

## Change since last block
- Fixed / no longer seen: **19**
  - WARN|[OrderSelectionTaskDriver] 'Employee_Kimberly Taylor' made no progress on order OG# for # game minutes - handing the task back to the queue.
  - DOOR-DEADLOCK|OG# is Staged but door #'s truck has waited # min with no one loading it. | lane #A: lane #B: 
  - REPEATING|x# and counting: [MheTravel] 'RT_Full(Clone)' battery trip: stalled # s, # m short of (#, #, #) - giving the leg up. [vel #, want #, stopped False, prio #, r #] near: agent Employee_Donald Martinez(off) #m r#;
  - REPEATING|x# and counting: [MheTravel] 'RT_Full(Clone)' battery trip: did not arrive (status PathComplete) from (#, #, #) to (#, #, #); start on mesh: True, a static query says PathComplete, agent.CalculatePath says True/PathComplete, agent pos (#, #, #), destination (#, #, #), agent on mesh: True enabled: True.
  - REPEATING|x# and counting: [MheTravel] 'PltJack_FULL(Clone)' bay ## (aisle circuit #/#): stalled # s, # m short of (#, #, #) - giving the leg up. [vel #, want #, stopped False, prio #, r #] near: agent Employee_Kimberly Taylor(off) #m r#; agent Employee_Melissa Bennett(on) #m r#;
  - REPEATING|x# and counting: [MheTravel] 'PltJack_FULL(Clone)' bay ## (aisle circuit #/#): did not arrive (status PathComplete) from (#, #, #) to (#, #, #); start on mesh: True, a static query says PathComplete, agent.CalculatePath says True/PathComplete, agent pos (#, #, #), destination (#, #, #), agent on mesh: True enabled: True.
  - REPEATING|x# and counting: [AisleFlow] 'Employee_Kimberly Taylor': could not finish circuit point #/# for 'bay ##' - carrying on.
  - WARN|[OrderSelectionTaskDriver] 'Employee_Kimberly Taylor' made no progress on order OG# for # game minutes - staging the # case(s) picked and freeing the rest.
  - VEHICLE-STATIONARY|PltJack_FULL(Clone) has a driver, hasn't moved in #s while # task(s) it could take wait
  - WARN|[OrderSelectionTaskDriver] 'Employee_Mary Lopez' made no progress on order OG# for # game minutes - staging the # case(s) picked and freeing the rest.
  - REPEATING|x# and counting: [MheTravel] 'PltJack_FULL(Clone)' chep stack (empty pallets): stalled # s, # m short of (#, #, #) - giving the leg up. [vel #, want #, stopped False, prio #, r #] near: agent Employee_Melissa Bennett(off) #m r#;
  - REPEATING|x# and counting: [MheTravel] 'PltJack_FULL(Clone)' chep stack (empty pallets): did not arrive (status PathComplete) from (#, #, #) to (#, #, #); start on mesh: True, a static query says PathComplete, agent.CalculatePath says True/PathComplete, agent pos (#, #, #), destination (#, #, #), agent on mesh: True enabled: True.
  - WARN|[OrderSelectionTaskDriver] 'Employee_Mary Lopez': could not reach the mouth of lane #A (try #/#) - waiting, then trying again.
  - WARN|[ReceiverReceivingWorkflow] Arrival callback fired for pallet #-fbda#-ab### but the employee is #m away (max #m) — refusing to start receiving.
  - WARN|[AisleFlow] 'Employee_Kimberly Taylor': could not reach the aisle entry for 'bay ##' - trying the direct route.
- New this block: **0**

## Bugs found (5 distinct, 8 incidents)

| Incidents | Bug |
|---|---|
| 2 | DOOR-DEADLOCK — OG# is Staged but door #'s truck has waited # min with no one loading it.  —  lane #A:  |
| 3 | WARN — [OrderSelectionTaskDriver] 'Employee_Mary Lopez' made no progress on order OG# for # game minutes - handing the task back to the queue. |
| 1 | WARN — [OrderSelectionTaskDriver] 'Employee_Deborah Smith' made no progress on order OG# for # game minutes - handing the task back to the queue. |
| 1 | WARN — [OrderSelectionTaskDriver] 'Employee_Deborah Smith' made no progress on order OG# for # game minutes - staging the # case(s) picked and freeing the rest. |
| 1 | WARN — [OrderSelectionTaskDriver] 'Employee_Melissa Bennett' made no progress on order OG# for # game minutes - handing the task back to the queue. |

## Present when the block started (0, not in the score, but they DO count against the step 1 gate)

_Leftovers from the loaded save, seen in the first 15 game minutes. Real save/load bugs: kept out of the score so blocks stay comparable, but a save that loads with them fails the gate until they are fixed._


## First sightings (with stack traces)

- **WARN** (day 2): [OrderSelectionTaskDriver] 'Employee_Deborah Smith' made no progress on order OG2384 for 10 game minutes - handing the task back to the queue.
- **WARN** (day 2): [OrderSelectionTaskDriver] 'Employee_Deborah Smith' made no progress on order OG2384 for 10 game minutes - staging the 2 case(s) picked and freeing the rest.
- **WARN** (day 2): [OrderSelectionTaskDriver] 'Employee_Melissa Bennett' made no progress on order OG2384 for 10 game minutes - handing the task back to the queue.
- **DOOR-DEADLOCK** (day 3): OG2384 is Staged but door 1's truck has waited 90 min with no one loading it. | lane 1A: 
- **WARN** (day 3): [OrderSelectionTaskDriver] 'Employee_Mary Lopez' made no progress on order OG3389 for 10 game minutes - handing the task back to the queue.

## Bot actions (first 400)
- d1 signed recurring Contract_Starter
- d1 gave 50 item(s) a pick face
- d1 PO IG1702 Fairweather Trading Co.: 9 plt $6,729
- d1 placed parked Inbound Fairweather Trading Co. day 1 block 18 door 1
- d1 PO IG1703 Ambrose Fine Foods: 5 plt $10,116
- d1 topped Ambrose Fine Foods up to its 240-case minimum (240 cs)
- d1 placed parked Inbound Ambrose Fine Foods day 1 block 19 door 2
- d1 PO IG1704 Bulk Basin Foods: 7 plt $3,415
- d1 placed parked Inbound Bulk Basin Foods day 1 block 20 door 3
- d1 PO IG1705 Homestead Market Co.: 4 plt $3,808
- d1 placed parked Inbound Homestead Market Co. day 1 block 21 door 4
- d1 PO IG1706 Fairweather Trading Co.: 5 plt $6,051
- d1 placed parked Inbound Fairweather Trading Co. day 1 block 23 door 2
- d1 PO IG1707 Backdoor Bill's Overstock: 3 plt $2,764
- d1 placed parked Inbound Backdoor Bill's Overstock day 1 block 24 door 1
- d1 PO IG1708 Bulk Basin Foods: 6 plt $3,721
- d1 placed parked Inbound Bulk Basin Foods day 1 block 25 door 3
- d1 PO IG1709 Coastal Cargo Exchange: 6 plt $5,832
- d1 topped Coastal Cargo Exchange up to its 240-case minimum (288 cs)
- d1 placed parked Inbound Coastal Cargo Exchange day 1 block 27 door 1
- d1 PO IG1710 Anchor Point Foods: 3 plt $1,860
- d1 placed parked Inbound Anchor Point Foods day 1 block 28 door 2
- d1 PO IG1711 Blue Ridge Provisions: 3 plt $3,870
- d1 topped Blue Ridge Provisions up to its 120-case minimum (150 cs)
- d1 placed parked Inbound Blue Ridge Provisions day 1 block 29 door 3
- d1 PO IG1712 Golden Grove Gourmet: 6 plt $10,960
- d1 topped Golden Grove Gourmet up to its 240-case minimum (245 cs)
- d1 placed parked Inbound Golden Grove Gourmet day 1 block 31 door 1
- d1 PO IG1713 Coastal Cargo Exchange: 3 plt $6,000
- d1 topped Coastal Cargo Exchange up to its 240-case minimum (240 cs)
- d1 placed parked Inbound Coastal Cargo Exchange day 1 block 32 door 2
- d2 released 1 order(s): OG2384 (trailer 7.0 h away; 5.2 h work + 2 h)
- d2 signed bulk BULK_Twisted Twine Pasta_D2_0
- d2 PO IG2714 Fairweather Trading Co.: 8 plt $4,608
- d2 topped Fairweather Trading Co. up to its 240-case minimum (256 cs)
- d2 placed parked Inbound Fairweather Trading Co. day 2 block 34 door 2
- d2 PO IG2715 Golden Grove Gourmet: 9 plt $19,080
- d2 placed parked Inbound Golden Grove Gourmet day 2 block 35 door 3
- d2 booked Twisted Twine Pasta day 3 block 6 door 2 (case-pick, 1 picklist(s) / 5 selector(s), 12 pallet pick(s) / 4 reach truck(s): stock ready hour 48 + 2.3h of work)
- d2 PO IG2716 Bulk Basin Foods: 4 plt $2,784
- d2 placed parked Inbound Bulk Basin Foods day 2 block 36 door 4
- d2 PO IG2717 Fairweather Trading Co.: 6 plt $6,878
- d2 topped Fairweather Trading Co. up to its 240-case minimum (246 cs)
- d2 signed recurring Contract_HighVolume
- d2 placed parked Inbound Fairweather Trading Co. day 2 block 37 door 5
- d2 PO IG2718 Anchor Point Foods: 4 plt $2,868
- d2 placed parked Inbound Anchor Point Foods day 2 block 39 door 4
- d2 PO IG2719 Homestead Market Co.: 2 plt $2,080
- d2 placed parked Inbound Homestead Market Co. day 2 block 40 door 1
- d2 PO IG2720 Fairweather Trading Co.: 8 plt $5,315
- d2 topped Fairweather Trading Co. up to its 240-case minimum (259 cs)
- d2 placed parked Inbound Fairweather Trading Co. day 2 block 41 door 2
- d2 PO IG2721 Golden Grove Gourmet: 6 plt $8,508
- d2 topped Golden Grove Gourmet up to its 240-case minimum (273 cs)
- d2 placed parked Inbound Golden Grove Gourmet day 2 block 43 door 1
- d2 PO IG2722 Ambrose Fine Foods: 4 plt $13,440
- d2 topped Ambrose Fine Foods up to its 240-case minimum (240 cs)
- d2 placed parked Inbound Ambrose Fine Foods day 2 block 44 door 3
- d2 PO IG2723 Bulk Basin Foods: 2 plt $744
- d2 placed parked Inbound Bulk Basin Foods day 2 block 45 door 4
- d2 PO IG2724 Backdoor Bill's Overstock: 1 plt $272
- d2 placed parked Inbound Backdoor Bill's Overstock day 2 block 47 door 1
- d2 released 1 order(s): OG5386 (trailer 4.0 h away; 2.3 h work + 2 h)
- d2 PO IG2725 Bulk Basin Foods: 1 plt $400
- d2 placed parked Inbound Bulk Basin Foods day 2 block 47 door 2
- d3 released 1 order(s): OG3389 (trailer 6.0 h away; 4.3 h work + 2 h)
- d3 released 1 order(s): OG3385 (trailer 6.5 h away; 6.5 h work + 2 h)
- d3 signed bulk BULK_Neon Nectar Juice Co._D3_0
- d3 PO IG3726 Fairweather Trading Co.: 8 plt $4,352
- d3 topped Fairweather Trading Co. up to its 240-case minimum (256 cs)
- d3 placed parked Inbound Fairweather Trading Co. day 3 block 24 door 1
- d3 booked Neon Nectar Juice Co. day 4 block 0 door 4 (pallet-only, 4 pallet pick(s) / 4 reach truck(s): stock ready hour 66 + 4.2h of work)
- d3 PO IG3727 Bulk Basin Foods: 4 plt $1,776
- d3 placed parked Inbound Bulk Basin Foods day 3 block 34 door 2
- d3 PO IG3728 Anchor Point Foods: 1 plt $392
- d3 placed parked Inbound Anchor Point Foods day 3 block 35 door 4
- d3 PO IG3729 Ambrose Fine Foods: 5 plt $9,084
- d3 topped Ambrose Fine Foods up to its 240-case minimum (300 cs)
- d3 placed parked Inbound Ambrose Fine Foods day 3 block 36 door 1
- d3 PO IG3730 Fairweather Trading Co.: 6 plt $6,731
- d3 topped Fairweather Trading Co. up to its 240-case minimum (317 cs)
- d3 placed parked Inbound Fairweather Trading Co. day 3 block 37 door 2
- d3 PO IG3731 Blue Ridge Provisions: 3 plt $3,510
- d3 topped Blue Ridge Provisions up to its 120-case minimum (135 cs)
- d3 placed parked Inbound Blue Ridge Provisions day 3 block 39 door 3
- d3 PO IG3732 Homestead Market Co.: 3 plt $3,028
- d3 placed parked Inbound Homestead Market Co. day 3 block 40 door 1
- d3 PO IG3733 Golden Grove Gourmet: 7 plt $11,200
- d3 topped Golden Grove Gourmet up to its 240-case minimum (250 cs)
- d3 placed parked Inbound Golden Grove Gourmet day 3 block 41 door 2
- d3 released 1 order(s): OG6391 (trailer 3.5 h away; 1.5 h work + 2 h)
- d3 PO IG3734 Backdoor Bill's Overstock: 1 plt $1,300
- d3 placed parked Inbound Backdoor Bill's Overstock day 3 block 43 door 1
- d3 PO IG3735 Bulk Basin Foods: 2 plt $1,136
- d3 placed parked Inbound Bulk Basin Foods day 3 block 44 door 1
- d3 PO IG3736 Anchor Point Foods: 1 plt $624
- d3 placed parked Inbound Anchor Point Foods day 3 block 45 door 3
- d3 signed bulk BULK_Bramble & Bite Berry Co._D3_1
