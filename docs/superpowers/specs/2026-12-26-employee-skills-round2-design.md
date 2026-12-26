# Skill system round 2: traits, the wheel, second jobs

Status: waiting for Mr Savage's OK (2026-12-26). Builds on `2026-12-25-employee-skills-design.md` (approved). Look and trait texts: `docs/Skills_Design/index.html`.

## Why
Round 1 made people better. Round 2 makes them different: who they are (traits), what luck does to them (the wheel), and later what else they can do (second jobs).

## Order
The approved design puts traits in round 2 and second jobs in round 3; later notes lumped them together. Proposed parts, each played before the next:
- **2A Traits:** all of them, the wheel, the Hiring Board, traits from life, rookie habits, theft.
- **2B Second jobs:** the four floor jobs and Self-Starter.
- **2C Other jobs:** skill trees and second jobs for mechanic, refrigeration, sanitation, security, supervisor, HR, buyer.
- The union stays last, with its own design.

## Not in this round
- No union, so the pair **Loyal / Loves a Picket Line** waits for it: a trait that does nothing is a lie. 27 pairs now, 23 normal and 4 wheel-only.
- Nothing new in HAL blocks. The six old pairs keep working there exactly as today.

## 2A Traits

### Who has what
- An applicant has 2 or 3 traits (half and half): one good, one bad, the third by the survey score: 30% good under 40, 50% in between, 70% from 70 up. Never both sides of a pair. At most 5 in all.
- They replace the strengths and weaknesses on the Hiring Board. Hover a trait to read what it does.
- People already hired keep their three. "Loves Overtime" and "Flexible" get their new names (Overtime Vampire, Shift Anchor).
- The middle trait no longer flips with the mood, and the slow daily change is gone. Life events and the wheel replace both. A supervisor's turnaround still works.

### The wheel
- One spin at levels 5, 10, 15 and 20. Put one trait on the table, then spin, or walk away before it. What comes up replaces the one on the table.
- 55% good, 35% bad, 10% rare (half of those bad). A pair they already have is never drawn, except the one on the table.
- It opens after the level-up show. If the show was skipped or shown as a card, the spin waits: an alert card and a button in Staff > Skills. Waiting spins are saved. No spins for levels reached before this round.
- The result is fixed and saved when the wheel starts, so loading or closing the window cannot undo it.

### Traits from life
At most one a week per person, 50% each time, shown as a floating text and a log line.

| What happened | Trait |
|---|---|
| Back at work after a medium or worse injury | Safety First, or Cursed (half and half) |
| 10 overtime shifts | Overtime Vampire at morale 50+, else Hates Overtime |
| Worked near rotten stock on 5 days | Iron Stomach |
| Met a rat up close | Scared of Rats |
| Broke up a fight | Peacemaker |
| Lost a fight | Hothead |
| A promise to them was broken | Grumpy (Picket Line once there is a union) |

If they have the other side of that pair, it flips. With 5 traits nothing is added.

### Rookie habits
Being late, not showing up and standing around already exist and follow morale and tiredness. The level now multiplies those chances: 250% / 200% at level 1, 100% at 5, 60% at 10, 30% at 20. Traits multiply on top; any chance is capped at 35% a shift.

### Theft
- Sticky Fingers: 5% a shift. Anybody else under level 5: 1%. From level 5: never. Honest: never.
- One real case leaves a stocked pick face that no job is using. If there is none, nothing happens.
- Next morning: an alert that a case is missing. The thief is named if a supervisor or a patrolling guard was close (50%), or an Honest coworker was on shift (50%). Then it goes to HR as a new offence that starts at Final Warning.
- Never more than one theft a day in the whole building.

### Where the agreed text needs a number or a change

| Trait | What it will do |
|---|---|
| Human Thermometer / Always Cold | Cold does not tire anybody today. Below 36 F: no extra / 50% faster |
| Lucky / Cursed | Accidents one size smaller / the vending machine sticks 1 time in 2 instead of 1 in 20 |
| Company Man / Always Broke | Days between raise requests x2 / x0.5 |
| Snack Smuggler | +2 morale for the shift, once a week, free |
| Main Character | Stops twice a shift for 5 minutes to tell the story |
| Poltergeist / Forklift Whisperer | Machine wear x1.5 / x0.1 |
| Unbreakable | Serious and worse becomes medium |

The rest is as in the mockup.

### What you see
Trait icons with good and bad colours on the Hiring Board, info card, Staff Files and in Staff > Skills. The wheel is a window of its own, as in the mockup, with sound; it runs while the game is paused.

## 2B Second jobs (short; details after 2A has been played)
- At levels 5, 10 and 15, with all points spent, one more floor job can be learned: selector, reach truck, dock stocker, receiver. The player picks. That job's skill tree is added.
- The player says which job they do. They change over once the work in hand is done and the machine is parked.
- Self-Starter: 10 game minutes with nothing to do in their own job, and work waiting in one they know, and they go and do it. They go back when their own job has work and their hands are free.
- Fair wage: 5% more for each extra job.

## Failure would be
- A new company that cannot ship because the rookies are late, slacking and stealing.
- HR drowning: the crew gives 1.86 write-ups a week today; with a normal crew the target is under 4.
- A trait whose text promises something that does not happen.

## Approaches
1. **Grow the six existing pairs to 27 in the same place** (chosen). Saves and every caller stay valid.
2. A second trait system beside the old one. Two lists that mean the same.
3. Traits as free-form data with a general effects engine. Each trait touches another system, so the engine would hide 54 special cases.

## Checks before it is called done
- Tests for every number and text: odds, no double pairs, the cap, old saves.
- A simulation of 14 days for a rookie crew and a level 10 crew: write-ups, late shifts, thefts, accidents.
- In Play: 3 days with 10 rookies against the round 1 run (4 orders and 48 pallets shipped, 6 fined), the wheel, a theft from start to HR, save and load.
