using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;
using Act = GuardPoses.Act;
using Kind = GuardProps.Kind;

/// <summary>The nine things a guard does. Every one may be cut off at any moment: what it holds is let go in <c>EndBit</c>.</summary>
public partial class SecurityGuardPatrol
{
    private static WaitForSeconds Wait(float s) => new(s);

    private IEnumerator Perform(GuardBit bit) => bit switch
    {
        GuardBit.SpeedTrap => SpeedTrap(), GuardBit.BollardSalute => Salute(), GuardBit.Notepad => Notes(), GuardBit.SneakySmoke => Smoke(), GuardBit.BreakRoomSniff => Sniff(),
        GuardBit.ClumsyNightstick => Nightstick(), GuardBit.CartoonStealth => Stealth(), GuardBit.BadgeInspection => Badge(), _ => Confiscate(),
    };

    // ── Try-Hard ──────────────────────────────────────────────────────────────────────────────────────────

    private readonly Dictionary<Transform, Vector3> _before = new();

    /// <summary>Floor beside a rack, or beside a dock door. About one rack in three has nothing but cut-off floor next to it: try a few.</summary>
    private Vector3? BesideRack(out Vector3 look)
    {
        look = default;
        for (int i = 0; i < 8; i++)
        {
            Component c = i < 6 ? PatrolStops.Rack() : null;
            if (c == null) c = PatrolStops.Door();
            if (c == null) continue;
            look = PatrolStops.Middle(c);
            if (CrewStage.Reachable(_e, look, 3f) is { } spot) return spot;
        }
        return null;
    }

    /// <summary>Everybody who could be going somewhere: machines with a driver, people on foot.</summary>
    private List<(Transform t, EmployeeIdentity who)> Traffic()
    {
        var all = new List<(Transform, EmployeeIdentity)>();
        foreach (var m in MHEOperatorSlot.All) if (m != null && m.OperatorAboard) all.Add((m.transform, m.CurrentOperator));
        foreach (var w in EmployeeRegistry.Instance.All) if (w != null && w != _e && w.AssignedSlot == null && w.Record != null && BreakService.IsFloorCrew(w) && HrService.OnTheClock(w)) all.Add((w.transform, w));
        return all;
    }

    private Transform SomebodyMoving()
    {
        Transform pick = null; int n = 0;
        foreach (var (t, who) in Traffic()) if ((t.position - transform.position).sqrMagnitude < D.workerRange * D.workerRange && MayBother(who) && Random.Range(0, ++n) == 0) pick = t;
        return pick;
    }

    private IEnumerator SpeedTrap()
    {
        var target = SomebodyMoving();
        if (target == null) yield break;
        var off = Random.insideUnitCircle.normalized * 5f;
        if (CrewStage.Reachable(_e, target.position + new Vector3(off.x, 0f, off.y), 3f) is not { } spot) yield break;
        yield return Walk(spot);
        if (!_there) yield break;
        Icon("IconRadar"); Say(GuardLines.Trap);
        _poses.Do(Act.Radar); _poses.Right = Take(Kind.RadarGun);
        _before.Clear();
        float until = Time.time + D.trapSeconds, last = Time.time; int tickets = 0;
        while (Time.time < until && tickets < 2)
        {
            yield return Wait(0.25f);
            float dt = Mathf.Max(0.01f, Time.time - last); last = Time.time;
            Transform best = null; EmployeeIdentity driver = null; float fast = 0.4f;
            foreach (var (t, who) in Traffic())
            {
                bool known = _before.TryGetValue(t, out var was); _before[t] = t.position;
                if (!known || SameFloor.Distance(t.position, transform.position) > D.trapRange) continue;
                float v = (t.position - was).magnitude / dt;
                if (v > fast && v < 12f && MayBother(who)) { fast = v; best = t; driver = who; }
            }
            if (best == null) continue;
            for (float aim = 0f; aim < 0.8f && best != null; aim += Time.deltaTime) { Face(best.position); yield return null; }
            if (best == null || driver == null) continue;
            GuardProps.Sound("RadarBeep", transform.position); StartCoroutine(Flash());
            Say(GuardPatrolRules.SpeedTicket(GuardPatrolRules.Mph(fast), D.speedLimitMph));
            yield return Wait(1.3f);
            Hit(driver, Feeling.Appreciated, GuardLines.Speeding);
            tickets++;
            yield return Wait(2.5f);
        }
        if (tickets == 0) { Say(GuardLines.NothingCaught); yield return Wait(2f); }
    }

