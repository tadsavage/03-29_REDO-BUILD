using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// What the on-foot player bumps into. The warehouse's own colliders are nearly all click areas (one box around a whole stair or wall), so they
/// stop nobody. This keeps a solid copy of everything DRAWN close to the player, in a physics scene of its own: the walk, the jump and the
/// camera meet the real shape, while clicks, placement, trucks and staff never see the copies.
/// </summary>
public sealed class JumpInSolids
{
    private const float Near = 8f, Far = 10f;        // metres to each side: copied inside Near, dropped beyond Far
    private const float ListSeconds = 3f;            // how often new things in the warehouse are looked for
    private const int PerFrame = 1000;               // drawn things whose distance is checked in one frame
    private const double CookMilliseconds = 3.0;     // new copies made in one frame, at most

    private sealed class Copy { public Transform Body; public Mesh Mesh; public Matrix4x4 At; }

    private static int s_count;
    private readonly Scene _scene;
    private readonly PhysicsScene _physics;
    private readonly Transform _self;
    private readonly Dictionary<MeshRenderer, Copy> _copies = new();
    private readonly HashSet<MeshRenderer> _soft = new();
    private readonly List<MeshRenderer> _gone = new();
    private MeshRenderer[] _drawn = System.Array.Empty<MeshRenderer>();
    private int _next;
    private float _listAt;

    public Scene Scene => _scene;
    public int Count => _copies.Count;

    /// <param name="self">The player's own body, never solid to itself.</param>
    public JumpInSolids(Transform self)
    {
        _self = self;
        _scene = SceneManager.CreateScene("JumpInSolids " + ++s_count, new CreateSceneParameters(LocalPhysicsMode.Physics3D));
        _physics = _scene.GetPhysicsScene();
    }

    /// <summary>Everything around a point at once, for the first frame.</summary>
    public void FillNow(Vector3 centre)
    {
        List();
        Look(centre, _drawn.Length, double.MaxValue);
        Physics.SyncTransforms();
    }

    public void Tick(Vector3 centre)
    {
        if (Time.unscaledTime - _listAt > ListSeconds && _next == 0) List();
        Follow(centre);
        Look(centre, PerFrame, CookMilliseconds);
        Physics.SyncTransforms();
    }

    public bool SphereCast(Vector3 from, float radius, Vector3 direction, float length, out RaycastHit hit)
        => _physics.SphereCast(from, radius, direction, out hit, length, Physics.AllLayers, QueryTriggerInteraction.Ignore);

    public void Close()
    {
        _copies.Clear();
        if (_scene.IsValid() && _scene.isLoaded) SceneManager.UnloadSceneAsync(_scene);
    }

