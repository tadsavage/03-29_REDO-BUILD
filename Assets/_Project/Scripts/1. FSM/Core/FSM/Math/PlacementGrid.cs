using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

[ExecuteAlways]
public class PlacementGrid : MonoBehaviour
{
    [Header("Grid Settings")]
    public float CellSize = 1.33f;
    public int Width = 50;
    public int Height = 50;
    public Vector3 Origin = Vector3.zero;
    /// <summary>0 = the ground floor, 1 = the second floor (its own grid, made by <see cref="SecondFloor"/>).</summary>
    [System.NonSerialized] public int Level;
    /// <summary>World height this grid's stacks start at: 0 on the ground, the underside of the deck upstairs.</summary>
    [System.NonSerialized] public float BaseY;

    [Header("Stacking Settings")]
    public float maxStackHeight = 9f;

    [Header("Visualizer Settings")]
    public bool UseVisualizer = false;
    public Material CellMaterial;
    public Transform VisualParent;

    [Header("Colors")]
    public Color FreeColor = new Color(0f, 0f, 0f, 0f);
    public Color OccupiedColor = new Color(1f, 0.4f, 0.4f, 0.6f);
    public Color SelectedColor = new Color(0.4f, 1f, 0.4f, 0.6f);
    public Color DeleteColor = new Color(1f, 1f, 0.2f, 0.5f);
    
    [System.Serializable]
    public struct PlacedObject
    {
        public GameObject instance;
        public ObjDataSO data;

        // True when this registration came from an ObjDataSO.bufferOffsets cell (a pure
        // occupancy/overlap reservation, e.g. a dock door's truck lane reaching across the yard)
        // rather than the object's real footprint. Buffer registrations still block other
        // placements via IsOccupied/overlap checks, but must NOT contribute to this cell's stack
        // height -- otherwise every reserved lane cell reports the full parent object's objHeight
        // (e.g. 9) even though nothing is physically there, which both fails future level-surface
        // checks nearby and makes build-preview indicator tiles float high above the real ground.
        public bool isBuffer;
    }
    [System.Serializable]
    public class DebugCell
    {
        public Vector2Int cell;
        public List<PlacedObject> items = new List<PlacedObject>();
    }
    // keep internal storage private
    private List<PlacedObject>[,] _cells;
    // inspector-friendly debug view
    [Header("Debug")]
    public List<DebugCell> DebugCells = new List<DebugCell>();
    [ContextMenu("Populate DebugCells")]
    public void PopulateDebugCells()
    {
        DebugCells.Clear();
        for (int x = 0; x < Width; x++)
            for (int y = 0; y < Height; y++)
            {
                var list = _cells[x, y];
                if (list != null && list.Count > 0)
                {
                    var dc = new DebugCell { cell = new Vector2Int(x, y), items = new List<PlacedObject>(list) };
                    DebugCells.Add(dc);
                }
            }
    }

    private float[,] _stackHeights;

    private Dictionary<int, GameObject> _activeVisuals;
    private Stack<GameObject> _pool;

    private void Awake()
    {
        if (Application.isPlaying)
            InitializeGrid();
    }


    private void OnValidate()
    {
        Width = Mathf.Max(1, Width);
        Height = Mathf.Max(1, Height);
        CellSize = Mathf.Max(0.01f, CellSize);
    }

    /// <summary>
    /// Allocates the grid backing storage only if it hasn't been already. Safe to call before
    /// operating on the grid (e.g. yard-floor population) when a load may have failed/early-returned
    /// and left _cells null. A no-op when the grid is already initialized, so existing data is kept.
    /// </summary>
    public void EnsureInitialized()
    {
        if (_cells == null)
            InitializeGrid();
    }

    public void InitializeGrid()
    {
        _cells = new List<PlacedObject>[Width, Height];
        _stackHeights = new float[Width, Height];

        for (int x = 0; x < Width; x++)
        {
            for (int y = 0; y < Height; y++)
            {
                _cells[x, y] = new List<PlacedObject>();
                _stackHeights[x, y] = 0f;
            }
        }

        if (UseVisualizer)
        {
            _activeVisuals ??= new Dictionary<int, GameObject>();
            _pool ??= new Stack<GameObject>();
            ClearAllVisuals();
        }
    }

