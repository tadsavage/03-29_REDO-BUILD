# Code dates and dumpster Implementation Plan

> Built natively in one session (superpowers:executing-plans). No commits until Mr Savage asks.

**Goal:** stock rots after 3-7 days and can only leave through a rented dumpster.
**Architecture:** pure rules (`SpoilageRules`, `WasteRules`) with tests; self-booting services (`SpoilageService`, `WasteService`) on top; small hooks in picking, replenishment, reach truck, doors, save, HUD.
**Spec:** `docs/superpowers/specs/2026-12-23-code-dates-dumpster-design.md`

## Global Constraints
- 3 to 7 days, $5,000, 10 pallets. Off in HAL blocks. Saved enums append only.
- Nothing with a Mesh/Skinned renderer under a pallet. Machines travel through `RtLeg` only.
- No interrupting windows. Never commit unasked.

## Review Focus
- An old save must not rot all at once. - A save while a pallet is on the way to the dumpster must not lose or keep it for ever.
- An 11th pallet must not be thrown into a full dumpster. - A truck booked on the dumpster's door must not wait for ever.
- A rotten pallet on a pick face must not stall an order: it is not stock.

### Task 1: rules + tests
`SpoilageRules` (`MinDays`, `MaxDays`, `LastGoodDay(today, roll)`, `DaysLeft`, `CardLine`), `WasteRules` (`Price`, `Capacity`, `CanDump`, `CanOrder`), `PalletCardText` rotten / dump wording. EditMode tests.
### Task 2: rot in the stock
`SpoilageService` sweep; skip rotten in `OrderPickPath`, `ReplenishmentService`, `ReachTruckOperator` binding, selector's face scans; Delete refused; card.
### Task 3: looks
`RotFx`: follows the pallet from outside its hierarchy.
### Task 4: dumpster
`WasteService`, `WasteTruck`, `Dumpster`, `DockSlot` flag + schedule refusals, `WorkTaskType.Dump`, `ReachTruckOperator.Dump.cs`, `WasteUI`, alerts, money, save.
### Task 5: people and rats
`Nausea` tint + morale, speech lines, rats near old rot.
### Task 6: check in Play, then notes
Rot, dump from rack / lane, full dumpster, save + load at each stage, old save, HAL off.

## Where it stands (2026-12-23)
- All built and switched on, 304/304 EditMode tests, checked in Play. What was and was not seen: the section in `CLAUDE.md`.
- Task 4 decisions: `WorkTaskType.Dump` appended, ToLocation "Dumpster" (so a save mid-carry resumes), source found fresh (rack slot, lane, else floor); a truck claims only while the dumpster is there and fill + claimed dumps < 10. Dock stays `Claim()`ed; `DoorBusy` / `HasRoom` refuse a dumpster door, `OutboundDoors` keeps it (it is the scheduler's columns). Restore waste state after the trucks in `PlacementSystem` (`ResetYard` releases the docks).
- Flatbed: `TruckPrefab` made under an inactive parent, `TruckController` removed first, TrailerMesh renderer + doors + decals hidden, bed top y 1.05. Truck rear = local z -9.2, rear axle z -7.19. Dumpster 2.9 x 6.2 x 1.0 m, near edge 0.9 m from the door centre; truck root 16.6 m out, back-in straight 3 m, arc 9 m.
- Dump: truck stands 2.6 m inside the door, forks to the yard, extends 2.2 m, pallet tumbles in. `CompleteTask` first, then `DestroyPallet`.
- Lost goods: a "not cash" line in the Money report's Snapshot; `Garbage` needs a case in `FinanceCategory.ForGLLine` and in `MoneyService.IsBuildCategory`.
