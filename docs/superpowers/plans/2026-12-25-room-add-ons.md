# Room add-ons plan (spec: ../specs/2026-12-25-room-add-ons-design.md)

1. RoomRules.Snap / Arms / Touching + tests in RoomRulesTests.
2. RoomBuildState: snap while dragging; new ground (price, checks, ghosts); doors on building walls.
3. RoomService: ReshapeShared, OpenDoorways / CloseDoorways. RoomRecord.replaced. BuildRoomCommand lays the foundation (DragPlaceCommand).
4. Compile, EditMode tests, Play check.

Review focus: sell / undo / redo order; save and load with a door in a warehouse wall; a drag across the yard with cars or trucks; snapping onto a wall that only partly covers a side.
