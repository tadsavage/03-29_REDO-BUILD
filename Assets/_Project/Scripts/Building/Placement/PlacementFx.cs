using UnityEngine;

/// <summary>The thud and the dust when something lands. Sounds, picture and material: Resources/Placement (made by Art/Tools/placement_fx.py).</summary>
public static class PlacementFx
{
    static ParticleSystem s_dust, s_grit;
    static Material s_mat;
    static AudioClip[][] s_clips;
    static float s_lastThud;
    static int s_lastPick;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { s_dust = s_grit = null; s_mat = null; s_clips = null; s_lastThud = -1f; }

    /// <summary>touch 0 = the slam, 1 and 2 = the little bounces after it. batch = how many things land together.</summary>
    public static void Land(Bounds box, DropWeight weight, int touch, int batch = 1)
    {
        Thud(weight, touch, batch);
        if (touch < 2) Dust(box, weight, touch == 0 ? 1f : 0.22f, batch);
    }

    public static void Thud(DropWeight weight, int touch, int batch = 1)
    {
        float now = Time.unscaledTime;
        // A dragged row is a drum roll, not forty thuds on top of each other.
        if (now - s_lastThud < (touch == 0 ? 0.055f : 0.03f) || (touch > 0 && batch > 4)) return;
        s_lastThud = now;
        if (s_clips == null)
        {
            s_clips = new AudioClip[3][];
            for (int w = 0; w < 3; w++)
            {
                s_clips[w] = new AudioClip[3];
                for (int i = 0; i < 3; i++) s_clips[w][i] = Resources.Load<AudioClip>($"Placement/Thud{(DropWeight)w}{i + 1}");
            }
        }
        s_lastPick = (s_lastPick + Random.Range(1, 3)) % 3;   // never the same one twice in a row
        float loud = weight == DropWeight.Heavy ? 1f : weight == DropWeight.Metal ? 0.85f : 0.7f;
        loud *= touch == 0 ? 1f : touch == 1 ? 0.28f : 0.1f;
        if (batch > 4) loud *= 0.6f;
        AudioManager.PlayClip(s_clips[(int)weight][s_lastPick], loud);
    }

    static void Dust(Bounds box, DropWeight weight, float amount, int batch)
    {
        if (!Ready()) return;
        float power = (weight == DropWeight.Heavy ? 1.2f : weight == DropWeight.Metal ? 1.05f : 1f) * Mathf.Lerp(0.6f, 1f, amount);
        float w = Mathf.Max(box.size.x, 0.3f), l = Mathf.Max(box.size.z, 0.3f), round = 2f * (w + l);
        float share = amount * Mathf.Lerp(1f, 0.3f, Mathf.InverseLerp(3f, 40f, batch));
        int ring = Mathf.Clamp(Mathf.RoundToInt((16f + round * 5f) * share), 4, 110);
        var middle = new Vector3(box.center.x, box.min.y + 0.1f, box.center.z);
        float bright = Daylight();
        var tan = new Color(0.80f * bright, 0.74f * bright, 0.65f * bright, 1f);

        // Squeezed out from under all four sides, hugging the ground.
        for (int i = 0; i < ring; i++)
        {
            Edge(w, l, round * (i + Random.value) / ring, out var at, out var outward);
            float speed = Random.Range(1.6f, 4.2f) * power, size = Random.Range(0.45f, 0.95f) * power;
            var c = tan * Random.Range(0.9f, 1.08f); c.a = Random.Range(0.5f, 0.85f);
            s_dust.Emit(new ParticleSystem.EmitParams
            {
                position = middle + at + Vector3.up * size * 0.35f,
                velocity = Quaternion.Euler(0f, Random.Range(-22f, 22f), 0f) * outward * speed + Vector3.up * Random.Range(0.2f, 1.9f) * power,
                startSize = size,
                startLifetime = Random.Range(0.65f, 1.45f),
                rotation = Random.Range(0f, 360f),
                angularVelocity = Random.Range(-50f, 50f),
                startColor = c,
            }, 1);
        }

        int bits = Mathf.RoundToInt(Mathf.Clamp(6f + round, 6f, 22f) * share);
        for (int i = 0; i < bits; i++)
        {
            Edge(w, l, Random.value * round, out var at, out var outward);
            var c = tan * Random.Range(0.4f, 0.7f); c.a = 1f;
            s_grit.Emit(new ParticleSystem.EmitParams
            {
                position = middle + at,
                velocity = outward * Random.Range(0.8f, 2.8f) + Vector3.up * Random.Range(1.4f, 3.4f) * power,
                startSize = Random.Range(0.05f, 0.11f),
                startLifetime = Random.Range(0.3f, 0.6f),
                startColor = c,
            }, 1);
        }
    }

