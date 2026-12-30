using UnityEngine;

/// <summary>
/// Shared procedural animation math for ledge climbing (exact height-locked 2-bone arm IK onto
/// ledgeTopY + 0.05 m) and jumping down (flying-squirrel midair glide + ground-only landing absorb).
/// Used by both V-mode (<see cref="JumpInPlayer"/>) and all NPCs (<see cref="NpcLedgePose"/>).
/// </summary>
public static class LedgeClimbPose
{
    public const float MinLedgeHeight = 0.40f;
    public const float MaxLedgeHeight = 2.00f;
    public const float HandAboveLip = 0.05f;
    public const float HandSpread = 0.24f;

    /// <summary>
    /// Applies the procedural Climb Up pose for normalized progress <paramref name="k"/> (0..1).
    /// Locks both hands to <paramref name="ledgeTopY"/> + 0.05 m on the measured lip.
    /// </summary>
    public static void PoseClimbUp(Animator anim, Transform visual, float k, float climbHeight,
        Vector3 lip, Vector3 into, float ledgeTopY)
    {
        if (anim == null || visual == null || !anim.isHuman) return;

        Transform B(HumanBodyBones b) => anim.GetBoneTransform(b);
        var hips = B(HumanBodyBones.Hips);
        var spine = B(HumanBodyBones.Spine);
        var chest = B(HumanBodyBones.Chest);
        var upperChest = B(HumanBodyBones.UpperChest);
        var head = B(HumanBodyBones.Head);

        Vector3 right = visual.right;
        Vector3 fwd = visual.forward;
        Vector3 up = Vector3.up;

        float bodyW = Smooth01(k / 0.18f) * (1f - Smooth01((k - 0.72f) / 0.28f));
        float ikW = Smooth01(k / 0.16f) * (1f - Smooth01((k - 0.62f) / 0.26f));
        float hNorm = Mathf.InverseLerp(MinLedgeHeight, MaxLedgeHeight, climbHeight);

        // Subtle anticipation dip before pulling up
        float crouchDip = (k < 0.24f ? Mathf.Sin(k / 0.24f * Mathf.PI) : 0f) * Mathf.Lerp(0.05f, 0.10f, hNorm);
        if (hips != null) hips.position -= up * (crouchDip * bodyW);

        // Torso leans forward into the ledge while reaching/pulling, levels out upright on stand-up
        float leanCurve = k < 0.50f
            ? Smooth01(k / 0.24f)
            : 1f - Smooth01((k - 0.50f) / 0.38f);
        float leanDeg = Mathf.Lerp(22f, 32f, hNorm) * leanCurve;
        ApplyBoneRot(spine, leanDeg * 0.55f, right);
        ApplyBoneRot(chest, leanDeg * 0.30f, right);
        ApplyBoneRot(upperChest, leanDeg * 0.15f, right);
        ApplyBoneRot(head, -leanDeg * 0.45f, right);

        // Athletic knee drive clearing the lip (staggered left/right for a natural mantle step-up)
        float legDriveL = Bell(k, 0.22f, 0.48f, 0.74f) * Mathf.Lerp(40f, 68f, hNorm);
        float legDriveR = Bell(k, 0.30f, 0.56f, 0.82f) * Mathf.Lerp(32f, 56f, hNorm);
        ApplyLegTuck(B(HumanBodyBones.LeftUpperLeg), B(HumanBodyBones.LeftLowerLeg), right, legDriveL);
        ApplyLegTuck(B(HumanBodyBones.RightUpperLeg), B(HumanBodyBones.RightLowerLeg), right, legDriveR);

        // Exact world-space hand grab targets: just 0.05 m above the measured ledge top!
        if (ikW > 0.001f)
        {
            Vector3 lipGrab = lip + into * 0.08f;
            lipGrab.y = ledgeTopY + HandAboveLip;

            float liftArc = k < 0.20f ? Mathf.Sin(k / 0.20f * Mathf.PI) * 0.06f : 0f;
            Vector3 handLTarget = lipGrab - right * HandSpread + up * liftArc;
            Vector3 handRTarget = lipGrab + right * HandSpread + up * liftArc;

            Vector3 poleL = (-right * 0.85f - fwd * 0.45f - up * 0.35f).normalized;
            Vector3 poleR = (right * 0.85f - fwd * 0.45f - up * 0.35f).normalized;

            SolveTwoBoneIK(B(HumanBodyBones.LeftUpperArm), B(HumanBodyBones.LeftLowerArm), B(HumanBodyBones.LeftHand), handLTarget, poleL, ikW);
            SolveTwoBoneIK(B(HumanBodyBones.RightUpperArm), B(HumanBodyBones.RightLowerArm), B(HumanBodyBones.RightHand), handRTarget, poleR, ikW);
        }
    }

