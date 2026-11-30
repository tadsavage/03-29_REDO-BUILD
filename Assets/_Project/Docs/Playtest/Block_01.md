# Playtest block 1 — days 4–7

## Score: **48.8** / 100

| Component | Weight | This block |
|---|---|---|
| On-time (out 28% over 82 plt, 8 shipped, 9 fined | in 55%, 18 of 33 POs at a door on time) | 10% | 41.4 |
| Fill rate | 10% | 92.9 |
| Throughput (63 plt vs target 36) | 10% | 100.0 |
| Revenue ($142,835) | not scored | 100.0 |
| Net Profit (+27,718) | 10% | 100.0 |
| Cash health (floor $15,000) | 0% | 100.0 |
| Reliability (bugs) | 50% | 30.8 |
| Reputation (164 to 57) | 10% | 0.0 |

Orders shipped **8**, late/fined **9**, pallets shipped **63**. Cash $147,650 → $178,635 (+30,985). Stock at cost $62,109 → $58,842 (offsets stock bought in Net Profit).
Bot did: 1 contracts signed, 42 dock bookings, 9 orders released, 35 POs, 0 rush POs.

## Where the money went

Income **$142,835**. Expenses **$111,850** (stock bought shows as Inventory). Loan principal repaid **$0** (debt, not an expense).

| Income | $ |
|---|---|
| Case Pick | 139,208 |
| Handling | 3,627 |

| Expense | $ |
|---|---|
| Inventory | 87,013 |
| Fines | 15,731 |
| Wages | 3,456 |
| Maintenance | 3,060 |
| Groundskeeping | 1,138 |
| Lease / Mortgage | 948 |
| Transportation | 396 |
| Pallet Lease and Repair | 72 |
| Loss Prevention | 36 |

## Late orders - state when it came due
- 6 x loaded but the truck had not left
- 2 x inbound PO got a door late
- 1 x still being picked
- 1 x staged but no trailer loaded it

