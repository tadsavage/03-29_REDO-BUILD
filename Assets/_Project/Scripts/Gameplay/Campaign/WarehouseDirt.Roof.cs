using System.Collections.Generic;
using GameCore.Building.Roof;
using UnityEngine;

/// <summary>
/// The flat roof of an unknown company: old puddles, rust, black patches, dirt blown against the parapet and weeds in it.
/// One set of flat pictures for each of the roof's own pieces, shown only while that piece is drawn solid.
/// </summary>
public partial class WarehouseDirt
{
    private readonly List<(GameObject go, Vector2Int cell)> _roofDirt = new();
    private Material _stain, _patch, _weed;

    private void FollowRoof()
    {
        var roof = RoofService.Instance;
        foreach (var (go, cell) in _roofDirt)
        {
            var r = roof != null ? roof.ChunkRendererAt(cell) : null;
            bool drawn = r != null && r.enabled && !r.forceRenderingOff && r.sharedMaterial != null && r.sharedMaterial.renderQueue <= 2500;
            if (go.activeSelf != drawn) go.SetActive(drawn);
        }
    }

    private void ClearRoof()
    {
        foreach (var (go, _) in _roofDirt)
        {
            foreach (var f in go.GetComponentsInChildren<MeshFilter>(true)) Destroy(f.sharedMesh);
            Destroy(go);
        }
        _roofDirt.Clear();
    }

    private void MakeRoof(RoofService roof)
    {
        ClearRoof();
        if (roof.Walls == null || roof.Grid == null) return;
        if (_stain == null)
        {
            var shader = _drift.shader;
            _stain = new Material(shader); _stain.SetTexture("_BaseMap", Stains());
            _patch = new Material(shader); _patch.SetTexture("_BaseMap", Patches());
            _weed = new Material(shader); _weed.SetTexture("_BaseMap", Weeds());
        }
        var o = roof.Grid.Origin; float size = roof.Grid.CellSize, y = roof.DeckWorldY + 0.015f;
        var chunks = new Dictionary<Vector2Int, List<Vector2Int>>();
        for (int x = 0; x < roof.Walls.GetLength(0); x++)
            for (int z = 0; z < roof.Walls.GetLength(1); z++)
                if (roof.HasRoofAt(new Vector2Int(x, z)))
                {
                    var key = new Vector2Int(x / RoofService.ChunkCells, z / RoofService.ChunkCells);
                    if (!chunks.TryGetValue(key, out var list)) chunks[key] = list = new List<Vector2Int>();
                    list.Add(new Vector2Int(x, z));
                }

        var sides = new[] { Vector2Int.right, Vector2Int.up, Vector2Int.left, Vector2Int.down };
        foreach (var cells in chunks.Values)
        {
            var stains = new Sheet(); var patches = new Sheet(); var drifts = new Sheet(); var weeds = new Sheet();
            foreach (var cell in cells)
            {
                var rng = new System.Random(cell.x * 7919 + cell.y * 131 + 11);
                float R() => (float)rng.NextDouble();
                float x0 = o.x + cell.x * size, z0 = o.z + cell.y * size;
                stains.Flat(new Vector3(x0, y, z0), size, 13f);
                var middle = new Vector3(x0 + size * 0.5f, y + 0.004f, z0 + size * 0.5f);
                if (rng.Next(7) == 0)   // a puddle mark, a rust bleed or a tar patch
                    patches.Spot(middle + new Vector3(R() - 0.5f, R() * 0.004f, R() - 0.5f) * size, 0.9f + 1.9f * R(), R() * 360f, rng.Next(4));
                for (int s = 0; s < 4; s++)
                {
                    if (roof.HasRoofAt(cell + sides[s])) continue;
                    var outward = new Vector3(sides[s].x, 0f, sides[s].y);
                    var along = new Vector3(-outward.z, 0f, outward.x);
                    var edge = middle + outward * (size * 0.5f - 0.33f);                 // the parapet cap reaches this far in
                    float u = Vector3.Dot(edge, along) / 3f;
                    drifts.Band(edge, along, -outward, size, 0.75f, u);
                    for (int i = 0; i < 2; i++)
                        if (rng.Next(2) == 0) weeds.Tuft(edge + along * ((R() - 0.5f) * size) - outward * (0.05f + 0.25f * R()), 0.5f + 0.6f * R(), R() * 180f);
                }
            }
            var root = new GameObject("RoofDirt") { layer = 2 };
            root.transform.SetParent(_root, false);
            stains.Into(root, _stain); patches.Into(root, _patch); drifts.Into(root, _drift); weeds.Into(root, _weed);
            _roofDirt.Add((root, cells[0]));
        }
    }

    private partial class Sheet
    {
        /// <summary>A square of the roof; the picture is laid by place, so neighbours carry it on.</summary>
        public void Flat(Vector3 a, float size, float repeat)
        {
            Vector3 b = a + new Vector3(0, 0, size), c = a + new Vector3(size, 0, size), d = a + new Vector3(size, 0, 0);
            Vector2 U(Vector3 p) => new Vector2(p.x, p.z) / repeat;
            Quad(a, b, c, d, U(a), U(b), U(c), U(d));
        }

