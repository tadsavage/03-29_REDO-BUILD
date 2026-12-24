using System;
using System.Collections;
using System.Collections.Generic;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// The waste company's flatbed (2026-12-23): the ordinary truck without trailer walls, roof and doors. It drives its own short script (gate,
/// past the door, back in, slide the dumpster off or on, out) and has nothing to do with orders, POs or the truck state machine.
/// The back-in has the shape of TruckController's: the rear axle swings a quarter turn onto the door's line, then straight back.
/// </summary>
public class WasteTruck : MonoBehaviour
{
    private const float DriveSpeed = 6f, ReverseSpeed = 1.8f, BedTop = 1.05f, RearZ = -9.2f, AxleZ = -7.19f;
    private const float Straight = 3f, Arm = 9f;
    /// <summary>How far from the door the dumpster's near edge stands, and the truck's tail while it slides.</summary>
    public const float NearEdge = 0.9f;
    private const float TailOut = NearEdge + Dumpster.Length + 0.3f;
    private const float SlideMetres = TailOut - NearEdge;

    private readonly List<(Transform t, Vector3 hub)> _wheels = new();
    private Transform _cab;
    private Quaternion _cabRest;
    private Vector3 _cabAxis;
    private float _cabYaw, _groundY;

    /// <summary>The truck on the road at the gate, with the dumpster on its bed (or empty when it comes to fetch it).</summary>
    public static WasteTruck Make(GameObject truckPrefab, EmployeeCar.Yard yard)
    {
        // Under a switched-off parent nothing of the prefab wakes up, so the freight truck's own brain can be taken out first.
        var shelf = new GameObject("WasteTruckShelf"); shelf.SetActive(false);
        var go = Instantiate(truckPrefab, yard.spawn, yard.spawnRot, shelf.transform);
        go.name = "WasteTruck";
        foreach (var type in new[] { typeof(TruckController), typeof(NoWaypointIndicator), typeof(AiNavigation), typeof(EmoteBubble), typeof(BuildingHighlighter), typeof(BuildingData), typeof(PlacedObject) })
        {
            var c = go.GetComponent(type);
            if (c != null) DestroyImmediate(c);
        }
        var agent = go.GetComponent<NavMeshAgent>(); if (agent != null) agent.enabled = false;
        var body = go.GetComponent<Rigidbody>(); if (body != null) { body.isKinematic = true; body.useGravity = false; }

        var t = go.AddComponent<WasteTruck>();
        t._groundY = yard.spawn.y;
        t.Strip();
        go.AddComponent<NavMeshModifier>().ignoreFromBuild = true;
        go.transform.SetParent(null, true);
        go.transform.SetPositionAndRotation(yard.spawn, yard.spawnRot);
        Destroy(shelf);
        return t;
    }

