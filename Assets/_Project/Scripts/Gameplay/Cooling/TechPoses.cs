using System.Collections.Generic;
using UnityEngine;

/// <summary>The body of a refrigeration tech (2026-12-25): climbing, kneeling at the unit, hitting it, on the phone. Set after the Animator on every body
/// they have, like <see cref="GuardPoses"/>: there are no clips for these.</summary>
[DefaultExecutionOrder(1004)]
public class TechPoses : MonoBehaviour
{
    public enum Act { None, Climb, Kneel, Inspect, Bang, Kick, Phone, Puzzled, Laugh, Rummage }

    /// <summary>How far up the ladder, in metres, and how far apart its rungs are there.</summary>
    public float Climbed, Rung = 0.42f;
    /// <summary>In the right hand (wrench or phone), and carried in the left (the toolbox).</summary>
    public Transform Tool, Box;

    Act _act; float _t; Animator _seen;
    readonly List<Animator> _bodies = new(); readonly List<AnimatorCullingMode> _culling = new();
    struct Pose { public Vector3 r, l, rf, lf; public float wr, wl, feet, bend, nod, turn, drop; }
    Pose _now; Vector3 _head = new(0f, 1.6f, 0.05f);

    public static TechPoses For(Component c) => c.TryGetComponent(out TechPoses p) ? p : c.gameObject.AddComponent<TechPoses>();
    public Act Now => _act;
    public void Do(Act act) { if (_act == act && enabled) return; _act = act; _t = 0f; enabled = true; if (_seen == null) FindBodies(); }

    public void Off()
    {
        _act = Act.None; _now = default; Tool = Box = null; _seen = null;
        for (int i = 0; i < _bodies.Count; i++) if (_bodies[i] != null) _bodies[i].cullingMode = _culling[i];
        _bodies.Clear(); _culling.Clear(); enabled = false;
    }

    void FindBodies()
    {
        for (int i = 0; i < _bodies.Count; i++) if (_bodies[i] != null) _bodies[i].cullingMode = _culling[i];
        _bodies.Clear(); _culling.Clear(); _seen = null;
        foreach (var a in GetComponentsInChildren<Animator>())
        {
            if (!a.isHuman) continue;
            _bodies.Add(a); _culling.Add(a.cullingMode); a.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            foreach (var s in a.GetComponentsInChildren<SkinnedMeshRenderer>()) if (s.enabled) { _seen = a; break; }
        }
    }

    static float Ease(float x) { x = Mathf.Clamp01(x); return x * x * (3f - 2f * x); }

    /// <summary>The height of a hand or foot that holds on for half a stride and goes up two rungs in the other half.</summary>
    float Hold(float off, float at)
    {
        float stride = Rung * 2f, p = Climbed / stride + off, n = Mathf.Floor(p), f = p - n;
        return at + (n + Ease((f - 0.5f) * 2f) - p) * stride + stride * 0.5f;
    }

