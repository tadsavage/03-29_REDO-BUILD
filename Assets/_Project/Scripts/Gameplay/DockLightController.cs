using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// The red/green lamps on a ShippingDoor, inside (INT, for the crew) and outside (EXT, for the driver). Found by name in the children.
/// The lit lamp of a pair burns bright with a soft halo round it, the other is dark glass: the look is set here with a
/// MaterialPropertyBlock, so the shared materials are never changed and every door stays independent.
///
///   no trailer / pulling out : inside RED,   outside GREEN
///   trailer docked           : inside GREEN, outside RED
///   done, door shut          : inside GREEN, outside GREEN  (OK to pull away)
/// </summary>
public class DockLightController : MonoBehaviour
{
    private static readonly Color GreenOn  = new(0.03f, 1.00f, 0.09f);
    private static readonly Color RedOn    = new(1.00f, 0.08f, 0.05f);
    private static readonly Color GreenOff = new(0.02f, 0.09f, 0.04f);
    private static readonly Color RedOff   = new(0.11f, 0.02f, 0.02f);
    private const float Glow = 3f;          // emission strength of a lit lens (HDR)
    private const float HaloSize = 3.2f;    // times the lens' radius

    private Renderer _greenInt, _redInt, _greenExt, _redExt;
    private bool _insideGreen;
    private bool _outsideGreen = true;
    private bool _found;
    private MaterialPropertyBlock _mpb;

    private static Mesh s_quad;
    private static Material s_greenHalo, s_redHalo;

    private void Awake() => Apply();

    /// <summary>false = no trailer (inside red, outside green). true = trailer docked (inside green, outside red).</summary>
    public void SetOccupied(bool occupied) => Set(occupied, !occupied);

    /// <summary>The trailer is still at the door, but the door is shut behind it: green outside as well.</summary>
    public void SetClearToGo() => Set(true, true);

    private void Set(bool insideGreen, bool outsideGreen)
    {
        _insideGreen = insideGreen;
        _outsideGreen = outsideGreen;
        Apply();
    }

    // Can run before Awake (a truck docking right after a load), so everything it needs is made here.
    private void Apply()
    {
        Find();
        Paint(_greenInt, _insideGreen, GreenOn, GreenOff);
        Paint(_redInt, !_insideGreen, RedOn, RedOff);
        Paint(_greenExt, _outsideGreen, GreenOn, GreenOff);
        Paint(_redExt, !_outsideGreen, RedOn, RedOff);
    }

    private void Find()
    {
        if (_found) return;
        _found = true;
        foreach (Transform t in GetComponentsInChildren<Transform>(true))
        {
            if (t.name == "GreenLight-INT" && _greenInt == null) _greenInt = t.GetComponent<Renderer>();
            if (t.name == "RedLight-INT"   && _redInt   == null) _redInt   = t.GetComponent<Renderer>();
            if (t.name == "GreenLight-EXT" && _greenExt == null) _greenExt = t.GetComponent<Renderer>();
            if (t.name == "RedLight-EXT"   && _redExt   == null) _redExt   = t.GetComponent<Renderer>();
        }
        if (_greenInt == null || _redInt == null || _greenExt == null || _redExt == null)
            Debug.LogWarning($"[DockLightController] a lamp is missing on {name}.");
    }

    private void Paint(Renderer r, bool lit, Color on, Color off)
    {
        if (r == null) return;
        _mpb ??= new MaterialPropertyBlock();
        _mpb.SetTexture("_BaseMap", Texture2D.whiteTexture);
        _mpb.SetColor("_BaseColor", lit ? on : off);
        _mpb.SetColor("_EmissionColor", lit ? on * Glow : Color.black);
        r.SetPropertyBlock(_mpb);
    }

    // The halo is drawn, not built: child objects would be measured with the door's outline and painted by the highlighter.
    private void LateUpdate()
    {
        DrawHalo(_insideGreen ? _greenInt : _redInt, _insideGreen);
        DrawHalo(_outsideGreen ? _greenExt : _redExt, _outsideGreen);
    }

    private static void DrawHalo(Renderer lamp, bool green)
    {
        if (lamp == null || !lamp.enabled || lamp.forceRenderingOff || !lamp.gameObject.activeInHierarchy) return;
        var material = green ? HaloMaterial(ref s_greenHalo, GreenOn) : HaloMaterial(ref s_redHalo, RedOn);
        if (material == null) return;

        Bounds b = lamp.bounds;
        float radius = Mathf.Max(b.extents.y, Mathf.Max(b.extents.x, b.extents.z));
        var parameters = new RenderParams(material)
        {
            layer = lamp.gameObject.layer,
            shadowCastingMode = ShadowCastingMode.Off,
            receiveShadows = false,
        };
        Graphics.RenderMesh(parameters, Quad(), 0, Matrix4x4.TRS(b.center, Quaternion.identity, Vector3.one * (radius * HaloSize)));
    }

    private static Material HaloMaterial(ref Material material, Color color)
    {
        if (material != null) return material;
        var shader = Resources.Load<Shader>("Dock/LampGlow");
        if (shader == null) return null;
        material = new Material(shader) { hideFlags = HideFlags.DontSave };
        material.SetColor("_Color", color * 0.9f);
        return material;
    }

    private static Mesh Quad()
    {
        if (s_quad != null) return s_quad;
        s_quad = new Mesh { name = "LampHalo", hideFlags = HideFlags.DontSave };
        s_quad.vertices = new[] { new Vector3(-1, -1), new Vector3(1, -1), new Vector3(1, 1), new Vector3(-1, 1) };
        s_quad.triangles = new[] { 0, 2, 1, 0, 3, 2 };
        s_quad.bounds = new Bounds(Vector3.zero, Vector3.one * 3f);
        return s_quad;
    }
}
