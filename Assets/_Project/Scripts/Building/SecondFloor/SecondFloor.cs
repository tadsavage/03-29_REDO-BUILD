using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The second floor (2026-12-24): its own building grid above the ground floor's, with its own finalizer and validator, made the first time
/// something goes upstairs. The deck squares are read from the grid; whoever draws or walks on them listens to <see cref="Changed"/>.
/// </summary>
public static class SecondFloor
{
    /// <summary>World height of the warehouse floor's surface, on foundation and tile.</summary>
    public const float GroundTop = 1.11f;
    /// <summary>World height of the deck's surface.</summary>
    public const float Top = GroundTop + SecondFloorRules.Rise;
    /// <summary>Between the two floors: anything standing higher is upstairs.</summary>
    public const float HeadHeight = Top - 0.75f;

    /// <summary>The squares that have a deck.</summary>
    public static readonly HashSet<Vector2Int> Deck = new();
    public static event Action Changed;

    public static bool Exists => Deck.Count > 0;
    public static bool IsUnderDeck(Vector2Int cell) => Deck.Contains(cell);
    /// <summary>Is this point upstairs, on the deck?</summary>
    public static bool OnDeck(Vector3 p) => Deck.Count > 0 && p.y > HeadHeight - 1f && Deck.Contains(SceneLookup.Grid.WorldToCell(p));

    /// <summary>Where the stairs arrive, and the squares they stand on.</summary>
    public static readonly HashSet<Vector2Int> Exits = new(), StairCells = new();

    // ── walls that run up past the deck ──────────────────────────────
    /// <summary>Deck squares with a wall on them that goes on to the roof: a building wall, or a room's wall that is the outside of the building.
    /// The floor ends in the middle of it, there is no railing, and nobody walks there.</summary>
    public static readonly HashSet<Vector2Int> Walled = new();
    /// <summary>The same kind of wall right next to the deck.</summary>
    public static readonly HashSet<Vector2Int> Beside = new();
    /// <summary>Squares round the deck that are outside the building.</summary>
    public static readonly HashSet<Vector2Int> Outdoors = new();

    /// <summary>A solid wall of the building itself. Doors are not: they need their height.</summary>
    public static bool IsBuildingWall(ObjDataSO d) => d != null && d.category == "Walls" && !d.replacesWalls && !RoomRules.IsStructure(d.id);

    static bool FindWalls()
    {
        var walled = new HashSet<Vector2Int>(); var beside = new HashSet<Vector2Int>(); var outdoors = new HashSet<Vector2Int>();
        if (Deck.Count > 0 && SceneLookup.Grid != null)
        {
            var outside = RoomService.OutsideBuilding(SceneLookup.Grid);
            var near = new HashSet<Vector2Int>();
            foreach (var c in Deck)
                for (int x = -1; x <= 1; x++)
                    for (int y = -1; y <= 1; y++) near.Add(c + new Vector2Int(x, y));
            foreach (var c in near)
            {
                if (outside(c)) outdoors.Add(c);
                if (RunsUp(c, outside)) (Deck.Contains(c) ? walled : beside).Add(c);
            }
        }
        if (walled.SetEquals(Walled) && beside.SetEquals(Beside) && outdoors.SetEquals(Outdoors)) return false;
        Walled.Clear(); Walled.UnionWith(walled);
        Beside.Clear(); Beside.UnionWith(beside);
        Outdoors.Clear(); Outdoors.UnionWith(outdoors);
        return true;
    }

    /// <summary>Does the wall here go up past the deck?</summary>
    public static bool RunsUp(Vector2Int c) => Walled.Contains(c) || Beside.Contains(c);

    static bool RunsUp(Vector2Int c, Func<Vector2Int, bool> outside)
    {
        foreach (var e in Standing(SceneLookup.Grid, c))
        {
            if (IsBuildingWall(e.data)) return true;
            if (!RoomRules.IsStructure(e.data.id)) continue;
            if (!RoomService.IsLowered(c)) return true;
            for (int x = -1; x <= 1; x++)
                for (int y = -1; y <= 1; y++) if (outside(c + new Vector2Int(x, y))) return true;
        }
        return false;
    }

    /// <summary>Call when walls of the ground floor may have changed: the deck's edge follows them.</summary>
    public static void WallsChanged()
    {
        if (Deck.Count == 0 || !FindWalls()) return;
        NavMeshManager.Instance?.MarkDirty();
        Changed?.Invoke();
    }

