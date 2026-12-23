# Accidents (no physics) - design, 2026-12-22

Status: approved by Mr Savage 2026-12-22. Only the fatigue fix is built; plan: `docs/superpowers/plans/2026-12-22-accidents.md`. Full physics (ragdolls, blood, hitting racks, broken product, building damage, a
maintenance shop) stays a later, separate project; see `FUTURE_IDEAS.md` and the `physics-system` skill.

## Why
Overworking people should have a cost you can see coming and prevent. A well-run warehouse should almost never have an accident.

## The gauge: RISK (0 to 100)
A new number on `EmployeeRecord`, filling up while someone works. The existing SAFETY stat (high = careful; shown since 2026-12-22 as a Careful / Careless tag, not a bar) stays and slows the filling,
so the two bars never mean opposite things under one name.

Per hour worked:
| Cause | Risk |
|---|---|
| Working | +4 |
| Fatigue over 50 | up to +8 (at fatigue 100) |
| Morale under 40 | +2 |
| On a machine | +1.5 |
| Overtime hours | everything above x1.5 |
| Safety stat | x1.3 (careless, 0) to x0.7 (careful, 100) |
| Missed break | +5 once |

What brings it down:
| Action | Risk | Cost to the player |
|---|---|---|
| Coffee (new) | -15, then -8, then nothing for that shift | about 10 min |
| Normal break (exists) | -25 | already scheduled |
| Lie down for an hour (new) | -50 | an hour of work |
| Send home (exists) | -60, as after any shift | the rest of the shift |
| A day off | back to 0 | |

## Odds, rolled once per game hour worked
| Risk | Chance per hour |
|---|---|
| under 70 | none |
| 70 to 89 | 3% |
| 90 to 99 | 10% |
| 100 | 25% |

25% instead of the suggested 50%: one game hour is 3 real minutes at 1x, so a full gauge gives about 12 real minutes on average to
react. A HUD alert (amber at 70, red at 90) names the person, with a click to fly there.

After any accident that person's risk is 0 and everyone else on shift drops 30 ("everyone is careful now"), so accidents do not chain.

### Simulated (2,000 runs of 60 days per row, one worker, nightly recovery fix below included; corrected 2026-12-22 to the rule as built)
| Worker | Accidents per 30 days |
|---|---|
| 5-day or 6-day week, breaks taken | 0 |
| 5-day week + 4 h overtime daily, ignored | 3.3 |
| Same, but the player steps in at 70 | 0 |
| 7 days, no break room, unhappy | 4.7 |
| 6 days + 4 h overtime, careless person | 6.3 |
The "everyone drops 30" rule, coffee and different traits were not simulated. Check the numbers again in the game.

## Done first (2026-12-22): fatigue never recovered on a normal week
`EmployeeStatSystem.DailyTick` added 15 per shift and only took 20 off on a full day off. Five shifts and two days off = +35 a week,
so a normal worker ended up at 100 for good. Now a worked day of a scheduled person also gives 10 back (`NightRest`; not on days off,
and not for unscheduled people, who never go home). A 5-day week settles between 0 and 25, a 6-day week climbs 10 a week to 80-100
after about two months, and daily overtime wears people out fast. This also stops normal workers from slowly losing pace.

## Severity
| | Share | What happens | Out | Cost | Morale, everyone on shift |
|---|---|---|---|---|---|
| Minor (bruise, bumped head) | 60% | falls, gets up, limps to the break room | 30 game min | $0 | -2 |
| Moderate (sprain, bad cut) | 30% | falls, helped up, goes home | 2 days | $500 | -4 |
| Serious (broken bone, torn muscle) | 10% | stays down, ambulance | 4 days | $2,500 | -8 |
Nobody dies. Off during HAL blocks, like breaks and pace.

## The scene
1. The roll only marks the person. The accident happens at the next moment they are between jobs and on foot
   (`BreakService.IsBetweenJobs`, `StepOffMachine`). This keeps pallets, lanes and orders from being stranded mid-task.
2. They fall (`Tripping` / `Fall Flat`), then lie there (`Laying Breathless`, `Fallen Idle`). All in `Anims/Injured` and `Anims/Tired`.
3. Moderate and serious: the camera glides over (`FreeLookCamera.ZoomOnto`), the game pauses, and a window says who, what, how long and
   why ("12 h shift, exhausted, missed a break"). Minor: an alert card only, no pause. This is a deliberate exception, asked for by Mr
   Savage, to the no-interruptions rule.
4. Up to two free workers nearby walk over and stand with them. Nobody is pulled off a job.
5. Serious: the ambulance comes through the gate, two paramedics walk in, load them on a stretcher and leave.
   Fallback after 60 game min, or with no gate or route: fade out and go home, so a stuck ambulance can never block the yard.

## Coming back
Person +10 morale, everyone on shift +5, a "Welcome back!" line, cheering and clapping (`CrewReactions` clips), then a short break room
party with the dance clips for whoever is free. Gotcha: the daily tick clears the injury itself and never raises `OnRecovered`; make it
call `Recover`.

## Assets
- Have: man and woman paramedic prefabs (`polyperfect/Low Poly Animated People`), the fall and lying clips, cheer / clap / dance clips.
- Missing: an ambulance and a stretcher.
- First version: the staff car (`EmployeeCar`, already drives in and out through the gate) in white with a red stripe and flashing lights,
  and a stretcher from simple shapes. Swap in a real model later.
- To check: whether the paramedic rigs play our clips.

## Build order (each step works on its own)
1. Fatigue recovery fix. DONE.
2. Risk gauge, alerts, coffee and lie down, shown on the employee cards.
3. Accident, severity, window, camera, morale, coming back. Someone going home just walks to their car.
4. Bystanders and the party.
5. Ambulance and paramedics. Last, because it is the most work and the game is complete without it.

Done means: a full player block where orders still ship, one forced accident of each severity seen through to the person's return, a save
and load while someone is injured, and no accidents for a crew on normal hours.

## Same work session, before this
Skill affecting speed on foot and on machines, and unhappy people warning you and then quitting (`EmployeeLifecycleService.Resign`
exists with no caller). Each needs its own short design first.
