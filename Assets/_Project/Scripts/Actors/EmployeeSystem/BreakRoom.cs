using System.Collections.Generic;
using UnityEngine;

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

    private void Awake()
    {
        var parent = transform.Find("BreakSpots");
        if (parent != null) foreach (Transform t in parent) _spots.Add(t);
    }

    // Only enabled rooms count. The build-mode ghost disables every behaviour (PreviewController), and undoing a placement
    // deactivates the room, so neither is ever a destination.
    private void OnEnable() { if (!s_rooms.Contains(this)) s_rooms.Add(this); }
    private void OnDisable() { s_rooms.Remove(this); _taken.Clear(); }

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

    public void Release(EmployeeIdentity who)
    {
        Transform held = null;
        foreach (var kv in _taken) if (kv.Value == who) { held = kv.Key; break; }
        if (held != null) _taken.Remove(held);
    }
}
