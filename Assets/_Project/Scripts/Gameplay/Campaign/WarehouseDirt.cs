using System.Collections.Generic;
using GameCore.Building.Roof;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// What piles up in a warehouse nobody has heard of (Mr Savage, 2026-12-27): dirt in the crease where the floor meets a wall and on the
/// wall's ledge, grime and drips at window sills, cobwebs in window corners and on the tops of racks, and on the flat roof (WarehouseDirt.Roof). Flat see-through pictures painted by
/// code, never children of the pieces (those are measured and baked from their meshes). Reputation fades them (the shader, _WhClean).
/// </summary>
public partial class WarehouseDirt : MonoBehaviour
{
    /// <summary>A stretch of a wall's foot: turned by <see cref="Turn"/> degrees, on its + or - side, from one place along it to another.</summary>
    public readonly struct Foot
    {
        public readonly float Turn, From, To; public readonly int Side;
        public Foot(float turn, int side, float from, float to) { Turn = turn; Side = side; From = from; To = to; }
    }
    private const float H = 0.6625f;   // half a square

    /// <summary>Where dirt gathers along the foot of a wall piece. Walls run along their own x, face 16 cm off the middle line, a ledge out to
    /// 86 cm. Never in a door's opening. Empty = no ledge (office and room fronts are glass down to the floor).</summary>
    public static Foot[] Feet(int id)
    {
        switch (id)
        {
            case 82: case 102: case 104: case 986: return Both(-H, H);
            case 103: case 105: return Both(-H, 3f * H);
            case 49: return Doorway(H, 0.48f);
            case 106: return Doorway(H, 0.52f);
            case 63: return Doorway(5f * H, 1.46f);
            case 17: case 987:   // one arm along +x, one along -z
                return new[] { new Foot(0, 1, -0.86f, H), new Foot(0, -1, 0.32f, H), new Foot(90, -1, -0.86f, H), new Foot(90, 1, 0.32f, H) };
            case 66: case 988:   // the leg along -z
                return new[] { new Foot(0, 1, -H, H), new Foot(0, -1, -H, -0.32f), new Foot(0, -1, 0.32f, H), new Foot(90, 1, 0.32f, H), new Foot(90, -1, 0.32f, H) };
            case 919:
                return new[] { new Foot(0, 1, -H, -0.32f), new Foot(0, 1, 0.32f, H), new Foot(0, -1, -H, -0.32f), new Foot(0, -1, 0.32f, H),
                               new Foot(90, 1, -H, -0.32f), new Foot(90, 1, 0.32f, H), new Foot(90, -1, -H, -0.32f), new Foot(90, -1, 0.32f, H) };
            default: return System.Array.Empty<Foot>();
        }
    }
    private static Foot[] Both(float a, float b) => new[] { new Foot(0, 1, a, b), new Foot(0, -1, a, b) };
    private static Foot[] Doorway(float half, float open) =>
        new[] { new Foot(0, 1, -half, -open), new Foot(0, 1, open, half), new Foot(0, -1, -half, -open), new Foot(0, -1, open, half) };

    private class Piece
    {
        public GameObject on, floor;           // on follows the piece (a lowered wall sinks), floor stays where it was made
        public Renderer body;
        public Vector3 at; public Quaternion turn;
    }

    private readonly Dictionary<PlacedObject, Piece> _pieces = new();
    private readonly List<PlacedObject> _gone = new();
    private Transform _root;
    private Material _drift, _drip, _web;
    private int _roofVersion = -1;
    private float _next;

