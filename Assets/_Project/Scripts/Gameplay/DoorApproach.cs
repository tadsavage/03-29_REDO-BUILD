using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Predicts whether a person (employee or V-mode player) or piece of equipment is actually heading
/// through a door and should start it opening early enough to finish right as they arrive.
/// Samples positions once per frame so every door checks against the same smoothed velocities.
/// </summary>
public static class DoorApproach
{
    public struct Mover
    {
        public Vector3 Position;
        public Vector3 Velocity;
        public bool IsMachine;
    }

    private struct Tracked
    {
        public Vector3 Pos;
        public Vector3 Vel;
    }

    private static readonly Dictionary<object, Tracked> s_tracked = new();
    private static readonly List<Mover> s_movers = new();
    private static readonly List<object> s_seen = new();
    private static readonly object PlayerKey = new();
    private static int s_lastFrame = -1;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        s_tracked.Clear();
        s_movers.Clear();
        s_seen.Clear();
        s_lastFrame = -1;
    }

    private static void Sample()
    {
        if (s_lastFrame == Time.frameCount) return;
        s_lastFrame = Time.frameCount;

        float dt = JumpInPlayer.DoorDelta;
        if (dt <= 0.0001f) dt = Time.unscaledDeltaTime;
        dt = Mathf.Clamp(dt, 0.001f, 0.25f);

        s_movers.Clear();
        s_seen.Clear();

        void Track(object key, Vector3 pos, bool isMachine)
        {
            s_seen.Add(key);
            Vector3 vel = Vector3.zero;
            if (s_tracked.TryGetValue(key, out var prev))
            {
                Vector3 raw = (pos - prev.Pos) / dt;
                // Ignore teleports / spawns / scene loads
                if (raw.sqrMagnitude < 25f * 25f)
                    vel = Vector3.Lerp(prev.Vel, raw, 0.55f);
            }
            s_tracked[key] = new Tracked { Pos = pos, Vel = vel };
            s_movers.Add(new Mover { Position = pos, Velocity = vel, IsMachine = isMachine });
        }

        if (JumpInPlayer.IsActive)
            Track(PlayerKey, JumpInPlayer.Feet, false);

        var machines = MachineCondition.All;
        for (int i = 0; i < machines.Count; i++)
        {
            var m = machines[i];
            if (m == null || !m.isActiveAndEnabled) continue;
            Track(m, m.transform.position, true);
        }

        var reg = EmployeeRegistry.Instance;
        if (reg != null)
        {
            foreach (var e in reg.All)
            {
                if (e == null || !e.isActiveAndEnabled) continue;
                Track(e, e.transform.position, false);
            }
        }

        // Occasionally prune stale tracked objects so the dictionary never grows unbounded.
        if (s_tracked.Count > s_seen.Count + 64)
        {
            var keep = new HashSet<object>(s_seen);
            var dead = new List<object>();
            foreach (var k in s_tracked.Keys) if (!keep.Contains(k)) dead.Add(k);
            for (int i = 0; i < dead.Count; i++) s_tracked.Remove(dead[i]);
        }
    }

    /// <summary>
    /// True if any tracked mover (person, V-mode player, or optionally machine) is already right in
    /// the doorway or heading toward it fast enough that the door must start opening now to be clear
    /// when they arrive.
    /// </summary>
    public static bool ShouldOpen(
        Transform door,
        float openSeconds,
        float halfWidth,
        float baseDepth,
        bool includeMachines,
        float maxLookahead,
        float leadMargin = 0.2f,
        float sideSlack = 0.4f,
        float maxVerticalDiff = 2.2f)
    {
        if (door == null) return false;
        Sample();

        Vector3 doorPos = door.position;
        Vector3 right = door.right;
        Vector3 forward = door.forward;
        right.y = 0f; if (right.sqrMagnitude < 1e-6f) right = Vector3.right; else right.Normalize();
        forward.y = 0f; if (forward.sqrMagnitude < 1e-6f) forward = Vector3.forward; else forward.Normalize();

        float openWindow = Mathf.Max(0.1f, openSeconds) + leadMargin;

        for (int i = 0; i < s_movers.Count; i++)
        {
            var m = s_movers[i];
            if (m.IsMachine && !includeMachines) continue;

            if (IsHeadingThrough(
                m.Position, m.Velocity, doorPos, right, forward,
                openWindow, halfWidth, baseDepth, maxLookahead, sideSlack, maxVerticalDiff))
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>Pure math check, shared by tests and runtime.</summary>
    public static bool IsHeadingThrough(
        Vector3 pos,
        Vector3 vel,
        Vector3 doorPos,
        Vector3 doorRight,
        Vector3 doorForward,
        float openWindowSeconds,
        float halfWidth,
        float baseDepth,
        float maxLookahead,
        float sideSlack,
        float maxVerticalDiff = 2.2f)
    {
        if (Mathf.Abs(pos.y - doorPos.y) > maxVerticalDiff) return false;

        Vector3 rel = pos - doorPos;
        float along = rel.x * doorForward.x + rel.z * doorForward.z;
        float across = rel.x * doorRight.x + rel.z * doorRight.z;

        // Already standing inside / right at the doorway
        if (Mathf.Abs(along) <= baseDepth && Mathf.Abs(across) <= halfWidth)
            return true;

        if (Mathf.Abs(along) > maxLookahead)
            return false;

        float vAlong = vel.x * doorForward.x + vel.z * doorForward.z;
        float vAcross = vel.x * doorRight.x + vel.z * doorRight.z;

        // Must actually be moving toward the door plane
        float closingSpeed = along > 0f ? -vAlong : vAlong;
        if (closingSpeed < 0.15f)
            return false;

        float timeToDoor = Mathf.Abs(along) / closingSpeed;
        if (timeToDoor > openWindowSeconds)
            return false;

        // Projected sideways offset where they'll cross the door plane
        float crossAt = across + vAcross * timeToDoor;
        return Mathf.Abs(crossAt) <= halfWidth + sideSlack;
    }
}
