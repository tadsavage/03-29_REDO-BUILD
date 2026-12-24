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
    public bool Shut { get; set; }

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
        _angle = Mathf.MoveTowards(_angle, want, 160f * Time.deltaTime);
        hinge.localRotation = Quaternion.Euler(0f, _angle, 0f);
    }
}
