using UnityEngine;

/// <summary>
/// Visual damage effects + pro world-space health bar for a reach truck (2026-12-30).
/// Every particle system uses <c>useUnscaledTime = true</c> so flames, smoke, steam, embers, sparks,
/// and dust all animate smoothly even while the game is paused in V mode (timeScale = 0).
/// </summary>
[DisallowMultipleComponent]
public sealed class ReachTruckDamageFX : MonoBehaviour
{
    private static readonly Vector3 SmokeLocal = new(0f, 1.05f, 0.35f);   // battery compartment
    private static readonly Vector3 FireLocal = new(0f, 0.85f, 0.25f);
    private static readonly Vector3 BarLocalOffset = new(0f, 3.15f, -0.10f); // floats cleanly above the cage/mast area

    private static Material s_glowMat, s_softMat, s_sootMat, s_barBgMat, s_barFillMat, s_barBorderMat;

    private MachineCondition _cond;
    private ParticleSystem _steam, _smoke, _embers, _flames, _fireSmoke;
    private Light _fireLight;
    private GameObject _sootRoot;
    private Renderer[] _sootRenderers;
    private bool _onFire;

    // World-space floating health bar
    private Transform _barRoot;
    private Transform _barFill;
    private Renderer _barFillRend;
    private TextMesh _barText;
    private Camera _cam;
    private bool _forceShowBar;
    private float _barShownHp = 1f;
    private MaterialPropertyBlock _mpb;

    public bool OnFire => _onFire;

    // The box behind the label, and the earthquake when something is hit.
    private Transform _panel;
    private Mesh _panelMesh;
    private TextMesh _barShadow;
    private float _panelWidth, _shake;
    private bool _burning;   // the fire system has a fire on this truck
    public bool Burning => _burning;
    public void Shake(float strength01) => _shake = Mathf.Max(_shake, Mathf.Lerp(0.55f, 1f, strength01));

    /// <summary>The forks break off and clang to the floor.</summary>
    public void SnapForks()
    {
        if (_cond == null || _cond.ForksOff) return;
        var forks = FindDeep(transform, "Forks");
        if (forks == null) return;
        var lying = FallingForks.From(forks, -transform.forward, transform.position.y);
        _cond.SnapForks(lying);
        SystemsLogWindow.Log($"The forks snapped off {name}!");
    }

    /// <summary>Health gone: a small blast, a big cloud of smoke to the roof, and the truck burns.</summary>
    public void Explode(float ceilingY)
    {
        Vector3 at = transform.position;
        Vector3 core = transform.TransformPoint(SmokeLocal);
        for (int i = 0; i < 5; i++) SpawnImpact(core, (Random.onUnitSphere + Vector3.up * 0.7f).normalized, 1f, hard: true);
        ForkliftSmokeCloud.Spawn(at, ceilingY, SoftMat());
        var flash = new GameObject("[RT_Flash]").AddComponent<Light>();
        flash.transform.position = core + Vector3.up * 0.5f;
        flash.type = LightType.Point; flash.color = new Color(1f, 0.6f, 0.2f); flash.range = 14f; flash.intensity = 14f;
        Destroy(flash.gameObject, 0.18f);
        Ignite();
        _burning = FireService.StartOnMachine(at);
        Shake(1f);
    }

