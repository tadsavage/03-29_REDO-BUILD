# Shifts, Overtime, Morale, Traits — design (2026-12-10)

Tad gave free license on numbers ("plug in some guesses, we'll tweak it all later"). Every number below lives as a
named constant in the file named next to it, so a retune is a one-line edit.

## The week
- Game day 1 is a **Sunday**. Day of week = `(Day - 1) % 7`, 0 = Sun .. 6 = Sat (`GameWeek`).
- **Night** = a shift that starts at **17:00 or later, or before 05:00** (`GameWeek.IsNightStart`).

## Shift plans (`ShiftPlan`, on `EmployeeRecord`)
- Each person is an **8 h** or **10 h** employee. A shift block is **8.5 h / 10.5 h** on the clock: the extra 30 min
  is an unpaid lunch in the middle. Breaks: 15 min at +2 h, lunch 30 min in the middle, 15 min 2 h 15 m before the end.
- A plan = 7 start times (minute of day, or -1 = day off), Sun..Sat. A night shift runs past midnight into the next day.
- **Unscheduled people work around the clock** (old behaviour), so old saves and HAL blocks are unchanged. The Shift
  Manager shows a banner for them and an AUTO-SCHEDULE button.
- **48 h notice:** a confirmed change goes into `pendingShiftPlan` and takes effect on the first day that starts at least
  48 game hours after the confirm (`pendingEffectiveDay`). A person's FIRST plan takes effect at once.

## On and off duty (`ShiftDutyService`, switched off while HAL plays, like breaks)
- At shift end a worker finishes the current job (max 45 game min), steps off any machine, walks to the yard entrance
  and goes home (hidden, takes no work). At shift start they reappear at the entrance and go back to work / their machine.
- Off-duty people are treated like people on break everywhere work is handed out (`BreakService.IsOnBreak` also
  answers true for them).
- Pay: only on-duty hours are paid; overtime hours (asked OT or past the plan) at 1.5x. Unscheduled: old rule.

## Daily tick (`EmployeeStatSystem.TickDay`, at every game midnight, from `ShiftDutyService`)
- Fatigue +15 per 8.5 h worked (scaled by hours), overtime hours count double; the night at home gives 10 back (scheduled people only, 2026-12-22); a day off recovers 20.
- Skill / safety / injury as before. The old flat "-1 morale per work day" is replaced by the mood rules below.

## Morale changes you can see (`EmployeeMorale.Change`)
- Every per-person change of 1 point or more floats "+2 morale" (green) / "-2 morale" (red) over the head and plays
  `MoraleUp` (Kenney confirmation_002) / `MoraleDown` (Kenney minimize_004).
- Silent drift: every game hour morale moves 0.4 toward the average of the five feelings (next section). HAL blocks keep the old rule: `50 + 0.35 x mood` (15..85).

## Background mood (`moodBalance`, -100..+100, starts near 0)
- Daily: worked day with morale >= 70: +3; 55-70: +1; 30-45: -1; < 30: -3. Day off with morale >= 40: +1.
- Event hooks, not wired to anything yet (future): raise +15, promotion +20, pizza party +6, coworker death -25,
  discipline / suspension -12 (`EmployeeMorale.MoodEvent`).
- Shown as a centre-zero meter on the Employee List (key 4).

## The five feelings (built 2026-12-23, step 1 of the morale design)
Numbers: `MoraleRules` (pure, tested by `MoraleRulesTests`). Runtime: `EmployeeFeelings`. Saved in `EmployeeRecord.feelings`. Off in HAL blocks.
Resting morale = average of the five, +5 Upbeat / -5 Grumpy, + 0.1 x mood. One-off `EmployeeMorale.Change` hits are still quick jolts on top. Each midnight a feeling closes 15% of the gap to its target.

| Feeling | Rests at | Moves it |
|---|---|---|
| Safe | 50, 60 after 10 days without an accident, -15 when risk is 70+ at day end | crew accident -4 / -10 / -20 / -30 / -40 by size, missed break -3 |
| Paid | 45 at the going rate, +/-25 per 10% (never stored, read from the wage) | wage, skill level |
| Schedule | 40, +10 two days off in a row, +5 the shift they like; 20 with no schedule | wrong half of the clock -12 (x2 Creature of Habit), 6 days -12, 7 days -25, starts more than 2 h apart -10, under 40 h -10, overtime -2.5 an hour |
| Appreciated | fades 3 a day down to 20 | first coffee of the shift +4, sent home when worn out +6, back from an injury +12 |
| Fun | 25, 35 with a break room | order on time +0.5, late -2, party +6, backlog in their job -3, a death -15 |

- Lifts shrink above 40 (`MoraleRules.Add`). Older saves and new hires: the four stored feelings are filled in so that the average is the morale they already have.
- Shown in Staff Files ("Why they feel this way", reasons as tooltips) and as one line on the employee info card.
- Simulated (rules only, 500 people, wages 95-115% of the going rate, median morale on day 60): left alone 52, attentive (coffee every shift, 6 orders out a day) 62, that plus pay 10% over 65, 6-day week 47, 4 h overtime every workday 31, no break room and three missed breaks a shift 13.
- A new way to please or annoy people = one `EmployeeFeelings.Add(record, Feeling.X, amount)` call.

