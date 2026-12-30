using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The guard shack's hinged door (2026-12-29). Swings outward around its right-hand hinge edge
/// (opposite the handle) using the same feel, sounds, and unscaled-time motion as <see cref="BathroomStall"/>.
///   - On foot (<see cref="JumpInPlayer"/>): approach from outside or inside and press F to open/close;
///     a door left open with nobody passing through creaks shut after a few seconds.
///   - Guards: scripted from <see cref="GuardController.Shack"/>'s <c>LeavingShack</c> / <c>EnteringShack</c>
///     states (no trigger box needed in the tight interior).
/// </summary>
public class GuardShackDoor : MonoBehaviour
{
    public Transform hinge;
    public Transform leaf;
    public float openAngle = -95f;          // negative Y swings outward (+X in shack local space)

    private const float OpenFor = 3f, PushedSpeed = 160f, CreakSpeed = 60f;
    private const float HalfWidth = 0.456f; // measured from GS_Door mesh bounds (0.912 m wide)
    private const float DoorHeight = 1.99f;
    private const float OpenEnoughAngle = 45f;

    private static readonly List<GuardShackDoor> s_all = new();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => s_all.Clear();

    public static IReadOnlyList<GuardShackDoor> All => s_all;

    /// <summary>Local-space door plane (shack root space) measured from the door mesh.</summary>
    public Vector3 ClosedCenterLocal { get; private set; }
    public Vector3 DoorSizeLocal { get; private set; }

    public bool IsClosed => Mathf.Abs(_angle) < 6f;
    public bool IsOpenEnough => Mathf.Abs(_angle) >= OpenEnoughAngle;

    /// <summary>Middle of the door leaf where it is right now (for prompts and sound).</summary>
    public Vector3 DoorPoint => hinge != null
        ? hinge.TransformPoint(0f, 0f, -HalfWidth)
        : transform.TransformPoint(ClosedCenterLocal);

    public bool Shut
    {
        get => _shut;
        set
        {
            if (_shut == value) return;
            _shut = value;
            _speed = PushedSpeed;
            _openFor = 0f;
            if (hinge != null) MessService.Sound("StallDoor", DoorPoint);
        }
    }

    private bool _shut = true;
    private bool _guardWasUsing;
    private float _angle, _openFor, _speed = PushedSpeed;

    /// <summary>Attaches and wires up the door on a guard shack root if <c>GS_Door</c> exists.</summary>
    public static GuardShackDoor Attach(GameObject shackRoot)
    {
        if (shackRoot == null) return null;
        var existing = shackRoot.GetComponent<GuardShackDoor>();
        if (existing != null) return existing;

        var door = FindDoor(shackRoot.transform);
        if (door == null) return null;

        var comp = shackRoot.AddComponent<GuardShackDoor>();
        comp.SetupHinge(door);
        return comp;
    }

