using System.Collections.Generic;
using GameCore.Hud;
using UnityEngine;
using UnityEngine.AI;
using Random = UnityEngine.Random;

/// <summary>The big scenes: having it out, and getting married. One at a time.</summary>
public partial class RomanceService
{
    private abstract class Scene
    {
        public readonly List<CrewStage.Part> cast = new();
        /// <summary>Every half game second. False = over.</summary>
        public abstract bool Tick(long now);
        public virtual void Frame() { }
        public virtual void End() { foreach (var p in cast) CrewStage.Leave(p); }
    }

    private static Scene s_scene;
    public static bool SceneOn => s_scene != null;

    /// <summary>People who are free come and look.</summary>
    private static void Crowd(Scene s, Vector3 at, int most, float range, float ring, int minutes, string[] clips, string[] lines, string what, int patience = 3)
    {
        var near = new List<EmployeeIdentity>();
        foreach (var o in EmployeeRegistry.Instance.All)
            if (CanLove(o) && CrewStage.Available(o) && !s.cast.Exists(p => p.e == o) && (o.transform.position - at).magnitude < range) near.Add(o);
        near.Sort((a, b) => (a.transform.position - at).sqrMagnitude.CompareTo((b.transform.position - at).sqrMagnitude));
        int came = 0;
        for (int i = 0; i < near.Count && came < most; i++)
        {
            float turn = came * 360f / Mathf.Max(3, most) + 20f;
            var spot = CrewStage.Reachable(near[i], at + Quaternion.Euler(0f, turn, 0f) * Vector3.forward * (ring + (came % 2) * 0.9f), 1.5f);
            if (spot == null) continue;
            var p = new CrewStage.Part { e = near[i], spot = spot.Value, look = () => at, clips = clips, lines = lines, minutes = minutes, patience = patience, what = what, lineGap = 11f };
            if (!CrewStage.Join(p)) continue;
            s.cast.Add(p); came++;
        }
    }

    // ── having it out ─────────────────────────────────────────────────────────────────────────────────────

    private sealed class Row : Scene
    {
        public Drama d;
        public Showdown how;
        public CrewStage.Part one, two;    // one = the angry one
        public Vector3 at;
        private enum Act { Gather, Yell, Fists, Aim, Done }
        private Act _act;
        private long _since;
        private float _time, _lineAt, _hitAt;
        private bool _turn, _tried;
        private CrewStage.Part _boss;        // a supervisor on the way to pull them apart
        private long _bossThere = -1;

        public void Start(long now) { _since = now; }

        public override bool Tick(long now)
        {
            if (_act != Act.Done && (one.Over || two.Over)) return false;   // someone was called away: it blows up another time
            if (_act is Act.Yell or Act.Fists && how != Showdown.Shooting && Referee(now)) return false;
            switch (_act)
            {
                case Act.Gather:
                    if (!one.There || !two.There) return now - _since < 45;
                    _act = Act.Yell; _since = now; _time = Time.time;
                    if (how != Showdown.Shooting)
                        Crowd(this, at, 6, 30f, 3.2f, 12, how == Showdown.FistFight ? new[] { "Cheering", "Clapping", "Boxing" } : new[] { "Laughing", "Standing", "Surprised" }, how == Showdown.FistFight ? RomanceLines.FightWatch : RomanceLines.Watching, "Watching the show");
                    return true;

                case Act.Yell:
                    if (Time.time >= _lineAt)
                    {
                        _lineAt = Time.time + 4f; _turn = !_turn;
                        var who = _turn ? one : two;
                        string[] l = d.jealous == null ? RomanceLines.Quarrel : _turn ? how == Showdown.Shooting ? RomanceLines.Gun : RomanceLines.Jealous : RomanceLines.Caught;
                        WorldSpeechBubbles.Show(who.e.transform, l[Random.Range(0, l.Length)], 3.8f);
                    }
                    if (how == Showdown.Shooting && Time.time - _time > 5f) { Bang(now); _act = Act.Done; return true; }
                    if (how == Showdown.FistFight && now - _since >= 5)
                    {
                        if (Calmed()) { Over(null); return false; }
                        _act = Act.Fists; _since = now;
                        Vector3 mid = (one.e.transform.position + two.e.transform.position) * 0.5f, dir = one.e.transform.position - mid; dir.y = 0f; dir = dir.sqrMagnitude > 0.01f ? dir.normalized : Vector3.right;
                        CrewStage.MoveTo(one, mid + dir * 0.55f); CrewStage.MoveTo(two, mid - dir * 0.55f);
                        one.clips = new[] { "Fist Fight A", "Kick To The Groin", "Big Side Hit" }; two.clips = new[] { "Bouncing Fight Idle", "Boxing", "Dodging Right", "Shoved Reaction" };
                        return true;
                    }
                    if (now - _since < 10) return true;
                    Over(null);
                    return false;

                case Act.Fists:
                    if (now - _since < (Coming ? 14 : 7)) return true;
                    Over(Random.value < 0.5f ? one : two);
                    return false;

                default: return now - _since < 4;
            }
        }