    /// <summary>May a building wall go up through the deck here? Only along its edge, and with nothing upstairs on that square.</summary>
    public static bool MayRaiseWall(Vector2Int c)
    {
        if (Exits.Contains(c) || RoomService.At(c, 1) != null) return false;
        foreach (var e in Standing(SceneLookup.Upper, c)) if (e.data.id != SecondFloorRules.DeckId) return false;
        return !(Deck.Contains(c + Vector2Int.up) && Deck.Contains(c + Vector2Int.down) && Deck.Contains(c + Vector2Int.left) && Deck.Contains(c + Vector2Int.right));
    }

    // ── what may go where ────────────────────────────────────────────
    /// <summary>May this stand under a deck? Room walls may: they get lower there.</summary>
    public static bool MayStandUnder(ObjDataSO d)
    {
        if (d == null) return true;
        if (SecondFloorRules.IsStair(d.id)) return false;
        if (RoomRules.IsStructure(d.id)) return true;
        if (d.category == "Racking" || d.category == "Walls" || d.replacesWalls) return false;
        return d.objHeight <= SecondFloorRules.TallestUnder && d.worldYOffset <= SecondFloorRules.TallestUnder;
    }

    /// <summary>Rooms, what goes in them, vending machines and decoration. Everything else stays on the ground floor.</summary>
    public static bool MayStandUpstairs(ObjDataSO d) =>
        d != null && ((RoomRules.TypeOfItem(d.id) is { } room && !RoomRules.GroundOnly(room)) || RoomRules.ExtraPrice(d.id) > 0
                      || ((d.category == "Flavor" || d.category == "Office Furniture") && d.objHeight < SecondFloorRules.UpperWall));

    static IEnumerable<PlacementGrid.PlacedObject> Standing(PlacementGrid grid, Vector2Int c)
    {
        var list = grid != null ? grid.GetObjectsInCell(c) : null;
        if (list == null) yield break;
        foreach (var e in list) if (!e.isBuffer && e.data != null && e.instance != null && e.instance.activeSelf) yield return e;
    }

    /// <summary>What stops a deck over this square, or null.</summary>
    public static string DeckProblem(Vector2Int c)
    {
        if (Deck.Contains(c)) return "Already there";
        bool founded = false;
        foreach (var e in Standing(SceneLookup.Grid, c))
        {
            if (e.data.objName != null && e.data.objName.StartsWith("Foundation", StringComparison.Ordinal)) founded = true;
            else if (IsBuildingWall(e.data)) continue;   // it goes on up through the deck's edge
            else if (!MayStandUnder(e.data) || (e.data.category == "Offices" && RoomService.At(c) == null) || ReachesDeck(e)) return "Something here is too tall";
        }
        return founded ? null : "Needs a foundation under it";
    }

    // Lights and the like hang where their picture is, not where their data says.
    static bool ReachesDeck(PlacementGrid.PlacedObject e)
    {
        if (RoomRules.IsStructure(e.data.id) || e.data.isFloor) return false;
        foreach (var r in e.instance.GetComponentsInChildren<Renderer>())
            if (r.enabled && r is not ParticleSystemRenderer && r.bounds.max.y > GroundTop + SecondFloorRules.TallestUnder + 0.05f) return true;
        return false;
    }

    /// <summary>What stops these deck squares from being sold, or null.</summary>
    public static string SellProblem(ICollection<Vector2Int> squares)
    {
        foreach (var c in squares)
        {
            if (RoomService.At(c, 1) != null) return "A room upstairs needs this";
            foreach (var e in Standing(SceneLookup.Upper, c)) if (e.data.id != SecondFloorRules.DeckId) return "Clear it first";
        }
        var left = new HashSet<Vector2Int>(Deck);
        left.ExceptWith(squares);
        return SecondFloorRules.AllServed(left, Exits, RoomsUpstairs(), Walled) ? null : "A room upstairs needs this";
    }

    static bool Founded(Vector2Int c)
    {
        foreach (var e in Standing(SceneLookup.Grid, c)) if (e.data.objName != null && e.data.objName.StartsWith("Foundation", StringComparison.Ordinal)) return true;
        return false;
    }

    static bool Clear(Vector2Int c)
    {
        if (RoomService.At(c) != null) return false;
        foreach (var e in Standing(SceneLookup.Grid, c)) if (!MayCarryStair(e.data)) return false;
        return true;
    }

    /// <summary>Foundation with nothing on it but floor: no lane, no room, no equipment.</summary>
    public static bool IsBareFloor(Vector2Int c) => Founded(c) && Clear(c);

    /// <summary>May a stair stand on this? Bare floor only: a truck would unload into a stair on a staging lane.</summary>
    public static bool MayCarryStair(ObjDataSO d) => !IsLane(d) && (d.isFloor || d.category == "Foundation" || d.category == "Grounds"
                                                               || d.canOverlapBufferCells || d.category == "Parking");   // paving lies under the floor

