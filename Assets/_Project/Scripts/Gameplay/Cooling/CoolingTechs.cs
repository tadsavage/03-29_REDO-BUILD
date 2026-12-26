using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using GameCore.Building.Roof;
using GameCore.Economy;
using GameCore.Hud;
using GameCore.Services;
using UnityEngine;
using Random = UnityEngine.Random;

/// <summary>
/// Who works on the cooling units (2026-12-25): the company's tech, who comes in a van, or a refrigeration tech of our own. Both go up the roof ladder with a
/// toolbox, and a unit's work only goes on while one of them is at it. No ladder: the company's man stands about, phones, gives the player a minute and leaves
/// with the price of his visit. What is ordered is saved with the unit (<see cref="CoolingUnitRecord.order"/>), trips are not: after a load they start again.
/// </summary>
public class CoolingTechs : MonoBehaviour
{
    const string VanPrefab = "Maintenance/MechanicVan";
    const int NoRoadMinutes = 90, TripMinutes = 240;
    const float ClimbSpeed = 1.0f, LostSeconds = 14f, PhoneSeconds = 12f;

    /// <summary>One tech on one trip.</summary>
    class Trip
    {
        public Transform man; public EmployeeIdentity e; public CrewStage.Part part; public GameObject props; public Transform box, wrench, phone;
        public TechPoses pose; public Animator anim; public EmoteBubble bubble; public CoolingUnitRecord at; public RoofLadderRecord up; public Vector3 foot;
        public float draw; public bool hidden;
        public bool Gone => man == null;
    }

    static CoolingTechs s_instance;
    static readonly List<Trip> s_trips = new();
    static readonly HashSet<int> s_quiet = new();                       // finished without anybody to be seen: no road, no gate
    static readonly Dictionary<EmployeeIdentity, CrewStage.Part> s_idle = new();
    EmployeeCar _van; Trip _visit; long _vanSince, _since, _nextLook, _nextHang; float _tick;
    static float s_left = -1f;                                          // real seconds the company's man still waits for a ladder
    static Vector3 s_waitsAt; static bool s_ownStuck;
    static long s_noShift, s_noTech;                                    // since when: right after a load the crew is not back yet, nobody was let go

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { s_instance = null; s_trips.Clear(); s_quiet.Clear(); s_idle.Clear(); s_left = -1f; s_ownStuck = false; s_noShift = s_noTech = 0; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (s_instance != null) return;
        var go = new GameObject("CoolingTechs"); DontDestroyOnLoad(go);
        s_instance = go.AddComponent<CoolingTechs>();
    }

    /// <summary>Another game: everybody is where the save says.</summary>
    public static void Clear()
    {
        if (s_instance != null)
        {
            s_instance.StopAllCoroutines();
            if (s_instance._van != null) Destroy(s_instance._van.gameObject);
            s_instance._van = null; s_instance._visit = null; s_instance._nextLook = s_instance._nextHang = s_instance._since = 0;
        }
        foreach (var t in s_trips) { if (t.props != null) Destroy(t.props); if (t.e == null && t.man != null) Destroy(t.man.gameObject); }
        s_trips.Clear(); s_quiet.Clear(); s_idle.Clear(); s_left = -1f; s_ownStuck = false; s_noShift = s_noTech = 0;
    }

    // ── asked by others ──────────────────────────────────────────────────────────────────────────────────

    /// <summary>Is somebody working on this unit right now?</summary>
    public static bool IsAt(CoolingUnitRecord u) => s_quiet.Contains(u.id) || s_trips.Any(t => t.at == u);
    /// <summary>On a ladder or the roof, or on the way there: nobody calls them away.</summary>
    public static bool IsUp(EmployeeIdentity e) { foreach (var t in s_trips) if (t.e == e && e != null) return true; return false; }
    /// <summary>Tools in hand. While they still walk to the ladder CrewStage has them, and it only takes people who count as free.</summary>
    public static bool HasTools(EmployeeIdentity e) { foreach (var t in s_trips) if (t.e == e && e != null) return t.pose != null; return false; }
    /// <summary>On the roof as far as the second floor's view is concerned: not somebody upstairs.</summary>
    public static bool IsOnRoof(Transform who) { foreach (var t in s_trips) if (t.man == who && t.up != null) return true; return false; }
    /// <summary>Where a save puts somebody who is on the roof: at the foot of the ladder.</summary>
    public static Vector3 SavedAt(EmployeeIdentity e, Vector3 now) { foreach (var t in s_trips) if (t.e == e && t.up != null) return t.foot; return now; }