        /// <summary>A Peacemaker close by (or one of the two) talks them out of it, half the time.</summary>
        private bool Calmed()
        {
            foreach (var o in EmployeeRegistry.Instance.All)
            {
                if (o == null || !TraitEffects.On(o.Record, TraitPair.Fists, true) || !HrService.OnTheClock(o) || SameFloor.Distance(o.transform.position, at) > 15f) continue;
                if (Random.value >= 0.5f) return false;
                WorldSpeechBubbles.Show(o.transform, "Hey. HEY. Nobody is worth a dental bill. Shake hands.", 4.5f);
                SystemsLogWindow.Log($"{o.Record.employeeName} talked them out of a fist fight.");
                return true;
            }
            return false;
        }

        private bool Coming => _boss != null && !_boss.Over && !_tried;

        /// <summary>The nearest free supervisor comes running. True = they pulled them apart and it is over.</summary>
        private bool Referee(long now)
        {
            if (_tried) return false;
            if (_boss == null)
            {
                _boss = SupervisorTrouble.CallReferee(one.e, at);
                if (_boss == null) { _tried = true; return false; }
                cast.Add(_boss);
                return false;
            }
            if (_boss.Over) { _tried = true; return false; }
            if (!_boss.There) return false;
            if (_bossThere < 0) { _bossThere = now; SupervisorTrouble.RefereeSpeaks(_boss.e); return false; }
            if (now - _bossThere < 2) return false;
            _tried = true;
            if (!SupervisorTrouble.StopsFight(_boss.e, one.e, two.e, _act == Act.Fists)) return false;
            State.dramas.Remove(d);
            CrewStage.Leave(one); CrewStage.Leave(two);
            Aftermath(d);
            return true;
        }

        private void Over(CrewStage.Part hurt)
        {
            State.dramas.Remove(d);
            var a = one.e; var b = two.e;
            string na = a.Record.employeeName, nb = b.Record.employeeName;
            foreach (var o in EmployeeRegistry.Instance.All) if (o != null && o != a && o != b && CrewStage.IsHeld(o)) EmployeeFeelings.Add(o, Feeling.Fun, 3f);
            CrewStage.Leave(one, hurt != one); CrewStage.Leave(two, hurt != two);
            Aftermath(d);
            if (hurt == null)
            {
                SystemsLogWindow.Log($"{na} and {nb} had it out on the floor. Everybody heard everything.");
                return;
            }
            var other = hurt == one ? b : a;
            EmployeeCareer.Note(a.Record, $"Fist fight with {nb}", 2); EmployeeCareer.Note(b.Record, $"Fist fight with {na}", 2);
            HrService.File(a, Infraction.Fighting, $"Fist fight with {nb}. It was about love.", "Everybody");
            HrService.File(b, Infraction.Fighting, $"Fist fight with {na}. It was about love.", "Everybody");
            SystemsLogWindow.LogWarning($"{na} and {nb} got into a fist fight. {hurt.e.Record.employeeName} lost.");
            bool bad = Random.value < 0.3f;
            AccidentService.Force(hurt.e, bad ? AccidentSeverity.Moderate : AccidentSeverity.Minor, bad ? "Broken nose" : "Black eye", $"Lost a fist fight with {other.Record.employeeName}");
            TraitLife.LostFight(hurt.e.Record);
        }

