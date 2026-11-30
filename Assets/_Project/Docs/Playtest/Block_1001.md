# Playtest block 1001 — days 1–4

## Score: **62.5** / 100

| Component | Weight | This block |
|---|---|---|
| On-time (out 85% over 105 plt, 10 shipped, 4 fined | in 100%, 31 of 31 POs at a door on time) | 10% | 92.5 |
| Fill rate | 10% | 93.1 |
| Throughput (84 plt vs target 36) | 10% | 100.0 |
| Revenue ($140,703) | not scored | 100.0 |
| Net Profit (+17,059) | 10% | 100.0 |
| Cash health (floor $15,000) | 0% | 100.0 |
| Reliability (bugs) | 50% | 27.9 |
| Reputation (0 to 164) | 10% | 100.0 |

Orders shipped **10**, late/fined **4**, pallets shipped **84**. Cash $500,000 → $147,650 (-352,350). Stock at cost $0 → $62,109 (offsets stock bought in Net Profit).
Bot did: 0 contracts signed, 0 dock bookings, 0 orders released, 0 POs, 0 rush POs.

## Where the money went

Income **$134,071**. Expenses **$67,171** (stock bought shows as Inventory). Loan principal repaid **$0** (debt, not an expense).

| Income | $ |
|---|---|
| Case Pick | 132,035 |
| Handling | 2,036 |

| Expense | $ |
|---|---|
| Inventory | 48,707 |
| Fines | 8,478 |
| Transportation | 3,814 |
| Wages | 2,304 |
| Maintenance | 2,076 |
| Lease / Mortgage | 948 |
| Groundskeeping | 772 |
| Pallet Lease and Repair | 48 |
| Loss Prevention | 24 |

## Late orders - state when it came due
- 2 x loaded but the truck had not left
- 1 x still loading

