using System.Collections;
using System.Collections.Generic;
using System.Linq;
using GameCore.Economy;
using GameCore.Services;
using UnityEngine;
using Random = UnityEngine.Random;

/// <summary>Crownson, the repair company from outside (2026-12-24, renamed 12-30): dear, needs no shop, a day to get here. Two techs in beige jumpsuits
/// work on every machine that waits for them, an hour for every 10% of damage, and drive off. The order is saved with the machine
/// (<see cref="MachineCondition.OutsideDue"/>).</summary>
public partial class MaintenanceService
{
    private const string OutsideVan = "Maintenance/MechanicVan";
    private const int NoRoadMinutes = 90, TripMinutes = 180 + 4 * 600;   // room for a few dead machines in one visit

    /// <summary>What was paid for a machine that is on order, so the money comes back when it is sold before he is there.</summary>
    private static readonly Dictionary<MachineCondition, int> s_ordered = new();
    private EmployeeCar _van;
    private GameObject _crew;
    private MachineCondition _at;
    private long _vanSince;

    /// <summary>Why he cannot be called, null when he can.</summary>
    public static string WhyNoOutside(MachineCondition m)
    {
        if (m == null) return "Nothing to repair.";
        if (m.State == MachineState.OutsideOrdered) return "They are on the way already.";
        if (m.State is not (MachineState.Broken or MachineState.Working) || (m.State == MachineState.Working && m.Damage < 10f)) return "Nothing for them to do.";
        if (m.Mechanic != null) return "Your own mechanic is on it.";
        if (m.State == MachineState.Working && m.Battery != null && (m.Battery.IsBusy || m.Battery.CarryingPallet)) return "It is working. Call when it is free.";
        return ServiceLocator.TryGet(out MoneyService money) && money != null && money.CanAfford(MaintenanceRules.CrownsonPrice(m.Kind, m.Damage)) ? null : "You can't afford them.";
    }

    public static bool CallOutside(MachineCondition m)
    {
        if (WhyNoOutside(m) != null || !ServiceLocator.TryGet(out MoneyService money)) return false;
        int price = MaintenanceRules.CrownsonPrice(m.Kind, m.Damage);
        Pay(money, price, OutsideLine);
        m.OutsideDue = GameWeek.NowMinute + MaintenanceRules.CrownsonArrives;
        m.SetState(MachineState.OutsideOrdered);
        s_ordered[m] = price;
        SystemsLogWindow.Log($"Crownson is coming for {m.Battery.Label} tomorrow, ${price:N0}.");
        return true;
    }
    private const string OutsideLine = "Crownson repair";

    private static string OutsideStatus(MachineCondition m) => s_instance != null && s_instance._at == m ? "Crownson is working on it."
        : m.OutsideDue > GameWeek.NowMinute ? $"Crownson gets here in {(m.OutsideDue - GameWeek.NowMinute) / 60}h {(m.OutsideDue - GameWeek.NowMinute) % 60}m, around {GameWeek.Clock((int)(m.OutsideDue % 1440))}." : "Crownson is on the way in.";

    private static bool Waits(MachineCondition m, long now) => m != null && m.isActiveAndEnabled && m.State == MachineState.OutsideOrdered && m.OutsideDue <= now;
    private static MachineCondition Due(long now, HashSet<MachineCondition> not = null) => MachineCondition.All.FirstOrDefault(m => Waits(m, now) && (not == null || !not.Contains(m)));

    private static void Outside(long now)
    {
        foreach (var m in MachineCondition.All) if (m.State == MachineState.OutsideOrdered && !s_ordered.ContainsKey(m)) s_ordered[m] = MaintenanceRules.CrownsonPrice(m.Kind, m.Damage);   // out of a save
        foreach (var m in s_ordered.Keys.ToArray())
        {
            if (m != null && m.isActiveAndEnabled) { if (m.State != MachineState.OutsideOrdered) s_ordered.Remove(m); continue; }
            // sold (or its sale undone later: then he has to be called again)
            if (ServiceLocator.TryGet(out MoneyService money) && money != null) { money.ReverseDeduct(s_ordered[m], FinanceCategory.Maintenance); SystemsLogWindow.Log($"Crownson was called off: ${s_ordered[m]:N0} back."); }
            s_ordered.Remove(m);
            if (m != null) { m.OutsideDue = 0; m.SetState(m.ForksOff ? MachineState.Broken : MaintenanceRules.Unfinished(m.Damage)); }
        }
        if (s_instance != null) s_instance.Van(now);
    }

