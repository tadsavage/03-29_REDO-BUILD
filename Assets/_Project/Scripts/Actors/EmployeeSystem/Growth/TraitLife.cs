using System;
using System.Collections.Generic;
using GameCore.Hud;
using GameCore.Inventory;
using GameCore.Services;
using UnityEngine;
using Random = UnityEngine.Random;

/// <summary>A case that walked out of the door. Saved in <see cref="HrState"/> until the morning after.</summary>
[Serializable]
public class Theft { public string thief, item, slot, by; public int day; public bool named; }

/// <summary>
/// Traits that do something, traits that life hands out, and theft (2026-12-26, docs/superpowers/specs/2026-12-26-employee-skills-round2-design.md). Looks around once a second;
/// other systems call <see cref="Happened"/> and the small hooks. Off in HAL blocks. Numbers: here and <see cref="TraitRules"/>.
/// </summary>
public class TraitLife : MonoBehaviour
{
    public const float RatMeters = 3f, FilterMeters = 8f, BreakMeters = 12f, CompanyFeeling = 2f, CatchPerHour = 0.10f, StoryPerHour = 0.3f, DonutMorale = 2f, RudeMorale = 0.5f, MostRudeADay = 2f;
    public const int ScaredMinutes = 10, ScaredAgain = 120, StoryMinutes = 5, StoriesADay = 2;

