using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A chair someone can sit in (Tad, 2026-12-13). Sits on the chair's own mesh object inside a placed prefab (the break room's chairs,
/// the Buyer's office chair); added and baked by Tools > Seats > Add Seats (<c>SeatSetup</c>), which measures the mesh in the editor
/// (the model meshes are not CPU-readable in a build).
///  - One person at a time: <see cref="TryClaim"/> fails while someone else holds it. First come, first served.
///  - <see cref="buyerOnly"/>: only a Buyer may sit in it (her office chair).
///  - Who sits WHEN is up to the caller: break room chairs are only claimed by <see cref="BreakActivity"/> during a break.
/// </summary>
public class Seat : MonoBehaviour
{
    [Tooltip("Only an employee with the Buyer role may sit here.")]
    public bool buyerOnly;

    [SerializeField, HideInInspector] private Vector3 _localSeat;              // top of the seat cushion, in this object's local space
    [SerializeField, HideInInspector] private Vector3 _localForward = Vector3.forward;   // the way a sitter faces, local space
    [SerializeField, HideInInspector] private bool _baked;

    private static readonly List<Seat> s_all = new();
    public static IReadOnlyList<Seat> All => s_all;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => s_all.Clear();

    private EmployeeIdentity _occupant;

    private void OnEnable() { if (!s_all.Contains(this)) s_all.Add(this); }
    private void OnDisable() { s_all.Remove(this); _occupant = null; }

    /// <summary>World point on top of the seat cushion.</summary>
    public Vector3 SeatPoint => _baked ? transform.TransformPoint(_localSeat) : transform.position + Vector3.up * 0.47f;

    /// <summary>Flat world direction a sitter faces.</summary>
    public Vector3 Forward
    {
        get
        {
            Vector3 f = transform.TransformDirection(_localForward); f.y = 0f;
            return f.sqrMagnitude > 1e-4f ? f.normalized : Vector3.forward;
        }
    }

    public EmployeeIdentity Occupant => _occupant != null && _occupant.isActiveAndEnabled ? _occupant : null;
    public bool IsFree => Occupant == null;

    public bool Allows(EmployeeIdentity who) =>
        who != null && who.Record != null && (!buyerOnly || who.Record.role == EmployeeRole.Buyer);

    /// <summary>Takes the chair for <paramref name="who"/>. False when someone else is in it or they may not sit here.</summary>
    public bool TryClaim(EmployeeIdentity who)
    {
        if (!isActiveAndEnabled || !Allows(who)) return false;
        var holder = Occupant;
        if (holder != null && holder != who) return false;
        _occupant = who;
        return true;
    }

    public void Release(EmployeeIdentity who)
    {
        if (_occupant == who || _occupant == null || !_occupant.isActiveAndEnabled) _occupant = null;
    }

    /// <summary>The free chair under <paramref name="root"/> nearest <paramref name="from"/> that <paramref name="who"/> may use, or null.</summary>
    public static Seat NearestFree(Transform root, EmployeeIdentity who, Vector3 from)
    {
        Seat best = null; float bestD = float.MaxValue;
        foreach (var s in s_all)
        {
            if (s == null || !s.IsFree || !s.Allows(who) || !s.transform.IsChildOf(root)) continue;
            float d = (s.transform.position - from).sqrMagnitude;
            if (d < bestD) { bestD = d; best = s; }
        }
        return best;
    }

    /// <summary>Editor bake (SeatSetup): seat top and facing, both in this object's local space.</summary>
    public void SetBaked(Vector3 localSeat, Vector3 localForward)
    {
        _localSeat = localSeat;
        _localForward = localForward;
        _baked = true;
    }
}
