# Sanitation part 1: the porter, the Sanitation Jack and litter

Status: APPROVED by Mr Savage 2026-12-24 in chat ("Looks good").
Everything marked **(my call)** was filled in by Claude and can be changed.

## Why
A warehouse shows how it is run. A happy, experienced crew leaves almost nothing on the floor and one porter keeps up. An unhappy, sloppy crew buries the place.
The player should see that on the floor, and be able to fix it by hiring, by treating people well, and by putting trash cans in the right places.

## The four parts
1. **This one:** porter, jack, litter, trash cans, yard dumpsters.
2. Damaged cases in five stages, broken jars, hydraulic oil, dumped pallets.
3. Slow dirt: grimy floors, dust and cobwebs on the racks.
4. Inspectors and customer visits: fines, closed doors, lost customers.

Each part is played before the next one is designed in detail.

## What the player buys and hires
| | Price | Upkeep an hour | Holds |
|---|---|---|---|
| Sanitation Jack | $1,900 | $8 | 20 pieces, one kind at a time |
| Yard dumpster: plastic, wood or garbage (three items) | $400 each | $2 | 40 pieces |
| Trash can (the two we have) | $60 / $65 | as now | 10 pieces |
| Sanitation Porter | wage as now, $13 to $20 an hour | | |

Prices and sizes are **(my call)**. The regular pallet jack is $900.

- **Sanitation Jack:** the pallet jack with the blue bin from the picture on its forks: sloped lip, fork pockets, hazard sticker, stencilled number (each jack its own). A broom, a mop and the yellow bucket ride on it. What is in the bin can be seen.
- **Porter:** the Sanitation job that can be hired today, shown as "Sanitation Porter". Always coveralls, never a hard hat or a vest.
- Order selectors never take a Sanitation Jack, and porters never take a regular one.

## Where litter comes from
| Litter | Kind | When |
|---|---|---|
| Stretch film | plastic | every time a reach driver cuts the wrap off a pallet |
| Soda can, paper, snack wrapper | garbage | now and then from anybody on the floor; always one after a break or a vending machine |
| Broken board | wood | sometimes when a pallet is set down |

**Does it land in a can or on the floor?** People use a can if one is close, about 20 m. If not, it depends on who they are:
- Low morale: more on the floor. High morale: they hold on to it until they pass a can.
- "Tidy" and "Organized" people drop almost nothing. "Disorganized" and "Cuts Corners" people drop a lot.
- A full can overflows onto the floor around it.

**Traits stay after hiring.** The strength and weakness on the application are kept with the person and shown in Staff Files. People already on staff get theirs by lot, once. "Slightly Clumsy" is kept now and starts to matter in part 2.

**Reach drivers and wrap:** the film goes on the truck. When the job is done and they are out of the aisle, they drive past a can within 20 m and toss it in from the seat. They never leave a job half done for it, and a truck that cannot get to the can gives up and moves on.

Aim, for 12 people in 8 hours, floor litter only **(my call, to be simulated before it is built in)**: a good crew about 8 pieces, an average one about 25, a bad one about 75.

## What the porter does
In this order:
1. An overflowing toilet, as now. The jack is parked out of the way first and the mop comes off it.
2. A full trash can.
3. Litter on the floor, nearest first.
4. Nothing to do: patrol the aisles in the direction of traffic.

**One kind per trip.** The porter takes the kind there is most of, fills the bin, empties it, then starts the next. Other kinds are left for the next trip. A trash can keeps count of each kind inside it; a full can is emptied of the kind it has most of first, so it always gets room again. The kind only changes when the bin is empty: with a part-full bin, a full can of another kind makes the porter empty the bin first.

**At a piece of litter:** stop beside it, step off, sweep it up or pick it up by hand (wood), throw it in the bin, step back on.

**Out of everyone's way:** the porter does not enter an aisle where a machine is working, leaves if one comes in, keeps out of the staging lanes while they are in use, and never parks in front of a door.

