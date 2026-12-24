using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// A placed break room. Workers on break (<see cref="BreakService"/>) walk to one of its spots, wait out the break and go back to work.
/// The spots are the children of the "BreakSpots" child (built by Tools > Breakroom > Build Breakroom): open floor between the furniture,
/// each facing the middle of the room. A spot holds one person; when every spot is taken the room is full and the next worker goes to
/// another room (or shares the spot nearest the door if there is none).
/// </summary>
public class BreakRoom : MonoBehaviour
{
    private static readonly List<BreakRoom> s_rooms = new();
    public static IReadOnlyList<BreakRoom> All => s_rooms;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => s_rooms.Clear();

    private readonly List<Transform> _spots = new();
    private readonly Dictionary<Transform, EmployeeIdentity> _taken = new();
    private readonly List<BreakMug> _mugs = new();
    public IReadOnlyList<BreakMug> Mugs => _mugs;

    private List<Seat> _seats;   // a drag-out room's chairs are separate placed pieces; a fixed room's are its children

    /// <summary>(Re)furnishes a drag-out break room: where to stand, the chairs and the mugs. Safe to call again after something moved.</summary>
    public void Bind(IReadOnlyList<(Vector3 at, Quaternion facing)> spots, List<Seat> seats, IEnumerable<Renderer> meshes)
    {
        var parent = transform.Find("BreakSpots");
        if (parent == null) { parent = new GameObject("BreakSpots").transform; parent.SetParent(transform, false); }
        for (int i = _spots.Count - 1; i >= spots.Count; i--)
        {
            _taken.Remove(_spots[i]);
            Destroy(_spots[i].gameObject);
            _spots.RemoveAt(i);
        }
        for (int i = 0; i < spots.Count; i++)
        {
            if (i == _spots.Count)
            {
                var t = new GameObject("Spot_" + (i + 1)).transform;
                t.SetParent(parent, false);
                _spots.Add(t);
            }
            _spots[i].SetPositionAndRotation(spots[i].at, spots[i].facing);
        }
        _seats = seats;
        foreach (var m in _mugs) if (m.T != null && m.IsFree) m.SnapHome();
        _mugs.RemoveAll(m => m.T == null);
        foreach (var r in meshes)
        {
            if (r == null || !IsMug(r.name) || _mugs.Exists(m => m.T == r.transform)) continue;
            _mugs.Add(new BreakMug(r));
        }
    }

    private static bool IsMug(string n) =>
        n.StartsWith("Cup_", System.StringComparison.OrdinalIgnoreCase) || n.StartsWith("Mug_", System.StringComparison.OrdinalIgnoreCase);

    public Seat NearestFreeSeat(EmployeeIdentity who, Vector3 from)
    {
        if (_seats == null) return Seat.NearestFree(transform, who, from);
        Seat best = null; float bestD = float.MaxValue;
        foreach (var s in _seats)
        {
            if (s == null || !s.isActiveAndEnabled || !s.IsFree || !s.Allows(who)) continue;
            float d = (s.transform.position - from).sqrMagnitude;
            if (d < bestD) { bestD = d; best = s; }
        }
        return best;
    }

    /// <summary>The room is being sold: everyone on a break in it gets up and puts down what they hold.</summary>
    public void SendEveryoneOut()
    {
        var people = new HashSet<EmployeeIdentity>(_taken.Values);
        foreach (var m in _mugs) if (m.Holder != null) people.Add(m.Holder);
        if (_seats != null) foreach (var s in _seats) if (s != null && s.Occupant != null) people.Add(s.Occupant);
        foreach (var e in people) if (e != null) BreakActivity.Get(e)?.Abort();
    }

    private void Awake()
    {
        var parent = transform.Find("BreakSpots");
        if (parent != null) foreach (Transform t in parent) _spots.Add(t);

        // The coffee mugs of the model ("Cup_Blue", "Mug_Brn" ...): taken on a break, put back where they came from at its end.
        foreach (var r in GetComponentsInChildren<MeshRenderer>(true))
        {
            if (!IsMug(r.name)) continue;
            _mugs.Add(new BreakMug(r));
        }
    }

    // Only enabled rooms count. The build-mode ghost disables every behaviour (PreviewController), and undoing a placement
    // deactivates the room, so neither is ever a destination.
    private void OnEnable() { if (!s_rooms.Contains(this)) s_rooms.Add(this); }
    private void OnDisable()
    {
        s_rooms.Remove(this); _taken.Clear();
        foreach (var m in _mugs) m.SnapHome();
    }

    /// <summary>The break spot (clear floor, built around the furniture) nearest <paramref name="p"/>: where to stand to reach a mug or
    /// a chair without walking into the table. Falls back to <paramref name="p"/> itself in a room without spots.</summary>
    public Vector3 StandPointNear(Vector3 p)
    {
        Transform best = null; float bestD = float.MaxValue;
        foreach (var s in _spots)
        {
            if (s == null) continue;
            Vector3 d = s.position - p; d.y = 0f;
            if (d.sqrMagnitude < bestD) { bestD = d.sqrMagnitude; best = s; }
        }
        return best != null ? best.position : p;
    }

