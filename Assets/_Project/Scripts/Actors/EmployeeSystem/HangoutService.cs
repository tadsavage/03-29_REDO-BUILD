using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using Random = UnityEngine.Random;

/// <summary>
/// People with nothing to do (2026-12-27, Mr Savage: "have them hide around in the breakroom, out in the parking lot or even the bathrooms").
/// Floor crew on foot who had no job for a few game minutes go and sit in the break room, smoke by the parked cars, chat, or disappear into the bathroom.
///
/// WORK COMES FIRST: nothing here makes anybody unavailable. The job drivers go on looking for work as always; whoever takes somebody calls
/// <see cref="StopFor"/> (a claimed job, a break, a scene, a charger errand) and the spot is given up in the same frame. Anything else that takes a
/// person is noticed within half a second.
/// It is not a break: no rest, no morale, no risk, no snacks bought. Off in HAL blocks. Not saved.
/// </summary>
public class HangoutService : MonoBehaviour
{
    public static bool Enabled = true;

    private enum Phase { Idle, Walking, There }

    private sealed class State
    {
        public Phase phase;
        public HangoutSpot spot, last;
        public long since, until;
        public BreakRoom room;
        public Transform seat;         // their place in the break room
        public Vector3 at, look;
        public int tries;
        public float nextClip;
        public int priority = -1;      // their own avoidance priority while it is changed
    }

    private static HangoutService s_instance;
    private static readonly Dictionary<EmployeeIdentity, State> s_states = new();
    private float _tick;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { s_instance = null; s_states.Clear(); s_doors.Clear(); s_doorsUntil = -1f; Enabled = true; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        if (s_instance != null) return;
        var go = new GameObject("HangoutService");
        DontDestroyOnLoad(go);
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += (_, __) => s_states.Clear();
        s_instance = go.AddComponent<HangoutService>();
    }

    public static bool Active => Enabled && EmployeeFeelings.Active;

    /// <summary>For the cards; null when they are not hanging around.</summary>
    public static string Describe(EmployeeIdentity e)
    {
        if (e == null || !s_states.TryGetValue(e, out var s) || s.phase == Phase.Idle) return null;
        if (s.phase == Phase.Walking) return "No work: wandering off";
        return s.spot switch
        {
            HangoutSpot.BreakRoom => "No work: sitting around in the break room",
            HangoutSpot.Outside => BreakActivity.IsSmoker(e) ? "No work: having a smoke outside" : "No work: hanging around outside",
            HangoutSpot.Chat => "No work: chatting",
            HangoutSpot.Bathroom => "No work: hiding in the bathroom",
            _ => "No work: holding up a wall",
        };
    }

    /// <summary>They are needed: up, cigarette out, and free to go this very frame. Call it before giving them somewhere to walk to.</summary>
    public static void StopFor(EmployeeIdentity e)
    {
        if (e == null || !s_states.TryGetValue(e, out var s)) return;
        s_states.Remove(e);
        if (s.phase == Phase.Idle) return;
        LetGo(e, s);
        FreeLegs(e);
    }

    private static void LetGo(EmployeeIdentity e, State s)
    {
        var act = BreakActivity.Get(e);
        if (act != null && act.Hanging) act.Abort();   // not when a real break has the body by now
        else if (s.phase == Phase.There && !BreakService.IsOnBreak(e)) { var c = e.GetComponent<MoodClipPlayer>(); if (c != null) c.Stop(); }
        if (s.room != null && !BreakService.IsOnRealBreak(e)) s.room.Release(e);
        s.room = null; s.seat = null;
        if (s.priority >= 0 && e.GetComponent<NavMeshAgent>() is { } agent) agent.avoidancePriority = s.priority;
        s.priority = -1;
        var anim = e.GetComponent<AgentAnimation>(); if (anim != null) anim.ClearFaceOverride();
    }

    private static void FreeLegs(EmployeeIdentity e)
    {
        CrewStage.StandStill(e);
        e.GetComponent<AiNavigation>()?.SetTaskBusy(false);
    }