**Emptying the bin.** Machines cannot leave the building: the floor is over a metre above the yard. So the porter parks the jack inside near the way out, takes the load in bags (boards under the arm) and walks out to the right dumpster, two trips for a full bin **(my call)**.

**No dumpster of that kind:** it goes in the garbage one. No dumpster at all: the bin stays full, the porter stops collecting, and an alert says why.
**No Sanitation Jack:** porters only mop, as now, and an alert says they need one.

## Dumpsters and money
- Placed outside on the ground only. The decorative dumpster that exists stays as it is.
- Emptied every morning at 05:00 if at least half full, without showing a truck **(my call; a garbage truck could come later)**.
- Garbage costs $60 a pickup. Plastic earns $2 a piece, wood $3. Costs go under Sanitation, earnings under Recycling. Both lines already exist.
- A full dumpster takes nothing more until the morning.
- The $5,000 dock dumpster stays for rotten pallets only.

## What litter does
- **Morale:** each hour on a littered floor takes a little off Safe and Appreciated, at most 4 points a day a person.
- **Tripping:** stepping on litter on foot has a small chance (0.5%) of a small accident.
- **Alerts:** one alert for a dirty floor at 40 pieces, not one per piece. One each for a full dumpster, no dumpster, no jack.
- At most 150 pieces lie around at once, so the game stays fast.

## What the player sees
No new window. Hovering a can, dumpster or Sanitation Jack shows how full it is and with what. The porter's card says what they are doing: "Sweeping up", "Taking out the trash".

## Not in this part
Damaged cases, spills, oil, dirt that builds up, inspectors, a garbage truck, equipment damage.

## Would make it a failure
- Porters blocking aisles or doors, or slowing down orders.
- Reach drivers losing real time over a piece of plastic.
- So much litter that it is a chore, or so little that nobody needs a porter.

## Ways to build it
1. **Porters find their own work, on the existing pallet jack (picked, approved with the design).** Same driving as every other machine, same mopping as today. The jack has to be kept apart from the selectors' jacks everywhere they look for one.
2. **Every piece of litter is a job in the Work Queue.** Easy to see and rank, but dozens of tiny rows would bury the real work.
3. **A cart pushed on foot, no machine.** Simplest and never blocks a truck, but it is not the jack with the bin he asked for.

## For the builder
- **Base on what is there:** `CleanupService` / `CrewStage` (people), `ToolHands` (mop; add a broom), `MheTravel` (all driving; no new movement code), `AisleFlow` (aisle direction), `PalletWrap.Cut` via `ReachTruckOperator.CutWrap` (film), `BathroomRules` as the pattern for a tested rules class.
- **Jack:** its own marker component. `MHEOperatorSlot.IsPalletJack` stays true for driving and size, so every place that hands jacks to selectors, parks them or charges them has to be checked. The battery works as on other jacks.
- **Litter** is its own light list in `SanitationState`, not a `Mess` (a mess has an alert and an order of its own). Shared mesh and material, no colliders, no NavMesh obstacles.
- **Traits** go on `EmployeeRecord` beside the existing `traits` list; do not mix the two.
- **Saved:** litter, fill of cans, dumpsters and jack bins, traits. Not saved: a trip under way; the porter starts again.
- **Off in HAL blocks,** including the reach driver's stop at the can.
- **Item ids** start at 1005: 1002 to 1004 are the skylights. Items need the registry AND the build menu list.
- **Same folder as the skylights work:** that work is uncommitted here and touches `SaveData`, `PlacementSystem`, `BuildCatalog`, the item registry and `Main.unity`, which this needs too. Start once it is finished and committed.

## Done means
- Rules tested: who drops what, can or floor, which kind next, bin / can / dumpster limits, money, old saves.
- Simulated: litter per day for a good, average and bad crew, and how many porters each needs.
- Seen in Play: buying and hiring, litter appearing, a sweep, a can emptied, a bin carried out, a morning pickup, a driver tossing film, a toilet interrupting a round, save and load, a selector ignoring the Sanitation Jack, a busy aisle avoided.