    private void Van(long now)
    {
        if (_van != null)
        {
            if (now - _vanSince > TripMinutes && Due(now) != null)
            {
                Debug.LogWarning("[MaintenanceService] Crownson's visit did not finish - fixed without it.");
                OutsideGone(true); Quietly(now);
            }
            return;
        }
        if (_crew != null) OutsideGone(false);   // the van was taken away under him
        var m = Due(now);
        if (m == null) return;
        var prefab = Resources.Load<GameObject>(OutsideVan);
        if (prefab == null || !EmployeeCarService.HasYard || now - m.OutsideDue > NoRoadMinutes)
        {
            if (now >= m.OutsideDue + MaintenanceRules.CrownsonMinutes(m.Damage)) Finish(m);   // no show, but the work still takes its hours
            return;
        }
        _van = EmployeeCarService.TryDispatchAmbulance(prefab, m.transform.position, OnScene, "Crownson Van");
        _vanSince = now;
    }

    private static void OutsideGone(bool destroy)
    {
        if (destroy) s_ordered.Clear();
        if (s_instance == null) return;
        if (s_instance._crew != null) Destroy(s_instance._crew);
        s_instance._crew = null; s_instance._at = null;
        if (!destroy) return;
        if (s_instance._van != null) Destroy(s_instance._van.gameObject);
        s_instance._van = null;
    }

    private static void Finish(MachineCondition m)
    {
        s_ordered.Remove(m);
        m.Fixed(); m.Battery.CallDriverBack();
        SystemsLogWindow.Log($"Crownson repaired {m.Battery.Label}.");
    }
    private static void Quietly(long now) { while (Due(now) is { } m) Finish(m); }