    private void Strip()
    {
        Material paint = null;
        foreach (var tr in GetComponentsInChildren<Transform>(true))
        {
            string n = tr.name;
            if (n.StartsWith("Wheel") && tr.TryGetComponent<MeshFilter>(out var mf) && mf.sharedMesh != null) _wheels.Add((tr, mf.sharedMesh.bounds.center));
            if (n == "Tractor") { _cab = tr; _cabRest = tr.localRotation; _cabAxis = tr.parent.InverseTransformDirection(transform.up).normalized; }
            var r = tr.GetComponent<Renderer>();
            if (r == null) continue;
            if (n == "TrailerMesh") { paint = r.sharedMaterial; r.enabled = false; }
            else if (n.StartsWith("TrailerDoor") || n.StartsWith("SavageDecal") || n.StartsWith("SafetyLightTrlrDr")) r.enabled = false;
        }
        var steel = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "Flatbed" };
        steel.SetColor("_BaseColor", new Color(0.16f, 0.17f, 0.19f)); steel.SetFloat("_Smoothness", 0.3f);
        Slab("Bed", new Vector3(0f, BedTop - 0.07f, (RearZ - 0.4f) * 0.5f), new Vector3(2.5f, 0.14f, -RearZ - 0.4f), steel);
        Slab("RailL", new Vector3(-0.45f, BedTop - 0.27f, (RearZ - 0.4f) * 0.5f), new Vector3(0.16f, 0.28f, -RearZ - 0.8f), steel);
        Slab("RailR", new Vector3(0.45f, BedTop - 0.27f, (RearZ - 0.4f) * 0.5f), new Vector3(0.16f, 0.28f, -RearZ - 0.8f), steel);
        Slab("Headboard", new Vector3(0f, BedTop + 0.35f, -0.75f), new Vector3(2.5f, 0.7f, 0.1f), steel);
    }

    private void Slab(string name, Vector3 at, Vector3 size, Material mat)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        DestroyImmediate(go.GetComponent<Collider>());
        go.transform.SetParent(transform, false);
        go.transform.localPosition = at; go.transform.localScale = size;
        go.GetComponent<MeshRenderer>().sharedMaterial = mat;
    }

    // ── the job ───────────────────────────────────────────────────────────────────────────────────────────

    /// <summary>Brings the dumpster to the door and leaves.</summary>
    public IEnumerator Deliver(EmployeeCar.Yard yard, DockSlot door, Dumpster box, Action onDown)
    {
        box.Blocks = false;
        box.transform.SetParent(transform, false);
        box.transform.SetLocalPositionAndRotation(new Vector3(0f, BedTop, RearZ), Quaternion.identity);
        yield return ComeIn(yard, door);
        if (door == null) { Destroy(gameObject); yield break; }
        box.transform.SetParent(null, true);
        yield return Slide(door, box, 0f, SlideMetres);
        box.Blocks = true;
        onDown?.Invoke();
        yield return new WaitForSeconds(1.5f);
        yield return Leave(yard);
    }

    /// <summary>Fetches it, heap and all.</summary>
    public IEnumerator Collect(EmployeeCar.Yard yard, DockSlot door, Dumpster box, Action onUp)
    {
        yield return ComeIn(yard, door);
        if (door != null && box != null)
        {
            box.Blocks = false;
            yield return Slide(door, box, SlideMetres, 0f);
            box.transform.SetParent(transform, true);
        }
        yield return new WaitForSeconds(1f);
        onUp?.Invoke();
        yield return Leave(yard);
    }

    private IEnumerator ComeIn(EmployeeCar.Yard yard, DockSlot door)
    {
        yield return Drive(yard.gateStop, yard.enterNoTurn - yard.gateStop);
        yard.arm?.RaiseArm();
        yield return new WaitForSeconds(2.5f);
        yield return Drive(yard.enterNoTurn, yard.enterNoTurn - yard.gateStop);
        yard.arm?.LowerArm();
        if (door == null) yield break;

        Vector3 fwd = Out(door), along = Vector3.Cross(Vector3.up, fwd), wall = Ground(door.transform.position);
        Vector3 end = wall + fwd * (TailOut - RearZ + AxleZ);          // the rear axle once the truck stands
        Vector3 lineUp = end + fwd * Straight, corner = lineUp + fwd * Arm;
        float side = Vector3.Dot(transform.position - corner, along) >= 0f ? 1f : -1f;
        Vector3 start = corner - along * side * Arm, heading = -along * side;
        yield return Drive(start - heading * AxleZ, heading);          // forward along the wall, past the door

        GetComponent<VehicleThrottleAudio>()?.TriggerBackupAlarm();
        float len = 0f; Vector3 prev = start;
        for (int i = 1; i <= 16; i++) { var q = Bezier(start, corner, lineUp, i / 16f); len += Vector3.Distance(prev, q); prev = q; }
        for (float k = 0f; k < 1f;)
        {
            k = Mathf.Min(1f, k + ReverseSpeed * Time.deltaTime / len);
            Vector3 tan = 2f * (1f - k) * (corner - start) + 2f * k * (lineUp - corner);
            Pose(Bezier(start, corner, lineUp, k), -tan, ReverseSpeed, true);
            yield return null;
        }
        for (Vector3 axle = lineUp; (axle - end).sqrMagnitude > 0.0001f;)
        {
            axle = Vector3.MoveTowards(axle, end, ReverseSpeed * Time.deltaTime);
            Pose(axle, fwd, ReverseSpeed, true);
            yield return null;
        }
        Steer(0f, 1f);
        yield return new WaitForSeconds(0.8f);
    }

    private IEnumerator Leave(EmployeeCar.Yard yard)
    {
        if (yard.hasLeave)
        {
            yield return Drive(yard.leaveNoTurn, (yard.hasExit ? yard.exit : yard.leaveNoTurn + transform.forward) - yard.leaveNoTurn, 0.85f,
                () => yard.exitArm?.RaiseArm());
        }
        if (yard.hasExit) yield return Drive(yard.exit, yard.exit - transform.position);
        yard.exitArm?.LowerArm();
        Destroy(gameObject);
    }

    // ── driving ───────────────────────────────────────────────────────────────────────────────────────────

    /// <summary>Which way is out of the building at this door.</summary>
    public static Vector3 Out(DockSlot door)
    {
        Vector3 f = door.FlipYardSide ? -door.transform.forward : door.transform.forward;
        f.y = 0f;
        return f.normalized;
    }

    private Vector3 Ground(Vector3 p) => new Vector3(p.x, _groundY, p.z);
    private static Vector3 Bezier(Vector3 a, Vector3 b, Vector3 c, float t) { float u = 1f - t; return u * u * a + 2f * u * t * b + t * t * c; }

    /// <summary>Forward on a smooth curve that ends at <paramref name="to"/> pointing along <paramref name="endDir"/>.</summary>
    private IEnumerator Drive(Vector3 to, Vector3 endDir, float cueAt = 2f, Action cue = null)
    {
        Vector3 a = transform.position, d = Ground(to);
        a.y = _groundY; endDir.y = 0f;
        float reach = Vector3.Distance(a, d) * 0.4f;
        if (reach < 0.05f) { cue?.Invoke(); yield break; }
        Vector3 b = a + transform.forward * reach, c = d - endDir.normalized * reach;
        var pts = new List<Vector3> { a };
        for (int i = 1; i <= 60; i++)
        {
            float t = i / 60f, u = 1f - t;
            pts.Add(u * u * u * a + 3f * u * u * t * b + 3f * u * t * t * c + t * t * t * d);
        }
        float total = 0f; for (int i = 1; i < pts.Count; i++) total += Vector3.Distance(pts[i - 1], pts[i]);
        float gone = 0f, along = 0f; int seg = 0;
        while (true)
        {
            float speed = Mathf.Min(DriveSpeed, 1.2f + (total - gone) * 0.8f, 1.2f + gone * 0.9f);   // eases in and out
            gone += speed * Time.deltaTime;
            while (seg < pts.Count - 2 && gone > along + Vector3.Distance(pts[seg], pts[seg + 1])) { along += Vector3.Distance(pts[seg], pts[seg + 1]); seg++; }
            float step = Vector3.Distance(pts[seg], pts[seg + 1]);
            float k = step > 1e-4f ? Mathf.Clamp01((gone - along) / step) : 1f;
            Vector3 dir = pts[seg + 1] - pts[seg];
            if (seg + 2 < pts.Count) dir = Vector3.Slerp(dir.normalized, (pts[seg + 2] - pts[seg + 1]).normalized, k);
            Turn(dir, speed, false);
            transform.position = Vector3.Lerp(pts[seg], pts[seg + 1], k);
            if (cue != null && gone > total * cueAt) { cue(); cue = null; }
            if (gone >= total) break;
            yield return null;
        }
        cue?.Invoke();
        transform.position = d;
    }

    /// <summary>Puts the truck so that its rear axle is at <paramref name="axle"/>, facing <paramref name="dir"/>.</summary>
    private void Pose(Vector3 axle, Vector3 dir, float speed, bool reverse)
    {
        Turn(dir, speed, reverse);
        transform.position = Ground(axle - transform.forward * AxleZ);
    }

    private void Turn(Vector3 dir, float speed, bool reverse)
    {
        dir.y = 0f;
        if (Time.deltaTime <= 0f || dir.sqrMagnitude < 1e-6f) return;
        float before = transform.eulerAngles.y;
        transform.rotation = Quaternion.LookRotation(dir);
        float yaw = Mathf.DeltaAngle(before, transform.eulerAngles.y) / Time.deltaTime;
        Steer(Mathf.Clamp(yaw * (reverse ? -1.2f : 1f), -32f, 32f), Time.deltaTime);
        float roll = speed * Time.deltaTime / 0.52f * Mathf.Rad2Deg * (reverse ? -1f : 1f);
        // The model's wheels all have their pivot at the truck's origin: turn each about its own hub.
        foreach (var w in _wheels) if (w.t != null) w.t.RotateAround(w.t.TransformPoint(w.hub), transform.right, roll);
    }

    private void Steer(float target, float dt)
    {
        if (_cab == null) return;
        _cabYaw = Mathf.MoveTowards(_cabYaw, target, 45f * dt);
        _cab.localRotation = Quaternion.AngleAxis(_cabYaw, _cabAxis) * _cabRest;
    }

    // ── off and on ────────────────────────────────────────────────────────────────────────────────────────

    /// <summary>Slides the dumpster between the bed (0) and the ground at the door (<see cref="SlideMetres"/>): it tips over the tail, its wall
    /// side comes down first, then the other end is let down.</summary>
    private IEnumerator Slide(DockSlot door, Dumpster box, float from, float to)
    {
        Vector3 fwd = Out(door), wall = Ground(door.transform.position);
        for (float d = from; ;)
        {
            d = Mathf.MoveTowards(d, to, 1.1f * Time.deltaTime);
            const float maxTilt = 12f, landed = 5.9f;
            float tilt = d < 1.5f ? Mathf.Lerp(0f, maxTilt, d / 1.5f) : Mathf.Min(maxTilt, Mathf.Asin(BedTop / Mathf.Max(d, BedTop)) * Mathf.Rad2Deg);
            if (d > landed) tilt = Mathf.Lerp(Mathf.Asin(BedTop / landed) * Mathf.Rad2Deg, 0f, (d - landed) / (SlideMetres - landed));
            float low = Mathf.Max(0f, BedTop - d * Mathf.Sin(tilt * Mathf.Deg2Rad));
            if (d > landed) low = 0f;
            if (box == null) yield break;
            box.transform.SetPositionAndRotation(wall + fwd * (TailOut - d) + Vector3.up * low, Quaternion.LookRotation(fwd) * Quaternion.Euler(-tilt, 0f, 0f));
            if (Mathf.Approximately(d, to)) break;
            yield return null;
        }
        AudioManager.Play("DiceDrop");
    }
}
