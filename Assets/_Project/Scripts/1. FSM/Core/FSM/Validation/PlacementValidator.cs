using UnityEngine;

public class PlacementValidator : MonoBehaviour
{
    [SerializeField] private PlacementGrid _grid;

    /// <summary>The second floor has a validator of its own.</summary>
    public void Use(PlacementGrid grid) => _grid = grid;
    public PlacementGrid Grid => _grid;

    // =========================================================
    //  FULL FOOTPRINT VALIDATION (used for actual placement)
    // =========================================================
    public bool IsValidPlacement(
        Vector2Int root,
        Vector2Int[] offsets,
        ObjDataSO data,
        GameObject ignore = null)
    {
        foreach (var o in offsets)
            if (!FloorAllows(root + o, data)) return false;

        // Yard tiles: bare terrain inside the game area only (see ObjDataSO.yardGroundOnly).
        if (data.yardGroundOnly)
        {
            foreach (var o in offsets)
            {
                if (!IsYardGroundCell(root + o, data, ignore))
                    return false;
            }
        }

        // Bulldozer / special objects that ignore all rules — EXCEPT a height-aware fixture (see
        // blockedByTallObstructions) still refuses a cell a Wall/Rack is tall enough to occupy.
        if (data.ignorePlacementRules)
        {
            if (data.blockedByTallObstructions)
            {
                foreach (var o in offsets)
                {
                    if (IsBlockedByTallObstruction(root + o, data, ignore))
                        return false;
                }
            }
            return true;
        }

        int coreCount = Mathf.Min(data.CoreFootprintCellCount, offsets.Length);

        // --- 1. Ensure the CORE footprint cells are inside the grid ---
        // Buffer cells (offsets[coreCount..]) are exempt: they're a placement-blocking reservation,
        // not real mesh area, and a dock door's truck apron routinely reaches past the grid's own
        // edge onto plain yard ground the grid array was never sized to cover (a dock built at the
        // building's perimeter, by definition, has its apron pointing OFF the buildable footprint).
        // Rejecting the whole placement just because that reservation fell outside the grid's bounds
        // is the same class of bug the level-surface exemption below already fixed for buffer cells —
        // this is the "inside grid" analogue of it. A buffer cell that IS inside the grid still goes
        // through the normal per-cell overlap check in step 3, so it still blocks real obstacles.
        for (int i = 0; i < coreCount; i++)
        {
            Vector2Int cell = root + offsets[i];
            if (!_grid.IsInsideGrid(cell))
                return false;
            // A dock door may not knock out a wall an office leans on.
            if (data.replacesWalls && RoomService.IsWallOfRoom(cell))
                return false;
        }

        // --- 1b. FIRE MARSHAL: a rack (plus its top pallet) stays at least 1 m under the ceiling. ---
        if (GameCore.Building.Roof.RoofCeiling.IsRackTooTall(_grid, root, offsets, data, ignore))
            return false;

        // Plain asphalt goes under anything, over any height (2026-12-25, PavingRules): only the grid's edge stops it.
        if (PavingRules.IsBlankAsphalt(data))
        {
            foreach (var o in offsets)
                if (!IsSingleCellValid(root + o, data, ignore)) return false;
            return true;
        }

        // --- 2. LEVEL SURFACE CHECK ---
        // When placing a door that replaces walls, exclude replaceable-wall heights from
        // the comparison so that partial-wall coverage doesn't fail the check.
        bool doorReplacingWalls = data.replacesWalls;

        // Only the object's OWN footprint (customShapeOffsets/footprint) needs a level surface --
        // bufferOffsets cells (e.g. a dock's truck apron reaching out onto plain yard ground) are
        // placement-blocking reservations, not real mesh area, and routinely span a height seam
        // (raised dock slab vs. yard at y=0). Checking them here rejected every dock-door placement
        // with a real apron the moment ObjDataSO.bufferOffsets started reserving ground past the door.

        // Flat paving only needs level GROUND: the objects standing on a reserved cell (a booth's height) don't count.
        bool paving = data.canOverlapBufferCells;

        Vector2Int firstCell = root + offsets[0];
        float baseHeight = paving ? _grid.GetGroundHeight(firstCell)
            : doorReplacingWalls
            ? _grid.GetStackHeightIgnoringWalls(firstCell, ignore)
            : _grid.GetStackHeight(firstCell, ignore);

        for (int i = 1; i < coreCount; i++)
        {
            Vector2Int cell = root + offsets[i];
            float h = paving ? _grid.GetGroundHeight(cell)
                : doorReplacingWalls
                ? _grid.GetStackHeightIgnoringWalls(cell, ignore)
                : _grid.GetStackHeight(cell, ignore);

            if (!Mathf.Approximately(h, baseHeight))
                return false;
        }

        // --- 3. PER-CELL VALIDATION ---
        // IsSingleCellValid itself rejects any cell outside the grid, so a buffer cell that falls off
        // the grid's edge (see step 1's comment) needs the same exemption here, or step 1 relaxing the
        // bounds check would just have this loop reject it a moment later. A buffer cell that's still
        // inside the grid isn't exempt from anything — it goes through the normal overlap check.
        for (int i = 0; i < offsets.Length; i++)
        {
            Vector2Int cell = root + offsets[i];
            if (i >= coreCount && !_grid.IsInsideGrid(cell))
                continue;
            if (!IsSingleCellValid(cell, data, ignore))
                return false;
        }

        return true;
    }

