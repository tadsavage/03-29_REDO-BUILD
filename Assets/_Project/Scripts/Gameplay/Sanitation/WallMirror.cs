using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using WoWControls;

/// <summary>A mirror that really reflects (2026-12-29). A sheet over the glass shows what a second camera sees from the mirrored eye, looking
/// through exactly that rectangle. Put it on a flat upright glass with <see cref="Attach"/>; <see cref="MirrorEyes"/> does the rest.</summary>
public class WallMirror : MonoBehaviour
{
    public static readonly List<WallMirror> All = new();
    Renderer _glass;
    string _glassMaterial;

    public MeshRenderer Sheet { get; private set; }
    public float Width { get; private set; }
    public float Height { get; private set; }
    public bool Dingy { get; private set; }
    /// <summary>The glass is drawn as itself: not switched off, not a build ghost, not on a floor out of view.</summary>
    public bool Shown => _glass != null && _glass.enabled && !_glass.forceRenderingOff && _glass.gameObject.activeInHierarchy
                         && _glass.sharedMaterial != null && _glass.sharedMaterial.name == _glassMaterial;

    /// <param name="front">The way the mirror looks, level.</param>
    public static void Attach(Transform glass, Vector3 front)
    {
        if (glass == null || !glass.TryGetComponent(out Renderer r) || !glass.TryGetComponent(out MeshFilter f) || f.sharedMesh == null) return;
        front = Vector3.ProjectOnPlane(front, Vector3.up).normalized;
        Vector3 right = Vector3.Cross(Vector3.up, front);   // the right hand side of the camera behind the glass
        Bounds b = f.sharedMesh.bounds;
        float width = 0f, height = 0f, depth = 0f;
        for (int i = 0; i < 8; i++)
        {
            var corner = glass.TransformPoint(b.center + Vector3.Scale(b.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1))) - glass.TransformPoint(b.center);
            width = Mathf.Max(width, 2f * Mathf.Abs(Vector3.Dot(corner, right)));
            height = Mathf.Max(height, 2f * Mathf.Abs(corner.y));
            depth = Mathf.Max(depth, Mathf.Abs(Vector3.Dot(corner, front)));
        }

        var go = new GameObject("MirrorSheet", typeof(MeshFilter), typeof(MeshRenderer)) { layer = 2 };   // 2 = not solid on foot
        go.transform.SetPositionAndRotation(glass.TransformPoint(b.center) + front * (depth + 0.002f), Quaternion.LookRotation(front));
        go.transform.SetParent(glass.parent, true);
        float x = width / 2f, y = height / 2f;
        var mesh = new Mesh { name = "MirrorSheet", hideFlags = HideFlags.DontSave };
        mesh.vertices = new[] { new Vector3(-x, -y, 0f), new Vector3(x, -y, 0f), new Vector3(x, y, 0f), new Vector3(-x, y, 0f) };
        mesh.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) };
        mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
        mesh.RecalculateBounds();
        go.GetComponent<MeshFilter>().sharedMesh = mesh;

        var m = go.AddComponent<WallMirror>();
        m._glass = r;
        m._glassMaterial = r.sharedMaterial != null ? r.sharedMaterial.name : "";
        m.Dingy = m._glassMaterial.Contains("Dingy");
        m.Width = width; m.Height = height;
        m.Sheet = go.GetComponent<MeshRenderer>();
        m.Sheet.shadowCastingMode = ShadowCastingMode.Off;
        m.Sheet.enabled = false;
        All.Add(m);
        MirrorLamp.Attach(m);
        MirrorEyes.Ensure();
    }

    void OnDestroy()
    {
        All.Remove(this);
        if (TryGetComponent(out MeshFilter f)) Destroy(f.sharedMesh);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Reset() => All.Clear();
}

/// <summary>The cameras behind the mirrors: the few nearest ones in view get a picture, the others stay plain glass.
/// Runs after whatever moves the game camera.</summary>
[DefaultExecutionOrder(1000)]
public class MirrorEyes : MonoBehaviour
{
    const float Reach = 16f, Depth = 40f;
    const int MinPixels = 12;