    static bool OnShift(EmployeeIdentity e) => e != null && e.Record != null && e.Record.role == EmployeeRole.RefrigerationTech && !e.SystemManaged && BreakService.IsFit(e) && !ShiftDutyService.IsOffDuty(e);
    public static bool OwnOnShift => EmployeeRegistry.Instance != null && EmployeeRegistry.Instance.All.Any(OnShift);

    public static void KeepAlerts()
    {
        if (s_left >= 0f) HudAlerts.Keep("cooling-noladder", HudAlertLevel.Danger, "Service tech does not have roof access", $"Put up a roof ladder: he leaves in {Mathf.CeilToInt(s_left)} s.", s_waitsAt);
        else if (s_ownStuck) HudAlerts.Keep("cooling-ownladder", HudAlertLevel.Warning, "Your refrigeration tech can't get on the roof", "Buy a Roof Ladder: Build > Equipment.", null);
    }

    // ── the round ────────────────────────────────────────────────────────────────────────────────────────

    static CoolingUnitRecord DueOutside(long now, HashSet<int> not = null) =>
        CoolingService.Units.FirstOrDefault(u => u.order != 0 && u.outside && u.due <= now && !s_quiet.Contains(u.id) && (not == null || !not.Contains(u.id)));

    void Update()
    {
        foreach (var t in s_trips) Drawn(t);
        _tick -= Time.unscaledDeltaTime;
        if (_tick > 0f || Time.timeScale <= 0f || GameWeek.Service() == null) return;
        _tick = 0.5f;
        if (!CoolingService.Active) return;
        s_quiet.RemoveWhere(id => CoolingService.Get(id) is not { } u || u.order == 0);
        long now = GameWeek.NowMinute;
        Van(now);
        if (now < _nextLook) return;
        _nextLook = now + 3;
        Own(now);
    }

    void Van(long now)
    {
        if (_van != null)
        {
            if (now - _vanSince <= TripMinutes || _visit != null && _visit.at != null) { if (_visit is { at: not null }) _vanSince = now; return; }
            Debug.LogWarning("[CoolingTechs] The service tech's visit did not finish - the work goes on without him.");
            Quietly(now); End(_visit); _visit = null; s_left = -1f; Destroy(_van.gameObject); _van = null;
            return;
        }
        if (_visit != null) { End(_visit); _visit = null; s_left = -1f; }     // the van was taken away under him
        if (DueOutside(now) is not { } first || CoolingService.ViewOf(first.id) == null) return;
        var prefab = Resources.Load<GameObject>(VanPrefab);
        if (_since == 0) _since = now;
        if (prefab == null || !EmployeeCarService.HasYard || now - _since > NoRoadMinutes) { _since = 0; Quietly(now); return; }
        var goal = CoolingService.ViewOf(first.id).transform.position; goal.y = 0f;
        _van = EmployeeCarService.TryDispatchAmbulance(prefab, goal, OnScene, "Service Tech's Van");
        if (_van != null) { _vanSince = now; _since = 0; }
    }

    static void Quietly(long now) { while (DueOutside(now) is { } u) { s_quiet.Add(u.id); if (u.Working || u.Stage == CoolingStage.Broken) Begin(u, null); } }

    /// <summary>Hands on: from here the unit is off. False when there is nothing to do here any more.</summary>
    static bool Begin(CoolingUnitRecord u, Trip t)
    {
        if (u.Stage != CoolingStage.Running && u.Stage != CoolingStage.Broken) return u.order != 0;    // half done, before a load
        var (job, price, _) = CoolingRules.Job(u); string name = "Cooling unit " + CoolingService.NumberOf(u);
        ServiceLocator.TryGet<MoneyService>(out var money);
        if (u.outside)
        {
            int more = price - CoolingRules.PriceOf((CoolingStage)u.order);
            if (more > 0)
            {   // came for maintenance, found it broken
                if (job == CoolingStage.Replacing || money == null || !money.CanAfford(more))
                { CoolingRules.Cancel(u); SystemsLogWindow.LogWarning($"{name} broke down before the service tech got to it. He can't do anything for ${CoolingRules.VisitPrice:N0}."); return false; }
                CoolingService.Pay(money, more); u.order = (int)job;
                SystemsLogWindow.LogWarning($"{name} broke down before the service tech got to it: a repair, ${more:N0} more.");
            }
        }
        else
        {
            int parts = CoolingRules.OwnParts(u);
            if (parts <= 0 || money == null || !money.CanAfford(parts)) { CoolingRules.Cancel(u); return false; }
            CoolingService.Pay(money, parts); u.order = (int)job;
            SystemsLogWindow.Log($"{name}: {(t != null && t.e != null ? t.e.Record.employeeName : "your tech")} started {(job == CoolingStage.Servicing ? "maintenance" : "the repair")}, ${parts:N0} for parts.");
        }
        CoolingRules.StartJob(u);
        return true;
    }