## Raises and quitting (built 2026-12-23, step 2 of the morale design)
Rules: `JobTalkRules` (pure, tested). Runtime: `JobTalkService` (every midnight, from `ShiftDutyService.OnNewDay`). Window: `JobTalkUI`. Saved in `EmployeeRecord.jobTalk`. Off in HAL blocks.

**Raises.** Someone asks after 5 days here if Paid is under 35 (more than 4% below the going rate), then again after 7 days or a new skill level. One request at a time in the crew, the worst paid first. They want 2% over the going rate, at least 5% more than now.

| Answer | Appreciated | After it |
|---|---|---|
| Yes | +15, mood +15, morale +5 | every quitting stage is cleared |
| Halfway | +5 | |
| Ask me in 3 days | 0 | they come back; then only yes, halfway or no. Not keeping it: -25 |
| No | -15 | Thick Skinned shrugs; most sulk (pace x0.9 for 2 days); Sensitive / Grumpy, or a second no, go to stage 2 and stay angry 4 days |
| No answer by the next midnight | -7.5 | as a no |

"Give a Raise" (info card and Roster Actions, Staff Files) offers one to anybody at any time.

**Quitting.** 1 Grumbling: morale under 35 at midnight. 2 Looking around: under 28 for 2 midnights (amber alert). 3 Notice: at stage 2, 20% a midnight (10% if morale is 35+), last day = tomorrow (red alert, a full raise keeps them). Under 10: 10% a midnight to walk out. At most one notice or walk-out every 2 days in the crew. Morale 40+ clears every stage.
Someone who quits gets `jobTalk.quitAtMinute`; `ShiftClock.ShouldBeWorking` is false from then on, so they finish the job (a night shift is finished first), walk out and leave the staff list once gone. Guards and office staff use the let-go walk. Coworkers lose 3 Fun.

Simulated, 10 people, 30 days, 200 crews each (quits per crew): left alone and always yes 0, left alone and always no 0.2, 4 h overtime every workday 0.8 (yes) / 1.3 (no), paid 10% under the going rate and always no 2.1, no break room and missed breaks 5.4 + 0.4 walk-outs.

## Remarks and treats (built 2026-12-23, step 3 of the morale design)
**Remarks.** `RemarkLines` = every line (tested: unique, 100 letters at most), `CrewRemarks` = when. Every 35 to 75 real seconds one person who is at work, on screen and not behind a window says something; not while paused, the same person at most every 3 minutes, no repeats while there is a choice. Unhappy people talk twice as often. Mood: stage 2+ = job hunting, sulking, stage 1 or morale under 45 = unhappy (about the feeling that bothers them most, or their job), 65+ = happy, else neutral. A new line = one string in `RemarkLines`.

**Treats.** `TreatRules` (tested) / `TreatService` / `TreatsUI` (Staff > Treats), saved in `SaveData.treats`, money line "Crew Treats".

| Treat | Cost | Who | Appreciated | Fun | Morale / mood at once |
|---|---|---|---|---|---|
| Donuts and coffee | $60 | at work now | +5 | | +1 / 0 |
| Pizza party (needs a break room) | $250 | at work now; floor crew 15 min in the break room after the job in hand | +8 | +10 | +2 / +3 |
| Family day | $2,000 | everyone on staff | +15 | +20 | +5 / +10 |

The same treat again within 3 days: half, then a tenth, then next to nothing; each one restarts the 3 days. Pizza counts half for someone whose Paid is under 30.
Simulated (200 people, average morale day 30 to 60): nothing 49, donuts every 3 days 50, pizza weekly 55, both 57, both + family day monthly 61, everything every day 55. 4 h overtime every workday 36, with donuts + pizza 45. Paid 10% under 39, with donuts + pizza 44.

## The Associate Insight Survey (built 2026-12-23, step 4 of the morale design)
`SurveyRules` (numbers, tested) / `SurveyLines` (every comment, tested) / `SurveyService` (runtime) / `SurveyUI` (Staff > Survey). Saved in `SaveData.survey` and `EmployeeRecord.surveyTalk`. Off in HAL blocks.

- **When:** needs an HR person on staff and 5 people who have been here a day. At most every 7 days. HR offers it with an alert; Not now = asks again in 7 days, no penalty.
- **Forms:** filled in at midnight, on the desk at 07:00. A feeling of 55+ = agree, under 40 = disagree (give or take 5). HR and injured people do not fill one in. The comment is about the worst feeling (or the best, for happy people); 3 in 4 let slip the job, shift, days here or a trait. Everything a comment claims about the person is checked first.
- **Follow up, 3 days:** Actions > Talk about the Survey, once per person per survey. The player puts the form they think is theirs on top, then:

| Answer | Effect |
|---|---|
| Listen | Appreciated +15, right form +30, and they say what bothers them most |
| Praise | Appreciated +10, Fun +5, right form double. Nothing if their worst feeling is under 25 |
| Promise to fix it | Appreciated +20. Three midnights later that feeling must be 5 better (or 45+), else Appreciated -30. For Appreciated itself the bar is 15 above the start: donuts are enough, nothing is not |
| Crack down | works 10% faster for a day, Appreciated -25, next form is all "Agree". With the right form, the whole crew's next forms give less away |

- **Score** = all answers averaged (agree 100, not sure 50, disagree 0). 60+: the Hiring Board holds 25% more people, fills 25% faster, applicants have 2 more years; "Share the good news" = crew Appreciated +5. Under 40: the opposite. Lasts 14 days or until the next survey.

Simulated (200 crews of 16, weekly survey, 60 days; middle score, average morale): nothing done 39 / 41, listen to everybody with the right form 54 / 50, praise 43 / 45, crack down on everybody 100 / 39, a good boss 76 / 59, 4 h overtime a day and 10% low pay 23 / 30. Promises kept when nothing is done (4,000 tries): Safe and Schedule about 97% (they recover by themselves in a crew that is treated normally), Fun 30%, Appreciated 5%, Paid 0%.

**Flirting (2026-12-23, talk only):** 33% of people are flirts. When one of them speaks there is a 40% chance they try it on with the nearest coworker within 12 m; 40% of pairs click. No effect on any number yet.

## Traits (2026-12-26: 27 pairs, 2 or 3 per person at hire, at most 5)
| Good | | Bad | |
|---|---|---|---|
| Overtime Vampire | Happy to stay late: overtime lifts morale. | Hates Overtime | Overtime hurts twice as much. May refuse and go home. |
| Shift Anchor | Any hours, any day, no complaints. | Creature of Habit | Odd shifts and moving start times hurt twice as much. |
| Upbeat | Good days count more, bad days less. | Grumpy | Bad days count more, good days less. |
| Tireless | Gets tired 25% slower. | Tires Easily | Gets tired 25% faster. |
| Thick Skinned | Morale knocks hurt 40% less. | Sensitive | Morale knocks hurt 40% more. |
| Homebody | Glad to be sent home early. | Needs the Hours | Hates being sent home early: rent is due. |
| Fast Learner | Gains 50% more experience. | Thick as a Pallet | Gains 25% less experience. |
| Human Timeclock | Never late, never a no-show. | Always Late | Late three times as often. The bus, the dog, the moon. |
| Safety First | Accident risk fills 25% slower. | Cuts Corners | Risk fills 25% faster, but works 4% faster. |
| Detail Oriented | Half the mistakes. | Butterfingers | Twice the mistakes. |
| Company Man | Praise counts double. Asks for raises half as often. | Always Broke | Asks for a raise twice as often. |
| Human Thermometer | The freezer does not tire them. | Always Cold | Cold rooms tire them 50% more. Has opinions about the thermostat. |
| Iron Stomach | Rot and floods? Keeps eating the sandwich. | Weak Stomach | Turns green twice as fast. |
| Peacemaker | Fights near them fizzle out half the time. | Hothead | Twice as likely to swing first. |
| Smooth Talker | Better luck in HR and in love. | No Filter | Says it out loud. Morale around them drops a little. |
| Snack Smuggler | Brings donuts once a week: +2 morale for everybody. | Snack Thief | Somebody's lunch is gone. Again. -1 morale for one person a day. |
| Breakroom Comedian | Breaks with them lift Fun. Terrible jokes. | Drama Queen | Breaks with them lower Appreciated. Heard something about you. |
| Neat Freak | Never clogs a toilet. Wipes the seat, too. | Slob | Clogs toilets twice as often. Leaves it for you. |
| Honest | Never steals, and tells you who does. | Sticky Fingers | A case goes missing now and then. |
| Rat Whisperer | Not scared, and catches one now and then. | Scared of Rats | Sees a rat, screams, gone for ten minutes. |
| Iron Bladder | Half as many restroom trips. | Tiny Bladder | Twice as many restroom trips. |
| Head Down | Slacks off half as often. | Phone Zombie | Slacks off twice as often. It was one video. |
| Lucky | Accidents come out one size smaller. | Cursed | The vending machine jams on them every other time. |
| Forklift Whisperer (rare) | Machines take almost no damage under them. | Poltergeist | Machines wear out 50% faster under them. |
| Local Legend (rare) | Everybody near them gains 20% more experience. | Main Character | Stops twice a shift to tell the story. All of it. |
| Golden Thermos (rare) | Coffee always works at full strength. | Decaf | Coffee does nothing. Nobody has told them. |
| Unbreakable (rare) | Cannot be badly hurt. | Walking OSHA Violation | Risk fills 50% faster. The hat is on backwards. |
- Roll: one good, one bad, and half the applicants a third. The third is good 30% / 50% / 70% of the time with a survey score under 40 / in between / from 70. Never the same pair twice. Rare ones only come from the wheel.
- People in old saves keep their three. Traits no longer change by themselves with morale or tenure.
- Human Thermometer: hours in rooms under 36 F do not tire them at all. Cursed: a vending machine jams on them half the time.

- Shift preference (separate from traits): 55% days, 30% nights, 15% either.

