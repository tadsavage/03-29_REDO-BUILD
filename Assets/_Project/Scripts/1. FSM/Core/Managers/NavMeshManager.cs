using UnityEngine;
using Unity.AI.Navigation;
using UnityEngine.AI;
using System.Collections;
using System.Collections.Generic;

public class NavMeshManager : MonoBehaviour
{
    private static readonly System.Collections.Generic.HashSet<string> s_warnedNoLedge = new();
    public static NavMeshManager Instance { get; private set; }

    // ── Startup Signal ──────────────────────────────────────────────────────────
    // Fired once after every bake (sync or async) completes.
    // AiNavigation subscribes to this instead of polling agent.isOnNavMesh.
    public static event System.Action OnNavMeshReady;
    public static bool IsReady { get; private set; }

    [SerializeField] private List<NavMeshSurface> _surfaces = new List<NavMeshSurface>();
    [SerializeField] private float _debounceTime = .50f;

    [Tooltip("Objects always excluded from NavMesh baking (e.g. the ground plane). Assign once in the Inspector — survives crashes and play mode.")]
    [SerializeField] private List<GameObject> _alwaysExclude = new List<GameObject>();

    private Coroutine _updateCoroutine;
    private bool _isDirty;
    private bool _isUpdating;

    // ── Incremental per-cell top-floor cache ────────────────────────────────────
    // AddFloorNavMeshSources() used to rebuild this by scanning ALL of
    // PlacedObjectRegistry (9,400+ yard tiles alone) on EVERY rebake — including the
    // ~every-25s stuck-agent rebake, which never actually changes floor topology. That
    // full rescan + fresh Dictionary build was the dominant cost behind multi-MB GC
    // spikes recurring throughout play. Maintained incrementally via PlacedObjectRegistry's
    // (Un)Registered events instead: O(1) per placement/removal, O(0) — direct reuse —
    // on every rebake that doesn't touch floor tiles at all (the common case).
    private readonly Dictionary<Vector2Int, PlacedObject> _floorTopCache = new();
    private PlacementGrid _grid;

    // ── Incremental stair / racking caches ──────────────────────────────────────
    // AddStairRampSources() used to call Object.FindObjectsByType<BuildingData>() — scanning
    // EVERY placed object in the scene just to find the rare stair-capable ones — on every
    // single rebake. BuildMarkups() did the same thing scanning ALL of PlacedObjectRegistry
    // just to find Racking objects. Same shape of problem as the floor cache above (and same
    // fix): maintain a small incremental list via the registry's (Un)Registered events instead
    // of rescanning everything each time.
    private readonly List<BuildingData> _stairBuildingDataCache = new();
    private readonly List<PlacedObject> _rackingCache = new();
    private readonly List<PlacedObject> _peopleDoorCache = new();

    /// <summary>How much route finding all walkers and machines together get per frame. Unity's own 100 is far too little for this map: with 31
    /// people a route took up to 8 real seconds and people gave their jobs back before they had one (measured 2026-12-27: 1 in 10 routes over
    /// 2.3 s at 100, 0.07 s at 2000, same frame rate).</summary>
    private const int PathIterationsPerFrame = 2000;

    private void Awake()
    {
        Instance = this;
        NavMesh.pathfindingIterationsPerFrame = PathIterationsPerFrame;
        _surfaces = new List<NavMeshSurface>(Object.FindObjectsByType<NavMeshSurface>());
        foreach (var s in _surfaces)
        {
            if (s == null) continue;
            // Keeps flat floor/stair triangles snapped accurately to the real mesh surface instead of dipping
            // below FloorTiles and showing diagonal occlusion cutouts in the AI Navigation debug overlay.
            s.buildHeightMesh = true;
            if (s.name.Contains("Human")) { s.overrideVoxelSize = true; s.voxelSize = 0.065f; }
        }

        // Enforce exclusions at runtime regardless of saved NavMeshModifier state.
        foreach (var go in _alwaysExclude)
        {
            if (go == null) continue;
            var mod = go.GetComponent<NavMeshModifier>();
            if (mod == null) mod = go.AddComponent<NavMeshModifier>();
            mod.ignoreFromBuild = true;
            mod.applyToChildren = true;
        }

        // Seed the cache once from whatever's already placed (scene-authored tiles, or a
        // save already restored before this Awake ran) — every change after this point is
        // captured incrementally via the registry events instead of a re-scan.
        _grid = SceneLookup.Grid;
        foreach (var placed in PlacedObjectRegistry.All)
        {
            TryAddFloorToCache(placed);
            TryAddStairToCache(placed);
            TryAddRackingToCache(placed);
            TryAddPeopleDoorToCache(placed);
        }

        PlacedObjectRegistry.OnRegistered   += OnPlacedObjectRegistered;
        PlacedObjectRegistry.OnUnregistered += OnPlacedObjectUnregistered;
        PlacedObjectRegistry.OnCleared      += OnPlacedObjectsCleared;
    }

    private void OnPlacedObjectsCleared()
    {
        _floorTopCache.Clear();
        _stairBuildingDataCache.Clear();
        _rackingCache.Clear();
        _peopleDoorCache.Clear();
    }

    private void OnPlacedObjectRegistered(PlacedObject placed)
    {
        TryAddFloorToCache(placed);
        TryAddStairToCache(placed);
        TryAddRackingToCache(placed);
        TryAddPeopleDoorToCache(placed);
    }

