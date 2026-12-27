using UnityEngine;
using UnityEngine.AI;
using Unity.AI.Navigation;

public class BuildingData : MonoBehaviour
{
    [SerializeField] private ObjDataSO objDataSO;
    public ObjDataSO Data => objDataSO;

    public Vector2Int RootCell { get; private set; }
    public float Rotation { get; private set; }
    public Vector2Int[] Offsets { get; private set; }

    private NavMeshObstacle _obstacle;
    private NavMeshModifier _modifier;

    public void Initialize(Vector2Int root, float rotation, Vector2Int[] offsets, ObjDataSO data = null)
    {
        if (data != null) objDataSO = data;

        RootCell = root;
        Rotation = rotation;
        Offsets = offsets;
        _obstacle = GetComponent<NavMeshObstacle>();
        _modifier = GetComponent<NavMeshModifier>();

        if (objDataSO != null)
            SetupNavigation();
        else
            Debug.LogWarning($"[BuildingData] Initialized on {gameObject.name} without ObjDataSO!");
    }

    private void SetupNavigation()
    {
        // Objects with a NavMeshAgent are dynamic agents — never add an obstacle to them.
        if (GetComponent<NavMeshAgent>() != null) return;

        // The second floor's deck and stairs are added to the walking surface by hand (NavMeshManager.AddSecondFloorSources): people only.
        if (Data.id == SecondFloorRules.DeckId || SecondFloorRules.IsStair(Data.id))
        {
            if (TryGetComponent<NavMeshObstacle>(out var box)) DestroyImmediate(box);
            if (!TryGetComponent(out _modifier)) _modifier = gameObject.AddComponent<NavMeshModifier>();
            _modifier.applyToChildren = true;
            _modifier.ignoreFromBuild = true;
            return;
        }

        // 1. ClearsGridAfterPlacement objects (Racks, Doors) — agents pass through freely.
        if (Data.ClearsGridAfterPlacement)
        {
            if (TryGetComponent<NavMeshObstacle>(out var oldObstacle))
                DestroyImmediate(oldObstacle);
            if (TryGetComponent<NavMeshModifier>(out var oldModifier))
                DestroyImmediate(oldModifier);
            return;
        }

        // 1a. Racking — leave whatever NavMeshObstacle/NavMeshModifier is authored on the prefab
        //     alone (Tad is hand-configuring rack obstacles with Carve=true himself). This used to
        //     unconditionally DestroyImmediate both components here so agents could navigate the
        //     aisle freely and the RTO could drive into rack lanes directly during putaway --
        //     removed at Tad's request 2026-07-26 after reverting the NavMesh-routing approach to
        //     rack avoidance (see navmesh-rack-avoidance-abandoned memory). Still return early:
        //     racks shouldn't fall through to the walkable-surface setup below.
        //     Only the orange 80" rack ever got its obstacle, though. The other seven had none, so routes ran straight THROUGH them and a
        //     reach truck stood at the rack until it gave the pallet up (yellow racks, seen live 2026-12-27). A rack without one gets the same box.
        if (Data.category == "Racking")
        {
            if (_obstacle == null)
            {
                _obstacle = gameObject.AddComponent<NavMeshObstacle>();
                _obstacle.shape = NavMeshObstacleShape.Box;
                _obstacle.size = new Vector3(1.375f * Data.footprint.x, 2f, 1.25f);
                _obstacle.center = new Vector3(-0.665f * (Data.footprint.x - 1), 0.8f, 0f);   // the second square of a full rack is on its -X side
                _obstacle.carveOnlyStationary = true;
                _obstacle.carving = true;
            }
            return;
        }

        // 2. Walkable surfaces (Floors, Foundations, Stairs, etc.)
        bool isWalkableSurface = Data.pathfindingClear || Data.isFloor || Data.ignorePlacementRules
                              || Data.isStackable || Data.CanUseStairs
                              || Data.category == "Foundation" || Data.category == "Grounds";

        if (Data.category == "Walls" && !Data.pathfindingClear)
            isWalkableSurface = false;

        if (isWalkableSurface)
        {
            if (_modifier == null) _modifier = GetComponent<NavMeshModifier>();
            if (_modifier == null) _modifier = gameObject.AddComponent<NavMeshModifier>();

            _modifier.applyToChildren = true;
            _modifier.overrideArea = true;
            _modifier.area = Data.navArea;

            if (Data.category == "Foundation" || Data.category == "Grounds")
            {
                // Ground surfaces must never have a carving obstacle — it punches a
                // hole through the NavMesh across the whole XZ footprint, destroying
                // the walkable surface that floor tiles bake on top of the slab.
                if (TryGetComponent<NavMeshObstacle>(out var oldObstacle))
                    DestroyImmediate(oldObstacle);
                _modifier.ignoreFromBuild = false;
            }
            else if (Data.isStackable)
            {
                // Stackable objects (racks, shelving): carving obstacle blocks agent
                // access under/through them while keeping the floor surface walkable.
                ConfigureObstacle();
                // Pallets (Inventory) must NOT be baked as geometry. They are transient — lifted and
                // set down constantly — and baked geometry only changes on a REBAKE, so every pallet
                // that got picked up left its footprint behind in the NavMesh until the next bake
                // (the "pallets leaving their shape in the mesh" artifact). Excluded from the build
                // they block purely by carving, which updates live with no rebake at all.
                // Racks/shelving stay IN the bake: they are static, and their deck is real walkable
                // surface that agents path across.
                _modifier.ignoreFromBuild = Data.category == "Inventory";
            }
            else if (Data.isFloor)
            {
                // Walkable surface itself — no obstacle (would punch through the baked mesh).
                if (TryGetComponent<NavMeshObstacle>(out var oldObstacle))
                    DestroyImmediate(oldObstacle);
                _modifier.ignoreFromBuild = false;
            }
            else if (Data.CanUseStairs)
            {
                // Root stairwell body excluded from baking — children are the walkable surfaces.
                if (TryGetComponent<NavMeshObstacle>(out var oldObstacle))
                    DestroyImmediate(oldObstacle);

                _modifier.applyToChildren = false;
                _modifier.ignoreFromBuild = true;

                foreach (Transform child in transform)
                {
                    var childMod = child.GetComponent<NavMeshModifier>();
                    if (childMod == null) childMod = child.gameObject.AddComponent<NavMeshModifier>();
                    childMod.applyToChildren = false;
                    childMod.overrideArea    = true;
                    childMod.area            = Data.navArea;
                    childMod.ignoreFromBuild = false;
                }
                // NavMeshLinks are placed manually in the prefab — no code generation needed.
            }
            else
            {
                if (TryGetComponent<NavMeshObstacle>(out var oldObstacle))
                    DestroyImmediate(oldObstacle);
                _modifier.ignoreFromBuild = true;
            }

            return;
        }

        // 2b. Walk-in rooms (the Break Room, the Buyer's Office): people go INSIDE, so the footprint must not be carved as one solid
        // box (it was, until 2026-12-13: nobody could walk into either room; workers rested outside and the Buyer was teleported to her
        // seat). Their walls and big furniture carve instead; the floor under them is the warehouse floor (the room is not baked).
        if (GetComponent<BreakRoom>() != null || GetComponent<BuyerOffice>() != null)
        {
            if (TryGetComponent<NavMeshObstacle>(out var roomBox)) DestroyImmediate(roomBox);
            _obstacle = null;
            WalkInRoomObstacles(transform);
            if (_modifier == null) _modifier = GetComponent<NavMeshModifier>();
            if (_modifier == null) _modifier = gameObject.AddComponent<NavMeshModifier>();
            _modifier.ignoreFromBuild = true;
            return;
        }

        // 3. Standard blocking objects (Walls, Barriers, MHE) — carving obstacle only.
        ConfigureObstacle();

        // Included in the Walls layer mask but must be ignored from geometry build;
        // blocking is done via carving only to avoid messy vertical NavMesh geometry.
        if (_modifier == null) _modifier = GetComponent<NavMeshModifier>();
        if (_modifier == null) _modifier = gameObject.AddComponent<NavMeshModifier>();
        _modifier.ignoreFromBuild = true;
    }

