# Morale, raises, quitting and the Associate Insight Survey - design, 2026-12-23

Status: STEP 1 (five feelings) approved and BUILT 2026-12-23; its real numbers are in `Assets/_Project/Docs/Shifts_Morale_Traits_Design.md` and replace the first guesses below. STEP 2 (raises and quitting) approved and BUILT the same day, numbers in the same file. STEP 3 (remarks and treats) approved and BUILT the same day. STEP 4 (survey) approved and BUILT the same day; new against this text: in the talk window the player picks which form is theirs, and the 3-day countdown is an alert card instead of a strip.

## What is there today
| Piece | State |
|---|---|
| Morale 0-100, slow mood meter, traits | built |
| Bars, "+2 morale" popups, slumped or bouncy walk, gestures, moods in the Roster and widget | built |
| Effect on play: walking / hand-work pace x0.80 to x1.10, overtime refusals, accident risk under 40 | built |
| Raised by: on-time order +1, back from injury, overtime for people who love it, being sent home when worn out | built |
| Lowered by: overtime, missed break -5, bad shifts, schedule changes, crew accidents | built |
| Raise, promotion, pizza party, discipline | only a number in an enum, nothing calls it |
| Quitting | `EmployeeLifecycleService.Resign` exists, nothing calls it |
| Asking for a raise, changing a wage after hiring | does not exist |
| Donuts, pizza, family day | do not exist (only coffee for one person, and the welcome-back party) |
| HR and Supervisor | can be hired, do nothing |

### The main fault: everyone ends up at 50
Morale moves 0.4 an hour (about 10 points a day) back toward the middle, so knocks and boosts are gone in a day. Today's rules, simulated for
2,000 people on a 5-day week (10% / middle / 90% of people):

| Situation | Day 7 | Day 30 |
|---|---|---|
| Quiet, started at 90 | 49 / 52 / 55 | 52 / 54 / 63 |
| Quiet, started at 30 | 47 / 50 / 53 | 50 / 53 / 56 |
| 4 h overtime every workday (-6) | 48 / 50 / 53 | 49 / 52 / 54 |
| 6 h overtime every workday (-14) | 33 / 33 / 36 | 21 / 24 / 31 |

So people almost never get unhappy enough to quit, lowballing a new hire costs nothing after a few days, and a survey would say the same thing about
everyone. This has to be fixed before quitting or surveys can mean anything.

## The idea: five feelings, and the survey asks about exactly those
Each person gets five feelings, 0 to 100. **Morale drifts toward their average** instead of toward 50. The survey has one question per feeling, so
it always agrees with morale and also says what to fix.

| Feeling | Survey question | Up | Down |
|---|---|---|---|
| Safe | I feel safe here. | days without an accident, breaks taken | accidents, own risk gauge over 70, missed breaks |
| Paid | I am paid fairly. | wage above the going rate | wage below it; the going rate rises with skill, so good people outgrow their pay |
| Schedule | My schedule works for my life. | preferred shift, days off together | overtime, wrong shift, start times that jump around |
| Appreciated | My boss makes me feel appreciated. | praise, raises, treats, follow-up on a survey | fades 3 a day by itself, broken promises, being shouted at |
| Fun | This job is fun. | break room, orders out on time, parties | backlog, coworkers quitting |

Nobody looking after the crew: Safe 60, Paid 45, Schedule 50, Appreciated 20, Fun 35 = morale **42**. More unhappy than happy, as in a real warehouse.
A hands-on boss can hold 65 to 75. Over 80 needs good pay as well as attention. The existing one-off hits stay as quick jolts on top.

## How the boss finds out
From free to effort: posture and gestures (built) -> remarks in speech bubbles -> an alert when someone is at stage 2 or 3 below -> talking to them -> the survey.

## Asking for a raise
- **When:** at least 5 game days here, Paid under 35, and either a skill level gained or 7 days since they last asked. One request at a time in the whole crew.
- **How:** an alert card, "Dale wants a word about money". Click = a small window with their wage, the going rate, what they ask and their record. The game does not pause.

| Answer | What happens |
|---|---|
| Yes | wage up, Paid and Appreciated up |
| Meet halfway | wage up by half, Appreciated slightly up |
| "Ask me in 3 days" | nothing now; keep the promise or Appreciated -25 |
| No | Appreciated -15, and they react by trait |
| Ignored for a day | counts as No with half the hit |

After a No: a Thick Skinned person shrugs, most people sulk (pace -10% for 2 days), a Sensitive or Grumpy person goes straight to stage 2 below. A second No does that to anyone.