    // =========================================================
    //  PER-CELL VALIDATION (used for indicators)
    // =========================================================
    public bool IsCellValid(
        Vector2Int cell,
        ObjDataSO data,
        GameObject ignore = null)
    {
        return IsSingleCellValid(cell, data, ignore);
    }

    /// <summary>
    /// A yard tile (ObjDataSO.yardGroundOnly) may only sit on bare terrain INSIDE the game area:
    /// the cell must be inside the placement grid, the Ground layer must be under it, and the
    /// surface there must be at or below data.yardMaxSurfaceY (0.035). That refuses foundations,
    /// slabs, raised floors and anything built up on top of the terrain.
    /// </summary>
    private bool IsYardGroundCell(Vector2Int cell, ObjDataSO data, GameObject ignore)
    {
        if (!_grid.IsInsideGrid(cell)) return false;
        float maxY = data.yardMaxSurfaceY;
        const float eps = 0.001f;

        // 1. Placed surfaces in this cell (Foundation / Grounds / any non-yard floor) must be low.
        var list = _grid.GetObjectsInCell(cell);
        if (list != null)
        {
            foreach (var entry in list)
            {
                if (entry.instance == ignore || entry.instance == null || !entry.instance.activeSelf || entry.data == null) continue;
                if (entry.data.yardGroundOnly && !entry.data.standsInYard) continue;   // another yard tile
                if (data.standsInYard && (entry.data.standsInYard || GameCore.Actors.MachineClearance.IsSolidData(entry.data))) return false;
                bool surface = entry.data.isFloor || entry.data.category == "Foundation" || entry.data.category == "Grounds";
                if (!surface) continue;
                foreach (var r in entry.instance.GetComponentsInChildren<Renderer>())
                    if (r.bounds.max.y > maxY + eps) return false;
            }
        }

        // 2. The terrain itself: the Ground layer must be under the cell centre, and low enough.
        Vector3 c = _grid.GetCellCenter(cell);
        int groundLayer = LayerMask.NameToLayer("Ground");
        int mask = groundLayer >= 0 ? (1 << groundLayer) : ~0;
        var hits = Physics.RaycastAll(new Vector3(c.x, 200f, c.z), Vector3.down, 400f, mask, QueryTriggerInteraction.Ignore);
        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
        foreach (var h in hits)
        {
            if (h.collider == null) continue;
            var po = h.collider.GetComponentInParent<PlacedObject>();
            if (po != null && po.data != null && po.data.yardGroundOnly) continue; // another yard tile
            return h.point.y <= maxY + eps;
        }
        return false; // no terrain under it = outside the game area
    }

