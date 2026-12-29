using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Dirt drawn over warehouse racks when the company is still unknown (2026-12-29): gray dust on horizontal tops,
/// rust clinging to 90-degree edges, an oily tar-like lip and rusty staining around the bottom of the uprights,
/// and subtle yellow staining on the white beam labels. Drawn as overlay meshes so the shared palette materials
/// and rack prefabs stay untouched. Reputation fades everything away via the global _WhClean.
/// </summary>
public partial class WarehouseDirt
{
    private readonly List<(Renderer r, Mesh overlay)> _rackBodies = new();
    private readonly List<(Renderer r, Mesh overlay)> _rackLabels = new();
    private readonly Dictionary<Mesh, Mesh> _quadUvMeshes = new();
    private Material _rackDirt, _labelDirt;

    /// <summary>Twice a second: gather all live rack steel meshes and their beam labels.</summary>
    private void FindRacks()
    {
        _rackBodies.Clear();
        _rackLabels.Clear();
        foreach (var po in PlacedObjectRegistry.All)
        {
            if (po == null || po.data == null || po.data.category != "Racking") continue;
            foreach (var r in po.GetComponentsInChildren<MeshRenderer>())
            {
                if (!r.TryGetComponent<MeshFilter>(out var f) || f.sharedMesh == null) continue;
                string n = r.gameObject.name;
                if (n.StartsWith("Label"))
                    _rackLabels.Add((r, QuadUvMesh(f.sharedMesh)));
                else if (r.transform == po.transform || n.StartsWith("Rack"))
                    _rackBodies.Add((r, QuadUvMesh(f.sharedMesh)));
            }
        }
    }

    private void DrawRacks()
    {
        if ((_rackBodies.Count == 0 && _rackLabels.Count == 0) || Shader.GetGlobalFloat("_WhClean") >= 1f) return;
        if (_rackDirt == null)
        {
            var shader = Resources.Load<Shader>("Campaign/Look/RackDirt");
            if (shader == null) return;
            _rackDirt = new Material(shader);
            _rackDirt.SetFloat("_IsLabel", 0f);
            _labelDirt = new Material(shader);
            _labelDirt.SetFloat("_IsLabel", 1f);
        }

        DrawOverlayList(_rackBodies, _rackDirt);
        DrawOverlayList(_rackLabels, _labelDirt);
    }

    private static void DrawOverlayList(List<(Renderer r, Mesh overlay)> list, Material mat)
    {
        for (int i = 0; i < list.Count; i++)
        {
            var (r, overlay) = list[i];
            if (r == null || overlay == null || !r.enabled || r.forceRenderingOff || !r.gameObject.activeInHierarchy) continue;
            var sm = r.sharedMaterial;
            if (sm != null && sm.renderQueue > 2500) continue;   // see-through / ghosted
            var how = new RenderParams(mat)
            {
                worldBounds = r.bounds,
                layer = r.gameObject.layer,
                shadowCastingMode = ShadowCastingMode.Off,
                receiveShadows = true
            };
            Graphics.RenderMesh(how, overlay, 0, r.localToWorldMatrix);
        }
    }

