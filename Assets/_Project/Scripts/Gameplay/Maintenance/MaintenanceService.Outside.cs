using System.Collections;
using System.Collections.Generic;
using System.Linq;
using GameCore.Economy;
using GameCore.Services;
using UnityEngine;
using Random = UnityEngine.Random;

/// <summary>The mechanic from outside (2026-12-24): dear, needs no shop. Drives in, walks to every machine that waits for him, fixes it where it stands and
/// drives off, like the plumber. The order is saved with the machine (<see cref="MachineCondition.OutsideDue"/>).</summary>
public partial class MaintenanceService
{
    private const string OutsideVan = "Maintenance/MechanicVan";
    private const int NoRoadMinutes = 90, TripMinutes = 180, OnSiteMinutes = 45;

    /// <summary>What was paid for a machine that is on order, so the money comes back when it is sold before he is there.</summary>
    private static readonly Dictionary<MachineCondition, int> s_ordered = new();
    private EmployeeCar _van;
    private GameObject _crew;
    private MachineCondition _at;
    private long _vanSince;

    /// <summary>Why he cannot be called, null when he can.</summary>
    public static string WhyNoOutside(MachineCondition m)
    {
        if (m == null || m.State != MachineState.Broken) return m != null && m.State == MachineState.OutsideOrdered ? "He is on his way already." : "Only for a machine that is broken down.";
        if (m.Mechanic != null) return "Your own mechanic is on it.";
        return ServiceLocator.TryGet(out MoneyService money) && money != null && money.CanAfford(MaintenanceRules.OutsidePrice(m.Kind)) ? null : "You can't afford him.";
    }

    public static bool CallOutside(MachineCondition m)
    {
        if (WhyNoOutside(m) != null || !ServiceLocator.TryGet(out MoneyService money)) return false;
        int price = MaintenanceRules.OutsidePrice(m.Kind);
        Pay(money, price, OutsideLine);
        m.OutsideDue = GameWeek.NowMinute + Random.Range(MaintenanceRules.OutsideMin, MaintenanceRules.OutsideMax);
        m.SetState(MachineState.OutsideOrdered);
        s_ordered[m] = price;
        SystemsLogWindow.Log($"An outside mechanic is coming for {m.Battery.Label}, ${price:N0}.");
        return true;
    }
    private const string OutsideLine = "Outside mechanic";

    private static string OutsideStatus(MachineCondition m) => s_instance != null && s_instance._at == m ? "The outside mechanic is working on it."
        : m.OutsideDue > GameWeek.NowMinute ? $"The outside mechanic gets here around {GameWeek.Clock((int)(m.OutsideDue % 1440))}." : "The outside mechanic is on the way in.";

    private static bool Waits(MachineCondition m, long now) => m != null && m.isActiveAndEnabled && m.State == MachineState.OutsideOrdered && m.OutsideDue <= now;
    private static MachineCondition Due(long now, HashSet<MachineCondition> not = null) => MachineCondition.All.FirstOrDefault(m => Waits(m, now) && (not == null || !not.Contains(m)));

    private static void Outside(long now)
    {
        foreach (var m in MachineCondition.All) if (m.State == MachineState.OutsideOrdered && !s_ordered.ContainsKey(m)) s_ordered[m] = MaintenanceRules.OutsidePrice(m.Kind);   // out of a save
        foreach (var m in s_ordered.Keys.ToArray())
        {
            if (m != null && m.isActiveAndEnabled) { if (m.State != MachineState.OutsideOrdered) s_ordered.Remove(m); continue; }
            // sold (or its sale undone later: then he has to be called again)
            if (ServiceLocator.TryGet(out MoneyService money) && money != null) { money.ReverseDeduct(s_ordered[m], FinanceCategory.Maintenance); SystemsLogWindow.Log($"The outside mechanic was called off: ${s_ordered[m]:N0} back."); }
            s_ordered.Remove(m);
            if (m != null) { m.OutsideDue = 0; m.SetState(MachineState.Broken); }
        }
        if (s_instance != null) s_instance.Van(now);
    }

    private void Van(long now)
    {
        if (_van != null)
        {
            if (now - _vanSince > TripMinutes && Due(now) != null)
            {
                Debug.LogWarning("[MaintenanceService] The outside mechanic's visit did not finish - fixed without it.");
                OutsideGone(true); Quietly(now);
            }
            return;
        }
        if (_crew != null) OutsideGone(false);   // the van was taken away under him
        var m = Due(now);
        if (m == null) return;
        var prefab = Resources.Load<GameObject>(OutsideVan);
        if (prefab == null || !EmployeeCarService.HasYard || now - m.OutsideDue > NoRoadMinutes) { Quietly(now); return; }
        _van = EmployeeCarService.TryDispatchAmbulance(prefab, m.transform.position, OnScene, "Mechanic's Van");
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
        SystemsLogWindow.Log($"The outside mechanic fixed {m.Battery.Label}.");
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
        var hands = ToolHands.For(man);
        Vector3 home = van.BackDoors;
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
                Debug.LogWarning($"[MaintenanceService] No way on foot to {m.name} - fixed without the outside mechanic.");
                Finish(m); continue;
            }
            yield return Go(way, m.Battery.BodyCentre);
            if (man == null) yield break;
            if (!Waits(m, GameWeek.NowMinute)) continue;       // sold on the way
            _at = m;
            WorldSpeechBubbles.Show(man, SanitationLines.Pick(MaintenanceLines.Outside), 4f);
            tools.cart.SetPositionAndRotation(man.position + man.right * 0.75f, man.rotation);
            tools.wrench.gameObject.SetActive(true); hands.Wrench(tools.wrench);
            long done = GameWeek.NowMinute + OnSiteMinutes; float sound = 0.5f;
            while (GameWeek.NowMinute < done && man != null && Waits(m, long.MaxValue))
            {
                sound -= Time.deltaTime;
                if (sound <= 0f) { sound = Random.Range(2.5f, 5f); Sound(Random.value < 0.7f ? "Ratchet" : "Hammer", man.position); }
                AmbulanceService.Walk(man, anim, man.position, m.Battery.BodyCentre);
                yield return null;
            }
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
