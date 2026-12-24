using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The HR office (2026-12-23, Tools > Back Office > Build HR Office): the Buyer's Office with the desk turned round, a chair for HR behind it and one across
/// for whoever is in trouble. HR sits there during the shift (<see cref="BuyerService"/> walks them in); <see cref="HrService"/> holds the meetings.
/// </summary>
public class HrOffice : BuyerOffice
{
    private static readonly List<BuyerOffice> s_offices = new();
    protected override List<BuyerOffice> Registry => s_offices;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetOffices() => s_offices.Clear();

    private Transform _visitorChair, _stand;
    private Seat _visitor;

    protected override void Awake()
    {
        _visitorChair = transform.Find("VisitorChair");
        _stand = transform.Find("VisitorSpot");
        base.Awake();
        foreach (var s in GetComponentsInChildren<Seat>(true)) if (IsVisitorSeat(s)) { _visitor = s; break; }
    }

    protected override bool IsVisitorSeat(Seat s) => _visitorChair != null && s.transform.IsChildOf(_visitorChair);

    /// <summary>In a drag-out HR office the visitor's chair is a separate placed piece.</summary>
    public void BindVisitor(Seat seat, Vector3 stand)
    {
        _visitor = seat;
        _visitorChair = seat != null ? seat.transform : null;
        if (seat != null) seat.buyerOnly = false;
        if (_stand != null) _stand.position = stand;
    }

    /// <summary>The chair across the desk, and where to stand before sitting down in it.</summary>
    public Seat Visitor => _visitor;
    public Vector3 VisitorPoint => _stand != null ? _stand.position : DoorPoint;

    public static bool Any { get { foreach (var o in s_offices) if (o != null) return true; return false; } }

    /// <summary>One HR person per office: the nearest one nobody else in HR sits in, else simply the nearest.</summary>
    public static new HrOffice For(EmployeeIdentity e)
    {
        HrOffice best = null; float bestD = float.MaxValue;
        foreach (var o in s_offices)
        {
            if (o == null || o.Chair == null || (o.Chair.Occupant != null && o.Chair.Occupant != e)) continue;
            float d = o.Chair.Occupant == e ? -1f : (o.transform.position - e.transform.position).sqrMagnitude;
            if (d < bestD) { bestD = d; best = (HrOffice)o; }
        }
        return best != null ? best : (HrOffice)Nearest(s_offices, e.transform.position);
    }
}
