# Fires - design, 2026-12-26 (approved and BUILT the same day; sprinklers are a later round)

**Why:** a rare chaos moment, like the disasters in the old SimCity games, that grows out of safety and morale. A good crew saves the building, a bad one films it.

## Decided by Mr Savage
- Very rare. Tied to safety.
- Where: break room (highest risk, everybody smokes there), condenser units on the roof, anywhere somebody smokes, the maintenance shop (chemicals, gasoline), and a freak fire when a rat chews through a wire.
- Quick, alert, motivated people with good morale drop their work, run for an extinguisher and fight the fire.
- Somebody calls "call 911" on the loudspeaker (his recording).
- Fire trucks come. Every visit costs $1,200, or $10,000 if chemicals are burning.
- An ambulance costs $500, on top of the medical bill.
- Afterwards sanitation cleans up and the player rebuilds.
- Really bad employees smoke in the offices, which they must not. No smoking signs in the offices, here and there on the outside wall by the dock doors, and at the guard shack. Guards smoke there anyway.
- Sprinklers in the offices: "eventually", so a later round.
- A fire destroys contents only (furniture, stock, fittings). Walls, racks, roof and foundations are scorched but stay up.

## My calls (change any of them)
**How often.** Aim: about one fire a month with a decent crew, one every 10 days or so with a careless, miserable one. Never in the first 5 days, never two at once. To be simulated before it goes in.
- What raises the odds: careless smokers, low morale, tired people, an overdue condenser service, rats in the building, broken machines waiting in the shop.
- Hidden from the player, like the condenser rule: no text says that overdue service raises the fire risk.

**How it grows.** One square of flame, then it spreads to things that burn next to it: furniture, stock, pallets. Racks, walls and foundations get scorched but stay up. Rain does not put out indoor fires.

**The crew.**
- Up to three people who are close, in a decent mood and not Careless grab the nearest extinguisher. Everyone else walks out. The worst ones stand and film it.
- An extinguisher puts out about four squares, then it is empty and gets refilled the next morning.
- No extinguisher nearby means nobody fights it. That makes the $95 one worth buying.
- Fighting a fire can hurt somebody, through the accident system that is already there.

**The 911 call.** The recording plays if the fire still burns after 5 game minutes, and at once for chemicals or the roof. A crew that is fast enough saves the $1,200. The $10,000 replaces the $1,200, it is not added to it.

**Afterwards.** Black, sooty squares and burnt things that nobody can use. Sanitation clears them, then the player buys the lost things again. Burnt stock goes to the dumpster like rotten stock does. Whoever put it out gets a line in their Staff File and a real story in the podium show.

**No fires while HAL plays,** like the other people systems.

## What exists already
- Extinguisher ($95, now only decoration), flames, ceiling sprinkler and hydrant models, the smoking animation, the loudspeaker, the ambulance's drive in and siren, mess cleaning, the dumpster.
- **Missing:** a fire truck, firefighters, a no smoking sign. Plan: build the truck in Blender from the game's own truck, put the cold-weather coats on people in firefighter yellow, and draw the sign.

## Prices checked in the game (2026-12-26)
| Who | Today | Change |
|---|---|---|
| Exterminator, contract | $400 a visit | none |
| Exterminator, called in | $600 a visit | none |
| Dumpster, brought and hauled away | $5,000, once for both | none |
| Plumber | $600 a visit | none |
| Condenser service company | $3,000 service, $20,000 repair | none |
| Our own refrigeration tech | wage + $500 / $6,000 parts | none |
| Our own mechanic | wage + parts | none |
| Outside mechanic | $450 to $3,600, three times the parts | none |
| Ambulance | nothing of its own, only the medical bill ($10,000 and up) | add $500 |
| Fire department | does not exist | $1,200 / $10,000 |

**Found on the way:** an Exterminator can be hired from the Hiring Board for a wage, but nothing in the code has that employee catch the rats. Only the man in the van does (read in the code, not tried in Play). Separate small job if Mr Savage wants the hired one to work.

## Approaches
1. **Picked:** fire as its own system on the floor grid, like the messes, that uses the crew scenes, accidents, ambulance and dumpster that exist.
2. A scripted scene with a fixed outcome: no. Fast crews and well-placed extinguishers would not matter.
3. Real physics fire: no. That belongs to the big physics project that is on hold.

## Order of work
1. Fire, spreading, crew, extinguishers, alarm and 911 call.
2. Fire truck, firefighters, fees, the $500 ambulance.
3. Burnt squares, cleaning, rebuilding.
4. Smoking in offices, signs, guards who ignore them.
5. Later: sprinklers.

Then back to the podium show (`2026-12-26-podium-show-design.md`).

## Open
- Sprinklers (a later round).