    Pose Want()
    {
        var p = new Pose(); float t = _t;
        void R(float x, float y, float z) { p.r = new Vector3(x, y, z); p.wr = 1f; }
        void L(float x, float y, float z) { p.l = new Vector3(x, y, z); p.wl = 1f; }
        void Feet(Vector3 r, Vector3 l) { p.rf = r; p.lf = l; p.feet = 1f; }
        switch (_act)
        {
            case Act.Climb:
                R(0.20f, Hold(0.5f, 1.42f), 0.40f); L(-0.20f, Hold(0f, 1.42f), 0.40f);
                Feet(new Vector3(0.13f, Hold(0f, 0.12f), 0.30f), new Vector3(-0.13f, Hold(0.5f, 0.12f), 0.30f));
                p.nod = -14f; p.drop = 0.06f; break;
            case Act.Kneel:
                R(0.13f + Mathf.Sin(t * 6f) * 0.05f, 0.80f + Mathf.Cos(t * 6f) * 0.05f, 0.50f); L(-0.17f, 0.66f, 0.46f);
                Feet(new Vector3(0.12f, 0.12f, -0.36f), new Vector3(-0.15f, 0.10f, 0.30f)); p.drop = 0.44f; p.bend = 14f; p.nod = 12f + Mathf.Sin(t * 1.3f) * 6f; break;
            case Act.Rummage:
                R(0.12f + Mathf.Sin(t * 9f) * 0.09f, 0.30f + Mathf.Abs(Mathf.Sin(t * 5f)) * 0.08f, 0.46f); L(-0.12f - Mathf.Cos(t * 8f) * 0.08f, 0.32f, 0.46f);
                Feet(new Vector3(0.12f, 0.12f, -0.36f), new Vector3(-0.15f, 0.10f, 0.30f)); p.drop = 0.46f; p.bend = 40f; p.nod = 12f; break;
            case Act.Inspect:
                R(0.26f, 0.94f, 0.02f); p.l = _head + new Vector3(-0.05f, -0.14f, 0.14f); p.wl = 1f;                          // hand on the chin
                p.bend = 26f + Mathf.Sin(t * 1.2f) * 8f; p.turn = Mathf.Sin(t * 1.7f) * 24f; p.nod = 4f; break;
            case Act.Bang:
                float a = Mathf.Repeat(t * 2.4f, 2f); float up = Mathf.Abs(Mathf.Sin(a * Mathf.PI));
                if (a < 1f) { R(0.16f, 1.18f + up * 0.55f, 0.55f - up * 0.25f); L(-0.18f, 1.16f, 0.46f); } else { L(-0.16f, 1.18f + up * 0.55f, 0.55f - up * 0.25f); R(0.18f, 1.16f, 0.46f); }
                p.bend = 14f - up * 14f; p.nod = 8f; break;
            case Act.Kick:
                float k = Mathf.Repeat(t, 1.3f), kick = Mathf.Sin(Mathf.Clamp01(k / 0.45f) * Mathf.PI);
                R(0.38f, 1.12f, -0.12f); L(-0.38f, 1.16f, 0.16f); Feet(new Vector3(0.10f, 0.10f + kick * 0.38f, 0.02f + kick * 0.58f), new Vector3(-0.10f, 0.10f, 0f));
                p.bend = -10f * kick; p.nod = 12f; break;
            case Act.Phone:
                p.r = _head + new Vector3(0.12f, -0.03f, 0.03f); p.wr = 1f;
                if (Mathf.Repeat(t, 5f) > 3f) L(-0.34f, 1.22f + Mathf.Sin(t * 7f) * 0.09f, 0.34f); else L(-0.25f, 0.98f, -0.02f);
                p.nod = Mathf.Sin(t * 2.1f) * 5f; p.turn = Mathf.Sin(t * 0.8f) * 18f; break;
            case Act.Puzzled:
                p.r = _head + new Vector3(0.07f, 0.12f + Mathf.Sin(t * 8f) * 0.02f, 0.02f); p.wr = 1f; L(-0.25f, 0.98f, -0.02f); p.nod = -28f; p.turn = Mathf.Sin(t * 1.1f) * 34f; break;
            case Act.Laugh:
                R(0.13f, 1.05f, 0.24f); L(-0.13f, 1.05f, 0.24f); p.bend = 16f + Mathf.Sin(t * 13f) * 6f; p.nod = -14f; p.drop = 0.04f; break;
        }
        return p;
    }

    void LateUpdate()
    {
        float dt = Time.deltaTime; _t += dt;
        if (_seen == null || !_seen.isActiveAndEnabled) { FindBodies(); if (_seen == null) return; }
        var w = Want();
        float k = dt <= 0f ? 0f : 1f - Mathf.Exp(-(_act is Act.Climb or Act.Bang or Act.Kick ? 30f : 9f) * dt), s = dt * 4f;
        if (_now.wr <= 0.01f) _now.r = w.r; if (_now.wl <= 0.01f) _now.l = w.l; if (_now.feet <= 0.01f) { _now.rf = w.rf; _now.lf = w.lf; }
        if (w.wr > 0f) _now.r = Vector3.Lerp(_now.r, w.r, k);
        if (w.wl > 0f) _now.l = Vector3.Lerp(_now.l, w.l, k);
        if (w.feet > 0f) { _now.rf = Vector3.Lerp(_now.rf, w.rf, k); _now.lf = Vector3.Lerp(_now.lf, w.lf, k); }
        _now.wr = Mathf.MoveTowards(_now.wr, w.wr, s); _now.wl = Mathf.MoveTowards(_now.wl, w.wl, s); _now.feet = Mathf.MoveTowards(_now.feet, w.feet, s);
        _now.bend = Mathf.Lerp(_now.bend, w.bend, k); _now.nod = Mathf.Lerp(_now.nod, w.nod, k); _now.turn = Mathf.Lerp(_now.turn, w.turn, k); _now.drop = Mathf.Lerp(_now.drop, w.drop, k);

        foreach (var a in _bodies) if (a != null && a.isActiveAndEnabled) Body(a);
        var head = _seen.GetBoneTransform(HumanBodyBones.Head);
        if (head != null) _head = transform.InverseTransformPoint(head.position);
        foreach (var a in _bodies) if (a != null && a.isActiveAndEnabled) { Arm(a, true, _now.r, _now.wr); Arm(a, false, _now.l, _now.wl); }
        if (Tool != null) Tool.SetPositionAndRotation(GuardPoses.Palm(_seen, true), transform.rotation * (_act == Act.Phone ? Quaternion.Euler(18f, 0f, 0f) : Quaternion.Euler(50f, 0f, 0f)));
        if (Box != null) Box.SetPositionAndRotation(GuardPoses.Palm(_seen, false) - transform.up * 0.30f, transform.rotation * Quaternion.Euler(0f, 90f, 0f));
    }

