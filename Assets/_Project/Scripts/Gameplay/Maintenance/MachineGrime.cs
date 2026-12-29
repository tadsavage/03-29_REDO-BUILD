using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Rust and grime on a machine that needs the shop (Mr Savage, 2026-12-28): the more worn, the more of it; gone when it is fixed.
/// Drawn over the machine's own meshes, no objects of its own: a machine's outline is measured from its renderers.
/// Runs last, so the dirt sits exactly where the machine ended up this frame.
/// </summary>
[DefaultExecutionOrder(5000)]
public class MachineGrime : MonoBehaviour
{
    private readonly List<(MeshRenderer r, Mesh mesh)> _parts = new();
    private MachineCondition _condition;
    private Material _dirt;
    private float _shown = -1f;

    private void Awake()
    {
        // now, while nobody is aboard and no pallet is on the forks
        foreach (var r in GetComponentsInChildren<MeshRenderer>(true))
        {
            var f = r.GetComponent<MeshFilter>(); var m = r.sharedMaterial;
            if (f == null || f.sharedMesh == null || m == null || m.renderQueue > 2500 || m.IsKeywordEnabled("_EMISSION")) continue;
            if (r.name.Contains("Light") || r.name.Contains("Shadow") || r.GetComponent<TMPro.TMP_Text>() != null) continue;
            if (r.GetComponentInParent<GameCore.Inventory.PalletData>() != null || r.GetComponentInParent<OutboundPalletBuilder>() != null || r.GetComponentInParent<EmployeeIdentity>() != null) continue;
            _parts.Add((r, f.sharedMesh));
        }
    }

    private void OnDestroy() { if (_dirt != null) Destroy(_dirt); }

    private void LateUpdate()
    {
        if (_condition == null) _condition = GetComponent<MachineCondition>();
        if (_condition == null || !AccidentService.Active) return;
        float worn = MaintenanceRules.Grime(_condition.Damage, _condition.State != MachineState.InBay && MaintenanceRules.PmDue(MaintenanceService.PmDays, _condition.LastPm, GameWeek.NowMinute));
        if (worn <= 0f) return;
        if (_dirt == null)
        {
            var shader = Resources.Load<Shader>("Campaign/Look/Wear");
            if (shader == null) return;
            _dirt = new Material(shader);
        }
        if (!Mathf.Approximately(worn, _shown)) { _shown = worn; _dirt.SetFloat("_Worn", worn); }
        foreach (var (r, mesh) in _parts)
        {
            if (r == null || !r.enabled || r.forceRenderingOff || !r.gameObject.activeInHierarchy || r.sharedMaterial == null || r.sharedMaterial.renderQueue > 2500) continue;
            var how = new RenderParams(_dirt) { worldBounds = r.bounds, layer = r.gameObject.layer, shadowCastingMode = ShadowCastingMode.Off, receiveShadows = true };
            for (int i = 0; i < mesh.subMeshCount; i++) Graphics.RenderMesh(how, mesh, i, r.localToWorldMatrix);
        }
    }
}
