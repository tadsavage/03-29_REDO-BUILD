using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>The disco of the awards show: a darker room, mirror balls, sweeping coloured beams, and for the winner a giant bulb sign that comes on far too bright,
/// then calms down while rats run past in front. Built by Tools > Podium > Build Stage, driven by <see cref="PodiumShow"/>. Everything moves smoothly: no strobe.</summary>
public class PodiumDisco : MonoBehaviour
{
    public Light[] house;               // the normal lights
    public Transform[] balls;
    public Light[] ballLights;          // point lights with the dots as a cookie
    public Light[] beams;               // spots; their child is the beam you can see
    public Transform sign;
    public MeshRenderer[] letters;
    public MeshRenderer[] chase;        // round the edge, in running order
    public Light signLight;
    public Volume volume;
    public GameObject runner;           // the rat to copy
    public Transform peeker;            // hangs in front of the camera: one rat, sitting up, photobombs the picture
    public Transform peekHead;
    public Transform peekShades;
    public Transform[] peekLids;

    public const float Blackout = 0.7f, Blind = 2.6f;       // seconds: dark first, then how long the glare takes to calm down
    private const float RatsFrom = 2.2f;
    private const int Rats = 18;

    private static readonly Color[] Palette = { new(1f, 0.12f, 0.45f), new(0.12f, 0.65f, 1f), new(1f, 0.62f, 0.08f), new(0.55f, 0.18f, 1f), new(0.15f, 1f, 0.45f), new(1f, 0.20f, 0.12f) };
    private static readonly int BaseColor = Shader.PropertyToID("_BaseColor"), Emission = Shader.PropertyToID("_EmissionColor");
    private static readonly Color Warm = new(1f, 0.46f, 0.09f);

    private class Runner { public Transform t; public Vector3 from; public float dir, speed, delay, scale, bob; }
    private readonly List<Runner> _rats = new();
    private readonly List<Material> _mats = new();
    private Material _letterMat;
    private readonly Material[] _chaseMats = new Material[3];
    private float[] _houseFull, _ballFull, _beamFull;
    private Renderer[] _beamLook;
    private MaterialPropertyBlock _block;
    private Bloom _bloom;
    private ColorAdjustments _exposure;
    private float _bloom0, _exposure0, _t, _level = 0.55f;

    /// <summary>How much of the normal light in the room is left (1 = as bright as an ordinary day).</summary>
    public float Room { get; private set; } = 0.5f;

    private void Awake()
    {
        _block = new MaterialPropertyBlock();
        _houseFull = Powers(house); _ballFull = Powers(ballLights); _beamFull = Powers(beams);
        _beamLook = new Renderer[beams.Length];
        for (int i = 0; i < beams.Length; i++) _beamLook[i] = beams[i].GetComponentInChildren<Renderer>(true);
        Material Own(Material m) { var c = new Material(m); _mats.Add(c); return c; }
        _letterMat = Own(letters[0].sharedMaterial);
        foreach (var r in letters) r.sharedMaterial = _letterMat;
        for (int i = 0; i < 3; i++) _chaseMats[i] = Own(chase[0].sharedMaterial);
        for (int i = 0; i < chase.Length; i++) chase[i].sharedMaterial = _chaseMats[i % 3];
        var p = volume.profile;         // a copy of its own
        if (p.TryGet(out _bloom)) _bloom0 = _bloom.intensity.value;
        if (p.TryGet(out _exposure)) _exposure0 = _exposure.postExposure.value;
        sign.gameObject.SetActive(false);
    }

    private static float[] Powers(Light[] l) { var p = new float[l.Length]; for (int i = 0; i < p.Length; i++) p[i] = l[i].intensity; return p; }

    private void OnDestroy()
    {
        foreach (var m in _mats) if (m != null) Destroy(m);
        if (volume != null && volume.HasInstantiatedProfile()) Destroy(volume.profile);
    }

    /// <summary>How blinding the sign is: 0 in the dark, 1 when it comes on, back to 0.</summary>
    public static float Glare(float party)
    {
        float t = party - Blackout;
        if (t < 0f) return 0f;
        return t < 0.1f ? t / 0.1f : Mathf.Pow(1f - Mathf.Clamp01((t - 0.1f) / Blind), 2.2f);
    }