    private static Transform FindDoor(Transform root)
    {
        var direct = root.Find("GS_Main/GS_Door");
        if (direct != null) return direct;
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == "GS_Door") return t;
        return null;
    }

    private void SetupHinge(Transform door)
    {
        leaf = door;
        var mf = door.GetComponent<MeshFilter>();
        if (mf == null || mf.sharedMesh == null) return;

        // Measure door bounds in shack root local space
        var doorBounds = BoundsInRoot(door, mf.sharedMesh.bounds);
        ClosedCenterLocal = doorBounds.center;
        DoorSizeLocal = doorBounds.size;

        // Determine which Z edge has the handle; hinges sit on the opposite edge.
        float hingeZ = doorBounds.max.z;
        var handle = door.Find("GS_Handle");
        if (handle != null && handle.TryGetComponent<MeshFilter>(out var hmf) && hmf.sharedMesh != null)
        {
            var hb = BoundsInRoot(handle, hmf.sharedMesh.bounds);
            hingeZ = hb.center.z < doorBounds.center.z ? doorBounds.max.z : doorBounds.min.z;
        }

        // Hinge sits near the outer X edge of the door (where the hinge pins are visible).
        var hingeLocal = new Vector3(doorBounds.max.x - 0.015f, doorBounds.center.y, hingeZ);

        // Choose swing sign so the door leaf swings outward (toward ExitPost if present).
        var exitPost = transform.Find("GuardAnchors/ExitPost");
        float outSign = 1f;
        if (exitPost != null)
        {
            var ep = transform.InverseTransformPoint(exitPost.position);
            outSign = ep.x >= doorBounds.center.x ? 1f : -1f;
        }
        float leafDirZ = doorBounds.center.z < hingeZ ? -1f : 1f;
        // Euler(0, theta, 0) * (0, 0, leafDirZ) has x = sin(theta) * leafDirZ.
        // To swing toward +X when leafDirZ < 0, theta must be negative.
        openAngle = Mathf.Abs(openAngle) * (outSign * leafDirZ > 0f ? 1f : -1f);

        // Create hinge pivot aligned with the shack root's axes, under GS_Door's parent.
        var hingeGo = new GameObject("GS_DoorHinge");
        hingeGo.transform.SetParent(door.parent, false);
        hingeGo.transform.position = transform.TransformPoint(hingeLocal);
        hingeGo.transform.rotation = transform.rotation;
        door.SetParent(hingeGo.transform, true);

        hinge = hingeGo.transform;
        _shut = true;
        _angle = 0f;
        hinge.localRotation = Quaternion.identity;
    }

    private Bounds BoundsInRoot(Transform t, Bounds localBounds)
    {
        var m = transform.worldToLocalMatrix * t.localToWorldMatrix;
        var min = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
        var max = new Vector3(float.MinValue, float.MinValue, float.MinValue);
        for (int ix = -1; ix <= 1; ix += 2)
            for (int iy = -1; iy <= 1; iy += 2)
                for (int iz = -1; iz <= 1; iz += 2)
                {
                    var p = m.MultiplyPoint3x4(localBounds.center + Vector3.Scale(localBounds.extents, new Vector3(ix, iy, iz)));
                    min = Vector3.Min(min, p);
                    max = Vector3.Max(max, p);
                }
        var b = new Bounds();
        b.SetMinMax(min, max);
        return b;
    }

    private void OnEnable()
    {
        if (!s_all.Contains(this)) s_all.Add(this);
    }

    private void OnDisable()
    {
        s_all.Remove(this);
    }

    /// <summary>True when <paramref name="worldPos"/> is close enough to the doorway (outside or inside) to press F.</summary>
    public bool CanInteract(Vector3 worldPos)
    {
        var p = transform.InverseTransformPoint(worldPos);
        if (Mathf.Abs(p.y) > 1.5f) return false;
        float dx = p.x - ClosedCenterLocal.x;
        float dz = Mathf.Abs(p.z - ClosedCenterLocal.z);
        // Outside: up to ~1.7 m in front of the door; inside: up to ~1.6 m behind it.
        return dx > -1.6f && dx < 1.7f && dz < 1.15f;
    }

    /// <summary>True when <paramref name="worldPos"/> is right inside the doorway threshold (never squeeze the player with the closed block).</summary>
    public bool InThreshold(Vector3 worldPos)
    {
        var p = transform.InverseTransformPoint(worldPos);
        return Mathf.Abs(p.x - ClosedCenterLocal.x) < 0.30f && Mathf.Abs(p.z - ClosedCenterLocal.z) < 0.65f;
    }

    /// <summary>Solid block box for <see cref="JumpInPlayer"/> while the door is closed.</summary>
    public void GetClosedBlock(out Vector3 worldPos, out Quaternion worldRot, out Vector3 size)
    {
        worldPos = transform.TransformPoint(ClosedCenterLocal);
        worldRot = transform.rotation;
        size = new Vector3(Mathf.Max(0.08f, DoorSizeLocal.x), DoorHeight, Mathf.Max(0.85f, DoorSizeLocal.z));
    }

    /// <summary>Player toggled the door with F.</summary>
    public void ToggleByPlayer()
    {
        Shut = !Shut;
    }

    private bool IsGuardUsingDoor()
    {
        var g = GuardController.Shack;
        if (g == null || !g.isActiveAndEnabled) return false;
        var st = g.State;
        return st == GuardController.GuardState.LeavingShack || st == GuardController.GuardState.EnteringShack;
    }

    /// <summary>Finds the shack door closest to <paramref name="worldPos"/> within <paramref name="maxDist"/>.</summary>
    public static GuardShackDoor Nearest(Vector3 worldPos, float maxDist = 5f)
    {
        GuardShackDoor best = null;
        float bestSq = maxDist * maxDist;
        for (int i = 0; i < s_all.Count; i++)
        {
            var d = s_all[i];
            if (d == null) continue;
            float sq = (d.DoorPoint - worldPos).sqrMagnitude;
            if (sq < bestSq) { bestSq = sq; best = d; }
        }
        return best;
    }

    private void Update()
    {
        if (hinge == null) return;

        bool guardUsing = IsGuardUsingDoor();
        if (guardUsing && !_guardWasUsing)
        {
            Shut = false;
        }
        else if (!guardUsing && _guardWasUsing)
        {
            Shut = true;
        }
        _guardWasUsing = guardUsing;

        SwingShut(guardUsing);

        float want = Shut ? 0f : openAngle;
        if (Mathf.Approximately(want, _angle)) return;
        _angle = Mathf.MoveTowards(_angle, want, _speed * JumpInPlayer.DoorDelta);
        if (Shut && _angle == 0f) MessService.Sound("StallLatch", DoorPoint);
        hinge.localRotation = Quaternion.Euler(0f, _angle, 0f);
    }

    /// <summary>Like <see cref="BathroomStall"/>: a door left open with no guard passing through creaks shut after 3 real seconds.</summary>
    private void SwingShut(bool guardUsing)
    {
        if (Shut || guardUsing) { _openFor = 0f; return; }
        if (Time.timeScale == 0f && !JumpInPlayer.IsActive) return;
        _openFor += Mathf.Min(Time.unscaledDeltaTime, 0.1f);
        if (_openFor < OpenFor) return;
        _shut = true;
        _speed = CreakSpeed;
        MessService.Sound("StallCreak", DoorPoint);
    }
}