    // ── our own tech ─────────────────────────────────────────────────────────────────────────────────────

    static bool Wants(CoolingUnitRecord u, HashSet<int> not = null) =>
        !u.outside && !s_quiet.Contains(u.id) && (not == null || !not.Contains(u.id)) && !s_trips.Any(t => t.at == u)
        && (u.order != 0 || (CoolingRules.OwnParts(u) > 0 && (u.Stage == CoolingStage.Broken || u.hoursLeft <= CoolingRules.ServiceSoonHours)));

    void Own(long now)
    {
        s_ownStuck = false;
        var staff = EmployeeRegistry.Instance; if (staff == null) return;
        bool any = false;
        foreach (var e in staff.All.ToArray())
        {
            if (!OnShift(e)) continue;
            any = true;
            if (IsUp(e)) continue;
            var u = CoolingService.Units.Where(x => Wants(x) && Affordable(x)).OrderBy(x => x.Stage == CoolingStage.Broken ? 0 : 1).ThenBy(x => x.hoursLeft).FirstOrDefault();
            if (u != null)
            {
                if (RoofLadders.To(u, e.transform.position, f => CrewStage.Reachable(e, f, 1.5f) != null) is not { } ladder) { s_ownStuck = true; Hang(e, now); continue; }
                if (s_idle.TryGetValue(e, out var idle)) { CrewStage.Leave(idle, false); s_idle.Remove(e); }
                var foot = CrewStage.Reachable(e, RoofLadders.Climb(ladder).foot, 1.5f).Value;
                var part = new CrewStage.Part { e = e, spot = foot, minutes = 100000, what = "Going up to the cooling units" };
                if (CrewStage.Join(part)) { u.order = (int)CoolingRules.Job(u).job; StartCoroutine(OwnTrip(e, part, u, ladder)); }
                continue;
            }
            Hang(e, now);
        }
        // Nobody of ours is left to do it: the button in the panel is for the company again.
        if (Long(any, ref s_noShift, now)) foreach (var u in CoolingService.Units) if (u.order != 0 && !u.outside && (u.Working || u.Stage == CoolingStage.Broken)) CoolingRules.Cancel(u);
        // Let go in the middle of it: the parts are lost, and the unit is as it was.
        if (Long(staff.All.Any(e => e != null && e.Record != null && e.Record.role == EmployeeRole.RefrigerationTech && e.Record.status == EmploymentStatus.Active), ref s_noTech, now))
            foreach (var u in CoolingService.Units) if (u.order != 0 && !u.outside && !s_trips.Any(t => t.at == u)) CoolingRules.Undone(u);
    }

    /// <summary>Nobody there for a while now?</summary>
    static bool Long(bool there, ref long since, long now)
    {
        if (there) { since = 0; return false; }
        if (since == 0 || since > now) since = now;
        return now - since >= 10;
    }

    static bool Affordable(CoolingUnitRecord u) => u.Stage != CoolingStage.Running && u.Stage != CoolingStage.Broken || ServiceLocator.TryGet<MoneyService>(out var m) && m != null && m.CanAfford(CoolingRules.OwnParts(u));

    /// <summary>Nothing to do: in the shop with the mechanics.</summary>
    void Hang(EmployeeIdentity e, long now)
    {
        if (s_idle.TryGetValue(e, out var p)) { if (!p.Over) return; s_idle.Remove(e); _nextHang = now + Random.Range(5, 25); return; }
        if (now < _nextHang || !CrewStage.Available(e) || !BreakService.IsBetweenJobs(e)) return;
        foreach (var shop in MaintenanceShop.All)
        {
            if (shop == null || shop.Bays.Count == 0) continue;
            var bay = shop.Bays[Random.Range(0, shop.Bays.Count)];
            if (CrewStage.Reachable(e, bay.MechanicSpot + Random.insideUnitSphere * 0.8f, 1.5f) is not { } spot) continue;
            var look = bay.MechanicSpot + Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward * 3f;
            var part = new CrewStage.Part { e = e, spot = spot, look = () => look, minutes = Random.Range(30, 90), what = "Hanging out in the shop", clips = new[] { "Laughing", "Talking" }, lineGap = 25f, lines = CoolingLines.Funny };
            if (CrewStage.Join(part)) s_idle[e] = part;
            return;
        }
    }

