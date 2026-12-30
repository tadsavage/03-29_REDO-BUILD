using UnityEngine;

/// <summary>A sink with a mirror (2026-12-24): somebody stands at it and the water runs.</summary>
public class BathroomSink : MonoBehaviour
{
    public Transform stand, tap;
    public GameObject water;
    public EmployeeIdentity User { get; set; }
    /// <summary>The on-foot boss is washing: nobody else takes it.</summary>
    public bool Boss { get; set; }
    public Vector3 StandPoint => stand.position;
    public Vector3 StepBack => transform.TransformPoint(0f, 0f, -0.22f);

    private void Awake() => Run(false);
    private void Start() => WallMirror.Attach(transform.Find("Mirror"), transform.forward);
    public void Run(bool on) { if (water != null) water.SetActive(on); }
}
