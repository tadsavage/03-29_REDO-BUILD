# Playtest block 7 — days 4–7

## Score: **67.3 (+27.8)** / 100

| Component | Weight | This block |
|---|---|---|
| On-time (out 77% over 71 plt, 10 shipped, 2 fined | in 90%, 19 of 21 POs at a door on time) | 10% | 83.7 (+33.8) |
| Fill rate | 10% | 82.7 (+5.2) |
| Throughput (71 plt vs target 36) | 10% | 100.0 (0.0) |
| Revenue ($188,273) | not scored | 100.0 (0.0) |
| Net Profit (+124,343) | 10% | 100.0 (0.0) |
| Cash health (floor $15,000) | 0% | 100.0 (0.0) |
| Reliability (bugs) | 50% | 41.4 (+28.7) |
| Reputation (164 to 205) | 10% | 100.0 (+95.0) |

Orders shipped **10**, late/fined **2**, pallets shipped **71**. Cash $122,950 → $253,563 (+130,613). Stock at cost $62,109 → $55,839 (offsets stock bought in Net Profit).
Bot did: 1 contracts signed, 22 dock bookings, 9 orders released, 21 POs, 0 rush POs.

## Where the money went

Income **$188,273**. Expenses **$57,660** (stock bought shows as Inventory). Loan principal repaid **$0** (debt, not an expense).

| Income | $ |
|---|---|
| Case Pick | 182,431 |
| Handling | 5,842 |

| Expense | $ |
|---|---|
| Inventory | 45,794 |
| Wages | 3,456 |
| Maintenance | 3,320 |
| Fines | 2,262 |
| Groundskeeping | 1,268 |
| Lease / Mortgage | 1,056 |
| Transportation | 396 |
| Pallet Lease and Repair | 72 |
| Loss Prevention | 36 |

## Late orders - state when it came due
- 2 x inbound PO got a door late
- 1 x loaded but the truck had not left

- day 5: OG6113 (Bramble & Bite Berry Co.) was loaded but the truck had not left. Fined $2,262. Lines 2, 312 cs, released=True.
- day 5: IG5946: inbound PO got a door late (149 min past its due time).
- day 6: IG6949: inbound PO got a door late (179 min past its due time).

