---
name: character-stats
description: Designing character stats and what drives them (morale, fatigue, safety, skill, needs, moods) for sims, RPGs and life sims. Use for stat systems, morale ledgers, shifts and schedules, hourly ticks, accidents, fights, levelling and perks.
---

# Character Stats

A reusable design playbook for character stats and the drivers that move them. Distilled from the warehouse sim in this repo (spec: `docs/superpowers/specs/2026-12-15-morale-ledger-design.md`, plan: `docs/superpowers/plans/2026-12-16-phase1-shifts-stats-morale-ledger.md`, map: `docs/superpowers/diagrams/morale-map.html`). Works for a workplace sim, an RPG party, or a life sim. Unity examples are marked.

**Keep this skill current.** Whenever the stat design changes in a project, update this file and add a line to the Changelog at the bottom. Add new patterns here, and keep game-specific detail in `reference.md`.

## Workflow

1. **List the stats first.** Pick a few core stats on a 0–100 scale. Each needs a one-line meaning, what raises it, what lowers it, and what it affects. Warehouse sim: morale, fatigue, safety, skill (+ level).
2. **Collect every driver** the designer mentions before cutting anything. Ask for nothing twice. Keep the full list, then phase it.
3. **Draw the map early.** Build an HTML flow chart: drivers on the left, core stats in the middle, outcomes on the right, red for hurts, green for helps, dashed for later or unproposed. It exposes gaps (for example a stat nothing reads). Template: `docs/superpowers/diagrams/morale-map.html`.
4. **Check what already exists in code** before designing. Stat fields and UI bars often exist while nothing ever changes them. Say plainly what is data only and what actually runs.
5. **Phase the work.** Clock and ticking first, then the ledger, then places and events, then social systems, then economy. Deferred ideas get a hook, not code.
6. **Mark Claude's calls.** In the spec keep two lists: decisions the user made and calls you made for them to check.

## Core patterns

### Effect ledger (morale and similar mood stats)
Never write drivers straight into the stat. Each character carries a list of effects: `sourceId`, signed `value`, `kind` (Steady, Timed, OneShot), `expiresAtMinute`. Each tick: target = baseline + sum of live steady and timed effects (clamped 0–100), the stat moves toward target by a capped step, one-shots apply once and drop, expired effects are removed. A new driver is one `Add(...)` call plus a number in a tuning asset. Same `sourceId` replaces, never stacks. Fire an event on add and remove so UI and tutorials can react.

### Tick from the game clock
Tick per game hour off the sim clock, never the real-world date. Catch up skipped hours (capped), tick nothing while paused. Convert per-day constants to per-hour rates.

### Pure logic in its own assembly
Put stat math, shift hours, ledger and staffing checks in a dependency-free assembly so EditMode tests can reach them. Thin MonoBehaviours call it. (Unity: an `.asmdef` with no references; Assembly-CSharp can reference it.)

### Tuning in data
One ScriptableObject holds every rate, threshold, penalty and shift hour. No magic numbers in code. Pass it to pure logic as a plain struct.

### Shifts and schedules
Shifts have start and end hours in tuning. A shift that crosses midnight belongs to the day it started. Require every shift to be staffed. An empty shift publishes an event, shows a toast and costs money each day rather than ending the game. Night shift carries a morale and fatigue penalty. Evening carries a fraction of it (here, half).

### Fatigue
Rises on shift, faster on overtime and night, grows with consecutive days worked, recovers off shift. High fatigue triggers unscheduled rest. Fatigue is tracked next to morale, and each can feed the other (proposed, not yet in spec).

### Safety and accidents
Safety (0–100, higher is safer) grows with hours worked and skill. Accident chance per hour = base rate, lowered by safety, raised by fatigue and low morale, never above 1, with a global rate multiplier. Build an **accident preview** first: roll, then show a toast, a log entry and a unique sound, with no consequences. This lets the designer feel the frequency before physics and real injuries exist. Keep a weighted, data-driven accident catalog with message templates such as `"{A} ran into {B}."`. Two-person accidents need two eligible characters.

### Experience and levels
Low morale reduces experience gain through a small multiplier. Levels unlock perks (faster, more accurate, safer). Design perks later, keep only the hook early.

### Conflict
Low morale plus a provocation starts an argument, then a fight, then possibly a brawl that pulls in neighbours. Fighters change colour. A supervisor can defuse from the character info menu with an arm-waving action, with a chance the fighter swings at them. Unresolved fights send participants home. Fights come after friendship and leadership exist.

### Life and place drivers
Food and break rooms (buy or give away), parking and commute (turned away, walk in, late), friendship, leadership, boss charisma, promotion and demotion, injuries seen or suffered, pests, perks. Each is just one more ledger effect.

## Pitfalls
- Systems that only exist as UI bars and never change.
- Real-world date used instead of the game clock.
- Per-driver `if` chains instead of a ledger.
- Silent failure on understaffing, or a game over for it.
- Saves: new fields must default safely, so old saves load with an empty ledger.
- Deferring physics-dependent consequences. Use the preview pattern instead.

## Changelog
- 2026-12-16: Created from the warehouse sim design (ledger, hourly tick, shifts, understaffing, safety and accident preview, XP multiplier, conflict, parking, map).
