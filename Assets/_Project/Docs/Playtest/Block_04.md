# Playtest block 4 — days 4–7

## Score: **76.2 (+13.9)** / 100

| Component | Weight | This block |
|---|---|---|
| On-time (out 83% over 70 plt, 8 shipped, 3 fined | in 100%, 20 of 20 POs at a door on time) | 10% | 91.7 (+20.8) |
| Fill rate | 10% | 81.9 (-8.6) |
| Throughput (62 plt vs target 36) | 10% | 100.0 (0.0) |
| Revenue ($184,034) | not scored | 100.0 (0.0) |
| Net Profit (+109,206) | 10% | 100.0 (0.0) |
| Cash health (floor $15,000) | 0% | 100.0 (0.0) |
| Reliability (bugs) | 50% | 70.6 (+18.4) |
| Reputation (164 to 155) | 10% | 35.0 (+35.0) |

Orders shipped **8**, late/fined **3**, pallets shipped **62**. Cash $147,650 → $273,971 (+126,321). Stock at cost $62,109 → $44,994 (offsets stock bought in Net Profit).
Bot did: 1 contracts signed, 20 dock bookings, 8 orders released, 20 POs, 0 rush POs.

## Where the money went

Income **$184,034**. Expenses **$57,713** (stock bought shows as Inventory). Loan principal repaid **$0** (debt, not an expense).

| Income | $ |
|---|---|
| Case Pick | 178,136 |
| Handling | 5,898 |

| Expense | $ |
|---|---|
| Inventory | 43,606 |
| Fines | 5,001 |
| Wages | 3,456 |
| Maintenance | 3,060 |
| Groundskeeping | 1,138 |
| Lease / Mortgage | 948 |
| Transportation | 396 |
| Pallet Lease and Repair | 72 |
| Loss Prevention | 36 |

## Late orders - state when it came due
- 1 x still loading
- 1 x never released

