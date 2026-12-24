using UnityEngine;
using UnityEngine.Rendering;

/// <summary>A small soft cloud of dust, for things that drop into place (roof panels, office walls). Emit by hand.</summary>
public static class DustPuff
{
    static Texture2D s_soft;

    // Without a picture each speck draws as a hard square: a round one that fades to nothing at its edge.
    static Texture2D Soft()
    {
        if (s_soft != null) return s_soft;
        const int size = 64;
        s_soft = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "DustSoft", wrapMode = TextureWrapMode.Clamp };
        for (int x = 0; x < size; x++)
            for (int y = 0; y < size; y++)
            {
                float r = new Vector2(x - 31.5f, y - 31.5f).magnitude / 31.5f;
                float a = Mathf.Clamp01(1f - r);
                s_soft.SetPixel(x, y, new Color(1f, 1f, 1f, a * a * (3f - 2f * a)));
            }
        s_soft.Apply();
        return s_soft;
    }

    public static ParticleSystem Make(string name, Transform parent)
    {
        var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (shader == null) return null;
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.useUnscaledTime = true;
        main.playOnAwake = false;
        main.loop = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.8f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 1.1f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.55f, 1.05f);
        main.startColor = new Color(0.86f, 0.84f, 0.8f, 0.9f);
        main.gravityModifier = -0.05f;
        main.maxParticles = 600;
        var emission = ps.emission; emission.enabled = false;
        var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Circle; shape.radius = 0.5f;
        shape.rotation = new Vector3(90f, 0f, 0f);
        var col = ps.colorOverLifetime; col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                  new[] { new GradientAlphaKey(0.85f, 0f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
        var size = ps.sizeOverLifetime; size.enabled = true; size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 0.6f, 1, 1.6f));
        var r = go.GetComponent<ParticleSystemRenderer>();
        var mat = new Material(shader);
        mat.SetTexture("_BaseMap", Soft());
        mat.SetFloat("_Surface", 1f);
        mat.SetFloat("_Blend", 0f);
        mat.SetOverrideTag("RenderType", "Transparent");
        mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        mat.SetFloat("_ZWrite", 0f);
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.renderQueue = (int)RenderQueue.Transparent;
        r.sharedMaterial = mat;
        r.shadowCastingMode = ShadowCastingMode.Off;
        return ps;
    }
}
