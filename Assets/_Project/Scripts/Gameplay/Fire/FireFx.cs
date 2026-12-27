using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// How a fire looks and sounds (2026-12-26): Synty's flame cards on every burning square, growing and dying with it, one column of black smoke, a flickering
/// light, the crackle and the alarm bell. Flames: Resources/Fire (Tools > Fire > Build Fire Pieces); sounds: Art/Tools/fire_fx.py.
/// </summary>
public class FireFx : MonoBehaviour
{
    private sealed class Flame { public GameObject go; public float size; public bool dying; public float seed; }

    private static FireFx s_instance;
    private static GameObject s_flames;
    private readonly Dictionary<Vector2Int, Flame> _all = new();
    private readonly List<Flame> _dying = new();
    private ParticleSystem _smoke;
    private Light _light;
    private AudioSource _crackle, _bell;
    private FireState _s;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { s_instance = null; s_flames = null; }

    public static void Clear() { if (s_instance != null) Destroy(s_instance.gameObject); s_instance = null; }

    /// <summary>Called four times a second: flames where it burns, gone where it does not.</summary>
    public static void Show(FireState s)
    {
        if (s_instance == null)
        {
            if (!s.burning) return;
            var go = new GameObject("FireFx");
            DontDestroyOnLoad(go);
            s_instance = go.AddComponent<FireFx>();
            s_instance.Make();
        }
        s_instance._s = s;
        s_instance.Match();
    }

