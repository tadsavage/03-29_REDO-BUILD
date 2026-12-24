using System.Collections.Generic;
using UnityEngine;

[System.Flags]
public enum AgentType
{
    None  = 0,
    Human = 1 << 0,
    MHE   = 1 << 1,
    Rat   = 1 << 2,
}

[CreateAssetMenu(fileName = "ObjDataSO", menuName = "Scriptable Objects/ObjDataSO")]
public class ObjDataSO : ScriptableObject
{
    [Header("Basic Info")]
    public int id;
    public string objName;
    public int cost;
    public int hourlyCost;
    public string category;

    [Tooltip("General Ledger line for hourly-cost reporting (FinancialBreakdownPanel). Defaults " +
             "to a value derived from 'category' (see FinanceCategory.ForGLLine) via the " +
             "Tools/ObjData/Auto-Assign GL Lines batch tool, but can be hand-overridden per asset " +
             "for exceptions (e.g. a specific door, vehicle, or transport item).")]
    public string GL_Line;

    [Header("Prefab + Visuals")]
    public GameObject prefab;
    public Texture2D icon;

    [Header("Special Rules")]
    [Tooltip("If true, this object ignores all placement rules, always places at y=0, and never blocks anything.")]
    public bool ignorePlacementRules = false;

    [Tooltip("Yard tile rule: can ONLY be placed on bare terrain inside the game area (the Ground plane) " +
             "where the surface is at or below 'yardMaxSurfaceY'. Refuses cells on a foundation, slab, " +
             "or any raised floor, and cells outside the game area. Overrides ignorePlacementRules for placement checks.")]
    public bool yardGroundOnly = false;

    [Tooltip("Highest allowed surface Y (metres) under a yardGroundOnly tile.")]
    public float yardMaxSurfaceY = 0.035f;

    [Tooltip("With yardGroundOnly: a thing that stands in the yard (a dumpster), not something to drive on.")]
    public bool standsInYard = false;

    [Tooltip("If true, this object behaves like a floor/lane: non-blocking, no height, can be under other objects.")]
    public bool isFloor = false;

    [Tooltip("Enable on STRAIGHT wall segments only (not corners). When a door with 'replacesWalls' is placed " +
             "over this object, it will be removed and its sell-back value credited toward the door cost.")]
    public bool canBeReplacedByDoor = false;

    [Tooltip("Enable on door-type objects (ManDoor, RollupDoor, ShippingDoor). When placed, any overlapping " +
             "objects with 'canBeReplacedByDoor' are removed and their sell-back value offsets this door's cost.")]
    public bool replacesWalls = false;

    [Header("Behavior")]
    [Tooltip("If true, placing this object will clear all existing objects in the footprint area (like a bulldozer).")]
    public bool ClearsGridAfterPlacement = false;

    [Header("Pathfinding Clear (ie. Doors)")]
    [Tooltip("If true, this object will not instantiate a NavMesh Obstacle on placement - allowing agents to pass-thru. Object will still need a custom script foor door animations - etc.")]
    public bool pathfindingClear = false;

    [Tooltip("NavMesh Area index to assign to this object (if pathfindingClear is true). 0 = Walkable, 3 = MHE Lanes, 4 = Pedestrian Lanes.")]
    public int navArea = 0;

    [Tooltip("Which agent types are permitted to open/trigger this object (e.g. ManDoor). MHE excluded by default.")]
    public AgentType allowedAgents = AgentType.Human | AgentType.Rat;

    [Tooltip("If true, this object is a stairwell. A NavMeshLink is added for Human (Pedestrian) agents only — forklifts cannot use it.")]
    public bool CanUseStairs = false;

    [Header("Stacking")]
    [Tooltip("If true, this object can be stacked on top of others and contribute vertical height.")]
    public bool isStackable = false;

    [Tooltip("Physical height of this object in meters. Used to compute total stack height in a cell.")]
    public float objHeight = 1f;

    [Tooltip("World-space Y offset applied to this object when placed. Use this for objects like fixtures that need to spawn above ground level.")]
    public float worldYOffset = 0f;

    [Tooltip("For an ignorePlacementRules fixture (e.g. a ceiling light) that would otherwise place " +
             "over anything: still refuses a cell if a Wall or Racking object already there is tall " +
             "enough to physically reach this fixture's own placement height (the floor/foundation " +
             "surface at that cell, plus worldYOffset — the exact height PlacementFinalizer actually " +
             "places it at). Ignored entirely unless ignorePlacementRules is also true.")]
    public bool blockedByTallObstructions = false;

    [Tooltip("Wall-mounted fixture (e.g. a wall light): can ONLY be placed while the cursor is over a " +
             "straight wall, snaps to that wall's face, and only faces into or out of the room " +
             "(never along the wall). R flips it 180 degrees to the wall's other face. The prefab's " +
             "front must point along local -Z. Ignores the normal cell/footprint rules.")]
    public bool wallMounted = false;

