# Code dates, rot and the dumpster (approved by Mr Savage 2026-12-23)

**Why:** a stress test that stops the player hoarding stock. Buy what you ship, or it rots, stinks, upsets the crew and costs a dumpster.

## What the player sees
1. **Code date.** Each stock pallet rolls a life of 3 to 7 days (whole number) when it arrives. The pallet card shows it and warns the day before. Oldest stock already goes out first.
2. **Rot.** Past its date: green cloud, flies, slime down the cases, pallet and rack. It cannot be picked, replenished or shipped, and the Delete tool refuses it. The slot stays blocked.
3. **Dumpster.** Dock > Dumpster: pick a door, pay $5,000 (drop-off and pickup together). A flatbed drops it against the door; no truck uses that door until it is hauled away. Holds 10 pallets.
4. **Dump.** Button on a rotten pallet's card = a Dump job in the Work Queue. A reach truck takes the pallet to the door and throws it out into the dumpster. Full (or enough): "Haul it away".
5. **Money.** Goods are paid for once. What they cost is reported as a loss, no second charge.
6. **People and rats.** Near rot people turn green and lose morale, the driver hauling it most. Rot left for days draws rats.

## Rules
- Old saves: stock without a date gets one, counted from the day of loading.
- Goods already pulled for an order, on forks or being worked on by a claimed job do not turn.
- Empty pallets never rot. Nothing rots in a HAL block.
- 3, 7, $5,000 and 10 are single constants, so difficulty can change them later.

## Approaches
- **Dates:** (a) stamp in every place that makes a pallet record, (b) one sweep that dates any record without a date. **b**: covers every source and old saves with one rule.
- **Flatbed:** (a) a new mode in `TruckController`, (b) its own small scripted truck using the same model. **b**: the truck state machine carries orders, POs and saves; this truck carries none.
- **Dumped goods:** (a) keep each pallet, (b) a heap that grows. **b**: a save needs only a count.

## Not in this build
Difficulty settings, chilled / frozen rules, donation or discount sale, fines from a health inspector.
