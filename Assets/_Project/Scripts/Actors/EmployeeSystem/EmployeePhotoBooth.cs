using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Controls the Employee Photo Booth system. Intercepts hiring of employees,
/// instantiates the selected role/gender low-poly model in the photo booth,
/// takes a waist-up studio portrait using a dedicated camera and spotlights,
/// and stores the sprite in memory so all game UIs display it automatically.
/// </summary>
public class EmployeePhotoBooth : MonoBehaviour
{
    public static EmployeePhotoBooth Instance { get; private set; }

    [Header("Studio Prefabs")]
    [SerializeField] private GameObject _workerMalePrefab;
    [SerializeField] private GameObject _workerFemalePrefab;
    [SerializeField] private GameObject _bossPrefab;
    [SerializeField] private GameObject _bossPrefabFemale;
    [SerializeField] private GameObject _securityPrefab;
    [SerializeField] private GameObject _securityPrefabFemale;
    [SerializeField] private GameObject _clerkPrefab;
    [SerializeField] private GameObject _clerkPrefabFemale;
    [SerializeField] private GameObject _exterminatorPrefab;
    [SerializeField] private GameObject _exterminatorPrefabFemale;
    [SerializeField] private GameObject _truckDriverPrefab;
    [SerializeField] private GameObject _truckDriverPrefabFemale;
    [SerializeField] private GameObject _floorWorkerPrefab;
    [SerializeField] private GameObject _floorWorkerPrefabFemale;
    [SerializeField] private GameObject _reporterPrefab;
    [SerializeField] private GameObject _reporterPrefabFemale;
    [SerializeField] private GameObject _largePrefab;
    [SerializeField] private GameObject _largePrefabFemale;

    [Header("Studio Setup")]
    [Tooltip("Clear color of the camera (backdrop color).")]
    [SerializeField] private Color _backdropColor = new Color(0.322f, 0.419f, 0.401f, 1.0f);
    [SerializeField] private float _studioLightIntensity = 1.0f;
    // ─── Studio look (Tad, 2026-12-14) ────────────────────────────────────────────────────────────────
    // Clean, evenly lit low-poly portraits: soft key from the upper left, a gentle fill and rim, flat neutral
    // ambient, no ambient occlusion / outline passes (Portrait_Renderer has no renderer features), no post FX,
    // and a soft drop shadow of the person on a light gradient backdrop. The game's sun is switched off for the
    // shot, so the time of day no longer changes a portrait. Public statics so the look can be tuned live.
    // Brighter front (Mr Savage, 2026-12-15): faces and chests read backlit against the light backdrop, so the ambient is up,
    // the key is up and the fill now comes from the camera (it was low from the right).
    public static Color StudioAmbient   = new Color(0.46f, 0.47f, 0.50f);
    public static float KeyIntensity    = 2.0f;
    public static Color KeyColor        = new Color(1.00f, 0.97f, 0.92f);
    // The booth camera looks along world -X (screen right = +Z) at a person facing +X; these are world rotations.
    public static Vector3 KeyEuler      = new Vector3(32f, 315f, 0f);    // from the upper left of the camera
    public static float FillIntensity   = 1.3f;
    public static Color FillColor       = new Color(0.86f, 0.90f, 1.00f);
    public static Vector3 FillEuler     = new Vector3(14f, 270f, 0f);    // from the camera, a little above
    public static float RimIntensity    = 0.45f;
    public static Vector3 RimEuler      = new Vector3(40f, 105f, 0f);    // from behind, edges the shoulders and hair
    // Backdrop by gender (Mr Savage, 2026-12-15): mostly white with a hint of colour and a hint of grey, just enough to tell
    // them apart. Men: light blue-grey. Women: light pink-grey.
    public static Color BackdropTopMale       = new Color(0.91f, 0.93f, 0.96f);
    public static Color BackdropBottomMale    = new Color(0.76f, 0.79f, 0.84f);
    public static Color BackdropTopFemale     = new Color(0.96f, 0.91f, 0.93f);
    public static Color BackdropBottomFemale  = new Color(0.84f, 0.77f, 0.80f);
    private static bool s_shotFemale;   // whose shot is being composed / rendered right now
    private static Color BackdropTop    => s_shotFemale ? BackdropTopFemale : BackdropTopMale;
    private static Color BackdropBottom => s_shotFemale ? BackdropBottomFemale : BackdropBottomMale;
    public static float ShadowOpacity   = 0.45f;
    public static int   ShadowBlur      = 9;                             // px at the 512 working size (box blur, applied twice)
    public static Vector2Int ShadowOffset = new Vector2Int(20, -10);     // px at 512: to the right and a little down
    private const string PortraitRendererName = "Portrait_Renderer";
    private const int StillWork = 512, StillOut = 256;

    private Light[] _studioLights;   // key, fill, rim: switched on only while a booth camera renders

    private void EnsureStudioLights()
    {
        if (_studioLights != null && _studioLights.Length == 3 && _studioLights[0] != null) return;
        // The booth's old set (the BackDrop walls and PhotoBoothLight) belongs to the previous look and would sit in front of
        // the studio backdrop. Switched off for good, not per shot: with the GPU Resident Drawer a renderer switched off
        // just before a synchronous cam.Render() is still drawn in that render.
        foreach (Transform child in transform)
            if (child.name.StartsWith("BackDrop") || child.name == "PhotoBoothLight") child.gameObject.SetActive(false);
        _studioLights = new Light[3];
        _studioLights[0] = MakeStudioLight("PhotoBooth_Key", LightShadows.None);
        _studioLights[1] = MakeStudioLight("PhotoBooth_Fill", LightShadows.None);
        _studioLights[2] = MakeStudioLight("PhotoBooth_Rim", LightShadows.None);
    }

