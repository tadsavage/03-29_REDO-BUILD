# Uncle Tug's warehouse with Furgy: short plan (2026-12-27)

Status: APPROVED by Mr Savage ("Yes, build it", 2026-12-27). All three steps are built and seen in Play (2026-12-27); state and what was not seen: CLAUDE.md. He still has to look at steps 2 and 3. Wishes and pictures: `2026-12-27-tug-warehouse-notes.md`, `docs/Campaign/tug_warehouse_*.jpg`.

Changed while building: a starting SAVE (`Resources/Campaign/TugWarehouse.json`) instead of a HAL layout; a real break room beside the office instead of an open corner; five lanes instead of two; one stack of empty pallets on open floor between the racks (beside the chargers the pallet jacks blocked each other); a dingy bathroom beside the break room (his wish), so the building is 15 squares wide inside; asphalt from the gate to the door and six parking bays for the crew (his wish).

## What it is for
The building the player inherits and the only one in the demo. One dock door, a crew of 5, dry grocery. It must look like a sad old wreck you want to save, and it must really work: about five trucks in an 8-hour shift. The demo ends when the second door opens.

## Layout (one square = 1.325 m; sizes may move a square or two while building)
```
        13 squares wide inside (about 17 m)
   +---------------------------+
   | office    |  break corner |   back: small office, chairs, coffee
   |-----door--+---            |
   | R                       R |
   | R                       R |   R = one row of racks on each long wall,
   | R      open floor       R |       3 levels
   | R      for machines     R |
   | R                       R |
   |        A    B             |   A, B = two staging lanes to the door
   |        A    B    [chargers]
   +-[bricked up]----[ DOOR ]--+
      sign above        |
      dumpster, barrel  |  steps up to the people's door
        cracked yard, weeds, empty pallets
               gate with old shack = Furgy's house
```
- Crew it is sized for (the door test): 2 pickers, 1 reach truck, 1 dock stocker, 1 receiver, with their machines and chargers.
- The concrete strip along the bottom of the walls in the picture IS our raised floor (1.1 m). The yard lies lower, so trucks can back up to the door. That settles the "door at ground level" problem.

## Ways to build it
1. **Our own pieces with a rusty look (my pick).** Real walls, racks and door from the build menu, plus a rust look and a pitched roof for this building only. Everything keeps working: lowering walls, hiding the roof, saving, the second door later.
2. One finished model of the whole building. Closest to the picture, but walls could not be lowered, sold or opened for the second door. Every system would need an exception.
3. Existing pieces only, painted darker, flat roof. Quickest, but it looks like every other warehouse.

## In three steps, he looks after each one
1. **It works.** Building from existing pieces, stored like HAL's ready-made warehouses (`HalLayout`). Then the door test again, this time in a real one-door building: 4 deliveries + 4 pickups done in one shift, no fines, nobody stuck.
2. **It looks like the picture.** Rusty blue-grey walls, stained concrete, faded sign, pitched roof with rust patches, bricked-up second door (the sign moves above it), cracked yard, weeds, junk.
3. **Furgy.** A low-poly corgi, made by me, no download. Trots around the yard, barks at trucks and strangers, naps in the old shack, greets the boss in V mode.

## Rules
- Rust and pitched roof belong to this building. New walls the player buys are clean, so progress shows.
- Nobody stands at the gate: trucks drive in unchecked, which the game can do already. No new rule for trucks.
- Furgy never blocks anybody and is never in danger: people and machines pass, the dog steps aside. At most one bark every 20 seconds or so.
- Roof modes, night light and the cutaway view must work with the pitched roof. If that fights back, the flat roof stays for the first version and I say so.

## Not in it
The campaign start, tutorial, phone, opening the second door, petting or feeding Furgy, a break-in story. Loaded from the HAL / dev menu until the campaign start exists.

## My calls, his to change
Break corner without its own walls; no bathroom (the crew complains, a first thing to buy); racks 3 levels high; the old shack is Furgy's house.
