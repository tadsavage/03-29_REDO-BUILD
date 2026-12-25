using System.Collections.Generic;
using UnityEngine;

/// <summary>The body of a guard on patrol (2026-12-25): arms, legs and back set after the Animator, on every body they have, and whatever they hold put into the
/// hand. There are no clips for a radar gun, a salute or a cartoon sneak, so these are poses with a clock. <see cref="SecurityGuardPatrol"/> says which.</summary>
[DefaultExecutionOrder(1003)]
public class GuardPoses : MonoBehaviour
{
    public enum Act { None, Radar, Salute, Write, Magnify, Sneak, Sniff, Smoke, Stomp, Halt, Carry, Nightstick }

    /// <summary>From twirl to tucked away again.</summary>
    public const float NightstickSeconds = 9.6f;

    /// <summary>Standing still on one leg in the middle of a sneak.</summary>
    public bool Frozen;
    /// <summary>In the right hand, in the left hand, and on the belt.</summary>
    public Transform Right, Left, Belt;

    private Act _act;
    private float _t, _phase, _look;
    private int _cue;
    private Vector3 _was;
    private readonly List<Animator> _bodies = new();
    private readonly List<AnimatorCullingMode> _culling = new();
    private Animator _seen;

    // what the body is asked for, and where it is now
    private struct Pose { public Vector3 r, l; public float wr, wl, bend, nod, turn, drop; }
    private Pose _now;
    private Vector3 _head = new(0f, 1.6f, 0.05f);     // the head after bending, in this object's space

    public static GuardPoses For(Component c) => c.TryGetComponent(out GuardPoses p) ? p : c.gameObject.AddComponent<GuardPoses>();

    public Act Now => _act;

    public void Do(Act act)
    {
        _act = act; _t = 0f; _cue = 0; Frozen = false; _was = transform.position; enabled = true;
        if (_bodies.Count == 0 || _seen == null) FindBodies();
    }

    /// <summary>Back to the Animator at once; whoever made the props takes them away.</summary>
    public void Off()
    {
        _act = Act.None; _now = default; Right = Left = Belt = null; Frozen = false;
        for (int i = 0; i < _bodies.Count; i++) if (_bodies[i] != null) _bodies[i].cullingMode = _culling[i];
        _bodies.Clear(); _culling.Clear(); _seen = null; enabled = false;
    }

    private void FindBodies()
    {
        for (int i = 0; i < _bodies.Count; i++) if (_bodies[i] != null) _bodies[i].cullingMode = _culling[i];
        _bodies.Clear(); _culling.Clear(); _seen = null;
        foreach (var a in GetComponentsInChildren<Animator>())
        {
            if (!a.isHuman) continue;
            _bodies.Add(a); _culling.Add(a.cullingMode);
            a.cullingMode = AnimatorCullingMode.AlwaysAnimate;      // bending adds to what the Animator wrote: off screen it has to go on writing
            foreach (var s in a.GetComponentsInChildren<SkinnedMeshRenderer>()) if (s.enabled) { _seen = a; break; }   // the avatar comes after the hidden body
        }
    }

    private static float Ease(float x) { x = Mathf.Clamp01(x); return x * x * (3f - 2f * x); }
    private static float Between(float t, float from, float to) => Mathf.Clamp01((t - from) / (to - from));