    // ---------------------------------------------------------
    // GRID QUERIES
    // ---------------------------------------------------------
    public bool IsInsideGrid(Vector2Int cell)
    {
        return cell.x >= 0 && cell.y >= 0 && cell.x < Width && cell.y < Height;
    }

    public List<PlacedObject> GetObjectsInCell(Vector2Int cell)
    {
        if (!IsInsideGrid(cell) || _cells == null)
            return null;

        return _cells[cell.x, cell.y];
    }

    public bool IsOccupied(Vector2Int cell)
    {
        if (!IsInsideGrid(cell) || _cells == null)
            return true;

        var list = _cells[cell.x, cell.y];
        if (list == null || list.Count == 0)
            return false;

        // Foundations, Floors, ignorePlacementRules, ClearsGridAfterPlacement and flat paving (asphalt / curbs, 2026-12-21) do NOT count as occupied
        foreach (var entry in list)
        {
            if (!IsGround(entry.data) && !entry.data.isFloor && !entry.data.ignorePlacementRules && !entry.data.ClearsGridAfterPlacement && !entry.data.canOverlapBufferCells)
                return true;
        }
        return false;
    }

    public GameObject GetTopObject(Vector2Int cell)
    {
        if (!IsInsideGrid(cell) || _cells == null)
            return null;

        var list = _cells[cell.x, cell.y];
        if (list == null || list.Count == 0)
            return null;

        // Return the topmost NON-foundation NON-floor object that isn't a clearer.
        // Flat paving (asphalt / curbs) lies under everything: it is only returned when nothing else is here.
        GameObject paving = null;
        for (int i = list.Count - 1; i >= 0; i--)
        {
            if (!IsGround(list[i].data) && !list[i].data.isFloor && !list[i].data.ignorePlacementRules && !list[i].data.ClearsGridAfterPlacement)
            {
                if (list[i].data.canOverlapBufferCells) { if (paving == null) paving = list[i].instance; continue; }
                if (paving != null && list[i].data.category != "Barrier" && list[i].data.category != "Flavor") continue;   // e.g. a shack's reserved strip: keep the paving
                return list[i].instance;
            }
        }

        return paving;
    }

    private bool IsGround(ObjDataSO data)
    {
        if (data == null) return false;
        return data.category == "Foundation" || data.category == "Grounds";
    }