    IEnumerator OwnTrip(EmployeeIdentity e, CrewStage.Part part, CoolingUnitRecord u, RoofLadderRecord ladder)
    {
        var t = new Trip { man = e.transform, e = e, part = part };
        s_trips.Add(t);
        while (e != null && !part.Over && !part.There) yield return null;
        if (e == null || part.Over || RoofLadders.Get(ladder.id) == null || SameFloor.Gap(e.transform.position, part.spot).magnitude > 2.5f) { End(t); yield break; }
        var body = HurtBody.Take(e); body.Free = true;
        HurtBody.ShowProps(e, false);
        Equip(t);
        var done = new HashSet<int>();
        yield return Units(t, u, () => CoolingService.Units.FirstOrDefault(x => Wants(x, done) && Affordable(x)), done);
        End(t);
    }

    // ── the company's tech ───────────────────────────────────────────────────────────────────────────────

    IEnumerator OnScene(EmployeeCar car)
    {
        yield return new WaitForSeconds(0.7f);
        var van = car.GetComponent<VendingVan>();
        var man = CleanupService.Extra(van.vendor, van.BackDoors, car.transform.rotation * Quaternion.Euler(0f, 180f, 0f), null).transform;
        man.name = "ServiceTech";
        var t = _visit = new Trip { man = man }; s_trips.Add(t);
        Equip(t);
        Vector3 home = van.BackDoors;
        var tried = new HashSet<int>(); bool asked = false;
        while (!t.Gone && DueOutside(GameWeek.NowMinute, tried) is { } u)
        {
            if (LadderFor(u, man.position) == null)
            {
                if (!asked) { asked = true; yield return NoLadder(t, u); if (t.Gone) yield break; }
                if (LadderFor(u, man.position) == null) { GivesUp(tried); break; }
            }
            yield return Units(t, u, () => DueOutside(GameWeek.NowMinute, tried), tried);
        }
        if (t.Gone) yield break;
        t.pose.Do(TechPoses.Act.None);
        if (AmbulanceService.Way(man.position, home) is { } back) yield return Walk(t, back, home);
        End(t); _visit = null;
        yield return new WaitForSeconds(0.8f);
    }

    static RoofLadderRecord LadderFor(CoolingUnitRecord u, Vector3 from) => RoofLadders.To(u, from, f => AmbulanceService.Way(from, f) != null);

    /// <summary>Looks up, scratches his head, phones; then the player hears about it and has a minute.</summary>
    IEnumerator NoLadder(Trip t, CoolingUnitRecord u)
    {
        var goal = CoolingService.ViewOf(u.id) is { } v ? v.transform.position : t.man.position;
        var look = goal; look.y = t.man.position.y;
        var step = t.man.position + (look - t.man.position).normalized * 3.5f;
        if (AmbulanceService.Way(t.man.position, step) is { } way && way.Count < 40) yield return Walk(t, way, look);
        if (t.Gone) yield break;
        t.bubble.SetPriority(Emote("question"));
        t.pose.Do(TechPoses.Act.Puzzled); Say(t, CoolingLines.Lost);
        bool Now() => LadderFor(u, t.man.position) != null;
        for (float s = 0f; s < LostSeconds && !t.Gone; s += Time.deltaTime) { AmbulanceService.Walk(t.man, t.anim, t.man.position, look); yield return null; if (Time.frameCount % 60 == 0 && Now()) goto up; }
        if (t.Gone) yield break;
        t.phone.gameObject.SetActive(true); t.wrench.gameObject.SetActive(false); t.pose.Tool = t.phone; t.pose.Do(TechPoses.Act.Phone);
        float line = 0.5f, turn = 0f; var face = look;
        for (float s = 0f; s < PhoneSeconds && !t.Gone; s += Time.deltaTime) { OnPhone(); yield return null; }
        if (t.Gone) yield break;
        if (!Now())
        {
            s_waitsAt = t.man.position; s_left = CoolingRules.LadderWaitSeconds; bool read = false;
            Tell(t, () => read = true);
            while (!t.Gone && s_left > 0f)
            {
                if (Time.frameCount % 30 == 0 && Now()) break;
                if (read && Time.timeScale > 0f) s_left -= Mathf.Min(Time.unscaledDeltaTime, 0.1f);     // building with the game paused is fair
                OnPhone(); yield return null;
            }
            s_left = -1f;
        }
        up:
        if (t.Gone) yield break;
        t.phone.gameObject.SetActive(false); t.pose.Tool = null; t.bubble.ClearPriority(); t.pose.Do(TechPoses.Act.None);
        if (Now()) { t.bubble.Play(Emote("idea"), 3f); Say(t, CoolingLines.Ladder); }

        void OnPhone()
        {
            if ((line -= Time.deltaTime) <= 0f) { line = Random.Range(6f, 10f); Say(t, CoolingLines.Phone); }
            if ((turn -= Time.deltaTime) <= 0f) { turn = Random.Range(3f, 6f); face = t.man.position + Quaternion.Euler(0f, Random.Range(-80f, 80f), 0f) * (look - t.man.position); }
            AmbulanceService.Walk(t.man, t.anim, t.man.position, face);
        }
    }

