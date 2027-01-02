using System.Collections.Generic;
using GameCore.Building.Roof;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// Live overhead fire sprinkler system (2027-01-01).
/// Watches <see cref="FireService"/> for indoor fires, activates the nearest brass pendant sprinkler heads
/// mounted along the red ceiling pipes (<see cref="WarehouseCeiling.SprinklerHeads"/>), shoots conical water
/// sprays, drifting mist, bouncing floor splashes, looping spray audio, and lays down a glossy reflective
/// wet sheen (<c>Warehouse/WetFloorSheen</c> + global <c>_WhWetSpots</c> read by TugOld and AntiTileLit).
/// </summary>
public class FireSprinklerSystem : MonoBehaviour
{
    public static FireSprinklerSystem Instance { get; private set; }

    public const float ActivationRadius = 8.5f;   // metres from any burning square
    public const int MinHeadsActive = 2;          // always trigger at least the closest 2 heads
    public const int MaxWetZones = 12;
    public const float WetRadius = 6.2f;          // wet puddle/sheen radius under each active head
    public const float WetRampSeconds = 3.5f;     // how quickly surfaces get soaked
    public const float DrySeconds = 45f;          // how slowly surfaces dry back to matte after fire is out
    public const float PlayerLocalRadius = 5.0f;  // keep ripples, rebound drops & rack drips within 5 m of player
    private const int RipplePoolSize = 56;   // raindrops and everybody's feet

    private static readonly int IdWetSpots = Shader.PropertyToID("_WhWetSpots");
    private static readonly int IdWetCount = Shader.PropertyToID("_WhWetCount");
    private static readonly int IdWetness = Shader.PropertyToID("_Wetness");
    private static readonly int IdRippleActive = Shader.PropertyToID("_RippleActive");
    private static readonly int IdProgress = Shader.PropertyToID("_Progress");
    private static readonly int IdAlpha = Shader.PropertyToID("_Alpha");
    private static readonly int IdTopY = Shader.PropertyToID("_TopY");

    private sealed class RippleSlot
    {
        public GameObject go;
        public MeshRenderer mr;
        public Material mat;
        public float age;
        public float life;
        public float maxScale;
        public bool active;
    }

    private sealed class PendingDrop
    {
        public Vector3 landPos;
        public float timeLeft;
    }

    private sealed class Zone
    {
        public Vector3 headPos;
        public float floorY;
        public bool active;
        public float wetness;
        public GameObject root;
        public ParticleSystem spray;
        public ParticleSystem mist;
        public ParticleSystem splash;
        public MeshRenderer streamCone;
        public Material streamMat;
        public MeshRenderer sheen;
        public Material sheenMat;
    }

    private readonly List<Zone> _zones = new();
    private readonly Vector4[] _wetBuf = new Vector4[MaxWetZones];
    private Material _waterMat;
    private Material _mistMat;
    private Shader _sheenShader;
    private Shader _streamShader;
    private Shader _rippleShader;
    private Mesh _streamMesh;
    private readonly List<RippleSlot> _ripples = new(RipplePoolSize);
    private readonly List<PendingDrop> _pendingDrops = new(16);
    private readonly List<Bounds> _nearbyProps = new(16);
    private ParticleSystem _reboundPs;
    private ParticleSystem _dripPs;
    private sealed class Walker
    {
        public Vector3 last;
        public float next;
    }

    private readonly Dictionary<Animator, Walker> _walkers = new();
    private readonly LensRain _lens = new();
    private float _nextRippleAt;
    private float _nextDripAt;
    private float _nextPropScanAt;
    private AudioSource _audio;
    private AudioClip _sprayClip;
    private float _nextCheck;
    private float _audioVol;
    private Vector3? _manualTestPos;
    private bool _testAll;

    public bool IsSpraying { get; private set; }
    public int ActiveHeadCount { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
        Shader.SetGlobalInt(IdWetCount, 0);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        Ensure();
    }

    private static void OnSceneLoaded(Scene s, LoadSceneMode m) => Ensure();

    private static void Ensure()
    {
        if (Instance != null) return;
        if (SceneLookup.Grid == null) return;
        var go = new GameObject("FireSprinklerSystem");
        DontDestroyOnLoad(go);
        Instance = go.AddComponent<FireSprinklerSystem>();
    }

    /// <summary>Manually test sprinkler spray & wet sheen at a world position (or pass null to clear).</summary>
    public static void SetTestPoint(Vector3? worldPos)
    {
        Ensure();
        if (Instance != null) Instance._manualTestPos = worldPos;
    }