        private void Bang(long now)
        {
            _since = now;
            State.dramas.Remove(d);
            State.lastShooting = GameWeek.Today;
            var gun = one.e; var hit = two.e;
            Vector3 from = gun.transform.position + Vector3.up * 1.4f;
            Shot(from + (hit.transform.position - gun.transform.position).normalized * 0.7f);
            string ng = gun.Record.employeeName, nh = hit.Record.employeeName;
            CrewStage.Leave(one, false); CrewStage.Leave(two, false);
            Aftermath(d);
            AccidentService.Force(hit, Random.value < 0.2f ? AccidentSeverity.Fatal : AccidentSeverity.Serious, "Gunshot wound", $"Shot in the parking lot by {ng}");
            foreach (var o in EmployeeRegistry.Instance.All)
                if (o != null && o.Record != null && !o.SystemManaged && o != gun) { EmployeeFeelings.Add(o, Feeling.Safe, -20f); EmployeeMorale.AddMood(o.Record, -12f); }
            EmployeeCareer.Note(gun.Record, $"Shot {nh}. Gone for good", 2);
            HudAlerts.Raise("shooting:" + nh, HudAlertLevel.Danger, "Shots fired!", $"{ng} shot {nh} over a broken heart. Help is on the way. {ng} no longer works here.", hit.transform.position, 120f);
            SystemsLogWindow.LogWarning($"Shots fired! {ng} shot {nh}. {ng} is gone for good.");
            EmployeeTerminationService.Terminate(gun, crowd: false);
        }
    }

    private static bool TryShowdown(Drama d, long now)
    {
        var a = Find(d.cheater); var c = Find(d.jealous) ?? Find(d.lover);
        if (a == null || c == null || !CrewStage.Available(a) || !CrewStage.Available(c) || a == c) return false;
        var how = (Showdown)d.how;
        if (how != Showdown.Yelling && (HrService.OnlyOneFor(a, now) || HrService.OnlyOneFor(c, now))) how = Showdown.Yelling;   // never costs you the last one who can do a job
        Vector3 at = (a.transform.position + c.transform.position) * 0.5f;
        if (how == Showdown.Shooting)
        {
            if (!EmployeeCarService.TryGetParkedCar(a, out _)) how = Showdown.FistFight;   // it happens at their car or not at all
            else at = ShiftDutyService.WayOut(a);
        }
        if (how != Showdown.Shooting) { var open = OpenSpot(a, at, 22f, 2.6f); if (open == null) return false; at = open.Value; }
        float apart = how == Showdown.Shooting ? 2.6f : 0.75f;
        Vector3 side = Quaternion.Euler(0f, Random.Range(0, 8) * 45f, 0f) * Vector3.forward * apart;
        var s1 = CrewStage.Reachable(c, at + side, 2f); var s2 = CrewStage.Reachable(a, at - side, 2f);
        if (s1 == null || s2 == null) return false;
        var row = new Row { d = d, how = how, at = at };
        string[] mad = { "Yelling", "Standing Arguing", "Angry", "Taunt" };
        row.one = new CrewStage.Part { e = c, spot = s1.Value, look = () => a != null ? a.transform.position : at, clips = how == Showdown.Shooting ? new[] { "Standing Arguing" } : mad, minutes = 60, patience = 25, what = $"Has something to say to {a.Record.employeeName}" };
        row.two = new CrewStage.Part { e = a, spot = s2.Value, look = () => c != null ? c.transform.position : at, clips = how == Showdown.Shooting ? new[] { "Surprised" } : new[] { "Standing Arguing", "Defeated", "Praying", "Yelling" }, minutes = 60, patience = 25, what = "In trouble" };
        if (!CrewStage.Join(row.one)) return false;
        if (!CrewStage.Join(row.two)) { CrewStage.Leave(row.one); return false; }
        row.cast.Add(row.one); row.cast.Add(row.two);
        row.Start(now);
        s_scene = row;
        return true;
    }

