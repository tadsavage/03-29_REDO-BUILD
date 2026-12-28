using System.Collections;
using UnityEngine;

// Out to the yard dumpster: the jack stays inside, the load goes in bags (or boards under the arm), ten pieces at a time. Pieces only change hands when the
// bag goes in, so a trip that is cut short loses nothing.
public partial class PorterService
{
    private const int NoWayMinutes = 60;
    private static long s_noWay;                 // until this minute nobody tries again

    public static bool NoWayOut => s_noWay > 0 && GameWeek.NowMinute < s_noWay;

    /// <summary>The nearest one of the kind with room, else the garbage one.</summary>
    private static TrashBin FindDumpster(TrashKind kind, Vector3 from)
    {
        TrashBin best = null; float least = float.MaxValue;
        foreach (var b in SceneRegistry<TrashBin>.Active())
        {
            if (b == null || !b.Only.HasValue || b.Full || !b.Placed || b.Only != kind && b.Only != TrashKind.Garbage) continue;
            float d = (b.transform.position - from).sqrMagnitude + (b.Only == kind ? 0f : 1e6f);
            if (d < least) { least = d; best = b; }
        }
        return best;
    }

    /// <summary>A point beside the dumpster that can be walked to: its front first.</summary>
    private static bool Beside(TrashBin d, Vector3 from, out Vector3 at, out System.Collections.Generic.List<Vector3> way)
    {
        var t = d.transform;
        foreach (var o in new[] { -t.forward * 1.3f, t.forward * 1.4f, t.right * 2f, -t.right * 2f })
        {
            at = t.position + o; way = AmbulanceService.Way(from, at);
            if (way == null) continue;
            at = way[way.Count - 1];
            if (Flat(at - t.position).magnitude < 3f) return true;
        }
        at = default; way = null;
        return false;
    }

    private static IEnumerator TakeOut(Turn t, TrashKind kind)
    {
        var d = FindDumpster(kind, t.jack.transform.position);
        if (d == null) yield break;
        if (!Beside(d, t.jack.OperatorAnchor.position, out _, out var way)) { NoWay(d); yield break; }

        // The jack waits inside, near the way out: the last point of the walk that is still on this floor.
        float floor = t.jack.transform.position.y; Vector3 door = t.jack.transform.position;
        foreach (var p in way) { if (Mathf.Abs(p.y - floor) > 0.3f) break; door = p; }
        var battery = t.jack.GetComponent<EquipmentBattery>();
        if (battery != null && (MheParking.TryFindIdleSpotNear(battery, door, 8f, out var spot, false) || MheParking.TryFindIdleSpotNear(battery, door, 8f, out spot, true)))
            yield return Drive(t, spot.Pos, 0.6f, _ => { });
        else yield return Park(t);

        t.jack.StepOff();
        bool wood = kind == TrashKind.Wood, ok = true;
        while (ok && t.Bin.load.Of(kind) > 0 && !Wanted(t.e))
        {
            yield return WalkTo(t, t.Bin.transform.position + t.jack.transform.right * 1.1f, 0.5f, _ => { });
            ToolHands.For(t.e).Stoop();
            yield return new WaitForSeconds(1.6f);
            if (d == null || d.Full) d = FindDumpster(kind, t.e.transform.position);
            if (d == null || !Beside(d, t.e.transform.position, out var at, out _)) { if (d != null) NoWay(d); break; }
            t.bag = new GameObject("Bag", typeof(MeshFilter), typeof(MeshRenderer));
            t.bag.GetComponent<MeshFilter>().sharedMesh = Resources.Load<Mesh>(wood ? "Sanitation/BoardStack" : "Sanitation/TrashBag");
            t.bag.GetComponent<MeshRenderer>().sharedMaterial = Resources.Load<Material>("Sanitation/Sanitation");
            ToolHands.For(t.e).Haul(t.bag.transform, wood);
            yield return WalkTo(t, at, 0.1f, r => ok = r);
            if (ok && d != null)
            {
                yield return WrapActing.Face(t.e.transform, d.transform.position - t.e.transform.position, () => t.e != null);
                ToolHands.For(t.e).Done();
                Vector3 from = t.bag.transform.position;
                for (float k = 0f; k < 1f && d != null; k += Time.deltaTime / 0.6f)
                {
                    t.bag.transform.position = Vector3.Lerp(from, d.transform.position + Vector3.up * 1.1f, k) + Vector3.up * (Mathf.Sin(k * Mathf.PI) * 0.7f);
                    yield return null;
                }
                if (d != null && LitterRules.Move(t.Bin.load, d.load, kind, d.Capacity, LitterRules.BagSize) > 0) { d.Show(); t.Bin.Show(); }
            }
            Destroy(t.bag); t.bag = null;
            ToolHands.For(t.e).Done();
        }
        yield return BackOn(t);
    }

    private static void NoWay(TrashBin d)
    {
        if (s_noWay == 0) Debug.LogWarning($"[PorterService] No way on foot to the dumpster at {d.transform.position:F1}.");
        s_noWay = GameWeek.NowMinute + NoWayMinutes;
    }
}
