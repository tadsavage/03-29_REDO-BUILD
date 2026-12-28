using System.Collections.Generic;
using UnityEngine;

/// <summary>What stands about in Uncle Tug's yard without being for sale: bollards, barrels, broken pallets, a tyre (Resources/Campaign/Look/TugJunk,
/// built by Art/Tools/tug_junk.py), and Furgy. There as long as old walls stand. Junk makes room when the player builds on its square; nothing here blocks anybody.</summary>
public static class TugYard
{
    private static GameObject s_junk, s_dog;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset() { s_junk = null; s_dog = null; }

    public static TugDog Dog => s_dog != null ? s_dog.GetComponent<TugDog>() : null;

    public static void Check(bool there)
    {
        if (!there) { if (s_junk != null) Object.Destroy(s_junk); if (s_dog != null) Object.Destroy(s_dog); return; }
        if (s_junk == null) Scatter();
        var grid = SceneLookup.Grid;
        if (s_junk != null && grid != null)
            foreach (Transform t in s_junk.transform) t.gameObject.SetActive(Free(grid, t.position));
        if (s_dog == null) s_dog = TugDog.Create();
    }

    private static bool Free(PlacementGrid grid, Vector3 at)
    {
        var c = new Vector2Int(Mathf.FloorToInt((at.x + 66.3f) / 1.325f), Mathf.FloorToInt((at.z + 66.3f) / 1.325f));
        foreach (var e in grid.GetObjectsInCell(c) ?? new())
            if (e.instance != null && e.data != null && e.instance.activeInHierarchy && !e.isBuffer && e.data.category != "Parking" && e.data.category != "Grounds") return false;
        return true;
    }

    private static void Scatter()
    {
        var prefab = Resources.Load<GameObject>("Campaign/Look/TugJunk");
        if (prefab == null) { Debug.LogWarning("[TugYard] Resources/Campaign/Look/TugJunk is missing: run Art/Tools/tug_junk.py in Blender."); return; }
        s_junk = new GameObject("Tug's yard junk");
        CoolingUnit.NotFloor(s_junk);
        var mat = Resources.Load<Material>("Campaign/Look/TugJunk");
        foreach (var (name, x, y, turn) in TugWarehousePlan.Junk)
        {
            var part = prefab.transform.Find(name);
            if (part == null) { Debug.LogWarning("[TugYard] no such junk: " + name); continue; }
            var go = Object.Instantiate(part.gameObject, s_junk.transform);
            go.name = name; go.layer = 2;
            go.transform.SetPositionAndRotation(new Vector3(TugLook.X(x), 0.02f, TugLook.X(y)), Quaternion.Euler(0, turn, 0) * part.rotation);
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>()) r.sharedMaterial = mat;
        }
    }
}
