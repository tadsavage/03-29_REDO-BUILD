# Shifts, Employee Stats, Break Room, Buying — Design (Phase plan + Morale Ledger)

Status: **Draft for approval.** Date: 2026-12-15. Owner: Tad Savage.
Scope of this doc: the overall approach and order of work, with Phase 1 (clock, shifts, hourly tick, morale ledger) specified in detail. Phases 2–4 are outlined so Phase 1 does not paint them into a corner.

## 1. Intent

Make how the player schedules, houses and treats employees change how well the warehouse runs. Serious systems (shifts, fatigue, pay, staffing) create the conditions for absurd outcomes (people drifting off to the break room, donut diplomacy, Betty Page). Chaos emerges from the simulation; it is not bolted on.

## 2. Current state (verified in code, 2026-12-15)

- `EmployeeWorkSchedule` / `EmployeeScheduleManager`: weekly schedule, one `WorkShift` (Day/Evening/Night/Flexible) per day, overtime bitmask. No hours attached to shifts. No schedule UI.
- `EmployeeStatSystem.TickDay`: daily fatigue/skill/morale/safety changes. **Nothing calls it**, and it reads the real-world weekday, not the game clock.
- `SimulationTimeService` (1 real second = 1 game minute) already publishes minute/hour/day events through `GameEvents.Time`.
- `EmployeeMood` maps fatigue (>=75 tired) and morale (<=25 angry, >=75 happy) to animation; only used in the photo booth today.
- No break room, buyer room or purchasing code exists. `docs/EMPLOYEE_ROLE_SYSTEM.md` has a designed-not-built trait/role framework that this should stay compatible with.

## 3. Goals

- All three shifts must be staffed (Day 06–14, Evening 14–22, Night 22–06). Hours are tunable.
- Stats tick hourly off the game clock and are driven by real causes.
- Morale is the sim's main surprise generator, so it is built to take new drivers cheaply.
- Employees walk to a placed break room mid-shift and recover there (Phase 2).
- Everything tunable lives in data, not code.

## 4. Non-goals / anti-goals

- Not building the rat system now (hook only; deferred per CLAUDE.md).
- Not building the schedule editing UI, the tutorial or the UI cleanup in this work.
- Anti-goal: a pile of one-off `if` statements in `EmployeeStatSystem` per driver.
- Anti-goal: silent failure. An unstaffed shift is flagged loudly and costs money.

## 5. Approaches considered

- **A. Morale ledger (chosen).** Each employee carries a list of effects (source, size, expiry or steady). Morale drifts toward what the ledger sums to. New driver = new effect + a number in a tuning asset.
- B. Hard-code drivers into `EmployeeStatSystem`. Faster for three drivers, tangled by ten.
- C. Separate calculator per stat. Cleaner than B, but friendship, events and perks cut across stats.

Picked by the user on 2026-12-15 with the four-phase order below.

## 6. Phase order

1. **Clock, shifts, hourly tick, ledger** (detailed below).
2. Break room placed object, scheduled + unscheduled breaks, seats, purchasable pizza/donuts, giving food away.
3. Friendship, leadership, boss charisma, promotion/demotion, injuries (own or witnessed), Betty Page perk, and real accident consequences (injury, sent home, damage) once physics exists.
4. Buyer room and buying system.
5. (Added 2026-12-16, order to be confirmed) Commute and parking (section 12.1) and workplace conflict (section 12.2). Parking can slot in after Phase 2. Conflict needs Phase 3 (friendship, leadership) first.

## 7. Phase 1 design

### 7.1 Time
- Subscribe to the game clock's hour event (via `EventManager` / `GameEvents.Time`), not the real-world date. Replace `GetCurrentDayOfWeek()` with the game clock's day-of-week.
- Add start/end hours per `WorkShift` in a tuning asset (defaults above). An employee is "on shift" when the game hour is inside their scheduled shift for that day.
- The existing daily `TickDay` is replaced by an hourly tick; per-day constants are converted to per-hour rates in the tuning asset.

### 7.2 Employee state (Phase 1 needs only on-shift vs off-shift)
- Fatigue rises on shift, faster in overtime and on Night shift; falls off shift. Consecutive days worked add a multiplier.
- Phase 2 adds `OnBreak` as a third state.