## Change since last block
- Fixed / no longer seen: **27**
  - WARN|[OrderSelectionTaskDriver] 'Employee_Evelyn Garcia' made no progress on order OG# for # game minutes - handing the task back to the queue.
  - WARN|[OrderSelectionTaskDriver] 'Employee_Jonathan King': could not reach the mouth of lane #A (try #/#) - waiting, then trying again.
  - WARN|[OrderSelectionTaskDriver] 'Employee_Alice Beard': could not reach the mouth of lane #A (try #/#) - waiting, then trying again.
  - DOOR-DEADLOCK|OG# is Staged but door #'s truck has waited # min with no one loading it. | lane #A: 
  - DOOR-DEADLOCK|OG# is Loading but door #'s truck has waited # min with no one loading it. | lane #B: lane #C: 
  - OVERLAP| A Chep & Pallet_#_Slot#_Tier# @(#, #)
  - WARN|[OrderSelectionTaskDriver] 'Employee_Evelyn Garcia': could not reach the mouth of lane #B (try #/#) - waiting, then trying again.
  - ERROR|[MHEBoundary] 'PltJack_FULL(Clone)' drove OUT of the building at (#, #, #) (cell (#, #)). Putting it back on its last inside spot (#, #, #). Forklifts, dock stockers and pallet jacks must stay inside.
  - WARN|[OrderSelectionTaskDriver] 'Employee_Jonathan King': could not reach the mouth of lane #B (try #/#) - waiting, then trying again.
  - WARN|[InventoryService] Lane #A claim by pallet jack PltJack_FULL(Clone) (WorkerNew, staging) was held for over #s - treating it as leaked.
  - WARN|[OrderSelectionTaskDriver] 'Employee_Alice Beard': could not reach the mouth of lane #C (try #/#) - waiting, then trying again.
  - REPEATING|x# and counting: [MheTravel] 'PltJack_FULL(Clone)' bay ##: stalled # s, # m short of (#, #, #) - giving the leg up. [vel #, want #, stopped False, prio #, r #] near: agent PltJack_FULL(Clone)(off) #m r#; agent Employee_Evelyn Garcia(on) #m r#; agent Employee_Alice Beard(off) #m r#; obstacle PltJack_FULL(Clone) #m #x#;
  - REPEATING|x# and counting: [MheTravel] 'PltJack_FULL(Clone)' bay ##: did not arrive (status PathComplete) from (#, #, #) to (#, #, #); start on mesh: True, a static query says PathInvalid, agent.CalculatePath says False/PathInvalid, agent pos (#, #, #), destination (#, #, #), agent on mesh: True enabled: True.
  - WARN|[AiNavigation] Employee_Alice Beard: task target (#, #, #) only partially reachable — stopped #m short. Treating as arrived.
  - REPEATING|x# and counting: [MheTravel] 'PltJack_FULL(Clone)' staging lane #B pivot point: stalled # s, # m short of (#, #, #) - giving the leg up. [vel #, want #, stopped False, prio #, r #] near: agent Employee_Alice Beard(off) #m r#;
- New this block: **4**
  - EXCEPTION|MissingReferenceException: The object of type 'UnityEngine.Transform' has been destroyed but you are still trying to access it.
  - VEHICLE-STATIONARY|RT_Full(Clone) has a driver, hasn't moved in #s while # task(s) it could take wait
  - WARN|[InventoryService] Lane #B claim by pallet jack PltJack_FULL(Clone) (WorkerNew, staging) was held for over #s - treating it as leaked.
  - WARN|[InventoryService] Lane #B claim by reach truck RT_Full(Clone) (Hannah Finch, PalletPick) was held for over #s - treating it as leaked.

## Bugs found (12 distinct, 13 incidents)

| Incidents | Bug |
|---|---|
| 1 | EXCEPTION — MissingReferenceException: The object of type 'UnityEngine.Transform' has been destroyed but you are still trying to access it. |
| 2 | WARN — [OrderSelectionTaskDriver] 'Employee_Jonathan King' made no progress on order OG# for # game minutes - staging the # case(s) picked and freeing the rest. |
| 1 | VEHICLE-STATIONARY — RT_Full(Clone) has a driver, hasn't moved in #s while # task(s) it could take wait |
| 1 | WARN — [OrderSelectionTaskDriver] 'Employee_Alice Beard' made no progress on order OG# for # game minutes - handing the task back to the queue. |
| 1 | WARN — [OrderSelectionTaskDriver] 'Employee_Alice Beard' made no progress on order OG# for # game minutes - staging the # case(s) picked and freeing the rest. |
| 1 | WARN — [OrderSelectionTaskDriver] 'Employee_Jonathan King': could not reach the mouth of lane #C (try #/#) - waiting, then trying again. |
| 1 | WARN — [InventoryService] Lane #C claim by pallet jack PltJack_FULL(Clone) (WorkerNew, staging) was held for over #s - treating it as leaked. |
| 1 | WARN — [OrderSelectionTaskDriver] 'Employee_Evelyn Garcia' made no progress on order OG# for # game minutes - staging the # case(s) picked and freeing the rest. |
| 1 | WARN — [OrderSelectionTaskDriver] 'Employee_Alice Beard': could not reach the mouth of lane #B (try #/#) - waiting, then trying again. |
| 1 | WARN — [InventoryService] Lane #B claim by pallet jack PltJack_FULL(Clone) (WorkerNew, staging) was held for over #s - treating it as leaked. |
| 1 | WARN — [OrderSelectionTaskDriver] 'Employee_Jonathan King' made no progress on order OG# for # game minutes - handing the task back to the queue. |
| 1 | WARN — [InventoryService] Lane #B claim by reach truck RT_Full(Clone) (Hannah Finch, PalletPick) was held for over #s - treating it as leaked. |

## Present when the block started (1, not in the score, but they DO count against the step 1 gate)

_Leftovers from the loaded save, seen in the first 15 game minutes. Real save/load bugs: kept out of the score so blocks stay comparable, but a save that loads with them fails the gate until they are fixed._

- WARN: [AiNavigation] Employee_Jonathan King cannot reach task position at (-19.59, 1.11, 54.09) (path invalid) — abandoning the walk and handing the task back.

## First sightings (with stack traces)

- **WARN** (day 4): [OrderSelectionTaskDriver] 'Employee_Alice Beard' made no progress on order OG4050 for 10 game minutes - handing the task back to the queue.
- **WARN** (day 4): [OrderSelectionTaskDriver] 'Employee_Alice Beard' made no progress on order OG4050 for 10 game minutes - staging the 9 case(s) picked and freeing the rest.
- **WARN** (day 4): [OrderSelectionTaskDriver] 'Employee_Jonathan King': could not reach the mouth of lane 2C (try 1/4) - waiting, then trying again.
- **WARN** (day 4): [InventoryService] Lane 2C claim by pallet jack PltJack_FULL(Clone) (WorkerNew, staging) was held for over 120s - treating it as leaked.
- **EXCEPTION** (day 5): MissingReferenceException: The object of type 'UnityEngine.Transform' has been destroyed but you are still trying to access it.
  ```
  UnityEngine.Object+MarshalledUnityObject.TryThrowEditorNullExceptionObject (UnityEngine.Object unityObj, System.String parameterName) (at <d5ea965f39d74501b56f4006ef80da34>:0)
  UnityEngine.Bindings.ThrowHelper.ThrowNullReferenceException (System.Object obj) (at <d5ea965f39d74501b56f4006ef80da34>:0)
  UnityEngine.Transform.get_position () (at <d5ea965f39d74501b56f4006ef80da34>:0)
  GameCore.Actors.ReachTruckOperator+<PickupFromReserve>d__104.MoveNext () (at Assets/_Project/Scripts/Actors/ReachTruckOperator.cs:2147)
  UnityEngine.SetupCoroutine.InvokeMoveNext (System.Collections.IEnumerator enumerator, System.IntPtr returnValueAddress) (at <d5ea965f39d74501b56f4006ef80da34>:0)
  ```
- **WARN** (day 6): [OrderSelectionTaskDriver] 'Employee_Jonathan King' made no progress on order OG6115 for 10 game minutes - staging the 33 case(s) picked and freeing the rest.
- **WARN** (day 6): [OrderSelectionTaskDriver] 'Employee_Evelyn Garcia' made no progress on order OG6114 for 10 game minutes - staging the 22 case(s) picked and freeing the rest.
- **WARN** (day 6): [OrderSelectionTaskDriver] 'Employee_Alice Beard': could not reach the mouth of lane 1B (try 1/4) - waiting, then trying again.
- **WARN** (day 6): [InventoryService] Lane 1B claim by pallet jack PltJack_FULL(Clone) (WorkerNew, staging) was held for over 120s - treating it as leaked.
- **WARN** (day 6): [OrderSelectionTaskDriver] 'Employee_Jonathan King' made no progress on order OG6115 for 10 game minutes - handing the task back to the queue.
- **VEHICLE-STATIONARY** (day 6): RT_Full(Clone) has a driver, hasn't moved in 180s while 2 task(s) it could take wait
- **WARN** (day 6): [InventoryService] Lane 1B claim by reach truck RT_Full(Clone) (Hannah Finch, PalletPick) was held for over 120s - treating it as leaked.

## Bot actions (first 400)
- d4 gave 13 item(s) a pick face
- d4 PO IG4935 Bulk Basin Foods: 1 plt $576
- d4 placed parked Inbound Bulk Basin Foods day 4 block 2 door 1
- d4 PO IG4936 Blue Ridge Provisions: 4 plt $5,041
- d4 placed parked Inbound Blue Ridge Provisions day 4 block 3 door 1
- d4 PO IG4937 Homestead Market Co.: 1 plt $540
- d4 placed parked Inbound Homestead Market Co. day 4 block 4 door 2
- d4 PO IG4938 Anchor Point Foods: 1 plt $816
- d4 placed parked Inbound Anchor Point Foods day 4 block 5 door 2
- d4 PO IG4939 Homestead Market Co.: 1 plt $576
- d4 placed parked Inbound Homestead Market Co. day 4 block 7 door 1
- d4 released 1 order(s): OG4055 (trailer 6.0 h away; 4.4 h work + 2 h)
- d4 released 2 order(s): OG4050 (trailer 5.0 h away; 6.0 h work + 2 h); OG4051 (trailer 5.0 h away; 6.4 h work + 2 h)
- d4 PO IG4940 Anchor Point Foods: 1 plt $504
- d4 placed parked Inbound Anchor Point Foods day 4 block 28 door 1
- d4 signed bulk BULK_Bramble & Bite Berry Co._D4_0
- d4 PO IG4941 Fairweather Trading Co.: 8 plt $8,048
- d4 placed parked Inbound Fairweather Trading Co. day 5 block 0 door 1
- d5 PO IG5942 Blue Ridge Provisions: 6 plt $8,217
- d5 placed parked Inbound Blue Ridge Provisions day 5 block 2 door 2
- d5 booked Bramble & Bite Berry Co. day 5 block 18 door 1 (pallet-only, 9 pallet pick(s) / 2 reach truck(s): stock ready hour 102 + 2.2h of work)
- d5 PO IG5943 Bulk Basin Foods: 3 plt $1,880
- d5 placed parked Inbound Bulk Basin Foods day 5 block 6 door 1
- d5 PO IG5944 Homestead Market Co.: 2 plt $1,080
- d5 placed parked Inbound Homestead Market Co. day 5 block 6 door 2
- d5 PO IG5945 Anchor Point Foods: 2 plt $1,325
- d5 placed parked Inbound Anchor Point Foods day 5 block 8 door 1
- d5 released 1 order(s): OG6113 (trailer 4.0 h away; 2.2 h work + 2 h)
- d5 released 1 order(s): OG5057 (trailer 5.0 h away; 3.3 h work + 2 h)
- d5 released 1 order(s): OG5058 (trailer 5.5 h away; 7.1 h work + 2 h)
- d5 PO IG5946 Bulk Basin Foods: 1 plt $400
- d5 placed parked Inbound Bulk Basin Foods day 5 block 34 door 1
- d6 PO IG6947 Anchor Point Foods: 2 plt $860
- d6 placed parked Inbound Anchor Point Foods day 6 block 2 door 1
- d6 PO IG6948 Homestead Market Co.: 2 plt $2,006
- d6 placed parked Inbound Homestead Market Co. day 6 block 3 door 2
- d6 released 1 order(s): OG6115 (trailer 5.0 h away; 3.1 h work + 2 h)
- d6 released 2 order(s): OG6114 (trailer 5.5 h away; 7.1 h work + 2 h); OG6116 (trailer 6.0 h away; 7.2 h work + 2 h)
- d6 PO IG6949 Bulk Basin Foods: 1 plt $672
- d6 placed parked Inbound Bulk Basin Foods day 6 block 33 door 1
- d6 PO IG6950 Blue Ridge Provisions: 3 plt $2,793
- d6 placed parked Inbound Blue Ridge Provisions day 6 block 39 door 2
- d6 PO IG6951 Anchor Point Foods: 1 plt $440
- d6 placed parked Inbound Anchor Point Foods day 6 block 41 door 2
- d6 PO IG6952 Bulk Basin Foods: 2 plt $640
- d6 placed parked Inbound Bulk Basin Foods day 6 block 42 door 2
- d6 PO IG6953 Anchor Point Foods: 3 plt $1,600
- d6 placed parked Inbound Anchor Point Foods day 6 block 43 door 1
- d6 PO IG6954 Homestead Market Co.: 4 plt $4,191
- d6 placed parked Inbound Homestead Market Co. day 6 block 44 door 2
- d6 PO IG6955 Blue Ridge Provisions: 4 plt $3,589
- d6 placed parked Inbound Blue Ridge Provisions day 6 block 45 door 1
