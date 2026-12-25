using System.Linq;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Where a machine is put down when an employee takes it off a charging station (Tad, 2026-10-18). Every station has three
/// made-up locations - LEFT, RIGHT and in FRONT of it ("STA-A-L", "STA-A-R", "STA-A-F") - tried in that order. A location
/// only counts as free when nothing physical is there: no other machine, no other station's pad, no wall / rack / pallet
/// collider, and it sits on the navigation mesh. With all three taken the machine goes to the nearest EMPTY staging lane
/// ("LANE 1B"). Nothing is ever parked on top of, or inside, anything else.
///
/// <see cref="NameAt"/> is the machine's "record" of where it is, like inventory: a station ("STA-A"), one of the three
/// side locations, a lane, or empty while it is in motion / somewhere unnamed.
/// </summary>
public static class MheParking
{
    public struct Spot
    {
        public Vector3 Pos;      // where the machine's transform goes
        public Vector3 Forward;  // which way it faces
        public string Name;      // "STA-A-L" / "LANE 1B"
    }

    private const float SideStep = 2.65f;        // one cell pitch: the neighbouring bay position
    private const float FrontStep = 4.6f;        // from the bay's charge spot out past its open end
    private const float NameRadius = 1.3f;       // within this of a made-up location = "at" it
    private const float JackBodyCenterOffset = 0.64f;
    private const int IgnoredLayers = (1 << 2) | (1 << 3) | (1 << 9);   // Ignore Raycast, Ground (floors), Avatars (people)

    private static string Letter(PalletJackParkingSpot st)
    {
        var l = st != null ? st.GetComponent<MHEStationLetter>() : null;
        return l != null && !string.IsNullOrEmpty(l.Letter) ? l.Letter : "?";
    }

    private static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

    // ── Performance (2026-12-10): the idle-park search cost 14-24 ms a frame in a 3x HAL block. It did a whole-scene
    // FindAnyObjectByType<PlacementGrid> per call, scanned up to ~1,100 cells each with a 7x7 rack scan and an 11x11 door scan,
    // and allocated a collider array per IsClear. The grid is now cached, the per-cell floor / rack / door answers are memoised
    // for a few seconds (and dropped at once when anything is placed or removed), and the box test uses a shared buffer.
    private static PlacementGrid s_grid;
    private static PlacementGrid Grid
    {
        get
        {
            if (s_grid == null) s_grid = SceneLookup.Grid;
            return s_grid;
        }
    }

    private const float CellCacheSeconds = 5f;   // unscaled; IsClear still does the live physics / path test on the spot chosen
    private const byte CellPlain = 1, CellNearRack = 2, CellNearDoor = 4, CellKnown = 8;
    private static byte[,] s_cell;
    private static PlacementGrid s_cellGrid;
    private static float s_cellExpires;
    private static bool s_hooked;

    private static void ResetCellCache() { s_cellExpires = 0f; }

    /// <summary>Plain floor / near racking / near a door for <paramref name="cell"/>, memoised.</summary>
    private static byte CellInfo(PlacementGrid grid, Vector2Int cell)
    {
        if (!s_hooked)
        {
            s_hooked = true;
            PlacedObjectRegistry.OnRegistered += _ => ResetCellCache();
            PlacedObjectRegistry.OnUnregistered += _ => ResetCellCache();
            PlacedObjectRegistry.OnCleared += ResetCellCache;
        }
        if (s_cell == null || s_cellGrid != grid || s_cell.GetLength(0) != grid.Width || s_cell.GetLength(1) != grid.Height
            || Time.unscaledTime >= s_cellExpires)
        {
            if (s_cell == null || s_cell.GetLength(0) != grid.Width || s_cell.GetLength(1) != grid.Height) s_cell = new byte[grid.Width, grid.Height];
            else System.Array.Clear(s_cell, 0, s_cell.Length);
            s_cellGrid = grid;
            s_cellExpires = Time.unscaledTime + CellCacheSeconds;
        }
        byte v = s_cell[cell.x, cell.y];
        if ((v & CellKnown) != 0) return v;
        v = CellKnown;
        if (IsPlainFloor(grid, cell))
        {
            v |= CellPlain;
            if (NearCategory(grid, cell, 3, c => c == "Racking")) v |= CellNearRack;
            if (NearDoor(grid, cell, 5)) v |= CellNearDoor;
        }
        s_cell[cell.x, cell.y] = v;
        return v;
    }

