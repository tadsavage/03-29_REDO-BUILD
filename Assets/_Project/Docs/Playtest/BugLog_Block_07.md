# Bug log - block 7

Every incident as it happened. Format: day hour:minute | category | what.

- day 4 00:00 | **START-STATE WARN** | [AiNavigation] Employee_Jonathan King cannot reach task position at (-19.59, 1.11, 54.09) (path invalid) — abandoning the walk and handing the task back.
- day 4 12:20 | **WARN** | [OrderSelectionTaskDriver] 'Employee_Alice Beard' made no progress on order OG4050 for 10 game minutes - handing the task back to the queue.
- day 4 13:44 | **WARN** | [OrderSelectionTaskDriver] 'Employee_Alice Beard' made no progress on order OG4050 for 10 game minutes - staging the 9 case(s) picked and freeing the rest.
- day 4 15:07 | **WARN** | [OrderSelectionTaskDriver] 'Employee_Jonathan King': could not reach the mouth of lane 2C (try 1/4) - waiting, then trying again.
- day 4 16:28 | **WARN** | [InventoryService] Lane 2C claim by pallet jack PltJack_FULL(Clone) (WorkerNew, staging) was held for over 120s - treating it as leaked.
- day 5 06:31 | **EXCEPTION** | MissingReferenceException: The object of type 'UnityEngine.Transform' has been destroyed but you are still trying to access it.
  ```
  UnityEngine.Object+MarshalledUnityObject.TryThrowEditorNullExceptionObject (UnityEngine.Object unityObj, System.String parameterName) (at <d5ea965f39d74501b56f4006ef80da34>:0)
  UnityEngine.Bindings.ThrowHelper.ThrowNullReferenceException (System.Object obj) (at <d5ea965f39d74501b56f4006ef80da34>:0)
  UnityEngine.Transform.get_position () (at <d5ea965f39d74501b56f4006ef80da34>:0)
  GameCore.Actors.ReachTruckOperator+<PickupFromReserve>d__104.MoveNext () (at Assets/_Project/Scripts/Actors/ReachTruckOperator.cs:2147)
  UnityEngine.SetupCoroutine.InvokeMoveNext (System.Collections.IEnumerator enumerator, System.IntPtr returnValueAddress) (at <d5ea965f39d74501b56f4006ef80da34>:0)
  UnityEngine.StackTraceUtility:ExtractStringFromExceptionInternal(Object, String&, String&)
  ```
- day 6 12:23 | **WARN** | [OrderSelectionTaskDriver] 'Employee_Jonathan King' made no progress on order OG6115 for 10 game minutes - staging the 33 case(s) picked and freeing the rest.
- day 6 13:11 | **WARN** | [OrderSelectionTaskDriver] 'Employee_Evelyn Garcia' made no progress on order OG6114 for 10 game minutes - staging the 22 case(s) picked and freeing the rest.
- day 6 14:01 | **WARN** | [OrderSelectionTaskDriver] 'Employee_Jonathan King' made no progress on order OG6115 for 10 game minutes - staging the 63 case(s) picked and freeing the rest.
- day 6 14:12 | **WARN** | [OrderSelectionTaskDriver] 'Employee_Alice Beard': could not reach the mouth of lane 1B (try 1/4) - waiting, then trying again.
- day 6 14:24 | **WARN** | [InventoryService] Lane 1B claim by pallet jack PltJack_FULL(Clone) (WorkerNew, staging) was held for over 120s - treating it as leaked.
- day 6 14:57 | **WARN** | [OrderSelectionTaskDriver] 'Employee_Jonathan King' made no progress on order OG6115 for 10 game minutes - handing the task back to the queue.
- day 6 15:00 | **VEHICLE-STATIONARY** | RT_Full(Clone) has a driver, hasn't moved in 180s while 2 task(s) it could take wait
- day 6 15:04 | **WARN** | [InventoryService] Lane 1B claim by reach truck RT_Full(Clone) (Hannah Finch, PalletPick) was held for over 120s - treating it as leaked.
