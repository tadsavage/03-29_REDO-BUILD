using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GameCore.TitleMenu;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

/// <summary>Builds the stage of the awards show (<see cref="PodiumShow"/>) and the list of staff models it needs, both in Assets/_Project/Resources/Podium.
/// Menu: Tools > Podium. Run it again after changing a staff model on the EmployeeSpawner in Main.unity.</summary>
public static partial class TitleMenuSceneBuilder
{
    private const string PodiumGen = "Assets/_Project/Podium";
    private const string PodiumOut = "Assets/_Project/Resources/Podium";
    private const int PodiumVolumeLayer = 26;

    // first to fifth: where, and how high. Seen from the camera: 4 2 1 3 5.
    private static readonly (float x, float top)[] Steps = { (0f, 1.25f), (-1.62f, 0.95f), (1.62f, 0.72f), (-3.24f, 0.48f), (3.24f, 0.28f) };

    [MenuItem("Tools/Podium/Build Stage")]
    public static void BuildPodiumFromMenu()
    {
        if (EditorApplication.isPlaying) { Debug.LogWarning("[Podium] Stop Play before building the stage."); return; }
        if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) BuildPodium();
    }

    [MenuItem("Tools/Podium/Play Now With The Newest Save (in Play, title menu)")]
    private static void PlayPodium()
    {
        var menu = Application.isPlaying ? Object.FindAnyObjectByType<TitleMenuController>() : null;
        if (menu == null) { Debug.LogWarning("[Podium] Press Play in TitleMenu.unity first."); return; }
        var newest = TitleSaveInfo.Newest(TitleSaveInfo.Scan());
        PodiumShow.Play(menu.GetComponent<UIDocument>(), TitleSaveInfo.ReadPodium(newest?.DataPath), () => Debug.Log("[Podium] The show is over (test: nothing is loaded)."));
    }

    /// <summary>Builds and saves both. Does not prompt; the scene that was open comes back.</summary>
    public static void BuildPodium()
    {
        string back = SceneManager.GetActiveScene().path;
        _matDir = PodiumGen + "/Materials"; _texDir = PodiumGen;
        try
        {
            EnsureFolder(PodiumGen); EnsureFolder(_matDir); EnsureFolder(PodiumOut);
            Mats.Clear();
            _rng = new System.Random(2026);
            BuildCast();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            BuildPodiumStage();
            // Mat() leaves the light flags at None, and then URP switches the glow off again when the asset is saved
            foreach (var m in Mats.Values.Where(m => m.name.StartsWith("PD_") && m.HasProperty("_EmissionColor") && m.GetColor("_EmissionColor").maxColorComponent > 0.01f))
            { m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive; m.EnableKeyword("_EMISSION"); EditorUtility.SetDirty(m); }
            AssetDatabase.SaveAssets();
        }
        finally
        {
            _matDir = MatDir; _texDir = Gen; Mats.Clear();
            if (!string.IsNullOrEmpty(back)) EditorSceneManager.OpenScene(back);
        }
        Debug.Log("[Podium] Built " + PodiumOut);
    }

    /// <summary>The staff models are only known to the spawner in Main.unity.</summary>
    private static void BuildCast()
    {
        var main = EditorSceneManager.OpenScene("Assets/_Project/Scenes/Main.unity", OpenSceneMode.Single);
        var spawner = main.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<EmployeeSpawner>(true)).FirstOrDefault();
        if (spawner == null) throw new InvalidOperationException("No EmployeeSpawner in Main.unity");
        string path = PodiumOut + "/PodiumCast.asset";
        var cast = AssetDatabase.LoadAssetAtPath<PodiumCast>(path);
        if (cast == null) { cast = ScriptableObject.CreateInstance<PodiumCast>(); AssetDatabase.CreateAsset(cast, path); }
        cast.entries.Clear();
        foreach (EmployeeRole role in Enum.GetValues(typeof(EmployeeRole)))
            foreach (bool female in new[] { false, true })
            {
                var pool = spawner.FixedPoolFor(role, female ? EmployeeGender.Female : EmployeeGender.Male);
                if (pool != null && pool.Any(m => m != null)) cast.entries.Add(new PodiumCast.Entry { role = role, female = female, models = pool });
            }
        cast.idle = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(CreatorGen + "/AvatarCreatorIdle.controller");
        if (cast.idle == null) throw new FileNotFoundException(CreatorGen + "/AvatarCreatorIdle.controller: run Tools > Avatar Creator > Build Scene");
        EditorUtility.SetDirty(cast);
        AssetDatabase.SaveAssets();
    }

    private static void BuildPodiumStage()
    {
        var root = new GameObject("PodiumStage").transform;
        var stage = root.gameObject.AddComponent<PodiumStage>();
        var statics = Group(root, "Warehouse");
        BuildBuilding(statics, statics);
        BuildCreatorRacks(statics);
        Object.DestroyImmediate(statics.Find("SideRacks").gameObject);       // the camera slides along here

        stage.stands = new Transform[Steps.Length];
        for (int i = 0; i < Steps.Length; i++) stage.stands[i] = Step(root, i + 1, Steps[i].x, Steps[i].top);
        var disco = root.gameObject.AddComponent<PodiumDisco>();
        stage.disco = disco;
        Sign(root, disco);
        Lights(root, stage);
        disco.house = root.Find("Lighting").GetComponentsInChildren<Light>().Where(l => l != stage.spot).ToArray();
        Disco(root, disco);

        stage.forklift = GoldForklift(root);
        Rat(root, stage);
        stage.confetti = Confetti(root);
        stage.cam = StageCamera(root);
        disco.volume = root.GetComponentInChildren<Volume>();
        disco.runner = stage.rat.transform.Find("Body").gameObject;
        Peeker(stage.cam.transform, disco);

        foreach (var c in root.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
        if (PrefabUtility.SaveAsPrefabAsset(root.gameObject, PodiumOut + "/PodiumStage.prefab") == null) throw new IOException("Could not save the podium stage");
    }

    // ── the podium ──

    private static readonly string[] Digits = { "010110010010111", "111001111100111", "111001011001111", "101101111001001", "111100111001111" };    // 1-5, three wide, five high

    private static Transform Step(Transform root, int place, float x, float top)
    {
        var g = Group(root, "Step" + place);
        g.localPosition = new Vector3(x, 0f, 0f);
        var side = Mat("PD_Step", new Color(0.13f, 0.17f, 0.24f), 0.35f);
        var plate = Mat("PD_Top", new Color(0.55f, 0.57f, 0.60f), 0.3f);
        var metal = place switch
        {
            1 => Mat("PD_Gold", new Color(1f, 0.72f, 0.18f), 0.72f, new Color(0.10f, 0.06f, 0.01f), 0.75f),
            2 => Mat("PD_Silver", new Color(0.80f, 0.85f, 0.91f), 0.7f, new Color(0.10f, 0.11f, 0.12f), 0.7f),
            3 => Mat("PD_Bronze", new Color(0.80f, 0.45f, 0.22f), 0.65f, new Color(0.12f, 0.05f, 0.01f), 0.7f),
            _ => Mat("PD_Steel", new Color(0.36f, 0.55f, 0.72f), 0.5f, new Color(0.03f, 0.06f, 0.09f), 0.5f),
        };
        const float w = 1.56f, d = 1.5f;
        Box(g, "Block", new Vector3(0f, (top - 0.06f) * 0.5f, 0f), new Vector3(w, top - 0.06f, d), side);
        Box(g, "Trim", new Vector3(0f, top - 0.05f, 0f), new Vector3(w + 0.04f, 0.06f, d + 0.04f), metal);
        Box(g, "Top", new Vector3(0f, top - 0.012f, 0f), new Vector3(w - 0.06f, 0.024f, d - 0.06f), plate);
        // the number, as big as the front allows
        float px = Mathf.Min(0.12f, (top - 0.14f) / 6.2f), mid = (top - 0.06f) * 0.5f;
        for (int i = 0; i < 15; i++)
            if (Digits[place - 1][i] == '1') Box(g, "Number", new Vector3((i % 3 - 1) * px, mid + (2 - i / 3) * px, -d * 0.5f - 0.012f), new Vector3(px * 1.001f, px * 1.001f, 0.03f), metal);
        var stand = Group(root, "Stand" + place);
        stand.localPosition = new Vector3(x, top, 0.05f);
        return stand;
    }

    private static readonly Dictionary<char, string> Letters = new()
    {
        ['F'] = "1111110000111001000010000", ['O'] = "0111010001100011000101110", ['R'] = "1111010001111101001010001", ['K'] = "1000110010111001001010001",
        ['Y'] = "1000101010001000010000100", ['E'] = "1111110000111001000011111", ['A'] = "0111010001111111000110001", ['H'] = "1000110001111111000110001", ['!'] = "0010000100001000000000100",
    };

    /// <summary>The giant bulb sign behind the podium, on two lines, with a running edge. Dark and gone until the winner's finale.</summary>
    private static void Sign(Transform root, PodiumDisco disco)
    {
        var g = Group(root, "Sign");
        g.localPosition = new Vector3(0f, 5.35f, 4.2f);
        var board = Mat("PD_Board", new Color(0.05f, 0.06f, 0.10f), 0.3f);
        var rim = Mat("PD_BoardRim", new Color(0.98f, 0.70f, 0.10f), 0.4f);
        var bulb = Mat("PD_Bulb", new Color(0.55f, 0.34f, 0.10f), 0.4f, new Color(1f, 0.70f, 0.30f) * 1.6f);
        string[] text = { "FORK", "YEAH!" };
        const float px = 0.345f, tall = 1.22f, w = 11.2f, h = 5.5f;       // px was 0.115
        Box(g, "Board", Vector3.zero, new Vector3(w, h, 0.12f), board);
        foreach (float y in new[] { -1f, 1f }) Box(g, "Rim", new Vector3(0f, y * h * 0.5f, 0f), new Vector3(w + 0.16f, 0.12f, 0.26f), rim);
        foreach (float x in new[] { -1f, 1f }) Box(g, "Rim", new Vector3(x * w * 0.5f, 0f, 0f), new Vector3(0.12f, h + 0.16f, 0.26f), rim);
        foreach (float x in new[] { -4.4f, 4.4f }) Box(g, "Chain", new Vector3(x, h * 0.5f + 0.6f, 0f), new Vector3(0.09f, 1.2f, 0.09f), board);
        MeshRenderer Bulb(string name, Vector3 at, float size)
        {
            var go = Box(g, name, at, Vector3.one * size, bulb);
            go.GetComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Sphere.fbx");
            var r = go.GetComponent<MeshRenderer>(); r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
            return r;
        }
        var letters = new List<MeshRenderer>();
        for (int row = 0; row < 2; row++)
            for (int c = 0; c < text[row].Length; c++)
                for (int i = 0; i < 25; i++)
                    if (Letters[text[row][c]][i] == '1')
                        letters.Add(Bulb("Bulb", new Vector3((c * 6 + i % 5 - (text[row].Length * 6 - 2) * 0.5f) * px, (row == 0 ? 1.25f : -1.25f) + (2 - i / 5) * px * tall, -0.12f), px * 0.86f));
        disco.letters = letters.ToArray();
        // once round, clockwise from the upper left corner
        var edge = new List<MeshRenderer>();
        const int across = 30, down = 15;
        float ew = w - 0.36f, eh = h - 0.36f;
        for (int i = 0; i < (across + down) * 2; i++)
        {
            Vector2 p = i < across ? new Vector2(-0.5f + i / (float)across, 0.5f)
                : i < across + down ? new Vector2(0.5f, 0.5f - (i - across) / (float)down)
                : i < across * 2 + down ? new Vector2(0.5f - (i - across - down) / (float)across, -0.5f)
                : new Vector2(-0.5f, -0.5f + (i - across * 2 - down) / (float)down);
            edge.Add(Bulb("Edge", new Vector3(p.x * ew, p.y * eh, -0.10f), 0.15f));
        }
        disco.chase = edge.ToArray();
        disco.sign = g;
        var l = new GameObject("SignLight").AddComponent<Light>();
        l.transform.SetParent(root, false);
        l.transform.localPosition = new Vector3(0f, 4.6f, 3.6f); l.transform.localRotation = Quaternion.LookRotation(new Vector3(0f, -3.4f, -5.5f));
        l.type = LightType.Spot; l.color = new Color(1f, 0.74f, 0.40f); l.range = 16f; l.spotAngle = 130f; l.innerSpotAngle = 70f; l.intensity = 0f;
        disco.signLight = l;
    }

    /// <summary>The rat who photobombs the finale, sitting upright. The model's eyes sit on the sides of its head, so this one gets a pair in front, with lids.</summary>
    private static void Peeker(Transform cam, PodiumDisco disco)
    {
        var holder = Group(cam, "Peeker");
        holder.localPosition = new Vector3(-0.66f, -0.88f, 1.75f);
        var rat = Object.Instantiate(disco.runner, holder).transform;
        rat.name = "Body";
        rat.localScale = Vector3.one * 6f; rat.localRotation = Quaternion.identity; rat.localPosition = Vector3.zero;
        rat.GetComponent<Animator>().enabled = false;           // stands still; the show moves him
        Object.DestroyImmediate(rat.GetComponentsInChildren<Transform>(true).First(t => t.name == "Shades").gameObject);     // those fit eyes at the sides
        var head = rat.GetComponentsInChildren<Transform>(true).First(t => t.name == "Head");
        var fur = rat.GetComponentInChildren<SkinnedMeshRenderer>(true).sharedMaterials[0];
        var white = Mat("PD_EyeWhite", new Color(0.97f, 0.97f, 0.95f), 0.6f); var black = Mat("PD_Shades", Color.black, 0.9f);
        Transform Ball(Transform parent, string name, Vector3 at, Vector3 size, Material m)
        {
            var go = Box(parent, name, at, size, m);
            go.GetComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("New-Sphere.fbx");
            return go.transform;
        }
        var face = Group(rat, "Face");
        foreach (var at in new[] { new Vector3(-0.0235f, 0.060f, -0.1015f), new Vector3(0.0295f, 0.060f, -0.1015f) }) Ball(face, "Cover", at, Vector3.one * 0.0230f, fur);
        disco.peekLids = new Transform[2];
        for (int i = 0; i < 2; i++)
        {
            float s = i == 0 ? -1f : 1f;
            var eye = Group(face, "Eye"); eye.localPosition = new Vector3(0.003f + s * 0.0095f, 0.067f, -0.1215f);
            Ball(eye, "White", Vector3.zero, new Vector3(0.0200f, 0.0225f, 0.0180f), white);
            Ball(eye, "Pupil", new Vector3(-s * 0.0012f, -0.0010f, -0.0062f), new Vector3(0.0102f, 0.0118f, 0.0070f), black);
            Ball(eye, "Shine", new Vector3(0.0022f, 0.0022f, -0.0092f), Vector3.one * 0.0034f, white);
            disco.peekLids[i] = Ball(eye, "Lid", new Vector3(0f, 0f, -0.0010f), new Vector3(0.0225f, 0.0250f, 0.0225f), fur);
        }
        face.SetParent(head, true);
        // Wayfarers for eyes that look forward
        var shades = Group(rat, "PeekShades");
        shades.localPosition = new Vector3(0.003f, 0.0700f, -0.1345f);
        foreach (float s in new[] { -1f, 1f })
        {
            Box(shades, "Lens", new Vector3(0.0125f * s, 0f, 0f), new Vector3(0.0200f, 0.0165f, 0.003f), black, 0f, 0f, 3f * s);
            Box(shades, "Brow", new Vector3(0.0135f * s, 0.0080f, -0.0005f), new Vector3(0.0245f, 0.0045f, 0.0045f), black, 0f, 0f, 6f * s);
            Box(shades, "Arm", new Vector3(0.0252f * s, 0.0080f, 0.021f), new Vector3(0.0022f, 0.0036f, 0.044f), black);
        }
        Box(shades, "Bridge", new Vector3(0f, 0.0055f, 0f), new Vector3(0.0080f, 0.0035f, 0.0035f), black);
        shades.SetParent(head, true);
        disco.peekShades = shades; disco.peekHead = head;
        // sit up: the body straight, the face still to the camera
        var front = head.rotation;
        rat.localRotation = Quaternion.Euler(74f, 0f, 0f);
        head.rotation = Quaternion.Euler(13f, 0f, 0f) * front;          // up to the lens, which is above him
        foreach (var r in rat.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = ShadowCastingMode.Off;
        var lamp = new GameObject("Lamp").AddComponent<Light>();
        lamp.transform.SetParent(holder, false); lamp.transform.localPosition = new Vector3(0.40f, 1.15f, -0.95f);
        lamp.type = LightType.Point; lamp.color = new Color(1f, 0.92f, 0.82f); lamp.intensity = 1.3f; lamp.range = 2.4f;
        disco.peeker = holder;
        holder.gameObject.SetActive(false);
    }

    // ── the disco ──

    private static void Disco(Transform root, PodiumDisco disco)
    {
        // the title's own pipeline (only used there and here) has to allow patterned lights
        var urp = new SerializedObject(AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(Gen + "/TitleMenu_URP.asset"));
        urp.FindProperty("m_SupportsLightCookies").boolValue = true; urp.ApplyModifiedPropertiesWithoutUndo();

        var g = Group(root, "Disco");
        var tiles = SaveTexture("MirrorTiles", 256, 128, (u, v) =>
        {
            const int across = 28, down = 14;
            float x = u * across, y = v * down;
            float gap = Mathf.Min(Mathf.Min(x % 1f, 1f - x % 1f), Mathf.Min(y % 1f, 1f - y % 1f));
            if (gap < 0.09f) return new Color(0.02f, 0.02f, 0.03f);
            var r = new System.Random((int)x % across * 131 + (int)Mathf.Min(y, down - 1) * 977 + 5);
            r.NextDouble();
            float a = (float)r.NextDouble(), b = Mathf.Lerp(0.10f, 0.42f, a);
            if (r.NextDouble() > 0.72) b = 1f;
            var c = Color.HSVToRGB((float)r.NextDouble(), r.NextDouble() > 0.6 ? 0.55f : 0.08f, b); c.a = 1f;
            return c;
        });
        var glass = Mat("PD_Mirror", Color.white, 0.9f, Color.white * 1.7f, 0.2f);
        glass.SetTexture("_BaseMap", tiles); glass.SetTexture("_EmissionMap", tiles);
        var steel = Mat("PD_Board", Color.black, 0.3f);
        var dots = Dots();
        var balls = new List<Transform>(); var ballLights = new List<Light>();
        foreach (var at in new[] { new Vector3(-4.7f, 4.35f, 0.3f), new Vector3(4.7f, 4.35f, 0.3f) })
        {
            var hang = Group(g, "MirrorBall"); hang.localPosition = at;
            Box(hang, "Wire", new Vector3(0f, 2.4f, 0f), new Vector3(0.025f, 4f, 0.025f), steel);
            Box(hang, "Cap", new Vector3(0f, 0.52f, 0f), new Vector3(0.16f, 0.12f, 0.16f), steel);
            var turn = Group(hang, "Turn");
            var ball = Box(turn, "Ball", Vector3.zero, Vector3.one, glass);
            ball.GetComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Sphere.fbx");
            ball.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            var l = new GameObject("Dots").AddComponent<Light>();
            l.transform.SetParent(turn, false);
            l.type = LightType.Point; l.color = Color.white; l.intensity = 210f; l.range = 18f; l.cookie = dots;
            balls.Add(turn); ballLights.Add(l);
        }
        disco.balls = balls.ToArray(); disco.ballLights = ballLights.ToArray();

        var beam = AdditiveMat("PD_Beam", null, Color.white);
        var shape = BeamMesh(9.5f, 0.05f, 1.35f);
        var beams = new List<Light>();
        foreach (var at in new[] { new Vector3(-6.2f, 7.4f, 1.6f), new Vector3(-3.4f, 7.9f, 3.0f), new Vector3(-1.2f, 7.9f, 2.4f), new Vector3(1.2f, 7.9f, 2.4f), new Vector3(3.4f, 7.9f, 3.0f), new Vector3(6.2f, 7.4f, 1.6f) })
        {
            var l = new GameObject("Beam").AddComponent<Light>();
            l.transform.SetParent(g, false); l.transform.localPosition = at;
            l.type = LightType.Spot; l.intensity = 520f; l.range = 15f; l.spotAngle = 19f; l.innerSpotAngle = 11f;
            var look = Group(l.transform, "Look").gameObject;
            look.AddComponent<MeshFilter>().sharedMesh = shape;
            var r = look.AddComponent<MeshRenderer>(); r.sharedMaterial = beam; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
            beams.Add(l);
        }
        disco.beams = beams.ToArray();
    }

    /// <summary>The spots of light a mirror ball throws, all the way round.</summary>
    private static Cubemap Dots()
    {
        const int size = 256, count = 260;
        string path = PodiumGen + "/MirrorDots.asset";
        var dirs = new Vector3[count]; var tint = new Color[count];
        for (int i = 0; i < count; i++)
        {
            float y = 1f - 2f * (i + 0.5f) / count, r = Mathf.Sqrt(1f - y * y), a = i * 2.39996f + (float)_rng.NextDouble() * 0.5f;
            dirs[i] = new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r).normalized;
            tint[i] = Color.HSVToRGB((float)_rng.NextDouble(), _rng.NextDouble() > 0.45 ? 0.65f : 0.05f, 0.6f + 0.4f * (float)_rng.NextDouble());
        }
        var cube = new Cubemap(size, TextureFormat.RGBA32, false) { name = "MirrorDots", wrapMode = TextureWrapMode.Clamp };
        for (int f = 0; f < 6; f++)
        {
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float u = 2f * (x + 0.5f) / size - 1f, v = 2f * (y + 0.5f) / size - 1f;
                    var d = ((CubemapFace)f switch { CubemapFace.PositiveX => new Vector3(1f, -v, -u), CubemapFace.NegativeX => new Vector3(-1f, -v, u), CubemapFace.PositiveY => new Vector3(u, 1f, v), CubemapFace.NegativeY => new Vector3(u, -1f, -v), CubemapFace.PositiveZ => new Vector3(u, -v, 1f), _ => new Vector3(-u, -v, -1f) }).normalized;
                    int best = 0; float near = -1f;
                    for (int i = 0; i < count; i++) { float c = Vector3.Dot(d, dirs[i]); if (c > near) { near = c; best = i; } }
                    float edge = Mathf.InverseLerp(0.99915f, 0.99965f, near);        // about two degrees
                    var col = tint[best] * edge; col.a = edge;
                    px[y * size + x] = col;
                }
            cube.SetPixels(px, (CubemapFace)f);
        }
        cube.Apply();
        AssetDatabase.DeleteAsset(path);
        AssetDatabase.CreateAsset(cube, path);
        return cube;
    }

    /// <summary>A flat beam along +Y, soft at the sides and at the far end (vertex colours).</summary>
    private static Mesh BeamMesh(float length, float near, float far)
    {
        const int across = 10, along = 14;
        var v = new List<Vector3>(); var c = new List<Color>(); var uv = new List<Vector2>(); var tri = new List<int>();
        for (int y = 0; y <= along; y++)
            for (int x = 0; x <= across; x++)
            {
                float a = x / (float)across, b = y / (float)along, side = Mathf.Sin(a * Mathf.PI);
                v.Add(new Vector3((a - 0.5f) * 2f * Mathf.Lerp(near, far, b), b * length, 0f));
                c.Add(new Color(1f, 1f, 1f, side * side * Mathf.Pow(1f - b, 1.3f))); uv.Add(new Vector2(a, b));
                if (x < across && y < along) { int i = y * (across + 1) + x; tri.AddRange(new[] { i, i + across + 1, i + 1, i + 1, i + across + 1, i + across + 2 }); }
            }
        string path = PodiumGen + "/Beam.asset";
        var m = new Mesh { name = "Beam" };
        m.SetVertices(v); m.SetColors(c); m.SetUVs(0, uv); m.SetTriangles(tri, 0); m.RecalculateNormals(); m.RecalculateBounds();
        AssetDatabase.DeleteAsset(path);
        AssetDatabase.CreateAsset(m, path);
        return m;
    }

    private static void Lights(Transform root, PodiumStage stage)
    {
        var g = Group(root, "Lighting");
        Light Add(string name, LightType type, Vector3 at, Vector3 to, Color c, float power, float range, float angle, bool shadows)
        {
            var l = new GameObject(name).AddComponent<Light>();
            l.transform.SetParent(g, false);
            l.transform.localPosition = at; l.transform.localRotation = Quaternion.LookRotation(to - at);
            l.type = type; l.color = c; l.intensity = power; l.range = range; l.spotAngle = angle; l.innerSpotAngle = angle * 0.55f;
            l.shadows = shadows ? LightShadows.Soft : LightShadows.None;
            return l;
        }
        var middle = new Vector3(0f, 1.9f, 0f);
        Add("Key", LightType.Spot, new Vector3(-3.4f, 5.6f, -6.4f), middle, new Color(1f, 0.93f, 0.84f), 105f, 16f, 66f, true);
        Add("Fill", LightType.Spot, new Vector3(4.6f, 3.2f, -6.2f), middle, new Color(0.70f, 0.81f, 1f), 42f, 15f, 70f, false);
        Add("Rim", LightType.Spot, new Vector3(1.4f, 5.2f, 4.2f), middle, new Color(0.72f, 0.85f, 1f), 46f, 13f, 80f, false);
        stage.spot = Add("Follow", LightType.Spot, new Vector3(0.6f, 7.2f, -5.4f), middle, new Color(1f, 0.90f, 0.72f), 95f, 16f, 19f, false);
        foreach (var p in new[] { new Vector3(-7f, 7.6f, 8.5f), new Vector3(0f, 7.6f, 8.5f), new Vector3(7f, 7.6f, 8.5f) })
            Add("HighBay", LightType.Point, p, p + Vector3.down, new Color(1f, 0.88f, 0.70f), 26f, 15f, 30f, false);
    }

    // ── props ──

    /// <summary>The title warehouse's forklift, a sixth of the size and all gold. Its origin is under the chassis.</summary>
    private static GameObject GoldForklift(Transform root)
    {
        var holder = Group(root, "GoldenForklift");
        BuildForklift(holder);
        var f = holder.Find("Forklift");
        foreach (var t in f.GetComponentsInChildren<Transform>(true).Where(t => t != f && t.parent == f && (t.name.StartsWith("Pallet") || t.name.Contains("Beacon") || t.GetComponentInChildren<Light>(true) != null)).ToList())
            if (t != null) Object.DestroyImmediate(t.gameObject);
        foreach (var b in f.GetComponentsInChildren<MonoBehaviour>(true)) Object.DestroyImmediate(b);
        foreach (var l in f.GetComponentsInChildren<Light>(true)) Object.DestroyImmediate(l);
        var gold = Mat("PD_Trophy", new Color(1f, 0.74f, 0.20f), 0.82f, new Color(0.42f, 0.25f, 0.03f), 0.7f);
        var deep = Mat("PD_TrophyDark", new Color(0.78f, 0.47f, 0.08f), 0.75f, new Color(0.20f, 0.10f, 0.01f), 0.7f);
        foreach (var r in f.GetComponentsInChildren<MeshRenderer>(true)) r.sharedMaterial = r.sharedMaterial != null && r.sharedMaterial.name == "ForkliftYellow" ? gold : deep;
        f.localPosition = new Vector3(0f, 0f, -0.08f); f.localRotation = Quaternion.identity; f.localScale = Vector3.one * 0.17f;
        return holder.gameObject;
    }

    private static void Rat(Transform root, PodiumStage stage)
    {
        var g = Group(root, "Rat");
        g.localPosition = Steps[0].top * Vector3.up;
        g.localRotation = Quaternion.Euler(0f, 0f, 0f);
        var rat = (GameObject)Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Flavor/Rat.prefab"));
        foreach (var name in new[] { nameof(RatBehavior), "NavAgentGuidance", "BuildingHighlighter", "BuildingData", "PlacedObject", "NavMeshAgent", "LineRenderer", "Rigidbody", "BoxCollider" })
            foreach (var c in rat.GetComponents<Component>().Where(c => c != null && c.GetType().Name == name).ToList()) Object.DestroyImmediate(c);
        rat.name = "Body";
        rat.transform.SetParent(g, false);
        rat.transform.localScale = Vector3.one * 5.2f;                 // a good-sized dog
        rat.transform.localRotation = Quaternion.Euler(0f, -52f, 0f);  // nose toward the camera and the bucket
        var an = rat.GetComponent<Animator>();
        an.updateMode = AnimatorUpdateMode.UnscaledTime; an.cullingMode = AnimatorCullingMode.AlwaysAnimate; an.speed = 0f;    // stands still: the show moves the head
        var skin = rat.GetComponentInChildren<SkinnedMeshRenderer>();
        skin.updateWhenOffscreen = true;
        var head = rat.GetComponentsInChildren<Transform>().First(t => t.name == "Head");
        stage.rat = g.gameObject; stage.ratHead = head;

        // Wayfarers over his eyes, which look out sideways (measured: x -0.024 and 0.030, y 0.060, z -0.102; he looks along his -Z)
        var black = Mat("PD_Shades", new Color(0.02f, 0.02f, 0.025f), 0.92f);
        var frame = Group(rat.transform, "Shades");
        frame.localPosition = new Vector3(0.003f, 0.063f, -0.110f);
        foreach (float s in new[] { -1f, 1f })
        {
            var side = Group(frame, "Side");
            side.localPosition = new Vector3(0.031f * s, 0f, 0f);
            side.localRotation = Quaternion.Euler(0f, -36f * s, 0f);
            Box(side, "Lens", Vector3.zero, new Vector3(0.031f, 0.023f, 0.004f), black, 0f, 0f, 4f * s);
            Box(side, "Brow", new Vector3(0.001f * s, 0.0115f, -0.0005f), new Vector3(0.037f, 0.006f, 0.007f), black, 0f, 0f, 7f * s);
            Box(frame, "Arm", new Vector3(0.0445f * s, 0.011f, 0.026f), new Vector3(0.003f, 0.005f, 0.040f), black);
        }
        Box(frame, "Bridge", new Vector3(0f, 0.0125f, -0.011f), new Vector3(0.042f, 0.005f, 0.005f), black);
        frame.SetParent(head, true);

        var bucket = (GameObject)Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Synty/PolygonMapsPlaza/Prefabs/SM_Prop_Popcorn_01.prefab"));
        bucket.name = "Popcorn";
        bucket.transform.SetParent(g, false);
        var nose = rat.transform.TransformPoint(new Vector3(0f, 0f, -0.165f)) - g.position;
        bucket.transform.localPosition = new Vector3(nose.x, 0f, nose.z);
        bucket.transform.localScale = Vector3.one * 1.35f;

        stage.crumbs = Particles(g, "Crumbs", new Vector3(nose.x, 0.36f, nose.z), Mat("PD_Kernel", new Color(1f, 0.95f, 0.80f), 0.1f, null, 0f, "Universal Render Pipeline/Particles/Unlit"), 0.035f, 9, 1.6f, new Color(1f, 0.96f, 0.82f), new Color(1f, 0.86f, 0.52f));
    }

    private static ParticleSystem Particles(Transform parent, string name, Vector3 at, Material m, float size, int count, float speed, Color a, Color b)
    {
        var go = Group(parent, name).gameObject;
        go.transform.localPosition = at;
        go.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.playOnAwake = false; main.loop = false; main.duration = 1f; main.useUnscaledTime = true; main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = 0.9f; main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.5f, speed); main.startSize = new ParticleSystem.MinMaxCurve(size * 0.6f, size); main.gravityModifier = 0.8f;
        main.startColor = new ParticleSystem.MinMaxGradient(a, b); main.maxParticles = 600;
        main.startRotation3D = true; main.startRotationX = main.startRotationY = main.startRotationZ = new ParticleSystem.MinMaxCurve(0f, 6.28f);
        var e = ps.emission; e.rateOverTime = 0f; e.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
        var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Cone; shape.angle = 28f; shape.radius = 0.06f;
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Mesh; r.mesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx"); r.sharedMaterial = m;
        return ps;
    }

    private static ParticleSystem Confetti(Transform root)
    {
        var ps = Particles(root, "Confetti", new Vector3(0f, 6.6f, -0.6f), Mat("PD_Confetti", Color.white, 0.1f, null, 0f, "Universal Render Pipeline/Particles/Unlit"), 0.075f, 90, 1.2f, Color.white, Color.white);
        var main = ps.main; main.startLifetime = 5f; main.gravityModifier = 0.10f; main.duration = 14f; main.maxParticles = 1600;
        main.startSize3D = true; main.startSizeX = new ParticleSystem.MinMaxCurve(0.05f, 0.09f); main.startSizeY = 0.008f; main.startSizeZ = new ParticleSystem.MinMaxCurve(0.05f, 0.09f);
        var colours = new Gradient { mode = GradientMode.Fixed };
        colours.SetKeys(new[] { new GradientColorKey(new Color(1f, 0.75f, 0.10f), 0.25f), new GradientColorKey(new Color(1f, 0.42f, 0.10f), 0.45f), new GradientColorKey(new Color(0.20f, 0.62f, 0.95f), 0.65f), new GradientColorKey(new Color(0.95f, 0.25f, 0.35f), 0.82f), new GradientColorKey(new Color(0.35f, 0.80f, 0.40f), 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
        main.startColor = new ParticleSystem.MinMaxGradient(colours) { mode = ParticleSystemGradientMode.RandomColor };
        var e = ps.emission; e.rateOverTime = 170f; e.SetBursts(new[] { new ParticleSystem.Burst(0f, 260), new ParticleSystem.Burst(3f, 140), new ParticleSystem.Burst(6f, 140) });
        var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Box; shape.scale = new Vector3(12f, 4.5f, 1.2f);      // turned: y is depth
        var noise = ps.noise; noise.enabled = true; noise.strength = 0.5f; noise.frequency = 0.6f;
        var spin = ps.rotationOverLifetime; spin.enabled = true; spin.separateAxes = true; spin.x = 4f; spin.y = 2.5f; spin.z = 3f;
        return ps;
    }

    private static Camera StageCamera(Transform root)
    {
        string path = PodiumGen + "/Podium_Volume.asset";
        AssetDatabase.DeleteAsset(path);
        var profile = ScriptableObject.CreateInstance<VolumeProfile>();
        AssetDatabase.CreateAsset(profile, path);
        T Add<T>() where T : VolumeComponent { var c = profile.Add<T>(true); c.name = typeof(T).Name; AssetDatabase.AddObjectToAsset(c, profile); return c; }
        Add<Tonemapping>().mode.Override(TonemappingMode.Neutral);
        Add<ColorAdjustments>().postExposure.Override(0.55f);
        Add<DepthOfField>().mode.Override(DepthOfFieldMode.Off);         // else the pipeline's own one blurs everybody
        var bloom = Add<Bloom>(); bloom.threshold.Override(1.1f); bloom.intensity.Override(0.45f); bloom.scatter.Override(0.6f);
        var vignette = Add<Vignette>(); vignette.intensity.Override(0.28f); vignette.smoothness.Override(0.5f); vignette.color.Override(new Color(0.03f, 0.05f, 0.09f));
        EditorUtility.SetDirty(profile);
        var vo = new GameObject("Volume") { layer = PodiumVolumeLayer };
        vo.transform.SetParent(root, false);
        var volume = vo.AddComponent<Volume>();
        volume.isGlobal = true; volume.priority = 200f; volume.sharedProfile = profile;

        var go = new GameObject("PodiumCamera") { tag = "MainCamera" };
        go.transform.SetParent(root, false);
        go.transform.localPosition = new Vector3(0f, 2.2f, -8f);
        var cam = go.AddComponent<Camera>();
        cam.fieldOfView = 34f; cam.nearClipPlane = 0.1f; cam.farClipPlane = 60f;
        cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.10f, 0.13f, 0.18f);
        var data = go.AddComponent<UniversalAdditionalCameraData>();
        data.renderPostProcessing = true; data.volumeLayerMask = 1 << PodiumVolumeLayer;
        data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing; data.antialiasingQuality = AntialiasingQuality.High;
        go.AddComponent<AudioListener>();
        return cam;
    }
}