    /// <summary>Plain floor that is allowed for idle parking (strict: away from racking and doors).</summary>
    private static bool ParkableCell(PlacementGrid grid, Vector2Int cell, bool relaxed)
    {
        if (!grid.IsInsideGrid(cell)) return false;
        byte v = CellInfo(grid, cell);
        if ((v & CellPlain) == 0) return false;
        if (!relaxed && (v & (CellNearRack | CellNearDoor)) != 0) return false;
        return true;
    }

    private static readonly Collider[] s_overlap = new Collider[64];
    private static readonly Vector3[] s_dirs = { Vector3.forward, Vector3.back, Vector3.left, Vector3.right };
    private static readonly System.Collections.Generic.List<(float d, Vector2Int cell)> s_cands = new System.Collections.Generic.List<(float d, Vector2Int cell)>();
    private static readonly System.Comparison<(float d, Vector2Int cell)> s_byDistance = (x, y) => x.d.CompareTo(y.d);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { s_grid = null; s_cell = null; s_cellGrid = null; s_cellExpires = 0f; }

    /// <summary>The three made-up locations of a station for this machine: name + pose, in the order they are tried.</summary>
    private static Spot[] StationLocations(EquipmentBattery who, PalletJackParkingSpot st)
    {
        st.ChargePose(who.Slot, false, out Vector3 origin, out Vector3 fwd);
        Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;
        string a = Letter(st);
        float y = who.transform.position.y;
        Vector3 At(Vector3 p) { p.y = y; return p; }
        return new[]
        {
            new Spot { Pos = At(origin - right * SideStep), Forward = fwd, Name = $"STA-{a}-L" },
            new Spot { Pos = At(origin + right * SideStep), Forward = fwd, Name = $"STA-{a}-R" },
            new Spot { Pos = At(origin - fwd * FrontStep),  Forward = fwd, Name = $"STA-{a}-F" },
        };
    }

    private static Vector3 BodyCentre(EquipmentBattery who, Vector3 pos, Vector3 fwd)
        => who.Slot != null && who.Slot.IsPalletJack ? pos - fwd * JackBodyCenterOffset : pos;

    /// <summary>Is the footprint of <paramref name="who"/> standing at <paramref name="pos"/> facing <paramref name="fwd"/> clear of
    /// everything: walkable, not on another station, no other machine, no collider of any wall / rack / pallet?</summary>
    public static bool IsClear(EquipmentBattery who, Vector3 pos, Vector3 fwd)
    {
        Vector3 body = BodyCentre(who, pos, fwd);

        // Never in a room (2026-12-25: a reach truck parked in the break room and one in the maintenance shop, on the way to its bay), nor in front of a shop.
        if (Grid != null && (RoomService.NoParking(Grid.WorldToCell(body)) || RoomService.NoParking(Grid.WorldToCell(pos)))) return false;

        // Cheapest tests first (2026-12-10): another station's pad, another machine. Same answers as before, just in a cheaper order.
        if (PalletJackParkingSpot.StationWithin(body, NameRadius + 0.3f) != null) return false;
        foreach (var o in EquipmentBattery.All)
        {
            if (o == null || o == who) continue;
            if (Flat(o.BodyCentre - body).magnitude < 2.4f) return false;
        }

        // On the navigation mesh (the machine has to be able to drive there, and a spot inside a wall or rack isn't).
        if (!NavMesh.SamplePosition(body, out var hit, 0.7f, who.AgentAreaMask) || Flat(hit.position - body).magnitude > 0.6f)
            return false;

        // Walls, racks, pallets, anything solid or trigger. A full buffer means "something is there" (never treated as clear).
        Vector3 half = who.BodyHalfExtents + new Vector3(0.15f, 0f, 0.15f);
        int count = Physics.OverlapBoxNonAlloc(body + Vector3.up * (half.y + 0.05f), half, s_overlap,
                                               Quaternion.LookRotation(fwd.sqrMagnitude > 0.0001f ? fwd : Vector3.forward),
                                               ~IgnoredLayers, QueryTriggerInteraction.Collide);
        if (count >= s_overlap.Length) return false;
        for (int i = 0; i < count; i++)
        {
            var c = s_overlap[i];
            if (c == null) continue;
            if (c.GetComponentInParent<EquipmentBattery>() == who) continue;
            if (c.GetComponentInParent<EmployeeIdentity>() != null) continue;      // people step aside
            if (c.GetComponentInParent<PalletJackParkingSpot>() != null) continue; // the station pad itself
            return false;
        }
        return Reachable(who, hit.position);
    }

