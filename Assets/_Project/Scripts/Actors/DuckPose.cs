using System.Collections.Generic;
using UnityEngine;

/// <summary>One figure's duck (2026-12-28), the same for the boss on foot (<see cref="JumpInPlayer"/>) and everybody else (<see cref="DuckUnder"/>):
/// how tall they are, hat included, and the body bent under something low. Numbers: <see cref="JumpInMotion"/>.</summary>
public sealed class DuckPose
{
    private const float MaxBend = 65f;             // degrees, the back

    private struct Bent { public Transform bone; public Quaternion before, after; }

    private readonly Animator _animator;
    private readonly Transform _figure;            // stands on the floor and faces ahead
    private readonly Transform _hips, _spine, _chest, _neck, _head;
    private readonly Transform[] _touched;
    private readonly Bent[] _bent;
    private Vector3 _hipsBefore, _hipsAfter;
    private bool _isBent;
    private readonly Vector3[] _hat = new Vector3[10];   // what is highest on the head at each 10 degrees of nodding, in the head bone's space
    private float _headHigh;
    private int _wears;

    /// <summary>Top of the head or hat above the floor, standing. 0 = not measured, or no human body.</summary>
    public float Top { get; private set; }
    public bool Valid => _head != null && _spine != null && _hips != null;
    public Vector3 HeadAt => _head.position;

    public DuckPose(Animator animator, Transform figure)
    {
        _animator = animator;
        _figure = figure;
        if (animator == null || !animator.isHuman) return;
        _hips = Bone(HumanBodyBones.Hips);
        _spine = Bone(HumanBodyBones.Spine);
        _head = Bone(HumanBodyBones.Head);
        _neck = Bone(HumanBodyBones.Neck);
        _chest = Bone(HumanBodyBones.Chest);
        if (_chest == null && _neck != null && _neck.parent != _spine) _chest = _neck.parent;      // our own rig has one, but it is not in the avatar's map
        var all = new List<Transform>();
        foreach (var b in new[] { _spine, _chest, _neck, Bone(HumanBodyBones.LeftUpperArm), Bone(HumanBodyBones.RightUpperArm), Bone(HumanBodyBones.LeftUpperLeg),
                     Bone(HumanBodyBones.LeftLowerLeg), Bone(HumanBodyBones.LeftFoot), Bone(HumanBodyBones.RightUpperLeg), Bone(HumanBodyBones.RightLowerLeg), Bone(HumanBodyBones.RightFoot) })
            if (b != null) all.Add(b);
        _touched = all.ToArray();
        _bent = new Bent[_touched.Length];
    }

    private Transform Bone(HumanBodyBones b) => _animator.GetBoneTransform(b);

    /// <summary>Not sitting, lying or fallen: only somebody on their feet can duck. Ask it before bending.</summary>
    public bool Upright => _head.position.y - _figure.position.y > _headHigh * 0.8f;

    /// <summary>Measures again when they have put on something else (a hard hat, a freezer cap), or stood with their head down the last time.</summary>
    public void MeasureIfChanged()
    {
        int wears = 17;
        foreach (var skin in _figure.GetComponentsInChildren<SkinnedMeshRenderer>())
            if (skin.enabled && skin.sharedMesh != null) wears = wears * 31 + skin.sharedMesh.GetHashCode();
        if (Top > 0f && wears == _wears && HeadAt.y - _figure.position.y < _headHigh + 0.02f) return;
        _wears = wears;
        Measure();
    }

    /// <summary>How tall the figure really is: read from what is drawn, while it stands.</summary>
    public void Measure()
    {
        Top = 0f;
        if (!Valid) return;
        Vector3 feet = _figure.position, side = _figure.right;
        float neck = _head.position.y - feet.y, tall = Mathf.Max(0.5f, neck / 1.5f), high = 0f;
        if (neck < 0.8f) return;
        var best = new float[_hat.Length];
        System.Array.Fill(best, float.MinValue);
        void See(Vector3 v)
        {
            Vector3 from = v - _head.position;
            if (from.y < 0f || from.y > 0.6f * tall || from.x * from.x + from.z * from.z > 0.09f * tall * tall) return;     // not part of the head
            high = Mathf.Max(high, v.y - feet.y);
            for (int i = 0; i < _hat.Length; i++)
            {
                float up = Vector3.Dot(from, Quaternion.AngleAxis(-10f * i, side) * Vector3.up);
                if (up <= best[i]) continue;
                best[i] = up;
                _hat[i] = _head.InverseTransformPoint(v);
            }
        }
        var mesh = new Mesh();
        var corners = new List<Vector3>();
        foreach (var skin in _figure.GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            if (!skin.enabled || skin.sharedMesh == null) continue;
            skin.BakeMesh(mesh, true);
            var at = skin.transform.localToWorldMatrix;
            mesh.GetVertices(corners);
            foreach (var v in corners) See(at.MultiplyPoint3x4(v));
        }
        Object.Destroy(mesh);
        if (high < neck + 0.1f)                    // nothing readable: a head with a hat
            for (int i = 0; i <= 4; i++) See(_head.position + Vector3.up * (0.27f * tall) + _figure.forward * ((i - 2) * 0.05f * tall));
        _headHigh = neck;
        Top = high;
    }