    private void TryAddStairToCache(PlacedObject placed)
    {
        if (placed == null || placed.data == null || !placed.data.CanUseStairs) return;
        var bd = placed.GetComponent<BuildingData>();
        if (bd != null && !_stairBuildingDataCache.Contains(bd))
            _stairBuildingDataCache.Add(bd);
    }

    private void TryAddRackingToCache(PlacedObject placed)
    {
        if (placed == null || placed.data == null || placed.data.category != RackingCategory) return;
        if (!_rackingCache.Contains(placed))
            _rackingCache.Add(placed);
    }

    private void TryAddPeopleDoorToCache(PlacedObject placed)
    {
        if (placed == null || placed.data == null || placed.data.category != "Walls") return;   // every door is a wall piece
        bool door = placed.GetComponentInChildren<EntranceDoorController>(true) != null || placed.GetComponentInChildren<ManDoorController>(true) != null;
        if (PeopleDoor.KeepsMachinesOut(placed.data.id, door, placed.data.allowedAgents) && !_peopleDoorCache.Contains(placed)) _peopleDoorCache.Add(placed);
    }

    /// <summary>Doors for people only are no floor for machines, whatever the blockers in their frames do.</summary>
    private void AddPeopleDoorSources(List<NavMeshBuildSource> sources, int agentTypeID)
    {
        if (NavMesh.GetSettingsNameFromID(agentTypeID) != "MHE") return;
        foreach (var door in _peopleDoorCache)
        {
            if (door == null || !door.gameObject.activeInHierarchy) continue;
            sources.Add(new NavMeshBuildSource
            {
                transform = Matrix4x4.TRS(door.transform.position + Vector3.up, door.transform.rotation, Vector3.one),
                shape = NavMeshBuildSourceShape.ModifierBox, area = 1, size = new Vector3(1.33f, 3f, 1f)
            });
        }
    }

    // OnEnable registers a piece before its level is set, so its height counts too.
    private static bool IsUpstairs(PlacedObject p) => p.level != 0 || p.transform.position.y > SecondFloor.HeadHeight;

    private void TryAddFloorToCache(PlacedObject placed)
    {
        if (placed == null || placed.data == null || !placed.data.isFloor || IsUpstairs(placed)) return;   // the ground under a deck stays walkable
        if (placed.gameObject == null || !placed.gameObject.activeSelf) return;

        var key = new Vector2Int(placed.gridX, placed.gridY);
        if (!_floorTopCache.TryGetValue(key, out var cur)
            || placed.transform.position.y > cur.transform.position.y)
            _floorTopCache[key] = placed;
    }

    private void OnPlacedObjectUnregistered(PlacedObject placed)
    {
        _rackingCache.Remove(placed);
        _peopleDoorCache.Remove(placed);
        if (placed != null)
        {
            var bd = placed.GetComponent<BuildingData>();
            if (bd != null) _stairBuildingDataCache.Remove(bd);
        }

        if (placed == null || placed.data == null || !placed.data.isFloor || IsUpstairs(placed)) return;

        var key = new Vector2Int(placed.gridX, placed.gridY);
        if (!_floorTopCache.TryGetValue(key, out var cur) || cur != placed) return;

        // The removed tile WAS this cell's cached top — re-derive from the grid's own stack
        // for just this one cell (rare event; placement/removal, not the routine stuck-rebake).
        _floorTopCache.Remove(key);
        if (_grid == null) _grid = SceneLookup.Grid;
        if (_grid == null) return;

        var stack = _grid.GetObjectsInCell(key);
        if (stack == null) return;

        foreach (var entry in stack)
        {
            if (entry.instance == null || !entry.instance.activeSelf) continue;
            var po = entry.instance.GetComponent<PlacedObject>();
            if (po == null || po == placed || po.data == null || !po.data.isFloor) continue;

            if (!_floorTopCache.TryGetValue(key, out var best) || po.transform.position.y > best.transform.position.y)
                _floorTopCache[key] = po;
        }
    }

    // Called by GameContext.Start() after the save is fully loaded.
    public void BakeSynchronous()
    {
        if (_updateCoroutine != null) StopCoroutine(_updateCoroutine);
        IsReady = false;

        var modifiers = new List<NavMeshModifier>(Object.FindObjectsByType<NavMeshModifier>());
        var markups = BuildMarkups(modifiers);

        foreach (var surface in _surfaces)
        {
            if (surface == null) continue;
            if (surface.navMeshData != null) NavMeshBuilder.Cancel(surface.navMeshData);

            var sources = new List<NavMeshBuildSource>();
            Bounds worldBounds = GetWorldBounds(surface);

            if (surface.collectObjects == CollectObjects.Children)
                NavMeshBuilder.CollectSources(surface.transform, surface.layerMask, surface.useGeometry, surface.defaultArea, markups, sources);
            else
                NavMeshBuilder.CollectSources(worldBounds, surface.layerMask, surface.useGeometry, surface.defaultArea, markups, sources);

            RemoveInvalidSources(sources);

            AddFloorNavMeshSources(sources, surface.defaultArea);
            AddStairRampSources(sources);
            AddDockTopNavMeshSources(sources, surface.defaultArea);
            AddShackDeckSources(sources, surface.defaultArea);
            AddConcreteStepsSources(sources, surface.defaultArea);
            AddSecondFloorSources(sources, surface.defaultArea, surface.agentTypeID);
            AddPeopleDoorSources(sources, surface.agentTypeID);

            var settings = surface.GetBuildSettings();
            var newData = NavMeshBuilder.BuildNavMeshData(settings, sources, worldBounds, surface.transform.position, surface.transform.rotation);

            // Mirrors NavMeshSurface.BuildNavMesh(): remove old instance, swap data, register new instance.
            // UpdateNavMesh() is async-only and never calls AddData(), so we must do this manually.
            surface.RemoveData();
            surface.navMeshData = newData;
            surface.AddData();
        }

        _isDirty = false;
        _isUpdating = false;

        // Carving obstacles (walls, barriers) settle ~0.15–0.5s after creation.
        // Firing OnNavMeshReady immediately lets agents start navigating before
        // carving has cut the mesh, so their paths get invalidated as each obstacle
        // settles. Wait 1.5s to let all carving stabilise first.
        StartCoroutine(ReadyAfterCarvingSettles());
    }

