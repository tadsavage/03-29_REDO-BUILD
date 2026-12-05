# Playtest block 42 — days 1–4

## Score: **84.6 (+35.1)** / 100

| Component | Weight | This block |
|---|---|---|
| On-time (out 86% over 105 plt, 12 shipped, 3 fined | in 100%, 47 of 47 POs at a door on time) | 10% | 93.0 (+13.3) |
| Fill rate | 10% | 100.0 (+19.4) |
| Throughput (105 plt vs target 36) | 10% | 100.0 (+19.4) |
| Revenue ($384,952) | not scored | 100.0 (0.0) |
| Net Profit (+239,790) | 10% | 100.0 (0.0) |
| Cash health (floor $15,000) | 0% | 100.0 (0.0) |
| Reliability (bugs) | 50% | 70.6 (+59.8) |
| Reputation (0 to 319) | 10% | 100.0 (0.0) |

Orders shipped **12**, late/fined **3**, pallets shipped **105**. Cash $451,220 → $560,694 (+109,474). Stock at cost $0 → $130,316 (offsets stock bought in Net Profit).
Bot did: 5 contracts signed, 50 dock bookings, 13 orders released, 47 POs, 0 rush POs.

## Where the money went

Income **$384,952**. Expenses **$275,478** (stock bought shows as Inventory). Loan principal repaid **$0** (debt, not an expense).

| Income | $ |
|---|---|
| Case Pick | 373,152 |
| Handling | 11,800 |

| Expense | $ |
|---|---|
| Inventory | 255,531 |
| Wages | 6,394 |
| Fines | 5,050 |
| Maintenance | 4,311 |
| Groundskeeping | 2,112 |
| Lease / Mortgage | 1,980 |
| Pallet Lease and Repair | 63 |
| Loss Prevention | 31 |
| Sanitation | 6 |

## Late orders - state when it came due
- 2 x loaded but the truck had not left
- 1 x still loading