    [Header("Auto-Floor")]
    [Tooltip("For Foundation objects: floor tile automatically placed on top when this foundation is placed. Leave null for non-foundation objects.")]
    public ObjDataSO defaultFloorTile;

    [Header("Footprint Settings")]
    [Tooltip("Base footprint size BEFORE rotation (width x height).")]
    public Vector2Int footprint = Vector2Int.one;

    [Tooltip("Optional custom footprint shape. If empty, rectangular footprint is used.")]
    public Vector2Int[] customShapeOffsets;

    [Tooltip("Extra cells reserved purely to block other placements (e.g. a truck apron/lane in " +
             "front of a dock door) -- included in grid occupancy and overlap checks like the core " +
             "footprint, but exempt from PlacementValidator's level-surface height check, since they " +
             "aren't part of the object's physical mesh and commonly span a height seam (e.g. a raised " +
             "dock slab bleeding onto plain yard ground). Rotates together with customShapeOffsets.")]
    public Vector2Int[] bufferOffsets;

    [Tooltip("Flat ground paving (blank asphalt, curbs) may be placed on other objects' RESERVED cells -- a guard shack's " +
             "gate road, a dock door's truck lane -- since paving a road is what those cells are for. The solid footprint " +
             "of those objects still blocks it.")]
    public bool canOverlapBufferCells;

    /// <summary>How many of the leading entries in GetFootprintOffsets() are the "real" footprint
    /// (the object's own mesh/collider area, which PlacementValidator requires a level surface under)
    /// as opposed to bufferOffsets appended after them. See bufferOffsets above.</summary>
    public int CoreFootprintCellCount =>
        (customShapeOffsets != null && customShapeOffsets.Length > 0) ? customShapeOffsets.Length : footprint.x * footprint.y;

    public Vector2Int[] GetFootprintOffsets(float rotation)
    {
        Vector2Int[] baseOffsets;

        // If custom shape exists, use it
        if (customShapeOffsets != null && customShapeOffsets.Length > 0)
        {
            baseOffsets = customShapeOffsets;
        }
        else
        {
            // Generate rectangular footprint in canonical orientation
            baseOffsets = new Vector2Int[footprint.x * footprint.y];
            int index = 0;
            for (int x = 0; x < footprint.x; x++)
            {
                for (int y = 0; y < footprint.y; y++)
                {
                    baseOffsets[index++] = new Vector2Int(x, y);
                }
            }
        }

        // Rotate using the SAME logic as custom shapes
        var rotatedCore = RotateOffsets(baseOffsets, rotation);

        if (bufferOffsets == null || bufferOffsets.Length == 0)
            return rotatedCore;

        // Buffer cells rotate the same way and are appended AFTER the core cells -- callers that need
        // just the core set (PlacementValidator's height check) rely on that ordering via
        // CoreFootprintCellCount rather than needing a second array threaded through every call site.
        var rotatedBuffer = RotateOffsets(bufferOffsets, rotation);
        var combined = new Vector2Int[rotatedCore.Length + rotatedBuffer.Length];
        rotatedCore.CopyTo(combined, 0);
        rotatedBuffer.CopyTo(combined, rotatedCore.Length);
        return combined;
    }


    private Vector2Int[] GenerateRectangularOffsets(float rotation)
    {
        Vector2Int size = GetRotatedFootprint(rotation);
        Vector2Int[] offsets = new Vector2Int[size.x * size.y];

        int index = 0;
        for (int x = 0; x < size.x; x++)
        {
            for (int y = 0; y < size.y; y++)
            {
                offsets[index++] = new Vector2Int(x, y);
            }
        }

        return offsets;
    }

    public Vector2Int GetRotatedFootprint(float rotation)
    {
        rotation = NormalizeRotation(rotation);

        if (rotation == 90f || rotation == 270f)
            return new Vector2Int(footprint.y, footprint.x);

        return footprint;
    }

    private Vector2Int[] RotateOffsets(Vector2Int[] baseOffsets, float rotation)
    {
        rotation = NormalizeRotation(rotation);

        Vector2Int[] result = new Vector2Int[baseOffsets.Length];

        for (int i = 0; i < baseOffsets.Length; i++)
        {
            Vector2Int o = baseOffsets[i];

            switch ((int)rotation)
            {
                case 0:
                    result[i] = new Vector2Int(o.x, o.y);
                    break;
                case 90:
                    result[i] = new Vector2Int(-o.y, o.x);
                    break;
                case 180:
                    result[i] = new Vector2Int(-o.x, -o.y);
                    break;
                case 270:
                    result[i] = new Vector2Int(o.y, -o.x);
                    break;
            }
        }

        return result;
    }
    private float NormalizeRotation(float r)
    {
        r %= 360f;
        if (r < 0) r += 360f;
        return Mathf.Round(r / 90f) * 90f;
    }
}
