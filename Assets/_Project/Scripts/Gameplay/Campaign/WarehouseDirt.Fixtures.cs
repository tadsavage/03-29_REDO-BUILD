using System.Collections.Generic;
using GameCore.Building.Roof;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>What stands on the roof of an unknown company is as grubby as the roof (Mr Savage, 2026-12-28): cooling units, skylights, roof
/// ladders, vents and hatches, and the caps along its edge. Drawn once more over their own meshes, so it turns with the fans and is gone while they are see-through
/// or hidden. Reputation fades it (the shader, _WhClean).</summary>
public partial class WarehouseDirt
{
    /// <summary>How dirty: the big panes of a skylight the most (at less nothing shows on them), the long row of caps the least (the spots repeat).</summary>
    public const float MetalWorn = 0.72f, GlassWorn = 0.9f, CapWorn = 0.5f;
    public static float FixtureWorn(string material) => material.Contains("glass") ? GlassWorn : material.Contains("Coping") ? CapWorn : MetalWorn;

    private readonly List<(Renderer r, Mesh mesh, int only)> _fixtures = new();   // only: this part of the mesh, -1 = all of it
    private readonly List<Material> _slots = new();
    private Material _metalDirt, _glassDirt, _capDirt;

    /// <summary>Twice a second: which ones there are.</summary>
    private void FindFixtures()
    {
        _fixtures.Clear();
        foreach (var u in CoolingService.Views) if (u != null) AddFixtures(u.Renderers);
        foreach (var l in RoofLadders.Views) if (l != null) AddFixtures(l.Renderers);
        if (SkylightService.Instance != null) foreach (var s in SkylightService.Instance.Views) if (s != null) AddFixtures(s.Model);
        var decor = RoofService.Instance != null ? RoofService.Instance.GetComponent<RoofDecor>() : null;
        if (decor != null) foreach (var some in decor.Pieces) AddFixtures(some);
        if (RoofService.Instance != null) foreach (var r in RoofService.Instance.ChunkRenderers) AddFixture(r, RoofMeshBuilder.SubCoping);
    }

    private void AddFixtures(Renderer[] all)
    {
        if (all == null) return;
        foreach (var r in all) AddFixture(r, -1);
    }

    private void AddFixture(Renderer r, int only)
    {
        if (r is MeshRenderer && r.TryGetComponent<MeshFilter>(out var f) && f.sharedMesh != null) _fixtures.Add((r, f.sharedMesh, only));
    }

    private void DrawFixtures()
    {
        if (_fixtures.Count == 0 || Shader.GetGlobalFloat("_WhClean") >= 1f) return;
        if (_metalDirt == null)
        {
            var shader = Resources.Load<Shader>("Campaign/Look/Wear");
            if (shader == null) return;
            _metalDirt = new Material(shader); _metalDirt.SetFloat("_Worn", MetalWorn); _metalDirt.SetFloat("_Fades", 1f);
            _glassDirt = new Material(_metalDirt); _glassDirt.SetFloat("_Worn", GlassWorn);
            _capDirt = new Material(_metalDirt); _capDirt.SetFloat("_Worn", CapWorn);
        }
        foreach (var (r, mesh, only) in _fixtures)
        {
            if (r == null || mesh == null || !r.enabled || r.forceRenderingOff || !r.gameObject.activeInHierarchy) continue;
            r.GetSharedMaterials(_slots);
            for (int i = 0; i < mesh.subMeshCount && i < _slots.Count; i++)
            {
                if ((only >= 0 && i != only) || mesh.GetIndexCount(i) == 0 || _slots[i] == null || _slots[i].renderQueue > 2500) continue;   // see-through with the roof
                float worn = only >= 0 ? CapWorn : FixtureWorn(_slots[i].name);
                var how = new RenderParams(worn == GlassWorn ? _glassDirt : worn == CapWorn ? _capDirt : _metalDirt)
                    { worldBounds = r.bounds, layer = r.gameObject.layer, shadowCastingMode = ShadowCastingMode.Off, receiveShadows = true };
                Graphics.RenderMesh(how, mesh, i, r.localToWorldMatrix);
            }
        }
    }
}
