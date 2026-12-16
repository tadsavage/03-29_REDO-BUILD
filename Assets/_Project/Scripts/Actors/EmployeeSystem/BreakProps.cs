using UnityEngine;

/// <summary>
/// The little props of a break (Tad, 2026-12-13): a cigarette made out of thin air (a thin white stick with a red, glowing tip),
/// low-poly smoke puffs breathed out after a drag, and the shared materials for them and the Buyer's glowing monitor.
/// Everything is built from primitives at runtime, so nothing needs to live under Resources. Glow = an Unlit colour brighter than 1,
/// which the HDR bloom turns into a glow.
/// </summary>
public static class BreakProps
{
    private static Material s_paper, s_ember, s_smoke, s_screen;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { s_paper = s_ember = s_smoke = s_screen = null; }

    private static Material Make(string name, bool unlit, Color c)
    {
        var sh = Shader.Find(unlit ? "Universal Render Pipeline/Unlit" : "Universal Render Pipeline/Lit")
                 ?? Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Unlit/Color");
        var m = new Material(sh) { name = name };
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
        if (m.HasProperty("_Color")) m.SetColor("_Color", c);
        if (!unlit && m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.1f);
        return m;
    }

    public static Material Paper => s_paper != null ? s_paper : (s_paper = Make("CigarettePaper", false, new Color(0.95f, 0.94f, 0.9f)));
    public static Material Smoke => s_smoke != null ? s_smoke : (s_smoke = MakeSmoke());

    /// <summary>See-through smoke (2026-12-15: it lingers and spreads now, so it must not be solid balls): URP Lit, transparent,
    /// alpha blended, no depth write. Each puff fades its own alpha through a MaterialPropertyBlock.</summary>
    private static Material MakeSmoke()
    {
        var m = Make("SmokePuff", false, new Color(0.84f, 0.85f, 0.88f, 0.5f));
        if (m.HasProperty("_Surface"))
        {
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            if (m.HasProperty("_SrcBlendAlpha")) m.SetFloat("_SrcBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
            if (m.HasProperty("_DstBlendAlpha")) m.SetFloat("_DstBlendAlpha", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        }
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0f);
        // Matte: no shiny highlight / reflection on a cloud.
        if (m.HasProperty("_SpecularHighlights")) { m.SetFloat("_SpecularHighlights", 0f); m.EnableKeyword("_SPECULARHIGHLIGHTS_OFF"); }
        if (m.HasProperty("_EnvironmentReflections")) { m.SetFloat("_EnvironmentReflections", 0f); m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF"); }
        return m;
    }
    /// <summary>The red tip. One shared material, so every cigarette flickers alike; the drag brightens the tip by scaling it.</summary>
    public static Material Ember => s_ember != null ? s_ember : (s_ember = MakeEmber());

    /// <summary>A red-hot tip: red body, HDR orange-yellow emission (Tad, 2026-12-14: "glow red with a lot of emission, bright orange-yellow").
    /// Lit shader with an emission colour well above 1, so bloom picks it up and it still reads in a dark corner.</summary>
    private static Material MakeEmber()
    {
        var sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
        var m = new Material(sh) { name = "CigaretteEmber" };
        var red = new Color(0.85f, 0.1f, 0.03f);
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", red);
        if (m.HasProperty("_Color")) m.SetColor("_Color", red);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0f);
        if (m.HasProperty("_EmissionColor"))
        {
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            m.SetColor("_EmissionColor", new Color(8f, 1.9f, 0.1f));   // HDR orange-yellow (2.5x brighter, Mr Savage 2026-12-15)
        }
        else if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", new Color(3.2f, 0.75f, 0.04f));   // unlit fallback
        return m;
    }
    public static Material Screen => s_screen != null ? s_screen : (s_screen = Make("MonitorGlow", true, new Color(0.35f, 0.75f, 2.4f)));

    private static GameObject Prim(PrimitiveType type, string name, Material m)
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = name;
        var col = go.GetComponent<Collider>();
        if (col != null) Object.Destroy(col);
        var r = go.GetComponent<MeshRenderer>();
        r.sharedMaterial = m;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return go;
    }