### 7.3 Morale ledger
- `MoraleEffect`: `sourceId`, `value` (signed), `kind` (Steady | Timed | OneShot), `expiresAtMinute` (for Timed).
- Per employee: list of effects on `EmployeeRecord` (serialized, so saves keep them).
- Each hour: sum steady + live timed effects = `target`; morale moves toward `target` by a capped rate; expired effects removed; one-shots applied then dropped.
- Other systems add effects through one call (`MoraleLedger.Add(record, effect)`) and never touch `morale` directly.
- Public event when an effect is added/removed, so the UI and the tutorial can react later.

### 7.4 Phase 1 drivers
- Overtime hours (steady while in overtime), Night shift (steady), Evening (afternoon) shift (steady, exactly half the Night penalty; tuned as a single multiplier, default 0.5), pay vs role/peers (steady, pay fairness), understaffed shift (steady, stress), schedule changed on short notice (timed).
- Remaining drivers (food, friendship, leadership, charisma, promotion, injury, rats, Betty Page) are Phases 2–3 and only need `Add(...)`.

### 7.5 Understaffed shift
- If a shift has no scheduled employees for its hours, publish an event, show a toast, and charge a daily penalty. Exact penalty: tunable, default placeholder.

### 7.6 Tuning
- One ScriptableObject (`StatTuning`) holds shift hours, per-hour rates, ledger values and thresholds (break fatigue limit ~80 is Phase 2). No magic numbers in code.

## 8. Constraints

- Unity 6 / URP, existing `ServiceLocator` + `EventManager` patterns (see CLAUDE.md Wave 4). Services get registered in `GameContext`.
- `EmployeeRecord` changes must stay save-compatible; old saves load with an empty ledger.
- Per CLAUDE.md, code and Editor menus are exercised in the Unity Editor; this cloud session cannot run Unity, so verification is by code review and Editor-mode tests the user runs.

## 9. Decisions made by the user

- Employees walk to the break room mid-shift and recover there.
- Breaks are both scheduled (two 15-minute breaks + 30-minute lunch per shift) and unscheduled (fatigue limit ~80).
- All three shifts must be staffed.
- Approach A, in the four-phase order.
- Betty Page is a removable data-driven perk, probably cut from the final game.

## 10. Calls made by Claude (please check)

- Shift hours 06–14 / 14–22 / 22–06.
- Night shift carries a fatigue and morale penalty.
- Unstaffed shift = warning + daily cost, not a game over.
- Hourly tick granularity.
- Old saves load with an empty ledger.
- Additional drivers proposed beyond the user's list: pay fairness, workload, schedule changes, facilities, walk distance, boss presence, recognition.

## 11. Open for the builder

- Exact per-hour rates and caps (start from the existing daily values: +15 fatigue/day worked, +25 overtime, -20 rest, -1 morale/day).
- Whether `StatTuning` also absorbs the existing `EmployeeStatSystem` inspector fields.
- Where the ledger code lives (suggested: `Assets/_Project/Scripts/Actors/EmployeeSystem/`).

## 12. Added 2026-12-16 (from the user)

### 12.1 Parking and commuting
- **Morale driver:** not enough parking is a steady negative morale effect on affected employees, through the ledger like any other driver.
- **No-space behavior:** an employee arriving with no free space still drives in through the gate, drives slowly through the lot, shows an angry emoji over their head, and drives back out. When the car leaves the property it is removed, and the employee walks in from there.
- **Late arrival:** the walk-in can make them late. How late is data-driven (walk distance / speed, so a bigger or farther lot matters).
- Needs, none of which exist yet: a placeable parking lot with countable spaces, a gate, a car prop with a path, a per-employee "has car" flag, a head-emoji indicator, and a lateness rule on shift start.
- Capacity rule (call made by Claude): spaces are compared with employees arriving for the current shift plus those still on site from the previous one, so the shift handover is the squeeze point.