    /// <summary>Trigger or stop a full-warehouse sprinkler test (used by the wall-mounted SprinklerTestPanel).</summary>
    public static void SetTestAll(bool on)
    {
        Ensure();
        if (Instance != null) Instance._testAll = on;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
        foreach (var z in _zones)
        {
            if (z.root != null) Destroy(z.root);
            if (z.sheenMat != null) Destroy(z.sheenMat);
            if (z.streamMat != null) Destroy(z.streamMat);
        }
        _zones.Clear();
        _walkers.Clear();
        _lens.Dispose();
        if (_waterMat != null) Destroy(_waterMat);
        if (_mistMat != null) Destroy(_mistMat);
        if (_streamMesh != null) Destroy(_streamMesh);
        foreach (var rp in _ripples)
        {
            if (rp.go != null) Destroy(rp.go);
            if (rp.mat != null) Destroy(rp.mat);
        }
        _ripples.Clear();
        _pendingDrops.Clear();
        if (_reboundPs != null) Destroy(_reboundPs.gameObject);
        if (_dripPs != null) Destroy(_dripPs.gameObject);
        Shader.SetGlobalInt(IdWetCount, 0);
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) dt = Time.unscaledDeltaTime;

        if (Time.unscaledTime >= _nextCheck)
        {
            _nextCheck = Time.unscaledTime + 0.2f;
            EvaluateHeads();
        }

        // Ramp wetness up while spraying, dry slowly when stopped, and sync wet floor sheen visuals
        int wetCount = 0;
        int activeCount = 0;
        for (int i = _zones.Count - 1; i >= 0; i--)
        {
            var z = _zones[i];
            if (z.active)
            {
                activeCount++;
                z.wetness = Mathf.MoveTowards(z.wetness, 1f, dt / WetRampSeconds);
                SetEmitting(z.spray, true);
                SetEmitting(z.mist, true);
                SetEmitting(z.splash, true);
            }
            else
            {
                z.wetness = Mathf.MoveTowards(z.wetness, 0f, dt / DrySeconds);
                SetEmitting(z.spray, false);
                SetEmitting(z.mist, false);
                SetEmitting(z.splash, false);
            }

            if (z.streamMat != null)
            {
                float targetStream = z.active ? 0.52f : 0f;
                float curStream = Mathf.MoveTowards(z.streamMat.GetFloat("_Intensity"), targetStream, dt * (z.active ? 3.5f : 2.2f));
                z.streamMat.SetFloat("_Intensity", curStream);
                if (z.streamCone != null) z.streamCone.enabled = curStream > 0.01f;
            }

            if (z.sheenMat != null)
            {
                z.sheenMat.SetFloat(IdWetness, z.wetness);
                z.sheenMat.SetFloat(IdRippleActive, z.active ? 1f : 0f);
                z.sheen.enabled = z.wetness > 0.005f;
            }

            if (z.wetness > 0.005f && wetCount < MaxWetZones)
            {
                _wetBuf[wetCount++] = new Vector4(z.headPos.x, z.headPos.z, WetRadius, z.wetness);
            }

            // Clean up completely dried, inactive zones once all particles have vanished
            if (!z.active && z.wetness <= 0.001f && !AnyAlive(z))
            {
                if (z.root != null) Destroy(z.root);
                if (z.sheenMat != null) Destroy(z.sheenMat);
                if (z.streamMat != null) Destroy(z.streamMat);
                _zones.RemoveAt(i);
            }
        }

        for (int i = wetCount; i < MaxWetZones; i++) _wetBuf[i] = Vector4.zero;
        Shader.SetGlobalVectorArray(IdWetSpots, _wetBuf);
        Shader.SetGlobalInt(IdWetCount, wetCount);

        ActiveHeadCount = activeCount;
        IsSpraying = activeCount > 0;

