# Playtest block 2 — days 4–7

## Score: **69.3 (+20.5)** / 100

| Component | Weight | This block |
|---|---|---|
| On-time (out 63% over 68 plt, 10 shipped, 4 fined | in 100%, 18 of 18 POs at a door on time) | 10% | 81.6 (+40.2) |
| Fill rate | 10% | 86.7 (-6.2) |
| Throughput (68 plt vs target 36) | 10% | 100.0 (0.0) |
| Revenue ($155,301) | not scored | 100.0 (0.0) |
| Net Profit (+92,077) | 10% | 100.0 (0.0) |
| Cash health (floor $15,000) | 0% | 100.0 (0.0) |
| Reliability (bugs) | 50% | 54.5 (+23.8) |
| Reputation (164 to 165) | 10% | 51.7 (+51.7) |

Orders shipped **10**, late/fined **4**, pallets shipped **68**. Cash $147,650 → $244,385 (+96,735). Stock at cost $62,109 → $57,451 (offsets stock bought in Net Profit).
Bot did: 1 contracts signed, 19 dock bookings, 9 orders released, 18 POs, 0 rush POs.

## Where the money went

Income **$155,301**. Expenses **$58,566** (stock bought shows as Inventory). Loan principal repaid **$0** (debt, not an expense).

| Income | $ |
|---|---|
| Case Pick | 150,892 |
| Handling | 4,409 |

| Expense | $ |
|---|---|
| Inventory | 43,450 |
| Fines | 6,010 |
| Wages | 3,456 |
| Maintenance | 3,060 |
| Groundskeeping | 1,138 |
| Lease / Mortgage | 948 |
| Transportation | 396 |
| Pallet Lease and Repair | 72 |
| Loss Prevention | 36 |

## Late orders - state when it came due
- 2 x loaded but the truck had not left
- 1 x still being picked

