using UnityEngine;

/// <summary>The vending company's van: turning wheels, who drives it and the hand truck they bring (2026-12-24). Driving is
/// <see cref="EmployeeCar.EmergencyRun"/>, the visit is <see cref="VendingDelivery"/>. Prefab: Tools > Vending > Build Van.</summary>
public class VendingVan : MonoBehaviour
{
    public Transform[] wheels;
    public float wheelRadius = 0.383f;
    public GameObject vendor, trolley;
    private EmployeeCar _car;

    public Vector3 BackDoors => transform.position - transform.forward * 2.6f;

    private void Awake() => _car = GetComponent<EmployeeCar>();

    private void Update()
    {
        if (_car == null || wheels == null || _car.Speed <= 0.01f) return;
        float deg = _car.Speed * Time.deltaTime / Mathf.Max(0.05f, wheelRadius) * Mathf.Rad2Deg;
        foreach (var w in wheels) if (w != null) w.Rotate(transform.right, deg, Space.World);
    }
}

/// <summary>The vendor's hands: both on the hand truck, or one putting something on a shelf.</summary>
[DefaultExecutionOrder(1000)]
public class VendorHands : MonoBehaviour
{
    public Transform grip;          // the bar of the hand truck; null = hands free
    public Vector3? reach;          // right hand goes here
    private Animator _a;
    private float _wl, _wr;
    private Vector3 _l, _r;

    private void Awake() => _a = GetComponentInChildren<Animator>();

    private void LateUpdate()
    {
        if (_a == null || !_a.isHuman) return;
        float dt = Time.deltaTime;
        if (reach.HasValue) _r = _wr <= 0f ? reach.Value : Vector3.Lerp(_r, reach.Value, 1f - Mathf.Exp(-10f * dt));
        else if (grip != null) _r = grip.position + transform.right * 0.16f;
        if (grip != null) _l = grip.position - transform.right * 0.16f;
        _wr = Mathf.MoveTowards(_wr, reach.HasValue || grip != null ? 1f : 0f, dt * 4f);
        _wl = Mathf.MoveTowards(_wl, grip != null ? 1f : 0f, dt * 4f);
        Arm(HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, _r, _wr, 1f);
        Arm(HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, _l, _wl, -1f);
    }

    private void Arm(HumanBodyBones ub, HumanBodyBones lb, HumanBodyBones hb, Vector3 target, float w, float side)
    {
        if (w <= 0f) return;
        var u = _a.GetBoneTransform(ub); var l = _a.GetBoneTransform(lb); var h = _a.GetBoneTransform(hb);
        if (u == null || l == null || h == null) return;
        Quaternion u0 = u.rotation, l0 = l.rotation;
        BreakActivity.SolveTwoBone(u, l, h, target - transform.forward * 0.08f, transform.right * (0.6f * side) - Vector3.up);
        Quaternion u1 = u.rotation, l1 = l.rotation;
        u.rotation = Quaternion.Slerp(u0, u1, w); l.rotation = Quaternion.Slerp(l0, l1, w);
    }
}
