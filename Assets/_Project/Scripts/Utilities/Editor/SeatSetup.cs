#if UNITY_EDITOR
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Tools > Seats > Add Seats To Break Room + Buyer Office. Puts a <see cref="Seat"/> on every chair mesh of the two prefabs and measures
/// it here in the editor (the model meshes are not CPU-readable in a build):
///  - seat top: 45% of the chair's height;
///  - facing: away from the backrest (the centroid of the vertices in the top 40% of the chair), or toward the nearest table / desk
///    when there is no clear backrest.
/// Safe to re-run. BreakroomSetup and BackOfficeSetup call <see cref="AddSeats"/> after building their prefab.
/// </summary>
public static class SeatSetup
{
    public const string BreakroomPrefab = "Assets/_Project/Prefabs/Flavor/Breakroom.prefab";
    public const string OfficePrefab = "Assets/_Project/Prefabs/BackOffice/BuyerOffice.prefab";

    [MenuItem("Tools/Seats/Add Seats To Break Room + Buyer Office")]
    public static void Run()
    {
        AddSeats(BreakroomPrefab, false);
        AddSeats(OfficePrefab, true);
        AssetDatabase.SaveAssets();
    }

    public static void AddSeats(string prefabPath, bool buyerOnly)
    {
        var root = PrefabUtility.LoadPrefabContents(prefabPath);
        if (root == null) { Debug.LogError("[SeatSetup] Missing " + prefabPath); return; }
        int n = 0;
        foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
        {
            if (mf.sharedMesh == null || mf.name.IndexOf("Chair", System.StringComparison.OrdinalIgnoreCase) < 0) continue;
            var seat = mf.GetComponent<Seat>() ?? mf.gameObject.AddComponent<Seat>();
            seat.buyerOnly = buyerOnly;
            Bake(seat, mf, root);
            n++;
        }
        PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
        PrefabUtility.UnloadPrefabContents(root);
        Debug.LogWarning($"[SeatSetup] {n} seat(s) in {prefabPath}{(buyerOnly ? " (Buyer only)" : "")}.");
    }

    static void Bake(Seat seat, MeshFilter mf, GameObject root)
    {
        var t = mf.transform;
        var world = mf.sharedMesh.vertices.Select(v => t.TransformPoint(v)).ToArray();
        float minY = world.Min(v => v.y), maxY = world.Max(v => v.y), h = maxY - minY;
        Vector3 c = Vector3.zero; foreach (var v in world) c += v; c /= world.Length;
        var bounds = new Bounds(world[0], Vector3.zero); foreach (var v in world) bounds.Encapsulate(v);
        Vector3 mid = new Vector3(bounds.center.x, 0f, bounds.center.z);

        var back = world.Where(v => v.y > minY + 0.6f * h).ToArray();
        Vector3 forward = Vector3.zero;
        if (back.Length > 0)
        {
            Vector3 bc = Vector3.zero; foreach (var v in back) bc += v; bc /= back.Length;
            forward = mid - new Vector3(bc.x, 0f, bc.z);
            if (forward.magnitude < 0.05f * Mathf.Max(bounds.size.x, bounds.size.z)) forward = Vector3.zero;   // no clear backrest
        }
        if (forward == Vector3.zero)
        {
            var table = root.GetComponentsInChildren<Renderer>(true)
                .Where(r => r.name.IndexOf("Table", System.StringComparison.OrdinalIgnoreCase) >= 0 || r.name.IndexOf("Desk", System.StringComparison.OrdinalIgnoreCase) >= 0)
                .OrderBy(r => (r.bounds.center - bounds.center).sqrMagnitude).FirstOrDefault();
            if (table != null) { forward = table.bounds.center - bounds.center; forward.y = 0f; }
        }
        if (forward == Vector3.zero) forward = t.forward;
        forward.y = 0f; forward.Normalize();

        Vector3 seatTop = new Vector3(bounds.center.x, minY + 0.45f * h, bounds.center.z) + forward * 0.04f;
        seat.SetBaked(t.InverseTransformPoint(seatTop), t.InverseTransformDirection(forward));
        EditorUtility.SetDirty(seat);
        Debug.Log($"[SeatSetup] {mf.name}: seat {seatTop:F2}, facing {forward:F2}");
    }
}
#endif