- day 2: OG2431 (Barnacle Bill's Bait & Bite) was loaded but the truck had not left. Fined $2,458. Lines 21, 529 cs, released=True.
- day 2: OG2426 (Sneaky Pete's Seafood) was loaded but the truck had not left. Fined $2,425. Lines 25, 618 cs, released=True.
- day 3: OG3434 (Barnacle Bill's Bait & Bite) was still loading when it came due. Fined $167. Lines 7, 38 cs, released=True.

## Change since last block
- Fixed / no longer seen: **44**
  - VEHICLE-STATIONARY|RT_Full(Clone) has a driver, hasn't moved in #s while # task(s) it could take wait
  - VEHICLE-STATIONARY|PltJack_FULL(Clone) has a driver, hasn't moved in #s while # task(s) it could take wait
  - WARN|[OrderSelectionTaskDriver] 'Employee_Mary Lopez' made no progress on order OG# for # game minutes - staging the # case(s) picked and freeing the rest.
  - WARN|[OrderSelectionTaskDriver] 'Employee_Deborah Smith' made no progress on order OG# for # game minutes - staging the # case(s) picked and freeing the rest.
  - WARN|[OrderSelectionTaskDriver] 'Employee_Kimberly Taylor' made no progress on order OG# for # game minutes - staging the # case(s) picked and freeing the rest.
  - WARN|[OrderSelectionTaskDriver] 'Employee_Mary Lopez' made no progress on order OG# for # game minutes - handing the task back to the queue.
  - TRUCK-STALLED| Truck→PO_IG# state=DepartToApproach #s at (#, #, #)
  - WARN|[OrderSelectionTaskDriver] 'Employee_Deborah Smith' made no progress on order OG# for # game minutes - handing the task back to the queue.
  - WARN|[OrderSelectionTaskDriver] 'Employee_Kimberly Taylor' made no progress on order OG# for # game minutes - handing the task back to the queue.
  - WARN|[AiNavigation] Employee_Sam Rodriguez cannot reach task position at (#, #, #) (path invalid) — abandoning the walk and handing the task back.
  - REPEATING|x# and counting: [MheTravel] 'RT_Full(Clone)' putaway: → lane #E exit: did not arrive (status PathComplete) from (#, #, #) to (#, #, #); start on mesh: True, a static query says PathComplete, agent.CalculatePath says True/PathComplete, agent pos (#, #, #), destination (#, #, #), agent on mesh: True enabled: True.
  - REPEATING|x# and counting: [MheTravel] 'RT_Full(Clone)' putaway: → lane #E exit: stalled # s, # m short of (#, #, #) - giving the leg up. [vel #, want #, stopped False, prio #, r #] near: agent Employee_Donald Martinez(off) #m r#;
  - WARN|[OrderSelectionTaskDriver] 'Employee_Kimberly Taylor': could not reach the mouth of lane #A (try #/#) - waiting, then trying again.
  - REPEATING|x# and counting: [MheTravel] 'RT_Full(Clone)' putaway: → lane #D exit: stalled # s, # m short of (#, #, #) - giving the leg up. [vel #, want #, stopped False, prio #, r #] near: agent Employee_Pamela White(off) #m r#;
  - REPEATING|x# and counting: [MheTravel] 'RT_Full(Clone)' putaway: → lane #D exit: did not arrive (status PathComplete) from (#, #, #) to (#, #, #); start on mesh: True, a static query says PathComplete, agent.CalculatePath says True/PathComplete, agent pos (#, #, #), destination (#, #, #), agent on mesh: True enabled: True.
- New this block: **1**
  - REPEATING|x# and counting: [MheTravel] PATH-WATCH 'RT_Full(Clone)' deliver: → location ##-A# anchor: PATH FLIP at (#, #, #): route # m -> # m after driving # m (+# m), heading REVERSED, straight to goal # m, steering (#, #, #). carving within # m: Rack-FullOrange# x# Pallet_#_Slot#_Tier# x# Pallet_#_Slot#_Tier# x# Pallet_#_Slot#_Tier# x# Pallet_#_Slot#_Tier# x# Pallet_#_Slot#_Tier# x# Pallet_#_Slot#_Tier# x# Pallet_#_Slot#_Tier# x# Pallet_#_Slot#_Tier# x# Pallet_#_Slot#_Tier# x# Pallet_#_Slot#_Tier# x# Pallet_#_Slot#_Tier# x# Pallet_#_Slot#_Tier# x# Pallet_#_Slot#_Tier# x# Pallet_#_Slot#_Tier# x# Pallet_#_Slot#_Tier# x# Pallet_#_Slot#_Tier# x# Pallet_#_Slot#_Tier# x# Pallet_#_Slot#_Tier# x# Pallet_#_Slot#_Tier# x# Pallet_#_Slot#_Tier# x# Pallet_#_Slot#_Tier# x# Pallet_#_Slot#_Tier# x# Pallet_#_Slot#_Tier# x# Pallet_#_Slot#_Tier# x# Pallet_#_Slot#_Tier# x#. at (#, #, #) facing # deg, in aisle: True; machines within # m: [jack # m at (#, #, #), yaw #, busy True, travelling False, holding-up-someone False]

## Bugs found (2 distinct, 2 incidents)

| Incidents | Bug |
|---|---|
| 1 | OVERLAP —  Pallet_#_Slot#_Tier# & Pallet_#_Slot#_Tier# @(#, #) |
| 1 | REPEATING — x# and counting: [MheTravel] PATH-WATCH 'RT_Full(Clone)' deliver: → location ##-A# anchor: PATH FLIP at (#, #, #): route # m -> # m after driving # m (+# m), heading REVERSED, straight to goal # m, steering (#, #, #). carving within # m: Rack-FullOrange# x# Pallet_#_Slot#_Tier# x# Pallet_#_Slot#_Tier# x# Pallet_#_Slot#_Tier# x# Pallet_#_Slot#_Tier# x# Pallet_#_Slot#_Tier# x# Pallet_#_Slot#_Tier# x# Pallet_#_Slot#_Tier# x# Pallet_#_Slot#_Tier# x# Pallet_#_Slot#_Tier# x# Pallet_#_Slot#_Tier# x# Pallet_#_Slot#_Tier# x# Pallet_#_Slot#_Tier# x# Pallet_#_Slot#_Tier# x# Pallet_#_Slot#_Tier# x# Pallet_#_Slot#_Tier# x# Pallet_#_Slot#_Tier# x# Pallet_#_Slot#_Tier# x# Pallet_#_Slot#_Tier# x# Pallet_#_Slot#_Tier# x# Pallet_#_Slot#_Tier# x# Pallet_#_Slot#_Tier# x# Pallet_#_Slot#_Tier# x# Pallet_#_Slot#_Tier# x# Pallet_#_Slot#_Tier# x# Pallet_#_Slot#_Tier# x#. at (#, #, #) facing # deg, in aisle: True; machines within # m: [jack # m at (#, #, #), yaw #, busy True, travelling False, holding-up-someone False] |

## Present when the block started (0, not in the score, but they DO count against the step 1 gate)

_Leftovers from the loaded save, seen in the first 15 game minutes. Real save/load bugs: kept out of the score so blocks stay comparable, but a save that loads with them fails the gate until they are fixed._


## First sightings (with stack traces)

- **REPEATING** (day 2): x25 and counting: [MheTravel] PATH-WATCH 'RT_Full(Clone)' deliver: → location 01-10-A1 anchor: PATH FLIP at (-15.2, 1.1, 51.9): route 4.2 m -> 3.6 m after driving 3.6 m (+3.1 m), heading REVERSED, straight to goal 3.7 m, steering (-14.3, 1.2, 48.3). carving within 7 m: Rack-FullOrange80 x39 Pallet_03_Slot1_Tier1 x7 Pallet_00_Slot0_Tier0 x12 Pallet_08_Slot4_Tier0 x1 Pallet_01_Slot0_Tier1 x11 Pallet_02_Slot1_Tier0 x10 Pallet_04_Slot4_Tier0 x3 Pallet_05_Slot2_Tier1 x3 Pallet_07_Slot7_Tier0 x2 Pallet_02_Slot2_Tier0 x3 Pallet_06_Slot5_Tier0 x1 Pallet_06_Slot6_Tier0 x2 Pallet_01_Slot1_Tier0 x2 Pallet_04_Slot2_Tier0 x2 Pallet_03_Slot3_Tier0 x4 Pallet_06_Slot3_Tier0 x1 Pallet_07_Slot5_Tier0 x1 Pallet_13_Slot6_Tier1 x1 Pallet_04_Slot3_Tier1 x1 Pallet_05_Slot5_Tier0 x1 Pallet_07_Slot3_Tier1 x1 Pallet_12_Slot6_Tier0 x1 Pallet_10_Slot9_Tier0 x1 Pallet_12_Slot10_Tier0 x1 Pallet_11_Slot5_Tier1 x1 Pallet_09_Slot8_Tier1 x1. at (-15.2, 1.1, 51.9) facing 240 deg, in aisle: True; machines within 8 m: [jack 3.5 m at (-15.8, 1.1, 48.4), yaw 180, busy True, travelling False, holding-up-someone False]
- **OVERLAP** (day 3): OVERLAP Pallet_02_Slot1_Tier0 & Pallet_04_Slot2_Tier0 @(36, 93)  <<HISTORY: d3 13:46 Receive task Assigned->Complete by WorkQueueSystem.CompleteTask | d3 14:10 Putaway task Available->Assigned by WorkQueueSystem.TryClaimSpecificTask | d3 14:14 moved (58, 80)->(-1, -1) by InventoryService.MovePallet | d3 14:49 moved (-1, -1)->(36, 92) by InventoryService.MovePallet | d3 14:49 Putaway task Assigned->Complete by WorkQueueSystem.CompleteTask | d3 14:50 Putaway task Complete->Available by ReachTruckOperator.ReleaseTaskWithBackoff>>  <<HISTORY: d3 13:58 Putaway task created (STG1E-3->) by ReceiverReceivingWorkflow.CreatePutawayTask | d3 13:58 Receive task Assigned->Complete by WorkQueueSystem.CompleteTask | d3 14:58 Putaway task Available->Assigned by WorkQueueSystem.TryClaimSpecificTask | d3 15:07 moved (82, 81)->(-1, -1) by InventoryService.MovePallet | d3 15:14 moved (-1, -1)->(36, 92) by InventoryService.MovePallet | d3 15:14 Putaway task Assigned->Complete by WorkQueueSystem.CompleteTask>>

## Bot actions (first 400)
- d1 signed recurring Contract_Starter
- d1 gave 46 item(s) a pick face
- d1 PO IG1823 Golden Grove Gourmet: 7 plt $12,550
- d1 placed parked Inbound Golden Grove Gourmet day 1 block 18 door 1
- d1 PO IG1824 Fairweather Trading Co.: 17 plt $12,224
- d1 placed parked Inbound Fairweather Trading Co. day 1 block 19 door 2
- d1 PO IG1825 Backdoor Bill's Overstock: 8 plt $7,872
- d1 placed parked Inbound Backdoor Bill's Overstock day 1 block 20 door 3
- d1 PO IG1826 Fairweather Trading Co.: 8 plt $12,577
- d1 signed bulk BULK_The Big Cheese Inc._D1_0
- d1 placed parked Inbound Fairweather Trading Co. day 1 block 21 door 4
- d1 PO IG1827 Blue Ridge Provisions: 4 plt $5,130
- d1 placed parked Inbound Blue Ridge Provisions day 1 block 23 door 1
- d1 PO IG1828 Anchor Point Foods: 21 plt $13,515
- d1 placed parked Inbound Anchor Point Foods day 1 block 24 door 5
- d1 PO IG1829 Homestead Market Co.: 6 plt $6,272
- d1 placed parked Inbound Homestead Market Co. day 1 block 26 door 1
- d1 PO IG1830 Ambrose Fine Foods: 3 plt $8,064
- d1 topped Ambrose Fine Foods up to its 240-case minimum (252 cs)
- d1 placed parked Inbound Ambrose Fine Foods day 1 block 27 door 3
- d1 PO IG1831 Bulk Basin Foods: 15 plt $6,637
- d1 placed parked Inbound Bulk Basin Foods day 1 block 28 door 4
- d1 PO IG1832 Golden Grove Gourmet: 5 plt $10,080
- d1 topped Golden Grove Gourmet up to its 240-case minimum (240 cs)
- d1 placed parked Inbound Golden Grove Gourmet day 1 block 29 door 3
- d1 PO IG1833 Coastal Cargo Exchange: 4 plt $5,040
- d1 topped Coastal Cargo Exchange up to its 240-case minimum (240 cs)
- d1 placed parked Inbound Coastal Cargo Exchange day 1 block 31 door 1
- d1 PO IG1834 Coastal Cargo Exchange: 3 plt $6,000
- d1 topped Coastal Cargo Exchange up to its 240-case minimum (240 cs)
- d1 placed parked Inbound Coastal Cargo Exchange day 1 block 32 door 2
- d1 PO IG1835 Bulk Basin Foods: 1 plt $200
- d1 placed parked Inbound Bulk Basin Foods day 1 block 33 door 3
- d1 PO IG1836 Fairweather Trading Co.: 8 plt $9,680
- d1 signed recurring Contract_HighVolume
- d1 placed parked Inbound Fairweather Trading Co. day 1 block 35 door 1
- d1 booked The Big Cheese Inc. day 2 block 4 door 1 (pallet-only, 8 pallet pick(s) / 4 reach truck(s): stock ready hour 24 + 1.5h of work)
- d1 gave 4 item(s) a pick face
- d1 PO IG1837 Fairweather Trading Co.: 6 plt $6,253
- d1 placed parked Inbound Fairweather Trading Co. day 1 block 36 door 2
- d1 PO IG1838 Bulk Basin Foods: 5 plt $2,464
- d1 placed parked Inbound Bulk Basin Foods day 1 block 37 door 3
- d1 PO IG1839 Ambrose Fine Foods: 6 plt $12,672
- d1 topped Ambrose Fine Foods up to its 240-case minimum (252 cs)
- d1 placed parked Inbound Ambrose Fine Foods day 1 block 39 door 4
- d1 PO IG1840 Homestead Market Co.: 2 plt $1,212
- d1 placed parked Inbound Homestead Market Co. day 1 block 40 door 2
- d1 PO IG1841 Coastal Cargo Exchange: 7 plt $4,536
- d1 topped Coastal Cargo Exchange up to its 240-case minimum (252 cs)
- d1 placed parked Inbound Coastal Cargo Exchange day 1 block 41 door 1
- d1 PO IG1842 Anchor Point Foods: 4 plt $2,452
- d1 placed parked Inbound Anchor Point Foods day 1 block 43 door 2
- d1 PO IG1843 Golden Grove Gourmet: 8 plt $11,520
- d1 topped Golden Grove Gourmet up to its 240-case minimum (240 cs)
- d1 placed parked Inbound Golden Grove Gourmet day 2 block 0 door 2
- d1 PO IG1844 Backdoor Bill's Overstock: 1 plt $304
- d1 placed parked Inbound Backdoor Bill's Overstock day 1 block 45 door 3
- d1 released 1 order(s): OG4430 (trailer 3.5 h away; 1.5 h work + 2 h)
- d1 PO IG1845 Blue Ridge Provisions: 2 plt $2,520
- d1 topped Blue Ridge Provisions up to its 120-case minimum (120 cs)
- d1 placed parked Inbound Blue Ridge Provisions day 2 block 0 door 1
- d2 released 2 order(s): OG2432 (trailer 7.0 h away; 5.2 h work + 2 h); OG2433 (trailer 7.0 h away; 5.4 h work + 2 h)
- d2 released 3 order(s): OG2425 (trailer 7.5 h away; 12.7 h work + 2 h); OG2426 (trailer 7.5 h away; 12.8 h work + 2 h); OG2431 (trailer 6.5 h away; 12.2 h work + 2 h)
- d2 PO IG2846 Anchor Point Foods: 1 plt $392
- d2 placed parked Inbound Anchor Point Foods day 2 block 25 door 1
- d2 signed bulk BULK_Caffeine Fiend Coffee_D2_0
- d2 PO IG2847 Backdoor Bill's Overstock: 4 plt $3,600
- d2 placed parked Inbound Backdoor Bill's Overstock day 2 block 38 door 4
- d2 PO IG2848 Anchor Point Foods: 3 plt $1,728
- d2 placed parked Inbound Anchor Point Foods day 2 block 38 door 5
- d2 PO IG2849 Fairweather Trading Co.: 7 plt $4,592
- d2 topped Fairweather Trading Co. up to its 240-case minimum (252 cs)
- d2 placed parked Inbound Fairweather Trading Co. day 2 block 40 door 3
- d2 PO IG2850 Homestead Market Co.: 3 plt $2,576
- d2 placed parked Inbound Homestead Market Co. day 2 block 40 door 5
- d2 PO IG2851 Fairweather Trading Co.: 6 plt $4,752
- d2 topped Fairweather Trading Co. up to its 240-case minimum (264 cs)
- d2 placed parked Inbound Fairweather Trading Co. day 2 block 41 door 1
- d2 PO IG2852 Blue Ridge Provisions: 3 plt $3,780
- d2 topped Blue Ridge Provisions up to its 120-case minimum (135 cs)
- d2 placed parked Inbound Blue Ridge Provisions day 2 block 41 door 4
- d2 PO IG2853 Backdoor Bill's Overstock: 2 plt $1,704
- d2 placed parked Inbound Backdoor Bill's Overstock day 2 block 42 door 2
- d2 PO IG2854 Anchor Point Foods: 11 plt $6,412
- d2 placed parked Inbound Anchor Point Foods day 3 block 0 door 1
- d2 booked Caffeine Fiend Coffee day 3 block 20 door 1 (case-pick, 1 picklist(s) / 5 selector(s), 6 pallet pick(s) / 4 reach truck(s): stock ready hour 55 + 3.0h of work)
- d2 PO IG2855 Backdoor Bill's Overstock: 1 plt $1,400
- d2 placed parked Inbound Backdoor Bill's Overstock day 2 block 44 door 2
- d2 PO IG2856 Fairweather Trading Co.: 8 plt $3,840
- d2 topped Fairweather Trading Co. up to its 240-case minimum (256 cs)
- d2 placed parked Inbound Fairweather Trading Co. day 3 block 0 door 2
- d2 PO IG2857 Golden Grove Gourmet: 5 plt $5,775
- d2 topped Golden Grove Gourmet up to its 240-case minimum (275 cs)
- d2 placed parked Inbound Golden Grove Gourmet day 3 block 0 door 3
- d2 PO IG2858 Bulk Basin Foods: 4 plt $1,296
- d2 placed parked Inbound Bulk Basin Foods day 3 block 0 door 4
- d2 PO IG2859 Anchor Point Foods: 1 plt $735
- d3 placed parked Inbound Anchor Point Foods day 3 block 1 door 5
- d3 released 1 order(s): OG3438 (trailer 4.5 h away; 3.0 h work + 2 h)
- d3 released 3 order(s): OG3427 (trailer 6.5 h away; 4.7 h work + 2 h); OG3429 (trailer 6.5 h away; 4.6 h work + 2 h); OG3435 (trailer 5.5 h away; 3.7 h work + 2 h)
- d3 signed bulk BULK_The Cracker Barrel Caravan_D3_0
- d3 released 2 order(s): OG3428 (trailer 6.0 h away; 8.0 h work + 2 h); OG3434 (trailer 5.0 h away; 7.5 h work + 2 h)
- d3 PO IG3860 Fairweather Trading Co.: 3 plt $7,098
- d3 placed parked Inbound Fairweather Trading Co. day 3 block 24 door 2
- d3 PO IG3861 Coastal Cargo Exchange: 7 plt $7,140
- d3 placed parked Inbound Coastal Cargo Exchange day 3 block 25 door 1
- d3 PO IG3862 Anchor Point Foods: 9 plt $3,276
- d3 placed parked Inbound Anchor Point Foods day 3 block 26 door 2
- d3 booked The Cracker Barrel Caravan day 4 block 4 door 1 (case-pick, 1 picklist(s) / 5 selector(s), 22 pallet pick(s) / 4 reach truck(s): stock ready hour 67 + 6.3h of work)
- d3 PO IG3863 Coastal Cargo Exchange: 4 plt $5,120
- d3 topped Coastal Cargo Exchange up to its 240-case minimum (280 cs)
- d3 placed parked Inbound Coastal Cargo Exchange day 3 block 34 door 4
- d3 PO IG3864 Golden Grove Gourmet: 6 plt $11,460
- d3 topped Golden Grove Gourmet up to its 240-case minimum (250 cs)
- d3 placed parked Inbound Golden Grove Gourmet day 3 block 35 door 5
- d3 PO IG3865 Fairweather Trading Co.: 11 plt $6,688
- d3 placed parked Inbound Fairweather Trading Co. day 3 block 37 door 4
- d3 PO IG3866 Anchor Point Foods: 8 plt $3,520
- d3 placed parked Inbound Anchor Point Foods day 3 block 39 door 5
- d3 PO IG3867 Backdoor Bill's Overstock: 3 plt $1,952
- d3 placed parked Inbound Backdoor Bill's Overstock day 3 block 41 door 2
- d3 PO IG3868 Bulk Basin Foods: 5 plt $2,315
- d3 placed parked Inbound Bulk Basin Foods day 3 block 42 door 1
- d3 PO IG3869 Homestead Market Co.: 4 plt $4,606
- d3 placed parked Inbound Homestead Market Co. day 3 block 42 door 3
- d3 released 1 order(s): OG5442 (trailer 4.5 h away; 2.6 h work + 2 h)
