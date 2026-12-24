# Drag-out offices (design, approved by Mr Savage 2026-12-23)

Date: 2026-12-23. Nothing here is built.

## Why

Offices should feel like Two Point Hospital: the player draws the room, then furnishes it. A bigger office is a real choice: it costs more and the people in it are happier.

## Rooms

Buyer's Office, HR Office, Break Room. Built in that order, so the Buyer's Office proves the system first.

## What the player does

1. Pick the room in Build > Break room & offices.
2. Press on one corner and drag. The outline is red until everything required fits, then green.
3. Release. The door is on the mouse and only fits on the room's walls. Click to place it; the doormat comes with it.
4. A hired person for that room is assigned to it. If none is hired, the next hire gets it.
5. The required furniture comes onto the mouse one piece at a time, chair before desk. R or the scroll wheel turns it.
6. A ghost is red where it would block the walk from the door to a chair. A desk is only green in front of its chair.
7. Extras are bought afterwards and placed by hand.

Right-click or Esc before the last required piece cancels the whole room. Money is taken only when the last required piece is down.

## Walls

- Full warehouse wall height: glass on the bottom half, solid on the top half, same face as the warehouse walls.
- They are wall pieces, so they sit flush and lower with Raise / Lower like the rest.
- A side drawn along an existing wall uses that wall. No double wall.

## Furniture

| Room | Smallest size (squares) | Required, in placing order | Paid extras |
|---|---|---|---|
| Buyer's Office | 5 x 5 | chair, desk with computer, 2 plants | water cooler, rug, more plants, extra chair + desk set |
| HR Office | 6 x 5 | chair, desk with computer, visitor chair, filing cabinet, 2 plants | the same, plus more cabinets |
| Break Room | 7 x 5 | time clock (on a wall), table, 4 chairs, coffee machine, fridge, bin | vending machine, microwave, lockers, donuts, more tables and chairs |

Sizes count the wall squares, so a 5 x 5 room has 3 x 3 inside. A doorway takes one wall square. Each break room chair is one seat.

## Price (starting numbers, not playtested)

| Room | Base | Per square | At today's size |
|---|---|---|---|
| Buyer's Office | $35,000 | $500 | 6 x 5 = $50,000, as today |
| HR Office | $25,000 | $500 | 6 x 5 = $40,000, as today |
| Break Room | $20,000 | $300 | 7 x 5 = $30,500 (today $16,000) |

Extras: water cooler $500, rug $300, plant $150, chair + desk set $2,500. Vending machines keep their current price. Hourly cost stays as each office has it today.

## Morale

People who work in an office get a bonus to "Appreciated": +1 for every 3 squares above the smallest size, at most +10. The break room has no size bonus.

## Selling

Sell the whole room and draw a new one. The refund follows the difficulty's sell-back rate. Paid extras go back to the player and can be placed again for free. Furniture can be moved inside its room at any time, under the same red / green rules. No resizing in this version.

## Old saves

Offices already built stay as they are, keep working and can be sold. Only new ones are drawn. The old break room model stays in those saves, so its "walk through the walls in a built game" fault is still fixed by the import setting.

## Not in this version

Resizing, the buyer asking the boss for nice things, anything a second buyer does beyond sitting at a desk, doors in more than one wall, stairs and second floors.

## Approaches

1. **Room made of real wall pieces and loose furniture (chosen).** Flush walls, lowering and walking come from what walls already do. More work: the Buyer, HR, breaks and the time clock must find their chair and desk wherever the player put them.
2. **One room model stretched to the chosen size.** Quicker to look right, but lowering, see-through and flush joins would all have to be written again.
3. **Stretch today's fixed offices.** Smallest job; furniture and glass would distort, and nothing could be placed by hand.

## Left to the builder

How the room is saved (as one thing that owns its walls and furniture), the look of the new wall pieces, ghost colours, and the on-screen hints during setup.
