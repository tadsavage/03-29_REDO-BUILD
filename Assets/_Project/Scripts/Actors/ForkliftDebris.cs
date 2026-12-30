using UnityEngine;

/// <summary>
/// Pieces knocked off a forklift (2026-12-30): they fly 5 to 10 feet, bounce, skitter and come to rest as trash the sanitation porter sweeps up
/// (<see cref="LitterService.AddPart"/>, saved with the game). Own arithmetic, not physics bodies: the warehouse's colliders are click areas only.
/// </summary>
public sealed class ForkliftDebris : MonoBehaviour
{
    private const float Gravity = 12f, Bounce = 0.38f, Friction = 4.5f;
    private static Mesh[] s_mesh;
    private static Material[] s_mat;
    private Vector3 _v, _spin;
    private float _floor, _age;
    private int _seed;
    private PhysicsScene _solids;
    private bool _hasSolids;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { s_mesh = null; s_mat = null; }

    /// <summary>Three shapes: a torn panel, a lump and a bent strip.</summary>
    public static int Shape(int seed) => seed % 3;
    public static Mesh MeshOf(int shape) { Build(); return s_mesh[shape]; }
    public static Material MaterialOf(int shape) { Build(); return s_mat[shape]; }
    /// <summary>How a piece lies on the floor, the same for the flying one and the one that stays.</summary>
    public static Quaternion Rest(int seed) => Quaternion.Euler(seed % 9 - 4, seed * 37 % 360, seed % 7 - 3);
    public static float Size(int seed) => 0.8f + seed % 7 * 0.11f;

    public static void Spray(Vector3 point, Vector3 normal, float strength01, int count, float floorY, PhysicsScene? solids = null)
    {
        normal.y = 0f;
        if (normal.sqrMagnitude < 0.001f) normal = Random.insideUnitSphere;
        normal.y = 0f; normal.Normalize();
        for (int i = 0; i < count; i++)
        {
            var go = new GameObject("[ForkliftPiece]");
            var d = go.AddComponent<ForkliftDebris>();
            d._seed = Random.Range(1, 9999);
            go.transform.SetPositionAndRotation(point + Random.insideUnitSphere * 0.15f, Random.rotation);
            go.transform.localScale = Vector3.one * Size(d._seed);
            go.AddComponent<MeshFilter>().sharedMesh = MeshOf(Shape(d._seed));
            go.AddComponent<MeshRenderer>().sharedMaterial = MaterialOf(Shape(d._seed));
            var away = Quaternion.Euler(0f, Random.Range(-75f, 75f), 0f) * normal;
            d._v = away * Random.Range(1.8f, Mathf.Lerp(2.8f, 4.2f, strength01)) + Vector3.up * Random.Range(1.8f, 3.6f);
            d._spin = Random.insideUnitSphere * 720f;
            d._floor = floorY;
            if (solids.HasValue) { d._solids = solids.Value; d._hasSolids = true; }
        }
    }

    private void Update()
    {
        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);   // V also works while the game is paused
        _age += dt;
        var p = transform.position;
        bool down = p.y <= _floor + 0.02f && Mathf.Abs(_v.y) < 0.05f;
        if (down)
        {
            _v.y = 0f;
            _v = Vector3.MoveTowards(_v, Vector3.zero, Friction * dt);
            _spin = Vector3.MoveTowards(_spin, Vector3.zero, 1400f * dt);
        }
        else _v.y -= Gravity * dt;

        var flat = new Vector3(_v.x, 0f, _v.z);
        if (_hasSolids && flat.sqrMagnitude > 0.04f && _solids.IsValid()
            && _solids.Raycast(p + Vector3.up * 0.05f, flat.normalized, out var hit, flat.magnitude * dt + 0.08f, Physics.AllLayers, QueryTriggerInteraction.Ignore))
        {
            var r = Vector3.Reflect(flat, hit.normal) * 0.4f;
            _v.x = r.x; _v.z = r.z;
        }

        p += _v * dt;
        if (p.y < _floor + 0.02f)
        {
            p.y = _floor + 0.02f;
            _v.y = _v.y < -1.2f ? -_v.y * Bounce : 0f;
            _v.x *= 0.72f; _v.z *= 0.72f;
        }
        transform.position = p;
        transform.Rotate(_spin * dt, Space.World);
        if (down) transform.rotation = Quaternion.Slerp(transform.rotation, Rest(_seed), 1f - Mathf.Exp(-12f * dt));

        if ((down && _v.sqrMagnitude < 0.0025f) || _age > 6f)
        {
            p.y = _floor;
            if (LitterService.AddPart(p, _seed)) Destroy(gameObject);
            else enabled = false;   // no room on the list: it just lies there
        }
    }

    private static void Build()
    {
        if (s_mesh != null && s_mesh[0] != null) return;
        s_mesh = new[]
        {
            Chunk("Panel", new Vector3(0.26f, 0.025f, 0.17f), 0.45f, 11),
            Chunk("Lump", new Vector3(0.11f, 0.08f, 0.10f), 0.40f, 23),
            Chunk("Strip", new Vector3(0.34f, 0.035f, 0.05f), 0.35f, 37),
        };
        s_mat = new[] { Paint(new Color(0.93f, 0.55f, 0.05f), 0.45f), Paint(new Color(0.07f, 0.07f, 0.075f), 0.2f), Paint(new Color(0.42f, 0.43f, 0.45f), 0.6f) };
    }

    private static Material Paint(Color c, float smooth)
    {
        var m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { enableInstancing = true };
        m.SetColor("_BaseColor", c);
        m.SetFloat("_Smoothness", smooth);
        return m;
    }

    /// <summary>A box with its corners knocked about, faces kept flat.</summary>
    private static Mesh Chunk(string name, Vector3 size, float ragged, int seed)
    {
        var rnd = new System.Random(seed);
        var c = new Vector3[8];
        for (int i = 0; i < 8; i++)
        {
            var corner = new Vector3((i & 1) == 0 ? -0.5f : 0.5f, (i & 2) == 0 ? 0f : 1f, (i & 4) == 0 ? -0.5f : 0.5f);
            float Jit() => 1f + ((float)rnd.NextDouble() - 0.5f) * ragged * 2f;
            c[i] = new Vector3(corner.x * size.x * Jit(), corner.y * size.y * Jit(), corner.z * size.z * Jit());
        }
        int[][] faces = { new[] { 0, 1, 3, 2 }, new[] { 4, 6, 7, 5 }, new[] { 0, 4, 5, 1 }, new[] { 2, 3, 7, 6 }, new[] { 0, 2, 6, 4 }, new[] { 1, 5, 7, 3 } };
        var v = new Vector3[24];
        var t = new int[36];
        var mid = new Vector3(0f, size.y * 0.5f, 0f);
        for (int f = 0; f < 6; f++)
        {
            for (int k = 0; k < 4; k++) v[f * 4 + k] = c[faces[f][k]];
            var a = v[f * 4]; var n = Vector3.Cross(v[f * 4 + 1] - a, v[f * 4 + 2] - a);
            bool outward = Vector3.Dot(n, (a + v[f * 4 + 2]) * 0.5f - mid) > 0f;
            int[] quad = outward ? new[] { 0, 1, 2, 0, 2, 3 } : new[] { 0, 2, 1, 0, 3, 2 };
            for (int k = 0; k < 6; k++) t[f * 6 + k] = f * 4 + quad[k];
        }
        var mesh = new Mesh { name = name, vertices = v, triangles = t };
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }
}
