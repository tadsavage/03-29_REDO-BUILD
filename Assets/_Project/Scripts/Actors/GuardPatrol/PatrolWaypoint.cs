using System.Collections.Generic;
using UnityEngine;

/// <summary>An extra stop for guards on patrol (2026-12-25). Not needed: they find racks, doors, barriers, the break room and the dumpster themselves. Put it on an
/// empty object where you want them to look too; it has to be somewhere a person can walk.</summary>
public class PatrolWaypoint : MonoBehaviour
{
    [Tooltip("They face along the blue arrow while they look around.")] public bool useFacing = true;
    [Min(0), Tooltip("How many times as often as an ordinary stop they pick it.")] public int weight = 2;

    private static readonly List<PatrolWaypoint> s_all = new();
    public static IReadOnlyList<PatrolWaypoint> All => s_all;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => s_all.Clear();

    private void OnEnable() { if (!s_all.Contains(this)) s_all.Add(this); }
    private void OnDisable() => s_all.Remove(this);

    private void OnDrawGizmos() { Gizmos.color = new Color(0.2f, 0.45f, 1f); Gizmos.DrawWireSphere(transform.position + Vector3.up * 0.2f, 0.25f); Gizmos.DrawRay(transform.position + Vector3.up * 0.2f, transform.forward); }
}
