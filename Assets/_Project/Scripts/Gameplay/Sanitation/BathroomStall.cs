using UnityEngine;

/// <summary>A toilet with its partitions and door (2026-12-24). The door shuts while somebody is in there and hangs open when it is blocked.</summary>
public class BathroomStall : MonoBehaviour
{
    public Transform hinge, stand;
    public Seat seat;
    public GameObject overflow, sign;       // brown water in the bowl, and the "out of order" sheet
    public float openAngle = 75f;

    public Vector2Int Cell { get; set; }
    public EmployeeIdentity User { get; set; }
    public Vector3 StandPoint => stand.position;
    public Vector3 Bowl => seat.transform.position;
    public Vector3 Button => transform.TransformPoint(0f, 1.15f, -1.1f);
    /// <summary>Middle of the door's leaf, where it is now.</summary>
    public Vector3 DoorPoint => hinge != null ? hinge.TransformPoint(0.45f, 0f, 0f) : transform.TransformPoint(0f, 1.2f, DoorZ);
    public const float DoorZ = 0.32f;
    /// <summary>The on-foot boss is in here: nobody else takes it.</summary>
    public bool Boss { get; set; }
    /// <summary>The boss went and has not flushed.</summary>
    public bool NeedsFlush { get; set; }
    public bool IsClosed => Mathf.Abs(_angle) < 6f;
    public bool Inside(Vector3 at) { var p = transform.InverseTransformPoint(at); return Mathf.Abs(p.x) < 0.62f && p.z > -1.2f && p.z < DoorZ && Mathf.Abs(p.y) < 0.8f; }
    public bool Shut
    {
        get => _shut;
        set { if (_shut == value) return; _shut = value; if (hinge != null) MessService.Sound("StallDoor", DoorPoint); }
    }

    private bool _shut;

    private bool _broken;
    private float _angle;
    public bool Broken
    {
        get => _broken;
        set { _broken = value; if (overflow != null) overflow.SetActive(value); if (sign != null) sign.SetActive(value); }
    }

    private void Awake() { _angle = openAngle; Broken = false; }

    private void Update()
    {
        if (hinge == null) return;
        float want = Shut ? 0f : openAngle;
        if (Mathf.Approximately(want, _angle)) return;
        _angle = Mathf.MoveTowards(_angle, want, 160f * JumpInPlayer.DoorDelta);
        if (Shut && _angle == 0f) MessService.Sound("StallLatch", DoorPoint);
        hinge.localRotation = Quaternion.Euler(0f, _angle, 0f);
    }
}