    // ---------------------------------------------------------
    // STACK HEIGHT & POSITIONING
    // ---------------------------------------------------------
    public void UpdateStackPositions(Vector2Int cell)
    {
        if (!IsInsideGrid(cell)) return;

        var list = _cells[cell.x, cell.y];
        if (list == null) return;

        float currentY = 0f;
        float surfaceY = 0f;     // height of the ground + floors only: flat paving sits on this, never on the objects above it
        bool groundHeightAdded = false;

        foreach (var entry in list)
        {
            if (entry.instance == null || !entry.instance.activeSelf) continue;

            bool isGround = IsGround(entry.data);

            // Walls and doors that mutually replace each other (canBeReplacedByDoor /
            // replacesWalls) occupy the SAME cell without being a real vertical stack — a
            // Shipping Door sitting where a wall segment used to be must sit at the SAME base
            // height as an ordinary wall, not on top of one. GetStackHeightIgnoringWalls()
            // already excludes these from height math for validation/preview; this mirrors
            // that exclusion here so a MOVE's final position (which recalculates via this
            // method, unlike initial placement which uses PlacementFinalizer's renderer-bounds
            // GetFloorTopY) doesn't stack a door's objHeight on top of a wall's.
            bool isWallOrDoor = entry.data != null && (entry.data.canBeReplacedByDoor || entry.data.replacesWalls);

            // Mobile NavMesh agents (workers, boss, etc.) manage their own Y via
            // PlacementFinalizer (renderer-bounds snap) and AiNavigation.Start() (NavMesh snap).
            // Never override their position here — objHeight is a logical thickness (0.05f),
            // not the actual floor elevation, so stacking math would put them at ~Y=0.
            if (entry.instance.GetComponent<NavMeshAgent>() != null) continue;

            // Pallets (Inventory category) own their exact world-space Y — computed per-pallet by
            // PalletHeightCalculator at offload-drop time (accounting for actual case-stack height)
            // and restored verbatim from the save's worldHeightY (PalletMasterRecord.WorldHeightY /
            // PlacedObject.worldSpaceYHeight). ObjDataSO.objHeight for a pallet is a flat placeholder
            // (0.165 for every pallet regardless of how many cases it's actually carrying) — letting
            // the generic stacking math below reposition a pallet using that flat height silently
            // collapses real, per-pallet stack heights into a uniform fake stack the next time ANY
            // grid rebuild runs (every save load, plus several live rebuild call sites). Confirmed via
            // in-editor test 2026-07-09: a saved stack at worldY 1.150/2.179 was clobbered to a
            // uniform 1.110/1.275 (exactly objHeight=0.165 apart) by this method. Skip entirely.
            if (entry.data.category == "Inventory") continue;

            // Buffer/reservation cells (see PlacedObject.isBuffer) hold the SAME instance as the
            // object's real footprint elsewhere -- they must not contribute additional height or
            // reposition the shared instance a second time.
            if (entry.isBuffer) continue;

            // Objects that ignore rules or clear grid — unless they are floors or grounds — sit on
            // top of whatever REAL surface is under them (GetFloorTopY: the floor/foundation's own
            // rendered top, 0 for bare yard) plus their own worldYOffset, exactly the formula
            // PlacementFinalizer used to place them in the first place. This used to hardcode
            // p.y = 0 unconditionally, which was wrong two different ways, both found live
            // 2026-09-21: (1) it silently overwrote whatever height PlacementFinalizer had just
            // computed the instant the object was added to the grid — a light with a real
            // worldYOffset (e.g. a flush ceiling fixture) landed back at Y=0 one call later; (2) a
            // pole-style light standing on a raised dock/foundation sank to ABSOLUTE world Y=0
            // instead of resting on the dock's own surface, partially burying its base in the slab.
            // GetFloorTopY(cell) + worldYOffset collapses to the old flat 0 exactly when there's no
            // floor under the cell AND worldYOffset is 0 (e.g. a waypoint on bare yard), so every
            // other ignorePlacementRules object's behavior is unchanged.
            if ((entry.data.ignorePlacementRules || entry.data.ClearsGridAfterPlacement) && !entry.data.isFloor && !isGround)
            {
                // Only the ROOT cell drives a multi-cell object's position. This loop runs once per footprint
                // cell (and again for every cell on each grid rebuild), and every pass used to snap the object to
                // THAT cell's centre - so the cell visited last won: a 3-cell charging station crept one cell per
                // rebuild (about four per load), ending up off the dock on bare ground at Y 0 (2026-10-18).
                var rootBd = entry.instance.GetComponent<BuildingData>();
                if (rootBd != null && rootBd.RootCell != cell) continue;

                Vector3 p = GetCellCenter(cell);
                p.y = PlacementFinalizer.GetFloorTopY(this, cell) + entry.data.worldYOffset;
                // Wall-mounted fixtures sit on the wall face, not the cell centre: keep their X/Z.
                if (entry.data.wallMounted)
                {
                    Vector3 cur = entry.instance.transform.position;
                    p.x = cur.x; p.z = cur.z;
                }
                entry.instance.transform.position = p;
                continue;
            }

            // Set position - Only the Root cell of a building should drive its transform position
            // Floor tiles have center-pivot meshes; offset by half height so the
            // tile's bottom aligns with the top of the surface below (currentY).
            // Flat paving (asphalt / curbs) on a reserved cell of another object (a guard shack's gate road) sits on the
            // ground, not on top of that object's height (it was lifted 2 m onto the booth's objHeight).
            bool isPaving = entry.data != null && entry.data.canOverlapBufferCells;
            float yPos = isGround ? 0f
                       : entry.data.isFloor ? currentY + entry.data.objHeight * 0.5f
                       : isPaving ? 0f          // flat paving stays at yard level (ParkingPieceSnap lays its paint); a foundation laid over it covers it (2026-12-21)
                       : currentY;

            var bd = entry.instance.GetComponent<BuildingData>();
            if (bd != null)
            {
                // A floor tile that's a real Transform child of another PlacedObject (a combined
                // Foundation's own default tiles) has its position governed entirely by Unity's
                // parent-child hierarchy — it moves/rotates for free whenever the parent does.
                // Repositioning it here with this cell's generic ground-stacking math is not just
                // redundant, it's actively wrong: MoveState's pickup removes the foundation from
                // the grid before removing its own tiles, and that removal's own UpdateStackPositions
                // call can catch a tile ALONE in the cell's list for one call, with no ground entry
                // ahead of it to establish stack height — collapsing the tile from foundation-top
                // height (~1.085) down to bare-ground floor height (~0.025), invisible/buried inside
                // the foundation mesh, with nothing ever correcting it afterward.
                bool isParentedChild = entry.instance.transform.parent != null &&
                    entry.instance.transform.parent.GetComponent<global::PlacedObject>() != null;

                if (!isParentedChild && bd.RootCell == cell)
                {
                    Vector3 pos = GetCellCenter(cell);
                    pos.y = BaseY + yPos;

                    var agent = entry.instance.GetComponent<NavMeshAgent>();
                    if (agent != null && agent.isActiveAndEnabled)
                    {
                        if (agent.isOnNavMesh)
                            agent.Warp(pos);
                        else
                            entry.instance.transform.position = pos;
                    }
                    else
                    {
                        entry.instance.transform.position = pos;
                    }
                }
            }
            else
            {
                // Fallback for items without building data
                Vector3 pos = GetCellCenter(cell);
                pos.y = BaseY + yPos;

                var agent = entry.instance.GetComponent<NavMeshAgent>();
                if (agent != null && agent.isActiveAndEnabled)
                {
                    if (agent.isOnNavMesh)
                        agent.Warp(pos);
                    else
                        entry.instance.transform.position = pos;
                }
                else
                {
                    entry.instance.transform.position = pos;
                }
            }

            // Increment height for next object
            // If multiple grounds exist, only add the height of the first one to avoid stacking foundations
            if (isGround)
            {
                if (!groundHeightAdded)
                {
                    currentY += entry.data.objHeight;
                    surfaceY += entry.data.objHeight;
                    groundHeightAdded = true;
                }
            }
            else if (isPaving)
            {
                // flat paving adds nothing to the stack above it
            }
            else if (!isWallOrDoor)
            {
                currentY += entry.data.objHeight;
                if (entry.data.isFloor) surfaceY += entry.data.objHeight;
            }
        }

        // Cache the total height for queries
        _stackHeights[cell.x, cell.y] = currentY;
    }

