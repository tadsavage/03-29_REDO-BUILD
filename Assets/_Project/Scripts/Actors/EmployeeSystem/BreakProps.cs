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
    public static Material Smoke => s_smoke != null ? s_smoke : (s_smoke = Make("SmokePuff", false, new Color(0.82f, 0.83f, 0.86f)));
    /// <summary>The red tip. One shared material, so every cigarette flickers alike; the drag brightens the tip by scaling it.</summary>
    public static Material Ember => s_ember != null ? s_ember : (s_ember = Make("CigaretteEmber", true, new Color(4f, 0.45f, 0.08f)));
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
        ember.transform.localScale = new Vector3(1.05f, 0.3f, 1.05f);       // in the stick's (squashed) space: a round 1.2 cm tip
        return stick.transform;
    }

    /// <summary>A breath of smoke from <paramref name="mouth"/>, drifting along <paramref name="forward"/> and up.</summary>
    public static void Puff(Vector3 mouth, Vector3 forward, int balls = 3)
    {
        for (int i = 0; i < balls; i++)
        {
            var go = Prim(PrimitiveType.Sphere, "SmokePuff", Smoke);
            go.transform.position = mouth;
            go.transform.localScale = Vector3.zero;
            var p = go.AddComponent<SmokePuff>();
            p.Init(forward, i * 0.18f);
        }
    }
}

/// <summary>One ball of a breath of smoke: waits its turn, swells as it drifts out and up, then shrinks away and is destroyed.</summary>
public class SmokePuff : MonoBehaviour
{
    private Vector3 _vel;
    private float _delay, _age, _life, _size;

    public void Init(Vector3 forward, float delay)
    {
        forward.y = 0f;
        forward = forward.sqrMagnitude > 1e-4f ? forward.normalized : Vector3.forward;
        Vector2 j = Random.insideUnitCircle * 0.06f;
        _vel = forward * Random.Range(0.18f, 0.3f) + Vector3.up * Random.Range(0.16f, 0.26f) + new Vector3(j.x, 0f, j.y);
        _delay = delay;
        _life = Random.Range(1.3f, 1.9f);
        _size = Random.Range(0.11f, 0.17f);
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        if (_delay > 0f) { _delay -= dt; return; }
        _age += dt;
        float t = _age / _life;
        if (t >= 1f) { Destroy(gameObject); return; }
        transform.position += _vel * dt;
        _vel *= 1f - 0.6f * dt;   // slows as it spreads
        float grow = Mathf.SmoothStep(0.25f, 1f, Mathf.Clamp01(t * 2.5f));
        float fade = t < 0.65f ? 1f : 1f - (t - 0.65f) / 0.35f;
        transform.localScale = Vector3.one * (_size * grow * fade);
    }
}