    private void Update()
    {
        _tick -= Time.unscaledDeltaTime;
        if (_tick > 0f || Time.timeScale <= 0f) return;
        _tick = 0.5f;
        if (!Active || EmployeeRegistry.Instance == null || ShiftDutyService.Loading || PlacementSystem.IsLoading)
        {
            if (s_states.Count > 0) foreach (var e in new List<EmployeeIdentity>(s_states.Keys)) { if (e != null) StopFor(e); }
            s_states.Clear();
            return;
        }
        long now = GameWeek.NowMinute;
        List<EmployeeIdentity> gone = null;
        foreach (var e in s_states.Keys) if (e == null) (gone ??= new()).Add(e);
        if (gone != null) foreach (var e in gone) s_states.Remove(e);

        foreach (var e in new List<EmployeeIdentity>(EmployeeRegistry.Instance.All))
        {
            if (e == null || e.Record == null) continue;
            if (!HasNothingToDo(e))
            {
                if (!s_states.TryGetValue(e, out var old)) continue;
                s_states.Remove(e);
                // Somebody else has them now and has already told their legs where to go.
                if (old.phase != Phase.Idle) { LetGo(e, old); if (e.GetComponent<AiNavigation>() is { IsSeekingEquipment: true } n) n.SetTaskBusy(false); }
                continue;
            }
            if (!s_states.TryGetValue(e, out var s)) s_states[e] = s = new State { since = now };
            Advance(e, s, now);
        }
    }

    /// <summary>Floor crew on foot, on the clock, between two jobs, and nobody else wants them.</summary>
    private static bool HasNothingToDo(EmployeeIdentity e)
    {
        if (e.SystemManaged || e.AssignedSlot != null || e.Record.role.Normalize() == EmployeeRole.Buyer || !BreakService.IsFloorCrew(e)) return false;
        if (BreakService.IsOnBreak(e) || EquipmentBattery.IsHelper(e)) return false;
        var nav = e.GetComponent<AiNavigation>();
        if (nav == null || nav.IsSeekingEquipment || nav.HasEnoughWaypoints) return false;   // waypoints: they wander along those, as the player laid them out
        var receiver = e.GetComponent<GameCore.Actors.ReceivingTaskDriver>();
        if (receiver != null && receiver.WaitingAtDock) return false;                         // the next pallet comes off the truck any moment
        return BreakService.IsBetweenJobs(e);
    }

    private static void Advance(EmployeeIdentity e, State s, long now)
    {
        var nav = e.GetComponent<AiNavigation>();
        var agent = e.GetComponent<NavMeshAgent>();
        switch (s.phase)
        {
            case Phase.Idle:
                if (nav.IsSeekingTask || (agent != null && agent.enabled && agent.velocity.sqrMagnitude > 0.04f)) { s.since = now; return; }
                if (now - s.since < HangoutRules.StandMinutes) return;
                if (agent == null || !agent.isActiveAndEnabled || !agent.isOnNavMesh) return;
                if (!FindSpot(e, s)) { s.since = now; return; }   // nowhere to go: look again in a few minutes
                s.phase = Phase.Walking; s.since = now; s.tries = 0;
                Walk(nav, s.at);
                return;

            case Phase.Walking:
                float left = SameFloor.Distance(e.transform.position, s.at);
                if (left > 1.2f)
                {
                    if (nav.IsSeekingTask && now - s.since < HangoutRules.WalkGiveUpMinutes) return;
                    if (++s.tries <= 2 && now - s.since < HangoutRules.WalkGiveUpMinutes) { Walk(nav, s.at); return; }
                    Restart(e, s, now);
                    return;
                }
                CrewStage.StandStill(e);
                s.phase = Phase.There; s.until = now + Random.Range(HangoutRules.StayMin, HangoutRules.StayMax + 1);
                // Three smokers in a narrow place once shut a fourth one in (2026-12-27): people walk past somebody who only stands there. Not where machines drive.
                if ((s.spot is HangoutSpot.Outside or HangoutSpot.BreakRoom or HangoutSpot.Bathroom) && agent != null) { s.priority = agent.avoidancePriority; agent.avoidancePriority = 99; }
                Settle(e, s);
                return;

            default:
                var act = BreakActivity.Get(e);
                bool lostSeat = s.spot == HangoutSpot.BreakRoom && (act == null || !act.Hanging);   // the room was sold, a fire took the chair
                if (now >= s.until && !lostSeat && s.spot != HangoutSpot.Bathroom && Random.value < 0.5f) { s.until = now + HangoutRules.StayMin; return; }   // comfortable here
                if (now >= s.until || lostSeat) { Restart(e, s, now - HangoutRules.StandMinutes); return; }
                if (act != null && act.Hanging) return;                                             // break room or a cigarette: BreakActivity does the rest
                var clips = MoodClipPlayer.For(e);
                if (clips.IsPlaying || Time.time < s.nextClip) return;
                var clip = Clip(s.spot);
                if (clip != null) clips.Play(clip, Mathf.Clamp(clip.length, 4f, 12f));
                s.nextClip = Time.time + Random.Range(1f, 5f);
                return;
        }
    }

