using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// The body side of wrapping and cutting (2026-12-24): quick scripted steps, and an arm posed on top of the walk (no clip for either job).
/// The arm is set after the Animator, like <see cref="BodyLean"/>, so it never builds up.
/// </summary>
[DefaultExecutionOrder(1001)]
public class WrapArms : MonoBehaviour
{
    private Animator[] _animators;
    private Func<Vector3> _aim;
    private bool _right;
    private float _weight, _until;

    public static WrapArms For(Component c) => c.TryGetComponent(out WrapArms a) ? a : c.gameObject.AddComponent<WrapArms>();

    /// <summary>Points one arm along the world direction <paramref name="aim"/> gives, for as long as this keeps being called.</summary>
    public void Point(bool right, Func<Vector3> aim)
    {
        if (_right != right) _weight = 0f;
        if (!enabled || _aim == null) _animators = null;   // the avatar may have been rebuilt since last time
        _right = right; _aim = aim; _until = Time.time + 0.2f; enabled = true;
    }

    private void LateUpdate()
    {
        bool on = Time.time < _until;
        _weight = Mathf.MoveTowards(_weight, on ? 1f : 0f, Time.deltaTime * 6f);
        if (_aim == null || _weight <= 0.001f) { if (!on) { _aim = null; enabled = false; } return; }
        Vector3 to = _aim();
        if (to.sqrMagnitude < 0.0001f) return;
        _animators ??= GetComponentsInChildren<Animator>(true);
        foreach (var a in _animators)
        {
            if (a == null || !a.isActiveAndEnabled || !a.isHuman) continue;
            var upper = a.GetBoneTransform(_right ? HumanBodyBones.RightUpperArm : HumanBodyBones.LeftUpperArm);
            var lower = a.GetBoneTransform(_right ? HumanBodyBones.RightLowerArm : HumanBodyBones.LeftLowerArm);
            var hand = a.GetBoneTransform(_right ? HumanBodyBones.RightHand : HumanBodyBones.LeftHand);
            if (upper == null || lower == null || hand == null) continue;
            Aim(upper, lower, to);
            Aim(lower, hand, to);
        }
    }

    private void Aim(Transform bone, Transform end, Vector3 to)
    {
        var turn = Quaternion.FromToRotation(end.position - bone.position, to);
        bone.rotation = Quaternion.Slerp(Quaternion.identity, turn, _weight) * bone.rotation;
    }
}

public static class WrapActing
{
    /// <summary>Walks the body straight to a point. Stops when <paramref name="ok"/> says the person is no longer ours to move.</summary>
    public static IEnumerator Walk(Transform who, Vector3 to, float speed, Func<bool> ok)
    {
        Walking(who, true);
        while (ok() && Step(who, to, speed)) yield return null;
        if (who != null) Walking(who, false);
    }

    /// <summary>One frame of walking. False once there.</summary>
    public static bool Step(Transform who, Vector3 to, float speed)
    {
        Hustle(who, speed);
        to.y = who.position.y;
        Vector3 d = to - who.position;
        if (d.sqrMagnitude > 0.0009f)
            who.rotation = Quaternion.RotateTowards(who.rotation, Quaternion.LookRotation(d), 720f * Time.deltaTime);
        who.position = Vector3.MoveTowards(who.position, to, speed * Time.deltaTime);
        return (to - who.position).sqrMagnitude > 0.0009f;
    }

    /// <summary>Legs that keep up with a brisk <paramref name="speed"/>, for as long as this keeps being called.</summary>
    public static void Hustle(Transform who, float speed)
    {
        if (who.TryGetComponent(out EmployeeBodyLanguage body)) body.Hurry(speed / 1.4f);
    }

    public static IEnumerator Face(Transform who, Vector3 dir, Func<bool> ok)
    {
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.0001f) yield break;
        var goal = Quaternion.LookRotation(dir);
        while (ok() && Quaternion.Angle(who.rotation, goal) > 1f)
        {
            who.rotation = Quaternion.RotateTowards(who.rotation, goal, 720f * Time.deltaTime);
            yield return null;
        }
    }

    public static void Walking(Transform who, bool on)
    {
        foreach (var a in who.GetComponentsInChildren<Animator>(true))
        {
            if (a == null || a.runtimeAnimatorController == null) continue;
            foreach (var p in a.parameters)
                if (p.name == "IsWalking" && p.type == AnimatorControllerParameterType.Bool) { a.SetBool("IsWalking", on); break; }
        }
    }
}