    private void Make()
    {
        if (s_flames == null) s_flames = Resources.Load<GameObject>("Fire/Flames");
        _smoke = DustPuff.Make("Smoke", transform);
        if (_smoke != null)
        {
            var main = _smoke.main;
            main.useUnscaledTime = false; main.loop = true; main.maxParticles = 420;
            main.startLifetime = new ParticleSystem.MinMaxCurve(3.5f, 6f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.9f, 1.9f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.8f, 1.7f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.05f, 0.05f, 0.05f, 0.62f), new Color(0.20f, 0.18f, 0.17f, 0.42f));
            main.gravityModifier = -0.03f;
            var shape = _smoke.shape; shape.shapeType = ParticleSystemShapeType.Cone; shape.angle = 12f; shape.radius = 0.3f; shape.rotation = new Vector3(-90f, 0f, 0f);
            var size = _smoke.sizeOverLifetime; size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 2.8f));
            var fade = _smoke.colorOverLifetime; var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0.7f, 0.6f), new GradientAlphaKey(0f, 1f) });
            fade.color = g;
        }
        var l = new GameObject("Glow"); l.transform.SetParent(transform, false);
        _light = l.AddComponent<Light>(); _light.type = LightType.Point; _light.color = new Color(1f, 0.5f, 0.16f); _light.shadows = LightShadows.None; _light.intensity = 0f;
        _crackle = Source("Crackle", 0f); _bell = Source("Alarm", 0f);
    }

    private AudioSource Source(string clip, float volume)
    {
        var a = gameObject.AddComponent<AudioSource>();
        a.clip = Resources.Load<AudioClip>("Fire/" + clip); a.loop = true; a.playOnAwake = false; a.volume = volume; a.spatialBlend = 0f;
        return a;
    }

    private void Match()
    {
        foreach (var c in _all.Keys.ToArray())
            if (!_s.burning || !FireRules.Burning(_s, c)) { var f = _all[c]; _all.Remove(c); f.dying = true; foreach (var p in f.go.GetComponentsInChildren<ParticleSystem>()) p.Stop(); _dying.Add(f); }
        if (_s.burning)
            foreach (var q in _s.squares)
                if (!_all.ContainsKey(q.Cell) && s_flames != null)
                {
                    var go = Instantiate(s_flames, FireService.At(q.Cell), Quaternion.Euler(0f, Random.Range(0f, 360f), 0f), transform);
                    _all[q.Cell] = new Flame { go = go, seed = Random.Range(0.85f, 1.2f) };
                    go.transform.localScale = Vector3.one * 0.05f;
                }
        if (!_s.burning && _dying.Count == 0 && _light.intensity <= 0.01f && (_smoke == null || _smoke.particleCount == 0)) Clear();
    }

    private void Update()
    {
        if (_s == null) return;
        float dt = Time.deltaTime; bool running = dt > 0f;
        if (_s.burning)
            foreach (var q in _s.squares)
                if (_all.TryGetValue(q.Cell, out var f))
                {
                    // small at first, full size from the third minute, sinking over the last ones
                    float want = f.seed * Mathf.Lerp(0.45f, 1.15f, Mathf.Clamp01(q.age / 3f)) * Mathf.Lerp(0.45f, 1f, Mathf.Clamp01(q.left / 4f));
                    f.size = Mathf.MoveTowards(f.size, want, dt * 0.5f);
                    f.go.transform.localScale = Vector3.one * Mathf.Max(0.05f, f.size);
                    if (running && _smoke != null && Random.value < dt * 5f * f.size) { _smoke.transform.position = f.go.transform.position + Vector3.up * (0.9f * f.size); _smoke.Emit(1); }
                }
        for (int i = _dying.Count - 1; i >= 0; i--)
        {
            var f = _dying[i];
            f.size -= dt * 0.7f;
            if (f.size <= 0.02f) { Destroy(f.go); _dying.RemoveAt(i); } else f.go.transform.localScale = Vector3.one * f.size;
        }
        int n = _s.burning ? _s.squares.Count : 0;
        if (n > 0) _light.transform.position = Vector3.Lerp(_light.transform.position, FireService.Middle() + Vector3.up * 2.2f, _light.intensity < 0.1f ? 1f : dt * 3f);
        _light.range = 9f + Mathf.Min(14f, n);
        float glow = n == 0 ? 0f : (3.5f + Mathf.Min(9f, n * 0.7f)) * (0.8f + 0.35f * Mathf.PerlinNoise(Time.time * 6f, 0.3f));
        _light.intensity = Mathf.MoveTowards(_light.intensity, glow, dt * 40f);
        // The bell gives way to the loudspeaker, and to the siren once the truck is here.
        float near = Near(n > 0 ? FireService.Middle() : transform.position);
        Play(_crackle, running && n > 0 ? Mathf.Lerp(0.05f, 0.55f, near) : 0f, dt);
        Play(_bell, running && n > 0 && _s.seen && _s.Help <= FireHelp.Called ? (Intercom.Alternating ? 0.03f : 0.14f) * Mathf.Lerp(0.5f, 1f, near) : 0f, dt);
    }

    private static float Near(Vector3 at)
    {
        var cam = Camera.main;
        return cam == null ? 0.5f : 1f - Mathf.Clamp01((Vector3.Distance(cam.transform.position, at) - 12f) / 60f);
    }

    private static void Play(AudioSource a, float volume, float dt)
    {
        a.volume = Mathf.MoveTowards(a.volume, volume * AudioManager.GameVolumeLevel, Time.unscaledDeltaTime * 0.8f);
        if (a.volume > 0.001f && !a.isPlaying && a.clip != null) a.Play(); else if (a.volume <= 0.001f && a.isPlaying) a.Pause();
    }

    private void OnDestroy() { if (s_instance == this) s_instance = null; }

    // ── small things ──────────────────────────────────────────────────────────────────────────────────────

    public static void Sound(string clip, Vector3 at)
    {
        var c = Resources.Load<AudioClip>("Fire/" + clip);
        if (c != null) AudioSource.PlayClipAtPoint(c, at, 0.6f * AudioManager.GameVolumeLevel);
    }

    /// <summary>Where water or foam hits the fire.</summary>
    public static void Steam(Vector3 at)
    {
        var ps = DustPuff.Make("Steam", null);
        if (ps == null) return;
        ps.transform.position = at + Vector3.up * 0.3f;
        var main = ps.main; main.useUnscaledTime = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2.4f); main.startSpeed = new ParticleSystem.MinMaxCurve(0.5f, 1.6f); main.startSize = new ParticleSystem.MinMaxCurve(0.7f, 1.4f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.95f, 0.96f, 0.98f, 0.6f), new Color(0.75f, 0.76f, 0.78f, 0.45f));
        main.gravityModifier = -0.12f;
        ps.Emit(16);
        Destroy(ps.gameObject, 3f);
    }

    /// <summary>The white cone out of an extinguisher; the caller aims it and emits.</summary>
    public static ParticleSystem Foam(Transform parent)
    {
        var ps = DustPuff.Make("Foam", parent);
        if (ps == null) return null;
        var main = ps.main; main.useUnscaledTime = false; main.maxParticles = 260;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 0.6f); main.startSize = new ParticleSystem.MinMaxCurve(0.18f, 0.4f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 1f, 1f, 0.85f), new Color(0.88f, 0.93f, 1f, 0.6f)); main.gravityModifier = 0.08f;
        var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Cone; shape.angle = 7f; shape.radius = 0.02f; shape.rotation = Vector3.zero;
        var size = ps.sizeOverLifetime; size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.4f, 1f, 2.4f));
        return ps;
    }

    /// <summary>A phone with its screen on.</summary>
    public static GameObject Phone()
    {
        var go = new GameObject("Phone");
        void Box(Vector3 size, Vector3 at, Color c, bool lit)
        {
            var b = GameObject.CreatePrimitive(PrimitiveType.Cube); Destroy(b.GetComponent<Collider>());
            b.transform.SetParent(go.transform, false); b.transform.localPosition = at; b.transform.localScale = size;
            var m = b.GetComponent<Renderer>().material; m.SetColor("_BaseColor", c);
            if (lit) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", c * 1.6f); }
        }
        Box(new Vector3(0.19f, 0.10f, 0.012f), Vector3.zero, new Color(0.07f, 0.07f, 0.08f), false);
        Box(new Vector3(0.17f, 0.085f, 0.004f), new Vector3(0f, 0f, -0.008f), new Color(1f, 0.62f, 0.25f), true);
        return go;
    }
}
