using System.Collections.Generic;
using GameCore.Inventory;
using UnityEngine;

/// <summary>
/// Stretch film on a pallet (2026-12-24). Like <see cref="RotFx"/> it FOLLOWS the pallet from outside its hierarchy: stacking and the
/// overlap check measure every mesh under a pallet. Which pallets wear it is worked out every second, not saved:
/// stock is wrapped until it goes into a pick slot; a picked pallet once its selector has walked round it (<see cref="OutboundPalletBuilder.Wrapped"/>).
/// </summary>
public class PalletWrap : MonoBehaviour
{
    private const int BuildsPerSweep = 12;   // a full warehouse is wrapped over a few seconds after a load, not in one frame

    private static readonly Dictionary<GameObject, PalletWrap> s_all = new();
    private static readonly HashSet<string> s_cut = new();   // PalletIds whose film was cut off this session
    private static Material s_film;
    private static Transform s_root;

    private static readonly int Grow = Shader.PropertyToID("_Grow"), Start_ = Shader.PropertyToID("_Start"), Dir = Shader.PropertyToID("_Dir"),
                                Open = Shader.PropertyToID("_Open"), CutAt = Shader.PropertyToID("_CutAt");

    private Transform _pallet;
    private MeshRenderer _renderer;
    private Mesh _mesh;
    private Material _own;       // only while the film is going on or coming off
    private float _open = -1f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { s_all.Clear(); s_cut.Clear(); s_film = null; s_root = null; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        var go = new GameObject("PalletWrapSweep");
        DontDestroyOnLoad(go);
        go.AddComponent<PalletWrapSweep>();
    }

    public static bool Has(GameObject pallet) => pallet != null && s_all.TryGetValue(pallet, out var w) && w != null && w._open < 0f;

    /// <summary>Film on this pallet. Null when there is nothing on it to wrap.</summary>
    public static PalletWrap Put(GameObject pallet)
    {
        if (pallet == null) return null;
        if (s_all.TryGetValue(pallet, out var old) && old != null) return old;
        var mesh = WrapShape.Build(Boxes(pallet));
        if (mesh == null || Film() == null) return null;
        if (s_root == null) s_root = new GameObject("PalletWraps").transform;
        var go = new GameObject("Wrap");
        go.transform.SetParent(s_root, false);
        var w = go.AddComponent<PalletWrap>();
        w._pallet = pallet.transform; w._mesh = mesh;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        w._renderer = go.AddComponent<MeshRenderer>();
        w._renderer.sharedMaterial = Film();
        w._renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        s_all[pallet] = w;
        w.LateUpdate();
        return w;
    }

    public static void Remove(GameObject pallet)
    {
        if (pallet != null && s_all.TryGetValue(pallet, out var w) && w != null) Destroy(w.gameObject);
        if (pallet != null) s_all.Remove(pallet);
    }

    /// <summary>The film has gone on this far: 0 = none, 1 = one lap, 2 = done.</summary>
    public void SetGrow(float laps, float startTurn, float direction)
    {
        if (laps >= 2f) { _renderer.sharedMaterial = Film(); if (_own != null) Destroy(_own); _own = null; return; }
        Own().SetFloat(Grow, laps); _own.SetFloat(Start_, startTurn); _own.SetFloat(Dir, direction);
    }

    /// <summary>Cut open on the side nearest <paramref name="from"/>: it falls away and is gone for good.</summary>
    public static void Cut(GameObject pallet, Vector3 from)
    {
        NoteCut(pallet);
        if (pallet == null || !s_all.TryGetValue(pallet, out var w) || w == null) return;
        w.Own().SetFloat(CutAt, WrapShape.Turn(pallet.transform.InverseTransformPoint(from)));
        w._open = 0f;
    }

    /// <summary>No film on this one any more, without the show.</summary>
    public static void NoteCut(GameObject pallet)
    {
        var link = pallet != null ? pallet.GetComponent<PalletMasterLink>() : null;
        if (link != null && !string.IsNullOrEmpty(link.PalletId)) s_cut.Add(link.PalletId);
    }