    void Body(Animator a)
    {
        Transform hips = a.GetBoneTransform(HumanBodyBones.Hips), spine = a.GetBoneTransform(HumanBodyBones.Spine), head = a.GetBoneTransform(HumanBodyBones.Head);
        Transform rf = a.GetBoneTransform(HumanBodyBones.RightFoot), lf = a.GetBoneTransform(HumanBodyBones.LeftFoot);
        if (hips == null || spine == null || head == null || rf == null || lf == null) return;
        Vector3 rAt = rf.position, lAt = lf.position; Quaternion rTurn = rf.rotation, lTurn = lf.rotation;
        if (_now.feet > 0.01f || _now.drop > 0.005f)
        {
            float f = Ease(_now.feet);
            hips.position += Vector3.down * _now.drop;
            Leg(a, true, rf, Vector3.Lerp(rAt, transform.TransformPoint(_now.rf), f), rTurn); Leg(a, false, lf, Vector3.Lerp(lAt, transform.TransformPoint(_now.lf), f), lTurn);
        }
        if (Mathf.Abs(_now.bend) > 0.05f) spine.rotation = Quaternion.AngleAxis(_now.bend, transform.right) * spine.rotation;
        head.rotation = Quaternion.AngleAxis(_now.turn, Vector3.up) * Quaternion.AngleAxis(_now.nod, transform.right) * head.rotation;
    }

    void Leg(Animator a, bool right, Transform foot, Vector3 to, Quaternion turn)
    {
        var u = a.GetBoneTransform(right ? HumanBodyBones.RightUpperLeg : HumanBodyBones.LeftUpperLeg); var l = a.GetBoneTransform(right ? HumanBodyBones.RightLowerLeg : HumanBodyBones.LeftLowerLeg);
        if (u == null || l == null) return;
        bool knee = right && _act is Act.Kneel or Act.Rummage && right;
        BreakActivity.SolveTwoBone(u, l, foot, to, knee ? transform.forward - transform.up * 0.5f : transform.forward + transform.up * 0.4f);
        foot.rotation = knee ? Quaternion.AngleAxis(60f, transform.right) * turn : turn;
    }

    void Arm(Animator a, bool right, Vector3 to, float w)
    {
        if (w <= 0.001f) return;
        var u = a.GetBoneTransform(right ? HumanBodyBones.RightUpperArm : HumanBodyBones.LeftUpperArm); var l = a.GetBoneTransform(right ? HumanBodyBones.RightLowerArm : HumanBodyBones.LeftLowerArm);
        var h = a.GetBoneTransform(right ? HumanBodyBones.RightHand : HumanBodyBones.LeftHand);
        if (u == null || l == null || h == null) return;
        Quaternion u0 = u.rotation, l0 = l.rotation; float side = right ? 1f : -1f;
        BreakActivity.SolveTwoBone(u, l, h, transform.TransformPoint(to), transform.right * (0.8f * side) - Vector3.up * (to.y > _head.y - 0.2f ? 0.2f : 0.8f));
        w = Ease(w); u.rotation = Quaternion.Slerp(u0, u.rotation, w); l.rotation = Quaternion.Slerp(l0, l.rotation, w);
    }
}