    private static AnimationClip Clip(HangoutSpot spot) => spot is HangoutSpot.Chat or HangoutSpot.Outside
        ? MoodClipLibrary.Exact(Random.value < 0.5f ? "Talking" : "Talking At Watercooler")
        : MoodClipLibrary.Exact(Random.value < 0.5f ? "Listening To Music" : "Standing");

    private static void Restart(EmployeeIdentity e, State s, long idleSince)
    {
        LetGo(e, s); FreeLegs(e);
        s.phase = Phase.Idle; s.last = s.spot; s.spot = HangoutSpot.None; s.since = idleSince;
    }

    private static void Walk(AiNavigation nav, Vector3 to)
    {
        nav.CancelSeekPosition(); nav.SetTaskBusy(true);
        nav.SeekPosition(to, () => { });
    }

    private static void Settle(EmployeeIdentity e, State s)
    {
        if (s.spot == HangoutSpot.BreakRoom) { BreakActivity.For(e).HangIn(s.room, s.seat); Say(e, s.spot); return; }
        e.GetComponent<AgentAnimation>()?.FaceTowards(s.look);
        if (BreakActivity.IsSmoker(e) && HangoutRules.MaySmoke(s.spot)) BreakActivity.For(e).HangSmoke();
        // Company: whoever stands there already turns round to them.
        if (s.spot is HangoutSpot.Chat or HangoutSpot.Outside)
            foreach (var kv in s_states)
                if (kv.Key != null && kv.Key != e && kv.Value.phase == Phase.There && kv.Value.spot != HangoutSpot.BreakRoom && SameFloor.Distance(kv.Key.transform.position, s.at) < 2.2f)
                { kv.Value.look = e.transform.position; kv.Key.GetComponent<AgentAnimation>()?.FaceTowards(kv.Value.look); }
        Say(e, s.spot);
    }

    private static void Say(EmployeeIdentity e, HangoutSpot spot)
    {
        if (Random.value < 0.35f && !ShiftDutyService.IsHome(e)) WorldSpeechBubbles.Show(e.transform, HangoutLines.For(spot, BreakActivity.IsSmoker(e)), 4f);
    }

    // ── finding a spot ──────────────────────────────────────────────────────────

    private static bool FindSpot(EmployeeIdentity e, State s)
    {
        bool smoker = BreakActivity.IsSmoker(e);
        var open = new List<HangoutSpot>();
        if (FreeRoom(e) != null) open.Add(HangoutSpot.BreakRoom);
        open.Add(HangoutSpot.Outside);
        if (Buddy(e) != null) open.Add(HangoutSpot.Chat);
        if (FreeBathroom(e) != null) open.Add(HangoutSpot.Bathroom);
        while (open.Count > 0)
        {
            var spot = HangoutRules.Pick(open, smoker, s.last, Random.value);
            if (spot == HangoutSpot.None) break;
            if (Try(e, s, spot)) { s.spot = spot; return true; }
            open.Remove(spot);
        }
        if (!Try(e, s, HangoutSpot.Wall)) return false;
        s.spot = HangoutSpot.Wall;
        return true;
    }

    private static bool Try(EmployeeIdentity e, State s, HangoutSpot spot)
    {
        switch (spot)
        {
            case HangoutSpot.BreakRoom:
                var room = FreeRoom(e);
                if (room == null || !room.TryTakeSpot(e, e.transform.position, out var place)) return false;
                if (Reach(e, place.position, 1f) is not { } p) { room.Release(e); return false; }
                s.room = room; s.seat = place; s.at = p; s.look = p + place.forward;
                return true;

            case HangoutSpot.Outside:
                // Company first: smokers stand together.
                if (Random.value < 0.6f)
                    foreach (var kv in s_states)
                        if (kv.Key != null && kv.Key != e && kv.Value.spot == HangoutSpot.Outside && kv.Value.phase == Phase.There && Beside(e, s, kv.Key.transform.position)) return true;
                return ByTheCars(e, s) || Wall(e, s, outside: true);

            case HangoutSpot.Chat:
                var buddy = Buddy(e);
                return buddy != null && Beside(e, s, buddy.transform.position);

            case HangoutSpot.Bathroom:
                var bath = FreeBathroom(e);
                if (bath == null || Reach(e, bath.Middle, 1f) is not { } m) return false;
                s.at = m; s.look = m + bath.Out;
                return true;

            default:
                return Wall(e, s, outside: false);
        }
    }