    private static readonly NavMeshPath s_path = new NavMeshPath();

    /// <summary>Can <paramref name="who"/> actually drive from where it stands to <paramref name="target"/>? Being ON the mesh is not
    /// enough: floor-edge cells and stranded islands sit on mesh nobody can path to, and the machine then logged "cannot reach task
    /// position (path invalid)" and gave up (21 of block 34's 42 incidents, the same few coordinates over and over).</summary>
    private static bool Reachable(EquipmentBattery who, Vector3 target)
    {
        var filter = new NavMeshQueryFilter { agentTypeID = who.AgentTypeId, areaMask = who.AgentAreaMask };
        if (!NavMesh.SamplePosition(who.transform.position, out var from, 3f, filter)) return true;   // can't judge: don't block the spot
        if (!NavMesh.CalculatePath(from.position, target, filter, s_path)) return false;
        if (s_path.status != NavMeshPathStatus.PathComplete || s_path.corners.Length == 0) return false;
        return Flat(s_path.corners[s_path.corners.Length - 1] - target).magnitude < 1f;
    }

    /// <summary>First free location for <paramref name="who"/> off <paramref name="bay"/>: left, right, front, else the nearest empty lane.</summary>
    public static bool TryFindSpot(EquipmentBattery who, PalletJackParkingSpot bay, out Spot spot)
    {
        spot = default;
        if (who == null || who.Slot == null) return false;

        // ONE JACK PER STATION (Tad, 2026-11-16): a pallet jack is only ever parked IN a bay (the charging one). Its left / right / front
        // spots are not offered, so a second jack never parks beside a charger. Other machines keep their side spots.
        bool jack = who.Slot.IsPalletJack;
        if (bay != null && !jack)
            foreach (var s in StationLocations(who, bay))
                if (IsClear(who, s.Pos, s.Forward)) { spot = s; return true; }

        // Tad, 2026-11-07: a charged machine nobody is using gets parked on plain floor within 20 m of its charger, NEVER in a staging
        // lane (or an aisle / doorway) - those are in use. Strict first (clear of racking and doors), then relaxed.
        Vector3 origin = bay != null ? bay.transform.position : who.transform.position;
        return TryFindIdleSpotNear(who, origin, ParkRadius, out spot, false) || TryFindIdleSpotNear(who, origin, ParkRadius, out spot, true);
    }

    /// <summary>How far from its charger a charged, unused machine may be parked.</summary>
    public const float ParkRadius = 20f;

    /// <summary>A parked pallet jack keeps this far (metres) from any charging station's centre.</summary>
    private const float JackStationClearance = 4.5f;

