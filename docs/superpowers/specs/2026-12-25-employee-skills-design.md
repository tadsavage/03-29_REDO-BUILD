# Employee levels, skills and traits

Status: Mr Savage approved the direction on 2026-12-25 ("love it"), with two decisions: the union comes last, and a skill tree is climbed one level at a time along yellow lines. This document waits for his OK.
Mockup (look, icons, all 75 skills, all 56 traits, texts): `docs/Skills_Design/index.html`; the data behind it: `docs/Skills_Design/data.js`.

## Why
People should be worth something. A rookie is slow, sloppy, risky and cheap; a veteran is the opposite, and knows it. The player raises them, picks what they get good at, and gets a loud, silly party for every level.

## Goals
- Everybody is hired at level 1 and grows by doing their job, up to level 20.
- One skill point a level. Skills are earned and chosen; traits are personality and are not chosen (except one swap on the wheel).
- A level-up feels like winning a jackpot.
- The card shows it all; changes happen in one window (Staff > Skills).

## Non-goals
- No union in rounds 1 to 3. It gets its own design (cameras, witnesses, steward, votes).
- No change to how machines find their way, only how fast.
- Nothing here works in HAL blocks: pace, experience and shows are off, so his scores stay comparable.

## What would make it a failure
- The show gets in the way of work or cannot be switched off.
- Two selectors with the same points everywhere: choices must hurt a little.
- A new company that cannot ship because everybody is a rookie.

## Rules

### Experience and levels
- Next level costs `10 + 10 x level` experience. At about 25 a shift: level 5 after about 6 shifts, 10 after 22, 20 after 84.
- Work Queue job: 1. Case-pick pallet: 3 (it takes about three times as long). Pallet taken off a trailer: 1.
- Jobs without a queue: repair 8, checkup 4, mess 4, cooling visit 10, truck checked 3, purchase order 3, HR meeting 6, supervisor talk 3. Anybody else: 2 per hour worked.
- A supervisor's lesson gives 10 at level 1, falling to 4 at level 20, times the same teaching, tiredness and mood factors as today. Coaching gives 2.
- The 0 to 100 Skill bar goes away; the level replaces it everywhere.

| | Level 1 | 5 | 10 | 20 |
|---|---|---|---|---|
| Hand work speed | 85% | 100% | 108% | 115% |
| Mistakes | 160% | 100% | 70% | 40% |
| Accident risk | 130% | 100% | 85% | 70% |
| Fair wage, share of the job's range | 0 | 0.375 | 0.75 | 1.25 |
| Late or missing (round 2) | 250% | 100% | 60% | 30% |
| Standing around (round 2) | 200% | 100% | 60% | 30% |

Straight lines between the columns.

### Skill points and trees
- Points = level, so level 5 has 5. Everybody has Warehouse Basics (9 skills, 18 points) and the tree of their job (6 skills, 14 points).
- **Paths:** a tree is columns of three skills. A yellow line runs from each skill to the one below it. A skill opens only when the one above it is FULL. Line dashed and dim = closed; bright yellow = open. A closed skill says which one has to be filled first. Nothing opens by points in the tree as a whole any more.
- Points can be taken back while the window is open; closing it makes them final. Retraining gives all points back for $1,000.
- A skill that belongs to a later round is drawn but says "Not available yet" and takes no points.

### The show
About 8 seconds, any click ends it: camera flies in, confetti, music, up to 6 free coworkers run over and cheer, Tug on the intercom. The skill point slides in from the left, the skill window from the right, they hit, the point bursts like glass and sits at the top of the window. Then the window is the real one.
- Never while something is being placed or a window is open: it waits, and after 60 seconds it becomes an alert card ("Eric reached level 4"), a click opens the skill window.
- One at a time. More waiting = alert cards.
- The game keeps running. The person steps off nothing: on a machine they are celebrated on the machine.
- Menu > Settings > LEVEL-UP SHOW: Every level (default) / Every 5th / Card only.
- Tug has seven lines (in `data.js`). Until Mr Savage records them they are shown as text only.

### People who are already there
They keep their level (1 to 5), start with 0 experience toward the next one, get their points to spend, and keep their traits. Applicants on the board at that moment become level 1.

### Hiring
Everybody at level 1, asking for rookie wages. A good survey score used to bring more experience; from round 2 it brings better traits. In round 1 it still brings more applicants, faster.

### Traits (round 2)
28 pairs, a good and a bad side, never both. Applicants get 2 or 3, at least one of each; up to 5 later. At every 5th level the wheel: put one trait on the table before the spin, or walk away before it. 55% good, 35% bad, 10% rare (half of those bad). Life adds traits too (list in the mockup). Moods no longer flip the middle trait. They replace the strengths and weaknesses on the Hiring Board. Rookies are late, stand around and now and then steal.

### More jobs (round 3)
With all points spent, one more job at levels 5, 10 and 15. The player picks the job; with Self-Starter they switch by themselves when their own job has nothing. Supervisor needs Born Leader. One current job at a time, plus a list of learned ones.

## Constraints
- All words, numbers and prices live in tested rules classes without a scene, as in the other people systems.
- Everything new is saved on the person; old saves must load.
- Icons and sounds are made by scripts in `Art/Tools`.
- Never hint in any text at the hidden rule about cooling maintenance.

## Approaches
1. **A level system beside the old skill number.** Least work, but two numbers that mean the same thing and drift apart.
2. **The level takes over; the old number is worked out from it** (chosen). One truth. The old field stays in the save and follows the level, so HAL's planner and sorting keep working.
3. **A general "effects" engine where every skill and trait is data.** Neat, but each of the 75 skills touches a different machine or service; the engine would only hide 75 special cases.

He picked the idea as shown; approach 2 is my call.

## My calls, for him to check
- FULL opens the next skill (not 1 point). It keeps the last skill of a line at 6 points, as before.
- Case-pick pallets give 3, so selectors do not fall behind reach truck drivers. To be measured.
- Hand work gets the 85 to 115%; driving speed only changes through skills.
- Closing the window makes points final.
- "Nose for Rats" works on the chance that rats move in, because rats in the game come from old rot and messes, not from the trailer.
- Skills of an employee only count while they are at work.
- Hype Man and Born Leader do not add up with a second person who has the same skill.

## Left to the builder
Exact motion of the show, sizes in the window, where on the roster the level sits.

## Rounds
1. Levels, trees of the four floor jobs + Basics, window, show. Plan: `../plans/2026-12-25-employee-skills-round1.md`
2. Traits, wheel, Hiring Board, rookie habits, theft.
3. More jobs, the other seven trees.
4. Union: own design first.
Each round is played by him before the next begins.