    /// <summary>Call in Update: bones the animation does not write again (off screen, paused) must not be bent twice.</summary>
    public void Undo()
    {
        if (!_isBent) return;
        _isBent = false;
        if (_hips != null && _hips.localPosition == _hipsAfter) _hips.localPosition = _hipsBefore;
        foreach (var b in _bent) if (b.bone != null && b.bone.localRotation == b.after) b.bone.localRotation = b.before;
    }

    /// <summary>Call in LateUpdate, after everything else that poses the body.</summary>
    public void Bend(float drop)
    {
        Undo();
        _hipsBefore = _hips.localPosition;
        for (int i = 0; i < _touched.Length; i++) _bent[i] = new Bent { bone = _touched[i], before = _touched[i].localRotation };
        Vector3 side = _figure.right, ahead = _figure.forward;

        // Knees: the hips sink and go back a little, the feet stay where the walk put them.
        Transform leftFoot = Bone(HumanBodyBones.LeftFoot), rightFoot = Bone(HumanBodyBones.RightFoot);
        if (leftFoot != null && rightFoot != null)
        {
            Vector3 l = leftFoot.position, r = rightFoot.position;
            Quaternion lt = leftFoot.rotation, rt = rightFoot.rotation;
            _hips.position += Vector3.down * JumpInMotion.DuckKnees(drop) - ahead * (drop * 0.3f);
            BreakActivity.SolveTwoBone(Bone(HumanBodyBones.LeftUpperLeg), Bone(HumanBodyBones.LeftLowerLeg), leftFoot, l, ahead);
            BreakActivity.SolveTwoBone(Bone(HumanBodyBones.RightUpperLeg), Bone(HumanBodyBones.RightLowerLeg), rightFoot, r, ahead);
            leftFoot.rotation = lt;
            rightFoot.rotation = rt;
        }

        // Back: as far as it takes to get the hat under, tried out on the bones themselves.
        Quaternion s0 = _spine.localRotation, c0 = _chest != null ? _chest.localRotation : default, n0 = _neck != null ? _neck.localRotation : default;
        Transform leftArm = Bone(HumanBodyBones.LeftUpperArm), rightArm = Bone(HumanBodyBones.RightUpperArm);
        float limit = _figure.position.y + Top - drop, from = 0f, to = MaxBend, bend = 0f;
        for (int i = 0; i < 9; i++)
        {
            bend = i == 8 ? to : (from + to) * 0.5f;
            _spine.localRotation = s0;
            if (_chest != null) _chest.localRotation = c0;
            if (_neck != null) _neck.localRotation = n0;
            _spine.rotation = Quaternion.AngleAxis(_chest != null ? bend * 0.5f : bend, side) * _spine.rotation;
            if (_chest != null) _chest.rotation = Quaternion.AngleAxis(bend * 0.5f, side) * _chest.rotation;
            if (_neck != null) _neck.rotation = Quaternion.AngleAxis(bend * -0.35f, side) * _neck.rotation;      // still sees where they are going
            float high = float.MinValue;
            foreach (var corner in _hat) high = Mathf.Max(high, _head.TransformPoint(corner).y);
            if (high > limit) from = bend; else to = bend;
        }
        // The arms go on hanging down instead of swinging back with the shoulders.
        var hang = Quaternion.AngleAxis(-bend * 0.8f, side);
        if (leftArm != null) leftArm.rotation = hang * leftArm.rotation;
        if (rightArm != null) rightArm.rotation = hang * rightArm.rotation;

        _hipsAfter = _hips.localPosition;
        for (int i = 0; i < _bent.Length; i++) _bent[i].after = _bent[i].bone.localRotation;
        _isBent = true;
    }

    /// <summary>The lowest thing overhead between just behind and where they will be in a moment, above the feet.</summary>
    /// <param name="going">Metres in a real second. Standing still, only what is right over them counts: nobody ducks for the shelf they stand in front of.</param>
    public static float Overhead(PhysicsScene among, Vector3 feet, Vector3 going, Vector3 facing, Vector3 head, float top)
    {
        going.y = 0f;
        float speed = going.magnitude;
        Vector3 way = speed > 0.1f ? going / speed : facing;
        float behind = speed > 0.1f ? 0.3f : 0.1f, ahead = speed > 0.1f ? 0.2f + speed * JumpInMotion.DuckAhead : 0.1f;
        const float from = JumpInMotion.DuckFrom, probe = 0.1f;
        // Only as far as the way is free: nobody ducks for a shelf behind the pallet or wall they walk up to.
        if (among.SphereCast(feet + Vector3.up * from, 0.2f, way, out var wall, ahead, Physics.AllLayers, QueryTriggerInteraction.Ignore)) ahead = wall.distance;
        float low = float.MaxValue, look = top + JumpInMotion.DuckRoom + 0.05f - from;
        void Look(Vector3 at)
        {
            if (among.SphereCast(at, probe, Vector3.up, out var hit, look, Physics.AllLayers, QueryTriggerInteraction.Ignore)) low = Mathf.Min(low, hit.point.y - feet.y);
        }
        for (float at = -behind; ; at = Mathf.Min(at + 0.2f, ahead))
        {
            Look(feet + way * at + Vector3.up * from);
            if (at >= ahead) break;
        }
        Look(new Vector3(head.x, feet.y + from, head.z));      // leaning in: the head is not over the feet
        return low;
    }
}
