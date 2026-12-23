# HR office, discipline, likability and romance - design, 2026-12-23

Status: APPROVED by Mr Savage and BUILT 2026-12-23, all four steps. The numbers below were first guesses; the real ones are in `HrRules` / `RomanceRules` and in `Shifts_Morale_Traits_Design.md`.
Built the same day, ahead of this: ruder survey and floor lines, crumpled forms with drawings, flirting (talk only, no effect yet).

## Why
Mr Savage wants the crew to feel like real, rude, funny warehouse people whose behaviour has consequences the player can watch. It stays a side system:
a warehouse without HR must still run.

## What is there already
| Needed | State |
|---|---|
| HR and Supervisor jobs | can be hired; HR only runs the survey, Supervisor does nothing |
| Shifts, arrival by car, time clock | built, but nobody is ever late or absent |
| An office | the Buyer's Office is a finished pattern to build the HR office from |
| Clips: fist fight, uppercut, groin kick, shove, insult, taunt, laughing, clapping, cheering, dying, arguing | in the project |
| Fired people turning red, driving to the gate, yelling at the guard | built |
| Camera flight + pause + window | built for accidents |
| Ambulance, injuries, death, 4 days off | built |
| History per person, raise requests, broken promises, survey talks | saved, so people can bring up things that really happened |

## Build order
Each step is playable by itself. Romance is last because its trouble (harassment, fights) needs discipline to exist.

### Step 1. HR office, supervisors and write-ups
- **HR office** in Build > Break room & offices: desk, her chair, a chair across from it, filing cabinet. HR works a normal shift there.
- **Supervisor** walks the floor slowly, stops, watches. They only catch what happens within about 15 m and in sight. More supervisors catch more.
- **What gets you written up**

| Infraction | How the game knows | Starts at |
|---|---|---|
| Late | NEW: a small daily chance, higher with low morale and tiredness | verbal |
| No-show | NEW: same, rarer | written |
| Reckless | caught working with a high risk gauge, or hurt a coworker | verbal / written |
| Inaccurate | NEW: a wrong case, caught by a supervisor. On paper only at first: stock and orders are not touched | verbal |
| Slacking | caught standing around with work waiting | verbal |
| Sexual harassment | keeps flirting with somebody who said no | written |
| Fighting | step 4 | final |
| Gun, serious violence | step 4 | fired on the spot |

- **Ladder:** verbal warning > written warning > written warning level 2 > final warning > termination. 14 clean days take one step off.
- **The document** (Staff files > HR file, on crumpled paper like the survey): name, job, date, time, infraction, what happened, level, both
  signatures, and the employee's comment.
- Goal: about 2 write-ups a week in a crew of 16 that is treated normally, more in an unhappy one.

> EMPLOYEE COMMENTS: *"Take this write-up and shove it up your ass. Sideways. Laminate it first."*
> EMPLOYEE COMMENTS: *"I'm sorry. You're right. I'll set two alarms. And ask my mother to call."*

### Step 2. The meeting
- The supervisor walks the person to HR. HR not there: sent home, and they see HR first thing when they are back.
- Time stops, the camera flies to the office, HR behind the desk, the employee across from her. Speech boxes: what happened, why, what will you do
  about it. Then both sign.
- About 20 answers per question to start with, picked by morale, what they did and what really happened to them. "I've asked for a raise twice" is only
  said by somebody who has.
- Moods: sorry, sad, angry, funny, blaming, crying. Very unhappy people can quit at the desk.
- **My addition, the boss decides:** sign it, let them off, or go one step harder. Otherwise the player only watches. The crew notices favourites.
- **Pausing:** the project rule is "no interruptions", and this breaks it on purpose. So: a Skip button, and a setting "Only show me final warnings and
  firings". Two meetings never run back to back; the second waits an hour.

### Step 3. Likability and the walk of shame
- New stat **Likability** 0-100, shown on the info card. Rolled from traits, moves with behaviour.
- **Fired:** people nearby step off their machines and go to the exit. Nobody leaves with a load in the air or in their hands. About 10 game minutes, so
  it costs real work.

| Likability | The crew | Morale |
|---|---|---|
| under 35 | claps, laughs, points, dances | up |
| 35 to 65 | a few watch, some shadow-box | no change |
| over 65 | angry, yells at the office | down |
| over 85 | protest: their best friends go home for the day | down a lot |

- Unions: parked in FUTURE_IDEAS.md, as asked.

### Step 4. Romance, jealousy and marriage
- All adults, any gender. The flirts and the "do they click" answer built today are the seed.
- **Crush > affair > couple > married**, over days, only between people who share shifts. Some are already taken outside work, some see two people at once.
- **An affair is mostly bad for work:** long breaks together, slower work, gossip in bubbles. Nothing explicit is ever shown: two people walk behind a
  trailer and hearts and laughing come out.
- **Found out:** yelling, then sometimes a fist fight (write-up, injuries). Very rarely somebody waits in the parking lot with a gun: one shot, no gore,
  ambulance, the shooter is gone for good. Target: at most once in about 100 days.
- **Break-up:** both lose Fun, and refuse to share a shift for a week.
- **It lasts** (about 1 in 8 affairs): official couple, then a warehouse wedding with arch, rice, cake and dancing pallet jacks. Married people arrive in
  one car, want the same shift, ask for raises less and almost never quit. Fire one, and the other may walk too.

## Approaches considered
1. **One big system at once.** Rejected: too much changes together to see what is broken.
2. **Romance first.** Funniest early, but fights and harassment would have no consequences until later.
3. **Discipline first, in the four steps above. Recommended.**

For catching people: every infraction found automatically, or only what a supervisor sees. The second is what was asked for and gives supervisors a reason to exist.

## Rules
- Off in HAL blocks, like the other people systems.
- Never takes the last person who can do a job off a running order.
- Everything is saved; a save made in the middle of a meeting comes back with it still to do.
- Lines are plain lists, so more can be added any time.

## Open, for later
- A "clean language" switch. Swearing and adult jokes have to be declared on Steam, and some streamers will want it off.