- day 1: OG3047 (Sprout Scout Foods) was loaded but the truck had not left. Fined $3,034. Lines 2, 525 cs, released=True.
- day 2: OG2044 (Sneaky Pete's Seafood) was loaded but the truck had not left. Fined $2,426. Lines 21, 566 cs, released=True.
- day 4: OG6056 (Sneaky Pete's Seafood) was still loading when it came due. Fined $3,018. Lines 2, 672 cs, released=True.

## Bugs found (10 distinct, 11 incidents)

| Incidents | Bug |
|---|---|
| 2 | DOOR-DEADLOCK — OG# is Staged but door #'s truck has waited # min with no one loading it.  —  lane #C: [#: own/Staged/y#, own/Staged/y#]  |
| 1 | DOOR-DEADLOCK — OG# is Staged but door #'s truck has waited # min with no one loading it.  —  lane #A: [#: own/Staged/y#]  |
| 1 | ERROR — [MHEBoundary] 'PalletJack' drove OUT of the building at (#, #, #) (cell (#, #)). Putting it back on its last inside spot (#, #, #). Forklifts, dock stockers and pallet jacks must stay inside. |
| 1 | ERROR — [MHEBoundary] 'ReachTruck' drove OUT of the building at (#, #, #) (cell (#, #)). Putting it back on its last inside spot (#, #, #). Forklifts, dock stockers and pallet jacks must stay inside. |
| 1 | ERROR — [MHEBoundary] 'PalletJack' keeps driving out of the building (# times in #s, at (#, #, #)). Not putting it back any more; something is steering it outside. |
| 1 | ERROR — [MHEBoundary] 'ReachTruck' keeps driving out of the building (# times in #s, at (#, #, #)). Not putting it back any more; something is steering it outside. |
| 1 | OVERLAP —  A Chep & A Chep @(#, #) |
| 1 | REPEATING — x# and counting: [LocationRegistry] Slot ### was marked Occupied but no pallet is standing there -- releasing it. |
| 1 | WARN — [OrderService] Order OG# closed with a STAGED pallet (# cs) that never made the trailer - not billed, returning it to stock. |
| 1 | WARN — [OrderSelectionTaskDriver] 'Employee_Jonathan King': could not reach the mouth of lane #A (try #/#) - waiting, then trying again. |

## First sightings (with stack traces)

- **ERROR** (day 0): [MHEBoundary] 'PalletJack' drove OUT of the building at (-23.88, 1.11, 60.24) (cell (32, 95)). Putting it back on its last inside spot (-23.88, 1.11, 60.24). Forklifts, dock stockers and pallet jacks must stay inside.
  ```
  UnityEngine.Debug:LogError (object)
  MHEBoundary:Update () (at Assets/_Project/Scripts/Actors/MHEBoundary.cs:93)
  
  ```
- **ERROR** (day 0): [MHEBoundary] 'ReachTruck' drove OUT of the building at (-19.26, 1.11, 49.77) (cell (35, 87)). Putting it back on its last inside spot (-19.26, 1.11, 50.18). Forklifts, dock stockers and pallet jacks must stay inside.
  ```
  UnityEngine.Debug:LogError (object)
  MHEBoundary:Update () (at Assets/_Project/Scripts/Actors/MHEBoundary.cs:93)
  
  ```
- **ERROR** (day 0): [MHEBoundary] 'PalletJack' keeps driving out of the building (6 times in 10s, at (-23.88, 1.11, 64.21)). Not putting it back any more; something is steering it outside.
  ```
  UnityEngine.Debug:LogError (object)
  MHEBoundary:Update () (at Assets/_Project/Scripts/Actors/MHEBoundary.cs:89)
  
  ```
- **ERROR** (day 0): [MHEBoundary] 'ReachTruck' keeps driving out of the building (6 times in 10s, at (-19.26, 1.11, 50.18)). Not putting it back any more; something is steering it outside.
  ```
  UnityEngine.Debug:LogError (object)
  MHEBoundary:Update () (at Assets/_Project/Scripts/Actors/MHEBoundary.cs:89)
  
  ```
- **REPEATING** (day 1): x25 and counting: [LocationRegistry] Slot 01-04-01 was marked Occupied but no pallet is standing there -- releasing it.
- **OVERLAP** (day 2): OVERLAP A Chep & A Chep @(19, 86)  <<HISTORY: d2 00:03 PalletPick task Open->Available by OrderService.AllocateHeldWork | d2 00:21 PalletPick task Available->Assigned by WorkQueueSystem.TryClaimSpecificTask | d2 00:22 moved (19, 86)->(-1, -1) by InventoryService.MovePallet | d2 00:31 PalletPick task Assigned->Available by ReachTruckOperator.ReleaseTaskWithBackoff | d2 00:31 moved (-1, -1)->(19, 86) by InventoryService.MovePallet | d2 00:35 PalletPick task Available->Assigned by WorkQueueSystem.TryClaimSpecificTask>>  <<HISTORY: d1 23:07 moved (20, 86)->(19, 86) by InventoryService.MovePallet | d2 00:22 Replenish task created (02-01-B0->02-01-00) by ReplenishmentService.CreateReplenishTask | d2 02:30 Replenish task Available->Assigned by WorkQueueSystem.TryClaimSpecificTask | d2 02:34 moved (19, 86)->(-1, -1) by InventoryService.MovePallet | d2 02:36 moved (-1, -1)->(20, 86) by InventoryService.MovePallet | d2 02:36 Replenish task Assigned->Complete by WorkQueueSystem.CompleteTask>>
- **WARN** (day 2): [OrderService] Order OG3048 closed with a STAGED pallet (16 cs) that never made the trailer - not billed, returning it to stock.
- **DOOR-DEADLOCK** (day 2): OG3045 is Staged but door 1's truck has waited 90 min with no one loading it. | lane 1C: [1: own/Staged/y1.2, own/Staged/y1.8] 
- **DOOR-DEADLOCK** (day 3): OG3054 is Staged but door 1's truck has waited 90 min with no one loading it. | lane 1A: [1: own/Staged/y1.2] 
- **WARN** (day 3): [OrderSelectionTaskDriver] 'Employee_Jonathan King': could not reach the mouth of lane 1A (try 1/4) - waiting, then trying again.

## Bot actions (first 400)