- day 4: OG4050 (Sneaky Pete's Seafood) was loaded but the truck had not left. Fined $161. Lines 6, 41 cs, released=True.
- day 5: OG4068 (Honest Harvest Rice) was still being picked (236/763 cs). Fined $3,815. Lines 3, 763 cs, released=True.
- day 5: OG5058 (Sneaky Pete's Seafood) was loaded but the truck had not left. Fined $2,034. Lines 22, 454 cs, released=True.

## Change since last block
- Fixed / no longer seen: **8**
  - DOOR-DEADLOCK|OG# is Staged but door #'s truck has waited # min with no one loading it. | lane #B: [#: own/Staged/y#, own/Staged/y#] [#: own/Staged/y#, own/Staged/y#] [#: own/Staged/y#, own/Staged/y#] [#: own/Staged/y#, own/Staged/y#] [#: own/Staged/y#, own/Staged/y#] lane #C: [#: own/Staged/y#, own/Staged/y#] [#: own/Staged/y#, own/Staged/y#] [#: own/Staged/y#, own/Staged/y#] lane #A: [#: own/Staged/y#] 
  - REPEATING|x# and counting: [OrderService] Order OG#: # pallet pick(s) of # had been lost (cancelled) while the order still needed them - filed replacement(s).
  - REPEATING|x# and counting: [OrderService] Order OG#: # pallet pick(s) had no stock anywhere - cut from the order, not billed. The trailer can leave with what is aboard.
  - REPEATING|x# and counting: [MheTravel] 'PltJack_FULL(Clone)' battery trip: stalled # s, # m short of (#, #, #) - giving the leg up. [vel #, want #, stopped False, prio #, r #] near: nothing
  - REPEATING|x# and counting: [MheTravel] 'PltJack_FULL(Clone)' battery trip: did not arrive (status PathComplete) from (#, #, #) to (#, #, #); start on mesh: True, a static query says PathComplete, agent.CalculatePath says True/PathComplete, agent pos (#, #, #), destination (#, #, #), agent on mesh: True enabled: True.
  - WARN|[OrderSelectionTaskDriver] 'Employee_Alice Beard': could not reach the mouth of lane #D (try #/#) - waiting, then trying again.
  - WARN|[OrderSelectionTaskDriver] Pallet jack still listed 'Employee_Evelyn Garcia' as its operator though nobody is on it or running it - clearing the stale link.
  - WARN|[OrderSelectionTaskDriver] 'Employee_Evelyn Garcia': could not reach the mouth of lane #B (try #/#) - waiting, then trying again.
- New this block: **1**
  - WARN|[AiNavigation] Employee_Jonathan King cannot reach task position at (#, #, #) (path invalid) — abandoning the walk and handing the task back.

## Bugs found (4 distinct, 5 incidents)

| Incidents | Bug |
|---|---|
| 1 | DOOR-DEADLOCK — OG# is Loading but door #'s truck has waited # min with no one loading it.  —  lane #A: lane #B:  |
| 1 | OVERLAP —  A Chep & A Chep @(#, #) |
| 2 | WARN — [OrderSelectionTaskDriver] 'Employee_Jonathan King': could not reach the mouth of lane #A (try #/#) - waiting, then trying again. |
| 1 | WARN — [AiNavigation] Employee_Jonathan King cannot reach task position at (#, #, #) (path invalid) — abandoning the walk and handing the task back. |

## First sightings (with stack traces)

- **OVERLAP** (day 4): OVERLAP A Chep & A Chep @(19, 86)  <<HISTORY: d4 00:00 restored from save at (20, 86) 44x564219 by InventoryService.RegisterPalletDirect | d4 00:00 moved (20, 86)->(19, 86) by InventoryService.MovePallet>>  <<HISTORY: d4 00:00 restored from save at (19, 86) 36x189432 by InventoryService.RegisterPalletDirect>>
- **WARN** (day 4): [AiNavigation] Employee_Jonathan King cannot reach task position at (-19.59, 1.11, 54.09) (path invalid) — abandoning the walk and handing the task back.
- **DOOR-DEADLOCK** (day 4): OG6056 is Loading but door 1's truck has waited 90 min with no one loading it. | lane 1A: lane 1B: 
- **WARN** (day 4): [OrderSelectionTaskDriver] 'Employee_Jonathan King': could not reach the mouth of lane 1A (try 1/4) - waiting, then trying again.

## Bot actions (first 400)
- d4 gave 7 item(s) a pick face (6 more have no free pick slot)
- d4 PO IG4819 Bulk Basin Foods: 1 plt $576
- d4 placed parked Inbound Bulk Basin Foods day 4 block 2 door 1
- d4 6 item(s) need a pick face but no free pick slot fits
- d4 PO IG4820 Blue Ridge Provisions: 4 plt $5,041
- d4 placed parked Inbound Blue Ridge Provisions day 4 block 3 door 1
- d4 PO IG4821 Homestead Market Co.: 1 plt $540
- d4 placed parked Inbound Homestead Market Co. day 4 block 4 door 2
- d4 PO IG4822 Anchor Point Foods: 1 plt $816
- d4 placed parked Inbound Anchor Point Foods day 4 block 5 door 2
- d4 PO IG4823 Homestead Market Co.: 1 plt $576
- d4 placed parked Inbound Homestead Market Co. day 4 block 8 door 1
- d4 6 item(s) need a pick face but no free pick slot fits
- d4 released 1 order(s): OG4055 (trailer 7.0 h away; 5.2 h work + 2 h)
- d4 6 item(s) need a pick face but no free pick slot fits
- d4 released 2 order(s): OG4050 (trailer 6.0 h away; 6.5 h work + 2 h); OG4051 (trailer 6.0 h away; 7.0 h work + 2 h)
- d4 6 item(s) need a pick face but no free pick slot fits
- d4 signed bulk BULK_Honest Harvest Rice_D4_0
- d4 PO IG4824 Bulk Basin Foods: 7 plt $4,900
- d4 placed parked Inbound Bulk Basin Foods day 4 block 43 door 1
- d4 PO IG4825 Homestead Market Co.: 3 plt $1,872
- d4 placed parked Inbound Homestead Market Co. day 4 block 43 door 2
- d4 PO IG4826 Blue Ridge Provisions: 7 plt $10,199
- d4 placed parked Inbound Blue Ridge Provisions day 5 block 0 door 1
- d4 6 item(s) need a pick face but no free pick slot fits
- d4 booked Honest Harvest Rice day 5 block 8 door 1 (case-pick, 1 picklist(s) / 4 selector(s), 16 pallet pick(s) / 2 reach truck(s): stock ready hour 95 + 4.2h of work)
- d4 released 1 order(s): OG4068 (trailer 5.0 h away; 4.2 h work + 2 h)
- d5 PO IG5827 Bulk Basin Foods: 3 plt $1,540
- d5 placed parked Inbound Bulk Basin Foods day 5 block 2 door 2
- d5 6 item(s) need a pick face but no free pick slot fits
- d5 6 item(s) need a pick face but no free pick slot fits
- d5 released 1 order(s): OG5057 (trailer 5.0 h away; 3.5 h work + 2 h)
- d5 released 1 order(s): OG5058 (trailer 5.5 h away; 7.7 h work + 2 h)
- d5 6 item(s) need a pick face but no free pick slot fits
- d5 PO IG5828 Bulk Basin Foods: 2 plt $1,112
- d5 placed parked Inbound Bulk Basin Foods day 5 block 34 door 2
- d5 PO IG5829 Backdoor Bill's Overstock: 1 plt $288
- d5 placed parked Inbound Backdoor Bill's Overstock day 5 block 36 door 2
- d5 PO IG5830 Homestead Market Co.: 1 plt $576
- d5 placed parked Inbound Homestead Market Co. day 5 block 37 door 2
- d5 6 item(s) need a pick face but no free pick slot fits
- d6 6 item(s) need a pick face but no free pick slot fits
- d6 PO IG6831 Blue Ridge Provisions: 6 plt $5,920
- d6 placed parked Inbound Blue Ridge Provisions day 6 block 2 door 1
- d6 PO IG6832 Bulk Basin Foods: 2 plt $264
- d6 placed parked Inbound Bulk Basin Foods day 6 block 3 door 2
- d6 6 item(s) need a pick face but no free pick slot fits
- d6 released 1 order(s): OG6069 (trailer 8.0 h away; 6.3 h work + 2 h)
- d6 released 2 order(s): OG6070 (trailer 6.5 h away; 8.2 h work + 2 h); OG6071 (trailer 6.5 h away; 8.2 h work + 2 h)
- d6 6 item(s) need a pick face but no free pick slot fits
- d6 6 item(s) need a pick face but no free pick slot fits
- d6 PO IG6833 Bulk Basin Foods: 1 plt $672
- d6 placed parked Inbound Bulk Basin Foods day 6 block 34 door 2
- d6 PO IG6834 Blue Ridge Provisions: 4 plt $6,119
- d6 placed parked Inbound Blue Ridge Provisions day 6 block 36 door 2
- d6 PO IG6835 Bulk Basin Foods: 2 plt $1,248
- d6 placed parked Inbound Bulk Basin Foods day 6 block 39 door 2
- d6 PO IG6836 Homestead Market Co.: 2 plt $1,191
- d6 placed parked Inbound Homestead Market Co. day 6 block 40 door 1
- d6 6 item(s) need a pick face but no free pick slot fits
