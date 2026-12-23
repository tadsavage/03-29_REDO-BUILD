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
- Silent drift: every game hour morale moves 0.4 toward `50 + 0.35 x mood` (so 15..85).

## Background mood (`moodBalance`, -100..+100, starts near 0)
- Daily: worked day with morale >= 70: +3; 55-70: +1; 30-45: -1; < 30: -3. Day off with morale >= 40: +1.
- Event hooks, not wired to anything yet (future): raise +15, promotion +20, pizza party +6, coworker death -25,
  discipline / suspension -12 (`EmployeeMorale.MoodEvent`).
- Shown as a centre-zero meter on the Employee List (key 4).

## Traits (3 per person, rolled at hire or the first time an old save sees them)
| Good | Bad | Effect |
|---|---|---|
| Loves Overtime | Hates Overtime | OT ask: happy (+) / big hit and may refuse |
| Flexible | Creature of Habit | off-preference shift & start-time variance: no hit / double hit |
| Upbeat | Grumpy | daily mood gains x1.5 & losses x0.5 / the reverse |
| Tireless | Tires Easily | fatigue x0.75 / x1.25 |
| Thick Skinned | Sensitive | morale losses x0.6 / x1.4 |
| Homebody | Needs the Hours | sent home early: +3 / -4 |
- Roll: 65% one good + two bad, 20% two good + one bad, 15% three bad. Three different pairs.
- The MIDDLE trait wavers with morale: good side at morale >= 60, bad side below 40, unchanged between.
- Growth: each day with mood >= +30 and 10+ days of tenure, 5% chance one bad outer trait turns good, but at least one
  outer trait always stays bad. Mood <= -30: 5% chance a good outer trait turns bad.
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
