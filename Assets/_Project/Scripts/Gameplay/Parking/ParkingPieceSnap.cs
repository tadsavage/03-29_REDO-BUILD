using UnityEngine;

/// <summary>
/// Lays a parking-lot piece's paint (the "Surface" child) and its <see cref="ParkingStall"/> children flat on whatever ground is under it.
/// The paint is authored 1.062 m above the object's origin (the top of a Grounds tile plus a hair), but a yard laid on plain
/// ground, or on a slab of another height, sits somewhere else: a ray drops from just above the paint and the paint follows the first
/// ground it hits. Re-checked every few seconds so a tile laid underneath later is picked up.
/// </summary>
public class ParkingPieceSnap : MonoBehaviour
{
    public const float AuthoredHeight = 1.062f;     // paint height above the origin as built by ParkingSetup
    public const float Lift = 0.012f;               // plain asphalt: just above the ground
    public const float PaintLift = 0.022f;          // parking and curbs: just above plain asphalt, so they never z-fight

    [SerializeField] private Transform surface;
    [SerializeField] private Transform[] stalls;

    public void Wire(Transform surfaceChild, Transform[] stallChildren) { surface = surfaceChild; stalls = stallChildren; }

    private float _applied;

    private void OnEnable()
    {
        Snap();
        InvokeRepeating(nameof(Snap), Random.Range(1f, 3f), 3f);
    }

    private void OnDisable() => CancelInvoke(nameof(Snap));

    /// <summary>The placeable named "Foundation" is category "Grounds" (not "Foundation"), so test the name too.
    /// The old category-only test never matched it: after a quickload the asphalt snapped up onto the foundation top (2026-12-21).</summary>
    private static bool IsFoundation(ObjDataSO d) =>
        d != null && (d.category == "Foundation" || (d.objName != null && d.objName.StartsWith("Foundation", System.StringComparison.Ordinal)));

    /// <summary>True when the grid cell under <paramref name="p"/> holds a Foundation (so a floor tile hit there is the foundation's top).</summary>
    private static bool OnFoundation(Vector3 p)
    {
        var grid = SceneLookup.Grid;
        if (grid == null) return false;
        var list = grid.GetObjectsInCell(grid.WorldToCell(p));
        if (list == null) return false;
        foreach (var e in list)
            if (e.instance != null && e.instance.activeSelf && IsFoundation(e.data)) return true;
        return false;
    }

    private void Snap()
    {
        if (surface == null) return;
        var rend = surface.GetComponent<Renderer>();
        Vector3 centre = rend != null ? rend.bounds.center : transform.position;
        Vector3 from = new Vector3(centre.x, transform.position.y + AuthoredHeight + 2f, centre.z);

        var hits = Physics.RaycastAll(from, Vector3.down, 7f, ~0, QueryTriggerInteraction.Ignore);
        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
        float? ground = null;
        int groundLayer = LayerMask.NameToLayer("Ground");
        foreach (var h in hits)
        {
            if (h.collider == null || h.collider.isTrigger) continue;
            if (h.collider.transform.IsChildOf(transform)) continue;
            if (h.collider.GetComponentInParent<ParkingPieceSnap>() != null) continue;     // another lot piece
            if (h.point.y > transform.position.y + 1.3f) continue;                            // a car, hedge or sign standing there, not ground
            if (h.point.y < transform.position.y - 1.5f) break;                              // too far below: no ground of ours
            // A foundation (and the floor tiles on it) laid OVER the paving covers it: the paint stays on the ground below (2026-12-21).
            var hitPo = h.collider.GetComponentInParent<PlacedObject>();
            if (hitPo != null && hitPo.data != null && IsFoundation(hitPo.data)) continue;
            // Floor tiles / props on a foundation cell are the foundation's top: skip. The TERRAIN under it is still the right ground
            // (this skip used to eat it too, so every hit was refused and the paint stayed at its authored 1.06 m after a quickload).
            // (Floor tiles are on the Ground layer too, so "terrain" = a Ground-layer hit that is NOT a placed object.)
            bool terrain = groundLayer >= 0 && h.collider.gameObject.layer == groundLayer && h.collider.GetComponentInParent<PlacedObject>() == null;
            // Judge a tile by its OWN centre: a ray through a cell corner can land on either neighbour (the 8x8 piece's centre sits on one).
            if (!terrain && OnFoundation(new Vector3(h.collider.bounds.center.x, h.point.y, h.collider.bounds.center.z))) continue;
            // Ground = the terrain layer, or a placed Grounds / Floor tile. Props that happen to stand under the piece are not.
            bool isGround = groundLayer >= 0 && h.collider.gameObject.layer == groundLayer;
            if (!isGround)
            {
                var po = h.collider.GetComponentInParent<PlacedObject>();
                isGround = po != null && po.data != null && (po.data.category == "Grounds" || po.data.category == "Floor");
            }
            if (!isGround) continue;
            ground = h.point.y;
            break;
        }
        if (!ground.HasValue) return;

        var own = GetComponent<PlacedObject>();
        float lift = own != null && PavingRules.IsBlankAsphalt(own.data) ? Lift : PaintLift;
        float wanted = ground.Value + lift - transform.position.y - AuthoredHeight;          // shift from the authored height
        if (Mathf.Abs(wanted - _applied) < 0.002f) return;
        float delta = wanted - _applied;
        _applied = wanted;
        surface.localPosition += Vector3.up * delta;
        if (stalls != null) foreach (var s in stalls) if (s != null) s.localPosition += Vector3.up * delta;
    }
}