    private IEnumerator ReadyAfterCarvingSettles()
    {
        yield return new WaitForSeconds(1.5f);

        // BakeSynchronous() replaces the NavMeshData object entirely (RemoveData/AddData),
        // so any NavMeshLink that was registered against the old data loses its connection.
        // Toggle each link to force re-registration with the freshly installed data.
        // (The async UpdateRoutine path uses UpdateNavMeshDataAsync which updates in-place
        //  and keeps link registrations intact — this toggle is only needed here.)
        RefreshNavMeshLinks();

        IsReady = true;
        OnNavMeshReady?.Invoke();
    }

    private void RefreshNavMeshLinks()
    {
        int count = 0;
        foreach (var link in Object.FindObjectsByType<Unity.AI.Navigation.NavMeshLink>())
        {
            if (link == null || !link.isActiveAndEnabled) continue;
            // UpdateLink() = RemoveLink + AddLink, re-sampling the endpoints against the
            // freshly-baked NavMesh tiles. This is what actually reconnects the dock links.
            link.UpdateLink();
            count++;
        }
    }

    private void RemoveInvalidSources(List<NavMeshBuildSource> sources)
    {
        if (sources == null) return;
        for (int i = sources.Count - 1; i >= 0; i--)
        {
            var src = sources[i];
            
            // Filter out null source objects for meshes/terrains
            if (src.sourceObject == null && (src.shape == NavMeshBuildSourceShape.Mesh || src.shape == NavMeshBuildSourceShape.Terrain))
            {
                sources.RemoveAt(i);
                continue;
            }

            if (src.shape == NavMeshBuildSourceShape.Mesh && src.sourceObject != null)
            {
                string name = src.sourceObject.name;
                if (name.Contains("TextMeshPro") || name.Contains("TextMesh Pro") || name.Contains("TextMesh") || name == "TextMeshPro Mesh")
                {
                    sources.RemoveAt(i);
                    continue;
                }
            }

            // Exclude ChepAnchorFront/Rear and their children from the bake.
            // These are used for positioning/anchoring and should never carve the NavMesh,
            // as they block MHE (Reach Trucks) from completing putaways.
            if (src.component != null && IsInsideChepAnchor(src.component.transform))
            {
                sources.RemoveAt(i);
                continue;
            }
        }
    }

    private bool IsInsideChepAnchor(Transform t)
    {
        while (t != null)
        {
            string name = t.name;
            if (name.Contains("ChepAnchorFront") || name.Contains("ChepAnchorRear"))
                return true;
            t = t.parent;
        }
        return false;
    }

    private const string RackingCategory = "Racking";