    private Light MakeStudioLight(string name, LightShadows shadows)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        var l = go.AddComponent<Light>();
        l.type = LightType.Directional;
        l.shadows = shadows;
        l.enabled = false;
        return l;
    }

    private void ApplyStudioLightValues()
    {
        float boost = Mathf.Max(0.1f, _studioLightIntensity);
        Set(_studioLights[0], KeyEuler, KeyColor, KeyIntensity * boost);
        Set(_studioLights[1], FillEuler, FillColor, FillIntensity * boost);
        Set(_studioLights[2], RimEuler, Color.white, RimIntensity * boost);
        static void Set(Light l, Vector3 euler, Color c, float i) { l.transform.rotation = Quaternion.Euler(euler); l.color = c; l.intensity = i; }
    }

    private static readonly List<Light> s_sceneLights = new List<Light>();
    private static float s_sceneLightsAt = -999f;

    /// <summary>Renders a booth camera under studio conditions: Ultra lighting values, the portrait renderer (no AO / outline
    /// features), no post FX, the booth's own lights, flat neutral ambient, and every other directional light (the sun) off.
    /// <paramref name="render"/> does the actual cam.Render() call(s) and any read-back.</summary>
    private void StudioRender(Camera cam, Action render)
    {
        EnsureStudioLights();
        ApplyStudioLightValues();
        if (Time.realtimeSinceStartup - s_sceneLightsAt > 10f)
        {
            s_sceneLights.Clear();
            foreach (var l in FindObjectsByType<Light>())
                if (l.type == LightType.Directional && Array.IndexOf(_studioLights, l) < 0) s_sceneLights.Add(l);
            s_sceneLightsAt = Time.realtimeSinceStartup;
        }
        var switchedOff = new List<Light>();
        foreach (var l in s_sceneLights) if (l != null && l.enabled) { l.enabled = false; switchedOff.Add(l); }
        var prevMode = RenderSettings.ambientMode;
        var prevAmbient = RenderSettings.ambientLight;
        bool prevFog = RenderSettings.fog;
        RenderSettings.fog = false;   // the scene's haze would wash the person out
        try
        {
            GraphicsPresetManager.RenderWithUltraPipeline(() =>
            {
                RenderSettings.ambientMode = AmbientMode.Flat;
                RenderSettings.ambientLight = StudioAmbient;
                var data = cam.GetUniversalAdditionalCameraData();
                data.renderPostProcessing = false;
                // (Do NOT set data.renderShadows = false: in this URP it makes the camera ignore its clear colour and the
                // background comes out sky blue. The studio lights cast no shadows anyway.)
                data.SetRenderer(PortraitRendererIndex());
                foreach (var l in _studioLights) l.enabled = true;
                try { render(); }
                finally { foreach (var l in _studioLights) if (l != null) l.enabled = false; }
            });
        }
        finally
        {
            RenderSettings.ambientMode = prevMode;
            RenderSettings.ambientLight = prevAmbient;
            RenderSettings.fog = prevFog;
            foreach (var l in switchedOff) if (l != null) l.enabled = true;
        }
    }

    private static System.Reflection.FieldInfo s_rendererList;
    /// <summary>Index of Portrait_Renderer in the ACTIVE pipeline asset's renderer list (-1 = the default renderer).</summary>
    public static int PortraitRendererIndex()
    {
        if (!(GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp)) return -1;
        if (s_rendererList == null)
            s_rendererList = typeof(UniversalRenderPipelineAsset).GetField("m_RendererDataList", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        if (s_rendererList?.GetValue(urp) is ScriptableRendererData[] list)
            for (int i = 0; i < list.Length; i++) if (list[i] != null && list[i].name == PortraitRendererName) return i;
        return -1;
    }

    /// <summary>Backdrop colour (linear) at a point of the frame: a top-to-bottom gradient, a touch lighter behind the head.</summary>
    private static Color BackdropAt(float u, float v)
    {
        Color top = BackdropTop.linear, bottom = BackdropBottom.linear;
        Color c = Color.Lerp(bottom, top, Mathf.SmoothStep(0f, 1f, v));
        float du = (u - 0.5f) / 0.55f, dv = (v - 0.68f) / 0.45f;
        float glow = Mathf.Clamp01(1f - (du * du + dv * dv));
        return Color.Lerp(c, top * 1.06f, glow * 0.45f);
    }

    /// <summary>Builds the finished portrait from two renders of the same shot, one on a black and one on a white background.
    /// Their difference gives the person's exact coverage (antialiased edges included) without needing an alpha channel from
    /// the pipeline; the person is then laid over the gradient backdrop with a blurred, offset copy of their silhouette as
    /// a soft drop shadow, and the result is shrunk 2x for clean edges.</summary>
    private static Texture2D ComposeStudioPortrait(Color32[] onBlack, Color32[] onWhite, int n)
    {
        var alpha = new float[n * n];
        var col = new Color[n * n];
        for (int i = 0; i < alpha.Length; i++)
        {
            Color b = ((Color)onBlack[i]).linear, w = ((Color)onWhite[i]).linear;
            float a = Mathf.Clamp01(1f - ((w.r - b.r) + (w.g - b.g) + (w.b - b.b)) / 3f);
            alpha[i] = a;
            col[i] = a > 0.004f ? new Color(Mathf.Min(1f, b.r / a), Mathf.Min(1f, b.g / a), Mathf.Min(1f, b.b / a)) : Color.black;
        }

        // Drop shadow = the silhouette shifted and softened.
        var shadow = new float[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                int sx = x - ShadowOffset.x, sy = y - ShadowOffset.y;
                if (sy < 0) sy = 0;   // the frame cuts the person off at the bottom: their shadow continues off the bottom too
                shadow[y * n + x] = (sx >= 0 && sx < n && sy < n) ? alpha[sy * n + sx] : 0f;
            }
        for (int pass = 0; pass < 2; pass++) { BoxBlur(shadow, n, ShadowBlur, true); BoxBlur(shadow, n, ShadowBlur, false); }

        var full = new Color[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                int i = y * n + x;
                Color bg = BackdropAt((x + 0.5f) / n, (y + 0.5f) / n) * (1f - ShadowOpacity * shadow[i]);
                full[i] = Color.Lerp(bg, col[i], alpha[i]);
            }

        int m = n / 2;
        var outPx = new Color32[m * m];
        for (int y = 0; y < m; y++)
            for (int x = 0; x < m; x++)
            {
                Color c = (full[(2 * y) * n + 2 * x] + full[(2 * y) * n + 2 * x + 1] + full[(2 * y + 1) * n + 2 * x] + full[(2 * y + 1) * n + 2 * x + 1]) * 0.25f;
                c = c.gamma; c.a = 1f;
                outPx[y * m + x] = c;
            }
        var tex = new Texture2D(m, m, TextureFormat.RGBA32, false);
        tex.SetPixels32(outPx);
        tex.Apply();
        return tex;
    }

    private static void BoxBlur(float[] a, int n, int r, bool horizontal)
    {
        if (r <= 0) return;
        var line = new float[n];
        float inv = 1f / (2 * r + 1);
        for (int k = 0; k < n; k++)
        {
            for (int j = 0; j < n; j++) line[j] = horizontal ? a[k * n + j] : a[j * n + k];
            float sum = 0f;
            for (int j = -r; j <= r; j++) sum += line[Mathf.Clamp(j, 0, n - 1)];
            for (int j = 0; j < n; j++)
            {
                float v = sum * inv;
                if (horizontal) a[k * n + j] = v; else a[j * n + k] = v;
                sum += line[Mathf.Min(j + r + 1, n - 1)] - line[Mathf.Max(j - r, 0)];
            }
        }
    }

    private MeshRenderer _matteCard;
    /// <summary>A large unlit card standing behind the person (the camera looks along -X at a person at the booth origin).
    /// Stays switched on (see EnsureStudioLights for why renderers are not toggled per shot); only its paint changes:
    /// black / white for the two matte shots of a still. The animated Employee Info feed does not see it (LiveRender).</summary>
    private MeshRenderer MatteCard()
    {
        if (_matteCard != null) return _matteCard;
        EnsureStudioLights();   // also retires the old booth walls, which would stand in front of the card
        var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
        quad.name = "PhotoBooth_MatteCard";
        quad.layer = MatteCardLayer();
        DestroyImmediate(quad.GetComponent<Collider>());
        quad.transform.SetParent(transform, false);
        quad.transform.localPosition = new Vector3(-0.9f, 1.4f, 0f);
        quad.transform.localRotation = Quaternion.Euler(0f, -90f, 0f);   // front face toward +X, i.e. toward the camera
        quad.transform.localScale = new Vector3(8f, 8f, 1f);
        var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
        var mat = new Material(shader);
        if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", 0f);
        _matteCard = quad.GetComponent<MeshRenderer>();
        _matteCard.sharedMaterial = mat;
        _matteCard.shadowCastingMode = ShadowCastingMode.Off;
        _matteCard.receiveShadows = false;
        return _matteCard;
    }

    private static void SetMatte(MeshRenderer card, Texture tex, Color color)
    {
        var mat = card.sharedMaterial;
        if (mat.HasProperty("_BaseMap"))
        {
            mat.SetTexture("_BaseMap", tex != null ? tex : Texture2D.whiteTexture);
            if (tex == null) { mat.SetTextureScale("_BaseMap", Vector2.one); mat.SetTextureOffset("_BaseMap", Vector2.zero); }
        }
        mat.SetColor("_BaseColor", color);
    }

    /// <summary>The live camera never sees the matte card: it is a scene object, and with the GPU Resident Drawer a change made
    /// to it just before a hand-made render (paint, place) is drawn a frame late, which left half the Info feed on the clear
    /// colour. The feed uses a plain soft-grey clear colour (the middle of the stills' backdrop) instead.</summary>
    private static int MatteCardLayer()
    {
        int l = LayerMask.NameToLayer("PhotoBoothFX");
        return l >= 0 ? l : 31;
    }

    /// <summary>One frame of the animated Employee Info feed, under studio lighting.</summary>
    private void LiveRender(Camera cam)
    {
        cam.cullingMask &= ~(1 << MatteCardLayer());
        s_shotFemale = _liveRecord != null && _liveRecord.gender == EmployeeGender.Female;
        cam.backgroundColor = Color.Lerp(BackdropTop, BackdropBottom, 0.45f).gamma;
        // A hand-made render into this long-lived target does NOT clear its depth buffer (URP only clears colour here),
        // so stale depth from an earlier frame hid the person and left an empty grey frame (seen with the Buyer).
        // Clear colour and depth ourselves first.
        if (cam.targetTexture != null)
        {
            var prev = RenderTexture.active;
            RenderTexture.active = cam.targetTexture;
            GL.Clear(true, true, cam.backgroundColor);
            RenderTexture.active = prev;
        }
        StudioRender(cam, () => cam.Render());
    }

    [Tooltip("Vertical offset for the IC Clerk model in the booth. The clerk model is ~0.17 units shorter than the Worker models, so without this it sits noticeably lower in frame than Worker portraits.")]
    [SerializeField] private float _clerkVerticalOffset = 0.17f;

    [Header("Live Feed Settings")]
    [SerializeField] private float _cameraRotationSpeed = 0.5f;
    [SerializeField] private float _cameraMaxAngle = 45f;
    [SerializeField] private float _cameraDistance = 2.75f;
    [SerializeField] private float _cameraHeight = 1.45f;
    [SerializeField] private float _lookAtHeight = 1.35f;
    [Tooltip("Downward shift applied to the live-feed model only, so heads aren't cut off at the top of the EmployeeInfoUI avatar frame (~0.3 of the frame height at the current camera distance).")]
    [SerializeField] private float _avatarFrameShift = -0.38f;
    [SerializeField] private float _waveIntervalMin = 5f;
    [SerializeField] private float _waveIntervalMax = 5f;

    [Header("Post-Processing")]
    [Tooltip("Volume profile applied only to the photo booth's cameras (live feed + portrait capture) — gives the 'Kodak Instamatic' look (DOF, saturation, contrast, vignette, grain) without affecting the main game camera.")]
    [SerializeField] private VolumeProfile _photoBoothProfile;

    private Camera _liveCamera;
    private GameObject _liveModelInstance;
    private RenderTexture _liveRenderTexture;
    private bool _isLiveFeedActive = false;
    private float _nextGestureTime = 0f;
    private float _gestureEndTime = 0f;
    private bool _isGesturing = false;
    private EmployeeMood _liveMood = EmployeeMood.Neutral;
    private Animator _liveAnimator;
    private float _liveStartTime;
    private bool _warmedUp; // first portrait render of the session is a throwaway warm-up
    private EmployeeSpawner _employeeSpawner; // lazily found — used to attach a modular avatar for capture (2026-09-30)

    public RenderTexture LiveRenderTexture => _liveRenderTexture;
    public bool IsLiveFeedActive => _isLiveFeedActive;

    // Runtime cache for custom portrait sprites in memory
    public static readonly Dictionary<string, Sprite> CustomAvatarCache = new Dictionary<string, Sprite>();

    /// <summary>Raised every time a portrait is (re)captured and cached — open lists (Roster, Employee List,
    /// Hiring Board) listen so a changed look shows up immediately instead of on the next open.</summary>
    public static event System.Action<EmployeeRecord> OnPortraitUpdated;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        // Clear the cache first to discard any destroyed sprites from previous play sessions/domain loads
        CustomAvatarCache.Clear();

        // Build the studio set now: a renderer created (or switched) in the same frame as a capture is not drawn in it.
        MatteCard();

        // Pre-load existing custom portraits from disk so they survive game restarts/saves
        LoadAllPortraitsFromDisk();

        // Initialize RenderTexture for live feed
        _liveRenderTexture = new RenderTexture(384, 384, 24, RenderTextureFormat.ARGB32);
        _liveRenderTexture.Create();

        // Dedicated post-processing volume for the photo booth's cameras only. It lives on
        // its own layer (PhotoBoothFX) so it never affects the main game camera's view.
        if (_photoBoothProfile != null)
        {
            GameObject volumeGO = new GameObject("PhotoBoothPostFX");
            volumeGO.transform.SetParent(transform);
            volumeGO.layer = LayerMask.NameToLayer("PhotoBoothFX");

            Volume volume = volumeGO.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 10f;
            volume.sharedProfile = _photoBoothProfile;
        }
    }

    /// <summary>Routes a camera's rendering through the photo booth's dedicated post-processing volume only.</summary>
    private static void ApplyPhotoBoothPostFX(Camera cam)
    {
        var data = cam.GetUniversalAdditionalCameraData();
        data.renderPostProcessing = true;
        data.volumeLayerMask = LayerMask.GetMask("PhotoBoothFX");
    }

    // On Good/Toaster the Info-card feed is ONE frame rendered with the Ultra pipeline and then frozen (stationary), so
    // it matches the Ultra look; a continuously rendering camera would use the player's own (different) pipeline.
    private bool _liveFrozen;

    private System.Collections.IEnumerator FreezeLiveFeedOnUltraFrame(Camera cam)
    {
        yield return new WaitForSecondsRealtime(0.2f);   // let the pose settle
        if (cam == null || cam != _liveCamera) yield break;
        LiveRender(cam);
        _liveFrozen = true;
        if (_liveAnimator != null) _liveAnimator.enabled = false;
    }

    private void Start()
    {
        // Subscribe to hire event in Start to guarantee all Awake methods have run
        if (EmployeeLifecycleService.Instance != null)
        {
            EmployeeLifecycleService.Instance.OnHired += OnEmployeeHired;
        }
        else
        {
            Debug.LogError("[EmployeePhotoBooth] EmployeeLifecycleService.Instance is null in Start!");
        }

        // Retroactively generate portraits for any already-registered active employees
        // who might have been spawned before we finished subscribing to OnHired.
        // Snapshot to a list first: GeneratePortraitForRecord instantiates a temporary
        // EmployeeIdentity in the photo booth, whose Awake()/OnDestroy() register/unregister
        // against this same EmployeeRegistry — mutating the live `All` view mid-enumeration
        // throws "Collection was modified".
        if (EmployeeRegistry.Instance != null)
        {
            foreach (var emp in new List<EmployeeIdentity>(EmployeeRegistry.Instance.All))
            {
                var record = emp.Record;
                if (record != null)
                {
                    string key = "Custom_" + record.employeeGuid;
                    if (!CustomAvatarCache.TryGetValue(key, out var sprite) || sprite == null)
                    {
                        GeneratePortraitForRecord(record);
                    }
                }
            }
        }

        StartCoroutine(RefreshAllPortraitsAtStart());
    }

    /// <summary>Every game start re-shoots every portrait (employees and Hiring Board candidates) so the cached
    /// pictures from disk never lag behind lighting or avatar changes. Spread one per frame so the load doesn't hitch.</summary>
    private System.Collections.IEnumerator RefreshAllPortraitsAtStart()
    {
        yield return new WaitForSecondsRealtime(1.5f);   // let the save load / roster build / avatar spawns settle first
        var records = new List<EmployeeRecord>();
        var seen = new HashSet<string>();
        if (EmployeeRegistry.Instance != null)
            foreach (var emp in new List<EmployeeIdentity>(EmployeeRegistry.Instance.All))
                if (emp != null && emp.Record != null && seen.Add(emp.Record.employeeGuid)) records.Add(emp.Record);
        if (HiringService.Instance != null)
            foreach (var cand in new List<HiringCandidate>(HiringService.Instance.Roster))
                if (cand?.record != null && seen.Add(cand.record.employeeGuid)) records.Add(cand.record);
        foreach (var record in records)
        {
            if (record == null) continue;
            GeneratePortraitForRecord(record);
            yield return null;
        }
    }

    private void Update()
    {
        if (!_isLiveFeedActive || _liveFrozen || _liveCamera == null || _liveModelInstance == null) return;

        // 1. Rotate camera slowly from -45 to 45 degrees
        float timeSinceStart = Time.time - _liveStartTime;
        float angle = Mathf.Sin(timeSinceStart * _cameraRotationSpeed) * _cameraMaxAngle;
        
        // Position camera on a horizontal arc around the model (which is at Vector3.zero)
        // Note: Model faces local X+ (90 degrees rotation), so 0 angle should be (2, height, 0)
        float rad = angle * Mathf.Deg2Rad;
        float x = Mathf.Cos(rad) * _cameraDistance;
        float z = Mathf.Sin(rad) * _cameraDistance;
        
        _liveCamera.transform.localPosition = new Vector3(x, _cameraHeight, z);
        Vector3 aim = transform.position + new Vector3(0f, _lookAtHeight, 0f);
        if (_liveHead != null) aim = new Vector3(transform.position.x, _liveHead.position.y - LiveAimBelowHead, transform.position.z);
        _liveCamera.transform.LookAt(aim);
        // Ultra: the feed renders every frame (by hand, so it gets the studio lighting). Other profiles froze one frame.
        LiveRender(_liveCamera);

        // 2. Handle mood-driven gesture animation (happy = wave, angry = rude gesture, ...)
        if (_liveAnimator != null)
        {
            string gestureParam = EmployeeMoodAnimator.GestureParam(_liveMood);
            if (gestureParam != null)
            {
                if (!_isGesturing && Time.time >= _nextGestureTime)
                {
                    _isGesturing = true;
                    _liveAnimator.SetBool(gestureParam, true);
                    _gestureEndTime = Time.time + 2.0f; // Gesture for 2 seconds
                }
                else if (_isGesturing && Time.time >= _gestureEndTime)
                {
                    _isGesturing = false;
                    _liveAnimator.SetBool(gestureParam, false);
                    _nextGestureTime = Time.time + UnityEngine.Random.Range(_waveIntervalMin, _waveIntervalMax);
                }
            }
        }
    }

    public void StartLiveFeed(EmployeeRecord record)
    {
        StopLiveFeed(); // Clean up any existing feed
        _liveRecord = record;
        _liveModular = false;
        _liveHead = null;

        // GetPrefabForRoleAndGender already picked the exact intended model for this role+gender —
        // do NOT follow this with ApplyModularAvatar (removed 2026-09-21). It unconditionally hid
        // this prefab's own mesh and replaced it with a randomly-assembled generic modular body,
        // which is why every live feed/portrait used to show a generic outfit (e.g. a Boss showing
        // up in coveralls) regardless of which fixed-look prefab was assigned above.
        GameObject prefab = GetPrefabForRoleAndGender(record.role, record.gender, out _);
        if (prefab == null) prefab = _workerMalePrefab;

        _liveModelInstance = InstantiateInert(prefab);
        DisableWanderScripts(_liveModelInstance);
        _liveModelInstance.transform.localPosition = new Vector3(0f, GetModelVerticalOffset(record.role) + _avatarFrameShift, 0f);
        _liveModelInstance.transform.localRotation = Quaternion.Euler(0, 90, 0);
        _liveModelInstance.name = $"LiveFeed_{record.employeeName}";

        var identity = EnsureBoothIdentity(_liveModelInstance);
        if (identity != null)
        {
            identity.ApplyRecord(record);
            identity.enabled = false;

            // Modular-avatar employees: dress the live-feed model with their real assembled look (incl. Pimp My
            // Employee overrides), same as CapturePortrait does. Without this the animated Employee Info portrait
            // showed the plain placeholder body no matter what the employee was wearing.
            if (_employeeSpawner == null) _employeeSpawner = FindAnyObjectByType<EmployeeSpawner>();
            if (_employeeSpawner != null && _employeeSpawner.UsesModularAvatar(record))
            {
                _employeeSpawner.RefreshAvatarAppearance(identity);
                var modularT = _liveModelInstance.transform.Find("ModularAvatar");
                var modularAnim = modularT != null ? modularT.GetComponent<Animator>() : null;
                if (modularAnim != null)
                {
                    modularAnim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                    modularAnim.applyRootMotion = false;
                    _liveHead = ModularHead(modularAnim);
                    _liveModular = _liveHead != null;
                }
            }
        }

        // Posture (slouch) and gesture (wave/rude) are independent: a tired-but-happy
        // employee can slouch AND still wave — fatigue no longer blocks a morale gesture.
        EmployeeMood postureMood = EmployeeMoodEvaluator.EvaluatePosture(record);
        _liveMood = EmployeeMoodEvaluator.EvaluateGesture(record);

        _liveAnimator = _liveModelInstance.GetComponent<Animator>();
        if (_liveAnimator != null)
        {
            // See the matching note in CapturePortrait — without this, the very first rendered frame(s)
            // of the live feed can flash bind-pose/T-pose before the renderer is marked visible.
            _liveAnimator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            // The feed is UI: it keeps moving while the game is paused (on game time a paused game left a
            // model like the Buyer's standing in its T-pose).
            _liveAnimator.updateMode = AnimatorUpdateMode.UnscaledTime;
            // See the matching note in CapturePortrait — this raw prefab's own Animator is otherwise
            // free to physically translate the transform if its current state has baked-in root motion.
            _liveAnimator.applyRootMotion = false;
            _liveAnimator.SetBool("IsWalking", false);
            _liveAnimator.SetBool(EmployeeMoodAnimator.WavingParam, false);
            _liveAnimator.SetBool(EmployeeMoodAnimator.AngryParam, false);
            EmployeeMoodAnimator.ApplyPersistent(_liveAnimator, postureMood);
        }

        // Disable movement and the in-world animation driver — AgentAnimation calls
        // SetAllBools(false) every frame while off the NavMesh, which would stomp the
        // mood-driven IsWaving/IsAngry/IsTired bools we set below.
        var agent = _liveModelInstance.GetComponent<UnityEngine.AI.NavMeshAgent>();
        if (agent != null) agent.enabled = false;
        if (identity != null) identity.enabled = false;
        var agentAnimation = _liveModelInstance.GetComponent<AgentAnimation>();
        if (agentAnimation != null) agentAnimation.enabled = false;

        // Camera
        GameObject camGO = new GameObject("LiveFeed_Camera");
        camGO.transform.SetParent(transform);
        _liveCamera = camGO.AddComponent<Camera>();
        _liveCamera.clearFlags = CameraClearFlags.SolidColor;
        _liveCamera.backgroundColor = _backdropColor;
        _liveCamera.fieldOfView = _liveModular ? ModularLiveFov : 26f;
        _liveCamera.targetTexture = _liveRenderTexture;
        _liveCamera.farClipPlane = 10f;
        _liveCamera.enabled = false;   // rendered by hand under studio lighting (LiveRender)

        _liveStartTime = Time.time;
        _isGesturing = false;
        _nextGestureTime = Time.time + UnityEngine.Random.Range(_waveIntervalMin, _waveIntervalMax);
        _isLiveFeedActive = true;

        _liveFrozen = false;
        if (GraphicsPresetManager.Instance != null && GraphicsPresetManager.Instance.CurrentPreset != GraphicsPresetManager.Preset.Ultra)
            StartCoroutine(FreezeLiveFeedOnUltraFrame(_liveCamera));
    }

    private EmployeeRecord _liveRecord;
    private bool _liveModular;

    /// <summary>The Avatar 2.0 body is taller than the placeholder bodies the booth cameras were framed for, so the
    /// head rode out of the shot. Modular avatars are therefore framed by aiming at the HEAD bone (a fixed distance
    /// below it) instead of at a fixed world height. (Sliding the model doesn't work for the still portraits: their
    /// aim point is model-relative, so it just cancels out.)</summary>
    private Transform _liveHead;
    private static Transform ModularHead(Animator modular)
    {
        if (modular == null) return null;
        if (modular.isHuman) { var h = modular.GetBoneTransform(HumanBodyBones.Head); if (h != null) return h; }
        foreach (var t in modular.GetComponentsInChildren<Transform>(true)) if (t.name == "Head_M") return t;
        return null;
    }
    /// <summary>How far below the head bone the still-portrait camera aims (metres). Bigger = head higher in frame.</summary>
    private const float StillAimBelowHead = 0.31f;
    /// <summary>Same for a model lent a controller (Synty rig: its head bone is at the base of the skull, lower than Head_M).</summary>
    private const float LentStillAimBelowHead = 0.16f;
    /// <summary>Same for the animated Employee Info feed, which is zoomed in tighter.</summary>
    private const float LiveAimBelowHead = 0.20f;
    /// <summary>Field of view of the animated Employee Info feed for modular avatars (placeholder bodies use 26) — tighter = bigger person.</summary>
    private const float ModularLiveFov = 19f;

    /// <summary>The portrait stand-in prefabs (e.g. woman_body_WarehouseWorker) carry no EmployeeIdentity, and the
    /// modular-avatar path needs one to hang the assembled look on — without it the portrait/live feed silently
    /// skipped the modular avatar and photographed the plain placeholder body. Adding one under the booth is safe:
    /// EmployeeIdentity.Awake marks anything parented to the booth system-managed (never registers in the roster).</summary>
    private static EmployeeIdentity EnsureBoothIdentity(GameObject model)
    {
        var id = model.GetComponent<EmployeeIdentity>();
        return id != null ? id : model.AddComponent<EmployeeIdentity>();
    }

    /// <summary>If the animated Employee Info feed is currently showing this employee, rebuilds it so it
    /// reflects their new look. The camera's render texture is reused, so the UI keeps its binding.</summary>
    public void RestartLiveFeedIfShowing(EmployeeRecord record)
    {
        if (!_isLiveFeedActive || _liveRecord == null || record == null) return;
        if (_liveRecord != record && _liveRecord.employeeGuid != record.employeeGuid) return;
        StartLiveFeed(record);
    }

    public void StopLiveFeed()
    {
        _isLiveFeedActive = false;
        if (_liveModelInstance != null) Destroy(_liveModelInstance);
        if (_liveCamera != null) Destroy(_liveCamera.gameObject);
        _liveModelInstance = null;
        _liveCamera = null;
        _liveAnimator = null;
    }


    private void OnDestroy()
    {
        if (EmployeeLifecycleService.Instance != null)
        {
            EmployeeLifecycleService.Instance.OnHired -= OnEmployeeHired;
        }
    }

    // Unity calls this both when a built game quits AND when Play Mode is stopped in the
    // Editor, so this is what keeps the Portraits folder from growing unbounded across
    // repeated Play/Stop cycles where no explicit save happens in between.
    private void OnApplicationQuit()
    {
        PrunePortraits();
    }

    public void GeneratePortraitForRecord(EmployeeRecord record)
    {
        if (record == null) return;

        // Determine model and force matching gender
        GameObject prefab = GetPrefabForRoleAndGender(record.role, record.gender, out EmployeeGender finalGender);
        record.gender = finalGender;

        if (prefab == null)
        {
            Debug.LogWarning($"[EmployeePhotoBooth] No prefab found for role={record.role}, gender={record.gender}. Using WorkerMale as default.");
            prefab = _workerMalePrefab;
        }

        // Capture and save portrait
        CapturePortrait(record, prefab);
    }

    private void OnEmployeeHired(EmployeeRecord record)
    {
        EnsurePortrait(record);
    }

    /// <summary>
    /// Guarantees the given employee has a generated Custom_ portrait, regardless of how they
    /// entered the scene (fresh hire via OnHired, auto-spawn testing, or save-restore via
    /// EmployeeSpawner). Reuses the cached portrait if one already exists (e.g. captured while
    /// still a hiring-board candidate, or loaded from disk at startup) rather than re-rendering.
    /// Save-restored employees previously never reached this code at all — they came from
    /// EmployeeSpawner.SpawnEmployee() directly, which doesn't go through OnHired — so legacy
    /// records with a static stock-photo avatarResourceKey would keep that key forever. Calling
    /// this from SpawnEmployee for every spawn path closes that gap.
    /// </summary>
    public void EnsurePortrait(EmployeeRecord record)
    {
        if (record == null) return;

        string key = "Custom_" + record.employeeGuid;
        if (CustomAvatarCache.TryGetValue(key, out var sprite) && sprite != null)
        {
            record.avatarResourceKey = key;
            return;
        }

        GeneratePortraitForRecord(record);
    }

    private GameObject GetPrefabForRoleAndGender(EmployeeRole role, EmployeeGender gender, out EmployeeGender finalGender)
    {
        // Default to the employee's OWN gender, not a hardcoded Male — this used to be hardcoded
        // Male so that a role with no female-specific PORTRAIT body available (Boss/Security/
        // Exterminator, until the _xPrefabFemale fields above) would permanently overwrite
        // record.gender to Male the instant a portrait was generated, clobbering a correctly-rolled
        // Female record before EmployeeSpawner's own gender-matched avatar pools ever saw it (Tad's
        // "50/50" ask couldn't work while this ran first). Falling back to a male placeholder BODY
        // for the portrait photo is fine; silently rewriting the employee's real gender is not.
        finalGender = gender == EmployeeGender.Female ? EmployeeGender.Female : EmployeeGender.Male;

        switch (role)
        {
            // Boss/Security/Exterminator use a dedicated female portrait body when one is assigned,
            // otherwise fall through to the shared male body above WITHOUT touching finalGender.
            // HR shares the Boss portrait look too (2026-09-21, Tad's ask).
            case EmployeeRole.Boss:
            case EmployeeRole.HR:
                if (gender == EmployeeGender.Female && _bossPrefabFemale != null)
                {
                    finalGender = EmployeeGender.Female;
                    return _bossPrefabFemale;
                }
                return _bossPrefab;

            case EmployeeRole.Security:
                if (gender == EmployeeGender.Female && _securityPrefabFemale != null)
                {
                    finalGender = EmployeeGender.Female;
                    return _securityPrefabFemale;
                }
                return _securityPrefab;

            // InventoryControl is no longer forced Female (2026-09-21) — it used to hardcode
            // finalGender = Female here, clobbering the real gender the same way Boss/Security/
            // Exterminator used to. Now behaves like them: dedicated female body when assigned,
            // otherwise the shared male body.
            case EmployeeRole.InventoryControl:
                if (gender == EmployeeGender.Female && _clerkPrefabFemale != null)
                {
                    finalGender = EmployeeGender.Female;
                    return _clerkPrefabFemale;
                }
                return _clerkPrefab;

            case EmployeeRole.Exterminator:
                if (gender == EmployeeGender.Female && _exterminatorPrefabFemale != null)
                {
                    finalGender = EmployeeGender.Female;
                    return _exterminatorPrefabFemale;
                }
                return _exterminatorPrefab;

            case EmployeeRole.TruckDriver:
                if (gender == EmployeeGender.Female && _truckDriverPrefabFemale != null)
                {
                    finalGender = EmployeeGender.Female;
                    return _truckDriverPrefabFemale;
                }
                return _truckDriverPrefab;

            // Receiver / Reach Truck Operator / Dock Stocker Operator / Order Selector (2026-09-21) —
            // previously fell through to the generic default branch below (plain WorkerMale/
            // WorkerFemale placeholder portrait); now use the construction-worker look, matching the
            // world model change.
            case EmployeeRole.Receiver:
            case EmployeeRole.ReachTruckOperator:
            case EmployeeRole.DockStockerOperator:
            case EmployeeRole.OrderSelector:
                if (gender == EmployeeGender.Female && _floorWorkerPrefabFemale != null)
                {
                    finalGender = EmployeeGender.Female;
                    return _floorWorkerPrefabFemale;
                }
                return _floorWorkerPrefab;

            // Admin uses the reporter look (man_reporter / woman_reporter) — restored 2026-09-22.
            // A same-day pass had removed this (see git history) on the mistaken theory that the
            // portrait should match whatever EmployeeSpawner's world body currently does, but Tad's
            // actual direction is the reverse: the WORLD body was wrong (EmployeeSpawner had no Admin
            // case at all and was silently falling through to its own generic-worker default, which
            // resolves to man_large) and needed a dedicated Admin->reporter case added there — see
            // EmployeeSpawner.FixedAvatarFor. This portrait mapping was correct all along.
            case EmployeeRole.Buyer:
                // Same skirt suit as her world body (EmployeeSpawner.FixedAvatarFor, Tad 2026-12-13).
                if (gender == EmployeeGender.Female)
                {
                    var suit = Resources.Load<GameObject>("Prefabs/BuyerAvatar_Female");
                    if (suit != null) { finalGender = EmployeeGender.Female; return suit; }
                }
                goto case EmployeeRole.Admin;
            case EmployeeRole.Admin:
                if (gender == EmployeeGender.Female && _reporterPrefabFemale != null)
                {
                    finalGender = EmployeeGender.Female;
                    return _reporterPrefabFemale;
                }
                return _reporterPrefab;

            // Supervisor uses the "large" look (man_large / woman_large) — restored 2026-09-22, same
            // reasoning as Admin above. EmployeeSpawner's world body for Supervisor was ALREADY
            // correct (it falls through to EmployeeSpawner's own generic-worker default, which is
            // man_large/woman_large — confirmed via SerializedObject inspection), so no EmployeeSpawner
            // change was needed here, only restoring this portrait mapping.
            case EmployeeRole.Supervisor:
                if (gender == EmployeeGender.Female && _largePrefabFemale != null)
                {
                    finalGender = EmployeeGender.Female;
                    return _largePrefabFemale;
                }
                return _largePrefab;

            default:
                // Floor workers, supervisor, etc.
                if (gender == EmployeeGender.Female)
                {
                    finalGender = EmployeeGender.Female;
                    return _workerFemalePrefab;
                }
                else
                {
                    finalGender = EmployeeGender.Male;
                    return _workerMalePrefab;
                }
        }
    }

    /// <summary>Per-role vertical correction so every model frames the same in the booth.</summary>
    private float GetModelVerticalOffset(EmployeeRole role) => role switch
    {
        EmployeeRole.InventoryControl => _clerkVerticalOffset,
        _ => 0f
    };

    /// <summary>Neutralizes PolyPerfect's own wander/idle AI (People_WanderScript / Common_WanderScript)
    /// on a photo-booth or live-feed temp instance, WITHOUT leaving the Animator undriven.
    ///
    /// Found 2026-09-21, in two parts:
    /// 1. Left running, this script weight-randomizes among several idle animation states
    ///    (Common_WanderScript.idleStates, picked via Random.Range) via an Animator bool per state —
    ///    completely independent of EmployeeIdentity/the Animator state this class otherwise controls.
    ///    Some idle variants aren't a plain standing pose (a "drop/crouch" state froze Boss/Security
    ///    portraits low in frame; a state with forward root motion made another candidate look like
    ///    she'd stepped into the camera) — so this used to just be flatly disabled.
    /// 2. But flatly disabling it (mb.enabled = false immediately after Instantiate) also means its
    ///    Start() — which is what actually calls SetBool to kick the Animator into ANY of those idle
    ///    states in the first place — never runs. With NOTHING ever setting an idle bool true, the
    ///    Animator just sits in its raw, never-played entry state, which is a T-pose. That's what
    ///    "disable it entirely" produced once verified against a real rendered portrait (previously
    ///    assumed fixed from log/behavior alone, without looking at the actual pixels).
    ///
    /// Fix: read idleStates via reflection (no compile-time reference to the Polyperfect assembly,
    /// same reasoning as the type-name match below), deterministically pick the entry with the
    /// HIGHEST stateWeight (matches the script's own bias toward its "primary" idle — e.g. for
    /// man/woman_construction_worker that's "Waving", weight 1, vs "Texting" at weight 0), then
    /// disable the script so nothing can later drift to a different (possibly bad) state.
    ///
    /// Found 2026-09-22: setting the matching Animator BOOL (e.g. "isWaving") and letting a normal
    /// transition carry the state machine there does NOT work here — these rigs' Animator Controller
    /// default state is literally a state named "Tpose" (a T-Pose motion clip, presumably a rigger's
    /// placeholder), and there is no "Tpose -> Waving" (nor catch-all Any State) transition wired to
    /// it, so the bool sits true forever while the state machine never leaves Tpose. Confirmed live:
    /// GetCurrentAnimatorStateInfo(0).shortNameHash after SetBool+Update matched the "Tpose" state's
    /// hash exactly, not "Waving"'s. Fix: call Animator.Play(stateName, ...) directly using the idle
    /// entry's own `stateName` field ("Waving") to jump straight into that state, bypassing the
    /// transition graph entirely — a plain SetBool alone is not reliable for this rig.</summary>
    private static void DisableWanderScripts(GameObject modelInstance)
    {
        var animator = modelInstance.GetComponentInChildren<Animator>(true);
        foreach (var mb in modelInstance.GetComponentsInChildren<MonoBehaviour>(true))
        {
            if (mb == null || !mb.GetType().Name.Contains("WanderScript")) continue;

            if (animator != null)
            {
                var idleStatesField = mb.GetType().GetField("idleStates",
                    System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);
                if (idleStatesField?.GetValue(mb) is System.Array idleStates && idleStates.Length > 0)
                {
                    object best = null;
                    int bestWeight = int.MinValue;
                    foreach (var state in idleStates)
                    {
                        var weightField = state.GetType().GetField("stateWeight");
                        int weight = weightField != null ? (int)weightField.GetValue(state) : 0;
                        if (weight > bestWeight) { bestWeight = weight; best = state; }
                    }
                    var boolField = best?.GetType().GetField("animationBool");
                    string animationBool = boolField?.GetValue(best) as string;
                    if (!string.IsNullOrEmpty(animationBool))
                        animator.SetBool(animationBool, true);

                    var nameField = best?.GetType().GetField("stateName");
                    string stateName = nameField?.GetValue(best) as string;
                    if (!string.IsNullOrEmpty(stateName))
                        animator.Play(stateName, 0, 0f);
                }
            }

            mb.enabled = false;
        }
    }

    /// <summary>Longest frame index (inclusive) a snapped portrait may land on within the "Waving"
    /// clip — per Tad's explicit ask, frames 0-10 only (tightened from 0-15 on 2026-09-22): early
    /// enough in the gesture to read as "just starting to wave," never far enough in to catch an
    /// awkward mid-swing or the clip's own settle back to idle.</summary>
    private const int WaveSnapshotMaxFrame = 10;

    /// <summary>Jumps straight into the "Waving" state (bypassing IsWaving/transitions entirely — see
    /// the call site's comment for why) and settles it on one random frame in [0, WaveSnapshotMaxFrame]
    /// for a bit of pose variety across portraits, rather than every employee snapping the exact same
    /// instant of the gesture. Frame -> normalizedTime is computed from the ACTUAL playing clip (not
    /// assumed), since an override controller can swap which clip "Waving" plays per rig.</summary>
    private static void PlayWaveAtRandomFrame(Animator animator)
    {
        animator.Play("Waving", 0, 0f);
        animator.Update(0f); // commits the Play() so GetCurrentAnimatorClipInfo resolves the real clip

        var clipInfos = animator.GetCurrentAnimatorClipInfo(0);
        AnimationClip clip = clipInfos.Length > 0 ? clipInfos[0].clip : null;
        float length = clip != null && clip.length > 0f ? clip.length : 1f;
        float frameRate = clip != null && clip.frameRate > 0f ? clip.frameRate : 30f;

        int frame = UnityEngine.Random.Range(0, WaveSnapshotMaxFrame + 1); // inclusive upper bound
        float frameTime = Mathf.Min(frame / frameRate, length);
        float normalizedTime = frameTime / length;

        // Re-enter at the exact target time — a second Play() rather than advancing Update() forward,
        // so the landed frame is deterministic from the roll rather than however far a real Update
        // delta happens to carry it.
        animator.Play("Waving", 0, normalizedTime);
        animator.Update(0f);
    }

    /// <summary>Instantiates a worker prefab under the booth WITHOUT its NavMeshAgent ever coming alive. The booth sits off the map where
    /// there is no NavMesh, and every plain Instantiate logged "Failed to create agent because it is not close enough to the NavMesh" -
    /// about 3,000 console errors per few sessions (a portrait is re-shot for every employee and candidate at each game start). The clone is
    /// created under an inactive holder (so nothing wakes up), its agents are switched off, and only then is it moved into the active booth.</summary>
    /// <summary>Booth models that were lent a controller (a model from another pack, e.g. the Buyer's skirt suit). Their
    /// height differs from the models the fixed 1.35 m still aim was tuned for, so stills frame them by the head bone.</summary>
    private readonly HashSet<GameObject> _lentController = new HashSet<GameObject>();

    private GameObject InstantiateInert(GameObject prefab)
    {
        _lentController.RemoveWhere(g => g == null);
        var holder = new GameObject("__booth_spawn_holder");
        holder.SetActive(false);
        holder.transform.SetParent(transform, false);
        var go = Instantiate(prefab, holder.transform);
        foreach (var a in go.GetComponentsInChildren<UnityEngine.AI.NavMeshAgent>(true)) a.enabled = false;
        // A model that ships without an animation controller (the Buyer's Synty skirt suit) would stand in a T-pose:
        // lend it the worker's controller, the same one its world body uses (the reporter's controller plays a crouching
        // idle for a tired employee, which dropped the Buyer out of her Employee Info frame).
        var anim = go.GetComponent<Animator>();
        if (anim != null && anim.runtimeAnimatorController == null)
        {
            var donor = _workerFemalePrefab != null ? _workerFemalePrefab : _reporterPrefabFemale;
            var donorAnim = donor != null ? donor.GetComponentInChildren<Animator>(true) : null;
            if (donorAnim != null) { anim.runtimeAnimatorController = donorAnim.runtimeAnimatorController; _lentController.Add(go); }
        }
        go.transform.SetParent(transform, false);
        Destroy(holder);
        return go;
    }

    private void CapturePortrait(EmployeeRecord record, GameObject prefab)
    {
        if (prefab == null) return;

        // 1. Instantiate temporary model at photo booth origin
        GameObject modelInstance = InstantiateInert(prefab);

        // Remove NavMesh agent entirely — not needed in photobooth
        var agent = modelInstance.GetComponent<UnityEngine.AI.NavMeshAgent>();
        if (agent != null) Destroy(agent);

        modelInstance.transform.localPosition = new Vector3(0f, GetModelVerticalOffset(record.role), 0f);
        modelInstance.transform.localRotation = Quaternion.Euler(0, 90, 0);
        modelInstance.name = $"PhotoBooth_Temp_{record.employeeName}";

        var identity = EnsureBoothIdentity(modelInstance);
        if (identity != null)
        {
            identity.ApplyRecord(record);
            identity.enabled = false;
        }

        // If this employee actually uses the modular avatar system (2026-09-30), attach one to
        // THIS temp instance the same way EmployeeSpawner does for a live employee — reuses
        // ApplyModularAvatar's own logic wholesale (hides the base worker meshes, parents the
        // assembled avatar, shares the worker's Animator Controller, Rebinds, nudges the clip
        // forward past the bind-pose reference frame) rather than re-deriving any of that here.
        // Only two things that path doesn't already handle, because it never needed to for a
        // continuously-rendered live employee, are added below: AlwaysAnimate culling (this
        // capture is a single synchronous frame with no prior visible render to warm up skinning —
        // the exact bug this whole file's other T-pose fixes already work around) and an explicit
        // "Waving" pose (Rebind + the forced Update just clear the bind pose, they don't pick a
        // meaningful pose for a photo).
        Animator modularAnimator = null;
        if (identity != null)
        {
            if (_employeeSpawner == null) _employeeSpawner = FindAnyObjectByType<EmployeeSpawner>();
            if (_employeeSpawner != null && _employeeSpawner.UsesModularAvatar(record))
            {
                _employeeSpawner.RefreshAvatarAppearance(identity);
                var modularAvatarT = modelInstance.transform.Find("ModularAvatar");
                if (modularAvatarT != null)
                {
                    modularAnimator = modularAvatarT.GetComponent<Animator>();
                    if (modularAnimator != null)
                    {
                        modularAnimator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                        modularAnimator.applyRootMotion = false;
                    }
                }
            }
        }

        // Ensure low-poly character has settled its pose/anim
        Animator animator = modelInstance.GetComponent<Animator>();
        if (animator != null)
        {
            // Root cause of the recurring T-pose bug, finally isolated 2026-09-22: Animator.cullingMode
            // defaults to CullUpdateTransforms, which skips full skeletal/muscle evaluation until the
            // SkinnedMeshRenderer has been marked visible by at least one normal per-frame render pass.
            // A live, gameplay-driven employee (rendered by the main camera every frame since spawn)
            // never hits this — but this capture's temp instance is posed and read back entirely
            // synchronously within one call, so Unity's renderer-visibility culling never gets a chance
            // to run first, and the Animator only updates the root transform while every bone stays in
            // its raw bind pose (= T-pose). Proved by comparing a live in-world employee (correctly
            // posed) against this exact capture path (T-posed) side by side, then confirming the fix
            // removes it. AlwaysAnimate is the reliable fix for any Animator driven manually/offscreen
            // like this.
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            // applyRootMotion used to be forced off inside the now-removed ApplyModularAvatar — losing
            // that meant this raw prefab's OWN Animator was free to physically translate the transform
            // during the settle Update below if its default state has baked-in root motion (a "step
            // into place" intro clip, common on PolyPerfect rigs). Caught 2026-09-21: a candidate
            // rendered zoomed in / off-center, as if she'd walked toward the camera mid-capture.
            animator.applyRootMotion = false;
            // Forces the state machine to actually initialize/enter its default state. Without this,
            // a freshly Instantiate()'d Animator that never goes through a normal Update() cycle (this
            // whole capture happens synchronously in one frame, then the instance is destroyed) can sit
            // in its raw bind pose instead — found 2026-09-21 on WorkerMale/WorkerFemale (used by
            // Supervisor/Admin/Sanitation), which have no WanderScript to kick them via SetBool
            // the way the raw PolyPerfect fixed-look prefabs do. The old (now-removed) ApplyModularAvatar
            // always called this on ITS OWN nested animator for the same reason — it just never got
            // applied to the animator actually used by this direct (non-modular) capture path.
            //
            // MUST run BEFORE DisableWanderScripts (which sets an idle bool true, e.g. "isWaving" for
            // construction-worker rigs) — Rebind() resets Animator parameters back to the Controller's
            // authored defaults, so calling it AFTER that SetBool silently wiped the override straight
            // back to false, undoing the whole fix. Caught 2026-09-22 the same way as everything else
            // in this file: rendering an actual portrait and looking at it (T-pose again) rather than
            // trusting that "compiles + no errors" meant the earlier fix still worked.
            animator.Rebind();
        }

        DisableWanderScripts(modelInstance);

        // Snap the portrait mid-wave instead of a settled idle pose — per Tad's explicit ask
        // (2026-09-22): every rig used by this file (MaleStaff's own "Waving" state, and the shared
        // "Base Controller" state graph every man_*/woman_* override controller derives from — Boss,
        // Security, Clerk, Exterminator, TruckDriver, both construction-worker rigs, all confirmed by
        // inspecting their AnimatorControllers live) has a state literally named "Waving". Jumping to
        // it directly with Animator.Play, same as DisableWanderScripts already does for its own
        // idle-state fix, is what actually works here — plain SetBool("IsWaving", true) sat unused on
        // rigs with no bool-gated transition into it (see DisableWanderScripts' own 2026-09-22 note).
        // This runs AFTER DisableWanderScripts on purpose: it's the last, authoritative pose-setter,
        // superseding whatever idle state that method jumped to.
        if (animator != null) PlayWaveAtRandomFrame(animator);
        // Independent roll for the modular avatar's own animator — it shares the SAME Controller
        // as the root (ApplyModularAvatar assigns it directly), so "Waving" exists there too; only
        // the modular one is actually visible in the capture once the base meshes are hidden below,
        // but PlayWaveAtRandomFrame is cheap and self-contained, so there's no reason to share a roll.
        if (modularAnimator != null) PlayWaveAtRandomFrame(modularAnimator);

        // Clean up redundant scripts/components on the temporary clone
        StripNonVisualComponents(modelInstance);

        Transform stillHead = ModularHead(modularAnimator);
        float aimBelowHead = StillAimBelowHead;
        if (stillHead == null && animator != null && animator.isHuman && _lentController.Contains(modelInstance))
        {
            animator.Update(0f);   // pose it first, so the head bone sits where the shot will see it
            stillHead = animator.GetBoneTransform(HumanBodyBones.Head);
            aimBelowHead = LentStillAimBelowHead;   // this head bone sits at the base of the skull
        }

        // 2. Spawn temporary camera for passport driver/license style portrait (waist up)
        GameObject camGO = new GameObject("PhotoBooth_Camera");
        camGO.transform.SetParent(transform);
        camGO.transform.localPosition = new Vector3(2.0f, 1.45f, 0f); // Match camera preview position
        camGO.transform.LookAt(stillHead != null
            ? new Vector3(modelInstance.transform.position.x, stillHead.position.y - aimBelowHead, modelInstance.transform.position.z)
            : modelInstance.transform.position + new Vector3(0f, 1.35f, 0f));

        Camera cam = camGO.AddComponent<Camera>();
        cam.enabled = false;   // rendered by hand below, never by the normal camera loop
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.fieldOfView = 26f; // Match camera preview FOV
        cam.nearClipPlane = 0.1f;
        cam.farClipPlane = 10f;

        // 3. Render the shot twice (on black, then on white) at 2x size, read both back, and compose the studio
        // portrait from them (see ComposeStudioPortrait). The first capture of the session is preceded by a
        // throwaway render (shader / skinning warm-up).
        RenderTexture rt = new RenderTexture(StillWork, StillWork, 24, RenderTextureFormat.ARGB32);
        cam.targetTexture = rt;
        Color32[] onBlack = null, onWhite = null;
        var grab = new Texture2D(StillWork, StillWork, TextureFormat.RGBA32, false);
        var matte = MatteCard();
        Color32[] Shoot(Color bg)
        {
            // The black / white background is a real unlit card behind the person, not the camera's clear colour:
            // the clear proved unreliable here (some renders kept the booth wall's colour whatever it was set to).
            cam.backgroundColor = bg;
            SetMatte(matte, null, bg);
            // Both shots go into the same target and URP does not clear its depth for a hand-made render (see
            // LiveRender). Stale depth from the shot before punched dotted holes in the person in the built player.
            RenderTexture prevActive = RenderTexture.active;
            RenderTexture.active = rt;
            GL.Clear(true, true, bg);
            RenderTexture.active = prevActive;
            cam.Render();
            RenderTexture.active = rt;
            grab.ReadPixels(new Rect(0, 0, StillWork, StillWork), 0, 0);
            RenderTexture.active = prevActive;
            return grab.GetPixels32();
        }
        StudioRender(cam, () =>
        {
            if (!_warmedUp) { cam.Render(); _warmedUp = true; }
            onBlack = Shoot(Color.black);
            onWhite = Shoot(Color.white);
        });
        DestroyImmediate(grab);
        s_shotFemale = record.gender == EmployeeGender.Female;
        Texture2D tex = ComposeStudioPortrait(onBlack, onWhite, StillWork);

        // 5. Create Sprite
        Sprite sprite = Sprite.Create(tex, new Rect(0, 0, StillOut, StillOut), new Vector2(0.5f, 0.5f));

        // 6. Cache it
        string customKey = "Custom_" + record.employeeGuid;
        CustomAvatarCache[customKey] = sprite;
        record.avatarResourceKey = customKey;
        OnPortraitUpdated?.Invoke(record);

        // 7. Save to disk so saves can load it
        byte[] pngBytes = tex.EncodeToPNG();
        SavePortraitToDisk(record.employeeGuid, pngBytes);

        // 8. Clean up temporary objects immediately.
        // DestroyImmediate is required here (not Destroy) because portraits for
        // multiple candidates are captured back-to-back in the same frame —
        // Destroy() defers removal until end-of-frame, leaving the previous
        // model/camera/light visible (and rendered) in the next candidate's shot.
        DestroyImmediate(modelInstance);
        DestroyImmediate(camGO);
        rt.Release();
        DestroyImmediate(rt);

    }

    // Editor copy of the generated portraits, relative to Assets/. Git-ignored (see .gitignore):
    // portraits are regenerated per candidate and pruned, so they must never be committed.
    private const string EditorPortraitFolder = "_Project/Portraits";

    private void SavePortraitToDisk(string guid, byte[] pngBytes)
    {
        try
        {
            string buildDir = Path.Combine(Application.persistentDataPath, "Portraits");
            Directory.CreateDirectory(buildDir);
            string buildPath = Path.Combine(buildDir, guid + ".png");
            File.WriteAllBytes(buildPath, pngBytes);

#if UNITY_EDITOR
            string editorDir = Path.Combine(Application.dataPath, EditorPortraitFolder);
            Directory.CreateDirectory(editorDir);
            string editorPath = Path.Combine(editorDir, guid + ".png");
            File.WriteAllBytes(editorPath, pngBytes);
#endif
        }
        catch (Exception ex)
        {
            Debug.LogError($"[EmployeePhotoBooth] Failed to save portrait to disk: {ex.Message}");
        }
    }

    private void LoadAllPortraitsFromDisk()
    {
        try
        {
            // Load from persistent data path (standalone build/persistent state)
            string buildDir = Path.Combine(Application.persistentDataPath, "Portraits");
            if (Directory.Exists(buildDir))
            {
                foreach (string file in Directory.GetFiles(buildDir, "*.png"))
                {
                    string guid = Path.GetFileNameWithoutExtension(file);
                    byte[] bytes = File.ReadAllBytes(file);
                    Texture2D tex = new Texture2D(256, 256, TextureFormat.RGBA32, false);
                    tex.LoadImage(bytes);
                    Sprite sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f));
                    CustomAvatarCache["Custom_" + guid] = sprite;
                }
            }

