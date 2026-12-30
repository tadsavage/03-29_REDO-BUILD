using GameCore.Economy;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Drives a time-of-day sky from the in-game clock (<see cref="SimulationTimeService"/>).
/// 08:00 game time reads as morning, 20:00 as evening, etc. Because it reads the sim
/// clock, any time-scale / fast-forward (SimulationTimeService.TimeScale = 2/3/5…) speeds
/// the whole sky up automatically — no extra wiring.
///
/// Crossfades the BOXOPHOBIC "Skybox Cubemap Extended Blend" material between its day
/// cubemap (_Tex) and night cubemap (_Tex_Blend) via _CubemapTransition, swings the sun
/// (directional light) across the sky, and shifts sun colour, sky exposure and ambient
/// through dawn → day → dusk → night. Everything is procedural with a handful of tunables —
/// no gradient/curve setup required — so it works the moment it's wired up, and a runtime
/// copy of the material is used so the asset on disk is never modified.
///
/// Setup: drop this on an empty GameObject, assign the "Skybox Cubemap Extended Blend"
/// material to <see cref="skyboxBlendMaterial"/>. The sun is auto-found if left empty.
/// </summary>
[DefaultExecutionOrder(-50)] // after GameContext (-100) has created the TimeService
public class DayNightCycle : MonoBehaviour
{
    [Header("References (auto-found if left empty)")]
    [Tooltip("Main directional light used as the sun. Auto-detects the brightest directional light if unset.")]
    [SerializeField] private Light sun;
    [Tooltip("Optional fill light enabled at night (moonlight). Leave empty to skip.")]
    [SerializeField] private Light moon;
    [Tooltip("The 'Skybox Cubemap Extended Blend' material. A runtime copy is used so the asset on disk is never modified.")]
    [SerializeField] private Material skyboxBlendMaterial;

    [Header("Sun Arc")]
    [Tooltip("Compass heading the sun arc swings along (degrees).")]
    [SerializeField] private float sunYaw = 170f;
    [Tooltip("Game hour it is fully dark (21 = 9 pm). Dusk is the twilight hours before it.")]
    [Range(15f, 23.5f)] [SerializeField] private float nightFrom = DaylightRules.NightFrom;
    [Tooltip("Game hour the first light comes (5 = 5 am). Dawn is the twilight hours after it.")]
    [Range(1f, 9f)] [SerializeField] private float nightTo = DaylightRules.NightTo;
    [Tooltip("How many game hours dusk and dawn each take.")]
    [Range(0.25f, 3f)] [SerializeField] private float twilightHours = DaylightRules.Twilight;

    [Header("Sun Light")]
    [SerializeField] private float maxSunIntensity = 1.25f;
    [SerializeField] private Color noonSunColor = new Color(1f, 0.96f, 0.88f);
    [Tooltip("Warm tint as the sun sits on the horizon (dawn/dusk).")]
    [SerializeField] private Color horizonSunColor = new Color(1f, 0.55f, 0.25f);
    [SerializeField] private float moonIntensity = 0.15f;
    [SerializeField] private Color moonColor = new Color(0.55f, 0.62f, 0.85f);

    [Header("Sky")]
    [Tooltip("Skybox exposure at midday.")]
    [SerializeField] private float dayExposure = 1.1f;
    [Tooltip("Skybox exposure at deep night.")]
    [SerializeField] private float nightExposure = 0.35f;

    [Header("Ambient")]
    [Tooltip("Daytime ambient floor. The cycle uses the BRIGHTER of this and your scene's authored ambient, so day never comes out darker than the lighting you tuned.")]
    [SerializeField] private Color dayAmbient = new Color(0.82f, 0.83f, 0.85f);
    [SerializeField] private Color nightAmbient = new Color(0.68f, 0.75f, 0.92f);   // 2026-12-27: was 0.10 / 0.13 / 0.22, black since the exposure went down in November
    [Tooltip("Drive RenderSettings ambient by time of day. Disable to leave your existing ambient 100% untouched (sky + sun still animate).")]
    [SerializeField] private bool controlAmbient = true;

    [Header("Global Brightness")]
    [Tooltip("Overall daytime brightness multiplier on BOTH the sun and ambient. 1.0 = neutral; 1.12 ≈ +12%.")]
    [Range(0.5f, 2f)] [SerializeField] private float globalBrightness = 1.12f;