    static bool IsLane(ObjDataSO d) => d.objName == "Ship Lane";

    /// <summary>Somebody or something that is not on the grid where it stands now: a machine, a pallet, a person.</summary>
    public static bool InUse(ICollection<Vector2Int> squares)
    {
        bool On(Vector3 p) => p.y < HeadHeight - 1f && squares.Contains(SceneLookup.Grid.WorldToCell(p));
        foreach (var p in PlacedObjectRegistry.All)
            if (p != null && p.isActiveAndEnabled && p.data != null && p.level == 0 && !MayCarryStair(p.data) && !IsLane(p.data) && !p.data.canOverlapBufferCells
                && !p.data.wallMounted && p.data.category != "Walls" && On(p.transform.position)) return true;
        foreach (var p in SceneRegistry<GameCore.Inventory.PalletData>.Active()) if (On(p.transform.position)) return true;
        if (EmployeeRegistry.Instance != null) foreach (var e in EmployeeRegistry.Instance.All) if (e != null && On(e.transform.position)) return true;
        return false;
    }

    /// <summary>What stops this stair from standing here, or null.</summary>
    public static string StairProblem(int id, Vector2Int root, int turns)
    {
        foreach (var c in SecondFloorRules.StairSquares(id, root, turns))
        {
            if (!SceneLookup.Grid.IsInsideGrid(c) || !Founded(c)) return "No floor there";
            foreach (var e in Standing(SceneLookup.Grid, c)) if (IsLane(e.data)) return "That is a staging lane";
            if (Deck.Contains(c) || !Clear(c)) return "Something is in the way";
        }
        if (!Array.Exists(SecondFloorRules.StairExits(id, root, turns), c => Deck.Contains(c) && !Walled.Contains(c))) return "The top must meet the second floor";
        return Array.Exists(SecondFloorRules.StairFoot(id, root, turns), c => Founded(c) && Clear(c)) ? null : "No room at the foot";
    }

    /// <summary>What stops this stair from being sold, or null.</summary>
    public static string StairSellProblem(SecondFloorStair stair)
    {
        var left = new HashSet<Vector2Int>();
        foreach (var s in SecondFloorStair.All) if (s != stair) left.UnionWith(s.Exits);
        return SecondFloorRules.AllServed(Deck, left, RoomsUpstairs(), Walled) ? null : "A room upstairs needs this";
    }

    public static List<(RectInt rect, Vector2Int door)> RoomsUpstairs()
    {
        var rooms = new List<(RectInt, Vector2Int)>();
        foreach (var r in RoomService.All)
            if (r.level == 1 && r.pieces.Find(p => RoomRules.IsDoor(p.id)) is { } door) rooms.Add((r.Rect, door.Cell));
        return rooms;
    }

    // ── laying and taking up ─────────────────────────────────────────
    public static List<GameObject> Lay(IEnumerable<Vector2Int> squares, ObjDataRegistry registry)
    {
        var grid = Ensure();
        var finalizer = SceneLookup.Finalizer(1);
        var data = registry.GetByID(SecondFloorRules.DeckId);
        var laid = new List<GameObject>();
        var one = new[] { Vector2Int.zero };
        foreach (var c in squares)
        {
            if (Deck.Contains(c)) continue;
            var go = finalizer.FinalizePlacement(c, one, data, 0f, null, true);
            if (go == null) continue;
            go.SetActive(true);
            grid.UpdateStackPositions(c);
            laid.Add(go);
        }
        Touch();
        RoomService.Changed(walls: true);
        return laid;
    }

    public static void Take(IEnumerable<Vector2Int> squares)
    {
        var grid = SceneLookup.Upper;
        if (grid == null) return;
        foreach (var c in squares)
        {
            GameObject go = null; ObjDataSO data = null;
            foreach (var e in Standing(grid, c)) if (e.data.id == SecondFloorRules.DeckId) { go = e.instance; data = e.data; }
            if (go == null) continue;
            grid.RemoveStackObject(c, go, data);
            go.SetActive(false);
            UnityEngine.Object.Destroy(go);
        }
        Touch();
        BringDown();
        RoomService.Changed(walls: true);
    }

    public static SecondFloorStair PutStair(int id, Vector2Int root, int turns, ObjDataRegistry registry)
    {
        var data = registry.GetByID(id);
        var squares = Array.ConvertAll(SecondFloorRules.StairSquares(id, root, turns), c => c - root);
        var go = SceneLookup.Finalizer(0).FinalizePlacement(root, squares, data, (turns & 3) * 90f);
        if (go == null) return null;
        go.SetActive(true);
        Touch();
        return go.GetComponent<SecondFloorStair>();
    }

