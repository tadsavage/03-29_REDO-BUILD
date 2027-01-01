using System.Collections.Generic;
using GameCore.Building.Roof;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>The last touch on an old flat roof: rainwater standing in the sag, brown with algae on it, and somebody's spare tyres.
/// Put on after the accessories, so it never lies under one. The water dries up as reputation grows (the shader, _WhClean); the tyres go too.</summary>
public partial class WarehouseDirt
{
    private const float TyresGoneAt = 0.6f;
    private readonly List<(GameObject go, GameObject tyres, List<Vector2Int> cells)> _pools = new();
    private Material _water, _reed;
    private int _decorVersion = -1;

    private void FollowPools()
    {
        if (_pools.Count == 0) return;
        var roof = RoofService.Instance;
        bool tidy = Shader.GetGlobalFloat("_WhClean") >= TyresGoneAt;
        foreach (var (go, tyres, cells) in _pools)
        {
            bool drawn = roof != null;
            for (int i = 0; drawn && i < cells.Count; i++)
            {
                var r = roof.ChunkRendererAt(cells[i]);
                drawn = r != null && r.enabled && !r.forceRenderingOff && r.sharedMaterial != null && r.sharedMaterial.renderQueue <= 2500;
            }
            if (go.activeSelf != drawn) go.SetActive(drawn);
            if (tyres.activeSelf == tidy) tyres.SetActive(!tidy);
        }
    }

    private void MakePools(RoofService roof)
    {
        foreach (var (go, _, _) in _pools)
        {
            foreach (var f in go.GetComponentsInChildren<MeshFilter>(true)) if (f.name != "Tyre") Destroy(f.sharedMesh);
            Destroy(go);
        }
        _pools.Clear();
        if (roof.Walls == null || roof.Grid == null) return;
        if (_water == null)
        {
            var shader = Resources.Load<Shader>("Campaign/Look/RoofWater");
            if (shader == null) return;
            _water = new Material(shader);
            _reed = new Material(_drift.shader) { renderQueue = 2986 };     // after the water
            _reed.SetTexture("_BaseMap", Weeds());
        }
        int w = roof.Walls.GetLength(0), h = roof.Walls.GetLength(1); float size = roof.Grid.CellSize;
        var mask = new bool[w, h];
        for (int x = 0; x < w; x++) for (int z = 0; z < h; z++) mask[x, z] = roof.HasRoofAt(new Vector2Int(x, z));
        var corner = new Vector3(roof.Grid.Origin.x, roof.DeckWorldY + 0.03f, roof.Grid.Origin.z);
        var junk = Resources.Load<GameObject>("Campaign/Look/TugJunk"); var tyre = junk != null ? junk.transform.Find("Tyre") : null;
        var rubber = Resources.Load<Material>("Campaign/Look/TugJunk");

        var pools = RoofPools.Place(mask, RoofDecor.Taken, size);
        for (int n = 0; n < pools.Count; n++)
        {
            var p = pools[n]; var rng = new System.Random(p.Seed);
            var go = new GameObject("RoofPool") { layer = 2 };
            go.transform.SetParent(_root, false);
            go.transform.SetPositionAndRotation(corner + new Vector3(p.At.x, 0f, p.At.y), Quaternion.Euler(0f, -p.Turn, 0f));
            Water(go, p);
            Vector3 Rim(float angle, float part) { float r = RoofPools.Reach(p.Seed, angle) * part; return new Vector3(Mathf.Cos(angle) * p.Length / 2f * r, 0f, Mathf.Sin(angle) * p.Width / 2f * r); }

            var reeds = new Sheet();
            for (int i = 0; i < 5; i++) reeds.Tuft(Rim((float)rng.NextDouble() * 6.28f, 0.97f), 0.3f + 0.3f * (float)rng.NextDouble(), rng.Next(180));
            reeds.Into(go, _reed);

            var tyres = new GameObject("Tyres") { layer = 2 };
            tyres.transform.SetParent(go.transform, false);
            if (tyre != null && n < 2)                                       // two on the whole roof: a joke, not a scrap yard
            {
                float angle = (float)rng.NextDouble() * 6.28f;
                // the first sits tilted in the water without poking below the roof deck, the second lies on the bank
                Tyre(n == 0 ? Rim(angle, 0.5f) + Vector3.up * 0.02f : Rim(angle, 0.96f), n == 0 ? Quaternion.Euler(11f, rng.Next(360), 0f) : Quaternion.Euler(0f, rng.Next(360), 0f));
            }
            void Tyre(Vector3 at, Quaternion turn)
            {
                var t = Instantiate(tyre.gameObject, tyres.transform);
                t.name = "Tyre"; t.layer = 2; t.transform.localPosition = at; t.transform.localRotation = turn * tyre.rotation; t.transform.localScale = tyre.lossyScale * 1.35f;
                var minY = float.MaxValue;
                foreach (var r in t.GetComponentsInChildren<MeshRenderer>())
                {
                    r.sharedMaterial = rubber;
                    if (r.bounds.min.y < minY) minY = r.bounds.min.y;
                }
                // Keep the bottom of the tyre strictly above the underside ceiling deck so it can never clip into the warehouse
                float floorY = roof.DeckWorldY - 0.03f;
                if (minY < float.MaxValue && minY < floorY)
                    t.transform.position += Vector3.up * (floorY - minY);
            }

            var cells = new List<Vector2Int>();
            for (int i = 0; i < 12; i++)
            {
                var at = go.transform.TransformPoint(Rim(i / 12f * 6.2832f, 1f));
                var c = Cell(roof, at); if (!cells.Contains(c)) cells.Add(c);
            }
            _pools.Add((go, tyres, cells));
        }
    }

    /// <summary>Rings from the middle out; uv.x = 0 in the middle, 1 at the water's edge, a little more on the wet rim around it.</summary>
    private void Water(GameObject parent, RoofPools.Pool p)
    {
        const int Round = 56; float[] rings = { 0.35f, 0.7f, 0.9f, 1f, 1.12f };
        var v = new List<Vector3> { Vector3.zero }; var uv = new List<Vector2> { Vector2.zero }; var t = new List<int>();
        foreach (float ring in rings)
            for (int i = 0; i < Round; i++)
            {
                float a = i / (float)Round * Mathf.PI * 2f, r = RoofPools.Reach(p.Seed, a) * ring;
                v.Add(new Vector3(Mathf.Cos(a) * p.Length / 2f * r, 0f, Mathf.Sin(a) * p.Width / 2f * r)); uv.Add(new Vector2(ring, 0f));
            }
        for (int i = 0; i < Round; i++)
        {
            int j = (i + 1) % Round;
            t.Add(0); t.Add(1 + j); t.Add(1 + i);
            for (int k = 0; k < rings.Length - 1; k++)
            {
                int a = 1 + k * Round + i, b = 1 + k * Round + j, c = a + Round, d = b + Round;
                t.Add(a); t.Add(b); t.Add(c); t.Add(b); t.Add(d); t.Add(c);
            }
        }
        var mesh = new Mesh { name = "RoofPool" };
        mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.SetTriangles(t, 0); mesh.RecalculateBounds();
        var go = new GameObject("Water") { layer = 2 };
        go.transform.SetParent(parent.transform, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var m = go.AddComponent<MeshRenderer>();
        m.sharedMaterial = _water; m.shadowCastingMode = ShadowCastingMode.Off;
    }
}
