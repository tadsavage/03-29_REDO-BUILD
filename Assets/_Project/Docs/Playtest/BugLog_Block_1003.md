# Bug log - block 1003

Every incident as it happened. Format: day hour:minute | category | what.

- day 4 00:13 | **START-STATE REPEATING** | x25 and counting: Failed to create agent because it is not close enough to the NavMesh
- day 1 08:00 | **START-STATE GHOST-SLOT** | SLOT 03-09-00 names cc5abaf7 - no object
- day 1 08:00 | **START-STATE GHOST-SLOT** | SLOT 03-08-B1 names 58588d0b - no object
- day 1 08:00 | **START-STATE WARN** | To Debug, run app with -diag-job-temp-memory-leak-validation cmd line argument. This will output the callstacks of the leaked allocations.
- day 2 00:08 | **WARN** | [OrderSelectionTaskDriver] 'Employee_Melissa Bennett' made no progress on order OG2050 for 10 game minutes - staging the 39 case(s) picked and freeing the rest.
- day 2 11:02 | **WARN** | [OrderSelectionTaskDriver] 'Employee_Deborah Smith' made no progress on order OG2051 for 10 game minutes - handing the task back to the queue.
- day 2 16:01 | **WARN** | [OrderSelectionTaskDriver] 'Employee_Mary Lopez': could not reach the mouth of lane 4B (try 1/4) - waiting, then trying again.
- day 2 23:38 | **WARN** | [OrderSelectionTaskDriver] 'Employee_Kimberly Taylor' made no progress on order OG3059 for 10 game minutes - handing the task back to the queue.
- day 3 00:06 | **WARN** | [OrderSelectionTaskDriver] 'Employee_Mary Lopez' made no progress on order OG3059 for 10 game minutes - handing the task back to the queue.
- day 3 00:07 | **WARN** | [ReceiverReceivingWorkflow] Arrival callback fired for pallet 681a493f-7b3b-4e2f-b677-578fe23cbb8e but the employee is 11.5m away (max 4.5m) — refusing to start receiving.
- day 3 01:45 | **WARN** | [OrderSelectionTaskDriver] 'Employee_Kimberly Taylor': could not reach the mouth of lane 5A (try 1/4) - waiting, then trying again.
- day 3 08:00 | **DOOR-DEADLOCK** | OG3059 is Loading but door 5's truck has waited 90 min with no one loading it. | lane 5A: 
- day 3 11:48 | **EXCEPTION** | ArgumentNullException: Value cannot be null.
  ```
  System.IO.Path.Combine (System.String path1, System.String path2) (at <c5ae8a4eeb824526b5df2932bc2395e0>:0)
  SaveLoadSystem.SaveManager.DeleteSlot (System.Int32 slotIndex) (at Assets/_Project/Scripts/1. FSM/Core/Managers/SaveLoad/SaveManager.cs:162)
  SaveLoadSystem.SaveLoadWindowController.ConfirmYes () (at Assets/_Project/Scripts/UI_UX/SaveLoadWindowController.cs:665)
  SaveLoadSystem.SaveLoadWindowController.OnConfirmYesClicked (UnityEngine.UIElements.ClickEvent evt) (at Assets/_Project/Scripts/UI_UX/SaveLoadWindowController.cs:201)
  UnityEngine.UIElements.EventBase`1[T].InvokeCallback (System.Delegate userCallback) (at <617acbd9decc402f842fdabb6c0f74b8>:0)
  UnityEngine.UIElements.EventNoArgValue.Invoke (UnityEngine.UIElements.EventBase evt, UnityEngine.UIElements.EventCallbackInternal c) (at <617acbd9decc402f842fdabb6c0f74b8>:0)
  UnityEngine.UIElements.EventCallbackRegistry+DynamicCallbackList.Invoke (UnityEngine.UIElements.EventBase evt, UnityEngine.UIElements.BaseVisualElementPanel panel, UnityEngine.UIElements.VisualElement target, UnityEngine.UIElements.EventCallbackRegistry registry) (at <617acbd9decc402f842fdabb6c0f74b8>:0)
  UnityEngine.UIElements.EventDispatchUtilities.HandleEventAcrossPropagationPath (UnityEngine.UIElements.EventBase evt, UnityEngine.UIElements.BaseVisualElementPanel panel, UnityEngine.UIElements.VisualElement target, System.Boolean isCapturingTarget) (at <617acbd9decc402f842fdabb6c0f74b8>:0)
  ```
- day 3 12:02 | **START-STATE REPEATING** | x25 and counting: Failed to create agent because it is not close enough to the NavMesh
- day 3 12:02 | **START-STATE GHOST-SLOT** | RECORD 7d850e2e 999999 x32 cell=(-1, -1) lane= - no object
- day 1 08:00 | **START-STATE NO-RECORD** | NO-RECORD lane pallet 1E-5 A Chep  <<HISTORY: d3 12:02 restored from save at (82, 83) 76x198432 by InventoryService.RegisterPalletDirect | d1 08:00 Putaway task Available->Cancelled by WorkQueueSystem.CancelTasksForPallet>>
- day 1 08:00 | **START-STATE NO-RECORD** | NO-RECORD lane pallet 1E-5 A Chep  <<HISTORY: d3 12:02 restored from save at (82, 83) 55x141256 by InventoryService.RegisterPalletDirect | d3 12:02 Putaway task Available->Assigned by WorkQueueSystem.TryClaimSpecificTask | d1 08:00 Putaway task Assigned->Cancelled by WorkQueueSystem.CancelTasksForPallet>>
- day 1 08:00 | **START-STATE NO-RECORD** | NO-RECORD lane pallet 1E-4 A Chep  <<HISTORY: d3 12:02 restored from save at (82, 82) 40x201495 by InventoryService.RegisterPalletDirect | d3 12:02 Receive task Available->Assigned by PlacementSystem.ApplySaveData | d3 12:02 Receive task Assigned->Available by PlacementSystem.ApplySaveData | d3 12:02 Receive task Available->Assigned by WorkQueueSystem.TryClaimSpecificTask | d1 08:00 Receive task Assigned->Cancelled by WorkQueueSystem.CancelTasksForPallet>>
- day 1 08:00 | **START-STATE GHOST-SLOT** | SLOT 02-13-00 names 55fba2bc - no object
- day 1 08:00 | **START-STATE GHOST-SLOT** | SLOT 02-12-A1 names bc52379a - no object
- day 1 08:00 | **START-STATE GHOST-SLOT** | SLOT 02-01-B0 names ef73033f - no object
- day 1 08:00 | **START-STATE WARN** | To Debug, run app with -diag-job-temp-memory-leak-validation cmd line argument. This will output the callstacks of the leaked allocations.
- day 1 10:16 | **WARN** | [AiNavigation] Employee_Abigail Gutierrez cannot reach task position at (23.56, 2.33, 44.34) (path invalid) — abandoning the walk and handing the task back.
- day 2 05:43 | **WARN** | [AiNavigation] Employee_Sam Rodriguez cannot reach task position at (12.96, 1.16, 44.34) (path invalid) — abandoning the walk and handing the task back.
- day 2 07:28 | **WARN** | [AiNavigation] Employee_Sam Rodriguez cannot reach task position at (34.19, 2.37, 39.01) (path invalid) — abandoning the walk and handing the task back.
- day 2 17:29 | **WARN** | [InventoryService] Lane 3A claim by pallet jack PltJack_FULL(Clone) (WorkerNew, staging) was held for over 120s - treating it as leaked.
- day 2 21:45 | **DOOR-DEADLOCK** | OG2083 is Loading but door 5's truck has waited 90 min with no one loading it. | lane 5A: lane 5C: 
- day 3 02:15 | **DOOR-DEADLOCK** | OG2083 is Loading but door 5's truck has waited 90 min with no one loading it. | lane 5A: lane 5C: 
- day 3 16:38 | **REPEATING** | x25 and counting: [MheTravel] 'PltJack_FULL(Clone)': turn did not finish in 15 s (blocked) - leaving it as it stands.
- day 2 09:18 | **START-STATE GHOST-SLOT** | RECORD 4f20ff8f 856320 x40 cell=(-1, -1) lane= - no object
- day 2 09:18 | **START-STATE REPEATING** | x25 and counting: Failed to create agent because it is not close enough to the NavMesh
- day 2 09:18 | **START-STATE ERROR** | "Resume" can only be called on an active agent that has been placed on a NavMesh.
- day 2 09:18 | **START-STATE GHOST-SLOT** | RECORD 4f20ff8f 856320 x40 cell=(-1, -1) lane= - no object
- day 3 00:00 | **WARN** | [AisleFlow] 'Employee_Deborah Smith': could not reach the aisle entry for 'bay 02-01 (aisle circuit 7/13)' - trying the direct route.
- day 3 01:17 | **WARN** | [OrderSelectionTaskDriver] 'Employee_Deborah Smith': could not reach the mouth of lane 2B (try 1/4) - waiting, then trying again.
- day 3 01:29 | **WARN** | [InventoryService] Lane 2B claim by pallet jack PltJack_FULL(Clone) (WorkerNew, staging) was held for over 120s - treating it as leaked.
- day 3 06:11 | **WARN** | [OrderService] Order OG2073 closed with a IN TRANSIT pallet (57 cs) that never made the trailer - not billed, returning it to stock.
- day 3 07:15 | **WARN** | [OrderService] Order OG2085 closed with a IN TRANSIT pallet (42 cs) that never made the trailer - not billed, returning it to stock.
- day 1 08:00 | **START-STATE REPEATING** | x25 and counting: Failed to create agent because it is not close enough to the NavMesh
- day 1 08:00 | **START-STATE REPEATING** | x25 and counting: Failed to create agent because it is not close enough to the NavMesh
- day 1 08:00 | **START-STATE REPEATING** | x25 and counting: Failed to create agent because it is not close enough to the NavMesh
- day 2 09:18 | **START-STATE REPEATING** | x25 and counting: Failed to create agent because it is not close enough to the NavMesh
- day 2 09:18 | **START-STATE GHOST-SLOT** | RECORD 4f20ff8f 856320 x40 cell=(-1, -1) lane= - no object
- day 2 09:18 | **START-STATE GHOST-SLOT** | RECORD 4f20ff8f 856320 x40 cell=(-1, -1) lane= - no object
- day 2 09:18 | **START-STATE REPEATING** | x25 and counting: Failed to create agent because it is not close enough to the NavMesh
- day 2 09:18 | **START-STATE ERROR** | "Resume" can only be called on an active agent that has been placed on a NavMesh.
- day 2 09:18 | **START-STATE REPEATING** | x25 and counting: Failed to create agent because it is not close enough to the NavMesh
- day 2 09:18 | **START-STATE GHOST-SLOT** | RECORD 4f20ff8f 856320 x40 cell=(-1, -1) lane= - no object
- day 2 09:18 | **START-STATE GHOST-SLOT** | RECORD 4f20ff8f 856320 x40 cell=(-1, -1) lane= - no object
- day 2 09:18 | **START-STATE REPEATING** | x25 and counting: Failed to create agent because it is not close enough to the NavMesh
- day 2 09:18 | **START-STATE ERROR** | "Resume" can only be called on an active agent that has been placed on a NavMesh.
- day 1 08:00 | **START-STATE REPEATING** | x25 and counting: Failed to create agent because it is not close enough to the NavMesh
- day 1 08:00 | **START-STATE REPEATING** | x25 and counting: Failed to create agent because it is not close enough to the NavMesh
- day 1 08:00 | **START-STATE REPEATING** | x25 and counting: Failed to create agent because it is not close enough to the NavMesh
- day 1 08:00 | **START-STATE REPEATING** | x25 and counting: Failed to create agent because it is not close enough to the NavMesh
- day 1 08:00 | **START-STATE REPEATING** | x25 and counting: Failed to create agent because it is not close enough to the NavMesh
- day 1 08:00 | **START-STATE GHOST-SLOT** | SLOT 01-16-01 names 616a158f - no object
- day 1 08:00 | **START-STATE GHOST-SLOT** | SLOT 01-10-00 names 32869a6e - no object
- day 1 08:00 | **START-STATE GHOST-SLOT** | SLOT 01-05-01 names 4a1e35bc - no object
- day 1 08:00 | **START-STATE GHOST-SLOT** | SLOT 01-06-00 names 499e5bd1 - no object
- day 1 08:00 | **START-STATE GHOST-SLOT** | SLOT 01-05-01 names 4a1e35bc - no object
- day 1 10:09 | **REPEATING** | x25 and counting: Invalid texture used for cursor - check importer settings or texture creation. Texture must be RGBA32, readable, have alphaIsTransparency enabled and have no mip chain.
- day 1 08:00 | **START-STATE NO-RECORD** | NO-RECORD lane pallet 2D-4 A Chep  <<HISTORY: d1 10:54 restored from save at (77, 70) 48x975031 by InventoryService.RegisterPalletDirect | d1 08:00 Putaway task Available->Cancelled by WorkQueueSystem.CancelTasksForPallet>>
- day 1 08:00 | **START-STATE NO-RECORD** | NO-RECORD lane pallet 3E-5 A Chep  <<HISTORY: d1 10:54 restored from save at (69, 71) 28x145982 by InventoryService.RegisterPalletDirect | d1 10:54 Receive task Available->Assigned by PlacementSystem.ApplySaveData | d1 10:54 Receive task Assigned->Available by PlacementSystem.ApplySaveData | d1 10:54 Receive task Available->Assigned by WorkQueueSystem.TryClaimSpecificTask | d1 08:00 Receive task Assigned->Cancelled by WorkQueueSystem.CancelTasksForPallet>>
- day 1 08:00 | **START-STATE NO-RECORD** | NO-RECORD lane pallet 2E-3 A Chep  <<HISTORY: d1 10:54 restored from save at (78, 69) 35x792146 by InventoryService.RegisterPalletDirect | d1 08:00 Putaway task Available->Cancelled by WorkQueueSystem.CancelTasksForPallet>>
- day 1 08:00 | **START-STATE NO-RECORD** | NO-RECORD lane pallet 3E-1 A Chep  <<HISTORY: d1 10:54 restored from save at (69, 67) 45x129481 by InventoryService.RegisterPalletDirect | d1 08:00 Receive task Available->Cancelled by WorkQueueSystem.CancelTasksForPallet>>
- day 1 08:00 | **START-STATE NO-RECORD** | NO-RECORD lane pallet 3D-5 A Chep  <<HISTORY: d1 10:54 restored from save at (68, 71) 55x141256 by InventoryService.RegisterPalletDirect | d1 08:00 Receive task Available->Cancelled by WorkQueueSystem.CancelTasksForPallet>>
- day 1 08:00 | **START-STATE NO-RECORD** | NO-RECORD lane pallet 1E-4 A Chep  <<HISTORY: d1 10:54 restored from save at (87, 70) 45x435689 by InventoryService.RegisterPalletDirect | d1 10:54 Putaway task Available->Assigned by WorkQueueSystem.TryClaimSpecificTask | d1 10:54 Putaway task Assigned->Available by ReachTruckOperator.ReleaseTaskWithBackoff | d1 08:00 Putaway task Available->Cancelled by WorkQueueSystem.CancelTasksForPallet>>
- day 1 08:00 | **START-STATE GHOST-SLOT** | SLOT 01-05-01 names 4a1e35bc - no object
- day 1 08:01 | **START-STATE REPEATING** | x25 and counting: Invalid texture used for cursor - check importer settings or texture creation. Texture must be RGBA32, readable, have alphaIsTransparency enabled and have no mip chain.
- day 1 08:01 | **START-STATE EXCEPTION** | NullReferenceException: Object reference not set to an instance of an object
- day 1 08:01 | **START-STATE REPEATING** | x25 and counting: NullReferenceException: Object reference not set to an instance of an object
- day 1 08:01 | **START-STATE REPEATING** | x25 and counting: Failed to create agent because it is not close enough to the NavMesh
- day 1 08:01 | **START-STATE REPEATING** | x25 and counting: Invalid texture used for cursor - check importer settings or texture creation. Texture must be RGBA32, readable, have alphaIsTransparency enabled and have no mip chain.