    /// <summary>A lit cigarette, 8 cm long, its local +Y pointing from the filter to the glowing tip. The tip is the child "Ember".</summary>
    public static Transform MakeCigarette()
    {
        var stick = Prim(PrimitiveType.Cylinder, "Cigarette", Paper);
        stick.transform.localScale = new Vector3(0.011f, 0.04f, 0.011f);   // a cylinder is 2 units tall: 8 cm
        var ember = Prim(PrimitiveType.Sphere, "Ember", Ember);
        ember.transform.SetParent(stick.transform, false);
        ember.transform.localPosition = new Vector3(0f, 1f, 0f);            // the far end
        ember.transform.localScale = new Vector3(1.25f, 0.34f, 1.25f);      // in the stick's (squashed) space: a round 1.4 cm tip
        // A small orange glow on the fingers and face, like a real lit end.
        var lg = new GameObject("EmberLight");
        lg.transform.SetParent(ember.transform, false);
        lg.transform.localPosition = Vector3.zero;
        var light = lg.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = new Color(1f, 0.5f, 0.15f);
        light.range = 1.0f;
        light.intensity = 2.2f;
        light.shadows = LightShadows.None;
        return stick.transform;
    }

    private static Material s_spark;
    public static Material Spark => s_spark != null ? s_spark : (s_spark = Make("EnergySpark", true, new Color(1.2f, 3.2f, 1.4f)));   // HDR green-white: blooms

    /// <summary>The "energy boost" when coffee kicks in: a ring of glowing sparks shoots up and out around the head, then a
    /// soft green ring pulses out at the shoulders (Tad, 2026-12-13: something that catches the eye as fatigue drops).</summary>
    public static void EnergyBurst(Vector3 head, float floorY)
    {
        for (int i = 0; i < 14; i++)
        {
            var go = Prim(PrimitiveType.Sphere, "EnergySpark", Spark);
            go.transform.position = head;
            go.transform.localScale = Vector3.zero;
            float a = i / 14f * Mathf.PI * 2f + Random.Range(-0.2f, 0.2f);
            var dir = new Vector3(Mathf.Cos(a) * Random.Range(0.5f, 0.9f), Random.Range(0.9f, 1.8f), Mathf.Sin(a) * Random.Range(0.5f, 0.9f));
            go.AddComponent<EnergySpark>().Init(dir, 0.05f + Random.value * 0.05f, Random.Range(0.7f, 1.1f));
        }
        var ring = Prim(PrimitiveType.Cylinder, "EnergyRing", Spark);
        ring.transform.position = new Vector3(head.x, floorY + 0.03f, head.z);   // a glow that pulses out across the floor
        ring.transform.localScale = new Vector3(0.1f, 0.004f, 0.1f);
        ring.AddComponent<EnergyRing>();
    }

    /// <summary>A breath of smoke from <paramref name="mouth"/>, drifting along <paramref name="forward"/> and up.</summary>
    public static void Puff(Vector3 mouth, Vector3 forward, int balls = 6)   // 6 since 2026-12-14 (was 3): "double the smoke"
    {
        for (int i = 0; i < balls; i++)
        {
            var go = Prim(PrimitiveType.Sphere, "SmokePuff", Smoke);
            go.transform.position = mouth;
            go.transform.localScale = Vector3.zero;
            var p = go.AddComponent<SmokePuff>();
            p.Init(forward, i * 0.12f);
        }
    }
}

/// <summary>One ball of a breath of smoke: waits its turn, swells as it drifts out and up, then shrinks away and is destroyed.</summary>
public class SmokePuff : MonoBehaviour
{
    // 2026-12-15 (Tad): three times as persistent, bigger, and spreading out like real smoke, so a few smokers fill the room.
    // A puff shoots out, slows, rises gently, swells to ~4x its start size and thins out; it drifts sideways a little.
    public const float AlphaStart = 0.6f;
    private static MaterialPropertyBlock s_block;
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private Renderer _rend;
    private Vector3 _vel, _drift;
    private float _delay, _age, _life, _size, _grow;