    public float GetStackHeight(Vector2Int cell, GameObject ignore = null)
    {
        if (!IsInsideGrid(cell))
            return 0f;

        float height = 0f;
        bool groundHeightAdded = false;

        var list = _cells[cell.x, cell.y];
        if (list == null)
            return 0f;

        foreach (var entry in list)
        {
            if (entry.instance == ignore || (entry.instance != null && !entry.instance.activeSelf))
                continue;

            // Buffer/reservation cells hold a reference to the SAME instance as the object's real
            // footprint elsewhere -- counting its objHeight here would be double-counting a mesh
            // that isn't actually present in this cell.
            if (entry.isBuffer)
                continue;
            // Flat paving (asphalt / curbs) adds no height: everything ignores it (Mr Savage, 2026-12-21). Its objHeight is 1.
            if (entry.data != null && entry.data.canOverlapBufferCells)
                continue;

            bool isGround = IsGround(entry.data);

            // Stackable objects (like Racks) always contribute to height, even if 
            // they clear the grid for other objects (like pallets).
            bool isStackable = entry.data != null && entry.data.isStackable;

            if ((entry.data.ignorePlacementRules || entry.data.ClearsGridAfterPlacement) && !entry.data.isFloor && !isGround && !isStackable)
                continue;

            if (isGround)
            {
                if (!groundHeightAdded)
                {
                    height += entry.data.objHeight;
                    groundHeightAdded = true;
                }
            }
            else
            {
                height += entry.data.objHeight;
            }
        }

        return height;
    }

