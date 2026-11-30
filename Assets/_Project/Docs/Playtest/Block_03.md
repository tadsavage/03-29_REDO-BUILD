# Playtest block 3 — days 4–7

## Score: **62.2 (-7.0)** / 100

| Component | Weight | This block |
|---|---|---|
| On-time (out 49% over 46 plt, 8 shipped, 5 fined | in 93%, 14 of 15 POs at a door on time) | 10% | 71.0 (-10.6) |
| Fill rate | 10% | 90.4 (+3.7) |
| Throughput (46 plt vs target 36) | 10% | 100.0 (0.0) |
| Revenue ($115,081) | not scored | 100.0 (0.0) |
| Net Profit (+60,245) | 10% | 100.0 (0.0) |
| Cash health (floor $15,000) | 0% | 100.0 (0.0) |
| Reliability (bugs) | 50% | 52.2 (-2.4) |
| Reputation (164 to 134) | 10% | 0.0 (-51.7) |

Orders shipped **8**, late/fined **5**, pallets shipped **46**. Cash $147,650 → $224,704 (+77,054). Stock at cost $62,109 → $45,300 (offsets stock bought in Net Profit).
Bot did: 1 contracts signed, 16 dock bookings, 6 orders released, 15 POs, 0 rush POs.

## Where the money went

Income **$115,081**. Expenses **$38,027** (stock bought shows as Inventory). Loan principal repaid **$0** (debt, not an expense).

| Income | $ |
|---|---|
| Case Pick | 111,255 |
| Handling | 3,826 |

| Expense | $ |
|---|---|
| Inventory | 23,157 |
| Fines | 5,764 |
| Wages | 3,456 |
| Maintenance | 3,060 |
| Groundskeeping | 1,138 |
| Lease / Mortgage | 948 |
| Transportation | 396 |
| Pallet Lease and Repair | 72 |
| Loss Prevention | 36 |

## Late orders - state when it came due
- 1 x inbound PO got a door late
- 1 x loaded but the truck had not left
- 1 x never released
- 1 x still loading
- 1 x still being picked

