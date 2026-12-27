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

/// <summary>Builds the General Manager avatar creator: a prefab (used over a running game) and the scene AvatarCreator that holds it (used from the title menu).
/// Shares the title warehouse's building blocks and materials. Running it again rebuilds both.
/// Menu: Tools > Avatar Creator > Build Scene.</summary>
public static partial class TitleMenuSceneBuilder
{
    private const string CreatorRoot = "Assets/_Project/AvatarCreator";
    private const string CreatorGen = CreatorRoot + "/Generated";
    private const string CreatorScene = CreatorRoot + "/AvatarCreator.unity";
    private const string CreatorPrefab = CreatorRoot + "/Resources/AvatarCreator/AvatarCreatorStage.prefab";
    private const string CreatorUiDir = "Assets/_Project/Scripts/UI_UX/AvatarCreator";
    private const int CreatorAvatarLayer = 27, CreatorVolumeLayer = 26;
    private const float PedestalTop = 0.3f;

    [MenuItem("Tools/Avatar Creator/Build Scene")]
    public static void BuildCreatorFromMenu()
    {
        if (EditorApplication.isPlaying) { Debug.LogWarning("[AvatarCreator] Stop Play before building the scene."); return; }
        if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) BuildCreator();
    }

    /// <summary>Builds and saves both. Does not prompt.</summary>
    public static string BuildCreator()
    {
        _matDir = CreatorGen + "/Materials"; _texDir = CreatorGen;
        try { return BuildCreatorNow(); }
        finally { _matDir = MatDir; _texDir = Gen; Mats.Clear(); }
    }

    private static string BuildCreatorNow()
    {
        EnsureFolder(CreatorGen); EnsureFolder(_matDir); EnsureFolder(Path.GetDirectoryName(CreatorPrefab).Replace('\\', '/'));
        Mats.Clear();
        _rng = new System.Random(1988);
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        var root = new GameObject("AvatarCreatorStage").transform;
        var stage = root.gameObject.AddComponent<AvatarCreatorStage>();
        var statics = Group(root, "Warehouse");
        var moving = Group(root, "Moving");
        BuildBuilding(statics, moving);
        BuildCreatorRacks(statics);
        BuildCreatorLights(root);
        var turntable = BuildPedestal(root);
        var moves = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>("Assets/_Project/Resources/JumpIn/JumpInPlayer.controller");
        BuildPatrol(moving, moves);
        var rig = BuildCreatorCameras(root, turntable, BuildCreatorVolume(root));

        var looks = root.gameObject.AddComponent<AvatarAppearanceController>();
        Wire(looks, ("_stand", turntable), ("_maleAnimator", IdleOnly()), ("_femaleAnimator", null));
        BuildCreatorUi(root, stage, looks, rig);

        var prefab = PrefabUtility.SaveAsPrefabAssetAndConnect(root.gameObject, CreatorPrefab, InteractionMode.AutomatedAction);
        if (prefab == null) throw new IOException("Could not save " + CreatorPrefab);

        // only the scene has its own pipeline: during a game the game's one stays
        var po = new GameObject("PipelineOverride").AddComponent<TitlePipelineOverride>();
        po.pipeline = AssetDatabase.LoadAssetAtPath<RenderPipelineAsset>(Gen + "/TitleMenu_URP.asset");
        po.gamePresets = GamePresetPipelines();
        EditorSceneManager.SaveScene(scene, CreatorScene);
        if (EditorBuildSettings.scenes.All(s => s.path != CreatorScene))
            EditorBuildSettings.scenes = EditorBuildSettings.scenes.Append(new EditorBuildSettingsScene(CreatorScene, true)).ToArray();
        AssetDatabase.SaveAssets();
        Debug.Log($"[AvatarCreator] Built {CreatorScene}.");
        return CreatorScene;
    }

    private static void Wire(Component c, params (string field, Object value)[] slots)
    {
        var so = new SerializedObject(c);
        foreach (var (field, value) in slots)
        {
            var p = so.FindProperty(field);
            if (p == null) throw new System.ArgumentException($"{c.GetType().Name} has no field {field}");
            p.objectReferenceValue = value;
        }
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    /// <summary>Stands straight and breathes. (The game's own idle leans the head back, which shows this close.)</summary>
    private static RuntimeAnimatorController IdleOnly()
    {
        string source = AssetDatabase.FindAssets("Idle_Generic t:AnimationClip").Select(AssetDatabase.GUIDToAssetPath).FirstOrDefault();
        var clip = source == null ? null : AssetDatabase.LoadAllAssetsAtPath(source).OfType<AnimationClip>().FirstOrDefault(c => c.name == "Idle_Generic");
        if (clip == null) throw new FileNotFoundException("Idle_Generic");
        string path = CreatorGen + "/AvatarCreatorIdle.controller";
        AssetDatabase.DeleteAsset(path);
        return UnityEditor.Animations.AnimatorController.CreateAnimatorControllerAtPathWithClip(path, clip);
    }

    // ── Set ──

    private static void BuildCreatorRacks(Transform s)
    {
        // along the back wall, and one down each side: everything stays behind the patrol's lanes
        var back = Group(s, "BackRacks");
        back.localPosition = new Vector3(0f, 0f, 13.2f);
        back.localRotation = Quaternion.Euler(0f, 90f, 0f);
        RackRow(back, "Row", 0f, -11f, 8, aisleSide: +1, labelBoth: true);
        var sides = Group(s, "SideRacks");
        RackRow(sides, "Left", -5.4f, -2.5f, 2, aisleSide: +1, labelBoth: false);
        RackRow(sides, "Right", 5.4f, -2.5f, 2, aisleSide: -1, labelBoth: false);
        var f = Group(s, "FloorLines");
        var yellow = Mat("SafetyYellow", new Color(0.98f, 0.74f, 0.1f), 0.35f);
        foreach (float z in new[] { 5.2f, 11.6f }) Box(f, "AisleLine", new Vector3(0f, 0.005f, z), new Vector3(23f, 0.01f, 0.1f), yellow);
    }

    private static void BuildPatrol(Transform parent, RuntimeAnimatorController moves)
    {
        var g = Group(parent, "AmbientPatrol");
        BuildForklift(g);
        var forklift = g.Find("Forklift");
        var patrol = g.gameObject.AddComponent<WarehouseAmbientPatrol>();
        var so = new SerializedObject(patrol);
        so.FindProperty("_walkAnimator").objectReferenceValue = moves;
        var list = so.FindProperty("_walkers");
        var crew = new (Transform body, string gender, int seed, float lane, float speed, float after)[]
        {
            (null, "male", 11, 6.4f, 1.35f, 0f), (null, "female", 23, 7.4f, 1.25f, 3.5f), (null, "male", 37, 6.9f, 1.4f, 9f), (forklift, "male", 0, 9.6f, 2.4f, 6f),
        };
        list.arraySize = crew.Length;
        for (int i = 0; i < crew.Length; i++)
        {
            var w = list.GetArrayElementAtIndex(i);
            w.FindPropertyRelative("body").objectReferenceValue = crew[i].body;
            w.FindPropertyRelative("gender").stringValue = crew[i].gender;
            w.FindPropertyRelative("seed").intValue = crew[i].seed;
            w.FindPropertyRelative("lane").floatValue = crew[i].lane;
            w.FindPropertyRelative("speed").floatValue = crew[i].speed;
            w.FindPropertyRelative("startAfter").floatValue = crew[i].after;
        }
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    /// <summary>Eight-sided concrete stand with a hazard-striped edge. Returns the part that turns.</summary>
    private static Transform BuildPedestal(Transform root)
    {
        var g = Group(root, "Pedestal");
        var concrete = Mat("AC_PedestalConcrete", new Color(0.50f, 0.52f, 0.55f), 0.22f);
        var dark = Mat("AC_PedestalBase", new Color(0.16f, 0.18f, 0.21f), 0.3f);
        var stripes = Mat("AC_Hazard", Color.white, 0.3f);
        stripes.SetTexture("_BaseMap", SaveTexture("AC_HazardStripes", 256, 64, (u, v) => Mathf.Repeat(u * 6f + v * 1.2f, 1f) < 0.5f ? new Color(0.98f, 0.74f, 0.1f) : new Color(0.09f, 0.08f, 0.08f)));
        Prism(g, "Base", 1.0f, 0f, 0.09f, dark);
        Prism(g, "Slab", 0.88f, 0.09f, PedestalTop, concrete);
        const float apothem = 0.88f;
        float side = 2f * apothem * Mathf.Tan(Mathf.PI / 8f);
        for (int i = 0; i < 8; i++)
        {
            var arm = Group(g, "Trim");
            arm.localRotation = Quaternion.Euler(0f, i * 45f, 0f);
            Box(arm, "Hazard", new Vector3(0f, (0.09f + PedestalTop) * 0.5f + 0.01f, apothem), new Vector3(side + 0.012f, 0.15f, 0.03f), stripes);
        }
        var turn = Group(root, "Turntable");
        turn.localPosition = new Vector3(0f, PedestalTop, 0f);
        turn.localRotation = Quaternion.Euler(0f, 180f, 0f);
        return turn;
    }

    /// <summary>An upright eight-sided block; <paramref name="apothem"/> = middle to the flat of a side.</summary>
    private static void Prism(Transform parent, string name, float apothem, float bottom, float top, Material m)
    {
        var v = new List<Vector3>(); var t = new List<int>();
        float r = apothem / Mathf.Cos(Mathf.PI / 8f);
        Vector3 At(int i, float y) { float a = (i + 0.5f) * Mathf.PI / 4f; return new Vector3(Mathf.Sin(a) * r, y, Mathf.Cos(a) * r); }
        for (int i = 0; i < 8; i++)
        {
            int n = v.Count;
            v.AddRange(new[] { At(i, bottom), At(i, top), At(i + 1, top), At(i + 1, bottom) });
            t.AddRange(new[] { n, n + 2, n + 1, n, n + 3, n + 2 });
            n = v.Count;
            v.AddRange(new[] { new Vector3(0f, top, 0f), At(i, top), At(i + 1, top) });
            t.AddRange(new[] { n, n + 1, n + 2 });
        }
        var mesh = new Mesh { name = "AC_" + name };
        mesh.SetVertices(v); mesh.SetTriangles(t, 0); mesh.SetUVs(0, new Vector2[v.Count]); mesh.RecalculateNormals(); mesh.RecalculateBounds();
        string path = $"{CreatorGen}/AC_{name}.asset";
        AssetDatabase.DeleteAsset(path);
        AssetDatabase.CreateAsset(mesh, path);
        var go = Group(parent, name).gameObject;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = m;
    }

    // ── Light, air, cameras ──

    private static void BuildCreatorLights(Transform root)
    {
        var g = Group(root, "Lighting");
        Light Add(string name, LightType type, Vector3 at, Vector3 to, Color c, float power, float range, float angle, bool shadows)
        {
            var l = new GameObject(name).AddComponent<Light>();
            l.transform.SetParent(g, false);
            l.transform.localPosition = at;
            l.transform.localRotation = Quaternion.LookRotation(to - at);
            l.type = type; l.color = c; l.intensity = power; l.range = range; l.spotAngle = angle; l.innerSpotAngle = angle * 0.6f;
            l.shadows = shadows ? LightShadows.Soft : LightShadows.None;
            return l;
        }
        var chest = new Vector3(0f, 1.35f, 0f);
        Add("Key", LightType.Spot, new Vector3(-2.6f, 3.9f, -3.6f), chest, new Color(1f, 0.94f, 0.85f), 44f, 11f, 48f, true);
        Add("Fill", LightType.Spot, new Vector3(3.2f, 2.0f, -3.8f), chest, new Color(0.72f, 0.82f, 1f), 15f, 10f, 55f, false);
        Add("Rim", LightType.Spot, new Vector3(1.6f, 3.4f, 3.2f), chest, new Color(0.75f, 0.86f, 1f), 30f, 9f, 50f, false);
        foreach (var p in new[] { new Vector3(-7f, 7.6f, 8.5f), new Vector3(0f, 7.6f, 8.5f), new Vector3(7f, 7.6f, 8.5f), new Vector3(0f, 7.6f, 1f) })
            Add("HighBay", LightType.Point, p, p + Vector3.down, new Color(1f, 0.88f, 0.70f), 26f, 15f, 30f, false);
    }

    private static Volume BuildCreatorVolume(Transform root)
    {
        string path = CreatorGen + "/AvatarCreator_Volume.asset";
        AssetDatabase.DeleteAsset(path);
        var profile = ScriptableObject.CreateInstance<VolumeProfile>();
        AssetDatabase.CreateAsset(profile, path);
        T Add<T>() where T : VolumeComponent
        {
            var c = profile.Add<T>(true);
            c.name = typeof(T).Name;
            AssetDatabase.AddObjectToAsset(c, profile);
            return c;
        }
        Add<Tonemapping>().mode.Override(TonemappingMode.Neutral);
        var bloom = Add<Bloom>(); bloom.threshold.Override(1.1f); bloom.intensity.Override(0.35f); bloom.scatter.Override(0.65f);
        var vignette = Add<Vignette>(); vignette.intensity.Override(0.25f); vignette.smoothness.Override(0.5f); vignette.color.Override(new Color(0.03f, 0.05f, 0.09f));
        var blur = Add<DepthOfField>();
        blur.mode.Override(DepthOfFieldMode.Bokeh); blur.focusDistance.Override(6.6f); blur.focalLength.Override(110f); blur.aperture.Override(2f); blur.bladeCount.Override(6);
        EditorUtility.SetDirty(profile);
        var go = new GameObject("CreatorVolume") { layer = CreatorVolumeLayer };
        go.transform.SetParent(root, false);
        var volume = go.AddComponent<Volume>();
        volume.isGlobal = true;
        volume.priority = 100f;
        volume.sharedProfile = profile;
        return volume;
    }

    private static AvatarCameraController BuildCreatorCameras(Transform root, Transform turntable, Volume volume)
    {
        var go = new GameObject("CreatorCamera") { tag = "MainCamera" };
        go.transform.SetParent(root, false);
        var cam = go.AddComponent<Camera>();
        cam.fieldOfView = 26f; cam.nearClipPlane = 0.1f; cam.farClipPlane = 60f;
        cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.10f, 0.13f, 0.18f);
        var data = go.AddComponent<UniversalAdditionalCameraData>();
        data.renderPostProcessing = true;
        data.volumeLayerMask = 1 << CreatorVolumeLayer;      // none of the game's own volumes
        data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
        data.antialiasingQuality = AntialiasingQuality.High;
        go.AddComponent<AudioListener>();

        var badge = new GameObject("BadgeCamera");
        badge.transform.SetParent(turntable, false);
        badge.transform.localPosition = new Vector3(0f, 1.6f, 1.5f);
        badge.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        var bc = badge.AddComponent<Camera>();
        bc.fieldOfView = 21f; bc.nearClipPlane = 0.1f; bc.farClipPlane = 4f; bc.depth = -10f;
        bc.cullingMask = 1 << CreatorAvatarLayer;
        bc.clearFlags = CameraClearFlags.SolidColor; bc.backgroundColor = new Color(0.83f, 0.85f, 0.88f, 1f);
        var bd = badge.AddComponent<UniversalAdditionalCameraData>();
        bd.renderPostProcessing = false; bd.renderShadows = false; bd.volumeLayerMask = 0;

        var rig = root.gameObject.AddComponent<AvatarCameraController>();
        Wire(rig, ("_camera", cam), ("_turntable", turntable), ("_badgeCamera", bc), ("_volume", volume));
        return rig;
    }

    // ── Screen ──

    private static void BuildCreatorUi(Transform root, AvatarCreatorStage stage, AvatarAppearanceController looks, AvatarCameraController rig)
    {
        string path = CreatorGen + "/AvatarCreatorPanelSettings.asset";
        var ps = AssetDatabase.LoadAssetAtPath<PanelSettings>(path);
        if (ps == null)
        {
            ps = Object.Instantiate(AssetDatabase.LoadAssetAtPath<PanelSettings>(BasePanelSettings));
            AssetDatabase.CreateAsset(ps, path);
        }
        ps.scaleMode = PanelScaleMode.ScaleWithScreenSize;
        ps.referenceResolution = new Vector2Int(1920, 1080);
        ps.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
        ps.match = 0.5f;
        ps.sortingOrder = 500;      // over every screen of the game
        EditorUtility.SetDirty(ps);

        var go = new GameObject("CreatorUI");
        go.transform.SetParent(root, false);
        var doc = go.AddComponent<UIDocument>();
        doc.panelSettings = ps;
        doc.visualTreeAsset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(CreatorUiDir + "/AvatarCreator.uxml");
        if (doc.visualTreeAsset == null) throw new FileNotFoundException(CreatorUiDir + "/AvatarCreator.uxml");
        var music = go.AddComponent<AudioSource>();
        music.clip = AssetDatabase.LoadAssetAtPath<AudioClip>(MusicDir + "/coma-media-fresh-background-minimal_sonic-mirage-93762.mp3");
        music.playOnAwake = false; music.loop = true; music.spatialBlend = 0f;
        var ui = go.AddComponent<AvatarCreatorUI>();
        Wire(ui, ("_stage", stage), ("_appearance", looks), ("_camera", rig), ("_music", music));
    }
}