    private List<NavMeshBuildMarkup> BuildMarkups(List<NavMeshModifier> modifiers)
    {
        var markups = new List<NavMeshBuildMarkup>();

        // Hard-coded exclusions — survives crashes and play mode exits.
        foreach (var go in _alwaysExclude)
        {
            if (go != null)
                markups.Add(new NavMeshBuildMarkup { root = go.transform, ignoreFromBuild = true });
        }

        foreach (var mod in modifiers)
        {
            if (mod != null && mod.isActiveAndEnabled)
                markups.Add(new NavMeshBuildMarkup
                {
                    root = mod.transform,
                    overrideArea = mod.overrideArea,
                    area = mod.area,
                    ignoreFromBuild = mod.ignoreFromBuild
                });
        }

        // Auto-exclude all rack objects. Racks are instantiated at runtime from prefabs
        // so they can never appear in _alwaysExclude (which requires scene-instance references).
        // Marking the root excludes the entire rack hierarchy during CollectSources.
        // Reads the incrementally-maintained _rackingCache (see TryAddRackingToCache /
        // OnPlacedObjectRegistered/Unregistered) instead of rescanning all of
        // PlacedObjectRegistry (9,400+ entries) on every rebake.
        foreach (var placed in _rackingCache)
        {
            if (placed == null || placed.gameObject == null) continue;
            markups.Add(new NavMeshBuildMarkup { root = placed.transform, ignoreFromBuild = true });
        }

        // Machines and people are NOT floor (2026-11-29, HAL block 6/7). The bake collects every render mesh, so a pallet jack, reach truck,
        // dock stocker or employee standing anywhere at bake time was baked in as a solid block: a permanent hole in the mesh (measured: a
        // 2.5 x 2.5 m hole in the aisle at (-37.5, 51.2) cut one reach truck's only route, it fought the rack-clearance clamp on the one
        // remaining sliver and gave up legs for good; a rebake with the jack gone healed it). Moving things never belong in the bake.
        foreach (var m in EquipmentBattery.All)
        {
            if (m != null) markups.Add(new NavMeshBuildMarkup { root = m.transform, ignoreFromBuild = true });
        }
        foreach (var nav in Object.FindObjectsByType<AiNavigation>())
        {
            if (nav != null) markups.Add(new NavMeshBuildMarkup { root = nav.transform, ignoreFromBuild = true });
        }
        // Pallets and trucks are not floor either (2026-11-29). A pallet standing in a lane or aisle mouth, or a truck docked, at bake time
        // was baked in as a solid block and left a hole for the rest of the run (the bake only repeats when something is built). Both block
        // LIVE instead: every pallet carries a carving NavMeshObstacle (BuildingData / OutboundPalletBuilder, off while it rides forks) and
        // every truck a carve-only-when-stationary box (TruckController.AddNavObstacle), which opens again the moment the truck moves.
        foreach (var link in GameCore.Inventory.PalletMasterLink.All)
        {
            if (link != null) markups.Add(new NavMeshBuildMarkup { root = link.transform, ignoreFromBuild = true });
        }
        foreach (var op in SceneRegistry<OutboundPalletBuilder>.Active())
        {
            if (op != null) markups.Add(new NavMeshBuildMarkup { root = op.transform, ignoreFromBuild = true });
        }
        foreach (var truck in TruckController.ActiveTrucks())
        {
            if (truck != null) markups.Add(new NavMeshBuildMarkup { root = truck.transform, ignoreFromBuild = true });
        }
        // Employee cars are not floor either (2026-12-20). They were baked in: every car standing anywhere at bake time left a walkable
        // island on its roof (measured 1.44 m) that outlived the car. Two cars waiting at the outbound gate left strips 0.9-1.44 m up next
        // to the outbound guard's post; his door step snapped onto one, so he floated ~1 m up and could not path to the truck gate
        // (PathPartial), walking in place. A parked car blocks live instead (EmployeeCar's carve-when-stationary box).
        foreach (var car in EmployeeCar.All)
        {
            if (car != null) markups.Add(new NavMeshBuildMarkup { root = car.transform, ignoreFromBuild = true });
        }

        return markups;
    }

    // Injects the nav_Plane_Transparent ramp mesh from each stairwell as a walkable source.
    // This makes the NavMesh visibly bake on the stair surface rather than using invisible links alone.
    // Reads the incrementally-maintained _stairBuildingDataCache instead of
    // Object.FindObjectsByType<BuildingData>() — that scanned EVERY placed object in the scene on
    // every rebake just to find the rare stair-capable ones.
    private void AddStairRampSources(List<NavMeshBuildSource> sources)
    {
        foreach (var bd in _stairBuildingDataCache)
        {
            if (bd == null || bd.Data == null || !bd.Data.CanUseStairs) continue;

            // Search all descendants, not just direct children
            foreach (Transform child in bd.GetComponentsInChildren<Transform>(includeInactive: false))
            {
                if (!child.name.Contains("nav_Plane")) continue;

                var mf = child.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;

                sources.Add(new NavMeshBuildSource
                {
                    transform    = child.localToWorldMatrix,
                    shape        = NavMeshBuildSourceShape.Mesh,
                    sourceObject = mf.sharedMesh,
                    // Use Ped lane area (4 = cost 1 for workers, 80 for forklifts) when unassigned so workers
                    // naturally prefer stairs instead of treating them as 25x-expensive generic floor (area 0).
                    area         = bd.Data.navArea != 0 ? bd.Data.navArea : 4
                });
                break;
            }
        }
    }

    // The second floor (2026-12-24): people walk on the deck and up the stairs. Machines get neither, and may not drive onto a stair's squares.
    private void AddSecondFloorSources(List<NavMeshBuildSource> sources, int defaultArea, int agentTypeID)
    {
        const float thickness = 0.10f;
        var grid = SceneLookup.Grid;
        string agent = NavMesh.GetSettingsNameFromID(agentTypeID);
        if (grid == null || (agent != "Human" && agent != "MHE")) return;

        if (agent == "MHE")
        {
            foreach (var c in SecondFloor.StairCells)
            {
                var p = grid.GetCellCenter(c);
                sources.Add(new NavMeshBuildSource
                {
                    transform = Matrix4x4.Translate(new Vector3(p.x, SecondFloor.GroundTop + 1f, p.z)),
                    shape = NavMeshBuildSourceShape.ModifierBox, area = 1, size = new Vector3(grid.CellSize, 3f, grid.CellSize)
                });
            }
            return;
        }

        foreach (var c in SecondFloor.Deck)
        {
            if (SecondFloor.Walled.Contains(c)) continue;   // a wall runs up through it
            var p = grid.GetCellCenter(c);
            sources.Add(new NavMeshBuildSource
            {
                transform = Matrix4x4.Translate(new Vector3(p.x, SecondFloor.Top - thickness * 0.5f, p.z)),
                shape = NavMeshBuildSourceShape.Box, area = defaultArea, size = new Vector3(grid.CellSize, thickness, grid.CellSize)
            });
        }
        foreach (var stair in SecondFloorStair.All)
            if (stair.Walk != null && stair.Placed.data != null)
                sources.Add(new NavMeshBuildSource
                {
                    transform = stair.transform.localToWorldMatrix, shape = NavMeshBuildSourceShape.Mesh, sourceObject = stair.Walk, area = defaultArea
                });
    }

