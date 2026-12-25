using System.Collections.Generic;
using UnityEngine;

/// <summary>What a patrolling guard carries (2026-12-25): flat-shaded low-poly shapes made in code, one mesh each, all on one material with a small palette.
/// Origin = where the palm holds it, +Z = away from the guard, +Y = up. A model of your own goes into <see cref="GuardBehaviorData"/>.</summary>
public static class GuardProps
{
    public enum Kind { Baton, RadarGun, Magnifier, Notepad, Pencil, Soda, Cone }

    private static readonly Color32[] Palette =
    {
        new(0x22, 0x24, 0x28, 255), new(0x4A, 0x4E, 0x55, 255), new(0xA9, 0xAE, 0xB5, 255), new(0xF4, 0xF3, 0xEC, 255),   // black, dark grey, grey, white
        new(0xF7, 0xC3, 0x1E, 255), new(0x5B, 0xE0, 0x7A, 255), new(0x9A, 0xD8, 0xF5, 255), new(0x8A, 0x55, 0x2B, 255),   // yellow, screen, glass, brown
        new(0xD9, 0x2F, 0x2A, 255), new(0x2F, 0x62, 0xB5, 255), new(0xF0, 0x74, 0x1A, 255), new(0xE8, 0xC0, 0x8A, 255),   // red, blue, orange, wood
        new(0xF0, 0x8F, 0xA0, 255), new(0x7F, 0xB5, 0xE8, 255), new(0, 0, 0, 255), new(255, 255, 255, 255),               // eraser, lines
    };
    private const int Black = 0, Dark = 1, Grey = 2, White = 3, Yellow = 4, Screen = 5, Glass = 6, Brown = 7, Red = 8, Blue = 9, Orange = 10, Wood = 11, Pink = 12, Line = 13;

    private static readonly Dictionary<Kind, Mesh> s_meshes = new();
    private static readonly Dictionary<string, Sprite> s_icons = new();
    private static Material s_mat;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { s_meshes.Clear(); s_icons.Clear(); s_mat = null; }

    public static GuardBehaviorData.Prop Settings(Kind k)
    {
        var d = GuardBehaviorData.Current;
        return k switch { Kind.Baton => d.baton, Kind.RadarGun => d.radarGun, Kind.Magnifier => d.magnifier, Kind.Notepad => d.notepad, Kind.Pencil => d.pencil, Kind.Soda => d.soda, _ => d.cone };
    }

    public static Transform Make(Kind k)
    {
        var s = Settings(k);
        GameObject go;
        if (s.model != null)
        {
            go = new GameObject("Guard " + k);
            var m = Object.Instantiate(s.model, go.transform);
            m.transform.localPosition = Vector3.zero;
            foreach (var c in m.GetComponentsInChildren<Collider>()) Object.Destroy(c);
        }
        else
        {
            go = new GameObject("Guard " + k, typeof(MeshFilter), typeof(MeshRenderer));
            go.GetComponent<MeshFilter>().sharedMesh = MeshOf(k);
            go.GetComponent<MeshRenderer>().sharedMaterial = Mat;
        }
        go.transform.localScale = Vector3.one * s.size;
        return go.transform;
    }

    /// <summary>The picture over the guard's head, from Resources/Guard.</summary>
    public static Sprite Icon(string name)
    {
        if (s_icons.TryGetValue(name, out var s) && s != null) return s;
        var t = Resources.Load<Texture2D>("Guard/" + name);
        return t == null ? null : s_icons[name] = Sprite.Create(t, new Rect(0f, 0f, t.width, t.height), new Vector2(0.5f, 0.5f), 300f);
    }

    public static void Sound(string name, Vector3 at, float volume = 0.6f)
    {
        var c = Resources.Load<AudioClip>("Guard/" + name);
        if (c != null) AudioSource.PlayClipAtPoint(c, at, volume * AudioManager.GameVolumeLevel);
    }

