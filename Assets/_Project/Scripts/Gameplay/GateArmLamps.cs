using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// The two red lamps on a gate arm, flashing turn about like a European level crossing: one lit, the other dark glass.
/// Sits on the "Arm_Lights" mesh (both lenses in one mesh). At runtime the mesh is split into one part per lamp, and the
/// back lenses are pushed out of the grey rim they were buried in, so both sides of the arm show the same thing.
/// </summary>
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class GateArmLamps : MonoBehaviour
{
    private const float LampSeconds = 0.6f;   // how long each lamp stays lit
    private const float FadeSeconds = 0.08f;  // the change from one to the other
    private const float Glow = 9f;           // emission of a lit lamp (HDR)
    private const float HaloSize = 3.2f;      // times the lens' radius

    // In the mesh's own space: the lens faces are at z 0.004 and 0.091, the rim round them from -0.009 to 0.078.
    private const float BackFace = -0.022f;

    private static readonly Color On = new(1f, 0.008f, 0.004f);
    private static readonly Color Off = new(0.11f, 0.02f, 0.02f);

    private MeshRenderer _renderer;
    private MaterialPropertyBlock _mpb;
    private readonly System.Collections.Generic.List<Material> _materials = new();
    private Mesh _mesh;
    private readonly Vector3[] _centre = new Vector3[2];
    private float _radius;

    private static Mesh s_quad;
    private static readonly Material[] s_halo = new Material[2];

    private void OnEnable() => Build();

    private void Build()
    {
        if (_mesh != null) return;
        _renderer = GetComponent<MeshRenderer>();
        var filter = GetComponent<MeshFilter>();
        var source = filter.sharedMesh;
        if (source == null || !source.isReadable) { enabled = false; return; }

        var vertices = source.vertices;
        var triangles = source.triangles;
        float middle = source.bounds.center.x;
        float back = source.bounds.min.z;
        for (int i = 0; i < vertices.Length; i++)
            if (vertices[i].z < back + 0.001f) vertices[i].z = BackFace;

        var parts = new[] { new System.Collections.Generic.List<int>(), new System.Collections.Generic.List<int>() };
        var bounds = new Bounds[2];
        var any = new bool[2];
        for (int t = 0; t < triangles.Length; t += 3)
        {
            int lamp = vertices[triangles[t]].x < middle ? 0 : 1;
            for (int k = 0; k < 3; k++)
            {
                int index = triangles[t + k];
                parts[lamp].Add(index);
                if (!any[lamp]) { bounds[lamp] = new Bounds(vertices[index], Vector3.zero); any[lamp] = true; }
                else bounds[lamp].Encapsulate(vertices[index]);
            }
        }

        _mesh = Instantiate(source);
        _mesh.name = source.name + " (two lamps)";
        _mesh.hideFlags = HideFlags.DontSave;
        _mesh.vertices = vertices;
        _mesh.subMeshCount = 2;
        _mesh.SetTriangles(parts[0], 0);
        _mesh.SetTriangles(parts[1], 1);
        _mesh.RecalculateBounds();
        filter.sharedMesh = _mesh;

        _centre[0] = bounds[0].center;
        _centre[1] = bounds[1].center;
        _radius = Mathf.Max(bounds[0].extents.x, bounds[0].extents.y);
    }

    // Unscaled: the lamps keep flashing while the game is paused and do not race at 10x.
    private void LateUpdate()
    {
        if (_mesh == null || !Ready()) return;
        float first = Brightness(Time.unscaledTime);
        Paint(0, first);
        Paint(1, 1f - first);
    }

    // One material slot per lamp. The placement highlighter puts its own materials on (leave the lamps to it then)
    // and afterwards restores the single material it saw before the split, which would hide the second lamp.
    private bool Ready()
    {
        _renderer.GetSharedMaterials(_materials);
        var material = _materials.Count > 0 ? _materials[0] : null;
        if (material == null) return false;
        if (material.name.Contains("Placement-") || material.name.Contains("Ghost"))
        {
            _renderer.SetPropertyBlock(null, 0);
            _renderer.SetPropertyBlock(null, 1);
            return false;
        }
        if (_materials.Count != 2) _renderer.sharedMaterials = new[] { material, material };
        return true;
    }

    /// <summary>How lit the first lamp is at this moment (0 to 1); the second has the rest.</summary>
    private static float Brightness(float seconds)
    {
        float t = Mathf.Repeat(seconds, LampSeconds * 2f);
        float rise = Mathf.Clamp01(t / FadeSeconds);
        float fall = Mathf.Clamp01((t - LampSeconds) / FadeSeconds);
        return rise - fall;
    }

    private void Paint(int lamp, float lit)
    {
        _mpb ??= new MaterialPropertyBlock();
        _mpb.SetTexture("_BaseMap", Texture2D.whiteTexture);
        _mpb.SetColor("_BaseColor", Color.Lerp(Off, On, lit));
        _mpb.SetColor("_EmissionColor", On * (Glow * lit));
        _renderer.SetPropertyBlock(_mpb, lamp);

        if (lit > 0.01f) DrawHalo(lamp, lit);
    }

    // The same drawn halo as the dock lamps: no child objects, so outlines and highlights do not see it.
    private void DrawHalo(int lamp, float lit)
    {
        if (!_renderer.enabled || _renderer.forceRenderingOff) return;
        var material = HaloMaterial(lamp);
        if (material == null) return;
        material.SetColor("_Color", On * (0.9f * lit));

        var parameters = new RenderParams(material)
        {
            layer = gameObject.layer,
            shadowCastingMode = ShadowCastingMode.Off,
            receiveShadows = false,
        };
        Vector3 where = transform.TransformPoint(_centre[lamp]);
        Graphics.RenderMesh(parameters, Quad(), 0, Matrix4x4.TRS(where, Quaternion.identity, Vector3.one * (_radius * HaloSize)));
    }

    // One material per lamp position: they fade separately.
    private static Material HaloMaterial(int lamp)
    {
        if (s_halo[lamp] != null) return s_halo[lamp];
        var shader = Resources.Load<Shader>("Dock/LampGlow");
        if (shader == null) return null;
        return s_halo[lamp] = new Material(shader) { hideFlags = HideFlags.DontSave };
    }

    private static Mesh Quad()
    {
        if (s_quad != null) return s_quad;
        s_quad = new Mesh { name = "GateLampHalo", hideFlags = HideFlags.DontSave };
        s_quad.vertices = new[] { new Vector3(-1, -1), new Vector3(1, -1), new Vector3(1, 1), new Vector3(-1, 1) };
        s_quad.triangles = new[] { 0, 2, 1, 0, 3, 2 };
        s_quad.bounds = new Bounds(Vector3.zero, Vector3.one * 3f);
        return s_quad;
    }

    private void OnDestroy()
    {
        if (_mesh != null) Destroy(_mesh);
    }
}
