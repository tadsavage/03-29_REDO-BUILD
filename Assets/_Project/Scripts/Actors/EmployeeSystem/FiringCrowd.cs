using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// The walk of shame (2026-12-23). Somebody is fired: the people nearby put down what they are doing, line the way to the door and clap, laugh, shadow-box,
/// swear at the office or walk out with their friend, depending on how much the person was liked (<see cref="HrRules.CrowdFor"/>). About ten game minutes.
/// </summary>
public static class FiringCrowd
{
    private const int Most = 12, Minutes = 14;
    private const float Range = 38f;
    public const float PackUpMin = 5f, PackUpMax = 25f, WalkSpeed = 1.6f;   // the fired one waits for the crowd, but not for ever
    private const float Stretch = 13f;   // metres of their way out that people line

    private static readonly List<CrewStage.Part> s_people = new();

    /// <summary>Most of the people who are coming have found their place.</summary>
    public static bool Gathered
    {
        get
        {
            int here = 0, coming = 0;
            foreach (var p in s_people) if (!p.Over) { if (p.There) here++; else coming++; }
            return here >= coming * 2;
        }
    }

    private static readonly string[] Cheers =
    {
        "Byeee!", "Don't let the dock door hit you in the ass!", "I call their locker!", "Best day of the year!", "Who's got the cake?", "Finally!", "Leave the badge, take the smell!", "Na na na na, hey hey hey!",
        "I'm not crying. I'm sweating from joy.", "One less in the pizza line!", "Ding dong!", "Somebody play some music!", "Hold on, I'm filming this.", "Send us a postcard! Actually, don't.", "I owe Dave twenty bucks.",
    };
    private static readonly string[] Watches =
    {
        "Damn.", "Who's next?", "Well. More overtime for me.", "Did they get to keep the boots?", "Five bucks says they key a car.", "Act busy. ACT BUSY.", "I never learned their name.", "Is their lunch still in the fridge?",
        "That's rough.", "I'd have quit first.", "They still have my charger.", "Nobody make eye contact.",
    };
    private static readonly string[] Angry =
    {
        "That's bullshit!", "They were the only one who worked here!", "Fire the damn boss!", "You'll regret this!", "Shame on you!", "Who signs this crap?", "HR can kiss my ass!", "We see you up there!", "Best one we had!",
        "Un-be-lievable.", "Fire me too, why don't you!", "Hey office! Up yours!",
    };
    private static readonly string[] Protests =
    {
        "If they go, I go!", "Not without my buddy.", "I need a day. Or a week.", "Work your own damn dock!", "This place just lost its heart.", "I'm too angry to lift.", "Get your hands off my friend!", "We should all walk!",
    };