- day 7: OG6089 (Barnacle Bill's Bait & Bite) was still loading when it came due. Fined $2,141. Lines 50, 457 cs, released=True.
- day 7: OG6086 (Caffeine Fiend Coffee) was never released to the floor. Fined $2,860. Lines 2, 329 cs, released=False.

## Change since last block
- Fixed / no longer seen: **3**
  - DOOR-DEADLOCK|OG# is Loading but door #'s truck has waited # min with no one loading it. | lane #B: 
  - OVERLAP| A Chep & A Chep @(#, #)
  - WARN|[OrderSelectionTaskDriver] 'Employee_Jonathan King': could not reach bay ## after # tries with nothing picked - leaving the jack and handing the task back.
- New this block: **3**
  - WARN|[OrderSelectionTaskDriver] 'Employee_Alice Beard': could not reach the mouth of lane #A (try #/#) - waiting, then trying again.
  - WARN|[InventoryService] Lane #C claim by pallet jack PltJack_FULL(Clone) (WorkerNew, staging) was held for over #s - treating it as leaked.
  - WARN|[OrderSelectionTaskDriver] 'Employee_Jonathan King': could not reach the mouth of lane #C (try #/#) - waiting, then trying again.

## Bugs found (5 distinct, 5 incidents)

| Incidents | Bug |
|---|---|
| 1 | WARN — [OrderSelectionTaskDriver] 'Employee_Jonathan King': could not reach the mouth of lane #A (try #/#) - waiting, then trying again. |
| 1 | WARN — [OrderSelectionTaskDriver] 'Employee_Alice Beard': could not reach the mouth of lane #A (try #/#) - waiting, then trying again. |
| 1 | WARN — [InventoryService] Lane #C claim by pallet jack PltJack_FULL(Clone) (WorkerNew, staging) was held for over #s - treating it as leaked. |
| 1 | WARN — [InventoryService] Lane #A claim by pallet jack PltJack_FULL(Clone) (WorkerNew, staging) was held for over #s - treating it as leaked. |
| 1 | WARN — [OrderSelectionTaskDriver] 'Employee_Jonathan King': could not reach the mouth of lane #C (try #/#) - waiting, then trying again. |

## Present when the block started (1, NOT scored)

_Leftovers from the loaded save, seen in the first 15 game minutes. Real save/load problems, but not the warehouse failing during this block._

- OVERLAP: OVERLAP A Chep & A Chep @(19, 86)  <<HISTORY: d4 00:00 restored from save at (19, 86) 36x189432 by InventoryService.RegisterPalletDirect>>  <<HISTORY: d4 00:00 restored from save at (20, 86) 44x564219 by InventoryService.RegisterPalletDirect | d4 00:00 moved (20, 86)->(19, 86) by InventoryService.MovePallet>>

## First sightings (with stack traces)

- **WARN** (day 4): [OrderSelectionTaskDriver] 'Employee_Jonathan King': could not reach the mouth of lane 2A (try 1/4) - waiting, then trying again.
- **WARN** (day 4): [OrderSelectionTaskDriver] 'Employee_Alice Beard': could not reach the mouth of lane 1A (try 1/4) - waiting, then trying again.
- **WARN** (day 6): [InventoryService] Lane 2C claim by pallet jack PltJack_FULL(Clone) (WorkerNew, staging) was held for over 120s - treating it as leaked.
- **WARN** (day 6): [InventoryService] Lane 2A claim by pallet jack PltJack_FULL(Clone) (WorkerNew, staging) was held for over 120s - treating it as leaked.
- **WARN** (day 6): [OrderSelectionTaskDriver] 'Employee_Jonathan King': could not reach the mouth of lane 2C (try 1/4) - waiting, then trying again.

## Bot actions (first 400)
- d4 gave 7 item(s) a pick face (6 more have no free pick slot)
- d4 PO IG4857 Bulk Basin Foods: 1 plt $576
- d4 placed parked Inbound Bulk Basin Foods day 4 block 2 door 1
- d4 6 item(s) need a pick face but no free pick slot fits
- d4 PO IG4858 Blue Ridge Provisions: 4 plt $5,041
- d4 placed parked Inbound Blue Ridge Provisions day 4 block 3 door 1
- d4 PO IG4859 Homestead Market Co.: 1 plt $540
- d4 placed parked Inbound Homestead Market Co. day 4 block 4 door 2
- d4 PO IG4860 Anchor Point Foods: 1 plt $816
- d4 placed parked Inbound Anchor Point Foods day 4 block 5 door 2
- d4 PO IG4861 Homestead Market Co.: 1 plt $576
- d4 placed parked Inbound Homestead Market Co. day 4 block 7 door 1
- d4 6 item(s) need a pick face but no free pick slot fits
- d4 6 item(s) need a pick face but no free pick slot fits
- d4 released 1 order(s): OG4055 (trailer 6.0 h away; 4.4 h work + 2 h)
- d4 released 2 order(s): OG4050 (trailer 5.0 h away; 6.0 h work + 2 h); OG4051 (trailer 5.0 h away; 6.4 h work + 2 h)
- d4 PO IG4862 Homestead Market Co.: 1 plt $1,920
- d4 placed parked Inbound Homestead Market Co. day 4 block 30 door 1
- d4 signed bulk BULK_Caffeine Fiend Coffee_D4_0
- d4 PO IG4863 Blue Ridge Provisions: 4 plt $5,040
- d4 placed parked Inbound Blue Ridge Provisions day 4 block 43 door 1
- d4 6 item(s) need a pick face but no free pick slot fits
- d4 PO IG4864 Homestead Market Co.: 2 plt $2,960
- d4 placed parked Inbound Homestead Market Co. day 4 block 43 door 2
- d4 PO IG4865 Blue Ridge Provisions: 3 plt $6,978
- d4 placed parked Inbound Blue Ridge Provisions day 4 block 45 door 2
- d4 PO IG4866 Bulk Basin Foods: 1 plt $700
- d4 placed parked Inbound Bulk Basin Foods day 4 block 46 door 1
- d4 6 item(s) need a pick face but no free pick slot fits
- d5 PO IG5867 Anchor Point Foods: 4 plt $2,148
- d5 placed parked Inbound Anchor Point Foods day 5 block 2 door 1
- d5 PO IG5868 Bulk Basin Foods: 1 plt $672
- d5 placed parked Inbound Bulk Basin Foods day 5 block 3 door 2
- d5 PO IG5869 Homestead Market Co.: 1 plt $1,672
- d5 placed parked Inbound Homestead Market Co. day 5 block 4 door 2
- d5 6 item(s) need a pick face but no free pick slot fits
- d5 6 item(s) need a pick face but no free pick slot fits
- d5 released 1 order(s): OG5057 (trailer 5.0 h away; 3.2 h work + 2 h)
- d5 released 1 order(s): OG5058 (trailer 5.5 h away; 6.9 h work + 2 h)
- d5 PO IG5870 Blue Ridge Provisions: 2 plt $3,628
- d5 placed parked Inbound Blue Ridge Provisions day 5 block 26 door 1
- d5 6 item(s) need a pick face but no free pick slot fits
- d5 6 item(s) need a pick face but no free pick slot fits
- d6 6 item(s) need a pick face but no free pick slot fits
- d6 6 item(s) need a pick face but no free pick slot fits
- d6 released 1 order(s): OG6087 (trailer 7.0 h away; 5.1 h work + 2 h)
- d6 6 item(s) need a pick face but no free pick slot fits
- d6 released 2 order(s): OG6088 (trailer 5.5 h away; 6.9 h work + 2 h); OG6089 (trailer 9.0 h away; 9.4 h work + 2 h)
- d6 PO IG6871 Anchor Point Foods: 1 plt $468
- d6 placed parked Inbound Anchor Point Foods day 6 block 27 door 1
- d6 6 item(s) need a pick face but no free pick slot fits
- d6 PO IG6872 Blue Ridge Provisions: 4 plt $3,836
- d6 placed parked Inbound Blue Ridge Provisions day 6 block 41 door 1
- d6 PO IG6873 Anchor Point Foods: 3 plt $1,648
- d6 placed parked Inbound Anchor Point Foods day 6 block 44 door 1
- d6 PO IG6874 Bulk Basin Foods: 3 plt $1,176
- d6 placed parked Inbound Bulk Basin Foods day 6 block 45 door 2
- d6 PO IG6875 Homestead Market Co.: 3 plt $2,939
- d6 placed parked Inbound Homestead Market Co. day 6 block 46 door 1
- d6 6 item(s) need a pick face but no free pick slot fits
- d6 PO IG6876 Backdoor Bill's Overstock: 1 plt $272
- d6 placed parked Inbound Backdoor Bill's Overstock day 6 block 47 door 2