    /// <summary>
    /// Applies the procedural Jump Down pose for normalized progress <paramref name="k"/> (0..1).
    /// Touchdown happens at k = 0.72: flying-squirrel spread while airborne, soft landing absorb on ground.
    /// </summary>
    public static void PoseJumpDown(Animator anim, Transform visual, float k, float dropHeight)
    {
        if (anim == null || visual == null || !anim.isHuman) return;

        Transform B(HumanBodyBones b) => anim.GetBoneTransform(b);
        var hips = B(HumanBodyBones.Hips);
        var spine = B(HumanBodyBones.Spine);
        var chest = B(HumanBodyBones.Chest);
        var upperChest = B(HumanBodyBones.UpperChest);
        var head = B(HumanBodyBones.Head);

        Vector3 right = visual.right;
        Vector3 fwd = visual.forward;
        Vector3 up = Vector3.up;
        float hNorm = Mathf.InverseLerp(MinLedgeHeight, MaxLedgeHeight, dropHeight);

        float airW = Smooth01(k / 0.16f) * (1f - Smooth01((k - 0.68f) / 0.18f));
        float landW = k <= 0.72f ? 0f : Bell(k, 0.72f, 0.81f, 1.00f);

        // Gentle hip drop only on ground impact
        if (hips != null && landW > 0.001f)
            hips.position -= up * (landW * Mathf.Lerp(0.08f, 0.16f, hNorm));

        // Subtle forward lean in the air (no chopping!), soft forward absorb ONLY after touchdown
        float totalLean = 9f * airW + Mathf.Lerp(18f, 26f, hNorm) * landW;
        ApplyBoneRot(spine, totalLean * 0.55f, right);
        ApplyBoneRot(chest, totalLean * 0.30f, right);
        ApplyBoneRot(upperChest, totalLean * 0.15f, right);
        ApplyBoneRot(head, -totalLean * 0.40f, right);

        // Relaxed staggered bend in midair, cushioned knee absorb on ground impact
        float airKneeL = 26f * airW;
        float airKneeR = 16f * airW;
        float landKnee = Mathf.Lerp(32f, 46f, hNorm) * landW;
        ApplyLegTuck(B(HumanBodyBones.LeftUpperLeg), B(HumanBodyBones.LeftLowerLeg), right, airKneeL + landKnee);
        ApplyLegTuck(B(HumanBodyBones.RightUpperLeg), B(HumanBodyBones.RightLowerLeg), right, airKneeR + landKnee);

        // Flying-squirrel balance spread in midair
        if (airW > 0.001f)
        {
            float sway = Mathf.Sin(k * Mathf.PI * 3.0f) * 3.5f * airW;
            PoseAirArm(B(HumanBodyBones.LeftUpperArm), B(HumanBodyBones.LeftLowerArm), B(HumanBodyBones.LeftHand),
                -right, fwd, up, airW, sway);
            PoseAirArm(B(HumanBodyBones.RightUpperArm), B(HumanBodyBones.RightLowerArm), B(HumanBodyBones.RightHand),
                right, fwd, up, airW, -sway);
        }

        // On landing, arms drift smoothly forward/down slightly for balance
        if (landW > 0.001f)
        {
            ApplyBoneRot(B(HumanBodyBones.LeftUpperArm), -16f * landW, right);
            ApplyBoneRot(B(HumanBodyBones.RightUpperArm), -16f * landW, right);
            ApplyBoneRot(B(HumanBodyBones.LeftLowerArm), -18f * landW, right);
            ApplyBoneRot(B(HumanBodyBones.RightLowerArm), -18f * landW, right);
        }
    }