        UpdatePlayerLocalRain(dt, IsSpraying, wetCount > 0);
        if (wetCount > 0 && _ripples.Count > 0) UpdateFeet(wetCount);
        else _walkers.Clear();
        _lens.Tick(ViewUnderSpray(), dt);
        UpdateAudio(IsSpraying, dt);
        if (IsSpraying && FireService.Burning && !FireService.State.OnRoof)
            SuppressFire(dt);
    }

    private void EvaluateHeads()
    {
        foreach (var z in _zones) z.active = false;

        var heads = WarehouseCeiling.SprinklerHeads;
        if (heads == null || heads.Count == 0) return;

        if (_testAll)
        {
            // Spread evenly across up to MaxWetZones sprinkler heads for a full-warehouse test
            int step = Mathf.Max(1, heads.Count / MaxWetZones);
            int added = 0;
            for (int i = 0; i < heads.Count && added < MaxWetZones; i += step)
            {
                var zone = FindOrCreateZone(heads[i]);
                if (zone != null) { zone.active = true; added++; }
            }
            return;
        }

        var targets = new List<Vector3>();
        if (_manualTestPos.HasValue)
        {
            targets.Add(_manualTestPos.Value);
        }
        else if (FireService.Burning && !FireService.State.OnRoof)
        {
            var grid = SceneLookup.On(FireService.State.level);
            if (grid != null)
            {
                foreach (var sq in FireService.State.squares)
                    targets.Add(grid.CellToWorld(sq.Cell));
            }
        }

        if (targets.Count == 0) return;

        // Collect all heads within ActivationRadius of any burning square
        var chosen = new HashSet<int>();
        var r2 = ActivationRadius * ActivationRadius;
        for (int i = 0; i < heads.Count; i++)
        {
            var h = heads[i];
            for (int t = 0; t < targets.Count; t++)
            {
                float dx = h.x - targets[t].x, dz = h.z - targets[t].z;
                if (dx * dx + dz * dz <= r2) { chosen.Add(i); break; }
            }
        }

        // Always activate at least the closest MinHeadsActive heads to the first fire square
        if (chosen.Count < MinHeadsActive && targets.Count > 0)
        {
            var ranked = new List<(int idx, float d2)>(heads.Count);
            var c = targets[0];
            for (int i = 0; i < heads.Count; i++)
            {
                float dx = heads[i].x - c.x, dz = heads[i].z - c.z;
                ranked.Add((i, dx * dx + dz * dz));
            }
            ranked.Sort((a, b) => a.d2.CompareTo(b.d2));
            for (int k = 0; k < ranked.Count && chosen.Count < MinHeadsActive; k++)
                chosen.Add(ranked[k].idx);
        }

        foreach (int idx in chosen)
        {
            if (idx < 0 || idx >= heads.Count) continue;
            var pos = heads[idx];
            var zone = FindOrCreateZone(pos);
            if (zone != null) zone.active = true;
        }
    }

    private Zone FindOrCreateZone(Vector3 headPos)
    {
        for (int i = 0; i < _zones.Count; i++)
            if ((_zones[i].headPos - headPos).sqrMagnitude < 0.04f)
                return _zones[i];

        if (_zones.Count >= MaxWetZones) return null;
        if (!EnsureAssets()) return null;

        float floorY = SecondFloor.GroundTop;
        var root = new GameObject("SprinklerZone") { layer = 2 };
        root.transform.SetParent(transform, false);

        var z = new Zone
        {
            headPos = headPos,
            floorY = floorY,
            active = true,
            wetness = 0f,
            root = root
        };

        float dropHeight = Mathf.Max(1.5f, headPos.y - floorY);

        // 1. Animated umbrella rain-stream cones (bright white at nozzle -> cyan streaks fading toward ground)
        var sGo = new GameObject("StreamCone") { layer = 2 };
        sGo.transform.SetParent(root.transform, false);
        sGo.transform.SetPositionAndRotation(headPos, Quaternion.identity);
        sGo.transform.localScale = new Vector3(1f, dropHeight, 1f);
        var smf = sGo.AddComponent<MeshFilter>();
        smf.sharedMesh = GetOrBuildStreamMesh();
        z.streamMat = new Material(_streamShader) { name = "SprinklerStreamMat" };
        z.streamMat.SetFloat("_Intensity", 0f);
        z.streamCone = sGo.AddComponent<MeshRenderer>();
        z.streamCone.sharedMaterial = z.streamMat;
        z.streamCone.shadowCastingMode = ShadowCastingMode.Off;
        z.streamCone.receiveShadows = false;
        z.streamCone.enabled = false;

        // The drops are drawn as long streaks that would trail up past the nozzle and the pipe: cut there
        _waterMat.SetFloat(IdTopY, headPos.y);
        _mistMat.SetFloat(IdTopY, headPos.y);

        // 2. Umbrella conical water spray droplets shooting outward & downward from the brass deflector
        z.spray = MakeSpray(root.transform, headPos, dropHeight);

        // 3. Overhead damp billowing mist cloud
        z.mist = MakeMist(root.transform, headPos, dropHeight);

        // 4. Bouncing floor splash droplets directly under the umbrella spray
        z.splash = MakeSplash(root.transform, new Vector3(headPos.x, floorY + 0.04f, headPos.z));

        // 4. Reflective wet floor sheen quad with animated raindrop ripples
        var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
        DestroyImmediate(q.GetComponent<Collider>());
        q.name = "WetFloorSheen";
        q.layer = 2;
        q.transform.SetParent(root.transform, false);
        q.transform.SetPositionAndRotation(new Vector3(headPos.x, floorY + 0.025f, headPos.z), Quaternion.Euler(90f, 0f, 0f));
        q.transform.localScale = new Vector3(WetRadius * 2f, WetRadius * 2f, 1f);
        z.sheenMat = new Material(_sheenShader) { name = "WetFloorSheenMat" };
        z.sheenMat.SetFloat(IdWetness, 0f);
        z.sheen = q.GetComponent<MeshRenderer>();
        z.sheen.sharedMaterial = z.sheenMat;
        z.sheen.shadowCastingMode = ShadowCastingMode.Off;
        z.sheen.receiveShadows = false;

        _zones.Add(z);
        return z;
    }

    private ParticleSystem MakeSpray(Transform parent, Vector3 headPos, float dropHeight)
    {
        var go = new GameObject("Spray") { layer = 2 };
        go.transform.SetParent(parent, false);
        go.transform.SetPositionAndRotation(headPos, Quaternion.Euler(90f, 0f, 0f)); // +Z points straight down
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.loop = true;
        main.duration = 2f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(dropHeight / 7.2f, dropHeight / 4.9f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(5.6f, 8.2f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.085f, 0.16f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.88f, 0.96f, 1f, 0.90f), new Color(0.45f, 0.84f, 0.98f, 0.72f));
        main.gravityModifier = 0.85f;
        main.maxParticles = 320;
        main.simulationSpace = ParticleSystemSimulationSpace.World;

        var em = ps.emission;
        em.rateOverTime = 200f;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.radius = 0.08f;
        shape.angle = 34f; // wide umbrella spray fan

        // Bright white foam at nozzle -> cyan rain -> increasingly translucent toward ground
        var col = ps.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(new Color(0.96f, 0.99f, 1f), 0f), new GradientColorKey(new Color(0.42f, 0.84f, 0.98f), 0.30f), new GradientColorKey(new Color(0.32f, 0.76f, 0.92f), 1f) },
            new[] { new GradientAlphaKey(0.95f, 0f), new GradientAlphaKey(0.68f, 0.32f), new GradientAlphaKey(0.24f, 0.72f), new GradientAlphaKey(0f, 1f) });
        col.color = g;

        var pr = go.GetComponent<ParticleSystemRenderer>();
        pr.sharedMaterial = _waterMat;
        pr.renderMode = ParticleSystemRenderMode.Stretch;
        pr.lengthScale = 5.4f;
        pr.velocityScale = 0.11f;
        pr.shadowCastingMode = ShadowCastingMode.Off;
        pr.receiveShadows = false;
        return ps;
    }

    private ParticleSystem MakeMist(Transform parent, Vector3 headPos, float dropHeight)
    {
        var go = new GameObject("Mist") { layer = 2 };
        go.transform.SetParent(parent, false);
        go.transform.SetPositionAndRotation(headPos + Vector3.down * (dropHeight * 0.42f), Quaternion.identity);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.loop = true;
        main.duration = 4f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(1.6f, 2.6f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.15f, 0.55f);
        main.startSize = new ParticleSystem.MinMaxCurve(1.6f, 2.9f);
        main.startColor = new Color(0.82f, 0.90f, 0.96f, 0.14f);
        main.maxParticles = 32;
        main.simulationSpace = ParticleSystemSimulationSpace.World;

        var em = ps.emission;
        em.rateOverTime = 12f;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.ConeVolume;   // angle 0 = a cylinder
        shape.angle = 0f;
        shape.radius = 2.8f;
        shape.radiusThickness = 1f;
        shape.length = dropHeight * 0.55f;
        shape.rotation = new Vector3(90f, 0f, 0f);              // its axis points down
        shape.position = new Vector3(0f, shape.length * 0.5f, 0f);

        var col = ps.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.25f), new GradientAlphaKey(0f, 1f) });
        col.color = g;

        var pr = go.GetComponent<ParticleSystemRenderer>();
        pr.sharedMaterial = _mistMat;
        pr.shadowCastingMode = ShadowCastingMode.Off;
        pr.receiveShadows = false;
        return ps;
    }

    private ParticleSystem MakeSplash(Transform parent, Vector3 floorPos)
    {
        var go = new GameObject("Splash") { layer = 2 };
        go.transform.SetParent(parent, false);
        go.transform.SetPositionAndRotation(floorPos, Quaternion.Euler(-90f, 0f, 0f)); // +Z points up
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.loop = true;
        main.duration = 2f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.22f, 0.42f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.9f, 1.9f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.11f);
        main.startColor = new Color(0.86f, 0.94f, 1f, 0.65f);
        main.gravityModifier = 1.6f;
        main.maxParticles = 90;
        main.simulationSpace = ParticleSystemSimulationSpace.World;

        var em = ps.emission;
        em.rateOverTime = 55f;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = WetRadius * 0.72f;

        var pr = go.GetComponent<ParticleSystemRenderer>();
        pr.sharedMaterial = _waterMat;
        pr.shadowCastingMode = ShadowCastingMode.Off;
        pr.receiveShadows = false;
        return ps;
    }

    private static void SetEmitting(ParticleSystem ps, bool emit)
    {
        if (ps == null) return;
        var em = ps.emission;
        em.enabled = emit;
        if (emit && !ps.isPlaying) ps.Play();
    }

    private static bool AnyAlive(Zone z) =>
        (z.spray != null && z.spray.particleCount > 0) ||
        (z.mist != null && z.mist.particleCount > 0) ||
        (z.splash != null && z.splash.particleCount > 0);

    private void SuppressFire(float dt)
    {
        var grid = SceneLookup.On(FireService.State.level);
        if (grid == null) return;
        foreach (var sq in FireService.State.squares)
        {
            var wp = grid.CellToWorld(sq.Cell);
            for (int i = 0; i < _zones.Count; i++)
            {
                var z = _zones[i];
                if (!z.active) continue;
                float dx = wp.x - z.headPos.x, dz = wp.z - z.headPos.z;
                if (dx * dx + dz * dz <= WetRadius * WetRadius)
                {
                    sq.left = Mathf.Max(0.25f, sq.left - dt * 0.06f); // slows fire gently while drenched
                    break;
                }
            }
        }
    }

    private bool EnsureAssets()
    {
        if (_waterMat == null)
        {
            var wSh = Resources.Load<Shader>("Campaign/Look/SprinklerWater");
            if (wSh == null) return false;
            _waterMat = new Material(wSh) { name = "SprinklerWaterMat" };
            _waterMat.SetColor("_BaseColor", new Color(0.66f, 0.80f, 0.94f, 0.62f));
            _waterMat.SetFloat("_Brightness", 0.95f);
        }
        if (_mistMat == null)
        {
            var wSh = Resources.Load<Shader>("Campaign/Look/SprinklerWater");
            if (wSh == null) return false;
            _mistMat = new Material(wSh) { name = "SprinklerMistMat" };
            _mistMat.SetColor("_BaseColor", new Color(0.68f, 0.79f, 0.90f, 0.18f));
            _mistMat.SetFloat("_Brightness", 1.05f);
        }
        if (_sheenShader == null)
        {
            _sheenShader = Resources.Load<Shader>("Campaign/Look/WetFloorSheen");
            if (_sheenShader == null) return false;
        }
        if (_streamShader == null)
        {
            _streamShader = Resources.Load<Shader>("Campaign/Look/SprinklerStream");
            if (_streamShader == null) return false;
        }
        if (_rippleShader == null)
        {
            _rippleShader = Resources.Load<Shader>("Campaign/Look/SprinklerRipple");
            if (_rippleShader == null) return false;
        }
        return true;
    }

    // ── Lightweight 5 m player-local raindrop ripples, rebound pop-up drops & rack/equipment drips ─────────

    private void UpdatePlayerLocalRain(float dt, bool spraying, bool anyWet)
    {
        // Advance active expanding puddle ripples
        for (int i = 0; i < _ripples.Count; i++)
        {
            var rp = _ripples[i];
            if (!rp.active) continue;
            rp.age += dt;
            if (rp.age >= rp.life)
            {
                rp.active = false;
                rp.mr.enabled = false;
                continue;
            }
            float p = rp.age / rp.life;
            rp.mat.SetFloat(IdProgress, p);
            float sc = Mathf.Lerp(0.08f, rp.maxScale, p);
            rp.go.transform.localScale = new Vector3(sc, sc, 1f);
        }

        // Advance scheduled ripple+rebound impacts from falling rack/equipment drips
        for (int i = _pendingDrops.Count - 1; i >= 0; i--)
        {
            var pd = _pendingDrops[i];
            pd.timeLeft -= dt;
            if (pd.timeLeft <= 0f)
            {
                SpawnImpact(pd.landPos, 0.34f, 0.42f);
                _pendingDrops.RemoveAt(i);
            }
        }

        if (!spraying && !anyWet) return;
        if (!EnsureAssets()) return;
        EnsurePlayerLocalEffects();

        var center = PlayerWorldPoint();
        float floorY = SecondFloor.GroundTop;

        // 1. Random raindrops hitting the ground around the player (within 5 m)
        if (spraying && Time.unscaledTime >= _nextRippleAt)
        {
            _nextRippleAt = Time.unscaledTime + Random.Range(0.07f, 0.21f);
            float ang = Random.Range(0f, Mathf.PI * 2f);
            float rad = Mathf.Sqrt(Random.value) * PlayerLocalRadius;
            var hit = new Vector3(center.x + Mathf.Cos(ang) * rad, floorY, center.z + Mathf.Sin(ang) * rad);
            SpawnImpact(hit, Random.Range(0.32f, 0.58f), Random.Range(0.38f, 0.56f));
        }

        // 2. Small drips falling off nearby racking & equipment (within 5 m)
        if (Time.unscaledTime >= _nextPropScanAt)
        {
            _nextPropScanAt = Time.unscaledTime + 0.65f;
            ScanNearbyProps(center);
        }
        if (_nearbyProps.Count > 0 && Time.unscaledTime >= _nextDripAt)
        {
            float lo = spraying ? 0.08f : 0.28f;
            float hi = spraying ? 0.22f : 0.65f;
            _nextDripAt = Time.unscaledTime + Random.Range(lo, hi);

            var b = _nearbyProps[Random.Range(0, _nearbyProps.Count)];
            float dx = Random.Range(b.min.x, b.max.x);
            float dz = Random.Range(b.min.z, b.max.z);
            float minEdgeY = Mathf.Max(floorY + 0.45f, b.min.y + 0.35f);
            float maxEdgeY = Mathf.Max(minEdgeY + 0.1f, b.max.y - 0.08f);
            float dy = Random.Range(minEdgeY, maxEdgeY);
            var start = new Vector3(dx, dy, dz);

            float fallDist = Mathf.Max(0.25f, dy - floorY);
            float g = 9.81f * 1.15f;
            float fallTime = Mathf.Sqrt(2f * fallDist / g);

            var ep = new ParticleSystem.EmitParams
            {
                position = start,
                velocity = new Vector3(Random.Range(-0.08f, 0.08f), -0.35f, Random.Range(-0.08f, 0.08f)),
                startSize = Random.Range(0.045f, 0.075f),
                startLifetime = fallTime,
                startColor = new Color(0.84f, 0.94f, 1f, 0.82f)
            };
            _dripPs.Emit(ep, 1);

            if (_pendingDrops.Count < 16)
                _pendingDrops.Add(new PendingDrop { landPos = new Vector3(dx, floorY, dz), timeLeft = fallTime });
        }
    }

    private void SpawnImpact(Vector3 floorPos, float maxScale, float peakAlpha, bool splash = true, float life = 0f)
    {
        // Subtle expanding ripple ring from fixed pool
        for (int i = 0; i < _ripples.Count; i++)
        {
            var rp = _ripples[i];
            if (rp.active) continue;
            rp.active = true;
            rp.age = 0f;
            rp.life = life > 0f ? life : Random.Range(0.45f, 0.68f);
            rp.maxScale = maxScale;
            rp.go.transform.SetPositionAndRotation(new Vector3(floorPos.x, floorPos.y + 0.032f, floorPos.z), Quaternion.Euler(90f, 0f, 0f));
            rp.go.transform.localScale = new Vector3(0.08f, 0.08f, 1f);
            rp.mat.SetFloat(IdProgress, 0f);
            rp.mat.SetFloat(IdAlpha, peakAlpha);
            rp.mr.enabled = true;
            break;
        }

        // Tiny rebounding water drop that pops straight up out of the puddle & falls back down
        if (splash && _reboundPs != null)
        {
            var ep = new ParticleSystem.EmitParams
            {
                position = new Vector3(floorPos.x, floorPos.y + 0.05f, floorPos.z),
                velocity = new Vector3(Random.Range(-0.22f, 0.22f), Random.Range(1.25f, 1.95f), Random.Range(-0.22f, 0.22f)),
                startSize = Random.Range(0.042f, 0.072f),
                startLifetime = Random.Range(0.28f, 0.42f),
                startColor = new Color(0.90f, 0.97f, 1f, 0.90f)
            };
            _reboundPs.Emit(ep, 1);

            // Occasional secondary tiny crown droplet
            if (Random.value < 0.45f)
            {
                ep.velocity = new Vector3(Random.Range(-0.38f, 0.38f), Random.Range(0.85f, 1.35f), Random.Range(-0.38f, 0.38f));
                ep.startSize = Random.Range(0.028f, 0.048f);
                ep.startLifetime = Random.Range(0.20f, 0.32f);
                _reboundPs.Emit(ep, 1);
            }
        }
    }

    private void ScanNearbyProps(Vector3 center)
    {
        _nearbyProps.Clear();
        float r2 = (PlayerLocalRadius + 1.2f) * (PlayerLocalRadius + 1.2f);
        foreach (var po in PlacedObjectRegistry.All)
        {
            if (po == null || po.data == null) continue;
            string cat = po.data.category;
            if (cat != "Racking" && cat != "Equipment" && cat != "Office Furniture" && cat != "MHE") continue;
            var p = po.transform.position;
            float dx = p.x - center.x, dz = p.z - center.z;
            if (dx * dx + dz * dz > r2) continue;
            var r = po.GetComponentInChildren<MeshRenderer>();
            if (r == null || !r.enabled) continue;
            _nearbyProps.Add(r.bounds);
            if (_nearbyProps.Count >= 16) break;
        }
    }

    private Vector3 PlayerWorldPoint()
    {
        if (JumpInPlayer.IsActive) return JumpInPlayer.Feet;
        var cam = Camera.main;
        if (cam != null) return new Vector3(cam.transform.position.x, SecondFloor.GroundTop, cam.transform.position.z);
        return Vector3.zero;
    }

    /// <summary>Rings and a little splash under everybody's feet on a soaked floor: a step at a time walking, now and then standing.</summary>
    private void UpdateFeet(int wetCount)
    {
        var boss = JumpInPlayer.Body;
        if (boss != null) Feet(boss, wetCount);
        var people = DuckUnder.Everybody;
        for (int i = 0; i < people.Count; i++)
        {
            var person = people[i];
            if (person != null && person.Body != boss && person.OnFoot) Feet(person.Body, wetCount);
        }
    }

    private void Feet(Animator body, int wetCount)
    {
        if (body == null || !body.isActiveAndEnabled) return;
        var at = body.transform.position;
        float floorY = SecondFloor.GroundTop;
        if (Mathf.Abs(at.y - floorY) > 0.6f || !WetAt(at, wetCount)) return;

        if (!_walkers.TryGetValue(body, out var w)) _walkers[body] = w = new Walker { last = at };
        bool stepped = (at - w.last).sqrMagnitude > 0.45f * 0.45f;
        if (!stepped && (Time.timeScale <= 0f || Time.unscaledTime < w.next)) return;
        w.last = at;
        w.next = Time.unscaledTime + Random.Range(0.55f, 1.1f);

        var left = body.isHuman ? body.GetBoneTransform(HumanBodyBones.LeftFoot) : null;
        var right = body.isHuman ? body.GetBoneTransform(HumanBodyBones.RightFoot) : null;
        if (left == null || right == null) { SpawnImpact(new Vector3(at.x, floorY, at.z), 1.2f, 0.85f, stepped, 0.8f); return; }

        if (stepped)
        {
            var down = left.position.y <= right.position.y ? left.position : right.position;   // the foot that just landed
            SpawnImpact(new Vector3(down.x, floorY, down.z), Random.Range(1.15f, 1.5f), 0.95f, true, 0.85f);
        }
        else
        {
            var foot = Random.value < 0.5f ? left.position : right.position;
            SpawnImpact(new Vector3(foot.x, floorY, foot.z), Random.Range(0.85f, 1.15f), 0.8f, false, 0.8f);
        }
    }

    private bool WetAt(Vector3 at, int wetCount)
    {
        for (int i = 0; i < wetCount; i++)
        {
            var spot = _wetBuf[i];
            float dx = at.x - spot.x, dz = at.z - spot.y, r = spot.z * 0.85f;
            if (spot.w > 0.15f && dx * dx + dz * dz <= r * r) return true;
        }
        return false;
    }

    /// <summary>The boss on foot stands in the spray, or the overhead camera is down among the falling water.</summary>
    private bool ViewUnderSpray()
    {
        var cam = Camera.main;
        if (cam == null) return false;
        var at = JumpInPlayer.IsActive ? JumpInPlayer.Feet : cam.transform.position;
        foreach (var z in _zones)
        {
            if (!z.active || at.y > z.headPos.y) continue;
            float dx = at.x - z.headPos.x, dz = at.z - z.headPos.z;
            if (dx * dx + dz * dz <= WetRadius * WetRadius * 0.6f) return true;
        }
        return false;
    }

    private void EnsurePlayerLocalEffects()
    {
        if (_ripples.Count == 0)
        {
            for (int i = 0; i < RipplePoolSize; i++)
            {
                var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
                DestroyImmediate(q.GetComponent<Collider>());
                q.name = "RainRipple";
                q.layer = 2;
                q.transform.SetParent(transform, false);
                var mr = q.GetComponent<MeshRenderer>();
                var mat = new Material(_rippleShader) { name = "SprinklerRippleMat" };
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                mr.enabled = false;
                _ripples.Add(new RippleSlot { go = q, mr = mr, mat = mat });
            }
        }

        if (_reboundPs == null)
        {
            var go = new GameObject("ReboundDrops") { layer = 2 };
            go.transform.SetParent(transform, false);
            _reboundPs = go.AddComponent<ParticleSystem>();
            _reboundPs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = _reboundPs.main;
            main.loop = false;
            main.playOnAwake = false;
            main.gravityModifier = 1.6f;
            main.maxParticles = 60;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = _reboundPs.emission;
            em.enabled = false;
            var pr = go.GetComponent<ParticleSystemRenderer>();
            pr.sharedMaterial = _waterMat;
            pr.shadowCastingMode = ShadowCastingMode.Off;
            pr.receiveShadows = false;
            _reboundPs.Play();
        }

        if (_dripPs == null)
        {
            var go = new GameObject("RackDrips") { layer = 2 };
            go.transform.SetParent(transform, false);
            _dripPs = go.AddComponent<ParticleSystem>();
            _dripPs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = _dripPs.main;
            main.loop = false;
            main.playOnAwake = false;
            main.gravityModifier = 1.15f;
            main.maxParticles = 64;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = _dripPs.emission;
            em.enabled = false;
            var pr = go.GetComponent<ParticleSystemRenderer>();
            pr.sharedMaterial = _waterMat;
            pr.renderMode = ParticleSystemRenderMode.Stretch;
            pr.lengthScale = 2.6f;
            pr.velocityScale = 0.06f;
            pr.shadowCastingMode = ShadowCastingMode.Off;
            pr.receiveShadows = false;
            _dripPs.Play();
        }
    }

    // Builds two layered umbrella cones (outer wide spray + inner tighter core) with UV.y = 1 at nozzle, 0 at floor.
    private Mesh GetOrBuildStreamMesh()
    {
        if (_streamMesh != null) return _streamMesh;
        var v = new List<Vector3>();
        var uv = new List<Vector2>();
        var col = new List<Color>();
        var tris = new List<int>();

        void AddCone(float rTop, float rBot, float alpha, float uvOffset, int segs)
        {
            int start = v.Count;
            for (int i = 0; i <= segs; i++)
            {
                float u = i / (float)segs;
                float a = u * Mathf.PI * 2f;
                float ca = Mathf.Cos(a), sa = Mathf.Sin(a);
                // Slightly bowed parabolic water arc between top (0) and floor (-1)
                v.Add(new Vector3(ca * rTop, 0f, sa * rTop));
                uv.Add(new Vector2(u + uvOffset, 1f));
                col.Add(new Color(1f, 1f, 1f, alpha));

                v.Add(new Vector3(ca * rBot, -0.45f, sa * rBot));
                uv.Add(new Vector2(u + uvOffset, 0.55f));
                col.Add(new Color(1f, 1f, 1f, alpha * 0.85f));

                v.Add(new Vector3(ca * (rBot * 1.18f), -1f, sa * (rBot * 1.18f)));
                uv.Add(new Vector2(u + uvOffset, 0f));
                col.Add(new Color(1f, 1f, 1f, alpha * 0.55f));
            }
            for (int i = 0; i < segs; i++)
            {
                int k = start + i * 3;
                // Upper band
                tris.Add(k); tris.Add(k + 3); tris.Add(k + 1);
                tris.Add(k + 1); tris.Add(k + 3); tris.Add(k + 4);
                // Lower band
                tris.Add(k + 1); tris.Add(k + 4); tris.Add(k + 2);
                tris.Add(k + 2); tris.Add(k + 4); tris.Add(k + 5);
            }
        }

        AddCone(0.11f, 2.35f, 0.92f, 0.0f, 24);  // outer wide rain fan
        AddCone(0.08f, 1.35f, 0.80f, 0.37f, 18); // inner denser jet cone

        _streamMesh = new Mesh { name = "SprinklerStreamCone" };
        _streamMesh.SetVertices(v);
        _streamMesh.SetUVs(0, uv);
        _streamMesh.SetColors(col);
        _streamMesh.SetTriangles(tris, 0);
        _streamMesh.RecalculateBounds();
        return _streamMesh;
    }

    private void UpdateAudio(bool playing, float dt)
    {
        float target = playing ? 0.34f : 0f;
        _audioVol = Mathf.MoveTowards(_audioVol, target, dt * (playing ? 1.5f : 0.6f));
        if (_audioVol <= 0.002f)
        {
            if (_audio != null && _audio.isPlaying) _audio.Stop();
            return;
        }
        if (_audio == null)
        {
            // Load the downloaded public-domain rain loop (Wikimedia Commons Rain_(1).ogg); fallback to synthesized clip
            _sprayClip = Resources.Load<AudioClip>("Campaign/Look/SprinklerRain");
            if (_sprayClip == null) _sprayClip = BuildSprayClip();
            _audio = gameObject.AddComponent<AudioSource>();
            _audio.clip = _sprayClip;
            _audio.loop = true;
            _audio.spatialBlend = 0f;
            _audio.playOnAwake = false;
        }
        _audio.volume = _audioVol;
        if (!_audio.isPlaying) _audio.Play();
    }

    // Synthesizes a clean looping sprinkler hiss + gentle water patter clip
    private static AudioClip BuildSprayClip()
    {
        const int rate = 22050;
        const int len = rate * 2;
        var data = new float[len];
        var rng = new System.Random(1017);
        float lp = 0f, prev = 0f;
        for (int i = 0; i < len; i++)
        {
            float w = (float)(rng.NextDouble() * 2.0 - 1.0);
            lp = lp * 0.62f + w * 0.38f;
            float hp = lp - prev * 0.45f;
            prev = lp;
            // Subtle patter flutter so it sounds like real water spray instead of static
            float mod = 0.85f + 0.15f * Mathf.Sin(i * 0.0031f);
            data[i] = Mathf.Clamp(hp * 0.55f * mod, -1f, 1f);
        }
        var clip = AudioClip.Create("SprinklerSpray", len, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }
}
