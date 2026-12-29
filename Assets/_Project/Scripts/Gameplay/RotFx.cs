using System.Collections.Generic;
using GameCore.Inventory;
using GameCore.Services;
using UnityEngine;

/// <summary>
/// What a rotten pallet looks like (2026-12-23): a green cloud, flies, and slime running from under the cases down the pallet and the rack.
/// It FOLLOWS the pallet from outside its hierarchy on purpose: stacking and the overlap check measure every mesh under a pallet.
/// Made by <see cref="SpoilageService"/>; removes itself when the pallet is gone or no longer rotten.
/// </summary>
public class RotFx : MonoBehaviour
{
    private static readonly Dictionary<GameObject, RotFx> s_all = new();
    private static Material s_slime, s_sludge, s_cloud, s_ice;
    private bool _rats;   // ruined by rats: brown, not green
    private static Transform s_root;

    private Transform _pallet;
    private string _palletId;
    private GameObject _puddle;
    private float _next;
    private Mesh _mesh, _puddleMesh;
    private MaterialPropertyBlock _tint;   // burnt black, or frozen blue

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { s_all.Clear(); s_slime = s_sludge = s_cloud = s_ice = null; s_root = null; }

    public static void On(GameObject pallet, string palletId)
    {
        if (s_all.TryGetValue(pallet, out var old) && old != null) { old._palletId = palletId; return; }
        if (s_root == null) s_root = new GameObject("RotFx").transform;
        var go = new GameObject("Rot");
        go.transform.SetParent(s_root, false);
        var fx = go.AddComponent<RotFx>();
        fx._pallet = pallet.transform; fx._palletId = palletId;
        s_all[pallet] = fx;
        fx.Follow();
        fx.Build(LocalBox(pallet), palletId != null ? palletId.GetHashCode() : 1);
    }

    private void LateUpdate()
    {
        if (_pallet == null) { Destroy(gameObject); return; }
        Follow();
        if (Time.unscaledTime < _next) return;
        _next = Time.unscaledTime + 1f;
        if (!SpoilageService.IsRotten(_palletId)) { Destroy(gameObject); return; }
        Paint();                       // the load is combined into one new mesh after a while, and that one needs it too
        // A puddle belongs on a floor: not in the air under a rack beam or on forks.
        if (_puddle != null) _puddle.SetActive(_pallet.position.y < 1.5f && PalletLifecycleResolver.IsAtRest(_pallet));
    }

    private void Follow() => transform.SetPositionAndRotation(_pallet.position, _pallet.rotation);

    private void OnDestroy()
    {
        if (!ReferenceEquals(_pallet, null) && _pallet != null) s_all.Remove(_pallet.gameObject);
        if (_mesh != null) Destroy(_mesh);
        if (_puddleMesh != null) Destroy(_puddleMesh);
    }

