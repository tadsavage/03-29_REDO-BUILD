# Handoff: sanitation part 1 (porter, Sanitation Jack, litter, dumpsters)

2026-12-24. Branch `feat/sanitation-porter`, cut from `feat/skylights-roof-shade` at `84d544834`. **WORK IN PROGRESS: it runs, but testing and the final review are not finished.**

- Design (approved): `docs/superpowers/specs/2026-12-24-sanitation-porter-design.md`
- Plan, 8 tasks with checks: `docs/superpowers/plans/2026-12-24-sanitation-porter.md`
- Parts 2 to 4 (damaged cases and spills, slow dirt, inspectors) wait until Mr Savage has played this part.

Most of the code is in commit `cb7ef29de` ("123"); the commit with this file adds the fixes made after it.

## Built
| What | Where (`Assets/_Project/Scripts/`) |
|---|---|
| Numbers and decisions (tested) | `Gameplay/Sanitation/LitterRules.cs`, `PorterRules.cs` |
| Litter: dropping, cans, morale, tripping, 05:00 pickup, alerts, saving | `Gameplay/Sanitation/LitterService.cs`, drawn by `LitterView.cs` |
| What is in a can, dumpster or jack bin | `Gameplay/Sanitation/TrashBin.cs`, `SanitationJack.cs` |
| The porter's work, and the walk to the dumpsters | `Gameplay/Sanitation/PorterService.cs`, `PorterService.Dumpster.cs` |
| Reach drivers tossing cut wrap | `Actors/ReachTruckOperator.Film.cs` |
| Hiring traits kept after hiring | `Actors/EmployeeSystem/HireTraits.cs` |
| Items 1005 to 1008 | `Tools > Sanitation > Build Items` with Main.unity open (`Gameplay/Editor/SanitationSetup.cs`); picture: `Art/Tools/sanitation_art.ps1` |

Saved in `SaveData.sanitation` (`litter`, `bins`). Everything is off in HAL blocks.

## Checked
- EditMode 478/478. After that run came small edits (hover text, porter clothes, charger rule, one rename): they compile, but the tests have not been run again.
- In Play on slot 3, things placed and a porter hired by command: jack, cans and three yard dumpsters can be placed; a full can emptied; garbage and film swept up; bags carried out to the dumpster (about 50 m on foot); the porter parked the jack and went on break.
- Found and fixed: the "take a parked jack to a charger" rule grabbed the porter. It now applies to selectors' jacks only.
- **OPEN, found in the rerun:** a porter hired by command stayed at the spawn point in the yard (-15, 0, 18). Every try to walk to the jack gave up after a few game minutes ("Getting the Sanitation Jack", then not busy, then again). In the first run the charger rule had walked the porter in, which hid this. Start in `PorterService.Board`.

## Still to do
1. Play: a blocked toilet interrupting a round, film tossed into a can and without a can, save and load, selling the jack while the porter sweeps, home time during a dumpster trip, the 05:00 pickup and both money lines, a selector ignoring the Sanitation Jack.
2. Look at the sweeping, carrying and riding poses, the coveralls, the hover texts, the alerts and the trait chips in Staff Files. None of them has been seen on screen yet.
3. A whole day at 3x with and without a porter (stalls, finished tasks), and frame time with 0 and 150 pieces.
4. Existing cleaners: do they change into coveralls on load, and is their portrait taken again?
5. One fresh code review, one round of fixes, all EditMode tests again.
6. Notes in `CLAUDE.md` and `Assets/_Project/Docs/Shifts_Morale_Traits_Design.md`.

## Choices made while building (can be changed)
- A part-full bin with a clean floor means patrol, not a walk outside for one piece.
- Porters now count as floor crew: breaks, bathrooms, vending and accident risk apply to them.
- The walk to the dumpster is scripted along the walking path. They do not dodge trucks.
- After a round the porter waits 30 to 60 real seconds (the plan said 10 to 20), to keep the aisles free.
- Somebody hired before this gets traits by lot, but never "Safety First".
- The bin is longer than planned (about 2:1, like the picture), and each jack has its own random number, which is saved.

## Litter simulated (rules only: 12 people, 8 hours)
| Crew | No cans | A can near 60% of the time |
|---|---|---|
| Good | 32 | 14 |
| Average | 94 | 39 |
| Bad | 182 | 74 |

The design aimed for 8 / 25 / 75, so good and average crews are above it.