## Ask to Work Overtime (modal, 2 / 4 / 6 h)
- Base hit: 2 h -2, 4 h -6, 6 h -14 (morale < 40: x1.5). Loves Overtime: +3 / +2 / -2. Hates Overtime: x2 and refuses
  25% / 55% / 85% (+20% if morale < 40). Anyone below 25 morale refuses 30% of the time.
- A refusal: they clock out and go home now, and still take the hit.
- Overtime extends today's shift end (or starts now if off duty) by the hours chosen. OT hours are paid 1.5x and tire double.

## Send home early
- Morale < 35: +4 ("needed that"). 35-75: no change. Above 75: -1. Homebody +3, Needs the Hours -4. Unpaid.

## Schedule morale (shown on the grid before you confirm)
- A shift outside the person's preferred day/night: -2 when it is worked (Flexible 0, Creature of Habit -4). The block
  shows "-2 morale".
- Start times varying by more than 2 h across the week: -1 at confirm (Creature of Habit -2, Flexible 0), plus a red warning.
- Under 40 paid hours in the week: -3 at confirm, plus a warning (no part-timers yet).
- Only problems the new plan ADDS cost morale at confirm, so re-confirming the same plan is free.

## Shift Manager (key 5)
- Tab SCHEDULE: day pills Sun..Sat, a 24 h grid (night hours tinted), people down the left grouped by role then seniority
  (longest-serving first). Click an empty row to place a block, drag it to move (30 min snap), right-click to clear the
  day. 8H / 10H toggle per person. FILL WEEK FROM SUNDAY copies Sunday to every day. Footer: warnings, the morale cost
  of confirming, DISCARD / CONFIRM.
- Tab COVERAGE: people on duty per hour per role for the chosen day, and each person's weekly hours, overtime and pay.

## Mood you can see and feel (2026-12-15, Mr Savage: "real effect on the player experience", lots of visuals)
- **Work pace** (`WorkPace.For`): morale 0 -> x0.80, 50 -> x1.00, 100 -> x1.10; fatigue up to 50 costs nothing, 100 -> x0.75; clamped 0.60..1.15.
  Used for walking speed (`AgentAnimation.Walk`), animation speed, and the selector's hand-work waits (pick, grab, place, returns).
  Machines are NOT affected. HAL blocks always run at x1.00. Shown on the in-world employee banner: "Work pace 87% (tired, fed up)".
- **Body language** (`EmployeeBodyLanguage`, added to every employee by `AgentAnimation.Start`): code-driven bone offsets after the Animator.
  Tired (fatigue 55 -> 95) slumps and nods off, fed up (morale 42 -> 12) hunches and looks down, happy (morale 62 -> 88) stands tall and bobs in step.
  Standing gestures every 14-40 real s (more often the stronger the mood): yawn / stretch, fist shake / head shake, fist pump, each with an emote
  ("*yawn*", "#@%!", "Woo!"). Walking emotes: "Zzz", "Ugh.", "La la la~". Not while carrying, riding a machine or on break.
- Next (not built): crowd reactions (cheer / clap on an on-time ship, boo when a shift is short or someone is sent home), break-room dancing,
  Mixamo clips for these (Mr Savage is downloading), accident preview, fights.

## Accidents (built 2026-12-22)

