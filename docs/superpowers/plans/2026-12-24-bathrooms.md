# Bathrooms build 1: plan

Spec: `docs/superpowers/specs/2026-12-24-bathrooms-design.md`. Other sessions work in this folder: draft and compile outside `Assets`, copy in only while Unity is not in Play and nobody is mid-edit. Commit nothing unasked.

Ids: walls 986-988 (wall, corner, T), doors 989-991, stalls 992-994, sinks 995-997, attendant's stand 998, build items 999-1001. `RoomType` 3-5.

- [ ] 1 Rules + tests: `RoomRules` (types, prices, `Comes(type, w, h)`, own walls), `BathroomRules` (chances, feelings, spread order, puddle outline), `RoomRulesTests`, `BathroomRulesTests`. A layout must exist for every size.
- [ ] 2 Art: `Art/Tools/bathroom_art.py` -> `Resources/Bathrooms/` (tiles, graffiti, sounds). `Rooms/Editor/BathroomPieceBuilder` (`Tools > Rooms > Build Bathroom Pieces`): prefabs, items, registry, build menu.
- [ ] 3 `Bathroom` (one per room: stalls, sinks, tiles, attendant), bound by `RoomService`.
- [ ] 4 `BathroomService`: who has to go, visits, line, washing, bush, clogs, warning.
- [ ] 5 `MessService` + `MessUI`: list, spreading, picture, stepping in it, footprints, click, card.
- [ ] 6 `CleanupService`: sanitation worker and plumber.
- [ ] 7 Save / load, shifts for Sanitation, alert, money line, HAL off.
- [ ] 8 Compile, EditMode, watch it in Play, simulate morale (`Shifts_Morale_Traits_Design.md`), `CLAUDE.md`.

Watch for: a bathroom sold or loaded away with somebody inside; a break or an injury in the middle of a visit; a shift ending while mopping; two rooms sharing a wall; old saves without any of this.
