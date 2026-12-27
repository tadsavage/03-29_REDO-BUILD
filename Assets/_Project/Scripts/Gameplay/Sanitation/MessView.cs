using System.Collections.Generic;
using UnityEngine;

/// <summary>What one mess looks like (2026-12-24): a flat puddle that grows square by square and shrinks where it is mopped.</summary>
public class MessView : MonoBehaviour
{
    private Mess _m;
    private readonly List<Vector2Int> _cells = new();
    private readonly List<float> _fill = new();
    private readonly List<Vector2> _flat = new();
    private readonly List<int> _tris = new();
    private readonly List<Vector3> _verts = new(), _normals = new();
    private Mesh _mesh;
    private float _next;
    private bool _moving, _going;

    public static MessView Make(Mess m)
    {
        var go = new GameObject("Mess " + (MessKind)m.kind, typeof(MeshFilter), typeof(MeshRenderer));
        DontDestroyOnLoad(go);
        var v = go.AddComponent<MessView>();
        v._m = m;
        v._mesh = new Mesh { name = "Puddle" }; v._mesh.MarkDynamic();
        go.GetComponent<MeshFilter>().sharedMesh = v._mesh;
        var r = go.GetComponent<MeshRenderer>();
        r.sharedMaterial = Resources.Load<Material>(m.IsSoot ? "Fire/Soot" : "Bathrooms/Sewage");
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        go.transform.position = MessService.Center(m.Source, m.level) + Vector3.up * (0.022f + 0.001f * (m.id % 5));
        CoolingUnit.NotFloor(go);   // an empty puddle in the middle of a NavMesh bake was an error, a full one a second floor
        v.Refresh();
        return v;
    }

    public void Refresh()
    {
        foreach (var c in _m.cells) if (!_cells.Contains(c)) { _cells.Add(c); _fill.Add(0.05f); }
        _moving = true;
    }

    public void DryUp() { _going = true; _moving = true; }

    private void Update()
    {
        if (!_moving) return;
        float dt = Time.deltaTime;
        bool still = true;
        for (int i = _cells.Count - 1; i >= 0; i--)
        {
            bool wet = !_going && _m.cells.Contains(_cells[i]);
            _fill[i] = Mathf.MoveTowards(_fill[i], wet ? 1f : 0f, dt * (wet ? 0.12f : 0.6f));
            if (!wet && _fill[i] <= 0f) { _cells.RemoveAt(i); _fill.RemoveAt(i); }
            else if (_fill[i] < 1f) still = false;
        }
        if (Time.time < _next && !still) return;
        _next = Time.time + 0.08f;
        _moving = !still;
        Draw();
        if (_going && _cells.Count == 0) Destroy(gameObject);
    }

    private void Draw()
    {
        var grid = SceneLookup.Grid;
        if (grid == null) return;
        BathroomRules.Outline(_cells, _fill, _m.seed, _flat, _tris);
        _verts.Clear(); _normals.Clear();
        foreach (var p in _flat) { _verts.Add(new Vector3((p.x - _m.x) * grid.CellSize, 0f, (p.y - _m.y) * grid.CellSize)); _normals.Add(Vector3.up); }
        _mesh.Clear();
        _mesh.SetVertices(_verts); _mesh.SetNormals(_normals); _mesh.SetUVs(0, _flat); _mesh.SetTriangles(_tris, 0);
        _mesh.RecalculateTangents(); _mesh.RecalculateBounds();
    }

    private void OnDestroy() { if (_mesh != null) Destroy(_mesh); }
}

/// <summary>Brown shoe prints behind whoever walked through it: a few steps, gone after a while. All drawn in one go.</summary>
public class Footprints : MonoBehaviour
{
    private const int Max = 160, StepsEach = 14;
    private const float Life = 45f, Stride = 0.42f;
    private sealed class Walker { public Transform t; public int left; public Vector3 last; public bool right; }
    private readonly List<Walker> _walkers = new();
    private readonly List<(Vector3 at, Quaternion rot, float born)> _prints = new();
    private readonly List<Matrix4x4> _draw = new();
    private Mesh _quad; private Material _mat;

    public void Clear() { _walkers.Clear(); _prints.Clear(); }

    public void Dirty(Transform who)
    {
        var w = _walkers.Find(x => x.t == who);
        if (w == null) _walkers.Add(w = new Walker { t = who, last = who.position });
        w.left = StepsEach;
    }

    private void Update()
    {
        for (int i = _walkers.Count - 1; i >= 0; i--)
        {
            var w = _walkers[i];
            if (w.t == null || w.left <= 0) { _walkers.RemoveAt(i); continue; }
            var d = w.t.position - w.last; d.y = 0f;
            if (d.magnitude < Stride) continue;
            if (d.magnitude < Stride * 4f)
            {
                var rot = Quaternion.LookRotation(d); w.right = !w.right;
                if (_prints.Count >= Max) _prints.RemoveAt(0);
                _prints.Add((w.t.position + rot * new Vector3(w.right ? 0.09f : -0.09f, 0.02f, 0f), rot, Time.time));
                w.left--;
            }
            w.last = w.t.position;
        }
        if (_prints.Count == 0) return;
        _prints.RemoveAll(p => Time.time - p.born > Life);
        if (_quad == null)
        {
            _quad = new Mesh { name = "Print", vertices = new[] { new Vector3(-0.055f, 0, -0.14f), new Vector3(-0.055f, 0, 0.14f), new Vector3(0.055f, 0, 0.14f), new Vector3(0.055f, 0, -0.14f) },
                uv = new[] { Vector2.zero, Vector2.up, Vector2.one, Vector2.right }, triangles = new[] { 0, 1, 2, 0, 2, 3 } };
            _quad.RecalculateNormals(); _quad.RecalculateTangents();
            _mat = Resources.Load<Material>("Bathrooms/Footprint");
        }
        if (_mat == null || _prints.Count == 0) return;
        _draw.Clear();
        foreach (var p in _prints) _draw.Add(Matrix4x4.TRS(p.at, p.rot, Vector3.one * Mathf.Clamp01((Life - (Time.time - p.born)) / 8f)));
        Graphics.RenderMeshInstanced(new RenderParams(_mat), _quad, 0, _draw);
    }
}