    /// <summary>On the painted line between two cars, at the closed end of the bay, where no car drives. Only when the lot is not too far.</summary>
    private static bool ByTheCars(EmployeeIdentity e, State s)
    {
        var bays = new List<ParkingStall>();
        foreach (var b in ParkingStall.All) if (b != null && b.IsReal && (b.Center - e.transform.position).sqrMagnitude < HangoutRules.MaxWalk * HangoutRules.MaxWalk) bays.Add(b);
        for (int i = 0; i < 6 && bays.Count > 0; i++)
        {
            int k = Random.Range(0, bays.Count);
            var bay = bays[k]; bays.RemoveAt(k);
            var want = bay.Center + bay.Lateral * (bay.width * 0.5f) + bay.Forward * (bay.depth * 0.5f - 0.9f);
            if (Reach(e, want, 0.4f) is not { } p || Taken(e, p)) continue;
            s.at = p; s.look = p - bay.Forward * 3f;
            return true;
        }
        return false;
    }

    /// <summary>An arm's length from somebody, on whichever side is free.</summary>
    private static bool Beside(EmployeeIdentity e, State s, Vector3 other)
    {
        float turn = Random.Range(0f, 360f);
        for (int i = 0; i < 6; i++)
        {
            var want = other + Quaternion.Euler(0f, turn + i * 60f, 0f) * Vector3.forward * 1.35f;
            if (InTheWay(want) || Reach(e, want, 0.5f) is not { } p || Taken(e, p)) continue;
            s.at = p; s.look = other;
            return true;
        }
        return false;
    }

    /// <summary>Back to a wall, inside or on the outer side of the building.</summary>
    private static bool Wall(EmployeeIdentity e, State s, bool outside)
    {
        var roof = GameCore.Building.Roof.RoofService.Instance;
        if (outside && roof == null) return false;
        var walls = new List<Vector3>();
        foreach (var w in PlacedObjectRegistry.All)
        {
            if (w == null || w.data == null || w.data.category != "Walls" || w.level != 0) continue;
            string n = w.data.objName ?? w.name;
            if (n.Contains("Door") || n.Contains("Entrance") || n.Contains("Gate")) continue;
            var at = PatrolStops.Middle(w);
            float d = SameFloor.Distance(new Vector3(at.x, e.transform.position.y, at.z), e.transform.position);
            if (d > 2f && d < (outside ? 45f : 25f)) walls.Add(new Vector3(at.x, e.transform.position.y, at.z));
        }
        for (int i = 0; i < 12 && walls.Count > 0; i++)
        {
            int k = Random.Range(0, walls.Count);
            var wall = walls[k]; walls.RemoveAt(k);
            var way = e.transform.position - wall; way.y = 0f;
            way = Mathf.Abs(way.x) > Mathf.Abs(way.z) ? new Vector3(Mathf.Sign(way.x), 0f, 0f) : new Vector3(0f, 0f, Mathf.Sign(way.z));
            var want = wall + way * 1.1f;
            if (outside)
            {
                bool found = false;
                for (int q = 0; q < 4 && !found; q++)
                {
                    way = Quaternion.Euler(0f, q * 90f, 0f) * Vector3.forward;
                    want = wall + way * 1.6f;
                    found = !roof.IsUnderRoof(want) && !roof.IsUnderRoof(want + way * 1.5f) && roof.IsUnderRoof(wall - way * 1.6f);
                }
                if (!found || NearDock(want)) continue;
            }
            if (InTheWay(want) || Reach(e, want, outside ? 1.3f : 0.5f) is not { } p || InTheWay(p) || Taken(e, p) || (outside && roof.IsUnderRoof(p))) continue;
            s.at = p; s.look = p + way * 3f;   // back to the wall
            return true;
        }
        return false;
    }

    private static BreakRoom FreeRoom(EmployeeIdentity e)
    {
        BreakRoom best = null; float least = float.MaxValue;
        foreach (var r in BreakRoom.All)
        {
            if (r == null || r.FreeSpots < 2) continue;   // always a place left for somebody on a real break
            float d = (r.transform.position - e.transform.position).sqrMagnitude;
            if (d < least) { least = d; best = r; }
        }
        return best;
    }

    /// <summary>Where the trailers back in.</summary>
    private static bool NearDock(Vector3 p)
    {
        foreach (var d in DockSlot.All) if (d != null && (d.transform.position - p).sqrMagnitude < 36f) return true;
        return false;
    }