## Quitting
| Stage | Trigger | What the player sees |
|---|---|---|
| 1 Grumbling | morale under 35 for a day | remarks, mood chip |
| 2 Looking around | under 28 for 2 days | amber alert: "Dale was seen updating a resume" |
| 3 Notice | at stage 2, 20% each midnight | red alert, last day in 2 days; a raise or a good talk can still turn it around |
| Gone | the notice runs out | finishes the shift, says a parting line, drives off; in the files as Quit |
| Walks out | under 10, 10% each midnight | same, without notice |

Fairness: at most one new notice every 2 days in the whole crew, nobody leaves in the middle of a job, and morale back over 40 clears every stage. A quit costs coworkers a little Fun.

## The Associate Insight Survey (AIS)
Needs an HR person on staff, which gives that role its first job. Always optional.

1. **Offer.** With 5 or more people, about every 7 game days: "HR recommends an Associate Insight Survey." Start it, or Not now (no penalty).
2. **Results the next morning.** A stack of paper forms on screen. Click the top one to send it to the back. Each has the five questions with a hand-drawn X on Agree / Not sure / Disagree, and a comment. No name.
3. **Clues.** The comment comes from the person's worst feeling (or best, for happy people) and lets slip their job, shift, days here or a trait.
4. **Follow up.** A strip at the top: "Follow up on the survey, 2d 14h left" (3 game days). Every employee's Actions menu gets "Talk about the survey":

| Style | Effect |
|---|---|
| Listen | Appreciated +15, and they tell you their worst feeling |
| Praise | Appreciated +10, Fun +5; does nothing if they are really angry about something |
| Promise to fix it | +20 now, and that feeling must be better in 3 days or -30 |
| Crack down | pace +10% for a day, Appreciated -25, and **their next survey lies**: everything perfect, "Please stop asking" |

   The right person listened to = double effect. Cracking down on the right person = "How did you know it was me?", and the whole crew writes fewer clues next time.
5. **The score**, 0 to 100, is the average of the answers. It also shows as stars on the job site **InDread**.

| Score | Until the next survey, 14 days at most |
|---|---|
| 60 or more | 25% more applicants, better skilled; crew Appreciated +5 when you share the news |
| 40 to 59 | nothing |
| under 40 | 25% fewer applicants, weaker ones |

Fear therefore gives a great score and an unhappy crew that quits anyway. That is the joke and the lesson.

## Treats and events
Bought from the Staff department. A repeat within 3 days works half as well, then hardly at all.

| Event | Cost | Feelings |
|---|---|---|
| Donuts and coffee | $60 | Appreciated +5 |
| Pizza party | $250 | Appreciated +8, Fun +10; 15 min in the break room |
| Family day | $2,000 | Appreciated +15, Fun +20 |
Pizza for someone whose Paid is under 30 counts half and earns a remark. Later: vacation, health benefits, promotions, supervisors who keep Appreciated from fading.

## Voice (samples; the real list needs about 100 lines so they do not repeat)
**Remarks, unhappy**
- "Doing good work here is like wetting your pants in dark jeans. Warm feeling, nobody notices."
- "I've had better breaks in my leg."
- "They said we're a family. Mine also doesn't pay me."
- "I'm not saying it's slow, but my lunch has seniority."
- "The forklift gets serviced more than I do."
- "I'd call in sick, but I'm saving that for when I'm happy."

**Remarks, happy**
- "I smiled at work today. HR is looking into it."
- "Best job I ever had. I sold fireworks out of a hearse, so."
- "I told my wife I love it here. She wants me tested."
- "New pallet jack smell. You can't buy that."

**Survey comments, with the clue in brackets**
- "Us loaders get screwed every weekend because nobody is here to do putaways. But sure, ask me if it's FUN." [dock stocker, weekends]
- "I walked eleven miles today for soup. SOUP." [order selector]
- "From up here I can see everything. Mostly people not working." [reach truck]
- "I count the boxes. The boxes are fine. I am not." [receiver]
- "Three starts this week: 6, 10 and 4. My dog thinks I'm a burglar." [start times move around]
- "Thanks for the pizza. I'll pay rent in pepperoni." [underpaid]
- "Saw a man leave in an ambulance. He looked relieved." [Safe]
- "I'd work here for free. Please don't tell payroll." [happy]
- "Everything is perfect. Nobody told me to write that." [was cracked down on]

**Quitting:** "Take this job and shove it... in lane 2B, where I put everything else."

## Build order (each step works on its own)
1. Five feelings, morale follows them, shown as "why" on the employee card. Simulated first.
2. Raises and quitting. Needs a way to change a wage.
3. Remarks and treats.
4. Survey: HR offer, stack of forms, follow-up, score and applicants.

Off in HAL blocks, like breaks and accidents. Old saves start the feelings from current morale. Ideas for later: Steam achievements on the survey score.
