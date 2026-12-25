using UnityEngine;

/// <summary>How far apart on foot, ignoring small differences in height, but never through the ceiling: a person standing under a chair
/// upstairs has not arrived at it (2026-12-24).</summary>
public static class SameFloor
{
    const float Apart = 2f, Far = 1000f;

    public static bool Is(Vector3 a, Vector3 b) => Mathf.Abs(a.y - b.y) < Apart;

    /// <summary>The flat distance, or float.MaxValue between two floors.</summary>
    public static float Distance(Vector3 a, Vector3 b)
    {
        if (!Is(a, b)) return float.MaxValue;
        a.y = b.y = 0f;
        return Vector3.Distance(a, b);
    }

    /// <summary>The flat way from b to a. Between two floors it is a kilometer long, so nobody takes it for close.</summary>
    public static Vector3 Gap(Vector3 a, Vector3 b)
    {
        bool far = !Is(a, b);
        a -= b;
        a.y = 0f;
        return far ? (a.sqrMagnitude > 0.0001f ? a.normalized : Vector3.forward) * Far : a;
    }
}