    /// <param name="party">Seconds since the winner's finale began, below 0 = not yet.</param>
    /// <param name="calm">Somebody is being introduced: the colours step back so that faces stay readable.</param>
    public void Tick(float dt, float party, bool calm)
    {
        _t += dt;
        bool on = party >= Blackout, dark = party >= 0f && !on;
        float glare = Glare(party);
        _level = Mathf.MoveTowards(_level, dark ? 0f : on ? 1f : calm ? 0.42f : 0.75f, dt * (dark ? 3.5f : 1.2f));
        Room = Mathf.MoveTowards(Room, dark ? 0.03f : on ? 0.34f : calm ? 0.62f : 0.46f, dt * (dark ? 2.5f : 0.6f));
        for (int i = 0; i < house.Length; i++) house[i].intensity = _houseFull[i] * Room;

        for (int i = 0; i < balls.Length; i++)
        {
            balls[i].localRotation = Quaternion.Euler(0f, _t * (i % 2 == 0 ? 26f : -21f), 0f);
            ballLights[i].intensity = _ballFull[i] * _level;
        }
        for (int i = 0; i < beams.Length; i++)
        {
            float u = _t * (0.34f + 0.05f * i) + i * 1.7f;
            var to = new Vector3(Mathf.Sin(u) * 4.2f, 0.7f + Mathf.Sin(u * 0.63f + i) * 1.1f, Mathf.Cos(u * 0.8f) * 1.6f);
            var l = beams[i];
            l.transform.localRotation = Quaternion.LookRotation(to - l.transform.localPosition);
            float c = Mathf.Repeat(_t * 0.16f + i, Palette.Length); int a = (int)c;
            l.color = Color.Lerp(Palette[a], Palette[(a + 1) % Palette.Length], Mathf.SmoothStep(0f, 1f, c - a));
            l.intensity = _beamFull[i] * _level;
        }
        Sign(on, glare);
        RunRats(party - RatsFrom);
        Peek(party - PeekFrom);
        if (_bloom != null) _bloom.intensity.value = _bloom0 + glare * 2.6f;
        if (_exposure != null) _exposure.postExposure.value = _exposure0 + glare * 2.1f;
    }

    /// <summary>The visible beams turn their flat side to the camera.</summary>
    public void Face(Camera cam)
    {
        for (int i = 0; i < beams.Length; i++)
        {
            var l = beams[i].transform; var look = _beamLook[i];
            var n = Vector3.ProjectOnPlane(l.position - cam.transform.position, l.forward);
            if (n.sqrMagnitude > 0.001f) look.transform.rotation = Quaternion.LookRotation(n, l.forward);
            var c = beams[i].color; c.a = 0.42f * _level;
            _block.SetColor(BaseColor, c);
            look.SetPropertyBlock(_block);
        }
    }

    private void Sign(bool on, float glare)
    {
        if (on && !sign.gameObject.activeSelf) sign.gameObject.SetActive(true);
        if (!on) { signLight.intensity = 0f; return; }
        float swell = 0.85f + 0.15f * Mathf.Sin(_t * Mathf.PI * 2f);        // with the beat
        _letterMat.SetColor(Emission, Warm * (1.9f * swell + glare * 34f));
        int lit = (int)(_t * 4f) % 3;
        for (int i = 0; i < 3; i++) _chaseMats[i].SetColor(Emission, Warm * ((i == lit ? 3.4f : 0.30f) + glare * 28f));
        signLight.intensity = 38f + glare * 420f;
    }

    // ── the photobomb: slides in, looks left, looks right, blinks over his shades, slides out. Nothing else moves. ──

    private const float PeekFrom = 4.9f, PeekTime = 6.5f, Below = 1.25f;
    private static float Soft(float a, float b, float x) { x = Mathf.InverseLerp(a, b, x); return x * x * (3f - 2f * x); }

    /// <summary>How far he is in the picture, 0 to 1.</summary>
    public static float PeekUp(float t) => Soft(0f, 1.3f, t) * (1f - Soft(5.3f, PeekTime, t));
    /// <summary>Where he looks: -1 = left of the picture, 1 = right, 0 = at you.</summary>
    public static float PeekTurn(float t) => -Soft(1.5f, 1.8f, t) + 2f * Soft(2.4f, 2.8f, t) - Soft(3.4f, 3.7f, t);
    /// <summary>How far his shades have slid down his nose.</summary>
    public static float PeekLook(float t) => Soft(3.8f, 4.05f, t) * (1f - Soft(4.95f, 5.2f, t));
    /// <summary>1 = eyes shut. Twice.</summary>
    public static float PeekBlink(float t) => Mathf.Max(1f - Mathf.Clamp01(Mathf.Abs(t - 4.35f) / 0.12f), 1f - Mathf.Clamp01(Mathf.Abs(t - 4.72f) / 0.12f));