    private void LateUpdate()
    {
        foreach (var kv in _pieces) Follow(kv.Key, kv.Value);
        FollowRoof(); FollowPools(); DrawFixtures(); DrawRacks();
        if (Time.unscaledTime < _next || PlacementSystem.IsLoading) return;
        _next = Time.unscaledTime + 0.5f;
        if (!Ready()) return;
        FindFixtures(); FindRacks();
        var roof = RoofService.Instance;
        if (roof != null && roof.Built && roof.Version != _roofVersion) { _roofVersion = roof.Version; Clear(); MakeRoof(roof); }   // what is indoors may have changed
        if (roof != null && roof.Built && RoofDecor.Version != _decorVersion) { _decorVersion = RoofDecor.Version; MakePools(roof); }   // the last touch: rainwater goes where nothing stands

        _gone.Clear();
        foreach (var kv in _pieces)
            if (kv.Key == null || (kv.Key.transform.position - kv.Value.at).Flat() > 0.01f || Quaternion.Angle(kv.Key.transform.rotation, kv.Value.turn) > 1f) _gone.Add(kv.Key);
        foreach (var po in _gone) { Drop(_pieces[po]); _pieces.Remove(po); }

        // the highest rack of each square gets the webs
        var tops = new Dictionary<Vector3Int, (PlacedObject po, float y)>();
        foreach (var po in PlacedObjectRegistry.All)
        {
            if (po == null || po.data == null) continue;
            if (po.data.category == "Racking")
            {
                var r = po.GetComponentInChildren<MeshRenderer>();
                if (r == null) continue;
                var key = new Vector3Int(po.gridX, po.gridY, po.level);
                if (!tops.TryGetValue(key, out var t) || r.bounds.max.y > t.y) tops[key] = (po, r.bounds.max.y);
            }
            else if (po.data.category == "Walls" && !_pieces.ContainsKey(po)) MakeWall(po);
        }
        var high = new HashSet<PlacedObject>();
        foreach (var t in tops.Values) { high.Add(t.po); if (!_pieces.ContainsKey(t.po)) MakeRack(t.po); }

        _gone.Clear();
        foreach (var po in _pieces.Keys) if (po.data.category == "Racking" && !high.Contains(po)) _gone.Add(po);   // something was put on top
        foreach (var po in _gone) { Drop(_pieces[po]); _pieces.Remove(po); }
    }

    private static void Follow(PlacedObject po, Piece p)
    {
        if (p.on == null) return;
        bool there = po != null && po.gameObject.activeInHierarchy;
        bool drawn = there && p.body != null && p.body.enabled && !p.body.forceRenderingOff && p.body.sharedMaterial != null && p.body.sharedMaterial.renderQueue <= 2500;   // not while see-through
        if (p.on.activeSelf != drawn) p.on.SetActive(drawn);
        if (p.floor != null && p.floor.activeSelf != there) p.floor.SetActive(there);
        if (drawn) p.on.transform.SetPositionAndRotation(po.transform.position, po.transform.rotation);
    }