    private IEnumerator Flash()
    {
        var go = new GameObject("Radar flash"); _props.Add(go.transform);
        go.transform.position = transform.TransformPoint(new Vector3(0.1f, 1.45f, 0.75f));
        var l = go.AddComponent<Light>(); l.type = LightType.Point; l.range = 6f; l.shadows = LightShadows.None;
        for (float t = 0f; t < 0.35f && go != null; t += Time.deltaTime) { l.intensity = 9f * (1f - t / 0.35f); yield return null; }
        if (go != null) Destroy(go);
    }

    private IEnumerator Salute()
    {
        var b = PatrolStops.Barrier();
        if (b == null) yield break;
        var mid = PatrolStops.Middle(b);
        Vector3 from = transform.position - mid; from.y = 0f;
        if (CrewStage.Reachable(_e, mid + (from.sqrMagnitude > 0.1f ? from.normalized : Vector3.forward) * 1.4f, 2f) is not { } spot) yield break;
        yield return Walk(spot);
        if (!_there) yield break;
        Face(mid); Icon("IconSalute");
        yield return Wait(0.7f);
        _poses.Do(Act.Salute);
        yield return Wait(0.8f);
        Say(GuardLines.Salute);
        yield return Wait(D.saluteSeconds);
        _poses.Do(Act.None);
        yield return Wait(0.5f);
    }

    private IEnumerator Notes()
    {
        var w = Somebody(); Vector3 look;
        if (w != null && Claim(w))
        {
            yield return WalkUpTo(w, 2.2f);
            if (!_there) yield break;
            Stop(w); look = w.transform.position;
        }
        else
        {
            if (BesideRack(out look) is not { } spot) yield break;
            yield return Walk(spot);
            if (!_there) yield break;
            w = null;
        }
        Face(look); Icon("IconNotepad");
        yield return Wait(0.5f);
        Say(GuardLines.Look);
        _poses.Do(Act.Magnify); _poses.Right = Take(Kind.Magnifier);
        yield return Wait(D.inspectSeconds);
        Destroy(_poses.Right.gameObject);
        _poses.Do(Act.Write); _poses.Right = Take(Kind.Pencil); _poses.Left = Take(Kind.Notepad);
        GuardProps.Sound("Scribble", transform.position);
        yield return Wait(D.writeSeconds * 0.4f);
        Say(GuardLines.WriteUp);
        yield return Wait(D.writeSeconds * 0.35f);
        if (w != null) Hit(w, Feeling.Appreciated, GuardLines.Annoyed);
        GuardProps.Sound("Scribble", transform.position);
        yield return Wait(D.writeSeconds * 0.25f + (w != null ? 2f : 0f));
    }

    // ── Slacker ───────────────────────────────────────────────────────────────────────────────────────────

    /// <summary>Somebody who could see it: a person, or a machine on the move.</summary>
    private bool SomebodyNear(Vector3 at, float range)
    {
        foreach (var w in EmployeeRegistry.Instance.All)
            if (w != null && w != _e && w.Record != null && !ShiftDutyService.IsHome(w) && SameFloor.Distance(w.transform.position, at) < range) return true;
        foreach (var m in MHEOperatorSlot.All) if (m != null && m.OperatorAboard && SameFloor.Distance(m.transform.position, at) < range) return true;
        return false;
    }

    private IEnumerator Smoke()
    {
        Vector3? spot = null;
        for (int i = 0; i < 8 && spot == null; i++)
        {
            Component c = i < 2 && WasteService.Door > 0 ? DockSlot.All.Find(d => d != null && d.HasDumpster) : i < 5 ? PatrolStops.Barrier() : null;
            if (c == null) c = PatrolStops.Rack();
            if (c == null) c = PatrolStops.Door();
            if (c == null) yield break;
            var off = Random.insideUnitCircle.normalized * 2.5f;
            var at = PatrolStops.Middle(c) + new Vector3(off.x, 0f, off.y);
            if (!SomebodyNear(at, D.smokeAlarmRange + 2f)) spot = CrewStage.Reachable(_e, at, 3f);
        }
        if (spot == null) yield break;
        yield return Walk(spot.Value);
        if (!_there) yield break;
        Icon("IconSmoke"); Say(GuardLines.Smoke);
        var cig = BreakProps.MakeCigarette(); cig.localScale *= 1.7f; _props.Add(cig);      // bigger than life: it is the joke
        _poses.Do(Act.Smoke); _poses.Right = cig;
        FireService.Cigarette(_e, 1.5f);
        float start = Time.time; bool caught = false;
        while (Time.time - start < D.smokeSeconds && !caught) { yield return Wait(0.3f); caught = Time.time - start > 3f && SomebodyNear(transform.position, D.smokeAlarmRange); }
        if (caught)
        {
            var s = EmoteLibrary.Get("emote_exclamations"); if (s != null) _bubble.SetPriority(s);
            Say(GuardLines.Caught);
        }
        _poses.Right = null;
        Vector3 from = cig.position, to = transform.TransformPoint(new Vector3(0.10f, 0.02f, 0.30f));
        _poses.Do(Act.Stomp);
        for (float t = 0f; t < 0.3f; t += Time.deltaTime) { cig.position = Vector3.Lerp(from, to, t / 0.3f); cig.Rotate(700f * Time.deltaTime, 0f, 0f); yield return null; }
        cig.SetPositionAndRotation(to, Quaternion.Euler(90f, Random.Range(0f, 360f), 0f));
        for (int i = 0; i < 4; i++) { GuardProps.Sound("Stomp", transform.position); if (i == 1) foreach (Transform ember in cig) ember.gameObject.SetActive(false); yield return Wait(0.45f); }
        _poses.Do(Act.None);
        if (caught) { Icon("IconSmoke"); _poses.Do(Act.Salute); yield return Wait(2f); } else { Say(GuardLines.SmokedInPeace); yield return Wait(1.5f); }
    }