    // The guard shack's concrete platform (2026-12-20): the shack is left out of the bake (a blocking object, BuildingData), so the mesh under
    // its platform was the asphalt and people walked 0.22 m deep in the concrete. A thin walkable box at the platform's top (ShackDeck).
    private void AddShackDeckSources(List<NavMeshBuildSource> sources, int defaultArea)
    {
        const float thickness = 0.10f;
        foreach (var (box, top) in ShackDeck.All())
        {
            sources.Add(new NavMeshBuildSource
            {
                transform = Matrix4x4.TRS(new Vector3(box.center.x, top - thickness * 0.5f, box.center.z), Quaternion.identity, Vector3.one),
                shape = NavMeshBuildSourceShape.Box,
                area  = defaultArea,
                size  = new Vector3(box.size.x, thickness, box.size.z)
            });
        }
    }

    // The concrete steps (2026-12-27): a ramp through the middle of the treads. Too steep for machines, so only people (and rats) use it.
    private void AddConcreteStepsSources(List<NavMeshBuildSource> sources, int defaultArea)
    {
        foreach (var steps in ConcreteSteps.All)
            if (steps != null && steps.Walk != null)
                sources.Add(new NavMeshBuildSource
                {
                    transform = steps.transform.localToWorldMatrix, shape = NavMeshBuildSourceShape.Mesh, sourceObject = steps.Walk, area = defaultArea
                });
    }

    // Injects a thin walkable Box source at the top surface of every placed foundation
    // (detected via DockLedgeSetup). This guarantees the dock surface is NavMesh-walkable
    // even when the foundation geometry is not picked up by CollectSources (e.g. wrong layer).
    // Reads DockLedgeSetup's own OnEnable/OnDisable-maintained static registry instead of a
    // redundant Object.FindObjectsByType<DockLedgeSetup>() scan every rebake.
    private void AddDockTopNavMeshSources(List<NavMeshBuildSource> sources, int defaultArea)
    {
        int scanned = 0;
        int count   = 0;
        foreach (var dock in DockLedgeSetup.All)
        {
            if (dock == null) continue;
            scanned++;

            // LedgeLinkMarker children are placed at dock-surface height in world space.
            var marker = dock.GetComponentInChildren<LedgeLinkMarker>();
            if (marker == null)
            {
                if (s_warnedNoLedge.Add(dock.name)) Debug.LogWarning($"[NavDock] {dock.name}: no LedgeLinkMarker child — skipping (said once; it repeated ~25,000 times a session).");
                continue;
            }

            float topY = marker.transform.position.y;  // dock surface world Y (typically 1.06)

            // Keep the dock-top box close to the real 1.33m cell width so NavMesh never overhangs into thin air.
            // At 1.60m (half 0.80m), Human erosion (0.25m) puts the walkable edge at 0.55m — safely ~11cm inside the
            // actual 0.665m dock edge while staying cleanly connected to adjacent dock tiles and stair landings.
            const float sourceThickness = 0.10f;
            const float navBoxSize      = 1.60f;

            sources.Add(new NavMeshBuildSource
            {
                transform = Matrix4x4.TRS(
                    new Vector3(dock.transform.position.x, topY - sourceThickness * 0.5f, dock.transform.position.z),
                    Quaternion.identity,
                    Vector3.one),
                shape = NavMeshBuildSourceShape.Box,
                area  = defaultArea,
                size  = new Vector3(navBoxSize, sourceThickness, navBoxSize)
            });
            count++;
        }
        // Always log — a missing "[NavDock]" line means this method was never called.
    }

    // Builds the walkable NavMesh sources from floor tiles. Model (per Tug): each grid CELL's
    // surface is its HIGHEST floor tile. Lower tiles in the same cell — e.g. a ground yard tile
    // sitting under an elevated building floor — are IGNORED; height changes are bridged by
    // stair/dock LINKS, not by overlapping nav layers. This is what stops agents pathing on a
    // phantom ground layer UNDER the building and clipping through the foundations.
    //
    // Thin floor geometry doesn't voxelize, so we emit explicit Box sources:
    //   • Elevated cells  → one per-tile box (thick enough to rasterize at the ~0.167m voxel).
    //   • Ground cells    → merged into contiguous gridX RUNS per row. A single bounding box
    //                       would fill the hole under a building; one box per tile froze the
    //                       bake (~2,500 yard tiles). Runs do neither.
    private void AddFloorNavMeshSources(List<NavMeshBuildSource> sources, int defaultArea)
    {
        var floorStartTime = Time.realtimeSinceStartup;
        const float cellSize = 1.33f;   // project grid cell size

        // 1) Highest floor tile per cell — read directly from the incrementally-maintained
        // cache (see _floorTopCache / OnPlacedObjectRegistered / OnPlacedObjectUnregistered)
        // instead of rescanning all of PlacedObjectRegistry (9,400+ entries) on every rebake.
        // NOTE: deliberately no early-return when this is empty — step 4 below still needs to
        // run on a fresh game (pure bare yard, zero real floors placed yet).
        var top = _floorTopCache;
        //Debug.Log($"[NavMesh]    FloorTopCache has {top.Count} cells");

        // 2) Elevated cells → exact per-tile box. The box must be THICKER than the voxel size or
        //    thin floor geometry never rasterizes (a 0.05m box left the whole building floor
        //    un-walkable). Extend DOWNWARD so the walkable top stays at the floor surface.
        const float elevThickness = 0.30f;
        var groundTiles = new List<PlacedObject>();
        foreach (var kv in top)
        {
            var p = kv.Value;
            if (p.transform.position.y < 0.5f) { groundTiles.Add(p); continue; }

            var renderers = p.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) continue;
            Bounds b = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
                b.Encapsulate(renderers[i].bounds);

            sources.Add(new NavMeshBuildSource
            {
                transform = Matrix4x4.TRS(
                    new Vector3(b.center.x, b.max.y - elevThickness * 0.5f, b.center.z),
                    p.transform.rotation, Vector3.one),
                shape = NavMeshBuildSourceShape.Box,
                area  = p.data.navArea != 0 ? p.data.navArea : defaultArea,
                size  = new Vector3(b.size.x, elevThickness, b.size.z)
            });
        }