- day 4: IG4844: inbound PO got a door late (30 min past its due time).
- day 5: OG5058 (Sneaky Pete's Seafood) was loaded but the truck had not left. Fined $2,034. Lines 22, 454 cs, released=True.
- day 6: OG5077 (Crunch-Time Cereals) was never released to the floor. Fined $1,404. Lines 1, 106 cs, released=False.
- day 6: OG6079 (Barnacle Bill's Bait & Bite) was still loading when it came due. Fined $230. Lines 7, 44 cs, released=True.
- day 6: OG6080 (Barnacle Bill's Bait & Bite) was still being picked (353/458 cs). Fined $2,096. Lines 50, 458 cs, released=True.

## Change since last block
- Fixed / no longer seen: **2**
  - DOOR-DEADLOCK|OG# is Loading but door #'s truck has waited # min with no one loading it. | lane #A: lane #B: 
  - WARN|[AiNavigation] Employee_Jonathan King cannot reach task position at (#, #, #) (path invalid) — abandoning the walk and handing the task back.
- New this block: **3**
  - DOOR-DEADLOCK|OG# is Loading but door #'s truck has waited # min with no one loading it. | lane #B: 
  - WARN|[InventoryService] Lane #A claim by pallet jack PltJack_FULL(Clone) (WorkerNew, staging) was held for over #s - treating it as leaked.
  - WARN|[OrderSelectionTaskDriver] 'Employee_Jonathan King': could not reach bay ## after # tries with nothing picked - leaving the jack and handing the task back.

## Bugs found (5 distinct, 6 incidents)

| Incidents | Bug |
|---|---|
| 1 | DOOR-DEADLOCK — OG# is Loading but door #'s truck has waited # min with no one loading it.  —  lane #B:  |
| 1 | OVERLAP —  A Chep & A Chep @(#, #) |
| 2 | WARN — [OrderSelectionTaskDriver] 'Employee_Jonathan King': could not reach the mouth of lane #A (try #/#) - waiting, then trying again. |
| 1 | WARN — [InventoryService] Lane #A claim by pallet jack PltJack_FULL(Clone) (WorkerNew, staging) was held for over #s - treating it as leaked. |
| 1 | WARN — [OrderSelectionTaskDriver] 'Employee_Jonathan King': could not reach bay ## after # tries with nothing picked - leaving the jack and handing the task back. |

## First sightings (with stack traces)

- **OVERLAP** (day 4): OVERLAP A Chep & A Chep @(19, 86)  <<HISTORY: d4 00:00 restored from save at (20, 86) 44x564219 by InventoryService.RegisterPalletDirect | d4 00:00 moved (20, 86)->(19, 86) by InventoryService.MovePallet>>  <<HISTORY: d4 00:00 restored from save at (19, 86) 36x189432 by InventoryService.RegisterPalletDirect>>
- **WARN** (day 4): [OrderSelectionTaskDriver] 'Employee_Jonathan King': could not reach the mouth of lane 2A (try 1/4) - waiting, then trying again.
- **WARN** (day 4): [InventoryService] Lane 2A claim by pallet jack PltJack_FULL(Clone) (WorkerNew, staging) was held for over 120s - treating it as leaked.
- **WARN** (day 6): [OrderSelectionTaskDriver] 'Employee_Jonathan King': could not reach bay 01-04 after 5 tries with nothing picked - leaving the jack and handing the task back.
- **DOOR-DEADLOCK** (day 6): OG6079 is Loading but door 2's truck has waited 90 min with no one loading it. | lane 2B: 

## Bot actions (first 400)
- d4 gave 7 item(s) a pick face (6 more have no free pick slot)
- d4 PO IG4837 Bulk Basin Foods: 1 plt $576
- d4 placed parked Inbound Bulk Basin Foods day 4 block 2 door 1
- d4 6 item(s) need a pick face but no free pick slot fits
- d4 PO IG4838 Blue Ridge Provisions: 4 plt $5,041
- d4 placed parked Inbound Blue Ridge Provisions day 4 block 3 door 1
- d4 PO IG4839 Homestead Market Co.: 1 plt $540
- d4 placed parked Inbound Homestead Market Co. day 4 block 4 door 2
- d4 PO IG4840 Anchor Point Foods: 1 plt $816
- d4 placed parked Inbound Anchor Point Foods day 4 block 5 door 2
- d4 PO IG4841 Homestead Market Co.: 1 plt $576
- d4 placed parked Inbound Homestead Market Co. day 4 block 8 door 1
- d4 6 item(s) need a pick face but no free pick slot fits
- d4 released 1 order(s): OG4055 (trailer 6.5 h away; 4.7 h work + 2 h)
- d4 6 item(s) need a pick face but no free pick slot fits
- d4 released 2 order(s): OG4050 (trailer 5.5 h away; 6.3 h work + 2 h); OG4051 (trailer 5.5 h away; 6.8 h work + 2 h)
- d4 PO IG4842 Anchor Point Foods: 1 plt $504
- d4 placed parked Inbound Anchor Point Foods day 4 block 28 door 1
- d4 PO IG4843 Bulk Basin Foods: 1 plt $700
- d4 placed parked Inbound Bulk Basin Foods day 4 block 29 door 1
- d4 PO IG4844 Anchor Point Foods: 1 plt $440
- d4 placed parked Inbound Anchor Point Foods day 4 block 31 door 1
- d4 signed bulk BULK_Crunch-Time Cereals_D4_0
- d4 6 item(s) need a pick face but no free pick slot fits
- d4 6 item(s) need a pick face but no free pick slot fits
- d5 PO IG5845 Blue Ridge Provisions: 2 plt $4,052
- d5 placed parked Inbound Blue Ridge Provisions day 5 block 2 door 1
- d5 PO IG5846 Anchor Point Foods: 1 plt $704
- d5 placed parked Inbound Anchor Point Foods day 5 block 3 door 2
- d5 6 item(s) need a pick face but no free pick slot fits
- d5 6 item(s) need a pick face but no free pick slot fits
- d5 6 item(s) need a pick face but no free pick slot fits
- d5 6 item(s) need a pick face but no free pick slot fits
- d5 6 item(s) need a pick face but no free pick slot fits
- d6 6 item(s) need a pick face but no free pick slot fits
- d6 released 1 order(s): OG6080 (trailer 7.5 h away; 5.9 h work + 2 h)
- d6 released 2 order(s): OG6078 (trailer 7.5 h away; 8.0 h work + 2 h); OG6079 (trailer 6.5 h away; 7.9 h work + 2 h)
- d6 6 item(s) need a pick face but no free pick slot fits
- d6 6 item(s) need a pick face but no free pick slot fits
- d6 PO IG6847 Blue Ridge Provisions: 3 plt $5,783
- d6 placed parked Inbound Blue Ridge Provisions day 6 block 35 door 1
- d6 PO IG6848 Bulk Basin Foods: 2 plt $680
- d6 placed parked Inbound Bulk Basin Foods day 6 block 37 door 1
- d6 PO IG6849 Anchor Point Foods: 3 plt $1,608
- d6 placed parked Inbound Anchor Point Foods day 6 block 39 door 1
- d6 PO IG6850 Homestead Market Co.: 1 plt $513
- d6 placed parked Inbound Homestead Market Co. day 6 block 39 door 2
- d6 PO IG6851 Bulk Basin Foods: 1 plt $624
- d6 placed parked Inbound Bulk Basin Foods day 6 block 40 door 2
- d6 6 item(s) need a pick face but no free pick slot fits
- d6 booked Barnacle Bill's Bait & Bite day 7 block 0 door 1 (ship-short: stock ready hour 142 + 1.5h of work)