    private static TraitLife s_instance;
    private static readonly Dictionary<string, int> s_metRat = new();                       // guid -> day it counted
    private static readonly Dictionary<string, long> s_scaredUntil = new();
    private static readonly Dictionary<string, (int day, int n)> s_stories = new();
    private static readonly Dictionary<string, (int day, float lost)> s_rude = new();
    private float _tick;
    private long _last = -1, _lastHour = -1;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { s_instance = null; Clear(); }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        if (s_instance != null) return;
        var go = new GameObject("TraitLife");
        DontDestroyOnLoad(go);
        s_instance = go.AddComponent<TraitLife>();
    }

    /// <summary>Also when a game is loaded.</summary>
    public static void Clear() { s_metRat.Clear(); s_scaredUntil.Clear(); s_stories.Clear(); s_rude.Clear(); if (s_instance != null) s_instance._last = s_instance._lastHour = -1; }

    private static EmployeeIdentity Who(EmployeeRecord r) => r != null && EmployeeRegistry.Instance != null ? EmployeeRegistry.Instance.GetByGuid(r.employeeGuid) : null;
    private static void Say(EmployeeIdentity e, params string[] of) { if (e != null) WorldSpeechBubbles.Show(e.transform, of[Random.Range(0, of.Length)], 4.5f); }

    // ── life hands out a trait ────────────────────────────────────────────────────────────────────────────

    /// <summary>Something that can change a person. At most one a week each, and half the time it does not stick.</summary>
    public static bool Happened(EmployeeRecord r, TraitPair pair, bool good, string because)
    {
        if (r == null || !GrowthService.Active) return false;
        var g = GrowthService.Of(r);
        EmployeeTraits.EnsureTraits(r);
        if (!TraitRules.LifeMay(g.lifeDay, GameWeek.Today, Random.value)) return false;
        var how = TraitRules.Give(r.traits, pair, good);
        if (how == TraitChange.Nothing) return false;
        g.lifeDay = GameWeek.Today;
        string name = TraitRules.Name(pair, good);
        var e = Who(r);
        if (e != null) EmployeeMorale.Float(e, (how == TraitChange.Flipped ? "Now " : "New trait: ") + name, good ? EmployeeMorale.UpColor : EmployeeMorale.DownColor);
        string line = how == TraitChange.Flipped ? $"{r.employeeName} {because}: no longer {TraitRules.Name(pair, !good)}, now {name}." : $"{r.employeeName} {because}, and is now {name}.";
        if (good) SystemsLogWindow.Log(line); else SystemsLogWindow.LogWarning(line);
        EmployeeCareer.Note(r, $"Became {name}: {because}", good ? 1 : 2);
        return true;
    }

    public static void BackFromInjury(EmployeeRecord r) { if (Random.value < 0.5f) Happened(r, TraitPair.Safety, true, "came back from an injury"); else Happened(r, TraitPair.Luck, false, "came back from an injury"); }
    public static void PromiseBroken(EmployeeRecord r) => Happened(r, TraitPair.Outlook, false, "was promised something and did not get it");
    public static void BrokeUpFight(EmployeeRecord r) => Happened(r, TraitPair.Fists, true, "broke up a fight");
    public static void LostFight(EmployeeRecord r) => Happened(r, TraitPair.Fists, false, "lost a fight");

    /// <summary>Close to a rotten pallet, whether it bothers them or not.</summary>
    public static void NearRot(EmployeeRecord r)
    {
        if (r == null || !GrowthService.Active) return;
        var g = GrowthService.Of(r);
        if (g.rotDay == GameWeek.Today) return;
        g.rotDay = GameWeek.Today;
        if (++g.rotDays < TraitRules.RotDays) return;
        g.rotDays = 0;
        Happened(r, TraitPair.Stomach, true, $"has worked beside rotten stock for {TraitRules.RotDays} days");
    }

    /// <summary>Midnight, before the day's minutes are reset.</summary>
    public static void DayEnded(EmployeeRecord r)
    {
        if (r == null || !GrowthService.Active) return;
        var g = GrowthService.Of(r);
        g.coldMinutes = 0f;
        if (r.overtimeMinutesToday < 30 || ++g.overtimeShifts < TraitRules.OvertimeShifts) return;
        g.overtimeShifts = 0;
        Happened(r, TraitPair.Overtime, r.morale >= 50f, $"has worked {TraitRules.OvertimeShifts} shifts with overtime");
    }

    // ── breaks ────────────────────────────────────────────────────────────────────────────────────────────

    /// <summary>A break taken to its end: who was sitting there with them?</summary>
    public static void Rested(EmployeeIdentity e)
    {
        if (e == null || !GrowthService.Active || EmployeeRegistry.Instance == null) return;
        foreach (var o in EmployeeRegistry.Instance.All)
        {
            if (o == null || o == e || o.Record == null || !BreakService.IsOnRealBreak(o) || SameFloor.Distance(o.transform.position, e.transform.position) > BreakMeters) continue;
            if (TraitEffects.On(o.Record, TraitPair.Jokes, true))
            {
                EmployeeFeelings.Add(e, Feeling.Fun, CompanyFeeling);
                Say(o, "Why did the pallet break up? Too much baggage.", "I used to hate wrapping. Then it grew on me. Around me.", "What do you call a slow forklift? Overtime.", "My ex was like this coffee. Bitter, and gone by lunch.", "I told HR a joke. They filed it.");
            }
            else if (TraitEffects.On(o.Record, TraitPair.Jokes, false))
            {
                EmployeeFeelings.Add(e, Feeling.Appreciated, -CompanyFeeling);
                Say(o, "I'm not saying anything. But people are talking.", "You did not hear this from me.", "Somebody said something about you. I said nothing. Loudly.", "I heard they're cutting hours. Yours, mostly.");
            }
        }
    }

    // ── once a second ─────────────────────────────────────────────────────────────────────────────────────

    private void Update()
    {
        _tick -= Time.deltaTime;
        if (_tick > 0f) return;
        _tick = 1f;
        if (EmployeeRegistry.Instance == null || GameWeek.Service() == null || ShiftDutyService.Loading || !GrowthService.Active) { _last = _lastHour = -1; return; }
        long now = GameWeek.NowMinute;
        long step = _last < 0 ? 0 : now - _last;
        _last = now;
        if (step is > 0 and <= 30) Cold(step);
        if (PestService.Count > 0) Rats(now);
        Morning(now);
        long hour = now / 60;
        if (_lastHour >= 0 && hour == _lastHour + 1) Hour(now);
        _lastHour = hour;
    }

    private static void Cold(long minutes)
    {
        if (!CoolingService.Active) return;
        foreach (var e in EmployeeRegistry.Instance.All)
            if (e != null && e.Record != null && HrService.OnTheClock(e) && e.transform.position.y < 4f && CoolingService.RoomAt(e.transform.position) is { } room && room.temp < ColdGearRules.FreezerMax)
                GrowthService.Of(e.Record).coldMinutes += minutes;
    }

    private static void Rats(long now)
    {
        foreach (var rat in PestService.Seen)
        {
            if (rat == null || rat.Dying) continue;
            foreach (var e in EmployeeRegistry.Instance.All)
            {
                if (e == null || e.Record == null || e.SystemManaged || !HrService.OnTheClock(e) || SameFloor.Distance(e.transform.position, rat.transform.position) > RatMeters) continue;
                var r = e.Record;
                if (TraitEffects.On(r, TraitPair.Rats, true)) continue;
                if (TraitEffects.On(r, TraitPair.Rats, false)) { Scare(e, rat.transform.position, now); continue; }
                if (s_metRat.TryGetValue(r.employeeGuid, out int day) && day == GameWeek.Today) continue;
                s_metRat[r.employeeGuid] = GameWeek.Today;
                Happened(r, TraitPair.Rats, false, "met a rat up close");
            }
        }
    }

    private static void Scare(EmployeeIdentity e, Vector3 rat, long now)
    {
        string id = e.Record.employeeGuid;
        if (s_scaredUntil.TryGetValue(id, out long until) && now < until || !CrewStage.Available(e)) return;
        Vector3 away = e.transform.position - rat; away.y = 0f; away = away.sqrMagnitude > 0.01f ? away.normalized : Vector3.forward;
        Vector3? spot = null;
        for (int i = 0; i < 6 && spot == null; i++) spot = CrewStage.Reachable(e, e.transform.position + Quaternion.Euler(0f, (i % 2 == 0 ? 25f : -25f) * i, 0f) * away * (14f - i), 2f);
        if (spot == null) return;
        var part = new CrewStage.Part { e = e, spot = spot.Value, look = () => rat, clips = new[] { "Surprised", "Standing Arguing" }, minutes = ScaredMinutes, patience = 10, what = "Hiding from a rat", lineGap = 8f,
            lines = new[] { "It LOOKED at me.", "It had hands. Little hands!", "I'm not going back in there.", "Burn it down. Burn it all down.", "It was the size of a boot!" } };
        if (!CrewStage.Join(part)) return;
        s_scaredUntil[id] = now + ScaredAgain;
        Say(e, "RAT! RAT! RAAAT!", "AAAAAAH!", "NOPE! NOPE! NOPE!");
    }

    // ── every hour ────────────────────────────────────────────────────────────────────────────────────────

    private static void Hour(long now)
    {
        int today = GameWeek.Today;
        var on = new List<EmployeeIdentity>();
        foreach (var e in EmployeeRegistry.Instance.All) if (e != null && e.Record != null && HrService.OnTheClock(e)) on.Add(e);
        foreach (var e in on)
        {
            var r = e.Record; var g = GrowthService.Of(r);
            if (TraitEffects.On(r, TraitPair.Snacks, true) && (g.donutDay == 0 || today - g.donutDay >= 7) && on.Count > 1)
            {
                g.donutDay = today;
                foreach (var o in on) EmployeeMorale.Change(o, DonutMorale, "donuts");
                Say(e, "Donuts! Nobody tell the scale.", "I smuggled in a dozen. Eleven. Ten.");
                SystemsLogWindow.Log($"{r.employeeName} brought donuts for everybody. Morale +{DonutMorale:0}.");
            }
            if (TraitEffects.On(r, TraitPair.Snacks, false) && g.lunchDay != today && on.Count > 1 && Random.value < 0.3f)
            {
                var victim = on[Random.Range(0, on.Count)];
                if (victim != e)
                {
                    g.lunchDay = today;
                    EmployeeMorale.Change(victim, -1f, "somebody ate their lunch");
                    Say(victim, "WHO ate my lunch?!", "It had my NAME on it!", "There was a sandwich here. There WAS.");
                    SystemsLogWindow.Log($"{victim.Record.employeeName}'s lunch is gone. Again.");
                }
            }
            if (TraitEffects.On(r, TraitPair.Talk, false)) Blurt(e, on, today);
            if (TraitEffects.On(r, TraitPair.Fame, false) && Random.value < StoryPerHour) Story(e, today);
            if (PestService.Count > 0 && TraitEffects.On(r, TraitPair.Rats, true) && Random.value < CatchPerHour) Catch(e);
        }
        Steal(on, today);
    }

    private static void Blurt(EmployeeIdentity e, List<EmployeeIdentity> on, int today)
    {
        int heard = 0;
        foreach (var o in on)
        {
            if (o == e || SameFloor.Distance(o.transform.position, e.transform.position) > FilterMeters) continue;
            string id = o.Record.employeeGuid;
            float lost = s_rude.TryGetValue(id, out var had) && had.day == today ? had.lost : 0f;
            if (lost >= MostRudeADay) continue;
            s_rude[id] = (today, lost + RudeMorale);
            EmployeeMorale.Change(o.Record, -RudeMorale, "things somebody said out loud");
            heard++;
        }
        if (heard > 0) Say(e, "You look terrible. Are you sick or is that it?", "I give your marriage a year.", "That haircut was a choice.", "Are you always this slow, or is it Tuesday?", "I'd fire you. No offense.");
    }

    private static void Story(EmployeeIdentity e, int today)
    {
        string id = e.Record.employeeGuid;
        int n = s_stories.TryGetValue(id, out var had) && had.day == today ? had.n : 0;
        if (n >= StoriesADay || !CrewStage.Available(e)) return;
        if (CrewStage.Reachable(e, e.transform.position, 1.5f) is not { } spot) return;
        if (CrewStage.Join(new CrewStage.Part { e = e, spot = spot, clips = new[] { "Talking", "Happy Idle", "Laughing" }, minutes = StoryMinutes, patience = 30, what = "Telling the story again", lineGap = 6f,
            lines = new[] { "So there I was. Aisle two. Alone.", "And THAT is when the pallet moved.", "You had to be there. I was there.", "Everybody clapped. Even the forklift.", "Wait, wait, this is the good part.", "I still have the scar. Want to see it?" } }))
            s_stories[id] = (today, n + 1);
    }

    private static void Catch(EmployeeIdentity e)
    {
        if (PestService.State.rats.Count == 0) return;
        int id = PestService.State.rats[Random.Range(0, PestService.State.rats.Count)].id;
        PestService.Catch(id);
        Say(e, "Got you, little buddy.", "Come here, sweetheart. Outside with you.");
        SystemsLogWindow.Log($"{e.Record.employeeName} caught a rat with bare hands and a kind word.");
    }

    // ── theft ─────────────────────────────────────────────────────────────────────────────────────────────

    /// <summary>One roll per hour, so that a shift of eight comes to the chance per shift. At most one theft a day in the building.</summary>
    private static void Steal(List<EmployeeIdentity> on, int today)
    {
        foreach (var e in on)
        {
            if (HrService.State.theftDay == today) return;
            var r = e.Record;
            if (Random.value < TraitRules.TheftPerShift(r.skillLevel, TraitEffects.On(r, TraitPair.Honesty, false), TraitEffects.On(r, TraitPair.Honesty, true)) / 8f) Take(e);
        }
    }

    /// <summary>One real case off a stocked pick face that no job and no order is waiting for. False = there is none.</summary>
    public static bool Take(EmployeeIdentity e)
    {
        if (!ServiceLocator.TryGet(out InventoryService stock) || stock == null || LocationRegistry.PickLocations == null) return false;
        LocationData pick = null; PalletMasterRecord from = null; int n = 0;
        foreach (var l in LocationRegistry.PickLocations)
        {
            if (l == null || string.IsNullOrEmpty(l.PalletId) || l.Quantity < 2) continue;
            var p = stock.GetPallet(l.PalletId);
            if (p == null || p.Quantity < 2 || p.IsContaminated || PalletLifecycleResolver.ForRecord(p) != PalletLifecycle.Available || Random.Range(0, ++n) != 0) continue;
            pick = l; from = p;
        }
        if (pick == null) return false;
        stock.PickFromPallet(from.PalletId, 1);
        pick.Pick(1);
        GameCore.Actors.OrderSelectionTaskDriver.TrimPickFace(pick, from.PalletId, stock, e.transform.position);

        bool watched = false, honest = false; string by = null;
        foreach (var o in EmployeeRegistry.Instance.All)
        {
            if (o == null || o == e || o.Record == null || !HrService.OnTheClock(o)) continue;
            bool boss = o.Record.role == EmployeeRole.Supervisor || SecurityGuardPatrol.IsPatrolling(o);
            if (boss && SameFloor.Distance(o.transform.position, e.transform.position) <= TraitRules.SeenMeters) { watched = true; by = o.Record.employeeName; }
            else if (TraitEffects.On(o.Record, TraitPair.Honesty, true)) { honest = true; by ??= o.Record.employeeName; }
        }
        HrService.State.theftDay = GameWeek.Today;
        HrService.State.thefts.Add(new Theft { thief = e.Record.employeeGuid, item = stock.GetSkuData(from.SkuId)?.ItemDescription ?? from.SkuId, slot = pick.Address, by = by, day = GameWeek.Today, named = TraitRules.Named(watched, honest, Random.value, Random.value) });
        return true;
    }

    /// <summary>The morning after somebody counts, and it does not add up.</summary>
    private static void Morning(long now)
    {
        var l = HrService.State.thefts;
        for (int i = l.Count - 1; i >= 0; i--)
        {
            var t = l[i];
            if (GameWeek.Today <= t.day || (GameWeek.Today == t.day + 1 && now % 1440 < TraitRules.TheftAlertHour * 60)) continue;
            l.RemoveAt(i);
            var e = EmployeeRegistry.Instance.GetByGuid(t.thief);
            string gone = $"A case of {t.item} is missing from {t.slot}";
            if (t.named && e != null && e.Record != null)
            {
                string name = e.Record.employeeName;
                HudAlerts.Raise("theft:" + t.day, HudAlertLevel.Warning, $"{name} stole a case", $"{gone}. {t.by} saw it.", null, 120f);
                SystemsLogWindow.LogWarning($"{gone}. {t.by} says it was {name}.");
                EmployeeCareer.Note(e.Record, $"Stole a case of {t.item}", 2);
                HrService.File(e, Infraction.Theft, $"Took a case of {t.item} home from {t.slot}.", t.by);
            }
            else
            {
                HudAlerts.Raise("theft:" + t.day, HudAlertLevel.Warning, "Somebody stole a case", $"{gone}. Nobody saw anything. Of course.", null, 120f);
                SystemsLogWindow.LogWarning($"{gone}. Nobody saw a thing.");
            }
        }
    }
}