    static void Tell(Trip t, Action read)
    {
        var cam = FindAnyObjectByType<FreeLookCamera>(); var view = Camera.main;
        if (cam != null && view != null)
        {   // beside the window, not under it
            const float dist = 13f; Vector3 right = view.transform.right; right.y = 0f;
            cam.ZoomOnto(t.man.position + right.normalized * (dist * Mathf.Tan(view.fieldOfView * 0.5f * Mathf.Deg2Rad) * view.aspect * 0.5f), dist, 0.8f, 40f);
        }
        float speed = Time.timeScale; Time.timeScale = 0f;
        AudioManager.Play("HalAlert");
        ConfirmationModal.ShowNotice("Service tech does not have roof access.\n\nPut up a Roof Ladder (Build > Equipment) on an outside wall. "
            + $"He waits one more minute, then he leaves, and you still pay his ${CoolingRules.VisitPrice:N0} service fee.", () => { if (Time.timeScale == 0f) Time.timeScale = speed; read(); });
    }

    /// <summary>He goes home. One visit is one fee, whatever he came for.</summary>
    static void GivesUp(HashSet<int> tried)
    {
        ServiceLocator.TryGet<MoneyService>(out var money); bool fee = true; int back = 0;
        while (DueOutside(GameWeek.NowMinute, tried) is { } u)
        {
            tried.Add(u.id);
            if (CoolingRules.PaidAhead(u) > 0) { back += CoolingRules.RefundWithoutLadder(u, fee); fee = false; CoolingRules.Cancel(u); }
            else u.due = GameWeek.NowMinute + 24 * 60;                 // half done before a load: he tries again tomorrow
        }
        if (back > 0 && money != null) money.ReverseDeduct(back, FinanceCategory.Maintenance);
        SystemsLogWindow.LogWarning($"The service tech could not get on the roof and left. His visit cost ${CoolingRules.VisitPrice:N0}.");
        HudAlerts.Raise("cooling-techleft", HudAlertLevel.Danger, "The service tech left", $"No way onto the roof. You paid his ${CoolingRules.VisitPrice:N0} fee and nothing was fixed.", null, 40f);
        if (s_instance != null && s_instance._visit is { } t) { Say(t, CoolingLines.Leaving); t.bubble.Play(Emote("cash"), 4f); }
    }

    // ── up, work, down (both of them) ────────────────────────────────────────────────────────────────────

    IEnumerator Units(Trip t, CoolingUnitRecord first, Func<CoolingUnitRecord> next, HashSet<int> done)
    {
        for (var u = first; u != null && !t.Gone; u = next())
        {
            done.Add(u.id);
            if (t.up != null && !Spot(t.man.position, u, out _, out _)) yield return Down(t);          // another roof
            if (t.Gone) yield break;
            if (t.up == null)
            {
                var ladder = t.e != null ? RoofLadders.To(u, t.man.position, f => (f - t.man.position).sqrMagnitude < 9f || AmbulanceService.Way(t.man.position, f) != null) : LadderFor(u, t.man.position);
                if (ladder == null) { done.Remove(u.id); break; }
                yield return Up(t, ladder);
                if (t.Gone || t.up == null) continue;
            }
            if (!Spot(t.man.position, u, out var way, out var look)) continue;
            yield return Walk(t, way, look, true);
            if (t.Gone) yield break;
            if (CoolingService.Get(u.id) == null || !Begin(u, t)) continue;
            yield return Work(t, u);
        }
        if (t.up != null && !t.Gone) yield return Down(t);
    }

