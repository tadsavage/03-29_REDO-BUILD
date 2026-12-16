using GameCore.Economy;
using UnityEngine;

/// <summary>
/// Runtime side of the Synty neighborhood that surrounds the warehouse lot (built by
/// Tools > Neighborhood > Build, see NeighborhoodBuilder).
///
/// - Sky: the Synty sky dome (SM_Gen_Env_Skydome_01 + Generic_SimpleSky). Its texture is a strip running
///   night | dawn | noon | dusk | night across U and the dome samples U = 0.5, so the time of day is the
///   texture's X offset (0 = noon, -0.25 = sunrise, +0.25 = sunset, 0.5 = midnight). The offset follows the
///   sun's height (DayNightCycle swings it), so the sky stays noon while DayNightCycle.lockToMidday is on and
///   cycles with the clock when it is off. The dome follows the camera and is unaffected by fog.
/// - Haze: fog colour = the sky's horizon colour at the current time (sampled from the texture at build time),
///   so distant streets fade into the sky instead of into the old dark teal. Density is overridden while this
///   runs (0 = keep the graphics preset's 0.006, which hides most of the town).
/// - Street lights: every lamp has an emissive bulb (one merged mesh). At night the bulbs glow and the lamps
///   nearest the camera get a real spot light from a small pool. forceLightsOn previews the night lamps.
/// - Clouds drift slowly around the warehouse.
/// Nothing here has colliders and the whole neighborhood sits on the "Scenery" layer, which the NavMesh surfaces
/// exclude, so it never touches pathing, placement or clicks.
/// </summary>
[DefaultExecutionOrder(50)]
public class NeighborhoodSky : MonoBehaviour
{
    [Header("Sky dome")]
    [SerializeField] private Renderer skyDome;
    [Tooltip("Horizon colours of the sky texture across U (built by the editor tool).")]
    [SerializeField] private Color[] horizonColors = new Color[0];
    [Tooltip("Main camera far clip. The game ships with 500; the dome is ~510 m out.")]
    [SerializeField] private float cameraFarClip = 1200f;

    [Header("Haze (fog)")]
    [SerializeField] private bool matchFogToSky = true;
    [Tooltip("Blend of the sky's horizon colour toward this grey-blue (0 = pure horizon colour).")]
    [Range(0f, 1f)] [SerializeField] private float fogNeutral = 0.35f;
    [SerializeField] private Color fogNeutralColor = new Color(0.66f, 0.74f, 0.80f);
    [SerializeField] private float fogDensity = 0.0028f;

    [Header("Street lights")]
    [SerializeField] private bool forceLightsOn;
    [SerializeField] private Renderer bulbRenderer;
    [SerializeField] private Color bulbColor = new Color(1f, 0.78f, 0.45f);
    [SerializeField] private float bulbEmission = 10f;
    [SerializeField] private int maxRealLights = 48;
    [SerializeField] private float realLightRange = 24f;
    [SerializeField] private float realLightIntensity = 140f;
    [SerializeField] private float realLightMaxDistance = 220f;
    [SerializeField] private Vector3[] lampHeads = new Vector3[0];

    [Header("Clouds")]
    [SerializeField] private Transform clouds;
    [Tooltip("Degrees per real second.")]
    [SerializeField] private float cloudDrift = 0.25f;

    private Camera _cam;
    private Light _sun;
    private SimulationTimeService _time;
    private Material _skyMat;
    private Material _bulbMat;
    private Light[] _pool = new Light[0];
    private float _nextAssign;
    private float _night;      // 0 = day, 1 = night
    private bool _lit;
    private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
    private const string SkyTex = "_Albedo_Map";

    /// <summary>Editor builder entry.</summary>
    public void Configure(Renderer dome, Color[] horizon, Renderer bulbs, Vector3[] heads, Transform cloudRoot)
    {
        skyDome = dome;
        horizonColors = horizon ?? new Color[0];
        bulbRenderer = bulbs;
        lampHeads = heads ?? new Vector3[0];
        clouds = cloudRoot;
    }

    // ── Merged-mesh safety net (2026-12-15) ────────────────────────────────────────────────────────────────
    // Tools > Neighborhood > Merge + Atlas replaces the separate pieces (Buildings, Trees, Props, StreetLights,
    // Ground) with "Neighborhood_Merged" and switches the pieces off. The merged meshes are generated per PC and are
    // NOT in git (over GitHub's 100 MB limit), so a PC without them loads a scene whose merged pieces draw nothing:
    // the whole town vanished on 2026-12-15 after the scene was saved on a PC that had not run the merge. When any
    // merged piece has no mesh, switch the originals back on and hide the merged object. Slower, but never empty.
    static readonly string[] MergedGroups = { "Buildings", "Trees", "Props", "StreetLights", "Ground" };

    private void Awake()
    {
        var merged = transform.Find("Neighborhood_Merged");
        if (merged == null || !merged.gameObject.activeSelf) return;
        bool broken = false;
        foreach (var mf in merged.GetComponentsInChildren<MeshFilter>(true))
            if (mf.sharedMesh == null) { broken = true; break; }
        if (!broken) return;
        foreach (var g in MergedGroups)
        {
            var t = transform.Find(g);
            if (t != null) t.gameObject.SetActive(true);
        }
        merged.gameObject.SetActive(false);
        Debug.LogWarning("[Neighborhood] The merged neighborhood meshes are missing on this PC (they are not in git) - showing the original " +
                         "buildings, trees and props instead. Run Tools > Neighborhood > Merge + Atlas (apply) and save the scene for the faster version.");
    }