    private bool IsGround(ObjDataSO data)
    {
        if (data == null) return false;
        return data.category == "Foundation" || data.category == "Grounds";
    }

    /// <summary>
    /// For a height-placed fixture that otherwise ignores every placement rule (see
    /// ObjDataSO.blockedByTallObstructions — e.g. a ceiling light): the one thing that still blocks
    /// it is a Wall or Racking object physically tall enough to reach the fixture's own placement
    /// height. Compares REAL rendered geometry (the existing object's actual top, from its renderer
    /// bounds) against PlacementFinalizer.GetFloorTopY(cell) + data.worldYOffset — the exact same
    /// formula the finalizer uses to place the fixture — rather than trusting ObjDataSO.objHeight,
    /// which isn't reliably in the same units/scale as the real mesh (verified: Wall.asset's
    /// objHeight is 9, nowhere near a real 9-metre wall). A rack's real top height also varies by
    /// how many levels are stacked, which only the live renderer bounds can answer correctly.
    /// </summary>
    private bool IsBlockedByTallObstruction(Vector2Int cell, ObjDataSO data, GameObject ignore)
    {
        var list = _grid.GetObjectsInCell(cell);
        if (list == null || list.Count == 0) return false;

        float fixtureY = PlacementFinalizer.GetFloorTopY(_grid, cell) + data.worldYOffset;

        foreach (var entry in list)
        {
            if (entry.instance == ignore) continue;
            if (entry.instance == null || !entry.instance.activeSelf || entry.data == null) continue;
            if (entry.data.category != "Walls" && entry.data.category != "Racking") continue;

            float entryTopY = 0f;
            foreach (var r in entry.instance.GetComponentsInChildren<Renderer>())
                entryTopY = Mathf.Max(entryTopY, r.bounds.max.y);

            if (entryTopY >= fixtureY)
                return true;
        }
        return false;
    }

    // =========================================================
    //  INTERNAL: VALIDATE ONE CELL ONLY
    // =========================================================
    /// <summary>True when any visible mesh of <paramref name="obj"/> actually stands (above the paving, ~5 cm) inside the grid cell's
    /// square. Used by flat paving to tell a reserved-but-empty footprint cell from a cell the object really occupies.</summary>
    private bool MeshStandsInCell(GameObject obj, Vector2Int cell)
    {
        if (obj == null) return false;
        Vector3 c = _grid.GetCellCenter(cell);
        float half = _grid.CellSize * 0.5f;
        foreach (var r in obj.GetComponentsInChildren<Renderer>())
        {
            if (!r.enabled || r is ParticleSystemRenderer) continue;
            var b = r.bounds;
            if (b.max.y < 0.05f) continue;                               // flat decal / paint
            if (b.min.y > 0.4f) continue;                                // floats above the ground (a raised gate arm): paving fits under it
            if (b.min.x < c.x + half && b.max.x > c.x - half && b.min.z < c.z + half && b.max.z > c.z - half)
                return true;
        }
        return false;
    }

    /// <summary>The second floor carries rooms and decoration on its deck; under a deck nothing tall may stand.</summary>
    private bool FloorAllows(Vector2Int cell, ObjDataSO data)
    {
        if (_grid.Level == 1)
            return SecondFloor.Deck.Contains(cell) && !SecondFloor.Exits.Contains(cell)
                && (RoomRules.IsStructure(data.id) || (SecondFloor.MayStandUpstairs(data) && !SecondFloor.Walled.Contains(cell)));
        if (!SecondFloor.IsUnderDeck(cell)) return true;
        if (SecondFloor.IsBuildingWall(data)) return SecondFloor.MayRaiseWall(cell);
        return SecondFloor.MayStandUnder(data)
            && (!data.isStackable || _grid.GetStackHeight(cell) + data.objHeight <= SecondFloor.GroundTop + SecondFloorRules.TallestUnder);
    }