    private void MakeWall(PlacedObject po)
    {
        var body = po.GetComponentInChildren<MeshRenderer>();
        if (body == null) return;
        var t = po.transform;
        // the window, in the wall's own measures
        Bounds pane = default; bool window = false;
        foreach (var r in po.GetComponentsInChildren<MeshRenderer>())
        {
            if (!r.name.Contains("Pane") || r.name.Contains("Panel")) continue;   // a DoorPanel is no window
            var f = r.GetComponent<MeshFilter>(); if (f == null || f.sharedMesh == null) continue;
            var b = f.sharedMesh.bounds;
            var a = t.InverseTransformPoint(r.transform.TransformPoint(b.min)); var c = t.InverseTransformPoint(r.transform.TransformPoint(b.max));
            pane = new Bounds((a + c) / 2f, new Vector3(Mathf.Abs(c.x - a.x), Mathf.Abs(c.y - a.y), Mathf.Abs(c.z - a.z))); window = true;
        }
        float along = Vector3.Dot(t.position, t.right);                      // so that neighbours do not repeat each other
        var rng = new System.Random(po.gridX * 7919 + po.gridY * 131);

        var ledge = new Sheet(); var floor = new Sheet(); var drips = new Sheet(); var webs = new Sheet();
        var roof = RoofService.Instance;
        foreach (var foot in Feet(po.data.id))
        {
            int s = foot.Side; float x0 = foot.From, x1 = foot.To;
            var turn = Quaternion.Euler(0f, foot.Turn, 0f);
            ledge.Turn = floor.Turn = turn;
            float at = Vector3.Dot(t.position, t.rotation * turn * Vector3.right), u0 = (at + x0) / 3f, u1 = (at + x1) / 3f;
            // dirt on the ledge: thickest in the corner under the wall face and along the floor
            ledge.Strip(x0, x1, new Vector2(0.73f, 0.325f * s), new Vector2(0.30f, 0.66f * s), u0, u1);
            ledge.Strip(x0, x1, new Vector2(0.03f, 0.87f * s), new Vector2(0.34f, 0.64f * s), u0 + 0.37f, u1 + 0.37f);
            // drifted against the foot of the ledge, indoors only (outside it would hang over the edge of the foundation)
            var beside = t.TransformPoint(turn * new Vector3((x0 + x1) / 2f, 0f, 1f * s));
            if (roof != null && roof.Grid != null && roof.HasRoofAt(Cell(roof, beside)))
                floor.Strip(x0, x1, new Vector2(0.012f, 0.84f * s), new Vector2(0.012f, 1.9f * s), u0 + 0.71f, u1 + 0.71f);
        }
        if (window) foreach (int s in new[] { 1, -1 })
        {
            float u0 = (along - H) / 3f, u1 = (along + pane.max.x + 0.16f) / 3f;
            float left = pane.min.x, right = pane.max.x, low = pane.min.y, high = pane.max.y;
            drips.Strip(left - 0.08f, right + 0.08f, new Vector2(low, 0.29f * s), new Vector2(low + 0.75f, 0.29f * s), u0, u1);          // on the glass, up from the sill
            drips.Strip(left - 0.1f, right + 0.1f, new Vector2(low, 0.175f * s), new Vector2(low - 1.4f, 0.175f * s), u0 + 0.5f, u1 + 0.5f);   // running down the wall
            float z = 0.295f * s, size = Mathf.Min(0.95f, (right - left) * 0.75f);
            webs.Web(new Vector3(left, high, z), Vector3.right, Vector3.down, size);
            webs.Web(new Vector3(right, high, z), Vector3.left, Vector3.down, size * 0.88f);
        }

        // the big panes of offices and room fronts: a grubby edge at the foot of each, on both faces. The open door leaf turns, so not that one.
        foreach (var r in po.GetComponentsInChildren<MeshRenderer>())
        {
            if (!r.name.StartsWith("Glass")) continue;
            Vector3 mid = t.InverseTransformPoint(r.transform.position), size = r.transform.localScale;   // unit cubes, never turned
            bool runsZ = size.z > size.x || r.name == "GlassSouth";
            drips.Turn = runsZ ? Quaternion.Euler(0f, 90f, 0f) : Quaternion.identity;
            float half = (runsZ ? size.z : size.x) / 2f, face = (runsZ ? size.x : size.z) / 2f + 0.012f, low = mid.y - size.y / 2f + 0.02f, high = mid.y + size.y / 2f;
            float middle = runsZ ? -mid.z : mid.x, across = runsZ ? mid.x : mid.z, u = along / 3f;
            float webSize = Mathf.Min(0.85f, Mathf.Min(half * 0.75f, size.y * 0.45f));
            webs.Turn = drips.Turn;
            foreach (int s in new[] { 1, -1 })
            {
                drips.Strip(middle - half, middle + half, new Vector2(low, across + face * s), new Vector2(low + 0.9f, across + face * s), u + (middle - half) / 3f, u + (middle + half) / 3f);
                webs.Web(new Vector3(middle - half, high, across + (face + 0.008f) * s), Vector3.right, Vector3.down, webSize);
                webs.Web(new Vector3(middle + half, high, across + (face + 0.008f) * s), Vector3.left, Vector3.down, webSize * 0.88f);
            }
            webs.Turn = Quaternion.identity;
        }

        var p = new Piece { body = body, at = t.position, turn = t.rotation };
        p.on = Root(t);
        ledge.Into(p.on, _drift); drips.Into(p.on, _drip); webs.Into(p.on, _web);
        p.floor = Root(t);
        floor.Into(p.floor, _drift);
        _pieces[po] = p;
    }

