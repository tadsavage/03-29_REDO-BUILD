# Supervisors step 4: trouble - plan, 2026-12-24

**Goal:** bad supervisors get complaints, pranks and people leaving; great ones turn somebody around; the player can work on a supervisor; supervisors break up fights.
**Spec:** `docs/superpowers/specs/2026-12-24-supervisors-design.md` (approved; Mr Savage: "Build step 4").
**Shape:** `TroubleRules` (numbers, tested) / `TroubleLines` / `SupervisorTrouble` (runtime, called from HrService) / `SupervisorTrouble.Pranks` / `BossTalkUI` (window).
Saved on `BossOpinion` (grudge, hot days, turnaround) and `Leadership` (complaints, growth). Pranks and signs are not saved. Off in HAL blocks.

## Decisions
- **Grudge** 0-100 per worker per supervisor. Every loss of respect adds twice as much, every gain takes twice as much off. An hour with a boss they have no respect for +1.2, one they fear +0.6, a decent one -1.5. Pets never hold one.
- **Jealousy:** praise, a lesson or a blind eye for a pet costs respect with everybody within 12 m, and one of them says so.
- **Complaint** from 40, one per person in 4 days, one per supervisor per day. Unanswered for 3 days = worse.
- **Prank** from 50, one per supervisor per day: a sign on the back (up to an hour, people laugh) or a whoopee cushion. May be caught in the act.
- **Quitting over a boss** from 70 for two midnights: they start looking around and a good mood does not stop it, only less grudge or a raise does. JobTalkService does the rest (notice, walk-out).
- **Player's answers**, one a day per supervisor: talk about one weakness (3 to 4 talks and it is gone, 3 in 10 become the good side), a $1,500 course (one a week, away for the shift), a warning (3 days of best behaviour, then back to old ways), or back the supervisor (the crew hates it).
- **Turnaround:** a troubled worker who respects a supervisor with a good trait, 3 to 5 days in a row together: a bad trait turns good, one step off the HR ladder. One of the outer traits always stays bad (old rule).
- **Fights:** the nearest free supervisor runs over; may fail, and may catch one in the face.

## Tasks
- [x] 1. `TroubleRules` + `TroubleRulesTests`, fields on `BossOpinion` / `Leadership`
- [x] 2. `TroubleLines`, `SupervisorTrouble` (hour, midnight, jealousy, complaints, quitting, turnaround, answers), hooks
- [x] 3. Pranks: sneaking up, sign, cushion, laughing, caught
- [x] 4. Fights: referee in `RomanceService.Row`
- [x] 5. `BossTalkUI`, alerts, Actions entry, Staff Files
- [x] 6. Compile, EditMode, simulate the numbers, watch in Play, notes

## Review focus
- Old saves: missing fields read as "no grudge, no complaints".
- A supervisor or worker fired, hurt or gone in the middle of a prank or a fight.
- Fixing the last weakness leaves a supervisor without traits: nothing may assume one.
- Load with a warning running, an open complaint, a half-finished talk series.