    [Header("Cycle")]
    [Tooltip("Hold the lighting at solar noon (midway between sunrise and sunset) instead of following the clock. Off again since 2026-12-27.")]
    [SerializeField] private bool lockToMidday = false;

    private SimulationTimeService _time;
    private Material _runtimeSky;
    private AmbientMode _prevAmbientMode;
    // Captured at Start from the scene you authored, so daytime preserves your look.
    private Color _dayAmbientTarget = Color.gray;
    private float _sunDayIntensity = 1.25f;
    private Color _sunDayColor = Color.white;
    private static readonly int TransitionID = Shader.PropertyToID("_CubemapTransition");
    private static readonly int ExposureID = Shader.PropertyToID("_Exposure");

    private void Start()
    {
        var ctx = FindAnyObjectByType<GameContext>();
        if (ctx != null) _time = ctx.TimeService;

        if (sun == null) sun = FindBrightestDirectional();

        // Capture the scene's AUTHORED lighting so daytime preserves the look you tuned —
        // the cycle only dims toward night; it never makes day darker than this.
        if (sun != null) { _sunDayIntensity = sun.intensity; _sunDayColor = sun.color; }
        else             { _sunDayIntensity = maxSunIntensity; _sunDayColor = noonSunColor; }
        Color authoredAmbient = RenderSettings.ambientLight;
        _dayAmbientTarget = Luminance(authoredAmbient) > Luminance(dayAmbient) ? authoredAmbient : dayAmbient;

        // Runtime copy so play-mode tweaks never dirty the shared asset on disk.
        // Prefer the explicitly-assigned material; otherwise drive whatever sky the
        // scene's Lighting settings already use.
        Material source = skyboxBlendMaterial != null ? skyboxBlendMaterial : RenderSettings.skybox;
        if (source != null)
        {
            _runtimeSky = new Material(source);
            RenderSettings.skybox = _runtimeSky;
        }

        if (controlAmbient)
        {
            _prevAmbientMode = RenderSettings.ambientMode;
            RenderSettings.ambientMode = AmbientMode.Flat;
        }

        Apply(CurrentHour());
    }

    private void Update()
    {
        // Read every frame so the sky stays smooth even at high TimeScale.
        Apply(CurrentHour());
        // Night by the CLOCK, even while the lighting is held at midday (guards' flashlights, 2026-12-17).
        IsNight = DayStrength(ClockHour()) < 0.35f;
    }

    /// <summary>True from dusk to dawn by the game clock (sunset / sunrise hours of this cycle), whether or not the lighting is
    /// locked to midday. Read by the guards' flashlights.</summary>
    public static bool IsNight { get; private set; }

    private float CurrentHour() => lockToMidday ? (nightFrom + nightTo) * 0.5f : ClockHour();

    // With the part of the minute, so shadows glide instead of stepping once a game minute (3 real seconds).
    private float ClockHour() => _time != null ? _time.Hour + (_time.Minute + _time.FractionOfMinute) / 60f : 12f;