    /// <summary>Called when somebody is fired, before they are off the list. True = people are coming to watch.</summary>
    public static bool Begin(EmployeeIdentity e)
    {
        if (e == null || e.Record == null || e.SystemManaged || !EmployeeFeelings.Active || ShiftDutyService.IsHome(e)) return false;
        var r = e.Record;
        var crowd = HrRules.CrowdFor(HrService.Liked(r));
        var (morale, fun) = HrRules.CrowdEffect(crowd);
        Vector3 way = ShiftDutyService.WayOut(e);
        var spots = Spots(e, way);
        s_people.Clear();
        var body = e.transform;
        Vector3 last = body.position;
        System.Func<Vector3> them = () => { if (body != null) last = body.position; return last; };
        var office = Object.FindAnyObjectByType<HrOffice>();

        var near = new List<EmployeeIdentity>();
        foreach (var o in EmployeeRegistry.Instance.All)
        {
            if (o == null || o == e || o.Record == null || o.SystemManaged || ShiftDutyService.IsHome(o)) continue;
            if (morale != 0f) EmployeeMorale.Change(o, morale, $"{r.employeeName} was fired", show: false);
            if (fun != 0f) EmployeeFeelings.Add(o, Feeling.Fun, fun);
            if (crowd >= HrRules.Crowd.Angry) EmployeeFeelings.Add(o, Feeling.Safe, crowd == HrRules.Crowd.Protests ? -5f : -3f);
            if (o.Record.role != EmployeeRole.HR && BreakService.IsFloorRole(o.Record.role) && CrewStage.Available(o) && (o.transform.position - last).magnitude < Range) near.Add(o);
        }
        near.Sort((a, b) => (a.transform.position - last).sqrMagnitude.CompareTo((b.transform.position - last).sqrMagnitude));
        int most = crowd == HrRules.Crowd.Watches ? 4 : Most, came = 0;
        for (int i = 0; i < near.Count && came < most; i++)
        {
            var o = near[i];
            Vector3? at = null;
            for (int k = 0; k < spots.Count && at == null; k++)   // closest to the fired one first, so it is a crowd and not a scatter
            {
                at = CrewStage.Reachable(o, spots[k], 1.5f);
                if (at != null) spots.RemoveAt(k);
            }
            if (at == null) continue;
            var (clips, lines) = crowd switch
            {
                HrRules.Crowd.Cheers => (came % 4 == 3 ? new[] { "Silly Dancing", "Boxing" } : new[] { "Clapping", "Laughing", "Cheering", "Waving" }, Cheers),
                HrRules.Crowd.Watches => (came % 3 == 2 ? new[] { "Boxing", "Bouncing Fight Idle" } : new[] { "Standing", "Arm Stretching", "Shoulder Rubbing" }, Watches),
                HrRules.Crowd.Angry => (new[] { "Yelling", "Standing Arguing", "Angry", "Banging Fist" }, Angry),
                _ => (new[] { "Yelling", "Defeated", "Angry", "Insult" }, Protests),
            };
            // Every other angry one yells at the office instead of looking at their friend.
            bool atOffice = crowd >= HrRules.Crowd.Angry && office != null && came % 2 == 1;
            var p = new CrewStage.Part
            {
                e = o, spot = at.Value, look = atOffice ? () => office != null ? office.transform.position : last : them, clips = clips, lines = lines,
                minutes = Minutes, patience = 2, what = $"Watching {r.employeeName} leave", lineGap = 10f,
            };
            if (CrewStage.Join(p)) { came++; s_people.Add(p); }
        }

        int walked = crowd == HrRules.Crowd.Protests ? FriendsWalkOut(e) : 0;
        SystemsLogWindow.Log(crowd switch
        {
            HrRules.Crowd.Cheers => $"{r.employeeName} is out, and the crew is having a great time about it.",
            HrRules.Crowd.Watches => $"{r.employeeName} is out. A few people stop to look.",
            HrRules.Crowd.Angry => $"The crew liked {r.employeeName}. They are not happy with you.",
            _ => $"Everybody loved {r.employeeName}. {(walked > 0 ? $"{walked} {(walked == 1 ? "person goes" : "people go")} home in protest." : "The floor is furious.")}",
        });
        return came > 0;
    }

    /// <summary>The two best friends (they get on, and are in a good enough mood to care) go home for the day. Never the last one who can do a job.</summary>
    private static int FriendsWalkOut(EmployeeIdentity e)
    {
        int n = 0; long now = GameWeek.NowMinute;
        foreach (var o in new List<EmployeeIdentity>(EmployeeRegistry.Instance.All))
        {
            if (n >= 2) break;
            if (o == e || o == null || o.Record == null || !BreakService.IsFloorRole(o.Record.role) || !CrewStage.Available(o) || HrService.OnlyOneFor(o, now)) continue;
            if (!FlirtLines.Click(o.Record.employeeGuid, e.Record.employeeGuid)) continue;
            n++;
            WorldSpeechBubbles.Show(o.transform, Protests[Random.Range(0, Protests.Length)], 5f);
            EmployeeCareer.Note(o.Record, $"Went home in protest when {e.Record.employeeName} was fired", 2);
            EmployeeOvertimeService.SendHomeNow(o.Record, now);
        }
        return n;
    }

    /// <summary>Both sides of the first stretch of their way out, 2.6 m off it, two steps apart.</summary>
    private static List<Vector3> Spots(EmployeeIdentity e, Vector3 way)
    {
        var spots = new List<Vector3>();
        var agent = e.GetComponent<NavMeshAgent>();
        var f = new NavMeshQueryFilter { agentTypeID = agent != null ? agent.agentTypeID : 0, areaMask = NavMesh.AllAreas };
        var path = new NavMeshPath();
        Vector3 from = e.transform.position;
        Vector3[] c = NavMesh.CalculatePath(from, way, f, path) && path.corners.Length > 1 ? path.corners : new[] { from, from + e.transform.forward * 12f };
        float walked = 0f, next = 1.5f;
        for (int i = 1; i < c.Length && next < Stretch; i++)
        {
            Vector3 d = c[i] - c[i - 1]; float len = d.magnitude;
            if (len < 0.01f) continue;
            d /= len;
            Vector3 side = Vector3.Cross(Vector3.up, d).normalized * 2.6f;
            for (; next < walked + len && next < Stretch; next += 1.6f)
            {
                Vector3 at = c[i - 1] + d * (next - walked);
                spots.Add(at + side); spots.Add(at - side);
            }
            walked += len;
        }
        return spots;
    }
}