    private static float Ease(float x) => x * x * (3f - 2f * x);

    public void Init(Vector3 forward, float delay)
    {
        forward.y = 0f;
        forward = forward.sqrMagnitude > 1e-4f ? forward.normalized : Vector3.forward;
        Vector2 j = Random.insideUnitCircle * 0.12f;
        _vel = forward * Random.Range(0.3f, 0.5f) + Vector3.up * Random.Range(0.1f, 0.2f) + new Vector3(j.x, 0f, j.y);
        Vector2 d = Random.insideUnitCircle * 0.05f;
        _drift = new Vector3(d.x, Random.Range(0.03f, 0.07f), d.y);   // the slow lazy float once the breath has spent itself
        _delay = delay;
        _life = Random.Range(4.5f, 6.6f);    // was 1.5-2.2
        _size = Random.Range(0.18f, 0.27f);  // was 0.14-0.21
        _grow = Random.Range(3.2f, 4.5f);    // how much it swells by the end
        _rend = GetComponent<Renderer>();
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        if (_delay > 0f) { _delay -= dt; return; }
        _age += dt;
        float t = _age / _life;
        if (t >= 1f) { Destroy(gameObject); return; }
        transform.position += (_vel + _drift) * dt;
        _vel *= 1f - 1.1f * dt;   // the breath slows fast, then it just hangs and drifts
        float swell = Mathf.Lerp(0.35f, _grow, 1f - Mathf.Pow(1f - t, 2.2f));
        transform.localScale = Vector3.one * (_size * swell);
        float alpha = AlphaStart * Mathf.Clamp01(t * 8f) * Mathf.Lerp(1f, 0.6f, Mathf.Clamp01(t / 0.6f)) * (1f - Ease(Mathf.InverseLerp(0.6f, 1f, t)));   // NOT Mathf.SmoothStep(0.6, 1, t): that blends 0.6..1, it is no edge function   // thins as it spreads, fades out in the last 40%
        if (_rend != null)
        {
            s_block ??= new MaterialPropertyBlock();
            _rend.GetPropertyBlock(s_block);
            s_block.SetColor(BaseColorId, new Color(0.6f, 0.61f, 0.64f, alpha));   // grey: pure white vanished on the white break-room walls
            _rend.SetPropertyBlock(s_block);
        }
    }
}

/// <summary>One glowing spark of the coffee boost: flies up and out, slows under "gravity", shrinks away.</summary>
public class EnergySpark : MonoBehaviour
{
    private Vector3 _vel; private float _size, _life, _age;

    public void Init(Vector3 vel, float size, float life) { _vel = vel; _size = size; _life = life; }

    private void Update()
    {
        _age += Time.unscaledDeltaTime;   // feedback for the player: the same at any game speed
        float t = _age / _life;
        if (t >= 1f) { Destroy(gameObject); return; }
        _vel.y -= 1.6f * Time.unscaledDeltaTime;
        transform.position += _vel * Time.unscaledDeltaTime;
        transform.localScale = Vector3.one * (_size * (1f - t) * (0.6f + 0.4f * Mathf.Sin(_age * 30f)));
    }
}

/// <summary>A flat glowing ring that swells out from the worker and fades away (the shock-wave of the coffee boost).</summary>
public class EnergyRing : MonoBehaviour
{
    private float _age;
    private const float Life = 0.7f;

    private void Update()
    {
        _age += Time.unscaledDeltaTime;
        float t = _age / Life;
        if (t >= 1f) { Destroy(gameObject); return; }
        float r = Mathf.Lerp(0.2f, 1.6f, 1f - (1f - t) * (1f - t));
        float thick = Mathf.Lerp(0.012f, 0.001f, t);
        transform.localScale = new Vector3(r, thick, r);
    }
}
