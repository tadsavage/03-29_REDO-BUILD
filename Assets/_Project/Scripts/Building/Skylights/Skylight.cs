using GameCore.Building.Roof;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>What a skylight looks like on the roof: a frame and a glass dome, seen only with the roof. Prefabs: Tools > Skylights > Build Skylights.</summary>
public class Skylight : MonoBehaviour
{
    static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

    public SkylightRecord Record { get; private set; }
    public Renderer[] Renderers { get; private set; }
    public bool Carried, Roofed = true;

    Material _own;
    Bounds _box;
    bool _shown = true, _hot;
    int _hotFrame = -10;
    MaterialPropertyBlock _tint;

    public static GameObject Prefab(SkylightSize size) => Resources.Load<GameObject>("Prefabs/Skylight" + size);

    public static Skylight Create(SkylightRecord record)
    {
        var prefab = Prefab(record.Size);
        if (prefab == null) { Debug.LogWarning($"[Skylight] Resources/Prefabs/Skylight{record.Size} is missing: run Tools > Skylights > Build Skylights"); return null; }
        var go = Instantiate(prefab);
        go.name = $"Skylight{record.Size} {record.id}";
        var s = go.AddComponent<Skylight>();
        s.Record = record;
        s.Renderers = go.GetComponentsInChildren<Renderer>(true);
        s._own = s.Renderers[0].sharedMaterial;
        foreach (var f in go.GetComponentsInChildren<MeshFilter>(true)) s._box.Encapsulate(f.sharedMesh.bounds);
        s.Seat();
        s.Show(false);
        return s;
    }

    public static (Vector3 at, Quaternion turned) Pose(RectInt rect, int turns)
    {
        var roof = RoofService.Instance; var grid = roof != null ? roof.Grid : null;
        if (grid == null) return (Vector3.zero, Quaternion.identity);
        var at = grid.Origin + new Vector3((rect.x + rect.width * 0.5f) * grid.CellSize, 0f, (rect.y + rect.height * 0.5f) * grid.CellSize);
        at.y = roof.DeckWorldY;
        return (at, Quaternion.Euler(0f, turns * 90f, 0f));
    }

    public void Seat() { var (at, turned) = Pose(Record.Footprint, Record.turns); transform.SetPositionAndRotation(at, turned); }

    void Update()
    {
        var roof = RoofService.Instance;
        Show(roof != null && roof.Visible && Roofed && !Carried);
        bool hot = Time.frameCount - _hotFrame <= 1;
        if (hot == _hot) return;
        _hot = hot;
        _tint ??= new MaterialPropertyBlock();
        _tint.SetColor(BaseColor, new Color(1f, 0.35f, 0.3f, 0.8f));
        foreach (var r in Renderers) r.SetPropertyBlock(hot ? _tint : null);
    }

    void Show(bool on)
    {
        if (on == _shown) return;
        _shown = on;
        foreach (var r in Renderers) if (r != null) r.enabled = on;
    }

    /// <summary>Lit red this frame: the Delete tool points at it.</summary>
    public void Highlight() => _hotFrame = Time.frameCount;

    /// <summary>The solid skylight under the mouse. See-through and hidden ones are left alone, so what is below them can be clicked.</summary>
    public static Skylight UnderMouse()
    {
        var cam = Camera.main;
        if (cam == null || Mouse.current == null) return null;
        var ray = cam.ScreenPointToRay(Mouse.current.position.ReadValue());
        Skylight best = null; float near = float.MaxValue;
        foreach (var s in SkylightService.Views)
        {
            if (s == null || !s._shown || s.Renderers[0].sharedMaterial != s._own) continue;
            var local = new Ray(s.transform.InverseTransformPoint(ray.origin), s.transform.InverseTransformDirection(ray.direction));
            if (s._box.IntersectRay(local, out float d) && d < near) { near = d; best = s; }
        }
        return best;
    }
}