        /// <summary>One of the four pictures of the patch sheet, turned any way.</summary>
        public void Spot(Vector3 centre, float size, float turn, int which)
        {
            var x = Quaternion.Euler(0, turn, 0) * Vector3.right * (size * 0.5f); var z = Quaternion.Euler(0, turn, 0) * Vector3.forward * (size * 0.5f);
            var u = new Vector2(which % 2, which / 2) * 0.5f;
            Quad(centre - x - z, centre - x + z, centre + x + z, centre + x - z, u, u + new Vector2(0, 0.5f), u + new Vector2(0.5f, 0.5f), u + new Vector2(0.5f, 0));
        }

        public void Band(Vector3 edge, Vector3 along, Vector3 inward, float length, float width, float u)
        {
            Vector3 a = edge - along * (length * 0.5f) + Vector3.up * 0.003f, b = edge + along * (length * 0.5f) + Vector3.up * 0.003f;
            Quad(a, b, b + inward * width, a + inward * width, new Vector2(u, 0), new Vector2(u + length / 3f, 0), new Vector2(u + length / 3f, 1), new Vector2(u, 1));
        }

        /// <summary>Two crossed cards standing up.</summary>
        public void Tuft(Vector3 foot, float size, float turn)
        {
            foreach (float a in new[] { turn, turn + 90f })
            {
                var x = Quaternion.Euler(0, a, 0) * Vector3.right * (size * 0.7f);
                Quad(foot - x, foot - x + Vector3.up * size, foot + x + Vector3.up * size, foot + x, new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0));
            }
        }
    }

    // ── pictures ──────────────────────────────────────────────────────────────────────────────────────────

    /// <summary>Noise that joins up both ways.</summary>
    private static float Around(float u, float v, float cells, float seed)
    {
        float N(float a, float b) => Mathf.PerlinNoise(a * cells + seed, b * cells + seed);
        return Mathf.Lerp(Mathf.Lerp(N(u, v), N(u - 1f, v), u), Mathf.Lerp(N(u, v - 1f), N(u - 1f, v - 1f), u), v);
    }

    private static Texture2D Stains()
    {
        var t = Paint(256, 256, TextureWrapMode.Repeat, (x, y) =>
        {
            float u = x / 256f, v = y / 256f;
            float big = Around(u, v, 4f, 3f), fine = Around(u, v, 19f, 8f), grit = Mathf.PerlinNoise(x * 0.37f, y * 0.37f);
            float a = 0.36f + Mathf.Clamp01((big - 0.42f) * 2.8f) * 0.5f + (fine - 0.5f) * 0.45f;
            float ring = 1f - Mathf.Clamp01(Mathf.Abs(Around(u, v, 6f, 21f) - 0.62f) * 45f);   // the dried edge of old water
            a += ring * 0.3f;
            if (grit > 0.76f) a += 0.3f;
            var c = Color32.Lerp(new Color32(60, 46, 26, 255), new Color32(130, 106, 68, 255), fine);
            c.a = (byte)(Mathf.Clamp01(a) * 255);
            return c;
        });
        t.wrapModeV = TextureWrapMode.Repeat;
        return t;
    }

    private static Texture2D Patches() => Paint(256, 256, TextureWrapMode.Clamp, (x, y) =>
    {
        int which = (x / 128) + 2 * (y / 128);
        var p = new Vector2(x % 128 - 63.5f, y % 128 - 63.5f) / 62f;
        float wobble = (Mathf.PerlinNoise(x * 0.06f, y * 0.06f) - 0.5f) * 0.6f;
        float d = p.magnitude + wobble;
        float grit = Mathf.PerlinNoise(x * 0.21f, y * 0.21f);
        float a; Color32 c;
        if (which == 0)        { a = d < 0.9f ? 0.35f + Mathf.Clamp01(1f - Mathf.Abs(d - 0.8f) * 8f) * 0.55f : 0f; c = new Color32(52, 46, 34, 255); }   // dried puddle
        else if (which == 1)   { a = Mathf.Clamp01((0.95f - d) * 2f) * (0.35f + grit); c = new Color32(146, 66, 24, 255); }                             // rust
        else if (which == 2)   { a = Mathf.Max(Mathf.Abs(p.x + wobble * 0.2f), Mathf.Abs(p.y)) < 0.62f ? 0.92f : 0f; c = new Color32(38, 36, 34, 255); } // tar patch
        else                   { a = Mathf.Clamp01((0.95f - d) * 3f) * Mathf.Clamp01((grit - 0.35f) * 3f); c = new Color32(84, 92, 34, 255); }           // moss
        c.a = (byte)(Mathf.Clamp01(a) * 255);
        return c;
    });

    private static Texture2D Weeds()
    {
        const int N = 128;
        var px = new Color32[N * N];
        var rng = new System.Random(9);
        for (int blade = 0; blade < 38; blade++)
        {
            float x = 64 + rng.Next(-26, 27), lean = (rng.Next(-100, 101) / 100f) * 52f, high = 40 + rng.Next(84);
            var c = rng.Next(4) == 0 ? new Color32(176, 148, 76, 255) : new Color32((byte)(70 + rng.Next(40)), (byte)(108 + rng.Next(50)), 40, 255);
            for (int i = 0; i <= 160; i++)
            {
                float t = i / 160f;
                int cx = Mathf.RoundToInt(x + lean * t * t), cy = Mathf.RoundToInt(high * t), half = t < 0.6f ? 2 : 1;
                for (int dx = -half; dx <= half; dx++)
                    if (cx + dx >= 0 && cx + dx < N && cy >= 0 && cy < N) px[cy * N + cx + dx] = c;
            }
        }
        var tex = new Texture2D(N, N, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
        tex.SetPixels32(px); tex.Apply(true);
        return tex;
    }
}