    /// <summary>The pallet and its load as a box in the pallet's own space.</summary>
    private static Bounds LocalBox(GameObject pallet)
    {
        var box = new Bounds(); bool any = false;
        var toLocal = pallet.transform.worldToLocalMatrix;
        foreach (var mf in pallet.GetComponentsInChildren<MeshFilter>(false))
        {
            if (mf.sharedMesh == null) continue;
            var m = toLocal * mf.transform.localToWorldMatrix;
            var b = mf.sharedMesh.bounds;
            for (int i = 0; i < 8; i++)
            {
                var p = m.MultiplyPoint3x4(b.center + Vector3.Scale(b.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, ((i & 4) >> 1) - 1)));
                if (!any) { box = new Bounds(p, Vector3.zero); any = true; } else box.Encapsulate(p);
            }
        }
        var s = pallet.transform.lossyScale;   // we follow position and rotation only
        box.center = Vector3.Scale(box.center, s); box.size = Vector3.Scale(box.size, s);
        return any ? box : new Bounds(new Vector3(0f, 0.7f, 0f), new Vector3(1.2f, 1.4f, 1.2f));
    }

    private void Build(Bounds box, int seed)
    {
        var rng = new System.Random(seed);
        if (s_slime == null)
        {
            s_slime = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "RotSlime" };
            s_slime.SetColor("_BaseColor", new Color(0.33f, 0.62f, 0.07f));
            s_slime.SetFloat("_Smoothness", 0.93f);
            s_slime.SetFloat("_Cull", 0f);
            s_slime.EnableKeyword("_EMISSION");
            s_slime.SetColor("_EmissionColor", new Color(0.05f, 0.13f, 0.01f));
        }
        if (FireService.IsBurnt(_palletId)) { Burn(box); return; }
        if (ServiceLocator.TryGet<InventoryService>(out var inv) && inv != null && SpoilageService.IsFrozen(inv.GetPallet(_palletId))) { Freeze(box, rng); return; }
        _rats = PestService.IsRuined(_palletId);
        if (_rats && s_sludge == null)
        {
            s_sludge = new Material(s_slime) { name = "RatSludge" };
            s_sludge.SetColor("_BaseColor", new Color(0.27f, 0.16f, 0.06f));
            s_sludge.SetColor("_EmissionColor", new Color(0.04f, 0.02f, 0.005f));
        }
        _mesh = Slime(box, rng);
        Part("Slime", _mesh);
        _puddleMesh = Puddle(box, rng);
        _puddle = Part("Puddle", _puddleMesh);
        _puddle.SetActive(false);

        float r = Mathf.Max(box.extents.x, box.extents.z);
        var cloud = DustPuff.Make("Stink", transform);
        if (cloud == null) return;
        if (s_cloud == null) s_cloud = cloud.GetComponent<ParticleSystemRenderer>().sharedMaterial;
        cloud.GetComponent<ParticleSystemRenderer>().sharedMaterial = s_cloud;
        cloud.transform.localPosition = box.center;
        var main = cloud.main;
        main.useUnscaledTime = false; main.loop = true; main.maxParticles = 28;
        main.startLifetime = new ParticleSystem.MinMaxCurve(3f, 5f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.03f, 0.12f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.6f, 1.2f);
        main.startColor = _rats ? new ParticleSystem.MinMaxGradient(new Color(0.34f, 0.22f, 0.09f, 0.46f), new Color(0.52f, 0.38f, 0.20f, 0.30f))
            : new ParticleSystem.MinMaxGradient(new Color(0.42f, 0.78f, 0.10f, 0.34f), new Color(0.62f, 0.80f, 0.16f, 0.24f));
        main.gravityModifier = -0.012f;
        Fade(cloud);
        Shape(cloud, new Vector3(box.size.x * 1.15f, box.size.y, box.size.z * 1.15f), 5f);
        Swirl(cloud, 0.18f, 0.5f);
        cloud.Play();

        var flies = DustPuff.Make("Flies", transform);
        flies.GetComponent<ParticleSystemRenderer>().sharedMaterial = s_cloud;
        flies.transform.localPosition = box.center + Vector3.up * box.extents.y * 0.5f;
        main = flies.main;
        main.useUnscaledTime = false; main.loop = true; main.maxParticles = 14;
        main.startLifetime = new ParticleSystem.MinMaxCurve(3f, 6f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.1f, 0.4f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.045f, 0.07f);
        main.startColor = new Color(0.03f, 0.03f, 0.03f, 1f);
        main.gravityModifier = 0f;
        var grow = flies.sizeOverLifetime; grow.enabled = false;
        var col = flies.colorOverLifetime; col.enabled = false;
        Shape(flies, new Vector3(r * 2.6f, box.size.y * 0.8f, r * 2.6f), 3f);
        Swirl(flies, 1.6f, 1.4f);
        flies.Play();
    }

    private void Tint(Color colour)
    {
        _tint = new MaterialPropertyBlock();
        _tint.SetColor("_BaseColor", colour);
        Paint();
    }

    private void Paint()
    {
        if (_tint == null) return;
        foreach (var r in _pallet.GetComponentsInChildren<Renderer>(true)) r.SetPropertyBlock(_tint);
    }

    /// <summary>Burnt stock: everything on the pallet is black, and a thread of smoke still comes off it. No slime, no flies.</summary>
    private void Burn(Bounds box)
    {
        Tint(new Color(0.05f, 0.046f, 0.043f));
        var smoke = DustPuff.Make("Smoulder", transform);
        if (smoke == null) return;
        if (s_cloud == null) s_cloud = smoke.GetComponent<ParticleSystemRenderer>().sharedMaterial;
        smoke.GetComponent<ParticleSystemRenderer>().sharedMaterial = s_cloud;
        smoke.transform.localPosition = box.center + Vector3.up * box.extents.y;
        var main = smoke.main;
        main.useUnscaledTime = false; main.loop = true; main.maxParticles = 12;
        main.startLifetime = new ParticleSystem.MinMaxCurve(2.5f, 4f); main.startSpeed = new ParticleSystem.MinMaxCurve(0.1f, 0.25f); main.startSize = new ParticleSystem.MinMaxCurve(0.25f, 0.55f);
        main.startColor = new Color(0.28f, 0.27f, 0.26f, 0.35f); main.gravityModifier = -0.03f;
        Fade(smoke);
        Shape(smoke, new Vector3(box.size.x * 0.6f, 0.05f, box.size.z * 0.6f), 1.6f);
        smoke.Play();
    }

    /// <summary>Freezer rot: everything on the pallet turns blue, with a crust of ice on top and icicles off the sides. No slime, no smell.</summary>
    private void Freeze(Bounds box, System.Random rng)
    {
        Tint(new Color(0.22f, 0.45f, 1f));
        if (s_ice == null)
        {
            s_ice = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "FreezerIce" };
            s_ice.SetColor("_BaseColor", new Color(0.78f, 0.92f, 1f));
            s_ice.SetFloat("_Smoothness", 0.95f);
            s_ice.SetFloat("_Cull", 0f);
            s_ice.EnableKeyword("_EMISSION");
            s_ice.SetColor("_EmissionColor", new Color(0.08f, 0.16f, 0.24f));
        }
        _mesh = Ice(box, rng);
        Part("Ice", _mesh).GetComponent<MeshRenderer>().sharedMaterial = s_ice;
    }

    /// <summary>Icicles round the top edge and half way down, and low lumps of ice on the top cases.</summary>
    private static Mesh Ice(Bounds b, System.Random rng)
    {
        float R(float lo, float hi) => lo + (float)rng.NextDouble() * (hi - lo);
        var v = new List<Vector3>(); var t = new List<int>();
        void Spike(Vector3 at, float wide, float tall)   // tall under 0 hangs
        {
            int n = v.Count;
            v.Add(at + new Vector3(-wide, 0f, -wide)); v.Add(at + new Vector3(wide, 0f, -wide));
            v.Add(at + new Vector3(wide, 0f, wide)); v.Add(at + new Vector3(-wide, 0f, wide));
            v.Add(at + Vector3.up * tall);
            for (int i = 0; i < 4; i++) { t.Add(n + i); t.Add(n + 4); t.Add(n + (i + 1) % 4); }
        }
        for (int side = 0; side < 4; side++)
        {
            bool alongX = side < 2;
            float sign = side % 2 == 0 ? 1f : -1f, half = alongX ? b.extents.x : b.extents.z;
            var right = alongX ? Vector3.right : Vector3.forward;
            var face = b.center + (alongX ? Vector3.forward : Vector3.right) * sign * ((alongX ? b.extents.z : b.extents.x) + 0.01f);
            foreach (float height in new[] { b.max.y, b.center.y })
                for (int i = 0; i < 11; i++)
                {
                    var at = face + right * Mathf.Lerp(-half, half, (i + R(0.1f, 0.9f)) / 11f);
                    at.y = height - R(0f, 0.02f);
                    Spike(at, R(0.012f, 0.028f), -R(0.05f, height == b.max.y ? 0.28f : 0.14f));
                }
        }
        for (int i = 0; i < 40; i++)
            Spike(new Vector3(b.center.x + R(-b.extents.x, b.extents.x), b.max.y - 0.005f, b.center.z + R(-b.extents.z, b.extents.z)), R(0.03f, 0.09f), R(0.02f, 0.07f));
        return Bake(v, t);
    }

    /// <summary>One burst of green where a pallet lands in the dumpster.</summary>
    public static void Splat(Vector3 at)
    {
        var ps = DustPuff.Make("Splat", null);
        if (ps == null) return;
        ps.transform.position = at;
        var main = ps.main;
        main.useUnscaledTime = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.6f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 1.8f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.42f, 0.70f, 0.12f, 0.8f), new Color(0.60f, 0.52f, 0.35f, 0.8f));
        ps.Emit(45);
        Destroy(ps.gameObject, 3f);
    }

    private static void Shape(ParticleSystem ps, Vector3 size, float rate)
    {
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box; shape.scale = size; shape.rotation = Vector3.zero;
        var e = ps.emission; e.enabled = true; e.rateOverTime = rate;
    }

    private static void Swirl(ParticleSystem ps, float strength, float frequency)
    {
        var n = ps.noise;
        n.enabled = true; n.strength = strength; n.frequency = frequency; n.scrollSpeed = 0.6f; n.quality = ParticleSystemNoiseQuality.Medium;
    }

    private static void Fade(ParticleSystem ps)
    {
        var c = ps.colorOverLifetime; c.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                  new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.25f), new GradientAlphaKey(0f, 1f) });
        c.color = g;
    }

    private GameObject Part(string name, Mesh mesh)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = _rats ? s_sludge : s_slime;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return go;
    }

    // ── slime ─────────────────────────────────────────────────────────────────────────────────────────────

    /// <summary>Runs of slime on all four sides: each starts under a layer of cases, thins out, ends in a fat drop. The low ones hang past the pallet.</summary>
    private static Mesh Slime(Bounds b, System.Random rng)
    {
        float R(float lo, float hi) => lo + (float)rng.NextDouble() * (hi - lo);
        var v = new List<Vector3>(); var t = new List<int>();
        const float woodTop = 0.16f;
        float load = Mathf.Max(0.1f, b.size.y - woodTop);
        int layers = Mathf.Clamp(Mathf.RoundToInt(load / 0.28f), 1, 7);
        for (int side = 0; side < 4; side++)
        {
            bool alongX = side < 2;
            float sign = side % 2 == 0 ? 1f : -1f;
            float half = alongX ? b.extents.x : b.extents.z;
            var right = alongX ? Vector3.right : Vector3.forward;
            var outward = (alongX ? Vector3.forward : Vector3.right) * sign;
            var face = b.center + outward * ((alongX ? b.extents.z : b.extents.x) + 0.004f);
            int runs = 9;
            for (int i = 0; i < runs; i++)
            {
                float x = Mathf.Lerp(-half, half, (i + R(0.15f, 0.85f)) / runs);
                int layer = i < 4 ? 0 : rng.Next(layers);   // half of them leak from the bottom cases
                float top = b.min.y + woodTop + load * layer / layers + R(0f, 0.03f);
                float len = layer == 0 ? woodTop + R(0.02f, 0.38f) : R(0.15f, 0.75f);
                Run(v, t, new Vector3(face.x, 0f, face.z) + right * x, right, outward, top, len, R(0.022f, 0.05f), R(0f, 6f));
            }
        }
        return Bake(v, t);
    }

    private static void Run(List<Vector3> v, List<int> t, Vector3 foot, Vector3 right, Vector3 outward, float top, float len, float w, float phase)
    {
        const int rows = 9;
        int at = v.Count;
        for (int i = 0; i <= rows; i++)
        {
            float k = i / (float)rows;
            float width = k < 0.12f ? Mathf.Lerp(w * 3f, w * 1.2f, k / 0.12f)      // spreads out along the seam it leaks from
                        : k < 0.8f ? Mathf.Lerp(w * 1.2f, w * 0.7f, (k - 0.12f) / 0.68f)
                        : w * 1.25f * Mathf.Sin(Mathf.PI * Mathf.Lerp(0.2f, 1f, (k - 0.8f) / 0.2f));   // the drop at the end
            float thick = k < 0.8f ? 0.014f : 0.03f * Mathf.Sin(Mathf.PI * Mathf.Lerp(0.2f, 1f, (k - 0.8f) / 0.2f));
            var c = foot + Vector3.up * (top - len * k) + right * (Mathf.Sin(phase + k * 5f) * 0.012f);
            v.Add(c - right * width); v.Add(c + outward * thick); v.Add(c + right * width);
            if (i == rows) break;
            for (int s = 0; s < 2; s++)
            {
                int a = at + i * 3 + s;
                t.Add(a); t.Add(a + 1); t.Add(a + 3); t.Add(a + 1); t.Add(a + 4); t.Add(a + 3);
            }
        }
    }

    private static Mesh Puddle(Bounds b, System.Random rng)
    {
        const int n = 28;
        var v = new List<Vector3> { new Vector3(b.center.x, b.min.y + 0.035f, b.center.z) }; var t = new List<int>();
        float phase = (float)rng.NextDouble() * 6f;
        for (int ring = 0; ring < 2; ring++)
            for (int i = 0; i < n; i++)
            {
                float a = i * Mathf.PI * 2f / n;
                float wob = 1.22f + 0.14f * Mathf.Sin(a * 3f + phase) + 0.09f * Mathf.Sin(a * 7f + phase * 2f) + (ring == 1 ? 0.07f : 0f);
                v.Add(new Vector3(b.center.x + Mathf.Cos(a) * b.extents.x * wob, b.min.y + (ring == 0 ? 0.03f : 0.004f), b.center.z + Mathf.Sin(a) * b.extents.z * wob));
            }
        for (int i = 0; i < n; i++)
        {
            int j = (i + 1) % n;
            t.Add(0); t.Add(1 + j); t.Add(1 + i);
            t.Add(1 + i); t.Add(1 + j); t.Add(1 + n + i); t.Add(1 + j); t.Add(1 + n + j); t.Add(1 + n + i);
        }
        return Bake(v, t);
    }

    private static Mesh Bake(List<Vector3> v, List<int> t)
    {
        var m = new Mesh { name = "RotSlime" };
        m.SetVertices(v); m.SetTriangles(t, 0);
        m.RecalculateNormals(); m.RecalculateBounds();
        return m;
    }
}