    private static void PoseAirArm(Transform upper, Transform lower, Transform hand,
        Vector3 outDir, Vector3 fwd, Vector3 up, float weight, float swayDeg)
    {
        if (upper == null || lower == null || hand == null) return;
        float upperLen = Vector3.Distance(upper.position, lower.position);
        float lowerLen = Vector3.Distance(lower.position, hand.position);
        Vector3 armDir = (outDir * 0.90f - up * 0.20f + fwd * 0.24f).normalized;
        armDir = Quaternion.AngleAxis(swayDeg, fwd) * armDir;
        Vector3 foreDir = (outDir * 0.55f + fwd * 0.72f + up * 0.22f).normalized;

        Vector3 targetHand = upper.position + armDir * upperLen + foreDir * lowerLen;
        Vector3 pole = (outDir * 0.4f - up * 0.6f - fwd * 0.5f).normalized;
        SolveTwoBoneIK(upper, lower, hand, targetHand, pole, weight);
    }

    public static void ApplyLegTuck(Transform upper, Transform lower, Vector3 right, float deg)
    {
        if (deg < 0.01f) return;
        ApplyBoneRot(upper, -deg, right);
        ApplyBoneRot(lower, deg * 1.45f, right);
    }

    public static void ApplyBoneRot(Transform bone, float deg, Vector3 axis)
    {
        if (bone == null || Mathf.Abs(deg) < 0.01f) return;
        bone.rotation = Quaternion.AngleAxis(deg, axis) * bone.rotation;
    }

    /// <summary>Analytical world-space 2-bone IK solver (axis-agnostic, works on Mixamo and Synty rigs).</summary>
    public static void SolveTwoBoneIK(Transform upper, Transform lower, Transform end,
        Vector3 target, Vector3 poleDir, float weight)
    {
        if (upper == null || lower == null || end == null || weight <= 0.001f) return;

        Vector3 s = upper.position;
        Vector3 e = lower.position;
        Vector3 h = end.position;

        float a = Mathf.Max(0.001f, Vector3.Distance(s, e));
        float b = Mathf.Max(0.001f, Vector3.Distance(e, h));
        Vector3 toT = target - s;
        float dist = toT.magnitude;
        if (dist < 0.001f) return;

        float d = Mathf.Clamp(dist, Mathf.Abs(a - b) + 0.01f, (a + b) * 0.992f);
        Vector3 dir = toT / dist;

        float cosAngle = Mathf.Clamp((a * a + d * d - b * b) / (2f * a * d), -1f, 1f);
        float along = a * cosAngle;
        float perp = a * Mathf.Sqrt(Mathf.Max(0f, 1f - cosAngle * cosAngle));

        Vector3 bend = poleDir - dir * Vector3.Dot(poleDir, dir);
        if (bend.sqrMagnitude < 1e-5f) bend = Vector3.Cross(dir, Vector3.up);
        if (bend.sqrMagnitude < 1e-5f) bend = Vector3.Cross(dir, Vector3.right);
        bend.Normalize();

        Vector3 desiredElbow = s + dir * along + bend * perp;
        Vector3 desiredHand = s + dir * d;

        Vector3 curUpperDir = (e - s).normalized;
        Vector3 wantUpperDir = (desiredElbow - s).normalized;
        Quaternion upperDelta = Quaternion.FromToRotation(curUpperDir, wantUpperDir);
        upper.rotation = Quaternion.Slerp(Quaternion.identity, upperDelta, weight) * upper.rotation;

        Vector3 newE = lower.position;
        Vector3 newH = end.position;
        Vector3 curLowerDir = (newH - newE).normalized;
        Vector3 wantLowerDir = (desiredHand - newE).normalized;
        Quaternion lowerDelta = Quaternion.FromToRotation(curLowerDir, wantLowerDir);
        lower.rotation = Quaternion.Slerp(Quaternion.identity, lowerDelta, weight) * lower.rotation;
    }

    public static float Smooth01(float x)
    {
        x = Mathf.Clamp01(x);
        return x * x * (3f - 2f * x);
    }

    /// <summary>Smooth 0 → 1 → 0 bell curve over [start, peak, end].</summary>
    public static float Bell(float x, float start, float peak, float end)
    {
        if (x <= start || x >= end) return 0f;
        if (x < peak) return Smooth01((x - start) / Mathf.Max(0.001f, peak - start));
        return 1f - Smooth01((x - peak) / Mathf.Max(0.001f, end - peak));
    }
}