    private void Start()
    {
        _cam = Camera.main;
        var ctx = FindAnyObjectByType<GameContext>();
        if (ctx != null) _time = ctx.TimeService;
        _sun = RenderSettings.sun;
        if (_sun == null)
            foreach (var l in FindObjectsByType<Light>())
                if (l.type == LightType.Directional && (_sun == null || l.intensity > _sun.intensity)) _sun = l;

        if (_cam != null && _cam.farClipPlane < cameraFarClip) _cam.farClipPlane = cameraFarClip;

        if (skyDome != null)
        {
            _skyMat = new Material(skyDome.sharedMaterial) { name = "Neighborhood Sky (runtime)" };
            skyDome.sharedMaterial = _skyMat;
        }
        if (bulbRenderer != null)
        {
            _bulbMat = new Material(bulbRenderer.sharedMaterial) { name = "Neighborhood Bulb (runtime)" };
            _bulbMat.EnableKeyword("_EMISSION");
            bulbRenderer.sharedMaterial = _bulbMat;
        }

        int n = Mathf.Min(maxRealLights, lampHeads.Length);
        _pool = new Light[n];
        for (int i = 0; i < n; i++)
        {
            var go = new GameObject("StreetLight " + i);
            go.transform.SetParent(transform, false);
            go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            var l = go.AddComponent<Light>();
            l.type = LightType.Spot;
            l.spotAngle = 125f;
            l.innerSpotAngle = 50f;
            l.range = realLightRange;
            l.intensity = realLightIntensity;
            l.color = bulbColor;
            l.shadows = LightShadows.None;
            l.enabled = false;
            _pool[i] = l;
        }
        Apply(true);
    }

    private void LateUpdate() => Apply(false);

    private void Apply(bool force)
    {
        // Sun height: +90 overhead, 0 on the horizon, negative below it. Morning vs evening from the game clock.
        float elevation = 90f;
        if (_sun != null) elevation = Mathf.Asin(Mathf.Clamp(-_sun.transform.forward.y, -1f, 1f)) * Mathf.Rad2Deg;
        bool morning = _time == null || _time.Hour < 13;
        float offset = (90f - elevation) / 360f * (morning ? -1f : 1f);   // 0 noon, -+0.25 horizon, +-0.5 midnight

        _night = forceLightsOn ? 1f : Mathf.InverseLerp(4f, -8f, elevation);

        if (_skyMat != null) _skyMat.SetTextureOffset(SkyTex, new Vector2(offset, 0f));
        if (skyDome != null && _cam != null)
        {
            var p = _cam.transform.position;
            skyDome.transform.position = new Vector3(p.x, -20f, p.z);
        }

        if (matchFogToSky && horizonColors.Length > 0)
        {
            float u = Mathf.Repeat(0.5f + offset, 1f) * horizonColors.Length;
            int a = Mathf.FloorToInt(u) % horizonColors.Length, b = (a + 1) % horizonColors.Length;
            var horizon = Color.Lerp(horizonColors[a], horizonColors[b], u - Mathf.Floor(u));
            float dayish = 1f - Mathf.InverseLerp(0f, -12f, elevation);
            var fog = Color.Lerp(horizon, fogNeutralColor * Mathf.Lerp(0.08f, 1f, dayish), fogNeutral);
            RenderSettings.fogColor = fog;
            if (_cam != null) _cam.backgroundColor = fog;
            if (fogDensity > 0f && RenderSettings.fog) RenderSettings.fogDensity = fogDensity;
        }

        bool lit = _night > 0.5f;
        if (_bulbMat != null && (force || lit != _lit || lit))
            _bulbMat.SetColor(EmissionId, lit ? bulbColor * bulbEmission * Mathf.InverseLerp(0.5f, 1f, _night) : Color.black);
        _lit = lit;

        if (clouds != null && cloudDrift != 0f)
            clouds.Rotate(0f, cloudDrift * Time.unscaledDeltaTime, 0f, Space.World);

        if (force || Time.unscaledTime >= _nextAssign)
        {
            _nextAssign = Time.unscaledTime + 0.5f;
            AssignLights(lit);
        }
    }

    // Gives the pool's lights to the lamps nearest the camera.
    private void AssignLights(bool lit)
    {
        if (_pool.Length == 0) return;
        if (!lit || _cam == null)
        {
            foreach (var l in _pool) if (l.enabled) l.enabled = false;
            return;
        }

        Vector3 c = _cam.transform.position;
        float maxSq = realLightMaxDistance * realLightMaxDistance;
        int count = 0;
        var picked = new int[_pool.Length];
        var dist = new float[_pool.Length];
        for (int i = 0; i < lampHeads.Length; i++)
        {
            float dx = lampHeads[i].x - c.x, dz = lampHeads[i].z - c.z;
            float d = dx * dx + dz * dz;
            if (d > maxSq) continue;
            if (count < _pool.Length) { picked[count] = i; dist[count] = d; count++; continue; }
            int worst = 0;
            for (int k = 1; k < count; k++) if (dist[k] > dist[worst]) worst = k;
            if (d < dist[worst]) { picked[worst] = i; dist[worst] = d; }
        }
        for (int k = 0; k < _pool.Length; k++)
        {
            var l = _pool[k];
            if (k < count)
            {
                l.transform.position = lampHeads[picked[k]] + Vector3.down * 0.3f;
                if (!l.enabled) l.enabled = true;
            }
            else if (l.enabled) l.enabled = false;
        }
    }
}