    /// <summary>Like <see cref="TryFindIdleSpot"/> but only plain floor within <paramref name="radius"/> metres of <paramref name="origin"/>, nearest first.</summary>
    public static bool TryFindIdleSpotNear(EquipmentBattery who, Vector3 origin, float radius, out Spot spot, bool relaxed)
    {
        spot = default;
        var grid = Grid;
        if (grid == null || who == null) return false;

        Vector3[] dirs = s_dirs;
        Vector2Int centre = grid.WorldToCell(origin);
        int r = Mathf.CeilToInt(radius / Mathf.Max(0.5f, grid.CellSize));
        var cands = s_cands;
        cands.Clear();
        for (int dx = -r; dx <= r; dx++)
            for (int dy = -r; dy <= r; dy++)
            {
                var cell = new Vector2Int(centre.x + dx, centre.y + dy);
                if (!grid.IsInsideGrid(cell)) continue;
                float d = Flat(grid.GetCellCenter(cell) - origin).magnitude;
                if (d > radius || d < 2.5f) continue;   // not right on top of the charger row
                cands.Add((d, cell));
            }
        cands.Sort(s_byDistance);

        int tried = 0;
        foreach (var (d, cell) in cands)
        {
            if (!ParkableCell(grid, cell, relaxed)) continue;
            if (LaneNamingService.TryGetSlot(cell, out _)) continue;
            if (++tried > 60) break;   // IsClear does physics + a path query: cap the work

            Vector3 pos = grid.GetCellCenter(cell);
            pos.y = who.transform.position.y;
            Vector3 fwd = dirs[Random.Range(0, dirs.Length)];
            if (who.Slot != null && who.Slot.IsPalletJack)
            {
                // A jack parked on the floor never sits within a station's reach: the station area is for the one charging jack.
                if (PalletJackParkingSpot.StationWithin(pos, JackStationClearance) != null) continue;
                pos += fwd * JackBodyCenterOffset;
            }
            if (!IsClear(who, pos, fwd)) continue;

            spot = new Spot { Pos = pos, Forward = fwd, Name = $"PARK {cell.x},{cell.y}" };
            return true;
        }
        return false;
    }

    private static bool TryFindEmptyLane(EquipmentBattery who, Vector3 from, out Spot spot)
    {
        spot = default;
        float best = float.MaxValue;
        foreach (var (door, lane) in LaneNamingService.AllLanes())
        {
            var slots = LaneNamingService.GetLane(door, lane);
            if (slots == null || slots.Count == 0) continue;
            if (!LaneNamingService.TryGetLaneGeometry(door, lane, out var geo)) continue;
            if (!LaneNamingService.TryGetSlotWorldPos(slots[slots.Count - 1].Cell, out Vector3 far)) continue;
            Vector3 near = geo.EntryPoint;

            float d = Flat(near - from).magnitude;
            if (d >= best) continue;

            // The WHOLE lane has to be empty: no pallets in it, nobody else parked in it.
            Vector3 mid = (near + far) * 0.5f;
            float halfLen = Flat(far - near).magnitude * 0.5f + 0.7f;
            var cols = Physics.OverlapBox(new Vector3(mid.x, who.transform.position.y + 0.9f, mid.z), new Vector3(0.6f, 0.8f, halfLen),
                                          Quaternion.LookRotation(Flat(geo.DepthAxis).sqrMagnitude > 0.0001f ? Flat(geo.DepthAxis).normalized : Vector3.forward),
                                          ~IgnoredLayers, QueryTriggerInteraction.Collide);
            bool empty = true;
            foreach (var c in cols)
            {
                if (c == null) continue;
                if (c.GetComponentInParent<EquipmentBattery>() == who) continue;
                if (c.GetComponentInParent<EmployeeIdentity>() != null) continue;
                // Floor tiles and lane markings are not obstacles; anything else is.
                if (c.GetComponentInParent<PlacedObject>() is PlacedObject po && po.data != null && po.data.isFloor) continue;
                empty = false; break;
            }
            if (!empty) continue;
            if (EquipmentBattery.All.Any(o => o != null && o != who && Flat(o.BodyCentre - far).magnitude < 3f)) continue;

            Vector3 fwd = Flat(geo.DepthAxis).sqrMagnitude > 0.0001f ? Flat(geo.DepthAxis).normalized : Vector3.forward;
            Vector3 pos = far; pos.y = who.transform.position.y;
            if (who.Slot != null && who.Slot.IsPalletJack) pos += fwd * JackBodyCenterOffset;
            if (!IsClear(who, pos, fwd)) continue;

            best = d;
            spot = new Spot { Pos = pos, Forward = fwd, Name = $"LANE {ZoneRegistry.DisplayPrefix(door)}{lane}" };
        }
        return best < float.MaxValue;
    }

