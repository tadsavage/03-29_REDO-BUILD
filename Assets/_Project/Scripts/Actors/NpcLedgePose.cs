using UnityEngine;

/// <summary>
/// Applies <see cref="LedgeClimbPose"/> to an NPC while <see cref="AiNavigation.TraverseLink"/>
/// climbs up or jumps down a ledge. Automatically attached on demand during ledge traversal and
/// deactivated when finished so there is zero per-frame cost while walking normally.
/// </summary>
[DefaultExecutionOrder(1200)]
[DisallowMultipleComponent]
public sealed class NpcLedgePose : MonoBehaviour
{
    private Animator _visibleAnim;
    private AnimatorCullingMode _prevCulling;
    private bool _active;
    private bool _goingUp;
    private float _k;
    private float _height;
    private Vector3 _lip;
    private Vector3 _into;
    private float _ledgeTopY;

    public bool IsActive => _active;

    /// <summary>Starts driving the procedural climb/jump-down pose on the NPC's visible humanoid Animator.</summary>
    public static NpcLedgePose Begin(GameObject npc, bool goingUp, float height, Vector3 lip, Vector3 into, float ledgeTopY)
    {
        if (npc == null) return null;
        var pose = npc.GetComponent<NpcLedgePose>();
        if (pose == null) pose = npc.AddComponent<NpcLedgePose>();

        pose._visibleAnim = FindVisibleHumanAnimator(npc.transform);
        if (pose._visibleAnim == null) { pose._active = false; return null; }

        pose._prevCulling = pose._visibleAnim.cullingMode;
        pose._visibleAnim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        pose._goingUp = goingUp;
        pose._k = 0f;
        pose._height = Mathf.Max(LedgeClimbPose.MinLedgeHeight, height);
        pose._lip = lip;
        pose._into = into.sqrMagnitude > 0.001f ? into.normalized : npc.transform.forward;
        pose._ledgeTopY = ledgeTopY;
        pose._active = true;
        return pose;
    }

    public void SetProgress(float k) => _k = Mathf.Clamp01(k);

    public void End()
    {
        _active = false;
        if (_visibleAnim != null)
            _visibleAnim.cullingMode = _prevCulling;
    }

    private void OnDisable() => End();

    private void LateUpdate()
    {
        if (!_active || _visibleAnim == null || !_visibleAnim.isActiveAndEnabled) return;
        if (_goingUp)
            LedgeClimbPose.PoseClimbUp(_visibleAnim, _visibleAnim.transform, _k, _height, _lip, _into, _ledgeTopY);
        else
            LedgeClimbPose.PoseJumpDown(_visibleAnim, _visibleAnim.transform, _k, _height);
    }

    private static Animator FindVisibleHumanAnimator(Transform root)
    {
        Animator fallback = null;
        foreach (var a in root.GetComponentsInChildren<Animator>(true))
        {
            if (!a.isHuman) continue;
            if (a.transform != root) return a;   // modular avatar visible rig
            fallback = a;
        }
        return fallback;
    }
}
