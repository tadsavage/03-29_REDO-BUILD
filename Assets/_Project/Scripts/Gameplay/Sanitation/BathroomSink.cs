using UnityEngine;

/// <summary>A sink with a mirror (2026-12-24): somebody stands at it and the water runs.</summary>
public class BathroomSink : MonoBehaviour
{
    public Transform stand, tap;
    public GameObject water;
    public EmployeeIdentity User { get; set; }
    public Vector3 StandPoint => stand.position;

    private void Awake() => Run(false);
    public void Run(bool on) { if (water != null) water.SetActive(on); }
}
