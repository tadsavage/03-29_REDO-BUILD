using System.Collections.Generic;
using UnityEngine;

/// <summary>Both hands on a mop or a plunger, or polishing a pair of shoes (2026-12-24): no clip for any of these, so the arms are set after the
/// Animator, on every body the person has (the hidden one too).</summary>
[DefaultExecutionOrder(1002)]
public class ToolHands : MonoBehaviour
{
    private enum Job { None, Carry, Mop, Plunge, Rub, Wash, Push, Wrench, Spray, Film, Hose, Sweep, Stoop, Haul }
    private Job _job;
    private Transform _tool, _rub;
    private readonly List<Animator> _bodies = new();
    private float _w, _t;
    private Vector3 _hi, _lo;               // where the upper and lower hand go, in this object's space

    public static ToolHands For(Component c) => c.TryGetComponent(out ToolHands h) ? h : c.gameObject.AddComponent<ToolHands>();

    public void Carry(Transform tool) => Begin(Job.Carry, tool);
    public void Mop(Transform mop) => Begin(Job.Mop, mop);
    /// <summary>Walking behind a cart, both hands on its handle.</summary>
    public void Push(Transform cart) => Begin(Job.Push, cart);
    /// <summary>Turning a bolt in front of them, the other hand holding on.</summary>
    public void Wrench(Transform wrench) => Begin(Job.Wrench, wrench);
    public void Plunge(Transform plunger) => Begin(Job.Plunge, plunger);
    public void Rub(Transform shoes) { if (_rub == shoes && _job == (shoes != null ? Job.Rub : Job.None)) return; _rub = shoes; Begin(shoes != null ? Job.Rub : Job.None, null); }
    /// <summary>A fire extinguisher under the left arm, the nozzle held out in the right hand.</summary>
    public void Spray(Transform extinguisher) => Begin(Job.Spray, extinguisher);
    /// <summary>A fire hose: both hands on the nozzle, leaning into it.</summary>
    public void Hose(Transform nozzle) => Begin(Job.Hose, nozzle);
    /// <summary>Holding a phone up with both hands.</summary>
    public void Film(Transform phone) => Begin(Job.Film, phone);
    /// <summary>Hands under the running tap.</summary>
    public void Wash(Transform tap) { _rub = tap; Begin(Job.Wash, null); }
    public void Sweep(Transform broom) => Begin(Job.Sweep, broom);
    /// <summary>Bent down, both hands near the floor.</summary>
    public void Stoop() => Begin(Job.Stoop, null);
    /// <summary>A bag hanging from the right hand, or boards under the arm.</summary>
    public void Haul(Transform load, bool underArm) { _under = underArm; Begin(Job.Haul, load); }
    private bool _under;
    public void Done() => Begin(Job.None, null);

    private void Begin(Job job, Transform tool)
    {
        _job = job; _tool = tool; enabled = true;
        _bodies.Clear();                    // an avatar may have been rebuilt since last time
        foreach (var a in GetComponentsInChildren<Animator>(true)) if (a.isHuman) _bodies.Add(a);
    }