        // 3) Ground cells → contiguous gridX runs per row. Splitting a run when the nav area
        //    changes keeps the ped / MHE lane areas distinct.
        const float gThickness = 0.12f;
        var byRow = new Dictionary<int, List<PlacedObject>>();
        foreach (var p in groundTiles)
        {
            if (!byRow.TryGetValue(p.gridY, out var lst)) { lst = new List<PlacedObject>(); byRow[p.gridY] = lst; }
            lst.Add(p);
        }
        foreach (var kv in byRow)
        {
            var row = kv.Value;
            row.Sort((a, c) => a.gridX.CompareTo(c.gridX));

            int i = 0;
            while (i < row.Count)
            {
                int area = row[i].data.navArea != 0 ? row[i].data.navArea : defaultArea;
                int j = i;
                while (j + 1 < row.Count
                       && row[j + 1].gridX == row[j].gridX + 1
                       && (row[j + 1].data.navArea != 0 ? row[j + 1].data.navArea : defaultArea) == area)
                    j++;

                PlacedObject first = row[i], last = row[j];
                float topY = first.transform.position.y + (first.data.objHeight > 0f ? first.data.objHeight : 0.1f);
                float minX = first.transform.position.x - cellSize * 0.5f;
                float maxX = last.transform.position.x  + cellSize * 0.5f;
                float cz   = first.transform.position.z;

                sources.Add(new NavMeshBuildSource
                {
                    transform = Matrix4x4.TRS(
                        new Vector3((minX + maxX) * 0.5f, topY - gThickness * 0.5f, cz), Quaternion.identity, Vector3.one),
                    shape = NavMeshBuildSourceShape.Box,
                    area  = area,
                    size  = new Vector3(maxX - minX, gThickness, cellSize)
                });

                i = j + 1;
            }
        }

        // 4. Default yard ground — any grid cell with no real floor/foundation (covered
        // visually by YardFloorMeshBuilder's single merged mesh, which carries no per-cell
        // PlacedObject for this method to read from `top`) still needs a walkable box. Same
        // contiguous-row-run merging as step 3, just driven directly by grid occupancy instead
        // of the floor cache, since there's no PlacedObject per bare cell anymore.
        if (_grid != null)
        {
            var defaultRuns = new Dictionary<int, List<int>>();
            for (int gy = 0; gy < _grid.Height; gy++)
            {
                List<int> xs = null;
                for (int gx = 0; gx < _grid.Width; gx++)
                {
                    if (top.ContainsKey(new Vector2Int(gx, gy))) continue; // real floor covers it
                    if (xs == null) { xs = new List<int>(); defaultRuns[gy] = xs; }
                    xs.Add(gx);
                }
            }

            const float defaultThickness = 0.12f;
            foreach (var kv in defaultRuns)
            {
                int gy = kv.Key;
                var xs = kv.Value; // ascending by construction
                int i2 = 0;
                while (i2 < xs.Count)
                {
                    int j2 = i2;
                    while (j2 + 1 < xs.Count && xs[j2 + 1] == xs[j2] + 1) j2++;

                    Vector3 firstWorld = _grid.GetCellCenter(new Vector2Int(xs[i2], gy));
                    Vector3 lastWorld  = _grid.GetCellCenter(new Vector2Int(xs[j2], gy));
                    float minX = firstWorld.x - cellSize * 0.5f;
                    float maxX = lastWorld.x  + cellSize * 0.5f;

                    sources.Add(new NavMeshBuildSource
                    {
                        transform = Matrix4x4.TRS(
                            new Vector3((minX + maxX) * 0.5f, firstWorld.y - defaultThickness * 0.5f, firstWorld.z),
                            Quaternion.identity, Vector3.one),
                        shape = NavMeshBuildSourceShape.Box,
                        area  = defaultArea,
                        size  = new Vector3(maxX - minX, defaultThickness, cellSize)
                    });

                    i2 = j2 + 1;
                }
            }
        }