- day 4: OG4050 (Sneaky Pete's Seafood) was loaded but the truck had not left. Fined $161. Lines 6, 41 cs, released=True.
- day 4: OG4051 (Sneaky Pete's Seafood) was loaded but the truck had not left. Fined $183. Lines 8, 51 cs, released=True.
- day 4: OG4055 (Barnacle Bill's Bait & Bite) was still being picked (558/631 cs). Fined $2,645. Lines 28, 631 cs, released=True.
- day 5: OG5057 (Barnacle Bill's Bait & Bite) was loaded but the truck had not left. Fined $337. Lines 13, 95 cs, released=True.
- day 5: OG5058 (Sneaky Pete's Seafood) was loaded but the truck had not left. Fined $2,034. Lines 22, 454 cs, released=True.
- day 6: OG5059 (The Daily Grind Tofu) was staged but no trailer loaded it (door 2). Fined $6,122. Lines 3, 616 cs, released=True.
- day 6: IG6802: inbound PO got a door late (142 min past its due time).
- day 6: IG6804: inbound PO got a door late (22 min past its due time).
- day 6: OG6061 (Barnacle Bill's Bait & Bite) was loaded but the truck had not left. Fined $2,178. Lines 50, 463 cs, released=True.
- day 6: OG6062 (Barnacle Bill's Bait & Bite) was loaded but the truck had not left. Fined $2,071. Lines 19, 406 cs, released=True.

## Bugs found (11 distinct, 12 incidents)

| Incidents | Bug |
|---|---|
| 2 | DOOR-DEADLOCK — OG# is Staged but door #'s truck has waited # min with no one loading it.  —  lane #B: [#: own/Staged/y#, own/Staged/y#] [#: own/Staged/y#, own/Staged/y#] [#: own/Staged/y#, own/Staged/y#] [#: own/Staged/y#, own/Staged/y#] [#: own/Staged/y#, own/Staged/y#] lane #C: [#: own/Staged/y#, own/Staged/y#] [#: own/Staged/y#, own/Staged/y#] [#: own/Staged/y#, own/Staged/y#] lane #A: [#: own/Staged/y#]  |
| 1 | DOOR-DEADLOCK — OG# is Loading but door #'s truck has waited # min with no one loading it.  —  lane #A: lane #B:  |
| 1 | OVERLAP —  A Chep & A Chep @(#, #) |
| 1 | REPEATING — x# and counting: [OrderService] Order OG#: # pallet pick(s) of # had been lost (cancelled) while the order still needed them - filed replacement(s). |
| 1 | REPEATING — x# and counting: [OrderService] Order OG#: # pallet pick(s) had no stock anywhere - cut from the order, not billed. The trailer can leave with what is aboard. |
| 1 | REPEATING — x# and counting: [MheTravel] 'PltJack_FULL(Clone)' battery trip: stalled # s, # m short of (#, #, #) - giving the leg up. [vel #, want #, stopped False, prio #, r #] near: nothing |
| 1 | REPEATING — x# and counting: [MheTravel] 'PltJack_FULL(Clone)' battery trip: did not arrive (status PathComplete) from (#, #, #) to (#, #, #); start on mesh: True, a static query says PathComplete, agent.CalculatePath says True/PathComplete, agent pos (#, #, #), destination (#, #, #), agent on mesh: True enabled: True. |
| 1 | WARN — [OrderSelectionTaskDriver] 'Employee_Jonathan King': could not reach the mouth of lane #A (try #/#) - waiting, then trying again. |
| 1 | WARN — [OrderSelectionTaskDriver] 'Employee_Alice Beard': could not reach the mouth of lane #D (try #/#) - waiting, then trying again. |
| 1 | WARN — [OrderSelectionTaskDriver] Pallet jack still listed 'Employee_Evelyn Garcia' as its operator though nobody is on it or running it - clearing the stale link. |
| 1 | WARN — [OrderSelectionTaskDriver] 'Employee_Evelyn Garcia': could not reach the mouth of lane #B (try #/#) - waiting, then trying again. |

## First sightings (with stack traces)

- **OVERLAP** (day 4): OVERLAP A Chep & A Chep @(19, 86)  <<HISTORY: d4 00:00 restored from save at (19, 86) 36x189432 by InventoryService.RegisterPalletDirect>>  <<HISTORY: d4 00:00 restored from save at (20, 86) 44x564219 by InventoryService.RegisterPalletDirect | d4 00:00 moved (20, 86)->(19, 86) by InventoryService.MovePallet>>
- **DOOR-DEADLOCK** (day 4): OG6056 is Loading but door 1's truck has waited 90 min with no one loading it. | lane 1A: lane 1B: 
- **REPEATING** (day 5): x25 and counting: [OrderService] Order OG4055: 1 pallet pick(s) of 164923 had been lost (cancelled) while the order still needed them - filed replacement(s).
- **REPEATING** (day 5): x25 and counting: [OrderService] Order OG4055: 1 pallet pick(s) had no stock anywhere - cut from the order, not billed. The trailer can leave with what is aboard.
- **WARN** (day 5): [OrderSelectionTaskDriver] 'Employee_Jonathan King': could not reach the mouth of lane 1A (try 1/4) - waiting, then trying again.
- **DOOR-DEADLOCK** (day 5): OG5059 is Staged but door 2's truck has waited 90 min with no one loading it. | lane 2B: [1: own/Staged/y1.2, own/Staged/y2.4] [2: own/Staged/y1.2, own/Staged/y2.4] [3: own/Staged/y2.4, own/Staged/y1.2] [4: own/Staged/y1.2, own/Staged/y2.4] [5: own/Staged/y2.3, own/Staged/y1.2] lane 2C: [1: own/Staged/y2.3, own/Staged/y1.2] [2: own/Staged/y1.2, own/Staged/y2.3] [3: own/Staged/y2.3, own/Staged/y1.2] lane 2A: [1: own/Staged/y1.2] 
- **WARN** (day 6): [OrderSelectionTaskDriver] 'Employee_Alice Beard': could not reach the mouth of lane 2D (try 1/4) - waiting, then trying again.
- **WARN** (day 6): [OrderSelectionTaskDriver] Pallet jack still listed 'Employee_Evelyn Garcia' as its operator though nobody is on it or running it - clearing the stale link.
- **WARN** (day 6): [OrderSelectionTaskDriver] 'Employee_Evelyn Garcia': could not reach the mouth of lane 1B (try 1/4) - waiting, then trying again.
- **REPEATING** (day 6): x25 and counting: [MheTravel] 'PltJack_FULL(Clone)' battery trip: stalled 15 s, 18.3 m short of (-20.88, 1.22, 64.21) - giving the leg up. [vel 2.50, want 2.49, stopped False, prio 54, r 1.25] near: nothing
- **REPEATING** (day 6): x25 and counting: [MheTravel] 'PltJack_FULL(Clone)' battery trip: did not arrive (status PathComplete) from (-34.43, 1.11, 51.84) to (-20.88, 1.22, 64.21); start on mesh: True, a static query says PathComplete, agent.CalculatePath says True/PathComplete, agent pos (-34.47, 1.21, 51.87), destination (-20.88, 1.22, 64.21), agent on mesh: True enabled: True.

## Bot actions (first 400)
- d4 gave 7 item(s) a pick face (6 more have no free pick slot)
- d4 PO IG4784 Bulk Basin Foods: 1 plt $720
- d4 placed parked Inbound Bulk Basin Foods day 4 block 2 door 1
- d4 6 item(s) need a pick face but no free pick slot fits
- d4 PO IG4785 Blue Ridge Provisions: 4 plt $5,041
- d4 placed parked Inbound Blue Ridge Provisions day 4 block 3 door 1
- d4 PO IG4786 Homestead Market Co.: 1 plt $540
- d4 placed parked Inbound Homestead Market Co. day 4 block 4 door 2
- d4 PO IG4787 Anchor Point Foods: 1 plt $816
- d4 placed parked Inbound Anchor Point Foods day 4 block 5 door 2
- d4 PO IG4788 Homestead Market Co.: 1 plt $576
- d4 placed parked Inbound Homestead Market Co. day 4 block 8 door 1
- d4 6 item(s) need a pick face but no free pick slot fits
- d4 released 1 order(s): OG4055 (trailer 7.5 h away; 5.5 h work + 2 h)
- d4 released 2 order(s): OG4050 (trailer 6.5 h away; 7.1 h work + 2 h); OG4051 (trailer 6.5 h away; 7.6 h work + 2 h)
- d4 6 item(s) need a pick face but no free pick slot fits
- d4 PO IG4789 Anchor Point Foods: 2 plt $944
- d4 placed parked Inbound Anchor Point Foods day 4 block 25 door 1
- d4 PO IG4790 Bulk Basin Foods: 1 plt $700
- d4 placed parked Inbound Bulk Basin Foods day 4 block 26 door 2
- d4 signed bulk BULK_The Daily Grind Tofu_D4_0
- d4 6 item(s) need a pick face but no free pick slot fits
- d4 PO IG4791 Fairweather Trading Co.: 8 plt $5,336
- d4 placed parked Inbound Fairweather Trading Co. day 5 block 0 door 1
- d4 PO IG4792 Golden Grove Gourmet: 7 plt $13,860
- d4 placed parked Inbound Golden Grove Gourmet day 4 block 43 door 1
- d4 booked The Daily Grind Tofu day 5 block 34 door 2 (pallet-only, 16 pallet pick(s) / 2 reach truck(s): stock ready hour 102 + 5.8h of work)
- d4 6 item(s) need a pick face but no free pick slot fits
- d4 booked Barnacle Bill's Bait & Bite day 5 block 2 door 2 (ship-short: stock ready hour 95 + 1.5h of work)
- d5 PO IG5793 Blue Ridge Provisions: 4 plt $5,260
- d5 placed parked Inbound Blue Ridge Provisions day 5 block 6 door 1
- d5 PO IG5794 Anchor Point Foods: 1 plt $476
- d5 placed parked Inbound Anchor Point Foods day 5 block 9 door 1
- d5 PO IG5795 Bulk Basin Foods: 2 plt $1,279
- d5 placed parked Inbound Bulk Basin Foods day 5 block 10 door 1
- d5 6 item(s) need a pick face but no free pick slot fits
- d5 PO IG5796 Summit Peak Specialty: 7 plt $13,860
- d5 placed parked Inbound Summit Peak Specialty day 5 block 10 door 2
- d5 6 item(s) need a pick face but no free pick slot fits
- d5 released 1 order(s): OG5057 (trailer 5.5 h away; 3.6 h work + 2 h)
- d5 released 2 order(s): OG5058 (trailer 6.0 h away; 8.2 h work + 2 h); OG5059 (trailer 6.0 h away; 8.4 h work + 2 h)
- d5 6 item(s) need a pick face but no free pick slot fits
- d5 PO IG5797 Bulk Basin Foods: 4 plt $1,944
- d5 placed parked Inbound Bulk Basin Foods day 5 block 41 door 1
- d5 PO IG5798 Anchor Point Foods: 4 plt $2,288
- d5 placed parked Inbound Anchor Point Foods day 5 block 44 door 1
- d5 PO IG5799 Homestead Market Co.: 1 plt $1,000
- d5 placed parked Inbound Homestead Market Co. day 5 block 45 door 2
- d5 6 item(s) need a pick face but no free pick slot fits
- d5 PO IG5800 Homestead Market Co.: 1 plt $576
- d5 placed parked Inbound Homestead Market Co. day 5 block 46 door 2
- d6 booked The Daily Grind Tofu day 6 block 4 door 2 (ship-short: stock ready hour 120 + 1.5h of work)
- d6 6 item(s) need a pick face but no free pick slot fits
- d6 PO IG6801 Anchor Point Foods: 3 plt $1,368
- d6 placed parked Inbound Anchor Point Foods day 6 block 2 door 1
- d6 PO IG6802 Backdoor Bill's Overstock: 1 plt $288
- d6 placed parked Inbound Backdoor Bill's Overstock day 6 block 3 door 2
- d6 PO IG6803 Bulk Basin Foods: 2 plt $312
- d6 placed parked Inbound Anchor Point Foods day 6 block 4 door 1
- d6 placed parked Inbound Bulk Basin Foods day 6 block 6 door 1
- d6 placed parked Inbound Bulk Basin Foods day 6 block 6 door 1
- d6 PO IG6804 Cornerstone Staples: 4 plt $2,024
- d6 placed parked Inbound Cornerstone Staples day 6 block 8 door 1
- d6 PO IG6805 Cornerstone Staples: 2 plt $1,184
- d6 placed parked Inbound Cornerstone Staples day 6 block 11 door 1
- d6 6 item(s) need a pick face but no free pick slot fits
- d6 PO IG6806 Anchor Point Foods: 2 plt $1,292
- d6 placed parked Inbound Anchor Point Foods day 6 block 13 door 1
- d6 PO IG6807 Salvage Row Traders: 1 plt $1,080
- d6 placed parked Inbound Salvage Row Traders day 6 block 15 door 1
- d6 released 1 order(s): OG6061 (trailer 8.5 h away; 6.7 h work + 2 h)
- d6 released 2 order(s): OG6060 (trailer 9.0 h away; 8.8 h work + 2 h); OG6062 (trailer 9.5 h away; 9.1 h work + 2 h)
- d6 6 item(s) need a pick face but no free pick slot fits
- d6 PO IG6808 Cornerstone Staples: 2 plt $920
- d6 placed parked Inbound Cornerstone Staples day 6 block 22 door 1
- d6 PO IG6809 Anchor Point Foods: 1 plt $476
- d6 placed parked Inbound Anchor Point Foods day 6 block 23 door 2
- d6 PO IG6810 Cornerstone Staples: 3 plt $1,109
- d6 placed parked Inbound Cornerstone Staples day 6 block 24 door 1
- d6 6 item(s) need a pick face but no free pick slot fits
- d6 PO IG6811 Fairweather Trading Co.: 8 plt $5,298
- d6 placed parked Inbound Fairweather Trading Co. day 6 block 38 door 2
- d6 PO IG6812 Blue Ridge Provisions: 3 plt $2,706
- d6 placed parked Inbound Blue Ridge Provisions day 6 block 42 door 1
- d6 PO IG6813 Coastal Cargo Exchange: 4 plt $6,068
- d6 placed parked Inbound Coastal Cargo Exchange day 6 block 44 door 1
- d6 PO IG6814 Millbrook Family Foods: 1 plt $540
- d6 placed parked Inbound Millbrook Family Foods day 6 block 44 door 2
- d6 PO IG6815 Backdoor Bill's Overstock: 1 plt $288
- d6 placed parked Inbound Backdoor Bill's Overstock day 6 block 45 door 2
- d6 6 item(s) need a pick face but no free pick slot fits
- d6 PO IG6816 Cornerstone Staples: 6 plt $2,344
- d6 placed parked Inbound Cornerstone Staples day 7 block 0 door 1
- d6 PO IG6817 Anchor Point Foods: 1 plt $448
- d6 placed parked Inbound Anchor Point Foods day 6 block 46 door 2
- d6 placed parked Inbound Anchor Point Foods day 6 block 46 door 2
- d6 placed parked Inbound Cornerstone Staples day 7 block 0 door 1
- d6 PO IG6818 Halloran Household: 5 plt $4,052
- d7 placed parked Inbound Halloran Household day 7 block 1 door 2