    private Pose Want()
    {
        var p = new Pose();
        float t = _t;
        void R(float x, float y, float z) { p.r = new Vector3(x, y, z); p.wr = 1f; }
        void L(float x, float y, float z) { p.l = new Vector3(x, y, z); p.wl = 1f; }
        void RHead(float x, float y, float z) => R(_head.x + x, _head.y + y, _head.z + z);
        switch (_act)
        {
            case Act.Radar:
                R(0.10f, 1.36f, 0.46f); L(0.00f, 1.29f, 0.42f); p.bend = 9f; p.nod = 8f; p.drop = 0.09f; break;
            case Act.Salute:
                float s = Ease(t / 0.25f);
                RHead(Mathf.Lerp(0.35f, 0.13f, s), Mathf.Lerp(-0.4f, 0.07f, s), 0.12f); L(-0.24f, 0.80f, 0.02f); p.bend = -7f; p.nod = -5f; break;
            case Act.Write:
                bool up = t % 3.2f > 2.3f;                                          // looks up, looks down, writes on
                float line = up ? 0f : Mathf.Sin(t * 17f) * 0.022f, row = Mathf.Repeat(t * 0.03f, 0.08f);
                L(-0.07f, 1.13f, 0.30f); R(0.05f + line, 1.21f, 0.37f - row * 0.6f); p.nod = up ? -4f : 24f; p.bend = 5f; break;
            case Act.Magnify:
                RHead(0.03f + Mathf.Sin(t * 1.7f) * 0.05f, -0.16f + Mathf.Sin(t * 2.3f) * 0.03f, 0.30f + Mathf.Sin(t * 1.1f) * 0.04f);
                L(-0.24f, 0.98f, -0.02f); p.bend = 34f + Mathf.Sin(t * 1.3f) * 5f; p.nod = -16f; p.turn = Mathf.Sin(t * 1.7f) * 9f; p.drop = 0.10f; break;
            case Act.Sneak:
                float bob = Mathf.Sin(_phase * 2f) * 0.03f;
                R(0.30f, 1.24f + bob, 0.40f); L(-0.27f, 1.18f - bob, 0.44f); p.bend = 27f; p.nod = -20f; p.drop = 0.17f - Mathf.Abs(Mathf.Sin(_phase)) * 0.05f;
                p.turn = Frozen ? Mathf.Sign(Mathf.Sin(t * 5.5f)) * 52f : Mathf.Sin(t * 1.6f) * 14f; break;
            case Act.Sniff:
                R(0.24f, 0.98f, -0.02f); L(-0.24f, 0.98f, -0.02f); p.bend = 30f + Mathf.Sin(t * 0.9f) * 6f; p.turn = Mathf.Sin(t * 1.4f) * 38f;
                p.nod = -12f - Mathf.Max(0f, Mathf.Sin(t * 19f)) * 7f; p.drop = 0.06f; break;
            case Act.Smoke:
                float c = Mathf.Repeat(t, 5f);                                      // a drag, then down with it, looking out for somebody
                if (c < 1.9f) { RHead(0.05f, -0.10f, 0.15f); p.nod = -4f; } else R(0.25f, 0.96f, 0.16f);
                p.turn = c > 2.2f ? Mathf.Sign(Mathf.Sin(t * 2.1f)) * 45f : 0f; p.bend = 6f; break;
            case Act.Stomp:
                R(0.38f, 1.02f, 0.05f); L(-0.38f, 1.02f, 0.05f); p.nod = 26f; p.bend = 4f; break;
            case Act.Halt:
                R(0.12f, 1.44f, 0.56f); L(-0.24f, 0.98f, -0.02f); p.bend = -3f; break;
            case Act.Carry:
                R(0.10f, 1.10f, 0.36f); L(-0.10f, 1.08f, 0.36f); p.bend = -5f; p.nod = -8f; break;
            case Act.Nightstick:
                if (t < T1) { R(0.32f, 1.05f, 0.28f); L(-0.24f, 0.98f, -0.02f); p.bend = -4f; p.nod = -4f; }                       // look at me
                else if (t < T2) { R(0.22f, 1.42f, 0.36f); L(-0.18f, 1.25f, 0.36f); p.nod = -34f; p.bend = -8f; }                  // oh no
                else if (t < T3) { var b = StickAt(t); R(Mathf.Max(b.x, 0.02f) + 0.04f, b.y < 1.2f ? b.y : 1.08f, 0.40f); L(Mathf.Min(b.x, -0.02f) - 0.04f, b.y < 1.2f ? b.y : 1.08f, 0.40f); p.nod = 6f; p.drop = 0.10f + Mathf.Abs(Mathf.Sin(t * 9f)) * 0.06f; p.bend = 10f; }
                else if (t < T4) { R(0.20f, 0.95f, 0.42f); L(-0.20f, 0.95f, 0.42f); p.nod = 30f; p.bend = 12f; }                   // clatter
                else if (t < T5) { R(0.26f, 0.85f, 0.05f); L(-0.26f, 0.85f, 0.05f); p.turn = Mathf.Sign(Mathf.Sin((t - T4) * 7f)) * 58f; }   // nobody saw that
                else if (t < T6) { R(0.16f, 0.16f, 0.46f); L(0.02f, 0.16f, 0.46f); p.drop = 0.46f; p.bend = 44f; p.nod = -8f; }
                else { R(0.16f, 1.02f, 0.20f); L(-0.24f, 0.98f, -0.02f); p.bend = -6f; p.nod = -10f; }                            // meant to do that
                break;
        }
        return p;
    }