    private IEnumerator Sniff()
    {
        if (BreakRoom.All.Count == 0) yield break;
        var room = BreakRoom.All[Random.Range(0, BreakRoom.All.Count)];
        Vector3 look = room.Mugs.Count > 0 ? room.Mugs[Random.Range(0, room.Mugs.Count)].HomeCenter : PatrolStops.Middle(room);
        look.y = room.transform.position.y;
        if (CrewStage.Reachable(_e, room.StandPointNear(look), 1.5f) is not { } spot) yield break;
        yield return Walk(spot);
        if (!_there || room == null) yield break;
        Face(look); Icon("IconSniff");
        yield return Wait(0.5f);
        _poses.Do(Act.Sniff); GuardProps.Sound("Sniff", transform.position);
        yield return Wait(D.sniffSeconds * 0.35f);
        Say(GuardLines.Sniff);
        yield return Wait(D.sniffSeconds * 0.35f);
        GuardProps.Sound("Sniff", transform.position);
        int n = 0;
        foreach (var w in new List<EmployeeIdentity>(EmployeeRegistry.Instance.All))
            if (n < 2 && w != null && w != _e && w.Record != null && BreakService.IsOnRealBreak(w) && MayBother(w) && SameFloor.Distance(w.transform.position, transform.position) < 5f) { n++; Hit(w, Feeling.Fun, GuardLines.OnBreak); yield return Wait(1f); }
        yield return Wait(D.sniffSeconds * 0.3f);
    }

    private IEnumerator Nightstick()
    {
        // where somebody can see it, if there is anybody
        var fan = Somebody();
        if (fan != null && CrewStage.Reachable(_e, fan.transform.position + (transform.position - fan.transform.position).normalized * 4f, 2.5f) is { } spot) { yield return Walk(spot); if (fan != null) Face(fan.transform.position); yield return Wait(0.4f); }
        Icon("IconBaton"); Say(GuardLines.Twirl);
        _poses.Do(Act.Nightstick);
        yield return Wait(GuardPoses.NightstickSeconds - 2.6f);
        foreach (var w in EmployeeRegistry.Instance.All)
            if (w != null && w != _e && BreakService.IsFloorCrew(w) && HrService.OnTheClock(w) && SameFloor.Distance(w.transform.position, transform.position) < 9f)
            {
                WorldSpeechBubbles.Show(w.transform, GuardLines.Pick(GuardLines.Laugh), 3f);
                break;
            }
        Say(GuardLines.Dropped);
        yield return Wait(2.8f);
    }

    // ── Paranoid ──────────────────────────────────────────────────────────────────────────────────────────

    private IEnumerator Stealth()
    {
        Icon("IconSneak");
        var w = Somebody();
        if (w != null && Claim(w))
        {
            yield return WalkUpTo(w, 1.9f, true);
            if (!_there) yield break;
            Face(w.transform.position); Stop(w);
            GuardProps.Sound("Whistle", transform.position);
            _poses.Do(Act.Halt); Say(GuardLines.Boo);
            yield return Wait(0.6f);
            Hit(w, Feeling.Appreciated, GuardLines.Startled, "Surprised");
            yield return Wait(3f);
            yield break;
        }
        if (BesideRack(out _) is not { } spot) yield break;
        var way = new UnityEngine.AI.NavMeshPath();                                    // only the last eight metres on tip-toe
        if (_agent.CalculatePath(spot, way) && way.corners.Length > 1)
        {
            float left = 8f; Vector3 start = spot;
            for (int i = way.corners.Length - 1; i > 0 && left > 0f; i--) { float d = Vector3.Distance(way.corners[i], way.corners[i - 1]); start = Vector3.MoveTowards(way.corners[i], way.corners[i - 1], left); left -= d; }
            if (left <= 0f) yield return Walk(start);
        }
        _poses.Do(Act.Sneak); Say(GuardLines.Creep);
        yield return Walk(spot, true);
        _poses.Do(Act.None);
        Say(GuardLines.AllClear);
        yield return Wait(2f);
    }