    private static Material Mat
    {
        get
        {
            if (s_mat != null) return s_mat;
            var t = new Texture2D(Palette.Length, 1, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "Guard palette" };
            t.SetPixels32(Palette); t.Apply();
            s_mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "Guard props" };
            s_mat.SetTexture("_BaseMap", t); s_mat.SetFloat("_Smoothness", 0.2f);
            return s_mat;
        }
    }

    // ── shapes ────────────────────────────────────────────────────────────────────────────────────────────

    private sealed class B
    {
        public readonly List<Vector3> v = new(), n = new(); public readonly List<Vector2> uv = new(); public readonly List<int> t = new();
        public Matrix4x4 at = Matrix4x4.identity;

        public void Face(int c, params Vector3[] p)
        {
            for (int i = 0; i < p.Length; i++) p[i] = at.MultiplyPoint3x4(p[i]);
            var nn = Vector3.Cross(p[1] - p[0], p[2] - p[0]).normalized;
            int s = v.Count;
            foreach (var q in p) { v.Add(q); n.Add(nn); uv.Add(new Vector2((c + 0.5f) / 16f, 0.5f)); }
            for (int i = 2; i < p.Length; i++) { t.Add(s); t.Add(s + i - 1); t.Add(s + i); }
        }

        public void Box(int c, Vector3 mid, Vector3 size)
        {
            Vector3 h = size * 0.5f; Vector3 P(int x, int y, int z) => mid + new Vector3(h.x * x, h.y * y, h.z * z);
            Face(c, P(-1, -1, -1), P(-1, 1, -1), P(1, 1, -1), P(1, -1, -1)); Face(c, P(1, -1, 1), P(1, 1, 1), P(-1, 1, 1), P(-1, -1, 1));
            Face(c, P(-1, 1, -1), P(-1, 1, 1), P(1, 1, 1), P(1, 1, -1)); Face(c, P(-1, -1, 1), P(-1, -1, -1), P(1, -1, -1), P(1, -1, 1));
            Face(c, P(-1, -1, 1), P(-1, 1, 1), P(-1, 1, -1), P(-1, -1, -1)); Face(c, P(1, -1, -1), P(1, 1, -1), P(1, 1, 1), P(1, -1, 1));
        }

        /// <summary>A round shape along +Y from rings of (height, radius); every ring's colour goes up to the next one. Two colours = striped.</summary>
        public void Round(int sides, (float y, float r, int c)[] rings, int stripe = -1)
        {
            Vector3 P(int i, float y, float r) { float a = i * Mathf.PI * 2f / sides; return new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r); }
            for (int k = 0; k + 1 < rings.Length; k++)
                for (int i = 0; i < sides; i++)
                {
                    var (y0, r0, c) = rings[k]; var (y1, r1, _) = rings[k + 1];
                    if (stripe >= 0 && c == White && i % 2 == 0) c = stripe;
                    if (r0 < 1e-5f) Face(c, P(i, y0, 0f), P(i, y1, r1), P(i + 1, y1, r1));
                    else if (r1 < 1e-5f) Face(c, P(i, y0, r0), P(i, y1, 0f), P(i + 1, y0, r0));
                    else Face(c, P(i, y0, r0), P(i, y1, r1), P(i + 1, y1, r1), P(i + 1, y0, r0));
                }
        }

        public Mesh Done(string name)
        {
            var m = new Mesh { name = name };
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(t, 0); m.RecalculateBounds();
            return m;
        }
    }

    private static Matrix4x4 M(Vector3 at, Vector3 turn) => Matrix4x4.TRS(at, Quaternion.Euler(turn), Vector3.one);

    private static Mesh MeshOf(Kind k)
    {
        if (s_meshes.TryGetValue(k, out var done) && done != null) return done;
        var b = new B();
        switch (k)
        {
            case Kind.Baton:      // the long stick points away from the hand, the side handle up
                b.at = M(new Vector3(0f, 0f, -0.10f), new Vector3(90f, 0f, 0f));
                b.Round(8, new[] { (0f, 0f, Black), (0f, 0.026f, Black), (0.02f, 0.030f, Black), (0.19f, 0.026f, Dark), (0.21f, 0.026f, Black), (0.60f, 0.028f, Black), (0.63f, 0.020f, Black), (0.63f, 0f, Black) });
                b.at = M(new Vector3(0f, 0.02f, 0.10f), Vector3.zero);
                b.Round(8, new[] { (0f, 0.017f, Black), (0.11f, 0.017f, Black), (0.115f, 0.028f, Dark), (0.145f, 0.028f, Dark), (0.15f, 0f, Dark) });
                break;
            case Kind.RadarGun:
                b.Box(Dark, new Vector3(0f, -0.01f, 0f), new Vector3(0.045f, 0.15f, 0.055f));
                b.Box(Yellow, new Vector3(0f, 0.105f, 0.02f), new Vector3(0.10f, 0.10f, 0.20f));
                b.Box(Black, new Vector3(0f, 0.105f, -0.085f), new Vector3(0.09f, 0.085f, 0.015f));
                b.Box(Screen, new Vector3(0f, 0.110f, -0.094f), new Vector3(0.065f, 0.045f, 0.006f));
                b.Box(Black, new Vector3(0f, 0.045f, 0.045f), new Vector3(0.02f, 0.035f, 0.012f));
                b.at = M(new Vector3(0f, 0.105f, 0.12f), new Vector3(90f, 0f, 0f));
                b.Round(10, new[] { (0f, 0.045f, Dark), (0.03f, 0.045f, Black), (0.11f, 0.078f, Black), (0.13f, 0.078f, Black), (0.13f, 0.062f, Grey), (0.12f, 0f, Grey) });
                break;
            case Kind.Magnifier:  // the handle in the hand, the glass above it
                b.Round(8, new[] { (-0.07f, 0f, Brown), (-0.07f, 0.017f, Brown), (0.05f, 0.014f, Grey), (0.075f, 0.010f, Grey), (0.075f, 0f, Grey) });
                b.at = M(new Vector3(0f, 0.155f, -0.012f), new Vector3(90f, 0f, 0f));
                b.Round(14, new[] { (0f, 0.072f, Grey), (0f, 0.088f, Grey), (0.024f, 0.088f, Grey), (0.024f, 0.072f, Grey), (0f, 0.072f, Grey) });
                b.Round(14, new[] { (0.008f, 0f, Glass), (0.008f, 0.074f, Glass), (0.016f, 0.074f, Glass), (0.016f, 0f, Glass) });
                break;
            case Kind.Notepad:    // lies on the palm, pages up, rings at the far end
                b.Box(Blue, new Vector3(0f, 0.004f, 0.05f), new Vector3(0.125f, 0.007f, 0.18f));
                b.Box(White, new Vector3(0f, 0.014f, 0.045f), new Vector3(0.115f, 0.013f, 0.165f));
                for (int i = 0; i < 5; i++) b.Box(Line, new Vector3(0f, 0.0212f, -0.01f + i * 0.024f), new Vector3(0.095f, 0.0008f, 0.004f));
                for (int i = 0; i < 6; i++) b.Box(Dark, new Vector3(-0.05f + i * 0.02f, 0.012f, 0.138f), new Vector3(0.006f, 0.032f, 0.016f));
                break;
            case Kind.Pencil:     // the point is the origin
                b.Round(6, new[] { (0f, 0f, Black), (0.006f, 0.003f, Wood), (0.026f, 0.009f, Yellow), (0.15f, 0.009f, Grey), (0.165f, 0.0095f, Pink), (0.182f, 0.0095f, Pink), (0.182f, 0f, Pink) });
                break;
            case Kind.Soda:
                b.Round(12, new[] { (-0.08f, 0f, White), (-0.08f, 0.040f, White), (0.075f, 0.054f, Grey), (0.075f, 0.059f, Grey), (0.092f, 0.057f, Grey), (0.092f, 0f, Grey) }, Red);
                b.at = M(new Vector3(0.012f, 0.09f, 0f), new Vector3(0f, 0f, -6f)); b.Round(6, new[] { (0f, 0.006f, Red), (0.075f, 0.006f, Red), (0.075f, 0f, Red) });
                b.at = M(new Vector3(0.019f, 0.162f, 0f), new Vector3(0f, 0f, -58f)); b.Round(6, new[] { (0f, 0.006f, Red), (0.05f, 0.006f, Red), (0.05f, 0f, Red) });
                break;
            case Kind.Cone:
                b.Box(Orange, new Vector3(0f, 0.012f, 0f), new Vector3(0.30f, 0.024f, 0.30f));
                b.Round(10, new[] { (0.024f, 0.115f, Orange), (0.15f, 0.082f, White), (0.24f, 0.058f, Orange), (0.32f, 0.037f, White), (0.36f, 0.027f, Orange), (0.43f, 0.014f, Orange), (0.43f, 0f, Orange) });
                break;
        }
        return s_meshes[k] = b.Done("Guard " + k);
    }
}