    static bool Spot(Vector3 from, CoolingUnitRecord u, out List<Vector3> way, out Vector3 look)
    {
        foreach (var (at, l) in RoofLadders.WorkSpots(u).OrderBy(s => (s.at - from).sqrMagnitude)) if (RoofLadders.Way(from, at) is { } w) { way = w; look = l; return true; }
        way = null; look = default; return false;
    }

    IEnumerator Up(Trip t, RoofLadderRecord l)
    {
        var (foot, top, cap, cell, face) = RoofLadders.Climb(l);
        if ((t.man.position - foot).sqrMagnitude > 0.05f) yield return Walk(t, AmbulanceService.Way(t.man.position, foot) ?? new List<Vector3> { foot }, foot + face);
        if (t.Gone) yield break;
        t.foot = t.man.position; t.up = l;
        yield return Turned(t, face);
        if (t.Gone) yield break;
        t.box.gameObject.SetActive(true); t.pose.Box = null; Back(t);
        t.pose.Climbed = 0f; t.pose.Do(TechPoses.Act.Climb); foot.y = t.man.position.y;
        yield return Glide(t, foot, top, ClimbSpeed, y => t.pose.Climbed = y);
        yield return Glide(t, top, cap, 0.8f, _ => { });
        if (t.Gone) yield break;
        t.box.SetParent(t.props.transform, true); t.pose.Do(TechPoses.Act.None); t.pose.Box = t.box;
        yield return Walk(t, new List<Vector3> { RoofLadders.OnRoof(cell) }, RoofLadders.OnRoof(cell) + face, true);
    }

    IEnumerator Down(Trip t)
    {
        var l = t.up;
        if (RoofLadders.Get(l.id) == null || RoofLadders.Way(t.man.position, RoofLadders.OnRoof(RoofLadders.Climb(l).roofCell)) == null)
            l = RoofLadders.All.FirstOrDefault(x => RoofLadders.Way(t.man.position, RoofLadders.OnRoof(RoofLadders.Climb(x).roofCell)) != null);
        if (l == null) { Land(t); yield break; }                         // somebody sold the ladder: he jumps
        var (foot, top, cap, cell, face) = RoofLadders.Climb(l);
        yield return Walk(t, RoofLadders.Way(t.man.position, RoofLadders.OnRoof(cell)), cap, true);
        if (t.Gone) yield break;
        yield return Walk(t, new List<Vector3> { cap }, cap + face, true);
        yield return Turned(t, face);
        if (t.Gone) yield break;
        t.pose.Box = null; Back(t); t.pose.Climbed = 20f; t.pose.Do(TechPoses.Act.Climb);
        if (l == t.up) foot.y = t.foot.y;
        yield return Glide(t, cap, top, 0.8f, _ => { });
        yield return Glide(t, top, foot, ClimbSpeed * 1.3f, y => t.pose.Climbed = 20f + y);
        if (t.Gone) yield break;
        t.box.SetParent(t.props.transform, true); t.pose.Box = t.box; t.pose.Do(TechPoses.Act.None);
        t.up = null; t.foot = t.man.position;
    }

    /// <summary>On his back while he climbs: both hands are needed.</summary>
    static void Back(Trip t) { t.box.SetParent(t.man, true); t.box.SetLocalPositionAndRotation(new Vector3(0f, 1.05f, -0.26f), Quaternion.Euler(0f, 0f, 0f)); }

    static void Land(Trip t) { t.man.position = t.foot; t.up = null; t.pose.Do(TechPoses.Act.None); }

    IEnumerator Glide(Trip t, Vector3 from, Vector3 to, float speed, Action<float> climbed)
    {
        float y0 = from.y;
        for (float d = 0f, len = Vector3.Distance(from, to); d < len && Fine(t); d += speed * Time.deltaTime) { t.man.position = Vector3.Lerp(from, to, d / len); climbed(t.man.position.y - y0); yield return null; }
        if (Fine(t)) t.man.position = to;
    }

