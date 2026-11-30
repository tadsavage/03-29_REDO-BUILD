# Bug log - block 3

Every incident as it happened. Format: day hour:minute | category | what.

- day 4 00:00 | **OVERLAP** | OVERLAP A Chep & A Chep @(19, 86)  <<HISTORY: d4 00:00 restored from save at (20, 86) 44x564219 by InventoryService.RegisterPalletDirect | d4 00:00 moved (20, 86)->(19, 86) by InventoryService.MovePallet>>  <<HISTORY: d4 00:00 restored from save at (19, 86) 36x189432 by InventoryService.RegisterPalletDirect>>
- day 4 13:35 | **WARN** | [OrderSelectionTaskDriver] 'Employee_Jonathan King': could not reach the mouth of lane 2A (try 1/4) - waiting, then trying again.
- day 4 13:46 | **WARN** | [InventoryService] Lane 2A claim by pallet jack PltJack_FULL(Clone) (WorkerNew, staging) was held for over 120s - treating it as leaked.
- day 4 18:35 | **WARN** | [OrderSelectionTaskDriver] 'Employee_Jonathan King': could not reach the mouth of lane 2A (try 1/4) - waiting, then trying again.
- day 6 10:07 | **WARN** | [OrderSelectionTaskDriver] 'Employee_Jonathan King': could not reach bay 01-04 after 5 tries with nothing picked - leaving the jack and handing the task back.
- day 6 20:00 | **DOOR-DEADLOCK** | OG6079 is Loading but door 2's truck has waited 90 min with no one loading it. | lane 2B: 