    class Eye { public Camera Camera; public RenderTexture Picture; public Material Material; }

    static MirrorEyes _instance;
    static readonly HashSet<Camera> Cameras = new();
    readonly List<Eye> _eyes = new();
    readonly List<(float distance, WallMirror mirror, int pixels)> _seen = new();
    readonly Plane[] _planes = new Plane[6];
    Renderer[] _unhidden;

    /// <summary>One of the mirrors' own cameras (they draw the world as it is, not as a preview).</summary>
    public static bool IsEye(Camera c) => Cameras.Contains(c);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Reset() { _instance = null; Cameras.Clear(); }

    public static void Ensure()
    {
        if (_instance != null || !Application.isPlaying) return;
        var go = new GameObject("MirrorEyes");
        DontDestroyOnLoad(go);
        _instance = go.AddComponent<MirrorEyes>();
    }

    void OnEnable()
    {
        RenderPipelineManager.beginCameraRendering += Before;
        RenderPipelineManager.endCameraRendering += After;
    }

    void OnDisable()
    {
        RenderPipelineManager.beginCameraRendering -= Before;
        RenderPipelineManager.endCameraRendering -= After;
    }

    void OnDestroy()
    {
        foreach (var e in _eyes)
        {
            if (e.Picture != null) { e.Picture.Release(); Destroy(e.Picture); }
            Destroy(e.Material);
            if (e.Camera != null) { Cameras.Remove(e.Camera); Destroy(e.Camera.gameObject); }
        }
    }

    void LateUpdate()
    {
        var main = Camera.main;
        var pipeline = UniversalRenderPipeline.asset;
        bool toaster = pipeline != null && pipeline.name.Contains("Toaster");
        int most = toaster ? 1 : 3, largest = toaster ? 256 : 768;

        _seen.Clear();
        if (main != null)
        {
            GeometryUtility.CalculateFrustumPlanes(main, _planes);
            Vector3 eye = main.transform.position;
            float perMetre = main.pixelHeight / (2f * Mathf.Tan(main.fieldOfView * 0.5f * Mathf.Deg2Rad));
            foreach (var m in WallMirror.All)
            {
                m.Sheet.enabled = false;
                if (!m.Shown) continue;
                Vector3 to = eye - m.transform.position;
                float distance = to.magnitude;
                if (distance > Reach || Vector3.Dot(to, m.transform.forward) < 0.05f) continue;
                var bounds = new Bounds(m.transform.position, new Vector3(m.Width, m.Height, m.Width));
                if (!GeometryUtility.TestPlanesAABB(_planes, bounds)) continue;
                int pixels = (int)(m.Height * perMetre / Mathf.Max(0.1f, distance));
                if (pixels >= MinPixels) _seen.Add((distance, m, pixels));
            }
            _seen.Sort((a, b) => a.distance.CompareTo(b.distance));
        }

        int used = Mathf.Min(most, _seen.Count);
        while (_eyes.Count < used) _eyes.Add(NewEye(_eyes.Count));
        for (int i = 0; i < _eyes.Count; i++)
        {
            _eyes[i].Camera.enabled = i < used;
            if (i < used) Aim(_eyes[i], main, _seen[i].mirror, Mathf.Min(largest, Mathf.NextPowerOfTwo(Mathf.Max(64, _seen[i].pixels))), !toaster);
        }
    }

    Eye NewEye(int i)
    {
        var go = new GameObject("MirrorEye" + i);
        go.transform.SetParent(transform, false);
        var camera = go.AddComponent<Camera>();
        camera.enabled = false;
        Cameras.Add(camera);
        return new Eye { Camera = camera, Material = new Material(Resources.Load<Shader>("Bathrooms/Mirror")) { hideFlags = HideFlags.DontSave } };
    }

