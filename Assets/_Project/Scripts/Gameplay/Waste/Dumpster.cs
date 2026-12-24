using System.Collections.Generic;
using TMPro;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// The dumpster itself, built from plain shapes: an open steel box whose top is level with the bottom of the shipping door. Its origin is the
/// middle of the wall-side bottom edge and it runs out into the yard along +z. What is thrown in is drawn as a growing heap
/// (<see cref="SetFill"/>), the same heap for the same seed, so a save only needs the count.
/// </summary>
public class Dumpster : MonoBehaviour
{
    public const float Length = 6.2f, Width = 2.9f, Height = 1.05f;
    private const float Floor = 0.2f, Wall = 0.08f;

    private static Material s_paint, s_trim, s_card, s_card2, s_wood, s_slime;
    private readonly List<GameObject> _heaps = new();
    private ParticleSystem _stink;
    private NavMeshObstacle _obstacle;
    private int _seed;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => s_paint = s_trim = s_card = s_card2 = s_wood = s_slime = null;

    public static Dumpster Make(int seed)
    {
        Materials();
        var d = new GameObject("Dumpster").AddComponent<Dumpster>();
        d._seed = seed;
        d.Build();
        return d;
    }

    private static Material Mat(string name, Color c, float smooth, float metal = 0f)
    {
        var m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
        m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", metal);
        return m;
    }

    private static void Materials()
    {
        if (s_paint != null) return;
        s_paint = Mat("DumpsterPaint", new Color(0.62f, 0.24f, 0.09f), 0.25f);
        s_trim = Mat("DumpsterTrim", new Color(0.20f, 0.10f, 0.07f), 0.2f, 0.3f);
        s_card = Mat("DumpsterBox", new Color(0.62f, 0.45f, 0.27f), 0.05f);
        s_card2 = Mat("DumpsterBox2", new Color(0.47f, 0.36f, 0.20f), 0.05f);
        s_wood = Mat("DumpsterWood", new Color(0.55f, 0.40f, 0.24f), 0.05f);
        s_slime = Mat("DumpsterSlime", new Color(0.33f, 0.62f, 0.07f), 0.93f);
    }

    private void Build()
    {
        var paint = new List<CombineInstance>(); var trim = new List<CombineInstance>();
        float midH = (Floor + Height) * 0.5f, wallH = Height - Floor;
        Box(paint, new Vector3(0f, Floor * 0.75f, Length * 0.5f), new Vector3(Width, 0.1f, Length));
        foreach (float s in new[] { -1f, 1f })
        {
            float x = s * (Width - Wall) * 0.5f;
            Box(paint, new Vector3(x, midH, Length * 0.5f), new Vector3(Wall, wallH, Length));
            Box(trim, new Vector3(x + s * 0.02f, Height - 0.05f, Length * 0.5f), new Vector3(0.14f, 0.1f, Length));          // top rail
            Box(trim, new Vector3(s * 0.7f, 0.08f, Length * 0.5f), new Vector3(0.14f, 0.16f, Length - 0.2f));                 // skids
            for (int i = 0; i < 6; i++)
                Box(trim, new Vector3(x + s * 0.05f, midH, 0.35f + i * (Length - 0.7f) / 5f), new Vector3(0.08f, wallH, 0.1f)); // ribs
        }
        foreach (float z in new[] { Wall * 0.5f, Length - Wall * 0.5f })
        {
            Box(paint, new Vector3(0f, midH, z), new Vector3(Width, wallH, Wall));
            Box(trim, new Vector3(0f, Height - 0.05f, z), new Vector3(Width + 0.1f, 0.1f, 0.14f));
        }
        Part("Body", paint, s_paint, transform);
        Part("Trim", trim, s_trim, transform);
        foreach (float s in new[] { -1f, 1f }) Sign(s);

        var col = gameObject.AddComponent<BoxCollider>();
        col.center = new Vector3(0f, Height * 0.5f, Length * 0.5f); col.size = new Vector3(Width, Height, Length);
        gameObject.AddComponent<NavMeshModifier>().ignoreFromBuild = true;
        _obstacle = gameObject.AddComponent<NavMeshObstacle>();
        _obstacle.center = col.center; _obstacle.size = col.size; _obstacle.carving = true;
    }

    private void Sign(float side)
    {
        var go = new GameObject("Sign");
        go.transform.SetParent(transform, false);
        go.transform.localPosition = new Vector3(side * (Width * 0.5f + 0.1f), 0.62f, Length * 0.5f);
        go.transform.localRotation = Quaternion.LookRotation(new Vector3(-side, 0f, 0f));
        var t = go.AddComponent<TextMeshPro>();
        t.text = "BIG STINK WASTE CO.";
        t.fontSize = 3.6f; t.fontStyle = FontStyles.Bold; t.alignment = TextAlignmentOptions.Center;
        t.color = new Color(1f, 0.87f, 0.45f);
        t.rectTransform.sizeDelta = new Vector2(Length, 0.6f);
        t.textWrappingMode = TextWrappingModes.NoWrap;
    }