    /// <summary>The free mug nearest <paramref name="from"/>, now held by <paramref name="who"/>. One mug each, first come first served.</summary>
    public bool TryTakeMug(EmployeeIdentity who, Vector3 from, out BreakMug mug)
    {
        mug = null;
        float best = float.MaxValue;
        foreach (var m in _mugs)
        {
            if (m.Holder == who) { mug = m; return true; }
            if (!m.IsFree) continue;
            float d = (m.HomeCenter - from).sqrMagnitude;
            if (d < best) { best = d; mug = m; }
        }
        if (mug == null) return false;
        mug.Holder = who;
        return true;
    }

    public bool HasSpots => _spots.Count > 0;

    public int FreeSpots
    {
        get { int n = 0; foreach (var s in _spots) if (!_taken.ContainsKey(s)) n++; return n; }
    }

    /// <summary>The free spot nearest <paramref name="from"/>; with every spot taken, the spot nearest <paramref name="from"/> anyway (shared).</summary>
    public bool TryTakeSpot(EmployeeIdentity who, Vector3 from, out Transform spot)
    {
        spot = null;
        Release(who);
        float best = float.MaxValue;
        foreach (var s in _spots)
        {
            if (_taken.ContainsKey(s)) continue;
            float d = (s.position - from).sqrMagnitude;
            if (d < best) { best = d; spot = s; }
        }
        if (spot == null)
            foreach (var s in _spots)
            {
                float d = (s.position - from).sqrMagnitude;
                if (d < best) { best = d; spot = s; }
            }
        if (spot == null) return false;
        if (!_taken.ContainsKey(spot)) _taken[spot] = who;
        return true;
    }

    /// <summary>A free spot to lie down on: the one with the most clear floor head to toe, never within 2 m of the time clock (people queue
    /// there). False if there is none; the caller then takes any spot.</summary>
    public bool TryTakeFloorSpot(EmployeeIdentity who, NavMeshQueryFilter filter, out Transform spot)
    {
        spot = null;
        Release(who);
        float best = 0.3f;   // less than this either way is no place to lie
        foreach (var s in _spots)
        {
            if (s == null || _taken.ContainsKey(s)) continue;
            var clock = TimeClock.Nearest(s.position);
            if (clock != null && clock.IsUsable)
            {
                Vector3 d = clock.PunchSpot - s.position; d.y = 0f;
                if (d.magnitude < 2f) continue;
            }
            float room = LieRoom(s.position, filter, out _);
            if (room > best) { best = room; spot = s; }
        }
        if (spot == null) return false;
        _taken[spot] = who;
        return true;
    }

    /// <summary>Clear floor (metres, at most 1) both ways from <paramref name="p"/> along the best direction to lie in.</summary>
    public static float LieRoom(Vector3 p, NavMeshQueryFilter filter, out Vector3 toes)
    {
        toes = Vector3.forward;
        if (!NavMesh.SamplePosition(p, out var at, 0.6f, filter)) return 0f;
        float best = -1f;
        for (int i = 0; i < 8; i++)
        {
            Vector3 dir = Quaternion.Euler(0f, i * 22.5f, 0f) * Vector3.forward;
            float a = Clear(at.position, dir, filter), b = Clear(at.position, -dir, filter);
            if (Mathf.Min(a, b) > best) { best = Mathf.Min(a, b); toes = dir; }
        }
        return Mathf.Max(0f, best);
    }

    private static float Clear(Vector3 p, Vector3 dir, NavMeshQueryFilter filter)
        => NavMesh.Raycast(p, p + dir, out var hit, filter) ? hit.distance : 1f;

    public void Release(EmployeeIdentity who)
    {
        Transform held = null;
        foreach (var kv in _taken) if (kv.Value == who) { held = kv.Key; break; }
        if (held != null) _taken.Remove(held);
    }
}

/// <summary>A coffee mug of a break room. It is never re-parented: while held it is simply moved to the drinker's hand every frame,
/// and <see cref="SnapHome"/> puts it back exactly where the model had it.</summary>
public class BreakMug
{
    public readonly Transform T;
    private readonly Vector3 _homeLocalPos;
    private readonly Quaternion _homeLocalRot;
    private readonly Vector3 _localCenter;   // the mesh's middle, in the mug's own space (its pivot may be anywhere)
    public EmployeeIdentity Holder;

    public BreakMug(Renderer r)
    {
        T = r.transform;
        _homeLocalPos = T.localPosition;
        _homeLocalRot = T.localRotation;
        _localCenter = T.InverseTransformPoint(r.bounds.center);
    }

    public bool IsFree => Holder == null || !Holder.isActiveAndEnabled;

    /// <summary>The mug's middle when it stands at home.</summary>
    public Vector3 HomeCenter
    {
        get
        {
            var p = T.parent;
            Vector3 pos = p != null ? p.TransformPoint(_homeLocalPos) : _homeLocalPos;
            Quaternion rot = p != null ? p.rotation * _homeLocalRot : _homeLocalRot;
            return pos + rot * Vector3.Scale(T.lossyScale, _localCenter);
        }
    }

    public Quaternion HomeRotation => T.parent != null ? T.parent.rotation * _homeLocalRot : _homeLocalRot;

    /// <summary>Puts the mug's middle at <paramref name="center"/>, turned to <paramref name="rotation"/>.</summary>
    public void HoldAt(Vector3 center, Quaternion rotation)
    {
        if (T == null) return;
        T.rotation = rotation;
        T.position += center - T.TransformPoint(_localCenter);
    }

    public void SnapHome()
    {
        Holder = null;
        if (T == null) return;
        T.localPosition = _homeLocalPos;
        T.localRotation = _homeLocalRot;
    }
}
