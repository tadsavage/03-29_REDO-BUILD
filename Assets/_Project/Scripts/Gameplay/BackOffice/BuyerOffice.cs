using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A placed Buyer's Office (Tools > Back Office > Build Office Prefab). The Buyer (<see cref="BuyerService"/>) works at the desk of
/// the first office she can find: she walks to <see cref="DoorPoint"/> (the glass door), then to <see cref="SeatPoint"/> beside her chair.
/// Like <see cref="BreakRoom"/>, only enabled instances count: the build-mode ghost and an undone placement are never an office.
/// </summary>
public class BuyerOffice : MonoBehaviour
{
    private static readonly List<BuyerOffice> s_all = new();
    public static IReadOnlyList<BuyerOffice> All => s_all;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => s_all.Clear();

    private Transform _seat, _door;

    private void Awake()
    {
        _seat = transform.Find("BuyerSeat");
        _door = transform.Find("BuyerDoor");
    }

    private void OnEnable() { if (!s_all.Contains(this)) s_all.Add(this); }
    private void OnDisable() => s_all.Remove(this);

    /// <summary>Where she stands to work (facing the desk).</summary>
    public Vector3 SeatPoint => _seat != null ? _seat.position : transform.position;
    public Quaternion SeatRotation => _seat != null ? _seat.rotation : transform.rotation;
    /// <summary>Just outside the glass door.</summary>
    public Vector3 DoorPoint => _door != null ? _door.position : transform.position;

    /// <summary>The office nearest <paramref name="from"/>, or null when none is placed.</summary>
    public static BuyerOffice Nearest(Vector3 from)
    {
        BuyerOffice best = null; float bestD = float.MaxValue;
        foreach (var o in s_all)
        {
            if (o == null) continue;
            float d = (o.transform.position - from).sqrMagnitude;
            if (d < bestD) { bestD = d; best = o; }
        }
        return best;
    }
}