    private bool _posed;
    private Vector3 _peekAt, _shadesAt, _lidSize, _lidAt;
    private Quaternion _headRest;

    private void Peek(float t)
    {
        if (peeker == null) return;
        if (!_posed)
        {
            _posed = true;
            _peekAt = peeker.localPosition; _shadesAt = peekShades.localPosition; _lidSize = peekLids[0].localScale; _lidAt = peekLids[0].localPosition;
            _headRest = Quaternion.Inverse(peeker.rotation) * peekHead.rotation;
        }
        bool on = t > 0f && t < PeekTime;
        if (peeker.gameObject.activeSelf != on) peeker.gameObject.SetActive(on);
        if (!on) return;
        peeker.localPosition = _peekAt + Vector3.down * ((1f - PeekUp(t)) * Below);
        peekHead.rotation = peeker.rotation * Quaternion.Euler(0f, PeekTurn(t) * -34f, 0f) * _headRest;
        peekShades.localPosition = _shadesAt + peekShades.localRotation * Vector3.Scale(peekShades.localScale, new Vector3(0f, -0.0165f, -0.006f)) * PeekLook(t);
        float shut = PeekBlink(t);
        foreach (var lid in peekLids)
        {
            lid.gameObject.SetActive(shut > 0.02f);
            lid.localScale = new Vector3(_lidSize.x, _lidSize.y * shut, _lidSize.z);
            lid.localPosition = _lidAt + Vector3.up * (_lidSize.y * 0.5f * (1f - shut));
        }
    }

    // ── the rats ──

    /// <summary>Behind the black, before the show: all of them stand in the picture for a moment, so that they are not drawn for the first time while they run.</summary>
    public void WarmUp(bool show)
    {
        if (runner == null) return;
        if (_rats.Count == 0) Release();
        for (int i = 0; i < _rats.Count; i++) { _rats[i].t.localPosition = new Vector3((i % 6 - 2.5f) * 0.9f, 0f, -1f); _rats[i].t.gameObject.SetActive(show); }
    }

    private void RunRats(float t)
    {
        if (t < 0f || runner == null) return;
        if (_rats.Count == 0) Release();
        foreach (var r in _rats)
        {
            float x = (t - r.delay) * r.speed;
            const float Way = 19f;
            bool run = x >= 0f;
            if (run && x > Way) { r.delay = t + Random.Range(0.2f, 2.2f); r.dir = -r.dir; run = false; }       // and back again
            if (r.t.gameObject.activeSelf != run) { r.t.gameObject.SetActive(run); if (run) Go(r); }
            if (!run) continue;
            var at = r.from; at.x = (x - Way * 0.5f) * r.dir;
            at.z += Mathf.Sin(x * 0.8f + r.bob) * 0.22f; at.y = Mathf.Abs(Mathf.Sin(x * 2.6f + r.bob)) * 0.07f;
            r.t.localPosition = at;
            float slip = Mathf.Cos(x * 0.8f + r.bob) * 0.176f;
            r.t.localRotation = Quaternion.LookRotation(new Vector3(-r.dir, 0f, -slip));        // a rat looks along its own -Z
        }
    }

    private void Release()
    {
        for (int i = 0; i < Rats; i++)
        {
            var go = Instantiate(runner, transform);
            go.name = "Runner" + i;
            float s = i == 0 ? 6.2f : Random.Range(2.6f, 4.6f);
            go.transform.localScale = Vector3.one * s;
            if (i % 3 != 0) foreach (var t in go.GetComponentsInChildren<Transform>(true)) if (t.name == "Shades") { t.gameObject.SetActive(false); break; }
            foreach (var r in go.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = ShadowCastingMode.On;
            go.SetActive(false);
            _rats.Add(new Runner { t = go.transform, scale = s, dir = i % 5 == 4 ? -1f : 1f, speed = Random.Range(4.2f, 6.6f), delay = i * 0.16f + Random.Range(0f, 0.15f), bob = i * 1.3f, from = new Vector3(0f, 0f, Mathf.Lerp(-2.7f, -1.15f, (i * 0.618f) % 1f)) });
        }
    }

    private static void Go(Runner r)
    {
        var a = r.t.GetComponent<Animator>();
        a.speed = Mathf.Clamp(r.speed / r.scale, 0.7f, 1.8f);
        a.SetBool("IsWalking", true);
        a.Play("Scurry", 0, Mathf.Repeat(r.bob, 1f));
    }
}