    /// <summary>A carving box on every wall (tall and thin) and every big piece of floor-standing furniture of a walk-in room.
    /// Doors, chairs, small things, rugs and anything hung up high are left open. Each box sits on the mesh's own object, sized to its
    /// mesh, so it turns with the room.</summary>
    private static void WalkInRoomObstacles(Transform room)
    {
        foreach (var mr in room.GetComponentsInChildren<MeshRenderer>(true))
        {
            var mf = mr.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) continue;
            if (Named(mr.transform, room, "Door") || mr.name.IndexOf("Chair", System.StringComparison.OrdinalIgnoreCase) >= 0) continue;
            Bounds wb = mr.bounds;
            Vector3 s = wb.size;
            float floorY = room.position.y;
            bool wall = s.y > 2f && Mathf.Min(s.x, s.z) < 0.35f && Mathf.Max(s.x, s.z) > 0.8f;
            bool furniture = s.y > 0.5f && wb.min.y < floorY + 0.5f && s.x * s.z > 0.12f && s.x < 4f && s.z < 4f;
            if (!wall && !furniture) continue;
            if (mr.GetComponent<NavMeshObstacle>() != null) continue;
            var ob = mr.gameObject.AddComponent<NavMeshObstacle>();
            ob.shape = NavMeshObstacleShape.Box;
            ob.center = mf.sharedMesh.bounds.center;
            ob.size = mf.sharedMesh.bounds.size;
            ob.carving = true;
            ob.carveOnlyStationary = true;
        }
    }

    private static bool Named(Transform t, Transform stop, string part)
    {
        for (; t != null && t != stop; t = t.parent)
            if (t.name.IndexOf(part, System.StringComparison.OrdinalIgnoreCase) >= 0) return true;
        return false;
    }

    private void ConfigureObstacle()
    {
        if (_obstacle == null) _obstacle = gameObject.GetComponent<NavMeshObstacle>();
        if (_obstacle == null) _obstacle = gameObject.AddComponent<NavMeshObstacle>();

        _obstacle.shape = NavMeshObstacleShape.Box;

        bool isInventory = Data != null && Data.category == "Inventory";

        // Inventory used to be excluded from carving ("prevents octagonal holes in the staging lanes
        // and racks") and baked in as walkable geometry instead. That traded one artifact for two
        // worse ones: a NON-carving obstacle does not block at all — agents walked straight through
        // pallets, merely nudged by RVO steering — and a baked footprint only clears on a rebake, so
        // lifted pallets left their shape in the mesh. Carving is the mechanism built for objects
        // that move, so everything carves now; the octagonal artifact was really a SIZING problem,
        // handled just below.
        _obstacle.carving = true;
        _obstacle.carveOnlyStationary = true;

        // Cell pitch is 1.33 (hence the 0.665 half-cell offsets). The stock 1.35 box is very slightly
        // WIDER than its own cell, so neighbouring obstacles overlap and their carves merge into the
        // blobby shapes that made carving look unusable for pallets. Inventory gets a box inset
        // inside its cell so each pallet carves a clean, separate footprint; everything else keeps
        // the original size, which racks and walls are already tuned around.
        // (The old comment here claimed a 0.75f factor while the code used 1.35f — it was stale.)
        float perCell    = isInventory ? 1.15f : 1.35f;
        float gridSpaceX = Data.footprint.x * perCell;
        float gridSpaceZ = Data.footprint.y * perCell;
        float centerX    = (Data.footprint.x - 1) * 0.665f;
        float centerZ    = (Data.footprint.y - 1) * 0.665f;

        _obstacle.size   = new Vector3(gridSpaceX, Data.objHeight, gridSpaceZ);
        _obstacle.center = new Vector3(centerX, Data.objHeight * 0.45f, centerZ);
        if (TryGetComponent<RoomWallHeight>(out var wall)) FitObstacle(wall.Height);
    }

    /// <summary>A lower room wall blocks no higher than it stands, or it would cut a hole in the deck above.</summary>
    public void FitObstacle(float height)
    {
        if (_obstacle == null && !TryGetComponent(out _obstacle)) return;
        height = Mathf.Min(height, Data.objHeight);
        _obstacle.size = new Vector3(_obstacle.size.x, height, _obstacle.size.z);
        _obstacle.center = new Vector3(_obstacle.center.x, height * 0.45f, _obstacle.center.z);
    }

    /// <summary>A pallet riding on a machine (a reach truck's PalletAnchor, a dock stocker's or jack's forks) must not carve the NavMesh: with
    /// carveOnlyStationary it cut a hole under the machine every time it stood still. Several pickup paths never switched the obstacle off
    /// (dock stocker pickups, resumed carries), so this follows the parent instead: under a machine = off, back on the floor / a rack = on.</summary>
    private void OnTransformParentChanged()
    {
        if (objDataSO == null || objDataSO.category != "Inventory") return;
        var ob = _obstacle != null ? _obstacle : GetComponent<NavMeshObstacle>();
        if (ob == null) return;
        ob.enabled = transform.parent == null || transform.GetComponentInParent<MHEOperatorSlot>() == null;
    }

    public void Delete()
    {
        Destroy(gameObject);
    }
}