    /// <summary>Only a dumpster standing on the ground blocks the way for people.</summary>
    public bool Blocks { set { if (_obstacle != null) _obstacle.enabled = value; } }

    // ── what is in it ─────────────────────────────────────────────────────────────────────────────────────

    /// <summary>World spot the n-th pallet lands on.</summary>
    public Vector3 SpotFor(int n) => transform.TransformPoint(Spot(n));

    private static Vector3 Spot(int n)
    {
        var (row, column) = WasteRules.Spot(n);
        return new Vector3((column - 0.5f) * 1.35f, Floor, 0.68f + row * 1.21f);
    }

    public void SetFill(int count)
    {
        while (_heaps.Count > count) { Destroy(_heaps[^1]); _heaps.RemoveAt(_heaps.Count - 1); }
        while (_heaps.Count < count) _heaps.Add(Heap(_heaps.Count));
        if (count > 0 && _stink == null) _stink = Stink();
        if (_stink != null) { var e = _stink.emission; e.rateOverTime = count > 0 ? 2f + count : 0f; }
    }

    private GameObject Heap(int n)
    {
        var rng = new System.Random(_seed * 31 + n);
        float R(float lo, float hi) => lo + (float)rng.NextDouble() * (hi - lo);
        var go = new GameObject("Heap " + n);
        go.transform.SetParent(transform, false);
        go.transform.localPosition = Spot(n);
        var a = new List<CombineInstance>(); var b = new List<CombineInstance>(); var wood = new List<CombineInstance>(); var goo = new List<CombineInstance>();
        for (int i = 0; i < 16; i++)
        {
            float up = i / 16f;   // the first ones lie flat at the bottom, the last ones stick out on top
            var size = new Vector3(R(0.3f, 0.44f), R(0.12f, 0.27f), R(0.26f, 0.38f));
            float room = 0.42f * (1f - up * 0.45f);
            Box(i % 3 == 0 ? b : a, new Vector3(R(-room, room), 0.12f + up * 0.66f, R(-room, room)), size,
                Quaternion.Euler(R(-32f, 32f) * (0.4f + up), R(0f, 360f), R(-32f, 32f) * (0.4f + up)));
        }
        for (int i = 0; i < 5; i++)
            Box(wood, new Vector3(R(-0.3f, 0.3f), R(0.35f, 0.72f), R(-0.3f, 0.3f)), new Vector3(0.09f, 0.022f, R(0.6f, 1.0f)), Quaternion.Euler(R(-40f, 25f), R(0f, 360f), R(-20f, 20f)));
        for (int i = 0; i < 6; i++)
            Box(goo, new Vector3(R(-0.45f, 0.45f), R(0.45f, 0.74f), R(-0.45f, 0.45f)), new Vector3(R(0.15f, 0.4f), 0.05f, R(0.15f, 0.4f)), Quaternion.Euler(R(-15f, 15f), R(0f, 360f), R(-15f, 15f)));
        Part("Boxes", a, s_card, go.transform); Part("Boxes2", b, s_card2, go.transform);
        Part("Wood", wood, s_wood, go.transform); Part("Slime", goo, s_slime, go.transform);
        return go;
    }

    private ParticleSystem Stink()
    {
        var ps = DustPuff.Make("Stink", transform);
        if (ps == null) return null;
        ps.transform.localPosition = new Vector3(0f, Height, Length * 0.5f);
        var main = ps.main;
        main.useUnscaledTime = false; main.loop = true; main.maxParticles = 60;
        main.startLifetime = new ParticleSystem.MinMaxCurve(3f, 5f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.03f, 0.12f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.7f, 1.3f);
        main.startColor = new Color(0.45f, 0.78f, 0.12f, 0.26f);
        main.gravityModifier = -0.015f;
        var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Box; shape.rotation = Vector3.zero; shape.scale = new Vector3(Width * 0.8f, 0.3f, Length * 0.85f);
        var e = ps.emission; e.enabled = true;
        ps.Play();
        return ps;
    }

    // ── shapes ────────────────────────────────────────────────────────────────────────────────────────────

    private static Mesh s_cube;

    private static void Box(List<CombineInstance> into, Vector3 at, Vector3 size, Quaternion? turn = null)
    {
        if (s_cube == null) s_cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
        into.Add(new CombineInstance { mesh = s_cube, transform = Matrix4x4.TRS(at, turn ?? Quaternion.identity, size) });
    }

    private void Part(string name, List<CombineInstance> boxes, Material mat, Transform parent)
    {
        var mesh = new Mesh { name = name };
        mesh.CombineMeshes(boxes.ToArray(), true, true);
        _meshes.Add(mesh);
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = mat;
    }

    private readonly List<Mesh> _meshes = new();
    private void OnDestroy() { foreach (var m in _meshes) if (m != null) Destroy(m); }
}