    /// <summary>
    /// Returns the height of Ground/Foundation objects only. 
    /// Used for floor placement to ensure floors sit directly on the ground.
    /// </summary>
    public float GetGroundHeight(Vector2Int cell)
    {
        if (!IsInsideGrid(cell))
            return 0f;

        var list = _cells[cell.x, cell.y];
        if (list == null) return 0f;

        float height = 0f;
        foreach (var entry in list)
        {
            if (IsGround(entry.data))
            {
                height += entry.data.objHeight;
                break; // Only first foundation contributes
            }
        }
        return height;
    }

    /// <summary>
    /// Same as GetStackHeight but skips entries whose data has canBeReplacedByDoor == true.
    /// Used by the validator when placing a door so walls don't inflate per-cell heights
    /// and cause the level-surface check to fail across a multi-cell door footprint.
    /// </summary>
    public float GetStackHeightIgnoringWalls(Vector2Int cell, GameObject ignore = null)
    {
        if (!IsInsideGrid(cell)) return 0f;

        var list = _cells[cell.x, cell.y];
        if (list == null) return 0f;

        float height = 0f;
        bool groundHeightAdded = false;

        foreach (var entry in list)
        {
            if (entry.instance == ignore || (entry.instance != null && !entry.instance.activeSelf))
                continue;
            if (entry.data != null && (entry.data.canBeReplacedByDoor || entry.data.replacesWalls))
                continue;
            if (entry.isBuffer)
                continue;
            // Flat paving (asphalt / curbs) adds no height: everything ignores it (Mr Savage, 2026-12-21). Its objHeight is 1.
            if (entry.data != null && entry.data.canOverlapBufferCells)
                continue;

            bool isGround = IsGround(entry.data);

            // Stackable objects (like Racks) always contribute to height.
            bool isStackable = entry.data != null && entry.data.isStackable;

            if ((entry.data.ignorePlacementRules || entry.data.ClearsGridAfterPlacement) && !entry.data.isFloor && !isGround && !isStackable)
                continue;

            if (isGround)
            {
                if (!groundHeightAdded) { height += entry.data.objHeight; groundHeightAdded = true; }
            }
            else
            {
                height += entry.data.objHeight;
            }
        }

        return height;
    }

    public bool CanStack(Vector2Int cell, ObjDataSO data)
{
        if (!IsInsideGrid(cell))
            return false;

        float current = GetStackHeight(cell);
        float newHeight = current + data.objHeight;

        return newHeight <= maxStackHeight;
    }

    // ---------------------------------------------------------
    // ADD / REMOVE OBJECTS
    // ---------------------------------------------------------
/// <summary>
    /// Where a floor goes in a cell's stack: after every ground, and after every other floor - EXCEPT
    /// a combined foundation's own default tile (a real child of another PlacedObject), which always
    /// goes directly above the ground, beneath any placed floor (shipping lane, pedestrian, MHE).
    /// UpdateStackPositions never repositions a parented tile (the hierarchy owns its Y), so if a
    /// lane sat BEFORE the tile in the list - which load order / RebuildFromRegistry decided
    /// arbitrarily - the lane was given the tile's exact height and z-fought it: the lane tile
    /// "disappeared" and only the plain tile drew.
    /// </summary>
    private int FloorInsertIndex(List<PlacedObject> list, GameObject obj)
    {
        bool isDefaultTile = obj != null && obj.transform.parent != null &&
                             obj.transform.parent.GetComponent<global::PlacedObject>() != null;
        int insertIdx = 0;
        for (int i = 0; i < list.Count; i++)
        {
            if (IsGround(list[i].data) || (!isDefaultTile && list[i].data.isFloor))
                insertIdx = i + 1;
            else if (!IsGround(list[i].data) && !list[i].data.isFloor)
                break;
        }
        return insertIdx;
    }