    // the nightstick's journey: twirl, up, juggle, floor, look round, pick up, away
    private const float T1 = 2.6f, T2 = 3.5f, T3 = 5.9f, T4 = 6.6f, T5 = 7.5f, T6 = 8.6f;

    private static Vector3 StickAt(float t)
    {
        if (t < T2) { float u = Between(t, T1, T2); return new Vector3(Mathf.Lerp(0.32f, 0.16f, u), 1.05f + 4f * 0.95f * u * (1f - u) + 0.05f * u, 0.42f); }
        if (t < T3)
        {
            float u = (t - T2) / (T3 - T2) * 5f; int hop = Mathf.Min(4, (int)u); u -= hop;
            float a = (hop % 2 == 0 ? 0.16f : -0.16f) * (1f + hop * 0.12f);
            return new Vector3(Mathf.Lerp(a, -a, u), 1.08f + 4f * (0.34f - hop * 0.03f) * u * (1f - u), 0.42f);
        }
        float f = Between(t, T3, T3 + 0.4f), roll = Between(t, T3 + 0.4f, T4);
        return new Vector3(Mathf.Lerp(-0.2f, 0.05f, f) + roll * 0.04f, Mathf.Lerp(1.08f, 0.035f, f * f) + 0.10f * Mathf.Sin(roll * Mathf.PI) * (1f - roll), Mathf.Lerp(0.42f, 0.55f, f));
    }

    private void Cue(int n, float at, string sound) { if (_cue == n && _t >= at) { _cue++; GuardProps.Sound(sound, transform.position); } }

    private void LateUpdate()
    {
        float dt = Time.deltaTime;
        _t += dt;
        if (_seen == null || !_seen.isActiveAndEnabled) { FindBodies(); if (_seen == null) return; }       // the avatar was rebuilt
        if (_act == Act.Sneak)
        {
            float moved = Vector3.ProjectOnPlane(transform.position - _was, Vector3.up).magnitude;
            if (Frozen) _phase = Mathf.MoveTowards(_phase, (Mathf.Floor(_phase / (Mathf.PI * 2f)) + 0.75f) * Mathf.PI * 2f, dt * 6f);   // one foot in the air
            else _phase += Mathf.Min(moved, 0.5f) / 0.52f * Mathf.PI;
        }
        _was = transform.position;

        var want = Want();
        float k = dt <= 0f ? 0f : 1f - Mathf.Exp(-(_act == Act.Nightstick ? 22f : 10f) * dt), w = dt * 5f;
        if (_now.wr <= 0.01f) _now.r = want.r; if (_now.wl <= 0.01f) _now.l = want.l;
        if (want.wr > 0f) _now.r = Vector3.Lerp(_now.r, want.r, k);
        if (want.wl > 0f) _now.l = Vector3.Lerp(_now.l, want.l, k);
        _now.wr = Mathf.MoveTowards(_now.wr, want.wr, w); _now.wl = Mathf.MoveTowards(_now.wl, want.wl, w);
        _now.bend = Mathf.Lerp(_now.bend, want.bend, k); _now.nod = Mathf.Lerp(_now.nod, want.nod, k); _now.drop = Mathf.Lerp(_now.drop, want.drop, k);
        _now.turn = Mathf.Lerp(_now.turn, want.turn, k);

        foreach (var a in _bodies) if (a != null && a.isActiveAndEnabled) Body(a);
        var head = _seen.GetBoneTransform(HumanBodyBones.Head);
        if (head != null) _head = transform.InverseTransformPoint(head.position);
        foreach (var a in _bodies)
        {
            if (a == null || !a.isActiveAndEnabled) continue;
            Arm(a, true, _now.r, _now.wr); Arm(a, false, _now.l, _now.wl);
        }
        Hold();
        if (_act == Act.Smoke && Mathf.Repeat(_t, 5f) >= 2.4f && _cue <= (int)(_t / 5f))
        {
            _cue = (int)(_t / 5f) + 1;
            BreakProps.Puff(transform.TransformPoint(_head + new Vector3(0f, 0.02f, 0.30f)), transform.forward, 5);
        }
    }

