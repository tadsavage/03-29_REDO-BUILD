using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The concrete steps (2026-12-27): one square wide, two long, from the yard up to a foundation's floor. Put side by side they make one wide flight.
/// Pivot = the middle of the upper square, on the yard; they climb toward local +Z. People walk on <see cref="Walk"/> (NavMeshManager adds it to
/// the bake); it is too steep for machines. Where steps lead up, <see cref="DockLedgeSetup"/> leaves out its climbing link.
/// </summary>
public class ConcreteSteps : MonoBehaviour
{
    public const float Cell = 1.325f, Rise = 1.106f;   // Rise = top of a foundation's floor tile
    public const int Steps = 6;

    [SerializeField] private Mesh walk;
    public Mesh Walk => walk;

    private static readonly List<ConcreteSteps> s_all = new();
    public static IReadOnlyList<ConcreteSteps> All => s_all;

    private void OnEnable() { if (!s_all.Contains(this)) s_all.Add(this); }
    private void OnDisable() => s_all.Remove(this);

    /// <summary>True when steps climb up to a floor edge facing <paramref name="outward"/>, with their upper square at <paramref name="square"/>.</summary>
    public static bool LeadUpTo(Vector3 square, Vector3 outward)
    {
        foreach (var s in s_all)
        {
            if (s == null) continue;
            var p = s.transform.InverseTransformPoint(square);
            if (Mathf.Abs(p.x) < Cell * 0.5f && Mathf.Abs(p.z) < Cell * 0.5f && Vector3.Dot(s.transform.forward, outward) < -0.9f) return true;
        }
        return false;
    }
}