    public void AddStackObject(Vector2Int cell, GameObject obj, ObjDataSO data, bool isBuffer = false)
    {
        if (!IsInsideGrid(cell))
            return;

        var list = _cells[cell.x, cell.y];

        if (IsGround(data))
        {
            // Grounds go at the very bottom
            list.Insert(0, new PlacedObject { instance = obj, data = data, isBuffer = isBuffer });
        }
        else if (data.isFloor)
        {
            // Floors go after grounds but before everything else
            list.Insert(FloorInsertIndex(list, obj), new PlacedObject { instance = obj, data = data, isBuffer = isBuffer });
        }
        else
        {
            // Normal objects go on top
            list.Add(new PlacedObject { instance = obj, data = data, isBuffer = isBuffer });
        }

        UpdateStackPositions(cell);

        if (UseVisualizer)
        {
            if (IsOccupied(cell))
                SetCellVisual(cell, OccupiedColor);
            else
                SetCellVisual(cell, FreeColor);
        }
    }

    public void RemoveStackObject(Vector2Int cell, GameObject obj, ObjDataSO data)
    {
        if (!IsInsideGrid(cell))
            return;

        var list = _cells[cell.x, cell.y];
        if (list == null || list.Count == 0)
            return;

        for (int i = list.Count - 1; i >= 0; i--)
        {
            if (list[i].instance == obj)
            {
                list.RemoveAt(i);
            }
        }

        UpdateStackPositions(cell);

        if (UseVisualizer)
        {
            if (IsOccupied(cell))
                SetCellVisual(cell, OccupiedColor);
            else
                SetCellVisual(cell, FreeColor);
        }
    }

    public void ClearCell(Vector2Int cell, bool destroyObject)
    {
        if (!IsInsideGrid(cell))
            return;

        var list = _cells[cell.x, cell.y];
        for (int i = list.Count - 1; i >= 0; i--)
        {
            var entry = list[i];
            
            // Do NOT clear floors or foundations here. Replacement is handled separately.
            if (entry.data != null && (entry.data.isFloor || IsGround(entry.data)))
                continue;

            if (destroyObject && entry.instance != null)
                Destroy(entry.instance);

            list.RemoveAt(i);
        }

        UpdateStackPositions(cell);

        if (UseVisualizer)
        {
            if (IsOccupied(cell))
                SetCellVisual(cell, OccupiedColor);
            else
                SetCellVisual(cell, FreeColor);
        }
    }

    // ---------------------------------------------------------
    // POSITION HELPERS
    // ---------------------------------------------------------
    public Vector2Int WorldToCell(Vector3 worldPos)
    {
        Vector3 local = worldPos - Origin;
        int x = Mathf.FloorToInt(local.x / CellSize);
        int y = Mathf.FloorToInt(local.z / CellSize);
        return new Vector2Int(x, y);
    }

    public Vector3 CellToWorld(Vector2Int cell)
    {
        return Origin + new Vector3(cell.x * CellSize, 0f, cell.y * CellSize);
    }

    public Vector3 GetCellCenter(Vector2Int cell)
    {
        return CellToWorld(cell) + new Vector3(CellSize * 0.5f, 0f, CellSize * 0.5f);
    }

    // ---------------------------------------------------------
    // VISUALIZER
    // ---------------------------------------------------------
    private int CellIndex(Vector2Int cell) => cell.x + cell.y * Width;