    /// <summary>A random place to wait with nothing to do: plain warehouse floor - not an aisle (no racking within three cells), not a
    /// staging lane, not a walkway or MHE lane, nowhere near a door - and physically clear (see <see cref="IsClear"/>).</summary>
    public static bool TryFindIdleSpot(EquipmentBattery who, out Spot spot, bool relaxed = false)
    {
        spot = default;
        var grid = Grid;
        if (grid == null || who == null) return false;

        Vector3[] dirs = s_dirs;
        for (int i = 0; i < 120; i++)
        {
            var cell = new Vector2Int(Random.Range(0, grid.Width), Random.Range(0, grid.Height));
            // Aisles and doorways are off limits - unless nothing else is free (relaxed): a full machine must still get off its charger.
            if (!ParkableCell(grid, cell, relaxed)) continue;
            if (LaneNamingService.TryGetSlot(cell, out _)) continue;

            Vector3 pos = grid.GetCellCenter(cell);
            pos.y = who.transform.position.y;
            Vector3 fwd = dirs[Random.Range(0, dirs.Length)];
            if (who.Slot != null && who.Slot.IsPalletJack) pos += fwd * JackBodyCenterOffset;
            if (!IsClear(who, pos, fwd)) continue;

            spot = new Spot { Pos = pos, Forward = fwd, Name = $"PARK {cell.x},{cell.y}" };
            return true;
        }
        return false;
    }

    // Only bare building floor: a foundation under a plain floor tile, nothing else stacked there.
    private static bool IsPlainFloor(PlacementGrid grid, Vector2Int cell)
    {
        if (!grid.IsInsideGrid(cell)) return false;
        var list = grid.GetObjectsInCell(cell);
        if (list == null || list.Count == 0) return false;
        bool foundation = false;
        foreach (var e in list)
        {
            if (e.instance == null || !e.instance.activeSelf || e.data == null) continue;
            if (e.data.category == "Foundation" || e.data.category == "Grounds") { foundation = true; continue; }
            if (e.data.isFloor && e.data.objName == "Floor Tile") continue;
            return false;   // a lane, walkway, MHE lane, rack, wall, pallet, light... : not plain floor
        }
        return foundation;
    }

    private static bool NearCategory(PlacementGrid grid, Vector2Int cell, int radius, System.Func<string, bool> match)
    {
        for (int dx = -radius; dx <= radius; dx++)
            for (int dy = -radius; dy <= radius; dy++)
            {
                var c = new Vector2Int(cell.x + dx, cell.y + dy);
                if (!grid.IsInsideGrid(c)) continue;
                var list = grid.GetObjectsInCell(c);
                if (list == null) continue;
                foreach (var e in list)
                    if (e.instance != null && e.instance.activeSelf && e.data != null && match(e.data.category)) return true;
            }
        return false;
    }

    private static bool NearDoor(PlacementGrid grid, Vector2Int cell, int radius)
    {
        for (int dx = -radius; dx <= radius; dx++)
            for (int dy = -radius; dy <= radius; dy++)
            {
                var c = new Vector2Int(cell.x + dx, cell.y + dy);
                if (!grid.IsInsideGrid(c)) continue;
                var list = grid.GetObjectsInCell(c);
                if (list == null) continue;
                foreach (var e in list)
                    if (e.instance != null && e.instance.activeSelf && e.data != null && e.data.replacesWalls) return true;   // man door, rollup, shipping door
            }
        return false;
    }

    /// <summary>The machine's record of where it is: "STA-A" on a charger, "STA-A-L/R/F" on one of a station's three locations,
    /// "LANE 1B" in a lane, or "" in motion / unnamed.</summary>
    public static string NameAt(EquipmentBattery who)
    {
        if (who == null || who.Slot == null) return "";
        var onStation = PalletJackParkingSpot.ChargerAt(who.BodyCentre);
        if (onStation != null) return $"STA-{Letter(onStation)}";

        foreach (var st in PalletJackParkingSpot.All)
        {
            if (st == null) continue;
            foreach (var s in StationLocations(who, st))
                if (Flat(BodyCentre(who, s.Pos, s.Forward) - who.BodyCentre).magnitude < NameRadius) return s.Name;
        }

        // In a lane tile?
        var grid = Grid;
        if (grid != null && LaneNamingService.TryGetSlot(grid.WorldToCell(who.BodyCentre), out var slot))
            return $"LANE {ZoneRegistry.DisplayPrefix(slot.DoorNumber)}{slot.Lane}";
        return "";
    }
}
