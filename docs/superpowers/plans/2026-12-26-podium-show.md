# Podium awards show - plan, 2026-12-26

**Goal:** an Olympic podium with the crew's real avatars, played between the title menu and the loading screen, plus saved records and daily awards.
**Spec:** `docs/superpowers/specs/2026-12-26-podium-show-design.md` (approved). Built in one session, not committed until Mr Savage asks.

## Rules every task keeps
- Places 1-3 never get a made-up line. Made-up lines are never saved in records or Staff Files.
- Off for HAL. A show that cannot start (missing prefab, broken save) goes straight to loading.
- Never mention what neglected cooling units do.

## Decisions
- **Measure of work = experience earned** (`GrowthService.Award`): it already counts unloading, picks, repairs and gate checks. "Jobs" does not (a dock stocker did 1 job in 44 hours).
  Score = pace against what is normal for the job x hours (up to 8) + points for good deeds, minus bad ones. Jobs paid by the hour get a fixed ordinary pace.
- **Last play session** = counted from the load on (`SessionLineupTracker`). Under one worked hour in total = the save keeps the session it had.
- Old saves without these counters: today's numbers from the work record.
- Boo: each watcher has a limit of their own (15 to 50, fixed per pair) and boos whoever is liked less than that.
- Awards at midnight, before the day's counters go back to zero: Worker of the Day, most pallets (3+), most cases (10+), Hero of the Day.
  Company records for one day: jobs, pallets, cases, hours, score.

## Tasks
1. `PodiumRules`, `PodiumLines` + `PodiumTests`: score, places, stories, jokes, boo.
2. Session counters, `AwardRules` / `AwardService`, `SaveData.awards`, `EmployeeCareer.awards`; tests.
3. `AwardsUI` (Staff > Records & Awards), Staff File section, morning alert, icon.
4. `Tools > Podium > Build Stage`: `Resources/Podium/PodiumStage.prefab` + `PodiumCast.asset` (the one-piece staff models out of Main.unity).
5. `PodiumShow`: cast, camera, panel, crowd, golden forklift, rat. Title flow, settings; the flat lineup goes.
6. Compile, EditMode tests, Play from the title: crew save, save without staff, new career, skip, Esc, off.

## Likely to bite
- A save with 1 to 4 people: fewer steps filled, the last one shown is still first place.
- Everybody at zero (saved before the first shift): places 1-3 say so truthfully.
- A person fired since, or dead: not on the podium.
- All 50 jokes used: starts over without repeating inside one show.
- Click in the last second, Esc twice: loading starts once.
