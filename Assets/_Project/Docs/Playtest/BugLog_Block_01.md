# Bug log - block 1

Every incident as it happened. Format: day hour:minute | category | what.

- day 4 00:00 | **OVERLAP** | OVERLAP A Chep & A Chep @(19, 86)  <<HISTORY: d4 00:00 restored from save at (19, 86) 36x189432 by InventoryService.RegisterPalletDirect>>  <<HISTORY: d4 00:00 restored from save at (20, 86) 44x564219 by InventoryService.RegisterPalletDirect | d4 00:00 moved (20, 86)->(19, 86) by InventoryService.MovePallet>>
- day 4 04:00 | **DOOR-DEADLOCK** | OG6056 is Loading but door 1's truck has waited 90 min with no one loading it. | lane 1A: lane 1B: 
- day 5 07:24 | **REPEATING** | x25 and counting: [OrderService] Order OG4055: 1 pallet pick(s) of 164923 had been lost (cancelled) while the order still needed them - filed replacement(s).
- day 5 07:24 | **REPEATING** | x25 and counting: [OrderService] Order OG4055: 1 pallet pick(s) had no stock anywhere - cut from the order, not billed. The trailer can leave with what is aboard.
- day 5 14:22 | **WARN** | [OrderSelectionTaskDriver] 'Employee_Jonathan King': could not reach the mouth of lane 1A (try 1/4) - waiting, then trying again.
- day 5 18:15 | **DOOR-DEADLOCK** | OG5059 is Staged but door 2's truck has waited 90 min with no one loading it. | lane 2B: [1: own/Staged/y1.2, own/Staged/y2.4] [2: own/Staged/y1.2, own/Staged/y2.4] [3: own/Staged/y2.4, own/Staged/y1.2] [4: own/Staged/y1.2, own/Staged/y2.4] [5: own/Staged/y2.3, own/Staged/y1.2] lane 2C: [1: own/Staged/y2.3, own/Staged/y1.2] [2: own/Staged/y1.2, own/Staged/y2.3] [3: own/Staged/y2.3, own/Staged/y1.2] lane 2A: [1: own/Staged/y1.2] 
- day 6 03:00 | **DOOR-DEADLOCK** | OG5059 is Staged but door 2's truck has waited 90 min with no one loading it. | lane 2B: [1: own/Staged/y1.2, own/Staged/y2.4] [2: own/Staged/y1.2, own/Staged/y2.4] [3: own/Staged/y2.4, own/Staged/y1.2] [4: own/Staged/y1.2, own/Staged/y2.4] [5: own/Staged/y2.3, own/Staged/y1.2] lane 2C: [1: own/Staged/y2.3, own/Staged/y1.2] [2: own/Staged/y1.2, own/Staged/y2.3] [3: own/Staged/y2.3, own/Staged/y1.2] lane 2A: [1: own/Staged/y1.2] 
- day 6 13:49 | **WARN** | [OrderSelectionTaskDriver] 'Employee_Alice Beard': could not reach the mouth of lane 2D (try 1/4) - waiting, then trying again.
- day 6 15:31 | **WARN** | [OrderSelectionTaskDriver] Pallet jack still listed 'Employee_Evelyn Garcia' as its operator though nobody is on it or running it - clearing the stale link.
- day 6 16:44 | **WARN** | [OrderSelectionTaskDriver] 'Employee_Evelyn Garcia': could not reach the mouth of lane 1B (try 1/4) - waiting, then trying again.
- day 6 21:20 | **REPEATING** | x25 and counting: [MheTravel] 'PltJack_FULL(Clone)' battery trip: stalled 15 s, 18.3 m short of (-20.88, 1.22, 64.21) - giving the leg up. [vel 2.50, want 2.49, stopped False, prio 54, r 1.25] near: nothing
- day 6 21:20 | **REPEATING** | x25 and counting: [MheTravel] 'PltJack_FULL(Clone)' battery trip: did not arrive (status PathComplete) from (-34.43, 1.11, 51.84) to (-20.88, 1.22, 64.21); start on mesh: True, a static query says PathComplete, agent.CalculatePath says True/PathComplete, agent pos (-34.47, 1.21, 51.87), destination (-20.88, 1.22, 64.21), agent on mesh: True enabled: True.