    private static Transform FindDeep(Transform root, string name)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name == name) return t;
        return null;
    }
    public void SetDriving(bool driving) => _forceShowBar = driving;

    public static ReachTruckDamageFX Attach(GameObject truck)
    {
        if (truck == null) return null;
        var fx = truck.GetComponent<ReachTruckDamageFX>();
        return fx != null ? fx : truck.AddComponent<ReachTruckDamageFX>();
    }

    private void Awake()
    {
        _cond = GetComponentInParent<MachineCondition>();
        _mpb = new MaterialPropertyBlock();

        // Steam (starts light around 25% damage)
        _steam = MakeSmoke("[RT_Steam]", SmokeLocal + new Vector3(0.08f, 0.05f, -0.05f),
            new Color(0.92f, 0.94f, 0.96f, 0.42f), 0.22f, 0.55f, speedMax: 1.4f, lift: -0.18f);

        // Black smoke (thickens from 35% damage up)
        _smoke = MakeSmoke("[RT_DamageSmoke]", SmokeLocal,
            new Color(0.08f, 0.08f, 0.08f, 0.72f), 0.35f, 0.95f, speedMax: 1.35f, lift: -0.14f);

        // Rising glowing embers (when heavily damaged >= 65% or on fire)
        _embers = MakeEmbers("[RT_Embers]", SmokeLocal);

        // Black soot decals around the battery compartment
        BuildSoot();

        // World-space floating health bar above the forklift
        BuildHealthBar();
    }

    private void BuildSoot()
    {
        _sootRoot = new GameObject("[RT_Soot]");
        _sootRoot.transform.SetParent(transform, false);
        var mat = SootMat();

        var placements = new (Vector3 pos, Vector3 rot, Vector3 scale)[]
        {
            // Left & right battery compartment sides
            (new Vector3(0.56f, 0.68f, 0.12f), new Vector3(0f, 90f, 0f), new Vector3(0.95f, 0.85f, 1f)),
            (new Vector3(-0.56f, 0.68f, 0.12f), new Vector3(0f, -90f, 0f), new Vector3(0.95f, 0.85f, 1f)),
            // Rear face
            (new Vector3(0f, 0.72f, 0.96f), new Vector3(0f, 0f, 0f), new Vector3(1.0f, 0.88f, 1f)),
            // Top rim around compartment
            (new Vector3(0f, 1.07f, 0.35f), new Vector3(90f, 0f, 0f), new Vector3(1.05f, 1.05f, 1f)),
        };

        _sootRenderers = new Renderer[placements.Length];
        for (int i = 0; i < placements.Length; i++)
        {
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(q.GetComponent<Collider>());
            q.name = $"Soot_{i}";
            q.transform.SetParent(_sootRoot.transform, false);
            q.transform.localPosition = placements[i].pos;
            q.transform.localRotation = Quaternion.Euler(placements[i].rot);
            q.transform.localScale = placements[i].scale;
            var r = q.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            _sootRenderers[i] = r;
        }
        _sootRoot.SetActive(false);
    }

    private void BuildHealthBar()
    {
        _barRoot = new GameObject("[RT_HealthBar]").transform;
        _barRoot.SetParent(transform, false);
        _barRoot.localPosition = BarLocalOffset;

        // Outer sleek metallic-dark border
        var border = GameObject.CreatePrimitive(PrimitiveType.Quad);
        Destroy(border.GetComponent<Collider>());
        border.name = "Border";
        border.transform.SetParent(_barRoot, false);
        border.transform.localPosition = new Vector3(0f, 0f, 0.01f);
        border.transform.localScale = new Vector3(1.48f, 0.24f, 1f);
        var br = border.GetComponent<Renderer>();
        br.sharedMaterial = BarBorderMat();
        br.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        // Dark recessed track background
        var bg = GameObject.CreatePrimitive(PrimitiveType.Quad);
        Destroy(bg.GetComponent<Collider>());
        bg.name = "Background";
        bg.transform.SetParent(_barRoot, false);
        bg.transform.localPosition = new Vector3(0f, 0f, 0.005f);
        bg.transform.localScale = new Vector3(1.40f, 0.16f, 1f);
        var bgr = bg.GetComponent<Renderer>();
        bgr.sharedMaterial = BarBgMat();
        bgr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        // Smooth colored fill bar (left-aligned pivot via wrapper)
        var fillPivot = new GameObject("FillPivot").transform;
        fillPivot.SetParent(_barRoot, false);
        fillPivot.localPosition = new Vector3(-0.70f, 0f, 0f);
        _barFill = fillPivot;

        var fill = GameObject.CreatePrimitive(PrimitiveType.Quad);
        Destroy(fill.GetComponent<Collider>());
        fill.name = "Fill";
        fill.transform.SetParent(fillPivot, false);
        fill.transform.localPosition = new Vector3(0.70f, 0f, 0f);
        fill.transform.localScale = new Vector3(1.40f, 0.16f, 1f);
        _barFillRend = fill.GetComponent<Renderer>();
        _barFillRend.sharedMaterial = BarFillMat();
        _barFillRend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        // Crisp floating label above the bar
        var textGo = new GameObject("Label");
        textGo.transform.SetParent(_barRoot, false);
        textGo.transform.localPosition = new Vector3(0f, 0.22f, 0f);
        textGo.transform.localScale = Vector3.one * 0.08f;
        _barText = textGo.AddComponent<TextMesh>();
        _barText.alignment = TextAlignment.Center;
        _barText.anchor = TextAnchor.MiddleCenter;
        _barText.fontSize = 36;
        _barText.fontStyle = FontStyle.Bold;
        _barText.color = Color.white;
        _barText.text = "REACH TRUCK 100%";

        // A dark copy just behind, so white letters read on the pale box.
        var shadowGo = Instantiate(textGo, _barRoot);
        shadowGo.name = "LabelShadow";
        shadowGo.transform.localPosition = new Vector3(0.014f, 0.206f, 0.002f);
        _barShadow = shadowGo.GetComponent<TextMesh>();
        _barShadow.color = new Color(0f, 0f, 0f, 0.8f);

        var panelGo = new GameObject("Panel");
        _panel = panelGo.transform;
        _panel.SetParent(_barRoot, false);
        _panel.localPosition = new Vector3(0f, 0.12f, 0.02f);
        _panelMesh = new Mesh { name = "RT_Panel" };
        panelGo.AddComponent<MeshFilter>().sharedMesh = _panelMesh;
        var pr = panelGo.AddComponent<MeshRenderer>();
        pr.sharedMaterial = MakeSolidMat(new Color(1f, 1f, 1f, 0.25f));
        pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        BuildPanel(1.75f);

        pr.sortingOrder = 0;
        br.sortingOrder = 1; bgr.sortingOrder = 2; _barFillRend.sortingOrder = 3;
        shadowGo.GetComponent<MeshRenderer>().sortingOrder = 4;
        textGo.GetComponent<MeshRenderer>().sortingOrder = 5;

        _barRoot.gameObject.SetActive(false);
    }

    /// <summary>A flat box with rounded corners, 0.62 m tall and as wide as asked.</summary>
    private void BuildPanel(float width)
    {
        _panelWidth = width;
        const float height = 0.62f, radius = 0.14f;
        const int steps = 6;
        var v = new System.Collections.Generic.List<Vector3> { Vector3.zero };
        for (int corner = 0; corner < 4; corner++)
        {
            float cx = (corner == 0 || corner == 3 ? 1f : -1f) * (width * 0.5f - radius);
            float cy = (corner < 2 ? 1f : -1f) * (height * 0.5f - radius);
            for (int i = 0; i <= steps; i++)
            {
                float a = (corner + i / (float)steps) * Mathf.PI * 0.5f;
                v.Add(new Vector3(cx + Mathf.Cos(a) * radius, cy + Mathf.Sin(a) * radius, 0f));
            }
        }
        int rim = v.Count - 1;
        var t = new int[rim * 3];
        for (int i = 0; i < rim; i++) { t[i * 3] = 0; t[i * 3 + 1] = 1 + (i + 1) % rim; t[i * 3 + 2] = 1 + i; }
        var colors = new Color[v.Count];
        for (int i = 0; i < colors.Length; i++) colors[i] = Color.white;
        _panelMesh.Clear();
        _panelMesh.SetVertices(v);
        _panelMesh.colors = colors;
        _panelMesh.triangles = t;
        _panelMesh.RecalculateBounds();
    }

    public void Ignite()
    {
        if (_onFire) return;
        _onFire = true;

        var root = new GameObject("[RT_Fire]").transform;
        root.SetParent(transform, false);
        root.localPosition = FireLocal;

        _fireLight = root.gameObject.AddComponent<Light>();
        _fireLight.type = LightType.Point;
        _fireLight.color = new Color(1f, 0.45f, 0.1f);
        _fireLight.range = 7.5f;
        _fireLight.intensity = 4.2f;
        _fireLight.shadows = LightShadows.None;

        var fGo = new GameObject("Flames");
        fGo.transform.SetParent(root, false);
        fGo.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
        _flames = fGo.AddComponent<ParticleSystem>();
        _flames.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var m = _flames.main;
        m.loop = true;
        m.useUnscaledTime = true;
        m.startLifetime = new ParticleSystem.MinMaxCurve(0.32f, 0.62f);
        m.startSpeed = new ParticleSystem.MinMaxCurve(1.1f, 2.4f);
        m.startSize = new ParticleSystem.MinMaxCurve(0.30f, 0.65f);
        m.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.92f, 0.30f, 1f), new Color(1f, 0.28f, 0.02f, 0.95f));
        m.gravityModifier = -0.35f;
        m.simulationSpace = ParticleSystemSimulationSpace.World;
        m.maxParticles = 240;
        var e = _flames.emission;
        e.rateOverTime = 36f;
        var s = _flames.shape;
        s.shapeType = ParticleSystemShapeType.Cone;
        s.angle = 24f;
        s.radius = 0.30f;
        var col = _flames.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(new Color(1f, 0.88f, 0.30f), 0f), new GradientColorKey(new Color(0.95f, 0.20f, 0.02f), 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
        fGo.GetComponent<ParticleSystemRenderer>().sharedMaterial = GlowMat();
        _flames.Play();

        _fireSmoke = MakeSmoke("[RT_FireSmoke]", FireLocal + Vector3.up * 0.42f,
            new Color(0.05f, 0.05f, 0.05f, 0.82f), 0.50f, 1.25f, speedMax: 1.8f, lift: -0.18f);
        var fe = _fireSmoke.emission;
        fe.rateOverTime = 20f;
        SystemsLogWindow.Log($"{name} has caught fire!");
    }

    private void Update()
    {
        if (_cond == null) _cond = GetComponentInParent<MachineCondition>();
        float dmg = _cond != null ? _cond.Damage : 0f;
        float hp = Mathf.Clamp01((100f - dmg) / 100f);

        // Steam, black smoke, embers scaled by damage (all unscaled time!).
        if (_steam != null)
        {
            var e = _steam.emission;
            e.rateOverTime = dmg < 25f ? 0f : Mathf.Lerp(4f, 18f, (dmg - 25f) / 75f);
        }
        if (_smoke != null)
        {
            var e = _smoke.emission;
            e.rateOverTime = dmg < 35f ? 0f : Mathf.Lerp(4f, 28f, (dmg - 35f) / 65f);
        }
        if (_embers != null)
        {
            var e = _embers.emission;
            e.rateOverTime = (_onFire || dmg >= 65f) ? Mathf.Lerp(5f, 22f, _onFire ? 1f : (dmg - 65f) / 35f) : 0f;
        }

        // Black soot around the battery compartment fades in from 30% damage upward.
        if (_sootRoot != null)
        {
            float sootAlpha = dmg < 30f ? 0f : Mathf.Clamp01((dmg - 30f) / 70f) * 0.82f;
            bool showSoot = sootAlpha > 0.01f || _onFire;
            if (_sootRoot.activeSelf != showSoot) _sootRoot.SetActive(showSoot);
            if (showSoot)
            {
                if (_mpb == null) _mpb = new MaterialPropertyBlock();
                _mpb.SetColor("_Color", new Color(0.05f, 0.05f, 0.05f, _onFire ? 0.85f : sootAlpha));
                for (int i = 0; i < _sootRenderers.Length; i++)
                    if (_sootRenderers[i] != null) _sootRenderers[i].SetPropertyBlock(_mpb);
            }
        }

        // Flickering fire light & extinguish on repair.
        if (_onFire)
        {
            if (_cond != null && dmg < 30f && _cond.State == MachineState.Working)
                Extinguish();
            else if (_fireLight != null)
                _fireLight.intensity = 3.2f + Mathf.PerlinNoise(Time.unscaledTime * 9.5f, 0.3f) * 2.5f;
        }

        if (_onFire && _burning && !FireService.Burning) { _burning = false; Extinguish(); }

        // World-space floating health bar (shown while driving OR damaged).
        UpdateHealthBar(hp, dmg);
    }

    private void UpdateHealthBar(float hp, float dmg)
    {
        if (_barRoot == null) return;
        bool show = _forceShowBar || dmg > 1f || _onFire;
        if (_barRoot.gameObject.activeSelf != show) _barRoot.gameObject.SetActive(show);
        if (!show) return;

        if (_cam == null) _cam = Camera.main;
        if (_cam != null)
            _barRoot.rotation = Quaternion.LookRotation(_barRoot.position - _cam.transform.position, Vector3.up);

        _barRoot.localPosition = BarLocalOffset;
        if (_shake > 0f)
        {
            _shake = Mathf.Max(0f, _shake - Mathf.Min(Time.unscaledDeltaTime, 0.05f) * 1.1f);
            float k = _shake * _shake;
            _barRoot.position += (_barRoot.right * Random.Range(-1f, 1f) + _barRoot.up * Random.Range(-1f, 1f)) * (0.16f * k);
            _barRoot.rotation *= Quaternion.Euler(0f, 0f, Random.Range(-10f, 10f) * k);
        }

        _barShownHp = Mathf.Lerp(_barShownHp, hp, 1f - Mathf.Exp(-10f * Mathf.Min(Time.unscaledDeltaTime, 0.1f)));
        if (_barFill != null)
            _barFill.localScale = new Vector3(Mathf.Max(0.001f, _barShownHp), 1f, 1f);

        Color fillCol = _barShownHp > 0.55f ? new Color(0.22f, 0.85f, 0.38f, 1f)
                      : _barShownHp > 0.28f ? new Color(0.98f, 0.68f, 0.14f, 1f)
                      : new Color(0.95f, 0.20f, 0.16f, 1f);
        if (_barFillRend != null)
        {
            if (_mpb == null) _mpb = new MaterialPropertyBlock();
            _mpb.SetColor("_Color", fillCol);
            _barFillRend.SetPropertyBlock(_mpb);
        }

        if (_barText != null)
        {
            string status = dmg >= MaintenanceRules.Broken
                ? (_cond != null && _cond.State == MachineState.OutsideOrdered ? "CROWNSON ORDERED" : "KAPUT!")
                : $"{Mathf.RoundToInt(hp * 100f)}%";
            _barText.text = $"REACH TRUCK  {status}";
            _barText.color = dmg >= MaintenanceRules.Broken ? new Color(1f, 0.35f, 0.30f) : Color.white;
            _barShadow.text = _barText.text;
            float width = Mathf.Max(1.48f, _barText.GetComponent<MeshRenderer>().localBounds.size.x * _barText.transform.localScale.x) + 0.24f;
            if (Mathf.Abs(width - _panelWidth) > 0.03f) BuildPanel(width);
        }
    }

    private void Extinguish()
    {
        _onFire = false;
        var f = transform.Find("[RT_Fire]");
        if (f != null) Destroy(f.gameObject);
        if (_fireSmoke != null) Destroy(_fireSmoke.gameObject);
        _flames = null; _fireSmoke = null; _fireLight = null;
    }

    private ParticleSystem MakeSmoke(string goName, Vector3 local, Color color, float minSize, float maxSize, float speedMax, float lift)
    {
        var go = new GameObject(goName);
        go.transform.SetParent(transform, false);
        go.transform.localPosition = local;
        go.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var m = ps.main;
        m.loop = true;
        m.useUnscaledTime = true;
        m.startLifetime = new ParticleSystem.MinMaxCurve(1.4f, 2.6f);
        m.startSpeed = new ParticleSystem.MinMaxCurve(0.55f, speedMax);
        m.startSize = new ParticleSystem.MinMaxCurve(minSize, maxSize);
        m.startColor = color;
        m.gravityModifier = lift;
        m.simulationSpace = ParticleSystemSimulationSpace.World;
        m.maxParticles = 320;
        var e = ps.emission;
        e.rateOverTime = 0f;
        var s = ps.shape;
        s.shapeType = ParticleSystemShapeType.Cone;
        s.angle = 18f;
        s.radius = 0.22f;
        var col = ps.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.62f, 0.45f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.5f, 1f, 2.4f));
        go.GetComponent<ParticleSystemRenderer>().sharedMaterial = SoftMat();
        ps.Play();
        return ps;
    }

    private ParticleSystem MakeEmbers(string goName, Vector3 local)
    {
        var go = new GameObject(goName);
        go.transform.SetParent(transform, false);
        go.transform.localPosition = local;
        go.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var m = ps.main;
        m.loop = true;
        m.useUnscaledTime = true;
        m.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.8f);
        m.startSpeed = new ParticleSystem.MinMaxCurve(1.1f, 2.6f);
        m.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.09f);
        m.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.90f, 0.35f, 1f), new Color(1f, 0.38f, 0.05f, 1f));
        m.gravityModifier = -0.10f;
        m.simulationSpace = ParticleSystemSimulationSpace.World;
        m.maxParticles = 160;
        var e = ps.emission;
        e.rateOverTime = 0f;
        var s = ps.shape;
        s.shapeType = ParticleSystemShapeType.Cone;
        s.angle = 32f;
        s.radius = 0.28f;
        var noise = ps.noise;
        noise.enabled = true;
        noise.strength = 0.8f;
        noise.frequency = 1.6f;
        go.GetComponent<ParticleSystemRenderer>().sharedMaterial = GlowMat();
        ps.Play();
        return ps;
    }

    /// <summary>Bright stretched welding sparks + dust puff at a collision point (unscaled time, self-destructing).</summary>
    public static void SpawnImpact(Vector3 point, Vector3 normal, float strength01, bool hard)
    {
        if (normal.sqrMagnitude < 0.001f) normal = Vector3.up;
        Quaternion rot = Quaternion.LookRotation(normal);

        var sGo = new GameObject("[RT_Sparks]");
        sGo.transform.SetPositionAndRotation(point + normal * 0.06f, rot);
        var sp = sGo.AddComponent<ParticleSystem>();
        sp.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var sm = sp.main;
        sm.duration = 0.3f;
        sm.loop = false;
        sm.useUnscaledTime = true;
        sm.stopAction = ParticleSystemStopAction.Destroy;
        sm.startLifetime = new ParticleSystem.MinMaxCurve(0.28f, 0.65f);
        sm.startSpeed = new ParticleSystem.MinMaxCurve(3.8f, Mathf.Lerp(6.0f, 9.5f, strength01));
        sm.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.13f);
        sm.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.98f, 0.62f, 1f), new Color(1f, 0.52f, 0.08f, 1f));
        sm.gravityModifier = 1.5f;
        sm.simulationSpace = ParticleSystemSimulationSpace.World;
        var se = sp.emission;
        se.rateOverTime = 0f;
        se.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)(hard ? Mathf.RoundToInt(26 + 24 * strength01) : 12)) });
        var ss = sp.shape;
        ss.shapeType = ParticleSystemShapeType.Cone;
        ss.angle = 48f;
        ss.radius = 0.09f;
        var sr = sGo.GetComponent<ParticleSystemRenderer>();
        sr.renderMode = ParticleSystemRenderMode.Stretch;
        sr.velocityScale = 0.08f;
        sr.lengthScale = 2.4f;
        sr.sharedMaterial = GlowMat();
        sp.Play();

        var dGo = new GameObject("[RT_Dust]");
        dGo.transform.SetPositionAndRotation(point + normal * 0.06f, rot);
        var dp = dGo.AddComponent<ParticleSystem>();
        dp.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var dm = dp.main;
        dm.duration = 0.4f;
        dm.loop = false;
        dm.useUnscaledTime = true;
        dm.stopAction = ParticleSystemStopAction.Destroy;
        dm.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.25f);
        dm.startSpeed = new ParticleSystem.MinMaxCurve(0.75f, Mathf.Lerp(1.5f, 3.0f, strength01));
        dm.startSize = new ParticleSystem.MinMaxCurve(0.28f, hard ? 0.64f : 0.40f);
        dm.startColor = new Color(0.78f, 0.74f, 0.68f, 0.62f);
        dm.gravityModifier = -0.05f;
        dm.simulationSpace = ParticleSystemSimulationSpace.World;
        var de = dp.emission;
        de.rateOverTime = 0f;
        de.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)(hard ? Mathf.RoundToInt(12 + 10 * strength01) : 6)) });
        var ds = dp.shape;
        ds.shapeType = ParticleSystemShapeType.Hemisphere;
        ds.radius = 0.16f;
        var dc = dp.colorOverLifetime;
        dc.enabled = true;
        var g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
        dc.color = g;
        var dz = dp.sizeOverLifetime;
        dz.enabled = true;
        dz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.6f, 1f, 1.95f));
        dGo.GetComponent<ParticleSystemRenderer>().sharedMaterial = SoftMat();
        dp.Play();
    }

    private static Material GlowMat() => s_glowMat != null ? s_glowMat : s_glowMat = MakeMat(spark: true);
    private static Material SoftMat() => s_softMat != null ? s_softMat : s_softMat = MakeMat(spark: false);
    private static Material SootMat() => s_sootMat != null ? s_sootMat : s_sootMat = MakeMat(spark: false);
    private static Material BarBgMat() => s_barBgMat != null ? s_barBgMat : s_barBgMat = MakeSolidMat(new Color(0.06f, 0.08f, 0.11f, 0.92f));
    private static Material BarBorderMat() => s_barBorderMat != null ? s_barBorderMat : s_barBorderMat = MakeSolidMat(new Color(0.24f, 0.28f, 0.34f, 0.95f));
    private static Material BarFillMat() => s_barFillMat != null ? s_barFillMat : s_barFillMat = MakeSolidMat(Color.white);

    private static Material MakeSolidMat(Color c)
    {
        var mat = new Material(Shader.Find("Sprites/Default")) { color = c };
        return mat;
    }

    private static Material MakeMat(bool spark)
    {
        var tex = new Texture2D(32, 32, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < 32; y++)
            for (int x = 0; x < 32; x++)
            {
                float d = Vector2.Distance(new Vector2(x, y), new Vector2(15.5f, 15.5f)) / 15.5f;
                float a = spark ? Mathf.Clamp01(1f - d * d) : Mathf.Clamp01(1f - d) * 0.82f;
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        tex.Apply();
        var shader = Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Particles/Unlit");
        return new Material(shader) { mainTexture = tex, name = spark ? "RT_SparkGlow" : "RT_SoftPuff" };
    }
}
