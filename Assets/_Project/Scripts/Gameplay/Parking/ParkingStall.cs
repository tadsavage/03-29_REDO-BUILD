using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// One marked parking bay on a placed parking-lot piece (Tools > Parking > Build Parking Kit puts one of these on a child of
/// every piece for each painted bay). The transform sits on the bay's centre, and its FORWARD points the way a car drives IN,
/// from the open end toward the back line. Cars (<see cref="EmployeeCar"/>) pick a free one, pull up to the open end and swing in.
///
/// Only a really placed piece counts: the build-menu hover ghost is the same prefab, so a stall without a <see cref="PlacedObject"/>
/// that has data is ignored (same rule as PalletJackParkingSpot).
/// </summary>
public class ParkingStall : MonoBehaviour
{
    [Tooltip("How far the bay runs from the open end to the back line (m).")]
    public float depth = 6.25f;
    [Tooltip("Width between the painted side lines (m).")]
    public float width = 3.3f;

    private static readonly List<ParkingStall> s_all = new();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => s_all.Clear();

    public static IReadOnlyList<ParkingStall> All => s_all;

    /// <summary>The car sitting in (or driving into) this bay. Null = free.</summary>
    public EmployeeCar Occupant { get; set; }

    private PlacedObject _placed;

    private void OnEnable() { if (!s_all.Contains(this)) s_all.Add(this); }
    private void OnDisable() { s_all.Remove(this); if (Occupant != null) Occupant = null; }

    public bool IsReal
    {
        get
        {
            if (!isActiveAndEnabled) return false;
            if (_placed == null) _placed = GetComponentInParent<PlacedObject>();
            return _placed != null && _placed.data != null;
        }
    }

    public bool IsFree => Occupant == null && IsReal;

    public Vector3 Center => transform.position;

    /// <summary>Unit vector, flat: the direction a car drives to go in.</summary>
    public Vector3 Forward
    {
        get { var f = transform.forward; f.y = 0f; return f.sqrMagnitude < 0.0001f ? Vector3.forward : f.normalized; }
    }

    /// <summary>Unit vector, flat: across the bay.</summary>
    public Vector3 Lateral => new Vector3(Forward.z, 0f, -Forward.x);

    /// <summary>Middle of the open end, on the bay's centre line.</summary>
    public Vector3 Mouth => Center - Forward * (depth * 0.5f);

    /// <summary>The nearest free bay to a point, or null. <paramref name="skip"/> lets a caller step over bays that failed.</summary>
    public static ParkingStall FindFree(Vector3 from, ICollection<ParkingStall> skip = null)
    {
        ParkingStall best = null; float bestD = float.MaxValue;
        foreach (var s in s_all)
        {
            if (s == null || !s.IsFree) continue;
            if (skip != null && skip.Contains(s)) continue;
            float d = (s.Center - from).sqrMagnitude;
            if (d < bestD) { bestD = d; best = s; }
        }
        return best;
    }

    public static int FreeCount()
    {
        int n = 0;
        foreach (var s in s_all) if (s != null && s.IsFree) n++;
        return n;
    }

#if UNITY_EDITOR
    private void OnDrawGizmos()
    {
        Gizmos.color = Occupant != null ? new Color(1f, 0.3f, 0.2f, 0.9f) : new Color(0.2f, 1f, 0.4f, 0.9f);
        var c = Center + Vector3.up * 0.1f;
        var f = Forward; var l = Lateral;
        var a = c - f * depth * 0.5f - l * width * 0.5f; var b = c - f * depth * 0.5f + l * width * 0.5f;
        var d = c + f * depth * 0.5f - l * width * 0.5f; var e = c + f * depth * 0.5f + l * width * 0.5f;
        Gizmos.DrawLine(a, b); Gizmos.DrawLine(b, e); Gizmos.DrawLine(e, d); Gizmos.DrawLine(d, a);
        Gizmos.DrawLine(c - f * depth * 0.5f, c + f * depth * 0.3f);   // arrow along the way in
    }
#endif
}
