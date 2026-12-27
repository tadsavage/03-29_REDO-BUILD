using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using Random = UnityEngine.Random;

/// <summary>
/// People taking part in a scene for a few minutes (2026-12-23): they step off their machine, walk to a spot, look at something, play clips and say things,
/// then go back to work. Used by the walk of shame, trysts, fights and weddings. Only people between two jobs join, so nothing is left hanging in the air;
/// busy ones may be asked to come when they are done. Not saved: after a load everybody is simply at work.
/// </summary>
public class CrewStage : MonoBehaviour
{
    public sealed class Part
    {
        public EmployeeIdentity e;
        public Vector3 spot;
        public Func<Vector3> look;
        public string[] clips, lines;
        public string what;              // for the cards: "Watching"
        public int minutes;              // game minutes on the spot
        public int patience;             // game minutes they may still be busy before they join
        public float lineGap = 9f;
        public Sprite emote;
        internal long since, until;
        internal bool joined, there, over;
        internal float at, nextClip, nextLine;
        internal int tries;
        public bool There => there;
        public bool Over => over || e == null;
    }

    private static CrewStage s_instance;
    private static readonly List<Part> s_parts = new();
    private static readonly Queue<string> s_said = new();
    private float _tick;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { s_instance = null; s_parts.Clear(); }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        if (s_instance != null) return;
        var go = new GameObject("CrewStage");
        DontDestroyOnLoad(go);
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += (_, __) => s_parts.Clear();
        s_instance = go.AddComponent<CrewStage>();
    }

    public static void Clear() => s_parts.Clear();

    private static Part Of(EmployeeIdentity e) { if (e != null) foreach (var p in s_parts) if (p.e == e) return p; return null; }
    public static bool IsHeld(EmployeeIdentity e) => Of(e) != null;
    public static bool IsHeld(string guid) { foreach (var p in s_parts) if (p.e != null && p.e.Record != null && p.e.Record.employeeGuid == guid) return true; return false; }
    public static bool OwnsBody(EmployeeIdentity e) { var p = Of(e); return p != null && p.there; }
    public static string Describe(EmployeeIdentity e) { var p = Of(e); return p != null && p.joined ? p.what : null; }

    /// <summary>On the clock, on the property, not on a break, not hurt, not in another scene.</summary>
    public static bool Available(EmployeeIdentity e) =>
        e != null && e.Record != null && !e.SystemManaged && BreakService.IsFit(e) && !ShiftDutyService.IsOffDuty(e) && !AccidentService.IsHeld(e) && !AmbulanceService.IsPatient(e)
        && !BreakService.IsOnRealBreak(e) && !IsHeld(e) && !HrService.IsHeld(e) && !JobTalkService.HasQuit(e.Record) && e.GetComponent<AiNavigation>() != null;

    public static bool Join(Part p)
    {
        if (!Available(p.e)) return false;
        if (p.patience <= 0 && !BreakService.IsBetweenJobs(p.e)) return false;
        p.since = GameWeek.NowMinute;
        s_parts.Add(p);
        return true;
    }

    /// <summary>Walk somewhere else in the same scene.</summary>
    public static void MoveTo(Part p, Vector3 spot)
    {
        if (p.Over || !p.joined) { p.spot = spot; return; }
        Quiet(p); p.spot = spot; p.there = false; p.tries = 0; p.since = GameWeek.NowMinute;
        Walk(p);
    }

    public static void Leave(Part p, bool backToWork = true)
    {
        if (p == null || p.over) return;
        p.over = true;
        s_parts.Remove(p);
        if (p.e == null || !p.joined) return;
        Quiet(p);
        p.e.GetComponent<AiNavigation>()?.CancelSeekPosition();
        if (backToWork && BreakService.IsFit(p.e) && !ShiftDutyService.IsOffDuty(p.e)) ShiftDutyService.GoToWork(p.e);
    }

    private static void Quiet(Part p)
    {
        var c = p.e.GetComponent<MoodClipPlayer>(); if (c != null) c.Stop();
        if (p.emote != null) { var b = p.e.GetComponent<EmoteBubble>(); if (b != null) b.ClearPriority(); }
    }

    private static void Walk(Part p)
    {
        var nav = p.e.GetComponent<AiNavigation>();
        if (nav.IsSeekingEquipment) nav.Patrol();   // on the way to their machine: not any more
        nav.CancelSeekPosition(); nav.SetTaskBusy(true);
        nav.SeekPosition(p.spot, () => { });
    }

    /// <summary>Stop here. The last metre of the walk has to go too: a walk that is left over and blocked (by the other person, a machine) counts as stuck after a second,
    /// and AiNavigation then sends them to some waypoint in the middle of the scene.</summary>
    public static void StandStill(EmployeeIdentity e)
    {
        e.GetComponent<AiNavigation>()?.CancelSeekPosition();
        var agent = e.GetComponent<NavMeshAgent>();
        if (agent != null && agent.isActiveAndEnabled && agent.isOnNavMesh) agent.ResetPath();
    }

    /// <summary>The nearest point a person can really walk to, null when there is none within <paramref name="range"/>.</summary>
    public static Vector3? Reachable(EmployeeIdentity e, Vector3 at, float range = 1.2f)
    {
        var agent = e != null ? e.GetComponent<NavMeshAgent>() : null;
        if (agent == null) return null;
        var f = new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = NavMesh.AllAreas };
        if (!NavMesh.SamplePosition(at, out var hit, range, f)) return null;
        var path = new NavMeshPath();
        if (!NavMesh.CalculatePath(e.transform.position, hit.position, f, path) || path.status != NavMeshPathStatus.PathComplete) return null;
        return hit.position;
    }

    private void Update()
    {
        if (s_parts.Count == 0) return;
        for (int i = s_parts.Count - 1; i >= 0; i--) if (i < s_parts.Count && s_parts[i].there && s_parts[i].e != null) Face(s_parts[i]);
        _tick -= Time.deltaTime;
        if (_tick > 0f) return;
        _tick = 0.25f;
        long now = GameWeek.NowMinute;
        foreach (var p in new List<Part>(s_parts)) if (!p.over) Advance(p, now);
    }

    private static void Advance(Part p, long now)
    {
        if (p.e == null) { p.over = true; s_parts.Remove(p); return; }
        if (!EmployeeFeelings.Active || !BreakService.IsFit(p.e) || ShiftDutyService.IsOffDuty(p.e) || AccidentService.IsHeld(p.e) || AmbulanceService.IsPatient(p.e) || BreakService.IsOnRealBreak(p.e))
        { Leave(p, false); return; }
        if (!p.joined)
        {
            if (!BreakService.IsBetweenJobs(p.e)) { if (now - p.since > p.patience) Leave(p); return; }
            p.joined = true; p.since = now;
            HangoutService.StopFor(p.e);
            if (p.e.AssignedSlot != null) BreakService.StepOffMachine(p.e);
            Walk(p);
            return;
        }
        if (!p.there)
        {
            Vector3 d = SameFloor.Gap(p.e.transform.position, p.spot);
            var nav = p.e.GetComponent<AiNavigation>();
            if (p.e.AssignedSlot != null) { BreakService.StepOffMachine(p.e); Walk(p); return; }   // was on the way to a machine and got on it after all
            if (d.magnitude > 1.1f && now - p.since < 30)
            {
                if (nav.IsSeekingTask) return;
                if (++p.tries <= 3) { Walk(p); return; }
                if (d.magnitude > 6f) { Leave(p); return; }   // can't get there: never mind
            }
            StandStill(p.e);
            p.there = true; p.until = now + p.minutes; p.at = Time.time;
            p.nextLine = Time.time + Random.Range(0.2f, 0.6f) * p.lineGap;
            if (p.emote != null) { var b = p.e.GetComponent<EmoteBubble>(); if (b != null) b.SetPriority(p.emote); }
        }
        if (now >= p.until) { Leave(p); return; }
        var clips = MoodClipPlayer.For(p.e);
        if (p.clips != null && p.clips.Length > 0 && !clips.IsPlaying && Time.time >= p.nextClip)
        {
            var c = MoodClipLibrary.Named(p.clips[Random.Range(0, p.clips.Length)]);
            if (c != null) clips.Play(c, Mathf.Max(c.length, Random.Range(3f, 7f)));
            p.nextClip = Time.time + Random.Range(0.4f, 1.5f);
        }
        if (p.lines != null && p.lines.Length > 0 && Time.time >= p.nextLine)
        {
            p.nextLine = Time.time + p.lineGap * Random.Range(0.8f, 1.7f);
            int n = Random.Range(0, p.lines.Length);
            for (int k = 0; k < 6 && s_said.Contains(p.lines[n]); k++) n = Random.Range(0, p.lines.Length);   // not what somebody just said
            s_said.Enqueue(p.lines[n]); if (s_said.Count > 8) s_said.Dequeue();
            WorldSpeechBubbles.Show(p.e.transform, p.lines[n], 4f);
        }
    }

    private static void Face(Part p)
    {
        if (p.look == null || Time.timeScale <= 0f) return;
        Vector3 f = p.look() - p.e.transform.position; f.y = 0f;
        if (f.sqrMagnitude < 0.04f) return;
        p.e.transform.rotation = Quaternion.RotateTowards(p.e.transform.rotation, Quaternion.LookRotation(f), 300f * Time.deltaTime);
    }
}