    IEnumerator Turned(Trip t, Vector3 face)
    {
        var goal = Quaternion.LookRotation(face); Walking(t, false);
        while (Fine(t) && Quaternion.Angle(t.man.rotation, goal) > 2f) { t.man.rotation = Quaternion.RotateTowards(t.man.rotation, goal, 400f * Time.deltaTime); yield return null; }
    }

    IEnumerator Walk(Trip t, List<Vector3> way, Vector3 look, bool roof = false)
    {
        foreach (var p in way)
            while (Fine(t))
            {
                Vector3 old = t.man.position, d = p - old; d.y = 0f; float step = 1.5f * Time.deltaTime;
                if (d.magnitude < 0.03f) break;
                var to = old + Vector3.ClampMagnitude(d, step);
                to.y = Mathf.MoveTowards(old.y, roof ? RoofLadders.HeightAt(to) : p.y, 3.5f * Time.deltaTime);          // over the cap of a wall
                t.man.position = to; Walking(t, true);
                t.man.rotation = Quaternion.RotateTowards(t.man.rotation, Quaternion.LookRotation(d), 420f * Time.deltaTime);
                yield return null;
            }
        Walking(t, false);
        look -= t.Gone ? look : t.man.position; look.y = 0f;
        if (!t.Gone && look.sqrMagnitude > 0.01f) yield return Turned(t, look);
    }

    static void Walking(Trip t, bool on) { if (t.Gone) return; if (t.e != null) WrapActing.Walking(t.man, on); else t.anim.SetBool("isWalking", on); }

    /// <summary>Still ours to move. One of our own who was let go or sent away in the middle of it is put on the ground at once.</summary>
    static bool Fine(Trip t)
    {
        if (t.Gone) return false;
        if (t.e == null || BreakService.IsFit(t.e)) return true;
        End(t); return false;
    }

    /// <summary>Let go, hurt or sent away: down from there before anybody else moves the body.</summary>
    public static void ComeDown(EmployeeIdentity e) { foreach (var t in s_trips.ToArray()) if (t.e == e && e != null) End(t); }

    IEnumerator Work(Trip t, CoolingUnitRecord u)
    {
        t.at = u; if (t.part != null) t.part.what = "Working on cooling unit " + CoolingService.NumberOf(u);
        void PutDown() { if (t.Gone || t.pose == null) return; t.box.gameObject.SetActive(true); t.pose.Box = null; t.box.SetPositionAndRotation(t.man.position + t.man.right * 0.62f - t.man.forward * 0.1f, t.man.rotation); }
        PutDown();
        bool Busy() => Fine(t) && CoolingService.Get(u.id) != null && u.order != 0;
        void Hands(bool wrench) { if (t.Gone || t.pose == null) return; t.wrench.gameObject.SetActive(wrench); t.pose.Tool = wrench ? t.wrench : null; }
        IEnumerator For(float s, string sound = null, float every = 0f)
        {
            float next = 0.4f;
            for (; s > 0f && Busy(); s -= Time.deltaTime) { if (sound != null && (next -= Time.deltaTime) <= 0f) { next = every; Sound(sound, t.man.position); } yield return null; }
        }
        t.pose.Do(TechPoses.Act.Rummage); yield return For(3f, "Ratchet", 1.6f);
        int n = 0; bool broken = u.Stage != CoolingStage.Servicing;
        while (Busy())
        {
            float roll = Random.value;
            if (n % 3 == 0 || roll < 0.35f) { Hands(true); t.pose.Do(TechPoses.Act.Kneel); if (Random.value < 0.5f) Say(t, CoolingLines.Work); yield return For(Random.Range(5f, 9f), "Ratchet", 2.3f); Hands(false); }
            else if (roll < 0.62f)
            {   // round to another side of it
                var spots = RoofLadders.WorkSpots(u).Where(s => (s.at - t.man.position).sqrMagnitude > 1f).ToList();
                t.pose.Do(TechPoses.Act.None);
                if (spots.Count > 0) { var s = spots[Random.Range(0, spots.Count)]; if (RoofLadders.Way(t.man.position, s.at) is { } way) { t.pose.Box = t.box; yield return Walk(t, way, s.look, true); PutDown(); } }
                if (!Busy()) break;
                t.pose.Do(TechPoses.Act.Inspect); t.bubble.Play(Emote(Random.value < 0.5f ? "dots3" : "question"), 3f); yield return For(Random.Range(3f, 5f));
            }
            else if (roll < 0.86f && broken)
            {
                bool kick = Random.value < 0.35f; t.pose.Do(kick ? TechPoses.Act.Kick : TechPoses.Act.Bang);
                t.bubble.Play(Emote(Random.value < 0.5f ? "anger" : "faceAngry"), 4f); Say(t, CoolingLines.Hit); yield return For(3.8f, "Hammer", kick ? 1.3f : 0.42f);
            }
            else { t.pose.Do(TechPoses.Act.Laugh); t.bubble.Play(Emote("laugh"), 3f); Say(t, CoolingLines.Funny); yield return For(3f); }
            n++;
        }
        t.at = null; if (t.Gone || t.pose == null) yield break;
        Hands(false);
        if (CoolingService.Get(u.id) != null && u.Working && Fine(t)) { GrowthService.Award(t.e, GrowthRules.CoolingVisit); t.pose.Do(TechPoses.Act.None); Say(t, CoolingLines.Done); t.bubble.Play(Emote("faceHappy"), 3f); for (float s = 0f; s < 2f && Fine(t); s += Time.deltaTime) yield return null; }
        if (t.Gone || t.pose == null) yield break;
        t.pose.Do(TechPoses.Act.None); t.pose.Box = t.box;
    }

