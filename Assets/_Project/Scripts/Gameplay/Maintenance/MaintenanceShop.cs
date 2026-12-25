using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// One built maintenance shop (2026-12-24): where its bays are, how a machine drives into each, and its oily floor. Made and re-made by
/// <see cref="RoomService.Bind"/>; the pieces themselves are ordinary placed objects. Who works in it is up to MaintenanceService.
/// </summary>
public class MaintenanceShop : MonoBehaviour
{
    private static readonly List<MaintenanceShop> s_all = new();
    public static IReadOnlyList<MaintenanceShop> All => s_all;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => s_all.Clear();
    private void OnEnable() => s_all.Add(this);
    private void OnDisable() => s_all.Remove(this);

    public sealed class Bay
    {
        /// <summary>The square of its middle: the same bay after the room was changed.</summary>
        public Vector2Int Cell;
        /// <summary>Approach = outside, straight in front of the door. MechanicSpot = beside the machine, inside the bay.</summary>
        public Vector3 Centre, Approach, MechanicSpot;
        /// <summary>The way a machine looks when it stands in the bay.</summary>
        public Vector3 Facing;
        /// <summary>From just inside the door to the bay: where it drives straight to and turns.</summary>
        public Vector3[] Route;
        public MachineCondition In;
        /// <summary>Sold, or moved away with a machine in it.</summary>
        public bool Gone;
    }

    public const float ApproachOut = 3f;
    private const float MechanicAside = 1.35f, WallHalf = 0.16f;

    public string RoomId { get; private set; }
    /// <summary>Out through the door.</summary>
    public Vector3 Out { get; private set; }
    private readonly List<Bay> _bays = new();
    public IReadOnlyList<Bay> Bays => _bays;
    private GameObject _floor;

    public static MaintenanceShop Of(string roomId) { foreach (var s in s_all) if (s != null && s.RoomId == roomId) return s; return null; }

    public Bay FreeBay() { foreach (var b in _bays) if (b.In == null) return b; return null; }

    public void Bind(RoomRecord room, PlacementGrid grid)
    {
        RoomId = room.id; name = "RoomShop";
        var rect = room.Rect;
        var door = room.pieces.Find(p => RoomRules.IsDoor(p.id));
        if (door == null) return;
        var inside = RoomRules.Inside(rect, door.Cell);
        float floor = grid.GetCellCenter(inside).y + PlacementFinalizer.GetFloorTopY(grid, inside);
        Vector3 At(Vector2Int c) { var p = grid.GetCellCenter(c); p.y = floor; return p; }
        Out = (At(door.Cell) - At(inside)).normalized;
        transform.position = At(inside);

        var old = new List<Bay>(_bays);
        _bays.Clear();
        var pieces = new List<(int id, Vector2Int at, int turns)>();
        foreach (var p in room.pieces) if (!RoomRules.IsStructure(p.id)) pieces.Add((p.id, p.Cell, p.rot));
        for (int i = 0; i < pieces.Count; i++)
        {
            var (id, at, turns) = pieces[i];
            if (id != RoomRules.BayId || RoomRules.DriveRoute(rect, door.Cell, at, turns, RoomRules.InTheWayOf(i, pieces)) is not { } route) continue;
            var bay = old.Find(b => b.Cell == at);
            if (bay != null) old.Remove(bay); else bay = new Bay { Cell = at };
            var front = RoomRules.Front(turns);
            bay.Facing = new Vector3(-front.x, 0f, -front.y);
            bay.Centre = At(at);
            bay.Route = route.ConvertAll(At).ToArray();
            bay.Approach = At(door.Cell) + Out * ApproachOut;
            bay.MechanicSpot = bay.Centre + Vector3.Cross(Vector3.up, bay.Facing) * MechanicAside;
            _bays.Add(bay);
        }
        foreach (var b in old) b.Gone = true;

        if (_floor != null) Destroy(_floor);
        _floor = Floor(At(rect.min), At(rect.max - Vector2Int.one));
    }

    public void Close()
    {
        foreach (var b in _bays) b.Gone = true;
        gameObject.SetActive(false);
        Destroy(gameObject);
    }

    /// <summary>One sheet of old concrete between the faces of the walls.</summary>
    private GameObject Floor(Vector3 low, Vector3 high)
    {
        var material = Resources.Load<Material>("Maintenance/Floor");
        if (material == null) return null;
        var go = new GameObject("ShopFloor", typeof(MeshFilter), typeof(MeshRenderer));
        go.transform.SetParent(transform, true);
        go.transform.SetPositionAndRotation((low + high) * 0.5f + Vector3.up * 0.012f, Quaternion.identity);
        float x = (high.x - low.x) * 0.5f - WallHalf, z = (high.z - low.z) * 0.5f - WallHalf;
        var mesh = new Mesh { name = "ShopFloor" };
        mesh.vertices = new[] { new Vector3(-x, 0f, -z), new Vector3(-x, 0f, z), new Vector3(x, 0f, z), new Vector3(x, 0f, -z) };
        mesh.uv = System.Array.ConvertAll(mesh.vertices, v => new Vector2(v.x, v.z) / 5.3f);   // one picture = four squares
        mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
        mesh.RecalculateNormals(); mesh.RecalculateTangents();
        go.GetComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<OwnMesh>();
        var r = go.GetComponent<MeshRenderer>();
        r.sharedMaterial = material;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return go;
    }
}