    private Material Own()
    {
        if (_own == null) { _own = new Material(Film()); _renderer.sharedMaterial = _own; }
        return _own;
    }

    private void LateUpdate()
    {
        if (_pallet == null) { Destroy(gameObject); return; }
        transform.SetPositionAndRotation(_pallet.position, _pallet.rotation);
        _renderer.enabled = _pallet.gameObject.activeInHierarchy;
        if (_open < 0f) return;
        _open += Time.deltaTime / 0.45f;
        _own.SetFloat(Open, Mathf.Clamp01(_open * _open));
        if (_open >= 1f) Destroy(gameObject);
    }

    private void OnDestroy()
    {
        if (!ReferenceEquals(_pallet, null) && _pallet != null && s_all.TryGetValue(_pallet.gameObject, out var w) && ReferenceEquals(w, this)) s_all.Remove(_pallet.gameObject);
        if (_mesh != null) Destroy(_mesh);
        if (_own != null) Destroy(_own);
    }

    // ── who wears it ──────────────────────────────────────────────────────────────────────────────────────

    /// <summary>Checks every pallet in the building and on docked trailers.</summary>
    internal static void Sweep()
    {
        int left = BuildsPerSweep;
        var faces = new HashSet<string>();
        foreach (var d in LocationRegistry.PickLocations) if (d != null && !string.IsNullOrEmpty(d.PalletId)) faces.Add(d.PalletId);

        foreach (var link in SceneRegistry<PalletMasterLink>.Active())
        {
            var go = link.gameObject;
            if (go.GetComponent<OutboundPalletBuilder>() != null) continue;
            var pd = go.GetComponent<PalletData>();
            bool face = faces.Contains(link.PalletId) ||
                        (pd != null && !string.IsNullOrEmpty(pd.LocationName) && LocationRegistry.TryGet(pd.LocationName, out var at) && at.Type == LocationType.Pick);
            Want(go, !face && !s_cut.Contains(link.PalletId ?? ""), ref left);
        }
        foreach (var p in SceneRegistry<OutboundPalletBuilder>.Active())
        {
            // Older saves and pallets staged by hand: whatever already stands in a lane or a trailer has been wrapped.
            if (!p.Wrapped && !p.Unwrapped && p.TotalCases > 0 &&
                (p.CaseSkus.Count == 0 || p.IsOnFloor || p.GetComponentInParent<TruckController>() != null)) p.Wrapped = true;
            if (p.Wrapping) continue;
            // The selector was called away halfway round: the film they did put on is finished off.
            if (s_all.TryGetValue(p.gameObject, out var half) && half != null && half._own != null && half._open < 0f) { half.SetGrow(2f, 0f, 1f); p.Wrapped = true; }
            Want(p.gameObject, p.Wrapped && p.TotalCases > 0, ref left);
        }
        foreach (var truck in TruckController.ActiveTrucks())
        {
            if (truck.DockedAt == null || truck.LoadContainer is not { } load) continue;
            foreach (Transform t in load) if (t.GetComponent<PalletMasterLink>() == null && t.GetComponent<OutboundPalletBuilder>() == null) Want(t.gameObject, true, ref left);
        }
    }

    private static void Want(GameObject pallet, bool film, ref int left)
    {
        bool has = s_all.TryGetValue(pallet, out var w) && w != null;
        if (has && !film && w._open < 0f) Remove(pallet);
        else if (!has && film && left > 0 && pallet.transform.Find("PalletLoad") is { childCount: > 0 }) { left--; Put(pallet); }
    }

    // ── material and shape ────────────────────────────────────────────────────────────────────────────────

