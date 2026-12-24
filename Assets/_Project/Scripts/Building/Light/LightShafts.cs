using System.Collections.Generic;
using GameCore.Building.Roof;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// The soft beams under skylights and behind sunny windows (2026-12-24). Every beam is a slanted box; all of them are ONE mesh with one material, and
/// the shader works out per pixel how much beam lies behind it (Resources/Light/LightShaft.shader). No fog, no depth texture.
/// </summary>
public class LightShafts : MonoBehaviour
{
    struct Beam { public Vector3 o, u, v, d; public float strength; }

    const int MotesMax = 420;
    const float MotesPerCubicMetre = 0.9f, ToasterMotes = 0.6f;
    static readonly int Power = Shader.PropertyToID("_Power"), FloorY = Shader.PropertyToID("_FloorY");

    /// <summary>For measuring: beams and dust off.</summary>
    public static bool Off;

    readonly List<Beam> _beams = new();
    MeshRenderer _renderer;
    Mesh _mesh;
    Material _look;
    ParticleSystem _dust;
    int _shade = -1;
    Vector3 _sun;
    float _owed, _motes;                                 // still to be made; wanted in the air at once
    bool _fill;
    ParticleSystem.Particle[] _buffer;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => Off = false;

    void Awake()
    {
        var go = new GameObject("Beams") { layer = 2 };
        go.transform.SetParent(transform, false);
        _mesh = new Mesh { name = "LightShafts" };
        _mesh.MarkDynamic();
        go.AddComponent<MeshFilter>().sharedMesh = _mesh;
        _renderer = go.AddComponent<MeshRenderer>();
        _look = new Material(Resources.Load<Material>("Light/LightShaft"));
        _renderer.sharedMaterial = _look;
        _renderer.shadowCastingMode = ShadowCastingMode.Off;
        _renderer.receiveShadows = false;
        _renderer.lightProbeUsage = LightProbeUsage.Off;
        _renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        _renderer.enabled = false;
    }

    void OnDestroy() { if (_mesh != null) Destroy(_mesh); if (_look != null) Destroy(_look); }

    void LateUpdate()
    {
        var shade = SunShade.Instance; var roof = RoofService.Instance;
        float power = DayNightCycle.SunPower;
        if (Off || shade == null || roof == null || !roof.Built || power < 0.02f) { _renderer.enabled = false; if (_dust != null) _dust.Clear(); return; }
        if (shade.Version != _shade || Vector3.Angle(_sun, DayNightCycle.SunDirection) > 0.5f)
        {
            _shade = shade.Version; _sun = DayNightCycle.SunDirection;
            Find(shade, roof);
            Draw();
            _fill = true;
            _look.SetFloat(FloorY, shade.FloorWorldY);
        }
        _renderer.enabled = _beams.Count > 0;
        _look.SetFloat(Power, power);
        Dust(power);
    }

    void Find(SunShade shade, RoofService roof)
    {
        _beams.Clear();
        if (_sun.y > -0.15f) return;                     // too low: endless beams
        var grid = roof.Grid; float cell = grid.CellSize, frame = SkylightRules.FrameWidth;
        foreach (var u in SkylightService.Open)
        {
            var r = u.Footprint;
            var o = grid.Origin + new Vector3(r.x * cell + frame, 0f, r.y * cell + frame); o.y = roof.DeckWorldY - ShadeMesh.BelowDeck;
            _beams.Add(new Beam { o = o, u = Vector3.right * (r.width * cell - 2f * frame), v = Vector3.forward * (r.height * cell - 2f * frame), d = _sun * ((o.y - shade.FloorWorldY) / -_sun.y), strength = 1f });
        }
        foreach (var w in shade.Openings)
        {
            if (!w.glass) continue;
            var along = (w.b - w.a).normalized; var into = Vector3.Cross(along, Vector3.up);
            float facing = Vector3.Dot(into, _sun); if (facing < 0f) { into = -into; facing = -facing; }
            if (facing < 0.2f) continue;                 // the sun only grazes this wall
            var middle = (w.a + w.b) * 0.5f;
            Vector2Int inside = grid.WorldToCell(middle + into * cell), outside = grid.WorldToCell(middle - into * cell);
            if (!roof.HasRoofAt(inside) || roof.HasRoofAt(outside) || roof.HasWallAt(outside)) continue;
            var o = w.a + along * w.hole.xMin; o.y = shade.FloorWorldY + w.hole.yMin;
            _beams.Add(new Beam { o = o, u = along * w.hole.width, v = Vector3.up * w.hole.height, d = _sun * (w.hole.yMax / -_sun.y), strength = 0.9f });
        }
    }

    // ── the mesh: eight corners a side, each knowing where it is inside its beam and how to turn world into beam ──

    static readonly int[] Faces = { 0, 1, 3, 2, 4, 5, 7, 6, 0, 1, 5, 4, 2, 3, 7, 6, 0, 2, 6, 4, 1, 3, 7, 5 };

