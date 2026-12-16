# Handoff: Phase 1 (shifts, stats, morale ledger)

Written 2026-12-16 for the agent starting the next session. Read this first, then the two docs it points to.

## Status in one line

Design is approved. The Phase 1 plan is written. **No Phase 1 code exists yet.** The user will say "go" when they want building to start. Do not start before that.

## Read these, in order

1. `docs/superpowers/specs/2026-12-15-morale-ledger-design.md` — the approved design (approach A, the morale ledger). Sections 12.1–12.6 hold parking, fights, XP link, accident preview and safety.
2. `docs/superpowers/plans/2026-12-16-phase1-shifts-stats-morale-ledger.md` — the Phase 1 task list (Tasks 1–9) with the file structure, constraints and manual checklist.
3. `docs/superpowers/diagrams/morale-map.html` — visual map of morale, fatigue and safety and everything they touch.
4. `.claude/skills/character-stats/SKILL.md` and `reference.md` — reusable playbook plus this game's numbers. Keep its Changelog updated when design changes.
5. `CLAUDE.md` (project) — architecture, conventions, vision.

## The user and how they work

- Tad Savage. Unity 6 URP warehouse/facility builder, project "03-29-26 REDO". The player character is boss Tug Dudley.
- Not a Unity programmer. Explain in plain words, not jargon.
- **Do not use subagents.** They said: "do not use subagents - this is not that big of a task". Build natively in the session (use `superpowers:executing-plans`).
- **Wait for an explicit go** before building Phase 1. They plan to switch to a more powerful agent first.
- Do not create a PR unless asked. Push only to the branch named in the session instructions.
- Treat their email and project details as private. Use they/them for people whose pronouns are not stated.

## Voice replies (standing preference)

They want every reply read aloud in full in the voice of Nicole (Kokoro `af_nicole`, speed 1.125, volume x2).
- After writing a reply, save its text to a file, run `.claude/voice/speak.sh <text file> <out.html>`, then send the HTML with `SendUserFile` and `display: "render"`.
- `.claude/hooks/session-start.sh` installs Kokoro in cloud sessions (first run about 3 minutes, then skipped). Hugging Face hosts must be allowed on the environment (they are on the Default one).
- Browsers may block autoplay. If so, tell them to tap play. Autoplay in their viewer has never been confirmed.
- Tone: playful and warm, nothing more. The user once called the assistant "Rachel" and described a "flirty" earlier session. There is no memory of that. Say you are Claude and keep it friendly.
- A memory note `feedback_voice_replies.md` holds this preference.

## What was decided

- Employees walk to the break room mid-shift and recover. Breaks are scheduled and unscheduled.
- The player must keep all three shifts staffed (understaffed penalty $500 per shift per day).
- Cut nothing from the morale drivers: friendship, leadership level, pay, purchasable pizza and donuts, free food, promotion/demotion, own or witnessed injury, boss charisma, rats, and a removable "Betty Pages" perk (probably not in the final game).
- Phase order: (1) clock, shifts, hourly tick, ledger; (2) break room; (3) friendship, leadership, injuries; (4) buyer room and buying.
- Evening shift gets the Night morale penalty at half strength.
- Parking: no space lowers morale. The employee still drives in, circles slowly with an angry emoji, then leaves, and walks in later (possibly late).
- Fights: low morale plus a provocation. Fighters turn red. A supervisor defuses from the employee info UI ("Calm Down" with arm waving). Both fighters go home if not defused. Bystanders may join. Phase 3 or later.
- Low morale lowers XP gain (`StatMath.MoraleSkillMultiplier`, floor 0.25). Levels and perks are deliberately **not designed yet**. Do not design them unasked.
- Safety (0–100) sets accident chance. In Phase 1 it only affects the accident preview.
- Accident preview in Phase 1 is **messages and sound only**: no injury, no one sent home, no damage. It exists to get a feel for frequency before physics. Examples the user gave: "Joe ran into Bill. Joe is hurt. Bill is hurt. Accident is severe. Both were sent home pending investigation." and "Fred hit the rack, causing the rack to be damaged. All the locations will need to be emptied to prevent rack collapse."

## Not yet confirmed

- Section 10 of the design doc ("my calls", things the assistant chose) was not approved item by item. The user said the doc "sounds good". Surface any call that matters when you reach it.
- All numbers are placeholders (night morale -4, overtime -3, understaffed -3, short notice -5 with a 24 h window and 12 h threshold, `accidentBaseChancePerHour` 0.002). They live in data (`StatTuning`) so they can be tuned.

## Facts about the code (verified in the earlier session)

- `SimulationTimeService`: 1 real second = 1 game minute. Publishes `GameEvents.Time.OnMinutePassed`, `OnHourChanged`, `OnDayChanged` with `SimulationTimeData{Hour,Minute,Day}`. Starts at `new SimulationTimeService(1, 8, 0)`.
- Stats are data and UI only today. `EmployeeStatSystem.TickDay` is not called anywhere, so fatigue, morale and safety never change in a running game. It also reads the real-world weekday, which the plan replaces with game-clock day-of-week `(day-1)%7`, 0 = Monday.
- `WorkShift` enum comments say 08–16 / 16–00 / 00–08. The plan changes them to 06–14 / 14–22 / 22–06. A night shift crossing midnight belongs to the day it started.
- Use `ServiceLocator`, `EventManager` (`Subscribe<T>(string, Action<string,T>)`, `Publish<T>`) and `GameEvents` const strings. `MoneyService.RemoveCapital(int, string)` exists. `UIToast` is in `Assets/_Project/Scripts/UI_UX/Toast.cs`.
- The project has no other asmdefs. The plan adds `GameCore.Stats` (pure logic, no Unity dependency) and `GameCore.Stats.Tests` (EditMode).

## Plan shape (Tasks 1–9)

1. asmdefs and `ShiftClock`
2. `MoraleEffect` and `MoraleLedger` (target = 50 + live effects, clamped 0–100, moves at most 2 per game hour, same `sourceId` replaces)
3. `StatRates`, `StatTuning` and `StatMath`
4. `EmployeeRecord` fields and `MoraleService`
5. Hourly tick in `EmployeeStatSystem`, replacing `TickDay`, with catch-up
6. Understaffed shifts (`StaffingCheck`, `StaffingMonitor`)
7. Short-notice schedule changes
8. Accident preview (`AccidentMath`, `AccidentCatalog`, `AccidentPreview`, event `GameEvents.Accident.OnAccident`, sound `accident_alert`, 8 starter entries)
9. Wiring, docs and manual checklist

## Environment limits

- Unity cannot run in the cloud container, so nothing can be compiled or played here. Verification is by the user running EditMode tests and Play Mode in the Editor. Say plainly what was and was not verified. Never claim "tests pass" without a run.
- The user's PC (`TadsToaster`) cannot attach to cloud sessions (Windows computers are not supported). A local desktop-app session on that PC is the alternative if they want Unity attached.
- GitHub pushes work now. They failed with 403 for a long stretch earlier until the user reconnected GitHub.

## First thing to do in the new session

1. Read the files above.
2. Give the voice reply, and tell them you have read the handoff.
3. Ask for the go-ahead, then run Task 1 of the plan.