    private static List<WrapShape.Box> Boxes(GameObject pallet)
    {
        var boxes = new List<WrapShape.Box>();
        var load = pallet.transform.Find("PalletLoad");
        if (load == null || load.childCount == 0) return boxes;
        var toLocal = Matrix4x4.TRS(pallet.transform.position, pallet.transform.rotation, Vector3.one).inverse;   // the film follows position and rotation only
        foreach (var mf in load.GetComponentsInChildren<MeshFilter>(false))
            if (mf.sharedMesh != null) boxes.Add(Corners(toLocal * mf.transform.localToWorldMatrix, mf.sharedMesh.bounds));
        if (boxes.Count == 0) return boxes;
        boxes.Add(Corners(Matrix4x4.identity, new Bounds(new Vector3(0f, 0.0825f, 0f), new Vector3(1.2192f, 0.165f, 1.016f))));   // the wood
        return boxes;
    }

    private static WrapShape.Box Corners(Matrix4x4 m, Bounds b)
    {
        var c = new Vector3[8];
        for (int i = 0; i < 8; i++)
            c[i] = m.MultiplyPoint3x4(b.center + Vector3.Scale(b.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, ((i & 4) >> 1) - 1)));
        return new WrapShape.Box(c);
    }

    private static Material Film()
    {
        if (s_film != null) return s_film;
        var shader = Resources.Load<Shader>("Wrap/PalletWrap");
        if (shader == null) { ThrottledLog.Warn("pallet-wrap", "[PalletWrap] Resources/Wrap/PalletWrap.shader is missing - pallets stay unwrapped.", 600f); return null; }
        s_film = new Material(shader) { name = "PalletWrap" };
        s_film.SetTexture("_Film", FilmTexture());
        return s_film;
    }

    /// <summary>Pulled plastic: long near-vertical creases (R, a bump) and sideways stretch streaks (G). Tiles both ways.</summary>
    private static Texture2D FilmTexture()
    {
        const int n = 256;
        var rng = new System.Random(7);
        var px = new Color[n * n];
        float[] bump = new float[n * n], streak = new float[n * n];
        void Stroke(float[] into, float len, float wide, float tilt, float power)
        {
            float x0 = rng.Next(n), y0 = rng.Next(n);
            for (float s = 0; s < len; s += 0.7f)
            {
                float fade = Mathf.Sin(Mathf.PI * s / len) * power;
                float cx = x0 + s * Mathf.Cos(tilt) + Mathf.Sin(s * 0.05f + x0) * 2f, cy = y0 + s * Mathf.Sin(tilt);
                for (int o = -3; o <= 3; o++)
                {
                    float g = Mathf.Exp(-o * o / (wide * wide)) * fade * 0.5f;
                    int px_ = (int)Mathf.Repeat(cx - o * Mathf.Sin(tilt), n), py = (int)Mathf.Repeat(cy + o * Mathf.Cos(tilt), n);
                    into[py * n + px_] += g;
                }
            }
        }
        float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        for (int i = 0; i < 90; i++) Stroke(bump, R(40f, 170f), R(1.2f, 2.6f), R(0.9f, 2.2f), R(-0.5f, 0.5f));
        for (int i = 0; i < 120; i++) Stroke(streak, R(60f, 240f), R(0.8f, 2.2f), R(-0.16f, 0.16f), R(0.15f, 0.6f));
        for (int i = 0; i < px.Length; i++) px[i] = new Color(Mathf.Clamp01(0.5f + bump[i]), Mathf.Clamp01(0.25f + streak[i]), 0f, 1f);
        var t = new Texture2D(n, n, TextureFormat.RGBA32, true, true) { name = "WrapFilm", wrapMode = TextureWrapMode.Repeat, anisoLevel = 4 };
        t.SetPixels(px); t.Apply(true, true);
        return t;
    }
}

/// <summary>Runs <see cref="PalletWrap.Sweep"/> once a second.</summary>
public class PalletWrapSweep : MonoBehaviour
{
    private float _next;
    private void Update()
    {
        if (Time.unscaledTime < _next) return;
        _next = Time.unscaledTime + 1f;
        PalletWrap.Sweep();
    }
}