        //Debug.Log($"[NavMesh]    AddFloorNavMeshSources COMPLETE: {(Time.realtimeSinceStartup - floorStartTime) * 1000:F2}ms");
    }

    private Bounds GetWorldBounds(NavMeshSurface surface)
    {
        if (surface.collectObjects != CollectObjects.All)
            return new Bounds(surface.transform.TransformPoint(surface.center), surface.size);
        if (TryGridBounds(out var gridBounds))
            return gridBounds;

        var renderers = Object.FindObjectsByType<Renderer>();
        Bounds b = new Bounds();
        bool hasBounds = false;

        foreach (var r in renderers)
        {
            if (r != null && ((1 << r.gameObject.layer) & surface.layerMask) != 0)
            {
                if (!hasBounds) { b = r.bounds; hasBounds = true; }
                else b.Encapsulate(r.bounds);
            }
        }

        if (!hasBounds) return new Bounds(surface.transform.position, Vector3.one * 10f);
        b.Expand(5f);
        return b;
    }

    private void OnDisable()
    {
        if (_surfaces != null)
            foreach (var surface in _surfaces)
                if (surface != null && surface.navMeshData != null)
                    NavMeshBuilder.Cancel(surface.navMeshData);

        if (_updateCoroutine != null) { StopCoroutine(_updateCoroutine); _updateCoroutine = null; }
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
        PlacedObjectRegistry.OnRegistered   -= OnPlacedObjectRegistered;
        PlacedObjectRegistry.OnUnregistered -= OnPlacedObjectUnregistered;
        PlacedObjectRegistry.OnCleared      -= OnPlacedObjectsCleared;
    }

    public void MarkDirty(bool immediate = false)
    {
        _isDirty = true;
        IsReady = false; // agents should pause during a re-bake

        if (_isUpdating) return;
        if (_updateCoroutine != null) StopCoroutine(_updateCoroutine);
        _updateCoroutine = StartCoroutine(UpdateRoutine(immediate));
    }

    public void BakeImmediate()
    {
        MarkDirty(true);
    }

    private List<NavMeshModifier> _modifierCache = new List<NavMeshModifier>();
    private float _lastModifierUpdate;

    // GetWorldBounds() scans Object.FindObjectsByType<Renderer>() — every renderer in the scene
    // (racks, pallets, trucks, workers, everything) — once PER SURFACE, and all 3 surfaces here
    // use collectObjects=All. That's 3 full-scene renderer scans on every single debounced
    // rebake (i.e. after every move/place/delete). Cached on the same 5s cadence as
    // _modifierCache above — a single shared renderer scan refreshes all 3 surfaces' bounds
    // together instead of each surface re-scanning independently every rebake. Correctness is
    // unaffected by the staleness window: a slightly-stale (too-large) bounds just means
    // NavMeshBuilder scans a bit more space, not that anything gets missed.
    private readonly Dictionary<NavMeshSurface, Bounds> _worldBoundsCache = new();
    private float _lastWorldBoundsUpdate;

    // ── Bake limits (2026-12-09, load-time work) ────────────────────────────────
    // The bake used to cover every renderer in the scene, so the 2.3 km Synty neighborhood made the bounds
    // 2331 x 420 x 2333 m (first surface build ~6.4 s). Nothing outside the placement grid can ever be walked on,
    // so the bake is limited to the grid footprint (+ margin).
    [Tooltip("Bake only the placement grid area instead of every renderer in the scene (keeps the scenery out of the bake).")]
    [SerializeField] private bool _limitBakeToGrid = true;
    [SerializeField] private float _gridBakeMargin = 10f;
    [SerializeField] private float _gridBakeMinY = -10f;
    [SerializeField] private float _gridBakeMaxY = 40f;

    // The Rat surface is skipped while no rat exists (a bake nobody uses). A rat appearing later
    // (RatBehavior.Awake) calls NotifyRatAppeared, which rebakes once.
    [Tooltip("Skip the Rat agent type's bake while no rat exists in the world.")]
    [SerializeField] private bool _skipRatBakeWithoutRats = true;
    private bool _ratSurfaceSkipped;

    private bool ShouldSkipSurface(NavMeshSurface surface)
    {
        if (!_skipRatBakeWithoutRats || surface == null) return false;
        if (NavMesh.GetSettingsNameFromID(surface.agentTypeID) != "Rat") return false;
        if (RatBehavior.Count > 0 || PestService.Count > 0) return false;   // hidden in their nests they have no bodies
        _ratSurfaceSkipped = true;
        return true;
    }

    /// <summary>Called by RatBehavior.Awake. If the Rat surface was skipped because no rats existed, bake it now.</summary>
    public void NotifyRatAppeared()
    {
        if (!_ratSurfaceFound) WakeRatSurface();
        if (!_ratSurfaceSkipped) return;
        _ratSurfaceSkipped = false;
        MarkDirty(false);
    }

    // The "Rat Mesh" object is switched off in Main.unity, so it is not in _surfaces and rats had no floor at all (found 2026-12-24).
    // It is switched on the first time a rat turns up, and baked from then on while there are rats.
    private bool _ratSurfaceFound;

    private void WakeRatSurface()
    {
        _ratSurfaceFound = true;
        foreach (var surface in Object.FindObjectsByType<NavMeshSurface>(FindObjectsInactive.Include))
        {
            if (surface == null || _surfaces.Contains(surface) || NavMesh.GetSettingsNameFromID(surface.agentTypeID) != "Rat") continue;
            surface.gameObject.SetActive(true);
            _surfaces.Add(surface);
            _ratSurfaceSkipped = true;
        }
    }

    private bool TryGridBounds(out Bounds b)
    {
        b = default;
        if (!_limitBakeToGrid) return false;
        if (_grid == null) _grid = SceneLookup.Grid;
        if (_grid == null) return false;
        float sx = _grid.Width * _grid.CellSize, sz = _grid.Height * _grid.CellSize;
        var min = new Vector3(_grid.Origin.x - _gridBakeMargin, _gridBakeMinY, _grid.Origin.z - _gridBakeMargin);
        var max = new Vector3(_grid.Origin.x + sx + _gridBakeMargin, _gridBakeMaxY, _grid.Origin.z + sz + _gridBakeMargin);
        b = new Bounds();
        b.SetMinMax(min, max);
        return true;
    }

    private Bounds GetWorldBoundsCached(NavMeshSurface surface)
    {
        if (surface.collectObjects != CollectObjects.All)
            return GetWorldBounds(surface);
        if (TryGridBounds(out var gridBounds))
            return gridBounds;

        bool stale = Time.realtimeSinceStartup - _lastWorldBoundsUpdate > 5f || _worldBoundsCache.Count == 0;
        if (stale)
        {
            _worldBoundsCache.Clear();
            var renderers = Object.FindObjectsByType<Renderer>();
            foreach (var s in _surfaces)
            {
                if (s == null || s.collectObjects != CollectObjects.All) continue;

                Bounds b = new Bounds();
                bool hasBounds = false;
                foreach (var r in renderers)
                {
                    if (r == null || ((1 << r.gameObject.layer) & s.layerMask) == 0) continue;
                    if (!hasBounds) { b = r.bounds; hasBounds = true; }
                    else b.Encapsulate(r.bounds);
                }

                _worldBoundsCache[s] = hasBounds
                    ? Expand(b, 5f)
                    : new Bounds(s.transform.position, Vector3.one * 10f);
            }
            _lastWorldBoundsUpdate = Time.realtimeSinceStartup;
        }

        return _worldBoundsCache.TryGetValue(surface, out var cached)
            ? cached
            : GetWorldBounds(surface);
    }

    private static Bounds Expand(Bounds b, float amount)
    {
        b.Expand(amount);
        return b;
    }

    private IEnumerator UpdateRoutine(bool immediate)
    {
        if (!immediate)
            yield return new WaitForSeconds(_debounceTime);

        while (_isDirty)
        {
            _isDirty = false;
            _isUpdating = true;

            // EVERY bake reads the current modifiers (2026-11-26). This list used to be reused for up to 5 s, but BuildingData adds the
            // "ignore from build" modifier to each wall / door at the moment it is PLACED, so a bake that ran within 5 s of the last refresh
            // (HAL places a whole building in seconds) baked the newest walls and doors as solid geometry. A shipping door's panel, down at
            // bake time, then cut the doorway off from the floor: a ~0.5 m strip with no mesh at z 38.0-38.4 across both doors, so a receiver
            // standing in the door strip could not reach a single lane ("is not reachable ... 9-17 m short", "refusing to start receiving").
            // The old no-waypoint rebake storm re-baked every few seconds and usually healed it, which is why it looked intermittent.
            // NavMeshModifier.activeModifiers is the package's own live list (no scene scan), the same one NavMeshSurface uses.
            _modifierCache.Clear();
            _modifierCache.AddRange(NavMeshModifier.activeModifiers);
            _lastModifierUpdate = Time.realtimeSinceStartup;

            var markups = BuildMarkups(_modifierCache);

            foreach (var surface in _surfaces)
            {
                if (surface == null) continue;
                if (ShouldSkipSurface(surface))
                    continue;

                if (surface.navMeshData == null)
                    surface.navMeshData = new NavMeshData();

                var settings = surface.GetBuildSettings();
                var sources = new List<NavMeshBuildSource>();
                Bounds worldBounds = GetWorldBoundsCached(surface);

                if (surface.collectObjects == CollectObjects.Children)
                    NavMeshBuilder.CollectSources(surface.transform, surface.layerMask, surface.useGeometry, surface.defaultArea, markups, sources);
                else
                    NavMeshBuilder.CollectSources(worldBounds, surface.layerMask, surface.useGeometry, surface.defaultArea, markups, sources);

                RemoveInvalidSources(sources);

                AddFloorNavMeshSources(sources, surface.defaultArea);
                AddStairRampSources(sources);
                AddDockTopNavMeshSources(sources, surface.defaultArea);
                AddShackDeckSources(sources, surface.defaultArea);
                AddConcreteStepsSources(sources, surface.defaultArea);
                AddSecondFloorSources(sources, surface.defaultArea, surface.agentTypeID);
                AddPeopleDoorSources(sources, surface.agentTypeID);

                AsyncOperation op = NavMeshBuilder.UpdateNavMeshDataAsync(surface.navMeshData, settings, sources, worldBounds);
                while (!op.isDone) yield return null;
                // NOTE: do NOT call surface.UpdateNavMesh(surface.navMeshData) here — it
                // re-collects sources via the surface's own CollectSources() (missing our
                // floor/dock/stair box injections) and kicks an un-awaited async rebuild
                // that overwrites this navMeshData a moment later, silently stripping the
                // ground/floor/dock walkable areas we just baked in.
            }

            // Nudge all surfaces to register updated data
            foreach (var surface in _surfaces)
            {
                if (surface != null) { surface.enabled = false; surface.enabled = true; }
            }

            // CRITICAL: every rebake rebuilds the NavMesh tiles, which invalidates the
            // connection of every NavMeshLink added against the OLD tiles. Without this,
            // the first runtime rebake permanently disconnects all dock/stair links (the
            // dock becomes an unreachable island and agents can never climb). BakeSynchronous
            // already refreshes after its bake — this covers every async rebake too.
            RefreshNavMeshLinks();

            _isUpdating = false;
        }

        // Bake is fully complete — signal all waiting agents
        IsReady = true;
        OnNavMeshReady?.Invoke();
    }
}
