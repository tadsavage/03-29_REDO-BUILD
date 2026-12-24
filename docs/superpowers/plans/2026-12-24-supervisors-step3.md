# Supervisors step 3: coaching, praise, training, focus, skill = speed

**Goal:** a supervisor makes people better, not only faster while watched; the player picks what each supervisor cares about; skill is worth something on the floor.
**Spec:** `../specs/2026-12-24-supervisors-design.md` (approved). Steps 1 and 2 are built.

## Rules that hold everywhere
- No supervisor, or a HAL block = as before. In a HAL block skill does not change speed either.
- What a supervisor starts by themselves never opens the step-in card, never waits long (20 game min) and always gives way to an order from the player.
- Skill changes HAND work only: picking cases, receiving, raising and lowering forks. Not driving, not walking. x0.88 at skill 0, x1.00 at 45, x1.12 at 100.
- Saved: focus on the supervisor's `lead`, praise / lesson days and "coached until" on the worker (`EmployeeRecord.taught`). A lesson under way is not saved.

## Files
| File | Does |
|---|---|
| `CoachRules.cs` (new) | every number of this step |
| `SupervisorCoaching.cs` (new) | what a supervisor starts by themselves: coffee, lesson, praise, coaching instead of a write-up; the focus |
| `SupervisorTalk*.cs` | three new kinds: Praise, Coach, Train; the lesson (30 game min side by side) |
| `HrService.cs` | a caught mistake may be coached; asks SupervisorCoaching before each walk |
| `SupervisorService.cs`, `WorkPace.cs` | what the focus does to pace, risk, fun; `WorkPace.Skill` |
| `EmployeeStatSystem.cs` | `AddSkill`, one place where people level up |
| reach truck, dock stocker (load + unload) mast, receiving bar, case picking | use `WorkPace.Skill` |
| info card, Roster, Staff Files | actions, focus, hand-work speed |

## Tasks
- [x] Rules + `CoachRulesTests`
- [x] Coaching, praise and lessons on the floor
- [x] Skill changes speed
- [x] Focus and screens
- [x] Compile, all EditMode tests, watch in Play
- [x] `Shifts_Morale_Traits_Design.md`, `CLAUDE.md`

## Most likely to go wrong
1. A lesson takes the only person for a job off the floor: never by itself; the player may still order it.
2. An overtime order for somebody in a lesson: the lesson is cut short, they keep the part they had.
3. A lesson cut off by a break, an accident or the end of the shift: same.
4. Praise every hour is worth nothing: once a day per person, more lands worse.
5. A lesson every day makes everybody an expert in a week: gains shrink with skill, one lesson a day.

## Left for step 4
Breaking up fights, jealousy, complaints, pranks, quitting over a boss, turning somebody around, coaching the supervisor.