    private void MakeRack(PlacedObject po)
    {
        var body = po.GetComponentInChildren<MeshRenderer>();
        var f = body != null ? body.GetComponent<MeshFilter>() : null;
        if (f == null || f.sharedMesh == null) return;
        var t = po.transform; var b = f.sharedMesh.bounds;
        var a = t.InverseTransformPoint(body.transform.TransformPoint(b.min)); var c = t.InverseTransformPoint(body.transform.TransformPoint(b.max));
        Vector3 min = Vector3.Min(a, c), max = Vector3.Max(a, c);
        var rng = new System.Random(po.gridX * 7919 + po.gridY * 131 + 5);
        var webs = new Sheet();
        foreach (float z in new[] { min.z + 0.07f, max.z - 0.07f })
        {
            if (rng.Next(2) == 0) webs.Web(new Vector3(min.x + 0.08f, max.y, z), Vector3.right, Vector3.down, 0.62f + 0.35f * (float)rng.NextDouble());
            if (rng.Next(2) == 0) webs.Web(new Vector3(max.x - 0.08f, max.y, z), Vector3.left, Vector3.down, 0.62f + 0.35f * (float)rng.NextDouble());
        }
        // and across the end frames, which is what shows from the end of an aisle
        foreach (float x in new[] { min.x + 0.03f, max.x - 0.03f })
        {
            webs.Web(new Vector3(x, max.y, min.z + 0.08f), Vector3.forward, Vector3.down, 0.75f + 0.3f * (float)rng.NextDouble());
            if (rng.Next(2) == 0) webs.Web(new Vector3(x, max.y, max.z - 0.08f), Vector3.back, Vector3.down, 0.6f);
        }
        var p = new Piece { body = body, at = t.position, turn = t.rotation, on = Root(t) };
        webs.Into(p.on, _web);
        _pieces[po] = p;
    }

    private static Vector2Int Cell(RoofService roof, Vector3 at)
    {
        var o = roof.Grid.Origin; float size = roof.Grid.CellSize;
        return new Vector2Int(Mathf.FloorToInt((at.x - o.x) / size), Mathf.FloorToInt((at.z - o.z) / size));
    }

    private GameObject Root(Transform like)
    {
        var go = new GameObject("Dirt") { layer = 2 };   // Ignore Raycast
        go.transform.SetParent(_root, false);
        go.transform.SetPositionAndRotation(like.position, like.rotation);
        return go;
    }

    private void Clear() { foreach (var p in _pieces.Values) Drop(p); _pieces.Clear(); }

    private static void Drop(Piece p)
    {
        foreach (var go in new[] { p.on, p.floor })
        {
            if (go == null) continue;
            foreach (var f in go.GetComponentsInChildren<MeshFilter>(true)) Destroy(f.sharedMesh);
            Destroy(go);
        }
    }

    /// <summary>Flat pieces of one picture, gathered into one mesh.</summary>
    private partial class Sheet
    {
        private readonly List<Vector3> _v = new(); private readonly List<Vector2> _uv = new(); private readonly List<int> _t = new();

        /// <summary>Turns what is added next round the middle of the piece.</summary>
        public Quaternion Turn = Quaternion.identity;

        /// <summary>A band along x between two lines given as (height, sideways). The picture's thick edge is at <paramref name="from"/>.</summary>
        public void Strip(float x0, float x1, Vector2 from, Vector2 to, float u0, float u1) =>
            Quad(new Vector3(x0, from.x, from.y), new Vector3(x1, from.x, from.y), new Vector3(x1, to.x, to.y), new Vector3(x0, to.x, to.y),
                 new Vector2(u0, 0f), new Vector2(u1, 0f), new Vector2(u1, 1f), new Vector2(u0, 1f));