    /// <summary>Asphalt, parking bays and everything off the lot. (YardRoadService.IsDrivable also says yes to the warehouse floor.)</summary>
    private static bool OnRoad(Vector3 p)
    {
        var grid = SceneLookup.Grid;
        if (grid == null) return true;
        var cell = grid.WorldToCell(p);
        if (!grid.IsInsideGrid(cell)) return true;
        var list = grid.GetObjectsInCell(cell);
        if (list != null) foreach (var o in list) if (o.instance != null && o.instance.activeSelf && YardRoadService.IsVehicleSurface(o.data)) return true;
        return false;
    }

    /// <summary>One at a time: the others still need to get to the toilets.</summary>
    private static Bathroom FreeBathroom(EmployeeIdentity e)
    {
        foreach (var kv in s_states) if (kv.Key != e && kv.Value.spot == HangoutSpot.Bathroom && kv.Value.phase != Phase.Idle) return null;
        foreach (var b in Bathroom.All) if (b != null && b.AnyWorking) return b;
        return null;
    }

    /// <summary>The nearest other person with nothing to do, standing where talking is in nobody's way.</summary>
    private static EmployeeIdentity Buddy(EmployeeIdentity e)
    {
        EmployeeIdentity best = null; float least = 25f;
        foreach (var kv in s_states)
        {
            var o = kv.Key;
            if (o == null || o == e || kv.Value.phase == Phase.Walking || kv.Value.spot is HangoutSpot.BreakRoom or HangoutSpot.Bathroom) continue;
            float d = SameFloor.Distance(o.transform.position, e.transform.position);
            if (d < least && !InTheWay(o.transform.position)) { least = d; best = o; }
        }
        return best;
    }

    private static bool Taken(EmployeeIdentity e, Vector3 p)
    {
        foreach (var kv in s_states)
            if (kv.Key != null && kv.Key != e && kv.Value.phase != Phase.Idle && SameFloor.Distance(kv.Value.at, p) < 0.9f) return true;
        return false;
    }

    private static readonly List<Vector3> s_doors = new();
    private static float s_doorsUntil = -1f;

    /// <summary>Somebody chatting in a doorway holds up everybody who wants through (2026-12-27).</summary>
    private static bool NearDoor(Vector3 p)
    {
        if (Time.unscaledTime >= s_doorsUntil || s_doorsUntil > Time.unscaledTime + 30f)
        {
            s_doorsUntil = Time.unscaledTime + 10f;
            s_doors.Clear();
            foreach (var o in PlacedObjectRegistry.All)
                if (o != null && o.data != null && ((o.data.objName ?? "").Contains("Door") || (o.data.objName ?? "").Contains("Entrance") || o.name.Contains("Entrance"))) s_doors.Add(PatrolStops.Middle(o));
        }
        foreach (var d in s_doors) if (Mathf.Abs(d.y - p.y) < 3f && new Vector2(d.x - p.x, d.z - p.z).sqrMagnitude < HangoutRules.DoorGap * HangoutRules.DoorGap) return true;
        return false;
    }

    /// <summary>Doorways, lanes, the strip behind the dock doors, aisles, chargers and the road belong to the machines and trucks.</summary>
    private static bool InTheWay(Vector3 p)
    {
        if (NearDoor(p)) return true;
        var grid = SceneLookup.Grid;
        if (grid != null)
        {
            var cell = grid.WorldToCell(p);
            if (LaneNamingService.TryGetSlot(cell, out _) || DockApron.ContainsCell(cell)) return true;
        }
        return GameCore.Actors.OrderSelectionTaskDriver.InAnyAisle(p, out _) || PalletJackParkingSpot.StationWithin(p, 3f) != null || OnRoad(p);
    }

    /// <summary>A point they can walk to and that is not too far on foot.</summary>
    private static Vector3? Reach(EmployeeIdentity e, Vector3 at, float range)
    {
        if ((at - e.transform.position).sqrMagnitude > HangoutRules.MaxWalk * HangoutRules.MaxWalk) return null;
        var agent = e.GetComponent<NavMeshAgent>();
        var f = new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = NavMesh.AllAreas };
        if (!NavMesh.SamplePosition(at, out var hit, range, f)) return null;
        var path = new NavMeshPath();
        if (!NavMesh.CalculatePath(e.transform.position, hit.position, f, path) || path.status != NavMeshPathStatus.PathComplete) return null;
        float len = 0f;
        var c = path.corners;
        for (int i = 1; i < c.Length; i++) len += Vector3.Distance(c[i - 1], c[i]);
        return len <= HangoutRules.MaxWalk ? hit.position : null;
    }
}