    private void Apply(float hour)
    {
        // ── Sun arc ──────────────────────────────────────────────────────────
        // pitch: sunrise → 0 (rising on horizon), solar noon → 90 (overhead),
        // sunset → 180 (setting), then 180..360 through the night (below the horizon).
        // Fixed 2026-10-02: this used to be hardcoded to a 06:00/18:00 day, so with sunsetHour = 21 the sun sat BELOW the
        // horizon from 18:00 to 21:00 while still being lit (dayStrength > 0), lighting the warehouse from underneath and
        // throwing forklift/rack shadows UP the walls.
        float pitch = SunPitch(hour);
        if (sun != null)
            sun.transform.rotation = Quaternion.Euler(pitch, sunYaw, 0f);

        // Sun elevation 0..1 (1 = overhead, 0 = at/under horizon).
        float elevation = Mathf.Clamp01(Mathf.Sin(pitch * Mathf.Deg2Rad));

        // Day strength: 1 in full daylight, 0 in full night, smooth twilight ramp.
        float dayStrength = DayStrength(hour);

        // Direct sunlight fades out as the sun reaches the horizon and is OFF below it (no upward-pointing sun, no
        // shadows cast from underneath). The twilight glow comes from the sky + ambient, which keep using dayStrength.
        float aboveHorizon = Mathf.Clamp01(Mathf.Sin(pitch * Mathf.Deg2Rad) / 0.5f);    // gentle ramp: full strength only from ~30 degrees up, so low golden-hour sun is dim + soft

        if (sun != null)
        {
            sun.intensity = _sunDayIntensity * dayStrength * globalBrightness * aboveHorizon;
            sun.color = Color.Lerp(horizonSunColor, _sunDayColor, elevation);
            sun.enabled = dayStrength > 0.001f && aboveHorizon > 0.001f;
        }

        if (moon != null)
        {
            float nightStrength = 1f - dayStrength;
            moon.intensity = moonIntensity * nightStrength;
            moon.color = moonColor;
            moon.enabled = nightStrength > 0.02f;
        }

        // ── Sky crossfade: 0 = day cubemap (_Tex), 1 = night cubemap (_Tex_Blend) ──
        if (_runtimeSky != null)
        {
            if (_runtimeSky.HasProperty(TransitionID))
                _runtimeSky.SetFloat(TransitionID, 1f - dayStrength);
            if (_runtimeSky.HasProperty(ExposureID))
                _runtimeSky.SetFloat(ExposureID, Mathf.Lerp(nightExposure, dayExposure, dayStrength));
        }

        // ── Ambient ──────────────────────────────────────────────────────────
        if (controlAmbient)
        {
            UltraAmbient = Color.Lerp(nightAmbient, _dayAmbientTarget * globalBrightness, dayStrength);
            HasUltraAmbient = true;
            RenderSettings.ambientLight = Color.Lerp(nightAmbient, _dayAmbientTarget * globalBrightness * PresetAmbientMultiplier, dayStrength);
            _worldAmbient = RenderSettings.ambientLight;
        }
    }

    /// <summary>The ambient this frame WITHOUT the graphics-preset boost. The photo booth renders portraits with it so
    /// they look the same on every profile (ambient is global, so the Good/Toaster boost would otherwise lighten them).</summary>
    public static Color UltraAmbient;
    public static bool HasUltraAmbient;

    /// <summary>Daytime ambient multiplier set by the graphics preset. Good turns off the backdrop fill lights that
    /// Ultra relies on (BackdropDepthLighting) and averaged ~37% darker; GraphicsPresetManager sets 1.4 there so the
    /// two read alike. 1 = no change. Static so it survives the manager being re-applied.</summary>
    public static float PresetAmbientMultiplier = 1f;

    private float SunPitch(float hour) => DaylightRules.SunPitch(hour, nightFrom, nightTo, twilightHours);
    private float DayStrength(float hour) => DaylightRules.DayStrength(hour, nightFrom, nightTo, twilightHours);

    // Pictures drawn into a texture (avatar shop, negotiation, item creator) share the world's ambient and would turn dark blue at
    // night, so they get the daytime ambient. Not the game camera (save thumbnails), and not a studio that has set its own ambient.
    private Color _worldAmbient;
    private bool _previewLit;

    private void OnEnable()
    {
        RenderPipelineManager.beginCameraRendering += LightPreview;
        RenderPipelineManager.endCameraRendering += UnlightPreview;
    }

    private void LightPreview(ScriptableRenderContext _, Camera cam)
    {
        if (!controlAmbient || cam.targetTexture == null || cam.cameraType != CameraType.Game || cam.CompareTag("MainCamera") || MirrorEyes.IsEye(cam)) return;
        if (RenderSettings.ambientMode != AmbientMode.Flat || RenderSettings.ambientLight != _worldAmbient) return;
        RenderSettings.ambientLight = _dayAmbientTarget * globalBrightness * PresetAmbientMultiplier;
        _previewLit = true;
    }

    private void UnlightPreview(ScriptableRenderContext _, Camera cam)
    {
        if (!_previewLit) return;
        _previewLit = false;
        RenderSettings.ambientLight = _worldAmbient;
    }

    private void OnDisable()
    {
        RenderPipelineManager.beginCameraRendering -= LightPreview;
        RenderPipelineManager.endCameraRendering -= UnlightPreview;
        // Restore ambient mode if we changed it (e.g. on play-mode exit).
        if (controlAmbient) RenderSettings.ambientMode = _prevAmbientMode;
    }

    private static float Luminance(Color c) => 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b;

    private static Light FindBrightestDirectional()
    {
        Light best = null;
        foreach (var l in FindObjectsByType<Light>())
        {
            if (l.type != LightType.Directional) continue;
            if (best == null || l.intensity > best.intensity) best = l;
        }
        return best;
    }
}
