# Bug log - block 1001

Every incident as it happened. Format: day hour:minute | category | what.

- day 2 00:32 | **WARN** | [OrderService] Order OG3047 closed with a IN TRANSIT pallet (25 cs) that never made the trailer - not billed, returning it to stock.
- ? | **ERROR** | [MHEBoundary] 'PalletJack' drove OUT of the building at (-23.88, 1.11, 60.24) (cell (32, 95)). Putting it back on its last inside spot (-23.88, 1.11, 60.24). Forklifts, dock stockers and pallet jacks must stay inside.
  ```
  UnityEngine.Debug:LogError (object)
  MHEBoundary:Update () (at Assets/_Project/Scripts/Actors/MHEBoundary.cs:93)
  ```
- ? | **ERROR** | [MHEBoundary] 'ReachTruck' drove OUT of the building at (-19.26, 1.11, 49.77) (cell (35, 87)). Putting it back on its last inside spot (-19.26, 1.11, 50.18). Forklifts, dock stockers and pallet jacks must stay inside.
  ```
  UnityEngine.Debug:LogError (object)
  MHEBoundary:Update () (at Assets/_Project/Scripts/Actors/MHEBoundary.cs:93)
  ```
- ? | **ERROR** | [MHEBoundary] 'PalletJack' keeps driving out of the building (6 times in 10s, at (-23.88, 1.11, 64.21)). Not putting it back any more; something is steering it outside.
  ```
  UnityEngine.Debug:LogError (object)
  MHEBoundary:Update () (at Assets/_Project/Scripts/Actors/MHEBoundary.cs:89)
  ```
- ? | **ERROR** | [MHEBoundary] 'ReachTruck' keeps driving out of the building (6 times in 10s, at (-19.26, 1.11, 50.18)). Not putting it back any more; something is steering it outside.
  ```
  UnityEngine.Debug:LogError (object)
  MHEBoundary:Update () (at Assets/_Project/Scripts/Actors/MHEBoundary.cs:89)
  ```
- day 1 23:07 | **GHOST-RECORD** | GHOST-RECORD b19c712f sku=304759 lane=2E
- day 1 23:07 | **GHOST-SLOT** | RECORD b19c712f 304759 x16 cell=(47, 88) lane=2E - no object
- day 1 23:07 | **REPEATING** | x25 and counting: [LocationRegistry] Slot 01-04-01 was marked Occupied but no pallet is standing there -- releasing it.
- day 1 23:07 | **REPEATING** | x25 and counting: [LocationRegistry] Slot 01-04-01 was marked Occupied but no pallet is standing there -- releasing it.
- day 2 02:37 | **OVERLAP** | OVERLAP A Chep & A Chep @(19, 86)  <<HISTORY: d2 00:03 PalletPick task Open->Available by OrderService.AllocateHeldWork | d2 00:21 PalletPick task Available->Assigned by WorkQueueSystem.TryClaimSpecificTask | d2 00:22 moved (19, 86)->(-1, -1) by InventoryService.MovePallet | d2 00:31 PalletPick task Assigned->Available by ReachTruckOperator.ReleaseTaskWithBackoff | d2 00:31 moved (-1, -1)->(19, 86) by InventoryService.MovePallet | d2 00:35 PalletPick task Available->Assigned by WorkQueueSystem.TryClaimSpecificTask>>  <<HISTORY: d1 23:07 moved (20, 86)->(19, 86) by InventoryService.MovePallet | d2 00:22 Replenish task created (02-01-B0->02-01-00) by ReplenishmentService.CreateReplenishTask | d2 02:30 Replenish task Available->Assigned by WorkQueueSystem.TryClaimSpecificTask | d2 02:34 moved (19, 86)->(-1, -1) by InventoryService.MovePallet | d2 02:36 moved (-1, -1)->(20, 86) by InventoryService.MovePallet | d2 02:36 Replenish task Assigned->Complete by WorkQueueSystem.CompleteTask>>
- day 2 03:45 | **OVERLAP** | OVERLAP A Chep & A Chep @(19, 86)  <<HISTORY: d2 00:03 PalletPick task Open->Available by OrderService.AllocateHeldWork | d2 00:21 PalletPick task Available->Assigned by WorkQueueSystem.TryClaimSpecificTask | d2 00:22 moved (19, 86)->(-1, -1) by InventoryService.MovePallet | d2 00:31 PalletPick task Assigned->Available by ReachTruckOperator.ReleaseTaskWithBackoff | d2 00:31 moved (-1, -1)->(19, 86) by InventoryService.MovePallet | d2 00:35 PalletPick task Available->Assigned by WorkQueueSystem.TryClaimSpecificTask>>  <<HISTORY: d1 23:07 moved (20, 86)->(19, 86) by InventoryService.MovePallet | d2 00:22 Replenish task created (02-01-B0->02-01-00) by ReplenishmentService.CreateReplenishTask | d2 02:30 Replenish task Available->Assigned by WorkQueueSystem.TryClaimSpecificTask | d2 02:34 moved (19, 86)->(-1, -1) by InventoryService.MovePallet | d2 02:36 moved (-1, -1)->(20, 86) by InventoryService.MovePallet | d2 02:36 Replenish task Assigned->Complete by WorkQueueSystem.CompleteTask>>
- day 2 09:16 | **WARN** | [OrderService] Order OG3048 closed with a STAGED pallet (16 cs) that never made the trailer - not billed, returning it to stock.
- day 2 09:16 | **WARN** | [OrderService] Order OG3048 closed with a STAGED pallet (16 cs) that never made the trailer - not billed, returning it to stock.
- day 2 20:00 | **DOOR-DEADLOCK** | OG3045 is Staged but door 1's truck has waited 90 min with no one loading it. | lane 1C: [1: own/Staged/y1.2, own/Staged/y1.8] 
- day 2 20:52 | **DOOR-DEADLOCK** | OG3045 is Staged but door 1's truck has waited 90 min with no one loading it. | lane 1C: [1: own/Staged/y1.2, own/Staged/y1.8] 
- day 3 00:37 | **DOOR-DEADLOCK** | OG3045 is Staged but door 1's truck has waited 90 min with no one loading it. | lane 1C: [1: own/Staged/y1.2, own/Staged/y1.8] 
- day 3 05:22 | **DOOR-DEADLOCK** | OG3045 is Staged but door 1's truck has waited 90 min with no one loading it. | lane 1C: [1: own/Staged/y1.2, own/Staged/y1.8] 
- day 3 05:22 | **DOOR-DEADLOCK** | OG3054 is Staged but door 1's truck has waited 90 min with no one loading it. | lane 1A: [1: own/Staged/y1.2] 
- day 3 05:30 | **DOOR-DEADLOCK** | OG3045 is Staged but door 1's truck has waited 90 min with no one loading it. | lane 1C: [1: own/Staged/y1.2, own/Staged/y1.8] 
- day 3 05:30 | **DOOR-DEADLOCK** | OG3054 is Staged but door 1's truck has waited 90 min with no one loading it. | lane 1A: [1: own/Staged/y1.2] 
- day 3 23:47 | **WARN** | [OrderSelectionTaskDriver] 'Employee_Jonathan King': could not reach the mouth of lane 1A (try 1/4) - waiting, then trying again.
- day 3 23:47 | **WARN** | [OrderSelectionTaskDriver] 'Employee_Jonathan King': could not reach the mouth of lane 1A (try 1/4) - waiting, then trying again.