    static void Aim(Eye e, Camera main, WallMirror m, int height, bool shadows)
    {
        int width = Mathf.Max(32, Mathf.RoundToInt(height * m.Width / m.Height));
        if (e.Picture == null || e.Picture.width != width || e.Picture.height != height)
        {
            if (e.Picture != null) { e.Camera.targetTexture = null; e.Picture.Release(); Destroy(e.Picture); }
            e.Picture = new RenderTexture(width, height, 24, RenderTextureFormat.DefaultHDR) { name = "MirrorPicture", wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
        }

        Transform t = m.transform;
        Vector3 n = t.forward, eye = main.transform.position;
        float away = Vector3.Dot(eye - t.position, n);
        Vector3 behind = eye - 2f * away * n;
        var c = e.Camera;
        c.transform.SetPositionAndRotation(behind, Quaternion.LookRotation(n));
        c.targetTexture = e.Picture;
        c.depth = main.depth - 10f;                 // drawn before the game camera
        c.cullingMask = main.cullingMask;
        c.clearFlags = main.clearFlags;
        c.backgroundColor = main.backgroundColor;
        c.allowMSAA = false;
        c.useOcclusionCulling = false;

        // The window is the mirror itself; nothing nearer than the glass (the wall, the frame) is drawn.
        Vector3 centre = t.position - behind;
        float x = Vector3.Dot(centre, t.right), y = Vector3.Dot(centre, t.up);
        float near = away + 0.02f, scale = near / away;
        c.nearClipPlane = near;
        c.farClipPlane = near + Depth;
        c.projectionMatrix = Matrix4x4.Frustum((x - m.Width / 2f) * scale, (x + m.Width / 2f) * scale,
                                               (y - m.Height / 2f) * scale, (y + m.Height / 2f) * scale, near, near + Depth);

        var data = c.GetUniversalAdditionalCameraData();
        data.renderPostProcessing = false;          // the game camera does that once, over everything
        data.renderShadows = shadows;

        e.Material.mainTexture = e.Picture;
        e.Material.SetColor("_Tint", m.Dingy ? new Color(0.62f, 0.66f, 0.54f) : new Color(0.90f, 0.95f, 0.97f));
        e.Material.SetFloat("_Grime", m.Dingy ? 1f : 0f);
        e.Material.SetFloat("_Undo", Squares() ? 0.5f : 1f);
        m.Sheet.sharedMaterial = e.Material;
        m.Sheet.enabled = true;
    }

    /// <summary>The cavity pass of Good and Ultra multiplies the picture by itself. It runs on the mirror's picture and again over the mirror
    /// on screen, which is nearly black; the shader takes the root first, so once is left.</summary>
    static bool Squares()
    {
        var pipeline = UniversalRenderPipeline.asset;
        if (pipeline == null || pipeline.rendererDataList.Length == 0 || pipeline.rendererDataList[0] == null) return false;
        foreach (var f in pipeline.rendererDataList[0].rendererFeatures)
            if (f is FullScreenPassRendererFeature && f.isActive) return true;
        return false;
    }

    void Before(ScriptableRenderContext _, Camera cam)
    {
        if (!IsEye(cam)) return;
        foreach (var m in WallMirror.All) m.Sheet.forceRenderingOff = true;   // no mirror inside a mirror

        // In first person the boss is not drawn for their own eyes, but the mirror sees them.
        var main = Camera.main;
        _unhidden = main != null && main.TryGetComponent(out WoWCameraController view) ? view.HiddenBody : null;
        if (_unhidden != null) foreach (var r in _unhidden) if (r != null) r.forceRenderingOff = false;
    }

    void After(ScriptableRenderContext _, Camera cam)
    {
        if (!IsEye(cam)) return;
        foreach (var m in WallMirror.All) m.Sheet.forceRenderingOff = false;
        if (_unhidden != null) foreach (var r in _unhidden) if (r != null) r.forceRenderingOff = true;
        _unhidden = null;
    }
}