    public static void TakeStair(SecondFloorStair stair)
    {
        var grid = SceneLookup.Grid;
        var squares = stair.Squares;
        foreach (var c in squares) grid.RemoveStackObject(c, stair.gameObject, stair.Placed.data);
        stair.gameObject.SetActive(false);
        UnityEngine.Object.Destroy(stair.gameObject);
        Touch();
        BringDown(squares);
    }

    // Nobody is left upstairs without a way down, or in the air where a stair was: they stand on the ground floor again.
    static void BringDown(ICollection<Vector2Int> gone = null)
    {
        var staff = EmployeeRegistry.Instance;
        if (staff == null) return;
        var reach = SecondFloorRules.Reachable(Deck, Exits, Array.Empty<RectInt>(), Walled);
        foreach (var e in staff.All)
        {
            if (e == null) continue;
            var at = e.transform.position;
            var c = SceneLookup.Grid.WorldToCell(at);
            bool stranded = at.y > HeadHeight - 1f ? !reach.Contains(c) && !StairCells.Contains(c) : gone != null && at.y > GroundTop + 0.3f && gone.Contains(c);
            if (!stranded) continue;
            at.y = GroundTop;
            if (!e.TryGetComponent<UnityEngine.AI.NavMeshAgent>(out var agent)) { e.transform.position = at; continue; }
            var people = new UnityEngine.AI.NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = UnityEngine.AI.NavMesh.AllAreas };
            if (UnityEngine.AI.NavMesh.SamplePosition(at, out var hit, 2.5f, people)) at = hit.position;
            if (!agent.enabled || !agent.Warp(at)) e.transform.position = at;
        }
    }

    /// <summary>Makes the upper grid if there is none yet.</summary>
    public static PlacementGrid Ensure()
    {
        if (SceneLookup.Upper != null) return SceneLookup.Upper;
        var ground = SceneLookup.Grid;
        if (ground == null) return null;
        var go = new GameObject("SecondFloor");
        go.SetActive(false);   // the grid sets itself up when it wakes: give it its size first
        var grid = go.AddComponent<PlacementGrid>();
        grid.CellSize = ground.CellSize;
        grid.Width = ground.Width;
        grid.Height = ground.Height;
        grid.Origin = ground.Origin;
        grid.maxStackHeight = SecondFloorRules.UpperWall;
        grid.Level = 1;
        grid.BaseY = Top - SecondFloorRules.Thickness;
        go.AddComponent<PlacementFinalizer>().Use(grid);
        go.AddComponent<PlacementValidator>().Use(grid);
        go.SetActive(true);
        grid.EnsureInitialized();
        SceneLookup.Upper = grid;
        return grid;
    }

    /// <summary>After a load: the upper grid from the placed objects, then everything drawn from it.</summary>
    public static void Rebuild()
    {
        if (SceneLookup.Upper == null) return;
        SceneLookup.Upper.RebuildFromRegistry();
        Touch();
    }

    public static void Clear()
    {
        if (SceneLookup.Upper == null) return;
        SceneLookup.Upper.InitializeGrid();
        Touch();
    }

    /// <summary>Call after a deck square or a stair comes or goes.</summary>
    public static void Touch()
    {
        Deck.Clear();
        var grid = SceneLookup.Upper;
        if (grid != null)
            for (int x = 0; x < grid.Width; x++)
                for (int y = 0; y < grid.Height; y++)
                {
                    var c = new Vector2Int(x, y);
                    var list = grid.GetObjectsInCell(c);
                    if (list != null && list.Exists(e => e.data != null && e.data.id == SecondFloorRules.DeckId && e.instance != null && e.instance.activeSelf)) Deck.Add(c);
                }
        Exits.Clear(); StairCells.Clear();
        foreach (var s in SecondFloorStair.All)
        {
            if (s.Placed.data == null) continue;
            Exits.UnionWith(s.Exits);
            StairCells.UnionWith(s.Squares);
            s.ShowGates();
        }
        FindWalls();
        if (Deck.Count > 0 || StairCells.Count > 0 || s_walked) NavMeshManager.Instance?.MarkDirty();
        s_walked = Deck.Count > 0 || StairCells.Count > 0;
        Changed?.Invoke();
    }
    static bool s_walked;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        Deck.Clear(); Exits.Clear(); StairCells.Clear();
        Walled.Clear(); Beside.Clear(); Outdoors.Clear();
        s_walked = false;
        Changed = null;
    }
}