Each hour worked with the risk gauge at 70 or more can end in an accident (3% at 70, 10% at 90, 25% at 100). 60% are small (30 min rest, $500), 29% medium
(home for 2 days, $2,500), 9% serious (ambulance, 4 days, $10,000), 1.5% a lost limb (ambulance, $25,000; half never work again, the others are back in
10 days), 0.5% death ($150,000). Crew morale drops 2 / 4 / 8 / 12 / 15 (a death also takes 25 off everyone's slow mood), everyone else's risk drops 30 because they are careful
for a while, and the hurt person starts again at 0. When they return: +10 morale for them, +5 for the crew, a short party. Off in HAL blocks.
The injury always fits its cause and the spot (their own machine, a rack within 3.5 m, a coworker driving within 10 m): the list is `AccidentInjuries.All`.
Food poisoning is separate from the risk gauge: 0.3% per break or coffee, 1% per party; 60% small, 40% medium.
Code: `AccidentRules`, `AccidentInjuries`, `AccidentService` (+ `.Scene`), `HurtBody`, `AmbulanceService`.

## HR, firing and romance (built 2026-12-23)

- **Write-ups:** Verbal > Written > Final > fired. Late, no-show, slacking, fighting, harassment, careless driving. Simulated: a normal crew gives 1.86 write-ups a week and
  0.01 fired in ten weeks, an unhappy crew 9.64 a week, a happy one 1.73. At most one small write-up a day (not in the simulation, so the real numbers are a bit lower).
- **Likability** 0-100: under 35 the crew cheers when they are fired, then it watches, gets angry, and protests for the most popular (up to two friends go home).
- **Romance**, once a day per pair (`RomanceRules`): crush > affair > couple > engaged > married. Simulated per 100 days: 10.5 affairs, 4.8 found out, 0.9 fist fights, 0.08 shootings,
  0.76 weddings; about 1 affair in 10 becomes official.
- An affair: pace x0.95. A break-up: Fun -15 for both, and for 7 days up to 25% more chance to stay home when the ex works the same shift.
- Married: one car, half as many raise requests, 0.08 x the chance to quit; 30% walk out when you fire the other one.
- A fist fight sends both to HR and hurts one (70% black eye, 30% broken nose). A shooting: ambulance ($10,000), 1 in 5 is fatal ($150,000), the shooter is gone, crew Safe -20 and mood -12.

## Supervisors, step 1: traits, respect and fear (built 2026-12-24)
`SupervisorRules` (numbers, tested) / `SupervisorLines` / `SupervisorService` (runtime, called by `HrService`). Saved on `EmployeeRecord.lead` and `.bossOpinions`. Off in HAL blocks. No supervisor = every factor is 1.

- **Two leadership traits** from two of six pairs: Mentor / Know-It-All, Fair / Plays Favorites, Cool Head / Hothead, Straight Talker / Pushover, Eagle Eye / Always On The Phone, Leads By Example / Clipboard Hero. Good chance per trait 38% at level 1, 70% at level 5.
- **Opinions** (0-100 respect and fear, per worker per supervisor) start at 45 / 20 and move 1.2 an hour on the same shift toward a target from the traits, the worker's own traits and a fixed "do they click". Being told off: -1 / +5, by a Hothead -6 / +12 and everyone within 12 m sees it.
- **Pace in sight:** respect up to +5% (+8% Leads By Example), no respect up to -4%, fear up to +10%. Afterwards respect fades over 60 game min, fear is gone at once.
- **Wandering off:** x0.25 in sight, x0.5 after a respected boss, x2 for 45 min after a feared one. Mistakes x0.6 near a Mentor, x1.3 when scared. Accident risk up to x1.25 when scared. An hour with them: respected Appreciated +0.6, feared Safe -0.6 and Fun -0.4.
- **Small things:** a Pushover lets 60% go, a favourite (1 in 4) gets away with 90%, and the others nearby resent it. Sight 15 m, Eagle Eye 22.5 m, On The Phone 8 m.

Simulated (2,000 workers per supervisor, settled opinions):

| Supervisor | Respect | Fear | Pace watched | 15 min later |
|---|---|---|---|---|
| Mentor + Leads By Example | 71 | 18 | x1.04 | x1.03 |
| Fair + Cool Head | 64 | 10 | x1.02 | x1.01 |
| Hothead + Eagle Eye | 38 | 66 | x1.06 | x1.00 |
| Hothead + Plays Favorites | 27 | 58 | x1.03 | x0.99 |
| Pushover + On The Phone | 25 | 4 | x0.99 | x0.99 |

## Supervisors, step 2: conversations (built 2026-12-24)
`SupervisorTalkRules` (numbers, tested) / `SupervisorTalkLines` / `SupervisorTalks` (runtime) / `SupervisorTalkUI` (the step-in card). Not saved while under way. No supervisor on shift, a Buyer, a guard, somebody off the clock or a HAL block = the old way.

- **Orders:** overtime, send home, and two visits from the Actions menus (Cheer Up, Get Moving). The nearest free supervisor goes; a busy one goes next. The worker finishes the job in hand (and a break) first. No free moment in 60 game min (overtime: until 10 before the shift ends) = settled the old way.
- **How it lands** = morale, respect, both people's traits and the order, plus luck of +-0.35: Glad 0.35 and up, Fine -0.20, Haggle -0.45, Sulk -0.65, Refuse -1.0, else a blow-up. Fear 55+ turns a no or bargaining into sulking, never a blow-up. Visits are never refused; each repeat the same day is 0.35 worse.
- **Overtime morale:** x0.5 glad, x0.75 fine and respected, x1.4 sulking, x1.6 forced, x0.25 with a bonus. Bargaining takes 2 hours off, unless the supervisor doesn't bargain.
- **Get Moving:** pace +8% glad, +5% fine, +2% sulking, for 90 game min.
- **A no or a blow-up** = card for 30 real seconds (stands still while paused): pay (an hour's wage per hour asked, at least $50; or the rest of the shift; visits: a coffee), drop it, or back the supervisor (overtime: they give in or walk out). No answer: Hotheads and most others insist, Pushovers drop it, Mentor / Cool Head / Leads By Example talk them round (about 35% + half their respect).

Simulated (6,000 mixed workers each, 4 h of overtime):

| Supervisor | Glad | Fine | Haggle | Sulk | Refuse | Blow up |
|---|---|---|---|---|---|---|
| Mentor + Leads By Example | 43% | 38% | 10% | 5% | 2% | 0% |
| Fair + Cool Head | 38% | 39% | 12% | 5% | 3% | 0% |
| Hothead + Eagle Eye | 13% | 20% | 0% | 51% | 0% | 14% |
| Pushover + On The Phone | 11% | 18% | 13% | 15% | 23% | 18% |

## Supervisors step 3: coaching, praise, lessons, focus (built 2026-12-24)
`CoachRules` (numbers, tested) / `SupervisorCoaching`. Off in HAL blocks; nobody is praised, coached or taught without a supervisor.

- **Skill = hand speed** (picking, receiving, forks; not driving or walking): x0.88 at 0, x1.00 at 45, x1.12 at 100.
- **Coaching** instead of a telling-off for a small thing: 35% normally, Mentor 70%, Hothead 0%, focus Teach +30, Push -25. Half as many mistakes for 8 hours, +0.3 skill; reckless: accident risk -10, safety +1.
- **Praise:** by themselves once a day per person; earned = 4 jobs or more today and not under the average of the job. Unearned lands worse; pets get it anyway.
- **Lesson:** 30 min side by side, one a day, part of the gain if cut short. By themselves they never take the only one for a job, and pick the least skilled.
- **Coffee** for people in sight at risk 80 (Safety 60, Push 90), 2 a shift at most.
- **Focus:** Push +3% pace, +10% risk, less fun; Teach more lessons and coaching; Safety risk -25% in sight; Morale more praise and fun, less fear.

Calculated (rules only, not the game): skill of somebody starting at 20, with a lesson on every working day. Only working gives +0.5 a day.

| Supervisor | One lesson at 20 | at 70 | after 5 days | 10 | 20 | 40 |
|---|---|---|---|---|---|---|
| Mentor | 2.8 | 1.6 | 36 | 49 | 73 | 100 |
| neither | 1.8 | 1.1 | 31 | 42 | 61 | 90 |
| Know-It-All | 1.1 | 0.6 | 28 | 35 | 49 | 74 |
| no supervisor | | | 22 | 25 | 30 | 40 |

## Bathrooms, clogs and puddles (built 2026-12-24)
`BathroomRules` (numbers, tested) / `BathroomService` (visits) / `MessService` (messes, saved in `SaveData.sanitation`) / `CleanupService` (sanitation, plumber) / `MessUI`. Off in HAL blocks. Floor crew only; office people do not go.

- **When:** 30 to 200 game min after they start, then every 190 to 280: about twice in 8 hours, only between two jobs. In line up to 20 min.
- **Per visit (Fun, Appreciated):** dingy -0.8 / -0.8, modern 0 / 0, executive +1 / +1.2 and 40% a shoe shine +1 / +0.5. No bathroom, after 3 days of warning: outside, -2 / -2.5. Gave up in line -0.5 / -0.7.
- **Clogs per visit:** dingy 2.5%, modern 1.2%, executive 0.3%. The puddle grows one square every 8 game min, 18 at most.
- **Walking through it:** -1.5 / -2.5 once per puddle per 30 min, at most 10 points a day; 3% slip (small accident).
- **Cleaning:** sanitation on shift is free; a plumber is $600 and takes 90 to 150 game min.

Simulated (rules only, not the game; 400 people, 5 days of 8 hours, settled after 60 days), against a crew nobody bothers:

| | No bathroom | Dingy | Modern | Executive |
|---|---|---|---|---|
| Morale | -10 | -7.5 | -1 | +5 |
| Clogs a week, 12 people | | 3.0 | 1.5 | 0.4 |

## Vending machines (2026-12-24)

Code: `VendingRules` (tested). Off in HAL blocks. At the start of an ordinary break people may buy one thing; the chance depends on what is in the machine and what they like.

- Junk feels -1, okay +1, good +3, a favourite adds to it, the same thing again and again takes away. A good or bad day at the machine counts for at most 4 points per person per day. It goes to Fun, half of it to Appreciated.
- An empty machine: -2, once a day. 1 item in 20 gets stuck and is kicked loose.
- Simulated (rules only, 20 people, 14 days, Fun starts at 35): junk $196 a day, Fun 27.6; good food $50 a day, Fun 51.4.

## Supervisors step 4: trouble (built 2026-12-24)

Numbers in `TroubleRules` (tested). Every worker holds a grudge (0-100) per supervisor: respect lost counts double, respect earned takes it off again. Per hour: +1.2 no respect, +0.6 feared (slower the higher it is), -1.5 decent boss. Favourites never hold one.

| What | When |
|---|---|
| Jealousy | a favourite gets praise, a lesson or a blind eye: respect -2 for everybody within 12 m |
| Complaint | grudge 40+, 15% an hour, one a day per supervisor, once in 4 days per person. Ignored 3 days: grudge +10, Appreciated -6 |
| Prank | grudge 50+, 12% an hour, one a day per supervisor. Caught 15% (Eagle Eye 40%, Always On The Phone 3%) |
| Looking for another job | grudge 70+ two midnights in a row; a raise takes 30 off |
| Talk (one answer a day) | 28-40% of one weakness; gone at 100%, 3 in 10 become the good side |
| Course | $1,500, 60%, once a week, away for the shift |
| Warning | bad sides off for 3 days, Appreciated -10 |
| Back them | supervisor +6, everybody who complained -8 and grudge +10 |
| Turnaround | respect 62+ and 2 to 5 days together with a boss with good sides: a bad trait turns good, one HR step off |
| Stops a fight | 65%; Cool Head 90%, Pushover 30%; a failed try catches a punch half the time |

Simulated (rules only, 10 people, one supervisor on every shift, the player does nothing): complaints by day 14 / 21 and people looking for another job by day 14 / 21.

| Supervisor | Complaints | Leaving |
|---|---|---|
| Hothead + Plays Favorites | 9 / 16 | 9 / 10 |
| Hothead | 6 / 11 | 0 / 0 |
| Pushover + Always On The Phone | 8 / 15 | 0 / 5 |
| Plays Favorites | 8 / 15 | 0 / 2 |
| Hothead + Leads By Example, or two good sides | 0 | 0 |

## Maintenance shop, round 1: wear, repairs, PMs (built 2026-12-25)

Numbers in `MaintenanceRules` (tested). Off in HAL blocks. Every jack, dock stocker and reach truck has damage 0 to 100; 100 = broken. Driver mistakes (hits, congestion, fatigue, traits) come in round 2: until then only driving wears a machine.

- Wear 0.8 per hour of driving, so about 125 hours of driving from new to broken without a PM. Worn from 60, smoke and squeaks from 85. Machines out of an older save start at 0 to 30.
- A broken machine finishes the job in hand first. A mechanic gets it limping (10 min, half speed), drives it into a bay, repairs it and drives it out. Cannot get in = fixed where it stands, twice the time.
- PM: off / 3 / 7 / 14 days, 7 to start with. Damage back to 0. Never while the machine works, never the last one of its kind while there is work for it.
- A skilled mechanic is faster (the `GrowthRules.HandPace` rule). Mechanics earn $22 to $34 an hour.

| | Pallet jack | Dock stocker | Reach truck |
|---|---|---|---|
| Repair, parts | $150 | $600 | $1,200 |
| Repair, time in the bay | 60 min | 120 min | 180 min |
| PM, parts (60 min) | $50 | $100 | $150 |
| Outside mechanic (3x, no shop needed, 3 to 6 hours to get here, 45 min a machine) | $450 | $1,800 | $3,600 |

## Security guard patrol (built 2026-12-25)

Every number is in `Resources/GuardBehaviorData` (open it in the Inspector, changes work while playing). Off in HAL blocks.

- A hit: 2 points off Appreciated, off Fun in the break room. At most one per worker in 4 game hours and two a day. `hitsPerDay` 0 = guards never bother anybody.
- Hits: speed ticket, notepad on a person, tip-toe ending, badge check, confiscated drink or cone, sniffing round people on a break. No hit: salute, cigarette, nightstick.
- Measured in Play: two guards, 9 workers, 4.7 game hours = 8 hits, so one guard costs a worker about 0.7 hits, 1.4 points of Appreciated, a shift. Morale is the average of five feelings, so that is about 0.3 points of morale.
- The design said 4 points. A rough simulation with that gave 5 to 9 points of morale lost in three weeks with a crew of 8, too much for a joke.

## Levels, experience and skills, round 1 (built 2026-12-25)

Numbers in `GrowthRules`, skills and texts in `SkillBook`, both tested. Off in HAL blocks (no experience, every skill counts as nothing). This replaces "every day of work adds 0.5 skill".

- Everybody is hired at level 1, top is 20. From level L to the next (changed 2026-12-27): 70, then 120, 150, 180 and 30 more each time. 1 point for each level gained: none at level 1, the first at level 2 (changed 2026-12-26).
- People in an old save keep their level and start at the bottom of it, with one point for each level above 1.

| Work done | Experience |
|---|---|
| Picking trip (one task) | 8 |
| Any other job in the Work Queue | 1 |
| Pallet off a trailer | 1 |
| Repair / checkup | 8 / 4 |
| Cooling unit visit | 10 |
| Mess cleaned up | 4 |
| Truck checked at the gate | 3 |
| Purchase order | 3 |
| HR meeting | 6 |
| Talk held by a supervisor | 3 |
| Lesson, for the one who learns | 10 (level 1) to 4 (level 20), times the teacher |
| Coached after a mistake | 2 |
| Showing up, everybody | 3 for each full hour on the clock (12 hours a day at most) |

- Work (the rows above, not lessons or coaching) counts up to 12 a day. The awards still rank all of it.
- Below the crew's average level: everything counts x1.5.
- Aim (Mr Savage): everybody reaches level 2 within a three day demo (2 to 3 days at 3x), later levels about day 6, 11, 17.

| Level | 1 | 5 | 10 | 20 |
|---|---|---|---|---|
| Hand work (picking, receiving, forks, repairs) | 85% | 100% | 108% | 115% |
| Mistakes | x1.6 | x1 | x0.7 | x0.4 |
| Accident risk | x1.3 | x1 | x0.85 | x0.7 |
| Fair wage, share of the job's range | 0% | 37.5% | 75% | 125% |

- Trees: Warehouse Basics for everybody, plus Order Selector, Reach Truck, Dock Stocker and Receiver. Other jobs only have Basics until round 2. A skill opens when the one above it is FULL.
- Points spent can be taken back until the window closes. Starting over costs $1,000 (money line "Training").
- Golden Stamp: 1% off purchase orders, and every refund gives back only what was paid. Damage Detective pays into the income line "Vendor Claims".

## Traits, the wheel, rookie habits, theft: round 2A (built 2026-12-26)

Numbers in `TraitRules`, effects in `TraitEffects`, what happens by itself in `TraitLife`, the wheel in `TraitWheel` / `TraitWheelUI`. Off in HAL blocks.

- Wheel: one spin at level 5, 10, 15 and 20. One trait goes on the table: 55% good, 35% bad, 10% rare (half of the rare ones are bad). Walking away uses up the spin.
- Life: at most one change a week per person, and half the time it does not stick. Back from an injury: Safety First or Cursed. Broken promise: Grumpy. 10 shifts with overtime: Overtime Vampire (morale 50+) or Hates Overtime. Broke up a fight: Peacemaker. Lost a fight: Hothead. 5 days beside rot: Iron Stomach. Met a rat up close: Scared of Rats. It turns the other side of the pair round, or adds one while there are fewer than five.
- Level: late and not there x2.5 at level 1, x1 at 5, x0.6 at 10, x0.3 at 20. Standing around x2, x1, x0.6, x0.3. With traits and moods together never over 35% per shift.
- Theft: 5% per shift for Sticky Fingers, 1% for anybody under level 5, never for Honest. One real case off a stocked pick face (never the last one), at most one a day in the building. Seen by a supervisor or a patrolling guard within 15 m: 50%. An Honest person at work: another 50%. Alert at 07:00 the next day. Named = HR, straight to a final warning.

Simulated, a crew of ten with a supervisor, per week (`TraitRulesTests.TwoWeeksOfRookiesAndVeterans`, the rules only, not the game):

| Crew | Write-ups | Late | Not there | Standing around | Stolen (thief named) | Fired |
|---|---|---|---|---|---|---|
| Rookies, before 2A | 1.15 | 0.43 | 0.07 | 1.04 | 0 | 0.00 |
| Rookies now | 1.45 | 0.63 | 0.11 | 1.32 | 0.34 (0.10) | 0.01 |
| Level 10 | 0.80 | 0.28 | 0.05 | 0.62 | 0.15 (0.04) | 0.01 |
| Unhappy, tired rookies | 4.72 | 3.13 | 0.77 | 9.20 | 0.33 (0.11) | 0.04 |

## Fires (built 2026-12-26)

Numbers in `FireRules`. Off in HAL blocks.

- Never in the first 5 days and never two at once. Per cigarette 0.21% in the break room, times how careless, unhappy and tired the smoker is. Per hour: cooling unit 0.010% (x3 overdue, x2 broken; hidden from the player), shop 0.020% (more with broken machines waiting), rats 0.004% each.
- Simulated (`FireRulesTests`): a decent crew has a fire every 25 to 45 days, a careless and miserable one every 8 to 16 days.
- Spread per game minute: 28% to something that burns, 9% over a room's floor, 5% over the open hall, chemicals x1.7. With his own rooms: 6 to 11 squares burning after 15 minutes, 15 to 23 squares if nobody comes.
- Things are lost at half their burning time (furniture 14 min, stock 20, chemicals 26, cooling unit 40). Put out earlier = saved.
- Up to 3 people fight, 4 squares per extinguisher, full again the next morning. 3% per square to get hurt, double over 60 risk.
- 911 after 5 minutes, at once for chemicals and the roof. $1,200 a visit, $10,000 with chemicals; an ambulance trip is $500 on top of the medical bill.
- After it: Safe -5 for everybody there. Appreciated +5 for whoever fought it, +10 if they put it out before the fire department.

## Podium and daily awards (built 2026-12-26)

- Score = work per hour against the normal for the job, scaled by the hours worked (full weight from 8 h), plus points for deeds from the Staff File (a fire put out counts most). Pace counts up to 3x normal. Jobs paid by the hour count as 0.8 of normal.
- Session for the podium: at least 60 worked minutes in total, else the save keeps the previous one.
- Daily awards at midnight need 120 minutes worked; Most Pallets at least 3, Most Cases at least 10. The list keeps 60 days, records stay for good.
- Awards change no feelings, pay or levels.

## Litter and the sanitation porter (built 2026-12-24)
`LitterRules` / `PorterRules` (numbers and order of jobs, tested) / `LitterService` / `PorterService`. Off in HAL blocks.

- **Dropping:** 0.5 (morale 100) to 1.8 (morale 0) pieces per person per hour. With a can within 20 m it goes in the can, else it may land on the floor: 15% to 90% by morale. Tidy / Organized x0.3, Disorganized / Cuts Corners x2.5.
- **Morale:** 3 or more pieces within 8 m cost 1 point an hour (half Safe, half Appreciated), at most 4 a day.
- **Dumpsters:** picked up at 05:00 from 20 pieces on. Garbage costs $60; plastic and wood bring in money.

Simulated (rules only, not the game; 12 people, 8 hours), pieces on the floor:

| Crew | No can nearby | Can nearby 60% of the time |
|---|---|---|
| Good | 32 | 14 |
| Average | 94 | 39 |
| Bad | 182 | 74 |
