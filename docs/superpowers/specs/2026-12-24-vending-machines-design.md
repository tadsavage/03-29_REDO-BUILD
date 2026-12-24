# Vending machines: design (approved by Mr Savage 2026-12-24, "Game-sized, build it")

**Why:** a small money-or-morale choice the crew reacts to out loud. Cheap junk earns more and annoys people; good food earns little and cheers them up.

## What the player gets
- Every placed vending machine works: ids 80 (blue), 81 (red), 976 (the one in drag-out rooms). Six slots each, 12 items a slot.
- **Buying:** on a normal break about two in three people walk to the nearest machine they can reach (40 m), press a button, the machine lights up and hums, the item
  drops, they take it, react, and eat or drink it. About 1 in 20 gets stuck: they kick the machine and it falls.
- **Taste:** everyone has one fixed favourite. The same item day after day gets old. An empty machine annoys (once a day per person).
- **Window:** click a machine, or Staff > Vending. Slots with what is left, price, profit per item; crew mood; what they ask for; Order; automatic reorder switch.
- **Delivery:** one to two game hours after ordering, a plain white van comes in through the gate. The vendor wheels boxes in, opens the machine, fills it, leaves.
  Up to six idle people nearby come and watch, then cheer or groan at what goes in. Busy people keep working.
- **Money:** sales = income line "Vending". Stock + $40 a visit = expense line "Vending Stock", charged when ordering.
- Off in HAL test blocks.

## Numbers (game-sized prices)
12 products in three classes. Junk clears $5 an item, middle $3 to $4, good $1. With a crew of 20 at about two buys a day: junk about $200 a day, good about $40.
A buy changes Fun and Appreciated: junk slightly down, good up, favourite extra, repeats less. At most 4 points either way per person per day.

## My calls (tell me if wrong)
- A machine starts half full with a cheap mix, so machines in old saves are not empty.
- Changing what a slot holds throws out what was left in it. Prices are fixed: the choice is WHAT to stock.
- An order under way in a save starts its trip over. No gate or no way in: the machine is filled without the scene, and the log says so.
- Selling a machine with an order open refunds the stock, not the fee.

## Approaches
1. **Build on breaks, crew scenes and the ambulance's route (chosen):** same behaviour everywhere, little new code to go wrong.
2. A separate needs system (hunger, thirst): richer, but a project of its own and it would shift every morale number.
3. Numbers only, no scene: cheap, but the scene is what he asked for.

## Not in this
Player-set prices, vandalism, theft, breakdowns, new machine models.