    private bool IsSingleCellValid(Vector2Int cell, ObjDataSO data, GameObject ignore)
    {
        if (!FloorAllows(cell, data)) return false;

        if (data.yardGroundOnly && !IsYardGroundCell(cell, data, ignore))
            return false;

        if (data.ignorePlacementRules)
        {
            if (data.blockedByTallObstructions && IsBlockedByTallObstruction(cell, data, ignore))
                return false;
            return true;
        }

        if (!_grid.IsInsideGrid(cell))
            return false;

        if (PavingRules.IsBlankAsphalt(data))
            return true;

        var list = _grid.GetObjectsInCell(cell);
        if (list == null || list.Count == 0)
            return true;

        bool isPlacingGround = IsGround(data);

        foreach (var entry in list)
        {
            if (entry.instance == ignore)
                continue;

            // Skip destroyed or inactive entries (e.g. objects disabled by Undo)
            if (entry.instance == null || !entry.instance.activeSelf)
                continue;

            bool entryIsGround = IsGround(entry.data);

            // Paint never goes on paint: the two would flicker through each other (PavingRules).
            if (PavingRules.IsMarking(data) && PavingRules.IsMarking(entry.data))
                return false;

            // 1. Placing Ground/Foundation: only allowed to sit on top of Floor tiles.
            // Another Foundation/Ground already here always blocks placement — letting
            // two ground-category objects share a cell corrupts the stack order (index 0
            // is reserved for exactly one Foundation/Ground) and is what caused placed
            // foundations to merge meshes and leave behind orphaned tiles on delete.
            if (isPlacingGround)
            {
                // Flat paving (asphalt / curbs) is ignored: ground and foundations may go down over it (Mr Savage, 2026-12-21).
                if (entry.data.canOverlapBufferCells) continue;
                if (entryIsGround || !entry.data.isFloor) return false;
                continue;
            }

            // 2. Placing something else:
            // Allowed to overlap with Ground or Floor.
            if (entryIsGround || entry.data.isFloor)
                continue;

            // Flat paving (asphalt / curbs) may sit on another object's RESERVED cells (a gate road, a truck lane):
            // a buffer cell, or a footprint cell where none of that object's meshes actually stand.
            if (data.canOverlapBufferCells && (entry.isBuffer || !MeshStandsInCell(entry.instance, cell)))
                continue;

            // Flat paving (asphalt / curbs) never blocks anything: every object may stand on it (Mr Savage, 2026-12-21; was Barrier / Flavor only).
            if (entry.data.canOverlapBufferCells) continue;

            // SPECIAL CASE: Floors are allowed to overlap with anything (they shuffle to the bottom)
            if (data.isFloor)
                continue;

            // Objects that ignore rules or clear grid never block anything
            if (entry.data.ignorePlacementRules || entry.data.ClearsGridAfterPlacement)
                continue;

            // Door ↔ wall mutual ghosting:
            //   • A door (replacesWalls) ghosts through replaceable walls
            //   • A wall (canBeReplacedByDoor) ghosts through doors
            if (data.replacesWalls && entry.data.canBeReplacedByDoor) continue;
            if (data.canBeReplacedByDoor && entry.data.replacesWalls) continue;

            // --- OVERLAP CHECK ---
            // If there is any non-floor/non-ground object here, and we aren't stacking, then we are overlapping.
            if (!data.isStackable)
                return false;

            // --- VERTICAL STACK CHECK ---
            // If the existing object is not stackable, we cannot place anything on top of it.
            if (!entry.data.isStackable)
                return false;

            // Finally check if we've reached the maximum stack height
            if (!_grid.CanStack(cell, data))
                return false;
        }

        return true;
    }
}
