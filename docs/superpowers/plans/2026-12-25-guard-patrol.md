# Security guard patrol - plan, 2026-12-25

**Goal:** the Patrol job for guards, with personalities, props and small morale hits.
**Spec:** `docs/superpowers/specs/2026-12-25-guard-patrol-design.md`. Built inline (native).
**Shape** (`Scripts/Actors/GuardPatrol/`): `GuardPatrolRules` (choices + cooldowns, tested) / `GuardBehaviorData` (settings asset) / `PatrolStops` + `PatrolWaypoint` (where) /
`SecurityGuardPatrol` (+ `.Bits`, what) / `GuardPoses` (body) / `GuardProps` (meshes) / `GuardLines` (words).

## Tasks
- [x] 1. Rules + tests: `StyleFor(guid)`, `Pick(style, possible, last, roll, data)`, `CanHassle(h, now, data)`, `NoteHassle(h, now)`; `EmployeeRecord.guardStyle`, `.guardHassle`
- [x] 2. Props, icons (`Art/Tools/guard_fx.py`), sounds
- [x] 3. Poses
- [x] 4. Stops, walking, nine bits
- [x] 5. Crew reactions + feelings
- [x] 6. Cards, Staff Files switch
- [x] 7. Compile, EditMode, every bit watched in Play, notes

## Review focus
- Shift end, break, supervisor's word or a new assignment in the middle of a bit: props gone, worker let go, nobody else's walk cancelled.
- A worker fired, hurt or sent home while being inspected.
- A warehouse with no racks, dumpster, break room or shack: only bits that are possible are picked.
- Old saves: no personality yet, no hassle record.
- Two guards on patrol at once: never the same worker.