    /// <summary>A point on the outline of the footprint, "along" metres round it, and which way is out.</summary>
    static void Edge(float w, float l, float along, out Vector3 at, out Vector3 outward)
    {
        if (along < w) { at = new Vector3(along - w / 2f, 0f, -l / 2f); outward = Vector3.back; return; }
        along -= w;
        if (along < l) { at = new Vector3(w / 2f, 0f, along - l / 2f); outward = Vector3.right; return; }
        along -= l;
        if (along < w) { at = new Vector3(along - w / 2f, 0f, l / 2f); outward = Vector3.forward; return; }
        along -= w;
        at = new Vector3(-w / 2f, 0f, Mathf.Min(along, l) - l / 2f); outward = Vector3.left;
    }

    /// <summary>The dust takes no light, so it is dimmed by hand or it would glow at night.</summary>
    static float Daylight()
    {
        float sun = 0f;
        var s = RenderSettings.sun;
        if (s != null && s.isActiveAndEnabled) sun = s.intensity * Mathf.Clamp01(-s.transform.forward.y * 2f);
        return Mathf.Clamp(0.3f + RenderSettings.ambientLight.grayscale * 0.6f + sun * 0.5f, 0.35f, 1f);
    }

    static bool Ready()
    {
        if (s_dust != null && s_grit != null) return true;
        if (s_mat == null) s_mat = Resources.Load<Material>("Placement/PlacementDust");
        if (s_mat == null) return false;
        s_dust = Make("PlacementDust", 1500);
        var limit = s_dust.limitVelocityOverLifetime; limit.enabled = true; limit.limit = 0.25f; limit.dampen = 0.13f;   // shoots out, then hangs
        var size = s_dust.sizeOverLifetime; size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.45f, 0f, 5f), new Keyframe(0.3f, 1.25f), new Keyframe(1f, 1.9f)));
        // Lifted and pulled toward the camera, or the flat puffs cut into the floor and show a straight edge.
        s_dust.GetComponent<ParticleSystemRenderer>().pivot = new Vector3(0f, 0f, 0.4f);
        Fade(s_dust, 0.06f, 0.3f);
        s_grit = Make("PlacementGrit", 400);
        var main = s_grit.main; main.gravityModifier = 1.3f;
        Fade(s_grit, 0.01f, 0.8f);
        return true;
    }

    static void Fade(ParticleSystem ps, float fullAt, float fadeFrom)
    {
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                  new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, fullAt), new GradientAlphaKey(0.75f, fadeFrom), new GradientAlphaKey(0f, 1f) });
        var c = ps.colorOverLifetime; c.enabled = true; c.color = g;
    }

    static ParticleSystem Make(string name, int max)
    {
        var ps = new GameObject(name).AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.useUnscaledTime = true;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = max;
        var emission = ps.emission; emission.enabled = false;
        var shape = ps.shape; shape.enabled = false;
        var sheet = ps.textureSheetAnimation; sheet.enabled = true; sheet.numTilesX = sheet.numTilesY = 2;
        sheet.frameOverTime = new ParticleSystem.MinMaxCurve(0f);
        sheet.startFrame = new ParticleSystem.MinMaxCurve(0f, 0.999f);
        var r = ps.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = s_mat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.sortMode = ParticleSystemSortMode.Distance;
        r.maxParticleSize = 2f;
        return ps;
    }
}