    // ── props and looks ──────────────────────────────────────────────────────────────────────────────────

    static void Equip(Trip t)
    {
        t.props = new GameObject("TechTools"); CoolingUnit.NotFloor(t.props);
        Transform Make(string path) { var p = Resources.Load<GameObject>(path); var x = (p != null ? Instantiate(p) : new GameObject(path)).transform; x.SetParent(t.props.transform, false); return x; }
        t.box = Make("Cold/Toolbox"); t.wrench = Make("Maintenance/Wrench"); t.phone = Make("Cold/Phone");
        t.wrench.gameObject.SetActive(false); t.phone.gameObject.SetActive(false);
        t.anim = t.man.GetComponentInChildren<Animator>();
        t.pose = TechPoses.For(t.man); t.pose.Do(TechPoses.Act.None); t.pose.Box = t.box;
        t.bubble = t.man.TryGetComponent(out EmoteBubble b) ? b : t.man.gameObject.AddComponent<EmoteBubble>();
    }

    static void End(Trip t)
    {
        if (t == null || !s_trips.Remove(t)) return;
        t.at = null;
        if (t.man != null)
        {
            Show(t, true);
            if (t.box != null && t.props != null) t.box.SetParent(t.props.transform, true);
            if (t.up != null) t.man.position = t.foot;
            t.up = null;
            if (t.pose != null) { t.pose.Off(); Destroy(t.pose); t.pose = null; }
            if (t.bubble != null) t.bubble.ClearPriority();
            if (t.e == null) Destroy(t.man.gameObject);
            else
            {
                Walking(t, false);
                if (t.e.TryGetComponent(out HurtBody body) && body.Free) body.Release();
                if (t.part != null) CrewStage.Leave(t.part);
            }
        }
        if (t.props != null) Destroy(t.props);
        t.man = null;
    }

    /// <summary>On the roof he is seen when the roof is, on the ladder when the walls are up.</summary>
    static void Drawn(Trip t)
    {
        if (t.man == null) return;
        bool show = true;
        if (t.up != null && RoofService.Instance is { } roof) show = t.man.position.y > roof.DeckWorldY - 0.5f ? roof.Visible : RoofLadder.WallsUp || t.man.position.y < t.foot.y + 0.5f;
        if (show && !t.hidden) return;
        if (show != t.hidden && Time.unscaledTime < t.draw) return;
        t.draw = Time.unscaledTime + 0.5f; Show(t, show);
    }

    static void Show(Trip t, bool on)
    {
        t.hidden = !on;
        foreach (var r in t.man.GetComponentsInChildren<Renderer>(true)) r.forceRenderingOff = !on;
        if (t.props != null) foreach (var r in t.props.GetComponentsInChildren<Renderer>(true)) r.forceRenderingOff = !on;
    }

    static Sprite Emote(string name) => Resources.Load<Sprite>("Emotes/emote_" + name);
    static void Say(Trip t, string[] of) { if (t.man != null && !t.hidden) WorldSpeechBubbles.Show(t.man, SanitationLines.Pick(of), 4f); }
    static void Sound(string clip, Vector3 at) { var c = Resources.Load<AudioClip>("Maintenance/" + clip); if (c != null) AudioSource.PlayClipAtPoint(c, at, 0.4f); }
}