    private void Body(Animator a)
    {
        Transform hips = a.GetBoneTransform(HumanBodyBones.Hips), spine = a.GetBoneTransform(HumanBodyBones.Spine), head = a.GetBoneTransform(HumanBodyBones.Head);
        Transform rf = a.GetBoneTransform(HumanBodyBones.RightFoot), lf = a.GetBoneTransform(HumanBodyBones.LeftFoot);
        if (hips == null || spine == null || head == null || rf == null || lf == null) return;
        Vector3 rAt = rf.position, lAt = lf.position; Quaternion rTurn = rf.rotation, lTurn = lf.rotation;
        Vector3 right = transform.right;
        bool legs = _now.drop > 0.005f || _act is Act.Sneak or Act.Stomp;
        if (legs) hips.position += Vector3.down * _now.drop;
        if (_act == Act.Sneak) { rAt = Foot(0f, 0.12f); lAt = Foot(Mathf.PI, -0.12f); rTurn = lTurn = Quaternion.identity; }
        if (_act == Act.Stomp) rAt = transform.TransformPoint(new Vector3(0.10f + Mathf.Sin(_t * 9f) * 0.02f, 0.10f + Mathf.Abs(Mathf.Sin(_t * 7f)) * 0.20f, 0.24f));
        if (legs) { Leg(a, true, rf, rAt, rTurn); Leg(a, false, lf, lAt, lTurn); }
        if (Mathf.Abs(_now.bend) > 0.05f) spine.rotation = Quaternion.AngleAxis(_now.bend, right) * spine.rotation;
        head.rotation = Quaternion.AngleAxis(_now.turn, Vector3.up) * Quaternion.AngleAxis(_now.nod, right) * head.rotation;
    }

    /// <summary>A cartoon step: the foot stays where it is while the body goes over it, then comes round high.</summary>
    private Vector3 Foot(float off, float side)
    {
        float p = _phase + off;
        return transform.TransformPoint(new Vector3(side, 0.10f + Mathf.Max(0f, -Mathf.Sin(p)) * 0.34f, Mathf.Cos(p) * 0.26f));
    }

    private void Leg(Animator a, bool right, Transform foot, Vector3 to, Quaternion turn)
    {
        var u = a.GetBoneTransform(right ? HumanBodyBones.RightUpperLeg : HumanBodyBones.LeftUpperLeg); var l = a.GetBoneTransform(right ? HumanBodyBones.RightLowerLeg : HumanBodyBones.LeftLowerLeg);
        if (u == null || l == null) return;
        BreakActivity.SolveTwoBone(u, l, foot, to, transform.forward + Vector3.up * 0.35f);
        if (turn != Quaternion.identity) { foot.rotation = turn; return; }
        var toes = a.GetBoneTransform(right ? HumanBodyBones.RightToes : HumanBodyBones.LeftToes);      // toes ahead, pointing a little down when the foot is up
        if (toes == null) return;
        float lift = Mathf.Clamp01((transform.InverseTransformPoint(to).y - 0.10f) / 0.34f);
        foot.rotation = Quaternion.FromToRotation(toes.position - foot.position, transform.forward - Vector3.up * (0.45f + lift * 0.9f)) * foot.rotation;
    }

    private void Arm(Animator a, bool right, Vector3 to, float w)
    {
        if (w <= 0.001f) return;
        var u = a.GetBoneTransform(right ? HumanBodyBones.RightUpperArm : HumanBodyBones.LeftUpperArm); var l = a.GetBoneTransform(right ? HumanBodyBones.RightLowerArm : HumanBodyBones.LeftLowerArm);
        var h = a.GetBoneTransform(right ? HumanBodyBones.RightHand : HumanBodyBones.LeftHand);
        if (u == null || l == null || h == null) return;
        Quaternion u0 = u.rotation, l0 = l.rotation;
        float side = right ? 1f : -1f;
        Vector3 pole = _act == Act.Salute && right ? transform.right + Vector3.up * 0.1f : to.z < 0.1f ? transform.right * side - transform.forward * 0.6f : transform.right * (0.7f * side) - Vector3.up;
        BreakActivity.SolveTwoBone(u, l, h, transform.TransformPoint(to), pole);
        w = Ease(w);
        u.rotation = Quaternion.Slerp(u0, u.rotation, w); l.rotation = Quaternion.Slerp(l0, l.rotation, w);
    }