    private void LateUpdate()
    {
        float dt = Time.deltaTime;
        _t += dt;
        _w = Mathf.MoveTowards(_w, _job == Job.None ? 0f : 1f, dt * 3f);
        if (_w <= 0f) { if (_job == Job.None) enabled = false; return; }

        Vector3 foot = default, top = default;     // the tool's two ends, in this object's space
        switch (_job)
        {
            case Job.Carry: foot = new Vector3(0.10f, 0.45f, 0.38f); top = new Vector3(0.26f, 1.85f, 0.20f); break;
            case Job.Mop:
                float sweep = Mathf.Sin(_t * 3.4f), push = Mathf.Cos(_t * 6.8f);
                foot = new Vector3(sweep * 0.34f, 0.03f, 0.85f + push * 0.10f); top = new Vector3(0.10f + sweep * 0.06f, 1.38f, 0.16f); break;
            case Job.Sweep:
                float s0 = Mathf.Sin(_t * 4.4f);
                foot = new Vector3(s0 * 0.30f, 0.02f, 0.80f); top = new Vector3(0.14f + s0 * 0.05f, 1.36f, 0.14f); break;
            case Job.Plunge:
                float pump = Mathf.Abs(Mathf.Sin(_t * 5f));
                foot = new Vector3(0f, 0.42f + 0.13f * pump, 0.62f); top = new Vector3(0f, 0.95f + 0.13f * pump, 0.52f); break;
        }
        if (_job is Job.Rub or Job.Wash)
        {
            if (_rub == null) { Begin(Job.None, null); return; }
            bool wash = _job == Job.Wash;
            var at = transform.InverseTransformPoint(_rub.position);
            float s = Mathf.Sin(_t * 11f) * (wash ? 0.05f : 0.12f), apart = wash ? 0.05f : 0.12f;
            _hi = at + new Vector3(apart, 0.03f, s); _lo = at + new Vector3(-apart, 0.03f, -s);
        }
        else if (_job == Job.Push)
        {
            _hi = new Vector3(0.20f, 0.98f, 0.40f); _lo = new Vector3(-0.20f, 0.98f, 0.40f);
            if (_tool != null) _tool.SetPositionAndRotation(transform.TransformPoint(new Vector3(0f, 0f, 0.78f)), transform.rotation);
        }
        else if (_job == Job.Wrench)
        {
            // a slow pull and a quick click back, now and then a rest
            float turn = Mathf.PingPong(_t * 1.1f, 1f); turn *= turn;
            var bolt = new Vector3(0.02f, 0.92f, 0.62f); var grip = bolt + Quaternion.Euler(0f, 0f, Mathf.Lerp(20f, -75f, turn)) * new Vector3(0f, 0.30f, -0.06f);
            _hi = grip; _lo = new Vector3(-0.24f, 0.98f, 0.52f);
            if (_tool != null) _tool.SetPositionAndRotation(transform.TransformPoint(bolt), Quaternion.FromToRotation(Vector3.up, transform.TransformDirection(grip - bolt)));
        }
        else if (_job == Job.Spray)
        {
            float shake = Mathf.Sin(_t * 23f) * 0.008f;
            _hi = new Vector3(0.12f + Mathf.Sin(_t * 2.3f) * 0.05f, 1.08f + shake, 0.62f); _lo = new Vector3(-0.16f, 0.98f + shake, 0.34f);
            if (_tool != null) _tool.SetPositionAndRotation(transform.TransformPoint(new Vector3(-0.17f, 0.82f, 0.36f)), transform.rotation * Quaternion.Euler(14f, 0f, 6f));
        }
        else if (_job == Job.Hose)
        {
            float kick = Mathf.Sin(_t * 19f) * 0.01f;
            _hi = new Vector3(0.08f, 1.12f + kick, 0.56f); _lo = new Vector3(-0.02f, 1.03f + kick, 0.36f);
            if (_tool != null) _tool.SetPositionAndRotation(transform.TransformPoint(new Vector3(0.05f, 1.12f + kick, 0.56f)), transform.rotation * Quaternion.Euler(-8f, 0f, 0f));
        }
        else if (_job == Job.Film)
        {
            var at = new Vector3(0f, 1.60f + Mathf.Sin(_t * 1.7f) * 0.015f, 0.46f);
            _hi = at + new Vector3(0.12f, -0.02f, 0f); _lo = at + new Vector3(-0.12f, -0.02f, 0f);
            if (_tool != null) _tool.SetPositionAndRotation(transform.TransformPoint(at), transform.rotation);
        }
        else if (_job == Job.Stoop) { _hi = new Vector3(0.14f, 0.22f, 0.55f); _lo = new Vector3(-0.14f, 0.22f, 0.55f); }
        else if (_job == Job.Haul)
        {
            _hi = _under ? new Vector3(0.30f, 0.92f, 0.16f) : new Vector3(0.34f, 0.78f, 0.06f);
            if (_tool != null) _tool.SetPositionAndRotation(transform.TransformPoint(_hi), transform.rotation * Quaternion.Euler(0f, _under ? 90f : 0f, 0f));
        }
        else if (_job != Job.None)
        {
            bool carry = _job == Job.Carry;
            _hi = Vector3.Lerp(foot, top, carry ? 0.55f : 0.93f); _lo = Vector3.Lerp(foot, top, carry ? 0.32f : _job == Job.Plunge ? 0.7f : 0.66f);
            if (_tool != null)
                _tool.SetPositionAndRotation(transform.TransformPoint(foot), Quaternion.FromToRotation(Vector3.up, transform.TransformDirection(top - foot)));
        }
        foreach (var a in _bodies)
        {
            if (a == null || !a.isActiveAndEnabled) continue;
            float bow = _job == Job.Rub ? 20f : _job == Job.Plunge ? 28f : _job is Job.Mop or Job.Sweep ? 10f : _job == Job.Wrench ? 16f : _job == Job.Stoop ? 48f : 0f;
            var spine = bow > 0f ? a.GetBoneTransform(HumanBodyBones.Spine) : null;
            if (spine != null) spine.rotation = Quaternion.AngleAxis(bow * _w, transform.right) * spine.rotation;
            Arm(a, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, _hi, 1f);
            if (_job == Job.Haul) continue;   // the other arm swings
            Arm(a, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, _lo, -1f);
        }
    }

    private void Arm(Animator a, HumanBodyBones ub, HumanBodyBones lb, HumanBodyBones hb, Vector3 to, float side)
    {
        var u = a.GetBoneTransform(ub); var l = a.GetBoneTransform(lb); var h = a.GetBoneTransform(hb);
        if (u == null || l == null || h == null) return;
        Quaternion u0 = u.rotation, l0 = l.rotation;
        BreakActivity.SolveTwoBone(u, l, h, transform.TransformPoint(to) - transform.forward * 0.06f, transform.right * (0.7f * side) - Vector3.up);
        u.rotation = Quaternion.Slerp(u0, u.rotation, _w); l.rotation = Quaternion.Slerp(l0, l.rotation, _w);
    }
}