    private static AudioClip s_bang;
    /// <summary>One shot: a flash and a bang, nothing else to see.</summary>
    private static void Shot(Vector3 at)
    {
        if (s_bang == null)
        {
            const int rate = 22050; int n = (int)(rate * 0.7f); var data = new float[n]; var rng = new System.Random(5); float low = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / rate, noise = (float)rng.NextDouble() * 2f - 1f;
                low += (noise - low) * 0.12f;
                data[i] = Mathf.Clamp(noise * Mathf.Exp(-t * 45f) * 0.9f + low * Mathf.Exp(-t * 9f) * 1.6f, -1f, 1f);
            }
            s_bang = AudioClip.Create("Bang", n, 1, rate, false); s_bang.SetData(data, 0);
        }
        var go = new GameObject("Shot"); go.transform.position = at;
        var src = go.AddComponent<AudioSource>(); src.clip = s_bang; src.spatialBlend = 0.6f; src.minDistance = 20f; src.maxDistance = 200f; src.Play();
        var flash = new GameObject("Flash"); flash.transform.SetParent(go.transform, false);
        var l = flash.AddComponent<Light>(); l.type = LightType.Point; l.color = new Color(1f, 0.8f, 0.4f); l.range = 9f; l.intensity = 14f;
        Destroy(flash, 0.12f); Destroy(go, 2f);
    }

    /// <summary>A place near <paramref name="near"/> with at least <paramref name="room"/> metres of free floor around it.</summary>
    private static Vector3? OpenSpot(EmployeeIdentity who, Vector3 near, float range, float room)
    {
        var agent = who.GetComponent<NavMeshAgent>();
        var f = new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = NavMesh.AllAreas };
        Vector3? best = null; float bestD = float.MaxValue;
        for (int i = 0; i < 70; i++)
        {
            var o = Random.insideUnitCircle * range * Mathf.Sqrt((i + 1) / 70f);
            var hit = CrewStage.Reachable(who, near + new Vector3(o.x, 0f, o.y), 1.5f);
            if (hit == null || Mathf.Abs(hit.Value.y - who.transform.position.y) > 0.5f || !NavMesh.FindClosestEdge(hit.Value, out var edge, f) || edge.distance < room) continue;
            if (o.magnitude < bestD) { bestD = o.magnitude; best = hit; }
        }
        return best;
    }

    // ── the wedding ───────────────────────────────────────────────────────────────────────────────────────

    private const int WeddingMinutes = 25;

    private sealed class Wedding : Scene
    {
        public Romance r;
        public CrewStage.Part a, b;
        public WeddingSet set;
        public Vector3 at;
        public long since;
        private long _began = -1;

        public override bool Tick(long now)
        {
            if (a.Over || b.Over) return false;
            if (_began < 0)
            {
                if (!a.There || !b.There) return now - since < 45;
                _began = now;
                set.Party();
                if (EmoteLibrary.Get("emote_hearts") != null) foreach (var p in new[] { a, b }) { p.emote = Hearts; p.e.GetComponent<EmoteBubble>()?.SetPriority(Hearts); }
                AudioManager.Play("UI_Open");
            }
            if (now - _began < WeddingMinutes) return true;
            Married();
            return false;
        }

        private void Married()
        {
            var ea = a.e; var eb = b.e;
            r.stage = RomanceStage.Married; r.since = GameWeek.Today; r.weddingDay = -1;
            EmployeeCareer.Note(ea.Record, $"Married {eb.Record.employeeName}, right here on the floor", 1); EmployeeCareer.Note(eb.Record, $"Married {ea.Record.employeeName}, right here on the floor", 1);
            foreach (var o in EmployeeRegistry.Instance.All)
            {
                if (o == null || o.Record == null || o.SystemManaged || ShiftDutyService.IsHome(o)) continue;
                bool them = o == ea || o == eb;
                EmployeeMorale.Change(o, them ? 15f : 5f, them ? "just married" : "a wedding at work", show: false);
                EmployeeFeelings.Add(o, Feeling.Fun, them ? 25f : 10f);
            }
            SystemsLogWindow.Log($"{ea.Record.employeeName} and {eb.Record.employeeName} are married. The crew is over the moon, and there is rice in the pallet jacks.");
        }

        public override void Frame() { if (set != null) set.Dance(); }
        public override void End() { base.End(); if (set != null) set.Remove(); set = null; }
    }

    private static bool TryWedding(Romance r, long now)
    {
        var a = Find(r.a); var b = Find(r.b);
        if (a == null || b == null || !CrewStage.Available(a) || !CrewStage.Available(b)) return false;
        int guests = 0; foreach (var o in EmployeeRegistry.Instance.All) if (o != a && o != b && CanLove(o) && CrewStage.Available(o)) guests++;
        if (guests < 3) return false;
        var at = OpenSpot(a, (a.transform.position + b.transform.position) * 0.5f, 35f, 3.4f) ?? OpenSpot(a, a.transform.position, 60f, 2.4f);
        if (at == null || CrewStage.Reachable(b, at.Value) == null) return false;
        var w = new Wedding { r = r, at = at.Value, since = now };
        Vector3 back = Vector3.forward * 0.9f, side = Vector3.right * 0.45f;
        string[] happy = { "Happy Idle", "Laughing", "Clapping" };
        w.a = new CrewStage.Part { e = a, spot = at.Value + back - side, look = () => b.transform.position, clips = happy, lines = RomanceLines.Couple, minutes = 90, patience = 25, what = "Getting married!", lineGap = 12f };
        w.b = new CrewStage.Part { e = b, spot = at.Value + back + side, look = () => a.transform.position, clips = happy, lines = RomanceLines.Couple, minutes = 90, patience = 25, what = "Getting married!", lineGap = 12f };
        if (!CrewStage.Join(w.a)) return false;
        if (!CrewStage.Join(w.b)) { CrewStage.Leave(w.a); return false; }
        w.cast.Add(w.a); w.cast.Add(w.b);
        foreach (var o in EmployeeRegistry.Instance.All)
        {
            if (o == null || o.Record == null || o.Record.role != EmployeeRole.Supervisor || !CrewStage.Available(o)) continue;
            var p = new CrewStage.Part { e = o, spot = at.Value + back * 2f, look = () => w.at, clips = new[] { "Talking", "Standing" }, lines = RomanceLines.Officiant, minutes = 60, what = "Holding a wedding", lineGap = 9f };
            if (CrewStage.Join(p)) { w.cast.Add(p); break; }
        }
        Crowd(w, at.Value, 10, 70f, 2.9f, 60, new[] { "Clapping", "Cheering", "Silly Dancing", "Hip Hop Dancing", "Waving" }, RomanceLines.Guests, "At a wedding", 12);
        w.set = WeddingSet.Build(at.Value);
        s_scene = w;
        HudAlerts.Raise("wedding:" + r.a, HudAlertLevel.Warning, "A wedding in the warehouse!", $"{a.Record.employeeName} and {b.Record.employeeName} are getting married. Click to watch.", at.Value, 120f);
        SystemsLogWindow.Log($"Everybody drop everything: {a.Record.employeeName} and {b.Record.employeeName} are getting married!");
        return true;
    }

    // ── for tests in Play ─────────────────────────────────────────────────────────────────────────────────

    /// <summary>Tools: 0 tryst, 1 yelling, 2 fist fight, 3 shooting, 4 wedding, with these two (and a jealous third).</summary>
    public static bool Test(int what, EmployeeIdentity a, EmployeeIdentity b, EmployeeIdentity c)
    {
        if (a == null || b == null || s_scene != null) return false;
        long now = GameWeek.NowMinute;
        var r = new Romance { a = a.Record.employeeGuid, b = b.Record.employeeGuid, stage = what == 4 ? RomanceStage.Couple : RomanceStage.Affair, since = GameWeek.Today };
        State.romances.RemoveAll(x => RomanceRules.Same(x.a, x.b, r.a, r.b));
        if (what == 0) { State.romances.Add(r); return TryTryst(r, now); }
        if (what == 4) { r.weddingDay = GameWeek.Today; State.romances.Add(r); return TryWedding(r, now); }
        var d = new Drama { cheater = r.a, lover = r.b, jealous = c != null ? c.Record.employeeGuid : null, how = what - 1, day = GameWeek.Today };
        State.dramas.Add(d);
        return TryShowdown(d, now);
    }
}