    /// <summary>The middle of the hand, a few centimetres beyond the wrist.</summary>
    public static Vector3 Palm(Animator a, bool right)
    {
        var h = a.GetBoneTransform(right ? HumanBodyBones.RightHand : HumanBodyBones.LeftHand); var l = a.GetBoneTransform(right ? HumanBodyBones.RightLowerArm : HumanBodyBones.LeftLowerArm);
        return h.position + (h.position - l.position).normalized * 0.075f;
    }

    private void Put(Transform prop, GuardProps.Kind kind, Vector3 at, Quaternion turn)
    {
        var s = GuardProps.Settings(kind);
        var rot = transform.rotation * turn;
        prop.SetPositionAndRotation(at + rot * s.offset, rot * Quaternion.Euler(s.turn));
    }

    private void Hold()
    {
        if (Belt != null)
        {
            if (_act == Act.Nightstick && _t < T6 + 0.5f) Stick();
            else if (_act == Act.Sneak) Put(Belt, GuardProps.Kind.Baton, Palm(_seen, true), Quaternion.Euler(-62f, -14f, 0f));
            else
            {
                var hips = _seen.GetBoneTransform(HumanBodyBones.Hips);
                if (hips != null) Put(Belt, GuardProps.Kind.Baton, hips.position + transform.right * -0.20f + Vector3.up * 0.04f, Quaternion.Euler(82f, 0f, 0f));
            }
        }
        if (Right != null)
        {
            Vector3 at = Palm(_seen, true);
            switch (_act)
            {
                case Act.Radar: Put(Right, GuardProps.Kind.RadarGun, at, Quaternion.identity); break;
                case Act.Write: Put(Right, GuardProps.Kind.Pencil, at + transform.TransformVector(new Vector3(-0.02f, -0.045f, 0.02f)), Quaternion.Euler(-28f, 0f, -24f)); break;
                case Act.Smoke:
                    bool drag = Mathf.Repeat(_t, 5f) < 1.9f;
                    Right.SetPositionAndRotation(at + transform.forward * 0.03f, Quaternion.FromToRotation(Vector3.up, (transform.forward + (drag ? Vector3.up * 0.1f : -Vector3.up * 0.5f)).normalized)); break;
                case Act.Carry: Put(Right, GuardProps.Kind.Soda, (at + Palm(_seen, false)) * 0.5f, Quaternion.identity); break;
                default: Put(Right, GuardProps.Kind.Magnifier, at, Quaternion.Euler(-6f, 0f, 0f)); break;
            }
        }
        if (Left != null) Put(Left, GuardProps.Kind.Notepad, Palm(_seen, false) + Vector3.up * 0.02f, Quaternion.Euler(-24f, 6f, 0f));
    }

    private void Stick()
    {
        Cue(0, T1, "BatonSlap"); Cue(1, T2 + 0.48f, "BatonSlap"); Cue(2, T2 + 1.44f, "BatonSlap"); Cue(3, T3 + 0.36f, "BatonDrop"); Cue(4, T6 + 0.3f, "BatonSlap");
        if (_t < T1) Put(Belt, GuardProps.Kind.Baton, Palm(_seen, true), Quaternion.Euler(_t * _t * 330f, 0f, 0f));                 // faster and faster
        else if (_t < T5 + 0.45f) Put(Belt, GuardProps.Kind.Baton, transform.TransformPoint(StickAt(_t)), _t < T3 + 0.4f ? Quaternion.Euler(_t * 610f, _t * 140f, 0f) : Quaternion.Euler(0f, 74f + Between(_t, T3 + 0.4f, T4) * 60f, 90f));
        else Put(Belt, GuardProps.Kind.Baton, Palm(_seen, true), Quaternion.Euler(Mathf.Lerp(0f, 82f, Between(_t, T6, T6 + 0.5f)), 60f * (1f - Between(_t, T6, T6 + 0.3f)), 0f));
    }
}