    void Draw()
    {
        var verts = new List<Vector3>(); var tris = new List<int>(); var size = new List<Vector4>();
        var rx = new List<Vector4>(); var ry = new List<Vector4>(); var rz = new List<Vector4>();
        foreach (var b in _beams)
        {
            var m = new Matrix4x4(b.u, b.v, b.d, new Vector4(b.o.x, b.o.y, b.o.z, 1f)).inverse;
            var middle = b.o + (b.u + b.v + b.d) * 0.5f;
            // The warm patch where it lands, just above the floor.
            {
                int n = verts.Count; float y = SunShade.Instance.FloorWorldY + 0.04f;
                for (int i = 0; i < 4; i++)
                {
                    float u = i is 1 or 2 ? 1f : 0f, v = i >= 2 ? 1f : 0f;
                    var p = b.o + b.u * u + b.v * v;
                    verts.Add(p + _sun * ((p.y - y) / -_sun.y));
                    size.Add(new Vector4(b.u.magnitude, b.v.magnitude, b.d.magnitude, -b.strength));
                    rx.Add(m.GetRow(0)); ry.Add(m.GetRow(1)); rz.Add(m.GetRow(2));
                }
                bool up = Vector3.Cross(verts[n + 1] - verts[n], verts[n + 2] - verts[n]).y > 0f;
                if (up) tris.AddRange(new[] { n, n + 1, n + 2, n, n + 2, n + 3 }); else tris.AddRange(new[] { n, n + 2, n + 1, n, n + 3, n + 2 });
            }
            for (int f = 0; f < 24; f += 4)
            {
                int n = verts.Count; var c = Vector3.zero;
                for (int i = 0; i < 4; i++)
                {
                    int k = Faces[f + i];
                    var p = b.o + b.u * (k & 1) + b.v * ((k >> 1) & 1) + b.d * ((k >> 2) & 1);
                    verts.Add(p); c += p * 0.25f;
                    size.Add(new Vector4(b.u.magnitude, b.v.magnitude, b.d.magnitude, b.strength));
                    rx.Add(m.GetRow(0)); ry.Add(m.GetRow(1)); rz.Add(m.GetRow(2));
                }
                bool outward = Vector3.Dot(Vector3.Cross(verts[n + 1] - verts[n], verts[n + 2] - verts[n]), c - middle) > 0f;
                if (outward) tris.AddRange(new[] { n, n + 1, n + 2, n, n + 2, n + 3 }); else tris.AddRange(new[] { n, n + 2, n + 1, n, n + 3, n + 2 });
            }
        }
        _renderer.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        _mesh.Clear();
        _mesh.SetVertices(verts); _mesh.SetUVs(0, size); _mesh.SetUVs(1, rx); _mesh.SetUVs(2, ry); _mesh.SetUVs(3, rz);
        _mesh.SetTriangles(tris, 0);
        _mesh.RecalculateBounds();
    }

    // ── dust in the light, like on the title screen; fewer flecks on Toaster ───────────────────────────────

    const float LifeMin = 9f, LifeMax = 16f;

    void Dust(float power)
    {
        if (_beams.Count == 0) { if (_dust != null) _dust.Clear(); return; }
        if (_dust == null) { _dust = MakeDust(); _fill = true; }
        if (_fill)
        {   // new beams: full of dust from the first frame, every fleck at another point of its life
            _fill = false;
            _motes = 0f;
            foreach (var b in _beams) _motes += Mathf.Clamp(Volume(b) * MotesPerCubicMetre, 12f, 90f);
            _motes = Mathf.Min(_motes, MotesMax);
            _dust.Clear();
            int now = Mathf.RoundToInt(_motes * Share);
            for (int i = 0; i < now; i++) Fleck(power);
            _buffer ??= new ParticleSystem.Particle[MotesMax * 2];
            int n = _dust.GetParticles(_buffer);
            for (int i = 0; i < n; i++) _buffer[i].remainingLifetime = _buffer[i].startLifetime * Random.value;
            _dust.SetParticles(_buffer, n);
            return;
        }
        _owed = Mathf.Min(_owed + _motes * Share / ((LifeMin + LifeMax) * 0.5f) * Time.unscaledDeltaTime, 10f);
        for (; _owed >= 1f; _owed--) Fleck(power);
    }

    static float Share => GraphicsPresetManager.Instance != null && GraphicsPresetManager.Instance.CurrentPreset == GraphicsPresetManager.Preset.Toaster ? ToasterMotes : 1f;
    static float Volume(Beam b) => Mathf.Abs(Vector3.Dot(Vector3.Cross(b.u, b.v), b.d));

    void Fleck(float power)
    {
        // Big beams get more of it.
        float pick = 0f; foreach (var b in _beams) pick += Mathf.Max(3f, Volume(b));
        pick *= Random.value;
        var beam = _beams[0];
        foreach (var b in _beams) { beam = b; if ((pick -= Mathf.Max(3f, Volume(b))) <= 0f) break; }
        var at = beam.o + beam.u * Random.Range(0.06f, 0.94f) + beam.v * Random.Range(0.06f, 0.94f) + beam.d * Random.Range(0.08f, 0.96f);
        if (at.y < SunShade.Instance.FloorWorldY + 0.2f) return;
        var color = Color.Lerp(new Color(1f, 0.92f, 0.72f, 0.95f), new Color(1f, 0.78f, 0.5f, 0.6f), Random.value);
        color.a *= power;
        _dust.Emit(new ParticleSystem.EmitParams
        {
            position = at, velocity = Random.onUnitSphere * Random.Range(0.01f, 0.06f), startLifetime = Random.Range(LifeMin, LifeMax),
            startSize = Random.Range(0.05f, 0.12f), startColor = color,
        }, 1);
    }

    ParticleSystem MakeDust()
    {
        var go = new GameObject("BeamDust") { layer = 2 };
        go.transform.SetParent(transform, false);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main; main.simulationSpace = ParticleSystemSimulationSpace.World; main.maxParticles = MotesMax * 2; main.playOnAwake = false; main.useUnscaledTime = true;
        var emission = ps.emission; emission.enabled = false;
        var shape = ps.shape; shape.enabled = false;
        var noise = ps.noise; noise.enabled = true; noise.strength = 0.12f; noise.frequency = 0.22f; noise.scrollSpeed = 0.08f;
        var fade = ps.colorOverLifetime; fade.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(1f, 0.75f), new GradientAlphaKey(0f, 1f) });
        fade.color = g;
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = Resources.Load<Material>("Light/BeamDust");
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
        ps.Play();
        return ps;
    }
}