    /// <summary>Run by the van, standing at the building.</summary>
    private IEnumerator OnScene(EmployeeCar car)
    {
        yield return new WaitForSeconds(0.7f);
        var van = car.GetComponent<VendingVan>();
        _crew = new GameObject("MechanicCrew");
        var man = CleanupService.Extra(van.vendor, van.BackDoors, car.transform.rotation * Quaternion.Euler(0f, 180f, 0f), _crew.transform).transform;
        var anim = man.GetComponentInChildren<Animator>();
        var tools = new Job(); MakeProps(tools); tools.props.transform.SetParent(_crew.transform, true);
        CrownsonKit.Dress(man);
        var helper = CleanupService.Extra(van.vendor, van.BackDoors + car.transform.right * 0.7f, car.transform.rotation * Quaternion.Euler(0f, 180f, 0f), _crew.transform).transform;
        var helperAnim = helper.GetComponentInChildren<Animator>();
        CrownsonKit.Dress(helper);
        foreach (var a in new[] { man.GetComponentInChildren<Animator>(), helperAnim }) if (a != null && a.HasState(0, Animator.StringToHash("Idle"))) a.Play("Idle", 0);   // or they stand arms out
        var chests = new[] { CrownsonKit.Chest(_crew.transform), CrownsonKit.Chest(_crew.transform) };
        foreach (var c in chests) c.gameObject.SetActive(false);
        var hands = ToolHands.For(man);
        Vector3 home = van.BackDoors;
        IEnumerator Follow(Vector3 to, Vector3 look)
        {
            if (AmbulanceService.Way(helper.position, to) is not { } path) yield break;
            foreach (var p in path)
                while (helper != null && (helper.position - p).sqrMagnitude > 0.0025f) { AmbulanceService.Walk(helper, helperAnim, p, look); yield return null; }
            if (helper != null) AmbulanceService.Walk(helper, helperAnim, helper.position, look);
        }
        IEnumerator Go(List<Vector3> way, Vector3 look)
        {
            hands.Push(tools.cart);
            foreach (var p in way)
                while (man != null && (man.position - p).sqrMagnitude > 0.0025f) { AmbulanceService.Walk(man, anim, p, look); yield return null; }
            for (float t = 0f; t < 0.5f && man != null; t += Time.deltaTime) { AmbulanceService.Walk(man, anim, man.position, look); yield return null; }
        }
        var tried = new HashSet<MachineCondition>();
        while (man != null && Due(GameWeek.NowMinute, tried) is { } m)
        {
            tried.Add(m);
            var way = WayTo(m, man.position);
            if (way == null)
            {
                Debug.LogWarning($"[MaintenanceService] No way on foot to {m.name} - fixed without Crownson.");
                Finish(m); continue;
            }
            // the helper goes round to the other side
            var mid = m.Battery.BodyCentre; mid.y = m.transform.position.y;
            var other = mid * 2f - way[way.Count - 1]; other.y = way[way.Count - 1].y;
            var follow = StartCoroutine(Follow(other, mid));
            yield return Go(way, m.Battery.BodyCentre);
            if (man == null) yield break;
            if (!Waits(m, GameWeek.NowMinute)) continue;       // sold on the way
            _at = m;
            for (int i = 0; i < chests.Length; i++)
            {
                var t = m.transform; var half = m.Battery.BodyHalfExtents;
                chests[i].SetPositionAndRotation(mid + (i == 0 ? t.right : -t.right) * (half.x + 0.75f) + t.forward * (i == 0 ? 0.8f : -0.8f), t.rotation * Quaternion.Euler(0f, i == 0 ? -90f : 90f, 0f));
                chests[i].gameObject.SetActive(true);
            }
            WorldSpeechBubbles.Show(man, SanitationLines.Pick(MaintenanceLines.Outside), 4f);
            tools.cart.SetPositionAndRotation(man.position + man.right * 0.75f, man.rotation);
            tools.wrench.gameObject.SetActive(true); hands.Wrench(tools.wrench);
            long done = GameWeek.NowMinute + MaintenanceRules.CrownsonMinutes(m.Damage); float sound = 0.5f;
            while (GameWeek.NowMinute < done && man != null && Waits(m, long.MaxValue))
            {
                sound -= Time.deltaTime;
                if (sound <= 0f) { sound = Random.Range(2.5f, 5f); Sound(Random.value < 0.7f ? "Ratchet" : "Hammer", man.position); }
                AmbulanceService.Walk(man, anim, man.position, m.Battery.BodyCentre);
                yield return null;
            }
            if (follow != null) StopCoroutine(follow);
            foreach (var c in chests) if (c != null) c.gameObject.SetActive(false);
            _at = null; tools.wrench.gameObject.SetActive(false);
            if (man == null) yield break;
            if (Waits(m, long.MaxValue)) { Finish(m); WorldSpeechBubbles.Show(man, SanitationLines.Pick(MaintenanceLines.Done), 4f); }
        }
        if (man == null) yield break;
        if (AmbulanceService.Way(man.position, home) is { } back) yield return Go(back, home);
        OutsideGone(false);
        yield return new WaitForSeconds(0.8f);
    }

    /// <summary>To its side, its other side, its front or its back: whichever can be walked to.</summary>
    private static List<Vector3> WayTo(MachineCondition m, Vector3 from)
    {
        var t = m.transform; var mid = m.Battery.BodyCentre; mid.y = t.position.y; var half = m.Battery.BodyHalfExtents;
        foreach (var dir in new[] { t.right * (half.x + 0.6f), -t.right * (half.x + 0.6f), t.forward * (half.z + 0.5f), -t.forward * (half.z + 0.5f) })
            if (AmbulanceService.Way(from, mid + dir) is { } way) return way.ToList();
        return null;
    }
}