    private void List()
    {
        _listAt = Time.unscaledTime;
        _drawn = Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None);
        _soft.Clear();
        _next = 0;
    }

    private void Look(Vector3 centre, int howMany, double milliseconds)
    {
        var near = new Bounds(centre, Vector3.one * (Near * 2f));
        double end = Time.realtimeSinceStartupAsDouble + milliseconds / 1000.0;
        for (int i = 0; i < howMany && _next < _drawn.Length; i++)
        {
            var r = _drawn[_next];
            if (r != null && !_copies.ContainsKey(r) && !_soft.Contains(r) && r.enabled && r.gameObject.activeInHierarchy && near.Intersects(r.bounds))
            {
                if (IsSolid(r)) Add(r); else _soft.Add(r);
                if (Time.realtimeSinceStartupAsDouble > end) { _next++; return; }
            }
            _next++;
        }
        if (_next >= _drawn.Length) _next = 0;
    }

    /// <summary>Doors, machines, trucks and sinking walls move: their copies go along. What is sold or far away loses its copy.</summary>
    private void Follow(Vector3 centre)
    {
        var far = new Bounds(centre, Vector3.one * (Far * 2f));
        _gone.Clear();
        foreach (var pair in _copies)
        {
            var r = pair.Key;
            if (r == null || !r.enabled || !r.gameObject.activeInHierarchy || !far.Intersects(r.bounds) ||
                !r.TryGetComponent(out MeshFilter filter) || filter.sharedMesh != pair.Value.Mesh) { _gone.Add(r); continue; }
            var at = r.localToWorldMatrix;
            if (at != pair.Value.At) Put(pair.Value, r.transform, at);
        }
        foreach (var r in _gone)
        {
            if (_copies.TryGetValue(r, out var copy) && copy.Body != null) Object.Destroy(copy.Body.gameObject);
            _copies.Remove(r);
        }
    }

    private void Add(MeshRenderer r)
    {
        var mesh = r.GetComponent<MeshFilter>().sharedMesh;
        var go = new GameObject(r.name);
        SceneManager.MoveGameObjectToScene(go, _scene);
        var copy = new Copy { Body = go.transform, Mesh = mesh };
        Put(copy, r.transform, r.localToWorldMatrix);
        // In a build a mesh without Read/Write cannot become a mesh collider: a box round it then (fine for cups and chairs).
        if (mesh.isReadable) go.AddComponent<MeshCollider>().sharedMesh = mesh;
        else
        {
            var box = go.AddComponent<BoxCollider>();
            box.center = mesh.bounds.center;
            box.size = mesh.bounds.size;
        }
        _copies.Add(r, copy);
    }

    private static void Put(Copy copy, Transform t, Matrix4x4 at)
    {
        copy.At = at;
        copy.Body.SetPositionAndRotation(t.position, t.rotation);
        if (copy.Body.localScale != t.lossyScale) copy.Body.localScale = t.lossyScale;
    }

    // ── What counts as solid ────────────────────────────────────────────────────────────────────

    private bool IsSolid(MeshRenderer r)
    {
        if (!r.TryGetComponent(out MeshFilter filter) || filter.sharedMesh == null || filter.sharedMesh.vertexCount < 3) return false;
        if (r.shadowCastingMode == ShadowCastingMode.ShadowsOnly || r.gameObject.layer == 2) return false;   // 2 = Ignore Raycast: placards, roof, effects
        if (r.TryGetComponent(out TMPro.TMP_Text _)) return false;
        if (r.transform.IsChildOf(_self) || IsPassable(r.name)) return false;

        var placed = r.GetComponentInParent<PlacedObject>();
        var data = placed != null ? placed.data : null;
        if (data != null && IsPassable(data.objName)) return false;
        // See-through things are effects, except glass and the walls the camera is looking through.
        var material = r.sharedMaterial;
        if (material != null && material.renderQueue > 2600 && !(data != null && data.category == "Walls") &&
            material.name.IndexOf("glass", System.StringComparison.OrdinalIgnoreCase) < 0) return false;

        if (IsDoorLeaf(r.transform)) return false;
        return !IsPerson(r.transform);
    }

    /// <summary>Shadows on the floor and plants you simply walk through.</summary>
    public static bool IsPassable(string name)
    {
        if (string.IsNullOrEmpty(name)) return false;
        string n = name.ToLowerInvariant();
        return n.Contains("shadow") || n.Contains("vine") || n.Contains("grass") || n.Contains("stalk") || n.Contains("reeds") || n.Contains("shrub");
    }

    /// <summary>The leaf of a swinging door never holds the player up (or traps them behind it); its frame does. A dock door's shutter is solid
    /// until it is up.</summary>
    private static bool IsDoorLeaf(Transform t)
    {
        if (t.name == "Leaf" || t.name.StartsWith("GS_Door") || t.name.Contains("Stall_Door")) return true;
        var man = t.GetComponentInParent<ManDoorController>();
        if (man != null && man.Leaf != null && t.IsChildOf(man.Leaf)) return true;
        var entrance = t.GetComponentInParent<EntranceDoorController>();
        if (entrance != null && entrance.Leaf != null && t.IsChildOf(entrance.Leaf)) return true;
        var shop = t.GetComponentInParent<ShopDoor>();
        return shop != null && shop.roll != null && t.IsChildOf(shop.roll);
    }

    /// <summary>People step round each other, they are no walls: nobody can pen the player in.</summary>
    private static bool IsPerson(Transform t)
    {
        if (t.GetComponentInParent<EmployeeIdentity>() != null) return true;
        var animator = t.GetComponentInParent<Animator>();
        return animator != null && animator.isHuman;
    }
}
