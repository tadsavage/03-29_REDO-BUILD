# Drag-out HR Office and Break Room (2026-12-23) - built

Same flow as the Buyer's Office (`2026-12-23-drag-offices.md`): drag, door, place what it comes with, charged on the last piece, window walls on outdoor sides.

| | HR Office | Break Room |
|---|---|---|
| Smallest | 6 x 6 | 7 x 6 |
| Price | $25,000 + $500 per square | $20,000 + $300 per square |
| Comes with | chair, desk, visitor's chair, filing cabinet, water cooler, 2 plants, vending machine | kitchen counter (sink, coffee maker, cabinet), fridge, table with 6 chairs, trash bin, time clock, bulletin board |

- Rules `Building/Rooms/RoomRules.cs` (tests `RoomRulesTests`); pieces 974-984 from `Tools > Rooms > Build Office Pieces`.
- `RoomService.Bind` hooks up the HR visitor seat and the `BreakRoom` (spots, seats, mugs, time clock).
- Old fixed rooms in saves still work.

Checked in Play (rooms built through the build command): both rooms, window walls, sell + undo, save + load.
Not checked: dragging them with a real mouse, a whole HR meeting or break inside them, moving single pieces.