    /// <summary>
    /// Builds a cached overlay mesh where every coplanar quad face carries local meter coordinates
    /// in UV0 (0..width, 0..height) and face dimensions in UV1 (width, height). That gives the shader
    /// exact distance to every real 90-degree edge without false lines on triangle diagonals.
    /// </summary>
    private Mesh QuadUvMesh(Mesh src)
    {
        if (_quadUvMeshes.TryGetValue(src, out var cached) && cached != null) return cached;

        var srcV = src.vertices;
        var srcN = src.normals;
        var srcT = src.triangles;

        int triPairs = srcT.Length / 6;
        var v = new List<Vector3>(srcT.Length);
        var n = new List<Vector3>(srcT.Length);
        var uv0 = new List<Vector2>(srcT.Length);
        var uv1 = new List<Vector2>(srcT.Length);
        var tris = new List<int>(srcT.Length);

        var quadPts = new Vector3[4];
        var quadIdx = new int[4];

        for (int i = 0; i < triPairs * 6; i += 6)
        {
            int i0 = srcT[i], i1 = srcT[i + 1], i2 = srcT[i + 2];
            int i3 = srcT[i + 3], i4 = srcT[i + 4], i5 = srcT[i + 5];

            Vector3 p0 = srcV[i0], p1 = srcV[i1], p2 = srcV[i2];
            Vector3 nA = Vector3.Cross(p1 - p0, p2 - p0).normalized;
            Vector3 nB = Vector3.Cross(srcV[i4] - srcV[i3], srcV[i5] - srcV[i3]).normalized;

            if (Vector3.Dot(nA, nB) > 0.99f && nA.sqrMagnitude > 0.5f)
            {
                // Collect the 4 unique corner positions of this quad
                int count = 0;
                void AddCorner(int vi)
                {
                    Vector3 p = srcV[vi];
                    for (int k = 0; k < count; k++)
                        if ((quadPts[k] - p).sqrMagnitude < 1e-8f) return;
                    if (count < 4) { quadPts[count] = p; quadIdx[count] = vi; count++; }
                }
                AddCorner(i0); AddCorner(i1); AddCorner(i2);
                AddCorner(i3); AddCorner(i4); AddCorner(i5);

                if (count == 4)
                {
                    // Pick orthonormal tangent axes aligned with the first quad edge
                    Vector3 refAxis = (quadPts[1] - quadPts[0]);
                    if (refAxis.sqrMagnitude < 1e-8f) refAxis = Vector3.right;
                    Vector3 axisU = refAxis.normalized;
                    Vector3 axisV = Vector3.Cross(nA, axisU).normalized;

                    float minU = float.MaxValue, maxU = float.MinValue;
                    float minV = float.MaxValue, maxV = float.MinValue;
                    for (int k = 0; k < 4; k++)
                    {
                        float pu = Vector3.Dot(quadPts[k], axisU);
                        float pv = Vector3.Dot(quadPts[k], axisV);
                        if (pu < minU) minU = pu;
                        if (pu > maxU) maxU = pu;
                        if (pv < minV) minV = pv;
                        if (pv > maxV) maxV = pv;
                    }
                    var size = new Vector2(Mathf.Max(0.001f, maxU - minU), Mathf.Max(0.001f, maxV - minV));

                    for (int t = 0; t < 6; t++)
                    {
                        int vi = srcT[i + t];
                        Vector3 p = srcV[vi];
                        Vector3 nn = (srcN != null && srcN.Length == srcV.Length) ? srcN[vi] : nA;
                        int outIdx = v.Count;
                        v.Add(p);
                        n.Add(nn);
                        uv0.Add(new Vector2(Vector3.Dot(p, axisU) - minU, Vector3.Dot(p, axisV) - minV));
                        uv1.Add(size);
                        tris.Add(outIdx);
                    }
                    continue;
                }
            }

            // Fallback for any non-quad triangle pair
            for (int t = 0; t < 6; t++)
            {
                int vi = srcT[i + t];
                int outIdx = v.Count;
                v.Add(srcV[vi]);
                n.Add((srcN != null && srcN.Length == srcV.Length) ? srcN[vi] : nA);
                uv0.Add(new Vector2(0.5f, 0.5f));
                uv1.Add(new Vector2(1f, 1f));
                tris.Add(outIdx);
            }
        }

        var mesh = new Mesh { name = src.name + "_DirtOverlay" };
        mesh.SetVertices(v);
        mesh.SetNormals(n);
        mesh.SetUVs(0, uv0);
        mesh.SetUVs(1, uv1);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateBounds();
        _quadUvMeshes[src] = mesh;
        return mesh;
    }

    private void OnDestroy()
    {
        foreach (var m in _quadUvMeshes.Values)
            if (m != null) Destroy(m);
        _quadUvMeshes.Clear();
    }
}
