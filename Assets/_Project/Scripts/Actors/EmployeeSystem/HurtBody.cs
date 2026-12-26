using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Takes over the body of someone who got hurt (2026-12-22): everything that walks or poses them goes off, they fall and stay down.
/// <see cref="Release"/> puts it all back. Used by <see cref="AccidentService"/> and <see cref="AmbulanceService"/>.
/// The fall clips keep their last pose, so nothing else is needed to lie there. (The "lying" clips came in upright: only
/// <see cref="BreakActivity.LieHurt"/>, used on the stretcher, tips those over.)
/// </summary>
public class HurtBody : MonoBehaviour
{
    public const float GetUpSeconds = 1.2f;
    private readonly List<Behaviour> _off = new();
    private Vector3 _face;
    private bool _onBack;
    /// <summary>Somebody else turns and walks this body (a tech on the roof).</summary>
    public bool Free;

    public static HurtBody Take(EmployeeIdentity e)
    {
        var b = e.GetComponent<HurtBody>();
        if (b != null) return b;
        var machine = e.AssignedSlot != null ? e.AssignedSlot.transform : null;
        if (machine != null) BreakService.StepOffMachine(e);
        b = e.gameObject.AddComponent<HurtBody>();
        BreakActivity.Get(e)?.Abort();
        var nav = e.GetComponent<AiNavigation>();
        if (nav != null) { nav.CancelSeekPosition(); nav.SetTaskBusy(true); }
        b._face = e.transform.forward;
        var agent = e.GetComponent<NavMeshAgent>();
        if (agent != null)
        {
            if (agent.isActiveAndEnabled && agent.isOnNavMesh) { agent.ResetPath(); agent.velocity = Vector3.zero; }
            var filter = new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = agent.areaMask };
            Vector3 at = e.transform.position, away = machine != null ? at - machine.position : Vector3.zero;
            away.y = 0f;
            // Off a machine: fall away from it (it is not in the NavMesh, so LieRoom would lay them inside it).
            if (away.sqrMagnitude > 0.01f && !NavMesh.Raycast(at, at + away.normalized * 1.8f, out _, filter)) b._face = away;
            else BreakRoom.LieRoom(at, filter, out b._face);
        }
        foreach (var name in new[] { "AiNavigation", "AgentAnimation", "EmployeeBodyLanguage", "NoWaypointIndicator" })
            if (e.GetComponent(name) is Behaviour c && c.enabled) { c.enabled = false; b._off.Add(c); }
        if (agent != null && agent.enabled) { agent.enabled = false; b._off.Add(agent); }
        ShowProps(e, false);
        return b;
    }

    /// <summary>A receiver's clipboard and scanner: they sit wrong in the hands of someone lying or limping.</summary>
    public static void ShowProps(EmployeeIdentity e, bool show)
    {
        if (e == null) return;
        foreach (var r in e.GetComponentsInChildren<MeshRenderer>(true))
            if (r.name == "_Clipboard" || r.name == "_Scan_Gun" || (r.transform.parent != null && r.transform.parent.name == "_Scan_Gun")) r.enabled = show;
    }

    public void Fall()
    {
        var clip = MoodClipLibrary.Named(Random.value < 0.6f ? "Tripping" : "Fall Flat");
        if (clip == null || !MoodClipPlayer.For(this).Play(clip, 100000f, footIK: false)) BreakActivity.For(GetComponent<EmployeeIdentity>())?.LieHurt();
    }

    /// <summary>Turned onto their back (the stretcher).</summary>
    public BreakActivity OnBack()
    {
        var a = BreakActivity.For(GetComponent<EmployeeIdentity>());
        a?.LieHurt();
        _onBack = true;
        return a;
    }

    /// <summary>Back on their feet; give it <see cref="GetUpSeconds"/> before <see cref="Release"/>.</summary>
    public void GetUp() => MoodClipPlayer.For(this).Stop(GetUpSeconds);

    private void Update()
    {
        _face.y = 0f;
        if (!Free && !_onBack && _face.sqrMagnitude > 0.01f)
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(_face), 360f * Time.deltaTime);
    }

    public void Release()
    {
        BreakActivity.Get(GetComponent<EmployeeIdentity>())?.Abort();
        MoodClipPlayer.For(this).Stop(true);
        for (int i = _off.Count - 1; i >= 0; i--) if (_off[i] != null) _off[i].enabled = true;   // the agent first
        _off.Clear();
        var agent = GetComponent<NavMeshAgent>();
        if (agent != null && agent.isActiveAndEnabled
            && NavMesh.SamplePosition(transform.position, out var hit, 3f, new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = NavMesh.AllAreas }))
            agent.Warp(hit.position);
        var nav = GetComponent<AiNavigation>();
        if (nav != null) { nav.SetTaskBusy(false); nav.Patrol(); }
        ShowProps(GetComponent<EmployeeIdentity>(), true);
        DestroyImmediate(this);
    }
}