        public void Web(Vector3 corner, Vector3 along, Vector3 down, float size) =>
            Quad(corner, corner + along * size, corner + (along + down) * size, corner + down * size, new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1));

        private void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud)
        {
            int n = _v.Count;
            _v.Add(Turn * a); _v.Add(Turn * b); _v.Add(Turn * c); _v.Add(Turn * d); _uv.Add(ua); _uv.Add(ub); _uv.Add(uc); _uv.Add(ud);
            _t.Add(n); _t.Add(n + 1); _t.Add(n + 2); _t.Add(n); _t.Add(n + 2); _t.Add(n + 3);
        }

        public void Into(GameObject parent, Material material)
        {
            if (_v.Count == 0) return;
            var mesh = new Mesh { name = "Dirt" };
            mesh.SetVertices(_v); mesh.SetUVs(0, _uv); mesh.SetTriangles(_t, 0);
            var up = new Vector3[_v.Count]; for (int i = 0; i < up.Length; i++) up[i] = Vector3.up;   // lit as if lying flat, from either side
            mesh.normals = up;
            var go = new GameObject("Sheet") { layer = 2 };
            go.transform.SetParent(parent.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
        }
    }

    private bool Ready()
    {
        if (_root != null) return true;
        var shader = Resources.Load<Shader>("Campaign/Look/Grime");
        if (shader == null) return false;
        _drift = new Material(shader); _drift.SetTexture("_BaseMap", Drift());
        _drip = new Material(shader); _drip.SetTexture("_BaseMap", Drips());
        _web = new Material(shader); _web.SetTexture("_BaseMap", Cobweb()); _web.SetFloat("_MinLight", 0.85f);
        _root = new GameObject("WarehouseDirtPieces").transform;
        _root.SetParent(transform, false);
        CoolingUnit.NotFloor(_root.gameObject);   // the walkable floor is baked from drawn meshes
        return true;
    }

    // ── the pictures, painted once ────────────────────────────────────────────────────────────────────────

    private static Texture2D Paint(int w, int h, TextureWrapMode wrapU, System.Func<int, int, Color32> at)
    {
        var t = new Texture2D(w, h, TextureFormat.RGBA32, true) { wrapModeU = wrapU, wrapModeV = TextureWrapMode.Clamp };
        var px = new Color32[w * h];
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) px[y * w + x] = at(x, y);
        t.SetPixels32(px); t.Apply(true);
        return t;
    }

    /// <summary>Noise that joins up left to right.</summary>
    private static float Noise(float u, float v, float cells, float seed)
    {
        float a = Mathf.PerlinNoise(u * cells + seed, v), b = Mathf.PerlinNoise((u - 1f) * cells + seed, v);
        return Mathf.Lerp(a, b, u);
    }

    private static Texture2D Drift() => Paint(256, 64, TextureWrapMode.Repeat, (x, y) =>
    {
        float u = x / 256f, v = y / 63f;                                             // v 0 = the thick edge
        float reach = 0.55f + 0.7f * Noise(u, 1.3f, 9f, 4f) * Noise(u, 7.1f, 27f, 9f) * 2f;
        float grit = Mathf.PerlinNoise(x * 0.23f, y * 0.23f);
        float a = Mathf.Clamp01((reach - v) * 2.6f) * (0.85f + 0.5f * grit);
        if (v < reach + 0.2f && Mathf.PerlinNoise(x * 0.51f + 40f, y * 0.51f) > 0.73f) a = Mathf.Max(a, 0.8f);   // crumbs
        var c = Color32.Lerp(new Color32(48, 33, 16, 255), new Color32(120, 88, 46, 255), grit);
        c.a = (byte)(Mathf.Clamp01(a) * 255);
        return c;
    });

    private static Texture2D Drips() => Paint(256, 64, TextureWrapMode.Repeat, (x, y) =>
    {
        float u = x / 256f, v = y / 63f;                                             // v 0 = the sill
        float run = Mathf.Pow(Noise(u, 2.2f, 40f, 17f), 2f) * 1.9f;
        float a = Mathf.Max(Mathf.Clamp01((0.36f - v) * 6f), Mathf.Clamp01((run + 0.15f - v) * 2f) * 0.9f);
        a *= 0.8f + 0.5f * Mathf.PerlinNoise(x * 0.19f, y * 0.11f);
        return new Color32(66, 44, 20, (byte)(Mathf.Clamp01(a) * 255));
    });

    private static Texture2D Cobweb()
    {
        const int N = 256;
        var alpha = new float[N * N];
        var rng = new System.Random(3);
        void Line(Vector2 a, Vector2 b, float strength)
        {
            float dist = Vector2.Distance(a, b);
            int steps = Mathf.CeilToInt(dist * 2.5f) + 1;
            const float radius = 1.45f; // delicate thin strands that still survive mipmapping
            for (int i = 0; i <= steps; i++)
            {
                var p = Vector2.Lerp(a, b, i / (float)steps);
                int x0 = Mathf.Max(0, Mathf.FloorToInt(p.x - radius));
                int x1 = Mathf.Min(N - 1, Mathf.CeilToInt(p.x + radius));
                int y0 = Mathf.Max(0, Mathf.FloorToInt(p.y - radius));
                int y1 = Mathf.Min(N - 1, Mathf.CeilToInt(p.y + radius));
                for (int py = y0; py <= y1; py++)
                    for (int px = x0; px <= x1; px++)
                    {
                        float d = Vector2.Distance(p, new Vector2(px, py));
                        if (d > radius) continue;
                        float cov = Mathf.Clamp01((1f - d / radius) * 2.2f) * strength;
                        int idx = py * N + px;
                        if (cov > alpha[idx]) alpha[idx] = cov;
                    }
            }
        }
        var spokes = new List<(Vector2 dir, float len)>();
        for (int i = 0; i < 6; i++)
        {
            float angle = i / 5f * Mathf.PI / 2f;
            var dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            float len = (i == 0 || i == 5 ? 252f : 180f + rng.Next(72));
            spokes.Add((dir, len));
            Line(Vector2.zero, dir * len, 1f);
        }
        for (float d = 32f; d < 236f; d += 20f + rng.Next(12))
            for (int i = 0; i < spokes.Count - 1; i++)
            {
                if (d > Mathf.Min(spokes[i].len, spokes[i + 1].len) || rng.Next(9) == 0) continue;
                Vector2 a = spokes[i].dir * d, b = spokes[i + 1].dir * d, sag = (a + b) * 0.5f * 0.9f;   // the thread sags toward the corner
                Line(a, sag, 0.95f); Line(sag, b, 0.95f);
            }
        return Paint(N, N, TextureWrapMode.Clamp, (x, y) =>
        {
            float dust = Mathf.PerlinNoise(x * 0.055f + 7f, y * 0.055f + 13f);
            float veil = Mathf.Clamp01(1f - new Vector2(x, y).magnitude / 195f) * 0.58f * Mathf.PerlinNoise(x * 0.045f, y * 0.045f);   // dusty haze caught in the corner
            float strand = alpha[y * N + x];
            // Old, dusty light grayish-brown (clearly visible without turning stark white)
            var c = Color32.Lerp(new Color32(168, 155, 138, 255), new Color32(204, 192, 175, 255), dust * 0.6f + strand * 0.4f);
            c.a = (byte)(Mathf.Clamp01(strand + veil) * 255);
            return c;
        });
    }
}

internal static class WarehouseDirtMath
{
    /// <summary>How far apart on the floor plan, squared.</summary>
    public static float Flat(this Vector3 v) => v.x * v.x + v.z * v.z;
}
