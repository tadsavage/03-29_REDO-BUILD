using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>What people can hit their heads on. The warehouse's own colliders are click areas, so this keeps solid copies of what is built near
/// somebody who walks (racks, stairs, door frames), in a physics scene of its own that nothing else sees. Copied once, when somebody first comes close.</summary>
public static class LowThings
{
    private sealed class Copy { public Transform from, body; public Matrix4x4 at; }

    private static readonly Dictionary<GameObject, List<Copy>> s_copies = new();
    private static Scene s_scene;
    private static PhysicsScene s_physics;
    private static int s_made, s_syncedAt = -1;

    public static PhysicsScene Physics => s_physics;
    public static int Count => s_copies.Count;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset()
    {
        s_copies.Clear();
        s_scene = default;
        s_physics = default;
        s_syncedAt = -1;
        PlacedObjectRegistry.OnUnregistered -= Drop;
        PlacedObjectRegistry.OnUnregistered += Drop;
        PlacedObjectRegistry.OnCleared -= DropAll;
        PlacedObjectRegistry.OnCleared += DropAll;
    }

    /// <summary>Is there anything to duck under round here? Makes and moves the copies on the way.</summary>
    public static bool Near(Vector3 feet, Vector3 soon)
    {
        bool up = SecondFloor.Exists && feet.y > SecondFloor.Top - 1f;
        var grid = SceneLookup.On(up ? 1 : 0);
        if (grid == null) return false;
        Vector2Int a = grid.WorldToCell(feet), b = grid.WorldToCell(soon);
        bool any = false, moved = false;
        bool walls = WallVisibilityManager.Instance == null || WallVisibilityManager.Instance.CurrentMode == WallVisibilityManager.WallVisibilityMode.Full;
        int x1 = Mathf.Min(Mathf.Max(a.x, b.x), a.x + 4) + 1, y1 = Mathf.Min(Mathf.Max(a.y, b.y), a.y + 4) + 1;
        for (int x = Mathf.Max(Mathf.Min(a.x, b.x), a.x - 4) - 1; x <= x1; x++)
            for (int y = Mathf.Max(Mathf.Min(a.y, b.y), a.y - 4) - 1; y <= y1; y++)
            {
                var here = grid.GetObjectsInCell(new Vector2Int(x, y));
                if (here == null) continue;
                foreach (var entry in here)
                {
                    var thing = entry.instance;
                    if (thing == null || !thing.activeInHierarchy || !Counts(entry.data)) continue;
                    if (!s_copies.TryGetValue(thing, out var copies)) { copies = Make(thing, feet.y); moved |= copies.Count > 0; }
                    // Walls sunk into the floor to look inside are only a way of looking: their door frames are not at head height.
                    bool there = walls || entry.data.category != "Walls";
                    foreach (var c in copies)
                    {
                        if (c.from == null || c.body == null) continue;
                        if (c.body.gameObject.activeSelf != there) { c.body.gameObject.SetActive(there); moved = true; }
                        if (!there) continue;
                        any = true;
                        var now = c.from.localToWorldMatrix;
                        if (now == c.at) continue;
                        Put(c, now);
                        moved = true;
                    }
                }
            }
        if (moved && s_syncedAt != Time.frameCount) { s_syncedAt = Time.frameCount; UnityEngine.Physics.SyncTransforms(); }
        return any;
    }

    /// <summary>Floors, paint and goods are under people, not over them, and machines keep away by themselves.</summary>
    public static bool Counts(ObjDataSO data) => data != null && !data.isFloor && data.category is not ("Grounds" or "Foundation" or "Floors" or "Floor" or "Parking" or "Vehicles" or "Inventory" or "Waypoints");

    private static List<Copy> Make(GameObject thing, float floor)
    {
        var copies = new List<Copy>();
        s_copies[thing] = copies;
        if (!s_scene.IsValid() || !s_scene.isLoaded)
        {
            s_scene = SceneManager.CreateScene("LowThings " + ++s_made, new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            s_physics = s_scene.GetPhysicsScene();
        }
        foreach (var r in thing.GetComponentsInChildren<MeshRenderer>())
        {
            if (!r.enabled || r.bounds.max.y < floor + JumpInMotion.DuckFrom || !JumpInSolids.IsSolid(r)) continue;
            var go = new GameObject(r.name);
            SceneManager.MoveGameObjectToScene(go, s_scene);
            var copy = new Copy { from = r.transform, body = go.transform };
            Put(copy, r.transform.localToWorldMatrix);
            JumpInSolids.Shape(go, r.GetComponent<MeshFilter>().sharedMesh);
            copies.Add(copy);
        }
        return copies;
    }

    private static void Put(Copy c, Matrix4x4 now)
    {
        c.at = now;
        c.body.SetPositionAndRotation(c.from.position, c.from.rotation);
        c.body.localScale = c.from.lossyScale;
    }

    private static void Drop(PlacedObject thing)
    {
        if (ReferenceEquals(thing, null) || !s_copies.Remove(thing.gameObject, out var copies)) return;
        foreach (var c in copies) if (c.body != null) Object.Destroy(c.body.gameObject);
    }

    private static void DropAll()
    {
        foreach (var copies in s_copies.Values) foreach (var c in copies) if (c.body != null) Object.Destroy(c.body.gameObject);
        s_copies.Clear();
    }
}