    private void EnsureMaterial()
    {
        if (CellMaterial != null) return;

        Shader shader = Shader.Find("Unlit/Color");
        if (shader == null) shader = Shader.Find("Standard");

        CellMaterial = new Material(shader);
    }

    private GameObject GetPooledVisual()
    {
        if (_pool != null && _pool.Count > 0)
        {
            var go = _pool.Pop();
            go.SetActive(true);
            return go;
        }

        var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
        quad.name = "CellVisual";
        quad.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
        if (VisualParent != null) quad.transform.SetParent(VisualParent, true);

        DestroyImmediate(quad.GetComponent<Collider>());

        EnsureMaterial();
        quad.GetComponent<MeshRenderer>().sharedMaterial = CellMaterial;

        return quad;
    }

    private void ReturnToPool(GameObject go)
    {
        go.SetActive(false);
        _pool ??= new Stack<GameObject>();
        _pool.Push(go);
    }

    private void SetCellVisual(Vector2Int cell, Color color)
    {
        if (!UseVisualizer || !IsInsideGrid(cell)) return;

        _activeVisuals ??= new Dictionary<int, GameObject>();
        _pool ??= new Stack<GameObject>();

        int idx = CellIndex(cell);

        if (!_activeVisuals.TryGetValue(idx, out var go))
        {
            go = GetPooledVisual();
            _activeVisuals[idx] = go;
        }

        go.transform.position = GetCellCenter(cell) + new Vector3(0f, 0.01f, 0f);
        go.transform.localScale = new Vector3(CellSize, CellSize, 1f);

        var rend = go.GetComponent<MeshRenderer>();
        rend.material.color = color;
    }

    private void ClearAllVisuals()
    {
        if (_activeVisuals == null) return;

        foreach (var kv in _activeVisuals)
            if (kv.Value != null)
                DestroyImmediate(kv.Value);

        _activeVisuals.Clear();
        _pool?.Clear();
    }

    public void ToggleVisualizer()
    {
        UseVisualizer = !UseVisualizer;

        if (!UseVisualizer)
            ClearAllVisuals();
        else
            RedrawAllVisuals();
    }