#if UNITY_EDITOR
            // Load from Editor path so it registers during development
            string editorDir = Path.Combine(Application.dataPath, EditorPortraitFolder);
            if (Directory.Exists(editorDir))
            {
                foreach (string file in Directory.GetFiles(editorDir, "*.png"))
                {
                    string guid = Path.GetFileNameWithoutExtension(file);
                    string key = "Custom_" + guid;
                    if (!CustomAvatarCache.ContainsKey(key))
                    {
                        byte[] bytes = File.ReadAllBytes(file);
                        Texture2D tex = new Texture2D(256, 256, TextureFormat.RGBA32, false);
                        tex.LoadImage(bytes);
                        Sprite sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f));
                        CustomAvatarCache[key] = sprite;
                    }
                }
            }
#endif
        }
        catch (Exception ex)
        {
            Debug.LogError($"[EmployeePhotoBooth] Failed to load portraits from disk: {ex.Message}");
        }
    }

    /// <summary>
    /// Deletes portrait PNGs on disk (build + editor folders) for anyone no longer in the active
    /// character database — i.e. not a current employee, not in the former-employee archive, and
    /// not a candidate still on the hiring board. Unhired candidates that cycle off the board are
    /// the main source of accumulation. Returns the number of portrait files removed.
    /// </summary>
    [ContextMenu("Prune Orphan Portraits")]
    public int PrunePortraits()
    {
        HashSet<string> keepGuids = CollectActiveCharacterGuids();

        int removed = 0;
        removed += PrunePortraitFolder(Path.Combine(Application.persistentDataPath, "Portraits"), keepGuids, deleteMeta: false);
#if UNITY_EDITOR
        removed += PrunePortraitFolder(Path.Combine(Application.dataPath, EditorPortraitFolder), keepGuids, deleteMeta: true);
#endif

        return removed;
    }

    public const string TerminatedPlaceholderLabel = "TERMINATED — NOT ELIGIBLE FOR REHIRE";

    private static Sprite _terminatedPlaceholderSprite;

    /// <summary>
    /// Generic dark head-and-shoulders silhouette shown in place of a real portrait for
    /// terminated employees, whose actual photo is pruned from disk (see PrunePortraits).
    /// Generated once and cached in memory; never written to disk.
    /// </summary>
    public static Sprite GetTerminatedPlaceholderSprite()
    {
        if (_terminatedPlaceholderSprite != null) return _terminatedPlaceholderSprite;

        const int size = 256;
        var backdrop = new Color(0.10f, 0.10f, 0.10f, 1f);
        var silhouette = new Color(0.30f, 0.07f, 0.07f, 1f);

        var headCenter = new Vector2(size * 0.5f, size * 0.66f);
        float headRadiusX = size * 0.16f;
        float headRadiusY = size * 0.19f;
        var shoulderCenter = new Vector2(size * 0.5f, size * 0.05f);
        float shoulderRadiusX = size * 0.40f;
        float shoulderRadiusY = size * 0.32f;

        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        var pixels = new Color[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                bool inHead = IsInsideEllipse(x, y, headCenter, headRadiusX, headRadiusY);
                bool inShoulders = IsInsideEllipse(x, y, shoulderCenter, shoulderRadiusX, shoulderRadiusY);
                pixels[y * size + x] = (inHead || inShoulders) ? silhouette : backdrop;
            }
        }
        tex.SetPixels(pixels);
        tex.Apply();

        _terminatedPlaceholderSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
        return _terminatedPlaceholderSprite;
    }

    private static bool IsInsideEllipse(int x, int y, Vector2 center, float radiusX, float radiusY)
    {
        float dx = (x - center.x) / radiusX;
        float dy = (y - center.y) / radiusY;
        return dx * dx + dy * dy <= 1f;
    }

    /// <summary>
    /// Resolves the sprite that should be displayed for a given employee record: the terminated
    /// placeholder for Terminated status, otherwise the cached custom portrait (or null if none
    /// is cached, leaving callers to fall back to their own default-avatar logic).
    /// </summary>
    public static Sprite ResolveDisplaySprite(EmployeeRecord record)
    {
        if (record == null) return null;
        if (record.status == EmploymentStatus.Terminated) return GetTerminatedPlaceholderSprite();

        if (!string.IsNullOrEmpty(record.avatarResourceKey) &&
            record.avatarResourceKey.StartsWith("Custom_") &&
            CustomAvatarCache.TryGetValue(record.avatarResourceKey, out var cachedSprite) &&
            cachedSprite != null)
        {
            return cachedSprite;
        }
        return null;
    }

    /// <summary>
    /// Builds the set of employee GUIDs whose portraits must be preserved: everyone currently
    /// employed, everyone in the former-employee archive (kept for rehire / HR history), and every
    /// candidate still on the hiring board (so a not-yet-hired applicant never loses their photo).
    /// </summary>
    private static HashSet<string> CollectActiveCharacterGuids()
    {
        var guids = new HashSet<string>();

        if (EmployeeRegistry.Instance != null)
            foreach (var employee in EmployeeRegistry.Instance.All)
                AddGuid(guids, employee?.Record?.employeeGuid);

        // Resigned (and other non-terminated separations) keep their real photo; Terminated
        // employees do not — their portrait is pruned and a generic placeholder is shown instead
        // (see GetTerminatedPlaceholderSprite), since "not eligible for rehire" means no photo on file.
        if (FormerEmployeeArchive.HasInstance)
            foreach (var record in FormerEmployeeArchive.Instance.All)
                if (record != null && record.status != EmploymentStatus.Terminated)
                    AddGuid(guids, record.employeeGuid);

        if (HiringService.Instance != null)
            foreach (var candidate in HiringService.Instance.Roster)
                AddGuid(guids, candidate?.record?.employeeGuid);

        return guids;
    }

    private static void AddGuid(HashSet<string> set, string guid)
    {
        if (!string.IsNullOrEmpty(guid)) set.Add(guid);
    }

    /// <summary>
    /// Removes every "{guid}.png" in a folder whose GUID isn't in the keep-set. Also drops the
    /// matching in-memory cache entry and (in the editor) the Unity ".meta" sidecar so the asset
    /// database stays clean.
    /// </summary>
    private static int PrunePortraitFolder(string folder, HashSet<string> keepGuids, bool deleteMeta)
    {
        if (!Directory.Exists(folder)) return 0;

        int removed = 0;
        foreach (string file in Directory.GetFiles(folder, "*.png"))
        {
            string guid = Path.GetFileNameWithoutExtension(file);
            if (keepGuids.Contains(guid)) continue;

            try
            {
                File.Delete(file);
                if (deleteMeta && File.Exists(file + ".meta")) File.Delete(file + ".meta");
                CustomAvatarCache.Remove("Custom_" + guid);
                removed++;
            }
            catch (Exception ex)
            {
                Debug.LogError($"[EmployeePhotoBooth] Failed to delete orphan portrait '{file}': {ex.Message}");
            }
        }
        return removed;
    }

    private void StripNonVisualComponents(GameObject go)
    {
        if (go == null) return;

        // Disable standard navigation agent immediately
        var agent = go.GetComponent<UnityEngine.AI.NavMeshAgent>();
        if (agent != null) agent.enabled = false;

        // Disable or destroy all MonoBehaviours except the Animator
        var behaviours = go.GetComponentsInChildren<MonoBehaviour>(true);
        foreach (var b in behaviours)
        {
            if (b == null) continue;
            if (b == this) continue;
            
            // Disable the behaviour so its Awake/Start/Update don't run or trigger warnings
            b.enabled = false;
        }

        // Disable colliders so physics doesn't interact with them
        var colliders = go.GetComponentsInChildren<Collider>(true);
        foreach (var c in colliders)
        {
            if (c != null) c.enabled = false;
        }

        // Disable rigidbodies so gravity or force doesn't move them
        var rbs = go.GetComponentsInChildren<Rigidbody>(true);
        foreach (var rb in rbs)
        {
            if (rb != null) rb.isKinematic = true;
        }
    }

}