### 12.2 Conflict, fights and brawls
- **Trigger:** low morale plus a provocation, for example someone blocking an aisle with a jack. Aggressor yells first. If the other employee's morale is also low, it escalates.
- **States:** Calm, Arguing, Fighting. Fighting employees turn red (same visual language as terminated employees).
- **Outcome:** if no supervisor defuses it in time, both employees are sent home for the day (lost shift, tunable pay effect).
- **Defusing:** the player selects an employee, opens the employee info drop-down, and picks a new action, "Calm Down" (name tentative). The supervisor plays an arm-waving animation. There is a chance the fighter attacks the supervisor instead, and then the supervisor is also sent home.
- **Brawl escalation:** nearby employees can be pulled in, with a chance that scales with their morale and proximity. Enough joiners makes it a warehouse-wide brawl.
- **Hooks:** fights publish events, and injuries from fights feed the Phase 3 injury system and the witnessed-injury morale effect.
- Tunables (all in `StatTuning`): morale thresholds, provocation rates, escalation chance, defuse success chance, attack-supervisor chance, brawl join radius and chance.

### 12.3 More calls by Claude (please check)
- Evening shift penalty is exactly half of Night, as a single multiplier.
- Parking capacity rule above.
- Fights are gated on Phase 3 systems, so they are not in Phase 1.
- Sent-home employees lose that day's shift. Whether they also lose pay is open.

### 12.4 Morale, fatigue and experience (added 2026-12-16)
- Low morale lowers experience gain. In Phase 1 this is a multiplier on hourly skill gain, `StatMath.MoraleSkillMultiplier(morale, rates)`, tunable in `StatTuning`.
- Longer term, employees earn experience, level up and unlock perks (faster reach-truck driving, better accuracy, fewer collisions). **Not designed yet, deliberately.** Only the hook above is built now.
- Ideas drawn on the morale map, not yet in this spec: high fatigue feeding morale down, low morale making fatigue build faster, quitting, and accident-proneness from tired + low-morale employees (also in CLAUDE.md's Employee Simulation notes).
- Visual map: `docs/superpowers/diagrams/morale-map.html`.

### 12.5 Accident preview (added 2026-12-16, in Phase 1)
- **Purpose:** let the user feel how often accidents would happen, to tune frequency before any consequence exists. It is a non-event: no injury, no one sent home, no damage.
- **Roll:** each game hour, each on-shift employee rolls for an accident. Chance = base rate, lowered by high safety, raised by high fatigue and by low morale. A global rate multiplier is tunable so frequency can be adjusted live.
- **Output only:** a toast, an entry in an in-memory log, and a unique sound. Message says who and what happened, including the outcome that would apply later.
- **Catalog (data-driven, weighted):** two-person collision ("Joe ran into Bill. Joe is hurt. Bill is hurt. Severe: both sent home pending investigation."), rack strike ("Fred hit the rack. The rack is damaged. Every location on it must be emptied to prevent a collapse."), plus more such as pallet dropped, reach truck tipped on a turn, slipped on a spill, back strain, clipped a column, forklift backed into the dock door.
- **Tuning aid:** a running count of accidents per game day and a day-end summary line, so frequency can be judged at a glance.
- **Later:** when physics and the Phase 3 injury system exist, the same roll drives real consequences through the existing `EmployeeLifecycleService` injury calls.
- **Calls by Claude:** two-person accidents pick a random other on-shift employee (no positions exist yet). Log is in memory with an inspector readout and a Console summary, not an on-screen panel. One sound for all severities at first.

### 12.6 Safety (added 2026-12-16)
- **Meaning:** safety is a 0–100 stat. Higher safety means fewer accidents. It is the third core stat next to morale and fatigue.
- **What raises it:** hours worked, weighted by skill (existing rule: +0.2 per work day, scaled by skill/100, converted to per hour in Phase 1). Later: experience levels and the "safer" perks, safety training, good leadership, and recovering from an injury.
- **What it affects:** in Phase 1, the accident preview only (7 above, section 12.5): chance is lowered by high safety and raised by high fatigue and low morale.
- **Later:** with physics and the Phase 3 injury system, safety also affects whether an accident happens in the world and how it ends.
- **Not in Phase 1:** safety training, perks, and any effect of safety on morale.
- **Map:** `docs/superpowers/diagrams/morale-map.html` now shows safety and its links.