    public void RedrawAllVisuals()
    {
        if (!UseVisualizer) return;

        ClearAllVisuals();

        for (int x = 0; x < Width; x++)
        {
            for (int y = 0; y < Height; y++)
            {
                Vector2Int cell = new Vector2Int(x, y);
                if (IsOccupied(cell))
                    SetCellVisual(cell, OccupiedColor);
            }
        }
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.red;

        for (int x = 0; x <= Width; x++)
        {
            Vector3 start = Origin + new Vector3(x * CellSize, 0f, 0f);
            Vector3 end = Origin + new Vector3(x * CellSize, 0f, Height * CellSize);
            Gizmos.DrawLine(start, end);
        }

        for (int y = 0; y <= Height; y++)
        {
            Vector3 start = Origin + new Vector3(0f, 0f, y * CellSize);
            Vector3 end = Origin + new Vector3(Width * CellSize, 0f, y * CellSize);
            Gizmos.DrawLine(start, end);
        }
    }
    /// <summary>
    /// Rebuild internal grid storage from the global PlacedObjectRegistry at runtime.
    /// Call this after loading/spawning objects so _cells/_stackHeights match the scene.
    /// </summary>
    public void RebuildFromRegistry()
    {
        // Recreate storage
        _cells = new List<PlacedObject>[Width, Height];
        _stackHeights = new float[Width, Height];

        for (int x = 0; x < Width; x++)
        {
            for (int y = 0; y < Height; y++)
            {
                _cells[x, y] = new List<PlacedObject>();
                _stackHeights[x, y] = 0f;
            }
        }

        // Populate from registry
        foreach (var placed in PlacedObjectRegistry.All)
        {
            if (placed == null || placed.data == null || placed.level != Level)
                continue;

            // CRITICAL FIX: Use world position to determine the root cell for scene objects
            // This ensures manually placed Editor objects are correctly registered.
            Vector2Int root = WorldToCell(placed.transform.position);
            
            // Sync the PlacedObject data so saving/moving works correctly
            placed.gridX = root.x;
            placed.gridY = root.y;

            if (!IsInsideGrid(root))
            {
                continue;
            }

            // Compute rotation + footprint using SAME convention as placement / move
            float rotDeg = placed.rotation * 90f;
            Vector2Int[] offsets = placed.data.GetFootprintOffsets(-rotDeg);

            if (offsets == null || offsets.Length == 0)
            {
                continue;
            }

            // Initialize BuildingData once so MoveState has correct root/rotation/offsets
            var bd = placed.GetComponent<BuildingData>();
            if (bd != null)
            {
                bd.Initialize(root, rotDeg, offsets, placed.data);
            }

            // Register this object in EVERY footprint cell
            for (int fi = 0; fi < offsets.Length; fi++)
            {
                Vector2Int o = offsets[fi];
                bool isBufferCell = fi >= placed.data.CoreFootprintCellCount;
                Vector2Int cell = root + o;

                if (!IsInsideGrid(cell))
                {
                    continue;
                }

                var list = _cells[cell.x, cell.y];

                // Avoid duplicates per cell
                bool exists = false;
                for (int i = 0; i < list.Count; i++)
                {
                    if (list[i].instance == placed.gameObject)
                    {
                        exists = true;
                        break;
                    }
                }
                if (exists)
                    continue;

                // Foundations at bottom, Floors after, others on top
                if (IsGround(placed.data))
                {
                    list.Insert(0, new PlacedObject { instance = placed.gameObject, data = placed.data, isBuffer = isBufferCell });
                }
                else if (placed.data.isFloor)
                {
                    list.Insert(FloorInsertIndex(list, placed.gameObject), new PlacedObject { instance = placed.gameObject, data = placed.data, isBuffer = isBufferCell });
                }
                else
                {
                    list.Add(new PlacedObject { instance = placed.gameObject, data = placed.data, isBuffer = isBufferCell });
                }
                }
                }

                // Second pass: Update all cell heights and positions
                for (int x = 0; x < Width; x++)
                {
                for (int y = 0; y < Height; y++)
                {
                UpdateStackPositions(new Vector2Int(x, y));
                }
                }

        if (UseVisualizer)
            RedrawAllVisuals();
    }

    public void LogGridVsRegistryDiagnostics()
    {
        int totalRegistry = PlacedObjectRegistry.Count;
        int missingInGrid = 0;
        int misplaced = 0;

        foreach (var placed in PlacedObjectRegistry.All)
{
            if (placed == null || placed.data == null || placed.level != Level) continue;

            Vector2Int expected = new Vector2Int(placed.gridX, placed.gridY);

            if (!IsInsideGrid(expected))
            {
                Debug.LogWarning($"Diagnostics: {placed.name} expected {expected} OUTSIDE grid bounds.");
                continue;
            }

            bool found = false;
            var list = _cells[expected.x, expected.y];
            if (list != null)
            {
                for (int i = 0; i < list.Count; i++)
                {
                    if (list[i].instance == placed.gameObject)
                    {
                        found = true;
                        break;
                    }
                }
            }

            if (!found)
            {
                // try to find it anywhere
                bool foundElsewhere = false;
                for (int x = 0; x < Width && !foundElsewhere; x++)
                {
                    for (int y = 0; y < Height && !foundElsewhere; y++)
                    {
                        var other = _cells[x, y];
                        if (other == null) continue;
                        for (int i = 0; i < other.Count; i++)
                        {
                            if (other[i].instance == placed.gameObject)
                            {
                                foundElsewhere = true;
                                Debug.LogWarning($"Diagnostics: {placed.name} stored at {x},{y} but registry says {expected}.");
                                misplaced++;
                                break;
                            }
                        }
                    }
                }

                if (!foundElsewhere)
                {
                    Debug.LogWarning($"Diagnostics: {placed.name} missing from grid at {expected}.");
                    missingInGrid++;
                }
            }
        }

    }
}
