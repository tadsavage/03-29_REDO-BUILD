using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// People say things out loud (2026-12-23): now and then somebody at work and on screen gets a speech bubble that fits how they feel
/// (<see cref="RemarkLines"/>). Real seconds between remarks, whatever the game speed, silent while paused. Unhappy people talk more.
/// Off in HAL blocks.
/// </summary>
public class CrewRemarks : MonoBehaviour
{
    public const float MinGap = 35f, MaxGap = 75f, SamePersonGap = 180f, FarthestMeters = 70f;
    private const int Remember = 90;

    private static readonly List<string> s_recent = new();
    private static readonly Dictionary<string, float> s_spokeAt = new();
    private static CrewRemarks s_instance;
    private float _next, _replyIn;
    private EmployeeIdentity _replyWho;
    private string _reply;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { s_instance = null; s_recent.Clear(); s_spokeAt.Clear(); }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        if (s_instance != null) return;
        var go = new GameObject("CrewRemarks");
        DontDestroyOnLoad(go);
        s_instance = go.AddComponent<CrewRemarks>();
        s_instance._next = 20f;
    }

    private void Update()
    {
        if (Time.timeScale <= 0f) return;
        if (_reply != null && (_replyIn -= Time.unscaledDeltaTime) <= 0f)
        {
            if (OnScreen(_replyWho, Camera.main)) Say(_replyWho, _reply);
            _reply = null;
        }
        _next -= Time.unscaledDeltaTime;
        if (_next > 0f) return;
        _next = Speak() ? Random.Range(MinGap, MaxGap) : 5f;   // nobody on screen: look again soon
    }

    /// <summary>Somebody on screen says something. False when there is nobody to say it.</summary>
    public static bool Speak()
    {
        var cam = Camera.main;
        if (cam == null || !EmployeeFeelings.Active || EmployeeRegistry.Instance == null || UIModalGuard.IsBlockingWorld) return false;
        EmployeeIdentity who = null;
        float total = 0f;
        foreach (var e in EmployeeRegistry.Instance.All)
        {
            if (!CanSpeak(e, cam)) continue;
            float w = e.Record.morale < 45f || JobTalkService.Of(e.Record).stage > 0 ? 2f : 1f;
            total += w;
            if (Random.value * total < w) who = e;
        }
        if (who == null) return false;
        var r = who.Record;
        if (FlirtLines.IsFlirt(r.employeeGuid) && Random.value < FlirtLines.FlirtChance && Flirt(who, cam)) return true;
        var tone = RemarkLines.ToneFor(r.morale, JobTalkService.Of(r).stage, JobTalkService.IsSulking(r));
        Say(who, tone, tone == RemarkTone.Up ? Best(r) : EmployeeFeelings.Worst(r));
        return true;
    }

    /// <summary>Tries it on with the nearest coworker, who answers a moment later. False when nobody is close.</summary>
    public static bool Flirt(EmployeeIdentity who, Camera cam)
    {
        EmployeeIdentity other = null;
        float near = FlirtLines.NearMeters;
        foreach (var e in EmployeeRegistry.Instance.All)
        {
            if (e == who || !CanSpeak(e, cam, true)) continue;
            float d = Vector3.Distance(e.transform.position, who.transform.position);
            if (d < near) { near = d; other = e; }
        }
        if (other == null || s_instance == null) return false;
        Say(who, FlirtLines.Pick(FlirtLines.Tries, s_recent, Random.value));
        bool likes = FlirtLines.Click(who.Record.employeeGuid, other.Record.employeeGuid);
        s_instance._reply = FlirtLines.Pick(likes ? FlirtLines.Likes : FlirtLines.Dislikes, s_recent, Random.value);
        if (!likes) HrService.TurnedDown(who, other);
        s_instance._replyWho = other;
        s_instance._replyIn = 3f;
        return true;
    }

    /// <summary>Up to three of the guests say something about a treat.</summary>
    public static void Thank(List<EmployeeIdentity> guests, Treat t, int repeat)
    {
        var cam = Camera.main;
        var pool = new List<EmployeeIdentity>(guests);
        for (int said = 0; said < 3 && pool.Count > 0;)
        {
            int k = Random.Range(0, pool.Count);
            var e = pool[k]; pool.RemoveAt(k);
            if (cam == null || !OnScreen(e, cam)) continue;
            var tone = repeat > 0 ? RemarkTone.SameAgain : t == Treat.Donuts ? RemarkTone.Donuts : t == Treat.FamilyDay ? RemarkTone.FamilyDay
                     : EmployeeFeelings.Paid(e.Record) < TreatRules.UnderpaidBelow ? RemarkTone.UnderpaidPizza : RemarkTone.Pizza;
            Say(e, tone, Feeling.Fun);
            said++;
        }
        if (s_instance != null) s_instance._next = Mathf.Max(s_instance._next, MinGap);
    }

    /// <summary>At work, on screen, not busy with a scene. It does not matter when they last said something.</summary>
    public static bool CanSpeakUp(EmployeeIdentity e) => CanSpeak(e, Camera.main, true) && !UIModalGuard.IsBlockingWorld;

    /// <summary>One of these lines, not one heard lately. {0} = the boss's name.</summary>
    public static void SayOneOf(EmployeeIdentity e, string[] lines, string bossName)
    {
        string line = FlirtLines.Pick(lines, s_recent, Random.value);
        Say(e, line, line.Replace("{0}", string.IsNullOrWhiteSpace(bossName) ? "boss" : bossName));
        if (s_instance != null) s_instance._next = Mathf.Max(s_instance._next, 8f);
    }

    private static void Say(EmployeeIdentity e, RemarkTone tone, Feeling about)
    {
        string line = RemarkLines.Pick(tone, about, e.Record.role.Normalize(), s_recent, Random.value);
        if (line != null) Say(e, line);
    }

    private static void Say(EmployeeIdentity e, string line, string shown = null)
    {
        s_recent.Remove(line);
        s_recent.Add(line);
        if (s_recent.Count > Remember) s_recent.RemoveAt(0);
        s_spokeAt[e.Record.employeeGuid ?? ""] = Time.unscaledTime;
        WorldSpeechBubbles.Show(e.transform, shown ?? line, Mathf.Clamp(3f + line.Length * 0.05f, 4f, 8f));
    }

    private static bool CanSpeak(EmployeeIdentity e, Camera cam, bool spokeLately = false)
    {
        if (CrewStage.IsHeld(e) || HrService.IsHeld(e)) return false;   // busy with a scene
        if (e == null || e.Record == null || e.SystemManaged || JobTalkService.HasQuit(e.Record)) return false;
        if (!spokeLately && s_spokeAt.TryGetValue(e.Record.employeeGuid ?? "", out float at) && Time.unscaledTime - at < SamePersonGap) return false;
        return ShiftDutyService.IsOnProperty(e) && !AccidentService.IsDown(e) && !AmbulanceService.IsPatient(e) && OnScreen(e, cam);
    }

    /// <summary>Drawn, in the picture and near enough to read (people sitting in a car are switched off).</summary>
    private static bool OnScreen(EmployeeIdentity e, Camera cam)
    {
        if (e == null || cam == null || !e.isActiveAndEnabled) return false;
        var v = cam.WorldToViewportPoint(e.transform.position + Vector3.up * 1.6f);
        if (v.z < 1f || v.z > FarthestMeters || v.x < 0.08f || v.x > 0.92f || v.y < 0.15f || v.y > 0.88f) return false;
        bool drawn = false;
        foreach (var rend in e.GetComponentsInChildren<Renderer>()) if (rend.enabled) { drawn = true; break; }
        return drawn && !WorldSpeechBubbles.IsCovered(e.transform.position + Vector3.up * 2.4f, cam);
    }

    private static Feeling Best(EmployeeRecord r)
    {
        var best = Feeling.Safe;
        foreach (var f in EmployeeFeelings.All) if (EmployeeFeelings.Get(r, f) > EmployeeFeelings.Get(r, best)) best = f;
        return best;
    }
}
