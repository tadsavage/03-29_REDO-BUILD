using GameCore.Inventory;
using UnityEngine;

/// <summary>The smoke of a forklift that blew up (2026-12-30): a ball about 3 m (10 ft) across, rises to the roof, spreads out under it and hangs
/// for a few minutes. Real time, so it also moves while the game is paused in V mode.</summary>
public sealed class ForkliftSmokeCloud : MonoBehaviour
{
    private const int Puffs = 110;
    private const float BurstSeconds = 1.2f, RiseSeconds = 8f, SpreadSeconds = 22f, Lasts = 210f, FadeSeconds = 60f, Spread = 8f;

    private ParticleSystem _ps;
    private readonly ParticleSystem.Particle[] _p = new ParticleSystem.Particle[Puffs];
    private readonly Vector3[] _ball = new Vector3[Puffs];
    private float _age, _ceiling;

    public static void Spawn(Vector3 floor, float ceilingY, Material soft)
    {
        var go = new GameObject("[ForkliftSmoke]");
        go.transform.position = floor;
        var c = go.AddComponent<ForkliftSmokeCloud>();
        c._ceiling = Mathf.Max(3.5f, ceilingY - floor.y);
        c.Make(soft);
    }

    private void Make(Material soft)
    {
        _ps = gameObject.AddComponent<ParticleSystem>();
        _ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var m = _ps.main;
        m.loop = false; m.playOnAwake = false; m.useUnscaledTime = true;
        m.startLifetime = Lasts + 10f; m.startSpeed = 0f; m.maxParticles = Puffs;
        m.simulationSpace = ParticleSystemSimulationSpace.Local;
        var e = _ps.emission; e.enabled = false;
        var s = _ps.shape; s.enabled = false;
        _ps.GetComponent<ParticleSystemRenderer>().sharedMaterial = soft;
        _ps.Play();
        _ps.Emit(Puffs);
        for (int i = 0; i < Puffs; i++) _ball[i] = Random.insideUnitSphere;
    }

    private void LateUpdate()
    {
        _age += Mathf.Min(Time.unscaledDeltaTime, 0.1f);
        if (_age > Lasts) { Destroy(gameObject); return; }
        int n = _ps.GetParticles(_p);
        float burst = 1f - Mathf.Pow(1f - Mathf.Clamp01(_age / BurstSeconds), 3f);
        float rise = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((_age - BurstSeconds) / RiseSeconds));
        float spread = 1f - Mathf.Pow(1f - Mathf.Clamp01((_age - BurstSeconds - RiseSeconds * 0.7f) / SpreadSeconds), 2f);
        float fade = Mathf.Clamp01((Lasts - _age) / FadeSeconds);
        for (int i = 0; i < n; i++)
        {
            var b = _ball[i];
            var at = new Vector3(b.x * 1.5f, 1.5f + b.y * 1.5f, b.z * 1.5f) * burst;                     // the ball
            at.y = Mathf.Lerp(at.y, _ceiling - 0.6f + b.y * 0.9f, rise * Mathf.Lerp(0.75f, 1f, (b.y + 1f) * 0.5f));   // up
            at.x += b.x * Spread * spread; at.z += b.z * Spread * spread;                                // out under the roof
            at.y = Mathf.Lerp(at.y, _ceiling - 0.45f + b.y * 0.35f, spread);
            at.x += Mathf.Sin(_age * 0.21f + i) * 0.35f * rise; at.z += Mathf.Cos(_age * 0.17f + i * 1.7f) * 0.35f * rise;
            float g = 0.09f + 0.12f * (i % 5) / 4f + 0.12f * spread;
            _p[i].position = at;
            _p[i].velocity = Vector3.zero;
            _p[i].remainingLifetime = Lasts;
            _p[i].startSize = Mathf.Lerp(0.5f, 1.5f + (i % 4) * 0.25f, burst) + spread * 1.6f;
            _p[i].startColor = new Color(g, g, g, Mathf.Lerp(0.85f, 0.42f, spread) * fade);
        }
        _ps.SetParticles(_p, n);
    }
}

/// <summary>The forks once they have snapped off: they drop, clang down and lie there until the truck is repaired.</summary>
public sealed class FallingForks : MonoBehaviour
{
    private float _v, _drop, _fallen, _tip;
    private Vector3 _forward;
    private bool _landed;

    /// <summary>A copy of the fork meshes only (never a pallet on them), falling from where they are.</summary>
    public static GameObject From(Transform forks, Vector3 forward, float floorY)
    {
        var root = new GameObject("[FallenForks]");
        var bounds = new Bounds(forks.position, Vector3.zero);
        bool any = false;
        foreach (var r in forks.GetComponentsInChildren<MeshRenderer>())
        {
            var mf = r.GetComponent<MeshFilter>();
            if (mf == null || r.GetComponentInParent<PalletMasterLink>() != null || r.GetComponentInParent<PalletData>() != null) continue;
            if (any) bounds.Encapsulate(r.bounds); else { bounds = r.bounds; any = true; }
        }
        if (!any) { Destroy(root); return null; }
        root.transform.position = bounds.center;
        foreach (var r in forks.GetComponentsInChildren<MeshRenderer>())
        {
            var mf = r.GetComponent<MeshFilter>();
            if (mf == null || r.GetComponentInParent<PalletMasterLink>() != null || r.GetComponentInParent<PalletData>() != null) continue;
            var copy = new GameObject(r.name);
            copy.transform.SetPositionAndRotation(r.transform.position, r.transform.rotation);
            copy.transform.localScale = r.transform.lossyScale;
            copy.transform.SetParent(root.transform, true);
            copy.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
            copy.AddComponent<MeshRenderer>().sharedMaterials = r.sharedMaterials;
        }
        var f = root.AddComponent<FallingForks>();
        f._drop = Mathf.Max(0f, bounds.min.y - floorY);
        forward.y = 0f;
        f._forward = forward.normalized;
        return root;
    }

    private void Update()
    {
        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
        if (_fallen < _drop || !_landed)
        {
            _v += 14f * dt;
            float step = Mathf.Min(_v * dt, _drop - _fallen);
            _fallen += step;
            transform.position += Vector3.down * step + _forward * (1.1f * dt);
            if (_fallen >= _drop - 0.001f) { _landed = true; _tip = 1f; }
            return;
        }
        if (_tip <= 0f) return;
        _tip -= dt * 2.2f;   // a rattle as they settle
        var side = Vector3.Cross(Vector3.up, _forward);
        transform.rotation = Quaternion.AngleAxis(Mathf.Sin(_tip * 22f) * 3f * Mathf.Max(0f, _tip), side) * Quaternion.identity;
    }
}
