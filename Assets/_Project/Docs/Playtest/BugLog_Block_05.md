# Bug log - block 5

Every incident as it happened. Format: day hour:minute | category | what.

- day 4 00:00 | **START-STATE OVERLAP** | OVERLAP A Chep & A Chep @(19, 86)  <<HISTORY: d4 00:00 restored from save at (19, 86) 36x189432 by InventoryService.RegisterPalletDirect>>  <<HISTORY: d4 00:00 restored from save at (20, 86) 44x564219 by InventoryService.RegisterPalletDirect | d4 00:00 moved (20, 86)->(19, 86) by InventoryService.MovePallet>>
- day 4 04:00 | **DOOR-DEADLOCK** | OG6056 is Staged but door 1's truck has waited 90 min with no one loading it. | lane 1A: lane 1B: 
- day 4 13:40 | **WARN** | [OrderSelectionTaskDriver] 'Employee_Jonathan King': could not reach the mouth of lane 2A (try 1/4) - waiting, then trying again.
- day 4 18:14 | **WARN** | [OrderSelectionTaskDriver] 'Employee_Jonathan King': could not reach the mouth of lane 2A (try 1/4) - waiting, then trying again.
- day 4 22:00 | **DOOR-DEADLOCK** | OG4055 is Staged but door 2's truck has waited 90 min with no one loading it. | lane 2A: lane 2B: 
- day 5 12:41 | **WARN** | [AiNavigation] Employee_Jonathan King: stuck at (-38.44, 1.15, 49.35) — walking out to (-34.44, 1.15, 49.35) (3.00m to mesh).
- day 5 21:00 | **DOOR-DEADLOCK** | OG5057 is Loading but door 2's truck has waited 90 min with no one loading it. | lane 2A: 
- day 6 13:31 | **WARN** | [OrderSelectionTaskDriver] 'Employee_Alice Beard': could not reach the mouth of lane 1A (try 1/4) - waiting, then trying again.
- day 6 13:55 | **REPEATING** | x25 and counting: [MheTravel] 'PltJack_FULL(Clone)' bay 02-02: stalled 15 s, 5.7 m short of (-36.86, 1.19, 50.41) - giving the leg up. [vel 1.41, want 2.50, stopped False, prio 51, r 1.25] near: agent Employee_Evelyn Garcia(off) 0.0m r0.25; agent Employee_Anna Rivers(off) 3.6m r0.25; agent RT_Full(Clone)(off) 3.7m r1.00; agent Employee_Hannah Finch(off) 1.8m r0.25; agent Employee_Alice Beard(off) 3.0m r0.25; agent PltJack_FULL(Clone)(on) 3.0m r1.25; obstacle RT_Full(Clone) 2.8m 1.3x3.1;
- day 6 16:44 | **WARN** | [OrderSelectionTaskDriver] 'Employee_Alice Beard': could not reach the mouth of lane 1A (try 1/4) - waiting, then trying again.
- day 6 17:55 | **REPEATING** | x25 and counting: [MheTravel] 'PltJack_FULL(Clone)' staging lane 1A pivot point: stalled 15 s, 19.5 m short of (-20.59, 1.16, 54.13) - giving the leg up. [vel 0.52, want 0.52, stopped False, prio 55, r 1.25] near: agent Employee_Alice Beard(off) 0.0m r0.25;
- day 6 22:42 | **WARN** | [ReceiverReceivingWorkflow] Arrival callback fired for pallet 3ab68e4a-a8c4-4495-b0ff-96b1349ae5a1 but the employee is 6.4m away (max 4.5m) — refusing to start receiving.