    private IEnumerator Badge()
    {
        var w = Somebody();
        if (!Claim(w)) yield break;
        yield return WalkUpTo(w, 2.4f);
        if (!_there) yield break;
        Face(w.transform.position); Stop(w); Icon("IconBadge");
        GuardProps.Sound("Whistle", transform.position);
        _poses.Do(Act.Halt); Say(GuardLines.Halt, w);
        yield return Wait(1.8f);
        if (w == null) yield break;
        if (_held != null && !_held.Over)                                              // right up to their chest
        {
            _poses.Do(Act.None);
            Vector3 gap = transform.position - w.transform.position; gap.y = 0f;
            if (CrewStage.Reachable(_e, w.transform.position + gap.normalized * 0.95f, 0.8f) is { } close) yield return Walk(close);
            if (w == null) yield break;
            Face(w.transform.position);
        }
        _poses.Do(Act.Magnify); _poses.Right = Take(Kind.Magnifier);
        yield return Wait(D.inspectSeconds);
        Say(GuardLines.BadBadge, w);
        yield return Wait(1.5f);
        Hit(w, Feeling.Appreciated, GuardLines.Annoyed);
        yield return Wait(3f);
    }

    private IEnumerator Confiscate()
    {
        var w = Somebody();
        if (!Claim(w)) yield break;
        yield return WalkUpTo(w, 2f);
        if (!_there) yield break;
        Face(w.transform.position); Stop(w); Icon("IconConfiscate");
        bool cone = Random.value < 0.3f;
        var loot = Take(cone ? Kind.Cone : Kind.Soda);                                 // out of thin air: never anything the player paid for
        GuardProps.Sound("Whistle", transform.position);
        _poses.Do(Act.Halt); Say(cone ? GuardLines.Cone : GuardLines.Soda);
        Animator body = null;
        foreach (var a in w.GetComponentsInChildren<Animator>()) if (a.isHuman && a.GetComponentInChildren<SkinnedMeshRenderer>() != null) body = a;
        loot.SetPositionAndRotation(cone || body == null ? w.transform.TransformPoint(new Vector3(0.45f, 0f, 0.25f)) : GuardPoses.Palm(body, true), w.transform.rotation);
        loot.SetParent(cone || body == null ? null : body.GetBoneTransform(HumanBodyBones.RightHand), true);
        yield return Wait(2.6f);
        if (w == null || loot == null) yield break;                                    // they were let go, the drink with them
        loot.SetParent(null, true);
        Vector3 from = loot.position;
        _poses.Do(Act.Carry);
        for (float t = 0f; t < 0.5f; t += Time.deltaTime) { loot.position = Vector3.Lerp(from, transform.TransformPoint(new Vector3(0f, 1.1f, 0.42f)), t / 0.5f) + Vector3.up * Mathf.Sin(t / 0.5f * Mathf.PI) * 0.25f; yield return null; }
        _poses.Right = loot;
        Say(GuardLines.Taken);
        yield return Wait(1f);
        Hit(w, Feeling.Appreciated, cone ? GuardLines.MyCone : GuardLines.MySoda);
        yield return Wait(2.5f);
        if (_held != null) { CrewStage.Leave(_held); _held = null; }
        s_victims.Remove(_victim); _victim = null;

        var shack = PatrolStops.Shack();
        var pile = shack.HasValue ? CrewStage.Reachable(_e, shack.Value, 3f) : null;
        if (pile == null) { Say(GuardLines.Logged); yield return Wait(2.5f); yield break; }
        yield return Walk(pile.Value);
        if (!_there) yield break;
        Vector3 down = transform.TransformPoint(new Vector3(Random.Range(-0.3f, 0.3f), cone ? 0.01f : 0.09f, Random.Range(0.45f, 0.75f)));
        _poses.Right = null; from = loot.position;
        for (float t = 0f; t < 0.5f; t += Time.deltaTime) { loot.position = Vector3.Lerp(from, down, t / 0.5f); yield return null; }
        loot.SetPositionAndRotation(down, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
        _props.Remove(loot); Destroy(loot.gameObject, D.evidenceSeconds);
        _poses.Do(Act.Salute); Say(GuardLines.Logged);
        SystemsLogWindow.LogGuard($"{_e.Record.employeeName} logged {(cone ? "a traffic cone" : "a soda")} as evidence at the guard shack.");
        yield return Wait(2.5f);
    }
}
