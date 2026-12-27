using System.Collections.Generic;
using System.IO;
using GameCore.TitleMenu;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

/// <summary>
/// One click builds the PACIFIC PALLET title scene (Assets/_Project/TitleMenu/TitleMenu.unity): a flat-shaded low-poly
/// warehouse at golden hour (racks, loads, forklift with beacon, ceiling fan, desk with the settings clipboard, time
/// clock, open dock door onto a hazy yard with a box truck and swaying palms), warm sun + soft shadows, fake sun
/// shafts, dust motes, its own post-processing profile, the camera rig with one focal point per sub-menu, and the
/// UI Toolkit menu. Re-running it rebuilds everything (generated assets are overwritten, nothing else is touched).
///
/// Menu: Tools > Title Menu > Build Title Menu Scene.
/// </summary>
public static partial class TitleMenuSceneBuilder
{
    private const string Root = "Assets/_Project/TitleMenu";
    private const string Gen = Root + "/Generated";
    private const string MatDir = Gen + "/Materials";
    private const string ScenePath = Root + "/TitleMenu.unity";
    private const string UiDir = "Assets/_Project/Scripts/UI_UX/TitleMenu";
    private const string BasePanelSettings = "Assets/_Project/Scripts/UI_UX/ToolsWindow/ToolsWindowPanelSettings.asset";

    // Sun travels from the yard (behind the dock door) into the building, low in the sky.
    private static readonly Vector3 SunTravel = new Vector3(-0.22f, -0.12f, -1f).normalized;

    private static readonly Dictionary<string, Material> Mats = new Dictionary<string, Material>();
    private static System.Random _rng;
    private static string _matDir = MatDir, _texDir = Gen;   // the avatar creator builds with the same blocks but its own copies

    [MenuItem("Tools/Title Menu/Build Title Menu Scene")]
    public static void BuildFromMenu()
    {
        if (EditorApplication.isPlaying) { Debug.LogWarning("[TitleMenu] Stop Play before building the title scene."); return; }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        Build();
    }

    [MenuItem("Tools/Title Menu/Open Title Menu Scene")]
    public static void OpenScene()
    {
        if (File.Exists(ScenePath) && EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            EditorSceneManager.OpenScene(ScenePath);
    }

    /// <summary>Builds and saves the scene. Returns its path. Does not prompt (call BuildFromMenu for that).</summary>
    public static string Build()
    {
        EnsureFolder(Root); EnsureFolder(Gen); EnsureFolder(MatDir);
        Mats.Clear();
        _rng = new System.Random(1987);

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        var statics = new GameObject("Static").transform;
        var dynamic = new GameObject("Dynamic").transform;

        BuildBuilding(statics, dynamic);
        BuildRacks(statics);
        BuildFloorStuff(statics);
        BuildForklift(dynamic);
        BuildDesk(statics);
        BuildTimeClock(statics);
        BuildYard(statics, dynamic);
        var sun = BuildLighting(dynamic);
        BuildAtmosphere(dynamic);
        var rig = BuildCamera();
        var po = new GameObject("PipelineOverride").AddComponent<TitlePipelineOverride>();
        po.pipeline = BuildPipeline();
        po.gamePresets = GamePresetPipelines();
        BuildUi(rig);

        foreach (Transform t in statics.GetComponentsInChildren<Transform>(true))
            GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic);   // no BatchingStatic: static batches + the GPU Resident Drawer crashed Unity when this scene unloaded (2026-12-08)

        RenderSettings.sun = sun;
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, ScenePath);
        AddToBuildSettings(ScenePath);
        AssetDatabase.SaveAssets();
        Debug.Log($"[TitleMenu] Built {ScenePath}.");
        return ScenePath;
    }

    // ══════════════════════════════════════════════════════════════════════════════════════
    // Building shell
    // ══════════════════════════════════════════════════════════════════════════════════════

    private static void BuildBuilding(Transform s, Transform d)
    {
        var shell = Group(s, "Building");
        var concrete = Mat("Concrete", new Color(0.56f, 0.5f, 0.45f), 0.25f);
        var wall = Mat("WallPanel", new Color(0.34f, 0.43f, 0.43f), 0.12f);
        var wainscot = Mat("Wainscot", new Color(0.2f, 0.25f, 0.26f), 0.1f);
        var roofMat = Mat("Roof", new Color(0.24f, 0.24f, 0.25f), 0.05f);
        var steel = Mat("SteelDark", new Color(0.17f, 0.16f, 0.16f), 0.3f, null, 0.4f);
        var yellow = Mat("SafetyYellow", new Color(0.98f, 0.74f, 0.1f), 0.35f);
        var ink = Mat("Ink", new Color(0.09f, 0.08f, 0.08f), 0.2f);
        var doorMat = Mat("RollDoor", new Color(0.36f, 0.5f, 0.6f), 0.3f, null, 0.2f);
        var rib = Mat("RollDoorRib", new Color(0.28f, 0.4f, 0.5f), 0.3f, null, 0.2f);

        // Floor + roof + walls (interior x -12..12, z -10..16, 10 m tall). The dock door is x 0.5..5, y 0..5.
        Box(shell, "Floor", new Vector3(0, -0.1f, 3), new Vector3(24, 0.2f, 26), concrete);
        Box(shell, "Roof", new Vector3(0, 10.15f, 3), new Vector3(24.6f, 0.3f, 26.6f), roofMat);
        Box(shell, "Wall_Back_L", new Vector3(-5.75f, 5, 16.15f), new Vector3(12.5f, 10, 0.3f), wall);
        Box(shell, "Wall_Back_R", new Vector3(8.5f, 5, 16.15f), new Vector3(7, 10, 0.3f), wall);
        Box(shell, "Wall_Back_Lintel", new Vector3(2.75f, 7.5f, 16.15f), new Vector3(4.5f, 5, 0.3f), wall);
        Box(shell, "Wall_Left", new Vector3(-12.15f, 5, 3), new Vector3(0.3f, 10, 26.6f), wall);
        Box(shell, "Wall_Right", new Vector3(12.15f, 5, 3), new Vector3(0.3f, 10, 26.6f), wall);
        Box(shell, "Wall_Front", new Vector3(0, 5, -10.15f), new Vector3(24.6f, 10, 0.3f), wall);

        // Wainscot band + yellow line on the inner faces.
        Box(shell, "Wainscot_Back_L", new Vector3(-5.75f, 0.6f, 15.97f), new Vector3(12.5f, 1.2f, 0.06f), wainscot);
        Box(shell, "Wainscot_Back_R", new Vector3(8.5f, 0.6f, 15.97f), new Vector3(7, 1.2f, 0.06f), wainscot);
        Box(shell, "Wainscot_Left", new Vector3(-11.97f, 0.6f, 3), new Vector3(0.06f, 1.2f, 26), wainscot);
        Box(shell, "Wainscot_Right", new Vector3(11.97f, 0.6f, 3), new Vector3(0.06f, 1.2f, 26), wainscot);
        Box(shell, "Wainscot_Front", new Vector3(0, 0.6f, -9.97f), new Vector3(24, 1.2f, 0.06f), wainscot);
        Box(shell, "Line_Left", new Vector3(-11.95f, 1.22f, 3), new Vector3(0.06f, 0.06f, 26), yellow);
        Box(shell, "Line_Right", new Vector3(11.95f, 1.22f, 3), new Vector3(0.06f, 0.06f, 26), yellow);

        // Vertical wall panel seams.
        for (float z = -9f; z < 16f; z += 2.2f)
        {
            Box(shell, "Seam_L", new Vector3(-11.96f, 5.6f, z), new Vector3(0.05f, 8.8f, 0.08f), wainscot);
            Box(shell, "Seam_R", new Vector3(11.96f, 5.6f, z), new Vector3(0.05f, 8.8f, 0.08f), wainscot);
        }

        // Roof trusses and purlins.
        for (float z = -7f; z <= 15f; z += 5.5f)
        {
            Box(shell, "Truss", new Vector3(0, 9.55f, z), new Vector3(24, 0.45f, 0.22f), steel);
            Box(shell, "TrussLow", new Vector3(0, 8.6f, z), new Vector3(24, 0.12f, 0.12f), steel);
            for (float x = -10f; x <= 10f; x += 2.5f)
                Box(shell, "TrussWeb", new Vector3(x, 9.08f, z), new Vector3(0.08f, 0.95f, 0.08f), steel, 0, 0, x % 5f == 0 ? 35f : -35f);
        }
        for (float x = -9f; x <= 9f; x += 4.5f)
            Box(shell, "Purlin", new Vector3(x, 9.9f, 3), new Vector3(0.14f, 0.2f, 26), steel);

        // Skylights: glowing panels in the roof.
        var sky = Mat("Skylight", new Color(1f, 0.86f, 0.62f), 0.1f, new Color(1f, 0.78f, 0.52f) * 1.6f);
        foreach (var z in new[] { -4.2f, 1.3f, 6.8f, 12.3f })
        {
            Box(shell, "Skylight", new Vector3(-5f, 9.99f, z), new Vector3(1.6f, 0.04f, 3.6f), sky);
            Box(shell, "Skylight", new Vector3(5f, 9.99f, z), new Vector3(1.6f, 0.04f, 3.6f), sky);
        }

        // Open dock door: frame, rolled-up curtain, bollards, dock plate.
        Box(shell, "DoorJamb_L", new Vector3(0.42f, 2.5f, 15.95f), new Vector3(0.16f, 5f, 0.12f), yellow);
        Box(shell, "DoorJamb_R", new Vector3(5.08f, 2.5f, 15.95f), new Vector3(0.16f, 5f, 0.12f), yellow);
        Cyl(shell, "DoorRoll", new Vector3(2.75f, 5.25f, 15.75f), new Vector3(0.6f, 2.3f, 0.6f), doorMat, new Vector3(0, 0, 90));
        Bollard(shell, new Vector3(-0.05f, 0, 15.35f), yellow, ink);
        Bollard(shell, new Vector3(5.55f, 0, 15.35f), yellow, ink);
        Box(shell, "DockPlate", new Vector3(2.75f, 0.015f, 15.05f), new Vector3(4.2f, 0.03f, 1.7f), Mat("Steel", new Color(0.45f, 0.44f, 0.42f), 0.45f, null, 0.6f));
        for (int i = 0; i < 9; i++)
            Box(shell, "PlateStripe", new Vector3(0.85f + i * 0.475f, 0.035f, 14.25f), new Vector3(0.22f, 0.01f, 0.12f), i % 2 == 0 ? yellow : ink, 30f);

        // Closed dock door 2 (left of the open one) with ribs.
        Box(shell, "Door2_Panel", new Vector3(-3.75f, 2.5f, 15.95f), new Vector3(4.4f, 5f, 0.08f), doorMat);
        for (float y = 0.3f; y < 5f; y += 0.42f)
            Box(shell, "Door2_Rib", new Vector3(-3.75f, y, 15.9f), new Vector3(4.4f, 0.05f, 0.04f), rib);
        Box(shell, "Door2_Jamb_L", new Vector3(-6.03f, 2.5f, 15.95f), new Vector3(0.16f, 5f, 0.12f), yellow);
        Box(shell, "Door2_Jamb_R", new Vector3(-1.47f, 2.5f, 15.95f), new Vector3(0.16f, 5f, 0.12f), yellow);
        Box(shell, "Door2_Window", new Vector3(-3.75f, 3.4f, 15.89f), new Vector3(3.2f, 0.35f, 0.02f), Mat("DoorGlass", new Color(1f, 0.8f, 0.55f), 0.8f, new Color(1f, 0.62f, 0.32f) * 1.2f));
        Bollard(shell, new Vector3(-6.5f, 0, 15.35f), yellow, ink);
        Bollard(shell, new Vector3(-1.0f, 0, 15.35f), yellow, ink);

        // Door numbers: big painted panels above each door.
        Box(shell, "DoorSign1", new Vector3(-3.75f, 5.6f, 15.97f), new Vector3(0.9f, 0.6f, 0.04f), Mat("SignCream", new Color(0.93f, 0.88f, 0.76f), 0.2f));
        Box(shell, "DoorSign2", new Vector3(2.75f, 7.4f, 15.97f), new Vector3(0.9f, 0.6f, 0.04f), Mat("SignCream", Color.white, 0.2f));
        Box(shell, "DoorSign2_Mark", new Vector3(2.75f, 7.4f, 15.94f), new Vector3(0.12f, 0.42f, 0.02f), ink);
        Box(shell, "DoorSign1_Mark", new Vector3(-3.75f, 5.6f, 15.94f), new Vector3(0.12f, 0.42f, 0.02f), ink);

        // High-bay lamps (glowing; the room's warm fill comes from the lights in BuildLighting).
        var lamp = Mat("LampGlow", new Color(1f, 0.9f, 0.7f), 0.2f, new Color(1f, 0.78f, 0.5f) * 2.2f);
        foreach (var p in new[] { new Vector3(-6, 0, -2), new Vector3(0, 0, -2), new Vector3(6, 0, -2), new Vector3(-6, 0, 8), new Vector3(6, 0, 8) })
        {
            Box(shell, "LampRod", new Vector3(p.x, 9.0f, p.z), new Vector3(0.04f, 1.2f, 0.04f), steel);
            Cyl(shell, "LampShade", new Vector3(p.x, 8.35f, p.z), new Vector3(0.8f, 0.14f, 0.8f), steel);
            Cyl(shell, "LampBulb", new Vector3(p.x, 8.2f, p.z), new Vector3(0.6f, 0.03f, 0.6f), lamp);
        }

        // Ceiling fan (HVLS): hub + six long blades, turning slowly.
        var fan = Group(d, "CeilingFan");
        fan.position = new Vector3(0.5f, 0, 4.5f);
        Box(fan, "Downrod", new Vector3(0, 9.0f, 0), new Vector3(0.1f, 1.4f, 0.1f), steel);
        var rotor = Group(fan, "Rotor");
        rotor.localPosition = new Vector3(0, 8.3f, 0);
        Cyl(rotor, "Hub", Vector3.zero, new Vector3(0.7f, 0.12f, 0.7f), Mat("FanHub", new Color(0.85f, 0.55f, 0.12f), 0.4f));
        var bladeMat = Mat("FanBlade", new Color(0.62f, 0.62f, 0.6f), 0.5f, null, 0.5f);
        for (int i = 0; i < 6; i++)
        {
            var arm = Group(rotor, "Blade");
            arm.localRotation = Quaternion.Euler(0, i * 60f, 0);
            Box(arm, "BladeMesh", new Vector3(0, -0.02f, 1.9f), new Vector3(0.32f, 0.04f, 3.4f), bladeMat, 0, 4f);
        }
        rotor.gameObject.AddComponent<TitleSpin>().degreesPerSecond = 32f;
    }

    private static void Bollard(Transform p, Vector3 pos, Material yellow, Material ink)
    {
        Cyl(p, "Bollard", pos + Vector3.up * 0.6f, new Vector3(0.28f, 0.6f, 0.28f), yellow);
        Cyl(p, "BollardBand", pos + Vector3.up * 0.95f, new Vector3(0.29f, 0.06f, 0.29f), ink);
        Cyl(p, "BollardBand", pos + Vector3.up * 0.55f, new Vector3(0.29f, 0.06f, 0.29f), ink);
    }

    // ══════════════════════════════════════════════════════════════════════════════════════
    // Racks with pallet loads
    // ══════════════════════════════════════════════════════════════════════════════════════

    private static void BuildRacks(Transform s)
    {
        var racks = Group(s, "Racks");
        RackRow(racks, "Row_A", -10.85f, -7.2f, 6, aisleSide: +1, labelBoth: false);
        RackRow(racks, "Row_B", -5.15f, -7.2f, 6, aisleSide: -1, labelBoth: true);
        RackRow(racks, "Row_C", 10.85f, 4.6f, 3, aisleSide: -1, labelBoth: false);
    }

    private static void RackRow(Transform parent, string name, float x, float z0, int bays, int aisleSide, bool labelBoth)
    {
        var row = Group(parent, name);
        var upright = Mat("RackUpright", new Color(0.13f, 0.29f, 0.56f), 0.35f, null, 0.3f);
        var beam = Mat("RackBeam", new Color(0.94f, 0.45f, 0.09f), 0.4f, null, 0.2f);
        const float bay = 2.75f, depth = 1.1f, height = 6.6f;
        float[] levels = { 1.85f, 3.7f, 5.55f };

        for (int b = 0; b <= bays; b++)
        {
            float z = z0 + b * bay;
            Box(row, "Upright", new Vector3(x - depth / 2, height / 2, z), new Vector3(0.09f, height, 0.09f), upright);
            Box(row, "Upright", new Vector3(x + depth / 2, height / 2, z), new Vector3(0.09f, height, 0.09f), upright);
            for (float y = 0.6f; y < height; y += 1.2f)
                Box(row, "Brace", new Vector3(x, y, z), new Vector3(depth, 0.04f, 0.04f), upright, 0, 0, (y * 10f) % 2f < 1f ? 22f : -22f);
            Box(row, "Foot", new Vector3(x - depth / 2, 0.02f, z), new Vector3(0.18f, 0.04f, 0.18f), upright);
            Box(row, "Foot", new Vector3(x + depth / 2, 0.02f, z), new Vector3(0.18f, 0.04f, 0.18f), upright);
        }
        for (int b = 0; b < bays; b++)
        {
            float zc = z0 + b * bay + bay / 2;
            foreach (var y in levels)
            {
                Box(row, "Beam", new Vector3(x - depth / 2, y - 0.07f, zc), new Vector3(0.06f, 0.14f, bay - 0.1f), beam);
                Box(row, "Beam", new Vector3(x + depth / 2, y - 0.07f, zc), new Vector3(0.06f, 0.14f, bay - 0.1f), beam);
            }
            // Loads: floor level + each beam level, two pallet positions per bay.
            var floorAndLevels = new List<float> { 0f };
            floorAndLevels.AddRange(levels);
            for (int l = 0; l < floorAndLevels.Count; l++)
            {
                float y = floorAndLevels[l];
                float maxH = l + 1 < floorAndLevels.Count ? floorAndLevels[l + 1] - y - 0.35f : 0.95f;
                for (int k = 0; k < 2; k++)
                {
                    if (Rand() < 0.16f) continue;
                    float zz = zc + (k == 0 ? -0.66f : 0.66f);
                    PalletLoad(row, new Vector3(x, y, zz), 90f, Mathf.Lerp(0.6f, maxH, (float)Rand()), aisleSide, labelBoth);
                }
            }
        }
    }

    /// <summary>A pallet with a cardboard or shrink-wrapped load. rotY 90 = pallet runs along z (rack face along x).</summary>
    private static void PalletLoad(Transform p, Vector3 floor, float rotY, float h, int labelSide, bool labelBoth)
    {
        var g = Group(p, "PalletLoad");
        g.localPosition = floor;
        g.localRotation = Quaternion.Euler(0, rotY, 0);
        Pallet(g, Vector3.zero);
        int kind = (int)(Rand() * 5);
        Material load = kind switch
        {
            0 => Mat("Cardboard_A", new Color(0.74f, 0.55f, 0.34f), 0.12f),
            1 => Mat("Cardboard_B", new Color(0.66f, 0.48f, 0.3f), 0.12f),
            2 => Mat("Cardboard_C", new Color(0.8f, 0.64f, 0.42f), 0.12f),
            3 => Mat("ShrinkWrap", new Color(0.72f, 0.76f, 0.78f), 0.7f),
            _ => Mat("Cardboard_White", new Color(0.88f, 0.84f, 0.76f), 0.15f),
        };
        float w = 1.12f, dpt = 0.96f;
        Box(g, "Load", new Vector3(0, 0.15f + h / 2, 0), new Vector3(w, h, dpt), load);
        // Case seams (darker strips) on both long faces so the block reads as stacked cases.
        var seam = Mat("CaseSeam", new Color(0.42f, 0.3f, 0.18f), 0.1f);
        int tiers = Mathf.Max(1, Mathf.RoundToInt(h / 0.32f));
        for (int t = 1; t < tiers; t++)
        {
            float y = 0.15f + h * t / tiers;
            Box(g, "Seam", new Vector3(0, y, 0), new Vector3(w + 0.01f, 0.018f, dpt + 0.01f), seam);
        }
        Box(g, "SeamV", new Vector3(0, 0.15f + h / 2, 0), new Vector3(0.018f, h, dpt + 0.01f), seam);

        // Label: in local space the long side is x; after rotY 90 local +z faces world -x.
        var label = Mat("Label", new Color(0.97f, 0.96f, 0.92f), 0.2f);
        var ink = Mat("Ink", new Color(0.09f, 0.08f, 0.08f), 0.2f);
        void Label(float side)
        {
            float zf = side * (dpt / 2 + 0.006f);
            var l = Box(g, "Label", new Vector3(0.28f, 0.15f + h * 0.6f, zf), new Vector3(0.3f, 0.2f, 0.01f), label);
            Box(g, "LabelBar", new Vector3(0.28f, 0.15f + h * 0.6f - 0.04f, zf + side * 0.004f), new Vector3(0.22f, 0.05f, 0.006f), ink);
            Box(g, "LabelLine", new Vector3(0.28f, 0.15f + h * 0.6f + 0.05f, zf + side * 0.004f), new Vector3(0.18f, 0.015f, 0.006f), ink);
        }
        // rotY 90: local +z = world -x. So aisle on world +x side (labelSide +1) = local -z.
        Label(-labelSide);
        if (labelBoth) Label(labelSide);
    }

    private static void Pallet(Transform p, Vector3 pos, float rotY = 0f)
    {
        var wood = Mat("PalletWood", new Color(0.6f, 0.43f, 0.27f), 0.1f);
        var woodDark = Mat("PalletWoodDark", new Color(0.47f, 0.33f, 0.2f), 0.1f);
        var g = Group(p, "Pallet");
        g.localPosition = pos;
        g.localRotation = Quaternion.Euler(0, rotY, 0);
        for (int i = -2; i <= 2; i++)
            Box(g, "Deck", new Vector3(i * 0.27f, 0.135f, 0), new Vector3(0.2f, 0.03f, 1.0f), wood);
        for (int i = -1; i <= 1; i++)
            Box(g, "Stringer", new Vector3(0, 0.07f, i * 0.44f), new Vector3(1.2f, 0.1f, 0.1f), woodDark);
        Box(g, "Bottom", new Vector3(0, 0.01f, 0), new Vector3(1.2f, 0.02f, 0.9f), woodDark);
    }

    // ══════════════════════════════════════════════════════════════════════════════════════
    // Floor: lane lines, staged loads, pallet stacks, pallet jack, cones
    // ══════════════════════════════════════════════════════════════════════════════════════

    private static void BuildFloorStuff(Transform s)
    {
        var f = Group(s, "Floor");
        var yellow = Mat("SafetyYellow", new Color(0.98f, 0.74f, 0.1f), 0.35f);
        var white = Mat("FloorWhite", new Color(0.9f, 0.88f, 0.82f), 0.3f);

        // Staging lane lines in front of the open door, and a walkway.
        foreach (var x in new[] { 0.3f, 2.75f, 5.2f })
            Box(f, "LaneLine", new Vector3(x, 0.005f, 9.5f), new Vector3(0.1f, 0.01f, 10.6f), yellow);
        Box(f, "LaneEnd", new Vector3(2.75f, 0.005f, 4.2f), new Vector3(5.0f, 0.01f, 0.1f), yellow);
        Box(f, "Walkway_L", new Vector3(-2.2f, 0.005f, 3f), new Vector3(0.12f, 0.01f, 24f), white);
        Box(f, "Walkway_R", new Vector3(-1.2f, 0.005f, 3f), new Vector3(0.12f, 0.01f, 24f), white);
        for (float z = -8.5f; z < 15f; z += 1.6f)
            Box(f, "WalkHatch", new Vector3(-1.7f, 0.005f, z), new Vector3(0.9f, 0.01f, 0.12f), white, 35f);

        // Staged outbound loads in the lane.
        PalletLoad(f, new Vector3(1.5f, 0, 12.8f), 0, 1.3f, 1, true);
        PalletLoad(f, new Vector3(1.5f, 0, 11.2f), 0, 1.05f, 1, true);
        PalletLoad(f, new Vector3(4.0f, 0, 12.8f), 0, 1.45f, 1, true);
        PalletLoad(f, new Vector3(4.0f, 0, 8.6f), 5, 0.8f, 1, true);

        // Empty pallet stack by the door and another by the racks.
        for (int i = 0; i < 8; i++) Pallet(f, new Vector3(-0.6f, i * 0.145f, 13.4f), (float)(Rand() * 6 - 3));
        for (int i = 0; i < 5; i++) Pallet(f, new Vector3(-2.9f, i * 0.145f, -6.5f), 90 + (float)(Rand() * 6 - 3));

        // Loose cases near the forklift.
        var cb = Mat("Cardboard_A", new Color(0.74f, 0.55f, 0.34f), 0.12f);
        var cb2 = Mat("Cardboard_C", new Color(0.8f, 0.64f, 0.42f), 0.12f);
        Box(f, "Case", new Vector3(7.6f, 0.2f, 4.1f), new Vector3(0.5f, 0.4f, 0.4f), cb, 12);
        Box(f, "Case", new Vector3(7.65f, 0.6f, 4.05f), new Vector3(0.45f, 0.4f, 0.38f), cb2, -8);
        Box(f, "Case", new Vector3(8.2f, 0.18f, 4.6f), new Vector3(0.4f, 0.36f, 0.4f), cb2, 30);

        // Pallet jack parked by the lanes.
        var jack = Group(f, "PalletJack");
        jack.position = new Vector3(6.4f, 0, 12.2f);
        jack.rotation = Quaternion.Euler(0, 200, 0);
        var red = Mat("JackRed", new Color(0.78f, 0.2f, 0.14f), 0.4f);
        var dark = Mat("SteelDark", new Color(0.17f, 0.16f, 0.16f), 0.3f, null, 0.4f);
        Box(jack, "Fork", new Vector3(-0.28f, 0.06f, 0.6f), new Vector3(0.16f, 0.08f, 1.2f), red);
        Box(jack, "Fork", new Vector3(0.28f, 0.06f, 0.6f), new Vector3(0.16f, 0.08f, 1.2f), red);
        Box(jack, "Body", new Vector3(0, 0.25f, -0.05f), new Vector3(0.7f, 0.35f, 0.3f), red);
        Box(jack, "Handle", new Vector3(0, 0.75f, -0.35f), new Vector3(0.05f, 1.0f, 0.05f), dark, 0, -20f);
        Box(jack, "Grip", new Vector3(0, 1.22f, -0.52f), new Vector3(0.4f, 0.05f, 0.05f), dark);

        // Cones.
        var cone = Mat("ConeOrange", new Color(0.98f, 0.42f, 0.08f), 0.3f);
        foreach (var p in new[] { new Vector3(-0.2f, 0, 6.8f), new Vector3(5.9f, 0, 5.2f) })
        {
            Box(f, "ConeBase", p + new Vector3(0, 0.02f, 0), new Vector3(0.36f, 0.04f, 0.36f), cone);
            Cyl(f, "Cone", p + new Vector3(0, 0.3f, 0), new Vector3(0.22f, 0.28f, 0.22f), cone);
            Cyl(f, "ConeBand", p + new Vector3(0, 0.34f, 0), new Vector3(0.2f, 0.04f, 0.2f), Mat("FloorWhite", Color.white, 0.3f));
        }
    }

    // ══════════════════════════════════════════════════════════════════════════════════════
    // Forklift with a pulsing amber beacon
    // ══════════════════════════════════════════════════════════════════════════════════════

    private static void BuildForklift(Transform d)
    {
        var fl = Group(d, "Forklift");
        fl.position = new Vector3(5.6f, 0, 5.6f);
        fl.rotation = Quaternion.Euler(0, -135f, 0);
        var body = Mat("ForkliftYellow", new Color(0.98f, 0.7f, 0.08f), 0.45f);
        var dark = Mat("SteelDark", new Color(0.17f, 0.16f, 0.16f), 0.3f, null, 0.4f);
        var tire = Mat("Tire", new Color(0.08f, 0.08f, 0.08f), 0.15f);
        var seat = Mat("Seat", new Color(0.12f, 0.12f, 0.13f), 0.3f);

        Box(fl, "Chassis", new Vector3(0, 0.55f, 0), new Vector3(1.15f, 0.7f, 2.0f), body);
        Box(fl, "Counterweight", new Vector3(0, 0.78f, -0.9f), new Vector3(1.17f, 0.95f, 0.5f), dark);
        Box(fl, "Hood", new Vector3(0, 0.98f, -0.4f), new Vector3(1.0f, 0.18f, 0.9f), body);
        Box(fl, "Seat", new Vector3(0, 1.17f, -0.25f), new Vector3(0.5f, 0.2f, 0.45f), seat);
        Box(fl, "SeatBack", new Vector3(0, 1.45f, -0.46f), new Vector3(0.5f, 0.5f, 0.1f), seat, 0, -8f);
        foreach (var p in new[] { new Vector3(0.52f, 0, 0.5f), new Vector3(-0.52f, 0, 0.5f), new Vector3(0.52f, 0, -0.75f), new Vector3(-0.52f, 0, -0.75f) })
            Box(fl, "GuardPost", new Vector3(p.x, 1.7f, p.z), new Vector3(0.07f, 1.4f, 0.07f), dark);
        Box(fl, "GuardRoof", new Vector3(0, 2.4f, -0.12f), new Vector3(1.12f, 0.05f, 1.36f), dark);
        for (int i = 0; i < 5; i++)
            Box(fl, "GuardSlat", new Vector3(0, 2.44f, -0.7f + i * 0.29f), new Vector3(1.1f, 0.04f, 0.06f), body);
        Box(fl, "Mast_L", new Vector3(-0.38f, 1.4f, 1.08f), new Vector3(0.1f, 2.8f, 0.12f), dark);
        Box(fl, "Mast_R", new Vector3(0.38f, 1.4f, 1.08f), new Vector3(0.1f, 2.8f, 0.12f), dark);
        Box(fl, "Mast_Top", new Vector3(0, 2.75f, 1.08f), new Vector3(0.86f, 0.1f, 0.12f), dark);
        Box(fl, "Carriage", new Vector3(0, 0.5f, 1.2f), new Vector3(0.95f, 0.55f, 0.08f), dark);
        Box(fl, "Fork_L", new Vector3(-0.27f, 0.07f, 1.8f), new Vector3(0.12f, 0.05f, 1.15f), dark);
        Box(fl, "Fork_R", new Vector3(0.27f, 0.07f, 1.8f), new Vector3(0.12f, 0.05f, 1.15f), dark);
        Cyl(fl, "Wheel", new Vector3(0.55f, 0.3f, 0.62f), new Vector3(0.6f, 0.13f, 0.6f), tire, new Vector3(0, 0, 90));
        Cyl(fl, "Wheel", new Vector3(-0.55f, 0.3f, 0.62f), new Vector3(0.6f, 0.13f, 0.6f), tire, new Vector3(0, 0, 90));
        Cyl(fl, "Wheel", new Vector3(0.53f, 0.25f, -0.72f), new Vector3(0.5f, 0.12f, 0.5f), tire, new Vector3(0, 0, 90));
        Cyl(fl, "Wheel", new Vector3(-0.53f, 0.25f, -0.72f), new Vector3(0.5f, 0.12f, 0.5f), tire, new Vector3(0, 0, 90));
        Cyl(fl, "SteeringWheel", new Vector3(0, 1.42f, 0.25f), new Vector3(0.34f, 0.02f, 0.34f), seat, new Vector3(-40, 0, 0));
        Box(fl, "SteeringColumn", new Vector3(0, 1.2f, 0.35f), new Vector3(0.06f, 0.5f, 0.06f), dark, 0, 40f);

        // A loaded pallet on the forks.
        PalletLoad(fl, new Vector3(0, 0.1f, 1.85f), 0, 0.9f, 1, true);

        // Beacon on the guard roof.
        var beacon = Group(fl, "Beacon");
        beacon.localPosition = new Vector3(0.35f, 2.44f, -0.62f);
        Cyl(beacon, "BeaconBase", new Vector3(0, 0.03f, 0), new Vector3(0.16f, 0.03f, 0.16f), dark);
        var lensMat = Mat("BeaconLens", new Color(1f, 0.55f, 0.08f), 0.8f, new Color(1f, 0.5f, 0.05f) * 2f);
        var lens = Cyl(beacon, "BeaconLens", new Vector3(0, 0.13f, 0), new Vector3(0.13f, 0.08f, 0.13f), lensMat);
        lens.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        var glow = new GameObject("BeaconLight").AddComponent<Light>();
        glow.transform.SetParent(beacon, false);
        glow.transform.localPosition = new Vector3(0, 0.18f, 0);
        glow.type = LightType.Point;
        glow.color = new Color(1f, 0.55f, 0.1f);
        glow.range = 6f;
        glow.intensity = 2f;
        glow.shadows = LightShadows.None;
        var reflector = Group(beacon, "Reflector");
        reflector.localPosition = new Vector3(0, 0.13f, 0);
        var sweep = new GameObject("BeaconSweep").AddComponent<Light>();
        sweep.transform.SetParent(reflector, false);
        sweep.transform.localRotation = Quaternion.Euler(12f, 0, 0);
        sweep.type = LightType.Spot;
        sweep.spotAngle = 40f;
        sweep.innerSpotAngle = 10f;
        sweep.range = 12f;
        sweep.intensity = 6f;
        sweep.color = new Color(1f, 0.55f, 0.12f);
        sweep.shadows = LightShadows.None;
        var b = beacon.gameObject.AddComponent<TitleBeacon>();
        b.beaconLight = glow;
        b.lens = lens.GetComponent<MeshRenderer>();
        b.reflector = reflector;
    }

    // ══════════════════════════════════════════════════════════════════════════════════════
    // Desk with the settings clipboard, and the time clock (Clock Out)
    // ══════════════════════════════════════════════════════════════════════════════════════

    private static Vector3 ClipboardPos => new Vector3(6.55f, 0.79f, -2.6f);

    private static void BuildDesk(Transform s)
    {
        var desk = Group(s, "Desk");
        var top = Mat("DeskTop", new Color(0.56f, 0.4f, 0.27f), 0.3f);
        var metal = Mat("DeskMetal", new Color(0.36f, 0.45f, 0.44f), 0.35f, null, 0.3f);
        var paper = Mat("Paper", new Color(0.96f, 0.94f, 0.88f), 0.1f);
        var pencil = Mat("PencilLine", new Color(0.45f, 0.43f, 0.4f), 0.1f);

        Box(desk, "Top", new Vector3(6.9f, 0.76f, -2.4f), new Vector3(2.1f, 0.05f, 0.95f), top);
        Box(desk, "Pedestal", new Vector3(7.65f, 0.37f, -2.4f), new Vector3(0.55f, 0.74f, 0.88f), metal);
        Box(desk, "Leg", new Vector3(5.9f, 0.37f, -2.0f), new Vector3(0.05f, 0.74f, 0.05f), metal);
        Box(desk, "Leg", new Vector3(5.9f, 0.37f, -2.8f), new Vector3(0.05f, 0.74f, 0.05f), metal);
        Box(desk, "Modesty", new Vector3(6.6f, 0.45f, -1.97f), new Vector3(1.4f, 0.55f, 0.03f), metal);
        for (int i = 0; i < 3; i++)
            Box(desk, "DrawerPull", new Vector3(7.65f, 0.6f - i * 0.22f, -2.85f), new Vector3(0.18f, 0.02f, 0.02f), Mat("Steel", new Color(0.45f, 0.44f, 0.42f), 0.45f, null, 0.6f));

        // Clipboard (the Settings focal point).
        var cbp = Group(desk, "Clipboard");
        cbp.position = ClipboardPos;
        cbp.rotation = Quaternion.Euler(0, -14f, 0);
        Box(cbp, "Board", Vector3.zero, new Vector3(0.25f, 0.012f, 0.34f), Mat("Masonite", new Color(0.5f, 0.33f, 0.2f), 0.25f));
        Box(cbp, "Paper", new Vector3(0, 0.008f, -0.01f), new Vector3(0.215f, 0.004f, 0.28f), paper);
        for (int i = 0; i < 7; i++)
            Box(cbp, "Line", new Vector3(i % 3 == 0 ? -0.02f : 0f, 0.0105f, 0.09f - i * 0.03f), new Vector3(i % 3 == 0 ? 0.13f : 0.17f, 0.001f, 0.006f), pencil);
        Box(cbp, "Check", new Vector3(-0.085f, 0.011f, 0.03f), new Vector3(0.012f, 0.001f, 0.012f), Mat("ConeOrange", new Color(0.98f, 0.42f, 0.08f), 0.3f));
        Box(cbp, "Clip", new Vector3(0, 0.02f, 0.15f), new Vector3(0.1f, 0.03f, 0.045f), Mat("Steel", new Color(0.45f, 0.44f, 0.42f), 0.45f, null, 0.6f));
        Cyl(cbp, "Pen", new Vector3(0.15f, 0.008f, 0), new Vector3(0.012f, 0.07f, 0.012f), Mat("JackRed", new Color(0.78f, 0.2f, 0.14f), 0.4f), new Vector3(90, 20, 0));

        // Mug, stacked manifests, old CRT, phone.
        Cyl(desk, "Mug", new Vector3(7.15f, 0.84f, -2.3f), new Vector3(0.09f, 0.055f, 0.09f), Mat("MugOrange", new Color(0.86f, 0.36f, 0.12f), 0.5f));
        for (int i = 0; i < 4; i++)
            Box(desk, "Manifest", new Vector3(6.1f, 0.79f + i * 0.008f, -2.45f), new Vector3(0.22f, 0.006f, 0.29f), paper, 4f + i * 7f);
        var beige = Mat("CRTBeige", new Color(0.82f, 0.78f, 0.68f), 0.3f);
        Box(desk, "CRT", new Vector3(7.5f, 1.0f, -2.2f), new Vector3(0.46f, 0.42f, 0.44f), beige, 200f);
        Box(desk, "CRTScreen", new Vector3(7.42f, 1.02f, -2.42f), new Vector3(0.36f, 0.3f, 0.01f), Mat("CRTGlow", new Color(0.15f, 0.25f, 0.2f), 0.9f, new Color(0.2f, 0.55f, 0.35f) * 0.8f), 200f);
        Box(desk, "Phone", new Vector3(6.35f, 0.81f, -2.15f), new Vector3(0.2f, 0.06f, 0.18f), Mat("Seat", new Color(0.12f, 0.12f, 0.13f), 0.3f), 10f);

        // Chair.
        var chair = Mat("Seat", new Color(0.12f, 0.12f, 0.13f), 0.3f);
        Box(desk, "ChairSeat", new Vector3(6.8f, 0.48f, -3.25f), new Vector3(0.5f, 0.08f, 0.5f), chair, 18f);
        Box(desk, "ChairBack", new Vector3(6.72f, 0.85f, -3.5f), new Vector3(0.48f, 0.6f, 0.06f), chair, 18f);
        Cyl(desk, "ChairPost", new Vector3(6.8f, 0.24f, -3.25f), new Vector3(0.06f, 0.24f, 0.06f), Mat("SteelDark", new Color(0.17f, 0.16f, 0.16f), 0.3f, null, 0.4f));

        // Whiteboard behind the desk (right wall) with scribbles.
        Box(desk, "Whiteboard", new Vector3(11.93f, 2.0f, -2.3f), new Vector3(0.04f, 1.2f, 2.2f), Mat("Whiteboard", new Color(0.95f, 0.95f, 0.93f), 0.7f));
        var marker = Mat("MarkerBlue", new Color(0.15f, 0.3f, 0.7f), 0.3f);
        for (int i = 0; i < 5; i++)
            Box(desk, "Scribble", new Vector3(11.9f, 2.4f - i * 0.18f, -2.6f + (i % 2) * 0.2f), new Vector3(0.01f, 0.03f, 0.9f - i * 0.1f), i == 2 ? Mat("JackRed", new Color(0.78f, 0.2f, 0.14f), 0.4f) : marker);
    }

    private static Vector3 TimeClockPos => new Vector3(11.9f, 1.55f, -6.2f);

    private static void BuildTimeClock(Transform s)
    {
        var tc = Group(s, "TimeClock");
        var cream = Mat("SignCream", new Color(0.93f, 0.88f, 0.76f), 0.2f);
        var ink = Mat("Ink", new Color(0.09f, 0.08f, 0.08f), 0.2f);
        Box(tc, "Body", TimeClockPos, new Vector3(0.2f, 0.5f, 0.38f), cream);
        Cyl(tc, "Face", TimeClockPos + new Vector3(-0.11f, 0.08f, 0), new Vector3(0.26f, 0.01f, 0.26f), Mat("Paper", new Color(0.96f, 0.94f, 0.88f), 0.1f), new Vector3(0, 0, 90));
        Box(tc, "HandH", TimeClockPos + new Vector3(-0.12f, 0.11f, 0.01f), new Vector3(0.005f, 0.07f, 0.012f), ink, 0, 0, 0);
        Box(tc, "HandM", TimeClockPos + new Vector3(-0.12f, 0.08f, 0.04f), new Vector3(0.005f, 0.012f, 0.1f), ink);
        Box(tc, "Slot", TimeClockPos + new Vector3(-0.105f, -0.14f, 0), new Vector3(0.01f, 0.03f, 0.16f), ink);
        // Card racks either side.
        foreach (var dz in new[] { -0.55f, 0.55f })
        {
            Box(tc, "CardRack", TimeClockPos + new Vector3(0.02f, -0.1f, dz), new Vector3(0.05f, 0.8f, 0.36f), Mat("DeskMetal", new Color(0.36f, 0.45f, 0.44f), 0.35f, null, 0.3f));
            for (int i = 0; i < 6; i++)
                Box(tc, "Card", TimeClockPos + new Vector3(-0.02f, 0.18f - i * 0.12f, dz + (float)(Rand() * 0.04 - 0.02)), new Vector3(0.01f, 0.16f, 0.12f), Mat("Paper", new Color(0.96f, 0.94f, 0.88f), 0.1f));
        }
        // Fire extinguisher and a bulletin board nearby.
        Cyl(tc, "Extinguisher", new Vector3(11.75f, 0.5f, -7.6f), new Vector3(0.18f, 0.3f, 0.18f), Mat("ExtRed", new Color(0.8f, 0.1f, 0.08f), 0.5f));
        Box(tc, "ExtSign", new Vector3(11.93f, 1.35f, -7.6f), new Vector3(0.02f, 0.3f, 0.22f), Mat("ExtRed", new Color(0.8f, 0.1f, 0.08f), 0.5f));
        Box(tc, "Corkboard", new Vector3(11.93f, 2.05f, -4.4f), new Vector3(0.04f, 0.9f, 1.3f), Mat("Cork", new Color(0.66f, 0.48f, 0.3f), 0.1f));
        for (int i = 0; i < 5; i++)
            Box(tc, "Notice", new Vector3(11.9f, 2.2f - (i % 2) * 0.35f, -4.85f + i * 0.22f), new Vector3(0.01f, 0.26f, 0.2f), i == 3 ? Mat("NoticeYellow", new Color(1f, 0.9f, 0.45f), 0.1f) : Mat("Paper", new Color(0.96f, 0.94f, 0.88f), 0.1f), 0, 0, (float)(Rand() * 8 - 4));
    }

    // ══════════════════════════════════════════════════════════════════════════════════════
    // Yard: ground, box truck, palms, power poles, far hills
    // ══════════════════════════════════════════════════════════════════════════════════════

    private static void BuildYard(Transform s, Transform d)
    {
        var yard = Group(s, "Yard");
        const float g = -1.3f;
        Box(yard, "Asphalt", new Vector3(10, g - 0.1f, 80), new Vector3(420, 0.2f, 128), Mat("Asphalt", new Color(0.44f, 0.37f, 0.33f), 0.15f));
        Box(yard, "Sand", new Vector3(10, g - 0.15f, 330), new Vector3(1000, 0.1f, 380), Mat("Sand", new Color(0.78f, 0.6f, 0.44f), 0.05f));
        Box(yard, "Apron", new Vector3(0, g, 21), new Vector3(36, 0.02f, 9.4f), Mat("ApronConcrete", new Color(0.62f, 0.56f, 0.5f), 0.2f));
        // Top face 2 cm BELOW the building's concrete floor (y 0): at exactly y 0 the two top faces were coplanar and z-fought
        // (a flicker on the floor whenever the camera moved).
        Box(yard, "BuildingFoundation", new Vector3(0, -0.67f, 3), new Vector3(24.6f, 1.3f, 26.6f), Mat("WallPanel", new Color(0.34f, 0.43f, 0.43f), 0.12f));
        var white = Mat("FloorWhite", new Color(0.9f, 0.88f, 0.82f), 0.3f);
        for (float x = -14f; x <= 26f; x += 3.6f)
            Box(yard, "ParkLine", new Vector3(x, g + 0.012f, 30f), new Vector3(0.12f, 0.01f, 5.5f), white);
        Box(yard, "ParkLineBack", new Vector3(6, g + 0.012f, 32.8f), new Vector3(40f, 0.01f, 0.12f), white);
        foreach (var x in new[] { 0.55f, 4.95f, -6.0f, -1.5f })
            Box(yard, "DockBumper", new Vector3(x, -0.6f, 16.42f), new Vector3(0.28f, 0.45f, 0.18f), Mat("Tire", new Color(0.08f, 0.08f, 0.08f), 0.15f));
        Box(yard, "DockLight", new Vector3(5.6f, 3.8f, 16.5f), new Vector3(0.2f, 0.15f, 0.3f), Mat("SteelDark", new Color(0.17f, 0.16f, 0.16f), 0.3f, null, 0.4f));

        BoxTruck(yard, new Vector3(9.5f, g, 31f), -72f);
        BoxTruck(yard, new Vector3(-12f, g, 36f), 95f);

        // Palms (swaying) - dark silhouettes against the sun.
        var palms = Group(d, "Palms");
        float[][] spots =
        {
            new[] { -4f, 44f, 11f }, new[] { 3.5f, 55f, 13f }, new[] { 13f, 47f, 10f }, new[] { 18f, 66f, 14f },
            new[] { -12f, 60f, 12f }, new[] { 7f, 80f, 15f }, new[] { 27f, 42f, 11f }, new[] { -2f, 96f, 13f },
            new[] { 30f, 85f, 12f }, new[] { -22f, 48f, 10f },
        };
        foreach (var sp in spots) Palm(palms, new Vector3(sp[0], g, sp[1]), sp[2]);

        // Power poles along the road.
        var pole = Mat("PoleDark", new Color(0.2f, 0.15f, 0.13f), 0.1f);
        for (float x = -60f; x <= 80f; x += 28f)
        {
            Cyl(yard, "Pole", new Vector3(x, g + 6f, 110f), new Vector3(0.3f, 6f, 0.3f), pole);
            Box(yard, "PoleBar", new Vector3(x, g + 11.2f, 110f), new Vector3(2.6f, 0.15f, 0.15f), pole);
            Box(yard, "Wire", new Vector3(x + 14f, g + 10.9f, 110f), new Vector3(28f, 0.04f, 0.04f), pole);
        }

        // Far warehouses and hills, hazed by fog.
        var far = Mat("FarSilhouette", new Color(0.55f, 0.42f, 0.42f), 0.05f);
        var hill = Mat("Hills", new Color(0.6f, 0.43f, 0.43f), 0.05f);
        Box(yard, "FarBuilding", new Vector3(-30, g + 6, 150), new Vector3(46, 12, 20), far, 4);
        Box(yard, "FarBuilding", new Vector3(30, g + 9, 170), new Vector3(30, 18, 24), far, -6);
        Box(yard, "FarBuilding", new Vector3(70, g + 5, 140), new Vector3(36, 10, 18), far, 10);
        Box(yard, "Tank", new Vector3(5, g + 7, 190), new Vector3(10, 14, 10), far);
        for (int i = 0; i < 9; i++)
        {
            float x = -160f + i * 45f + (float)(Rand() * 20);
            float h = 40f + (float)(Rand() * 45);
            var r = Box(yard, "Ridge", new Vector3(x, g - h * 0.15f, 320f + (float)(Rand() * 60)), new Vector3(h, h, 160f), hill, (float)(Rand() * 30 - 15), 0, 45f);
            r.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        }
    }

    private static void BoxTruck(Transform p, Vector3 pos, float rotY)
    {
        var t = Group(p, "BoxTruck");
        t.position = pos;
        t.rotation = Quaternion.Euler(0, rotY, 0);
        var cream = Mat("TruckBox", new Color(0.92f, 0.88f, 0.8f), 0.3f);
        var teal = Mat("TruckCab", new Color(0.13f, 0.48f, 0.52f), 0.5f);
        var orange = Mat("ConeOrange", new Color(0.98f, 0.42f, 0.08f), 0.3f);
        var dark = Mat("SteelDark", new Color(0.17f, 0.16f, 0.16f), 0.3f, null, 0.4f);
        var tire = Mat("Tire", new Color(0.08f, 0.08f, 0.08f), 0.15f);
        var glass = Mat("TruckGlass", new Color(0.2f, 0.26f, 0.32f), 0.9f, new Color(0.9f, 0.5f, 0.25f) * 0.4f);
        Box(t, "Frame", new Vector3(0, 0.65f, 0), new Vector3(2.0f, 0.35f, 7.8f), dark);
        Box(t, "CargoBox", new Vector3(0, 2.3f, -1.0f), new Vector3(2.5f, 2.8f, 5.6f), cream);
        Box(t, "Stripe", new Vector3(0, 1.45f, -1.0f), new Vector3(2.52f, 0.28f, 5.62f), orange);
        Box(t, "Stripe2", new Vector3(0, 1.8f, -1.0f), new Vector3(2.52f, 0.08f, 5.62f), teal);
        Box(t, "RollDoor", new Vector3(0, 2.3f, -3.81f), new Vector3(2.2f, 2.5f, 0.02f), Mat("RollDoorRib", new Color(0.8f, 0.77f, 0.7f), 0.3f));
        Box(t, "Cab", new Vector3(0, 1.65f, 2.75f), new Vector3(2.3f, 1.9f, 1.9f), teal);
        Box(t, "Hood", new Vector3(0, 1.15f, 3.95f), new Vector3(2.2f, 0.9f, 0.6f), teal);
        Box(t, "Windshield", new Vector3(0, 2.1f, 3.71f), new Vector3(2.0f, 0.8f, 0.02f), glass);
        Box(t, "SideWindow", new Vector3(1.16f, 2.1f, 2.9f), new Vector3(0.02f, 0.7f, 1.0f), glass);
        Box(t, "SideWindow", new Vector3(-1.16f, 2.1f, 2.9f), new Vector3(0.02f, 0.7f, 1.0f), glass);
        Box(t, "Bumper", new Vector3(0, 0.6f, 4.3f), new Vector3(2.3f, 0.3f, 0.15f), dark);
        foreach (var z in new[] { 3.2f, -2.2f, -3.2f })
        {
            Cyl(t, "Wheel", new Vector3(1.05f, 0.5f, z), new Vector3(1.0f, 0.18f, 1.0f), tire, new Vector3(0, 0, 90));
            Cyl(t, "Wheel", new Vector3(-1.05f, 0.5f, z), new Vector3(1.0f, 0.18f, 1.0f), tire, new Vector3(0, 0, 90));
        }
    }

    private static void Palm(Transform p, Vector3 basePos, float height)
    {
        var trunkMat = Mat("PalmTrunk", new Color(0.2f, 0.13f, 0.11f), 0.05f);
        var frondMat = Mat("PalmFrond", new Color(0.14f, 0.13f, 0.09f), 0.05f);
        var palm = Group(p, "Palm");
        palm.position = basePos;
        palm.rotation = Quaternion.Euler(0, (float)(Rand() * 360), 0);
        var sway = palm.gameObject.AddComponent<TitleSway>();
        sway.amplitude = 0.7f; sway.gustAmplitude = 0.6f; sway.frequency = 0.12f; sway.seed = (float)(Rand() * 100);

        const int segs = 8;
        float lean = 6f + (float)(Rand() * 10);
        Transform cur = palm;
        float segLen = height / segs;
        for (int i = 0; i < segs; i++)
        {
            var seg = Group(cur, "TrunkSeg");
            seg.localPosition = i == 0 ? Vector3.zero : new Vector3(0, segLen, 0);
            seg.localRotation = Quaternion.Euler(lean / segs * (i < 2 ? 0.3f : 1f), 0, 0);
            float r = Mathf.Lerp(0.5f, 0.32f, i / (float)segs);
            Cyl(seg, "Trunk", new Vector3(0, segLen / 2, 0), new Vector3(r, segLen / 2 + 0.03f, r), trunkMat);
            cur = seg;
        }
        var crown = Group(cur, "Crown");
        crown.localPosition = new Vector3(0, segLen, 0);
        var cs = crown.gameObject.AddComponent<TitleSway>();
        cs.amplitude = 2.5f; cs.gustAmplitude = 2f; cs.frequency = 0.21f; cs.seed = (float)(Rand() * 100);
        Cyl(crown, "CrownBall", Vector3.zero, new Vector3(0.8f, 0.4f, 0.8f), trunkMat);
        int fronds = 9;
        for (int i = 0; i < fronds; i++)
        {
            var f = Group(crown, "Frond");
            f.localRotation = Quaternion.Euler(0, i * 360f / fronds + (float)(Rand() * 20), 0);
            var inner = Group(f, "Inner");
            inner.localRotation = Quaternion.Euler(-(10f + (float)(Rand() * 20)), 0, 0);
            float len = 2.4f + (float)(Rand() * 1.2f);
            Box(inner, "Leaf", new Vector3(0, 0, len / 2), new Vector3(0.75f, 0.05f, len), frondMat);
            var outer = Group(inner, "Outer");
            outer.localPosition = new Vector3(0, 0, len);
            outer.localRotation = Quaternion.Euler(40f + (float)(Rand() * 25), 0, 0);
            Box(outer, "LeafTip", new Vector3(0, 0, len * 0.4f), new Vector3(0.5f, 0.04f, len * 0.8f), frondMat);
        }
    }

    // ══════════════════════════════════════════════════════════════════════════════════════
    // Lighting, sky, fog, post-processing, dust, sun shafts
    // ══════════════════════════════════════════════════════════════════════════════════════

    private static Light BuildLighting(Transform d)
    {
        var lights = Group(d, "Lighting");
        var sun = new GameObject("Sun").AddComponent<Light>();
        sun.transform.SetParent(lights, false);
        sun.type = LightType.Directional;
        sun.transform.rotation = Quaternion.LookRotation(SunTravel, Vector3.up);
        sun.color = new Color(1f, 0.6f, 0.32f);
        sun.intensity = 3.6f;
        sun.shadows = LightShadows.Soft;
        sun.shadowStrength = 0.92f;
        sun.shadowBias = 0.04f;
        sun.shadowNormalBias = 0.3f;

        // Warm bounce light from the door into the room (no shadows).
        var bounce = new GameObject("DoorBounce").AddComponent<Light>();
        bounce.transform.SetParent(lights, false);
        bounce.transform.position = new Vector3(2.75f, 4.0f, 15.2f);
        bounce.transform.rotation = Quaternion.LookRotation(new Vector3(-2.75f, -3.2f, -15f));
        bounce.type = LightType.Spot;
        bounce.spotAngle = 110f;
        bounce.innerSpotAngle = 40f;
        bounce.range = 34f;
        bounce.intensity = 4.5f;
        bounce.color = new Color(1f, 0.58f, 0.32f);
        bounce.shadows = LightShadows.None;

        foreach (var p in new[] { new Vector3(-6, 7.8f, -2), new Vector3(6, 7.8f, -2), new Vector3(0, 7.8f, 8) })
        {
            var l = new GameObject("HighBayFill").AddComponent<Light>();
            l.transform.SetParent(lights, false);
            l.transform.position = p;
            l.type = LightType.Point;
            l.range = 16f;
            l.intensity = 6.0f;
            l.color = new Color(1f, 0.78f, 0.55f);
            l.shadows = LightShadows.None;
        }

        // Sky, ambient, fog.
        var skyMat = Mat("TitleSky", Color.white, 0f, null, 0f, "Skybox/Procedural");
        skyMat.SetFloat("_SunDisk", 2f);
        skyMat.SetFloat("_SunSize", 0.06f);
        skyMat.SetFloat("_SunSizeConvergence", 3.5f);
        skyMat.SetFloat("_AtmosphereThickness", 1.9f);
        skyMat.SetColor("_SkyTint", new Color(0.92f, 0.58f, 0.46f));
        skyMat.SetColor("_GroundColor", new Color(0.5f, 0.38f, 0.32f));
        skyMat.SetFloat("_Exposure", 1.0f);
        RenderSettings.skybox = skyMat;
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.9f, 0.72f, 0.64f);
        RenderSettings.ambientEquatorColor = new Color(0.74f, 0.54f, 0.44f);
        RenderSettings.ambientGroundColor = new Color(0.42f, 0.31f, 0.25f);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Exponential;
        RenderSettings.fogDensity = 0.0085f;
        RenderSettings.fogColor = new Color(0.94f, 0.66f, 0.47f);
        RenderSettings.reflectionIntensity = 0.6f;
        return sun;
    }

    private static void BuildAtmosphere(Transform d)
    {
        var atm = Group(d, "Atmosphere");

        // Post-processing volume with its own profile.
        string profilePath = Gen + "/TitleMenu_Volume.asset";
        AssetDatabase.DeleteAsset(profilePath);
        var profile = ScriptableObject.CreateInstance<VolumeProfile>();
        AssetDatabase.CreateAsset(profile, profilePath);
        T Add<T>() where T : VolumeComponent
        {
            var c = profile.Add<T>(true);
            c.name = typeof(T).Name;
            AssetDatabase.AddObjectToAsset(c, profile);
            return c;
        }
        var tone = Add<Tonemapping>(); tone.mode.Override(TonemappingMode.ACES);
        var ca = Add<ColorAdjustments>();
        ca.postExposure.Override(0.35f); ca.contrast.Override(8f); ca.saturation.Override(4f); ca.colorFilter.Override(new Color(1f, 0.96f, 0.9f));
        var wb = Add<WhiteBalance>(); wb.temperature.Override(14f); wb.tint.Override(2f);
        var st = Add<SplitToning>();
        st.shadows.Override(new Color(0.35f, 0.5f, 0.58f)); st.highlights.Override(new Color(1f, 0.72f, 0.45f)); st.balance.Override(-15f);
        var bloom = Add<Bloom>();
        bloom.threshold.Override(1.0f); bloom.intensity.Override(0.55f); bloom.scatter.Override(0.72f); bloom.tint.Override(new Color(1f, 0.82f, 0.66f));
        var vig = Add<Vignette>(); vig.intensity.Override(0.3f); vig.smoothness.Override(0.5f); vig.color.Override(new Color(0.14f, 0.06f, 0.02f));
        var dof = Add<DepthOfField>();
        dof.mode.Override(DepthOfFieldMode.Bokeh); dof.focusDistance.Override(18f); dof.focalLength.Override(42f); dof.aperture.Override(4.5f); dof.bladeCount.Override(6);
        var grain = Add<FilmGrain>(); grain.type.Override(FilmGrainLookup.Thin1); grain.intensity.Override(0.18f);
        EditorUtility.SetDirty(profile);

        var volGo = new GameObject("TitlePostVolume");
        volGo.transform.SetParent(atm, false);
        var vol = volGo.AddComponent<Volume>();
        vol.isGlobal = true;
        vol.priority = 50f;
        vol.sharedProfile = profile;

        // Generated textures: soft dot (dust) and the shaft fade.
        var dot = SaveTexture("SoftDot", 64, 64, (u, v) =>
        {
            float r = Vector2.Distance(new Vector2(u, v), new Vector2(0.5f, 0.5f)) * 2f;
            float a = Mathf.Clamp01(1f - r); a *= a;
            return new Color(1, 1, 1, a);
        });
        var shaftTex = SaveTexture("ShaftFade", 64, 128, (u, v) =>
        {
            float edge = Mathf.Pow(Mathf.Sin(Mathf.PI * u), 2.2f);
            float along = Mathf.Lerp(0.0f, 1f, Mathf.Pow(v, 1.4f)) * Mathf.SmoothStep(1f, 0.85f, v) + 0.02f;   // v=1 at the door
            return new Color(1, 1, 1, Mathf.Clamp01(edge * along));
        });

        // Dust motes drifting in the light.
        var dustMat = AdditiveMat("Dust", dot, new Color(1f, 0.86f, 0.62f, 0.9f));
        var dust = new GameObject("DustMotes");
        dust.transform.SetParent(atm, false);
        dust.transform.position = new Vector3(1.5f, 2.6f, 7.5f);
        var ps = dust.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = true; main.prewarm = true; main.playOnAwake = true;
        main.duration = 10f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(10f, 18f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.01f, 0.06f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.018f, 0.05f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.9f, 0.7f, 0.85f), new Color(1f, 0.75f, 0.5f, 0.5f));
        main.maxParticles = 900;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.useUnscaledTime = true;
        var em = ps.emission; em.rateOverTime = 55f;
        var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Box; shape.scale = new Vector3(9f, 5f, 18f);
        var noise = ps.noise; noise.enabled = true; noise.strength = 0.12f; noise.frequency = 0.22f; noise.scrollSpeed = 0.08f;
        var col = ps.colorOverLifetime; col.enabled = true;
        var grad = new Gradient();
        grad.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                     new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, 0.2f), new GradientAlphaKey(1, 0.75f), new GradientAlphaKey(0, 1) });
        col.color = grad;
        var pr = dust.GetComponent<ParticleSystemRenderer>();
        pr.sharedMaterial = dustMat;
        pr.renderMode = ParticleSystemRenderMode.Billboard;
        pr.shadowCastingMode = ShadowCastingMode.Off;
        pr.receiveShadows = false;

        // Sun shafts through the dock door.
        var shaftMat = AdditiveMat("SunShaft", shaftTex, new Color(1f, 0.7f, 0.42f, 0.08f));
        var shafts = Group(atm, "SunShafts");
        var rng = new System.Random(4);
        for (int i = 0; i < 11; i++)
        {
            float x = 0.75f + (float)rng.NextDouble() * 4.0f;
            float y = 0.6f + (float)rng.NextDouble() * 4.2f;
            var origin = new Vector3(x, y, 16.2f);
            float toFloor = y / -SunTravel.y;
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.DestroyImmediate(q.GetComponent<Collider>());
            q.name = "Shaft";
            q.transform.SetParent(shafts, false);
            var mr = q.GetComponent<MeshRenderer>();
            mr.sharedMaterial = shaftMat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            var sh = q.AddComponent<TitleSunShaft>();
            sh.origin = origin;
            sh.direction = SunTravel;
            sh.length = Mathf.Min(toFloor, 26f);
            sh.width = 0.5f + (float)rng.NextDouble() * 1.4f;
            sh.color = new Color(1f, 0.7f, 0.42f, 0.05f + (float)rng.NextDouble() * 0.07f);
            sh.seed = (float)rng.NextDouble() * 50f;
            // Place it once so the scene view shows it before Play.
            Vector3 mid = origin + SunTravel * (sh.length * 0.5f);
            q.transform.SetPositionAndRotation(mid, Quaternion.LookRotation(Vector3.forward, -SunTravel));
            q.transform.localScale = new Vector3(sh.width, sh.length, 1);
        }
        // A glow plane in the door opening.
        var glowTex = SaveTexture("DoorGlow", 64, 64, (u, v) =>
        {
            float a = Mathf.Pow(Mathf.Sin(Mathf.PI * u), 1.5f) * Mathf.Pow(Mathf.Sin(Mathf.PI * v), 1.5f);
            return new Color(1, 1, 1, a);
        });
        var glow = GameObject.CreatePrimitive(PrimitiveType.Quad);
        Object.DestroyImmediate(glow.GetComponent<Collider>());
        glow.name = "DoorGlow";
        glow.transform.SetParent(atm, false);
        glow.transform.position = new Vector3(2.75f, 2.5f, 15.9f);
        glow.transform.localScale = new Vector3(6.5f, 6f, 1f);
        var gm = glow.GetComponent<MeshRenderer>();
        gm.sharedMaterial = AdditiveMat("DoorGlow", glowTex, new Color(1f, 0.6f, 0.3f, 0.12f));
        gm.shadowCastingMode = ShadowCastingMode.Off;
    }

    private static Material AdditiveMat(string name, Texture2D tex, Color color)
    {
        var m = Mat(name, color, 0f, null, 0f, "Universal Render Pipeline/Particles/Unlit");
        m.SetTexture("_BaseMap", tex);
        m.SetColor("_BaseColor", color);
        m.SetFloat("_Surface", 1f);
        m.SetFloat("_Blend", 2f);   // additive
        m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)BlendMode.One);
        m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
        m.SetFloat("_DstBlendAlpha", (float)BlendMode.One);
        m.SetFloat("_ZWrite", 0f);
        m.SetFloat("_Cull", 0f);
        m.SetOverrideTag("RenderType", "Transparent");
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.renderQueue = (int)RenderQueue.Transparent;
        EditorUtility.SetDirty(m);
        return m;
    }

    private static Texture2D SaveTexture(string name, int w, int h, System.Func<float, float, Color> f)
    {
        string path = $"{_texDir}/{name}.png";
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
            tex.SetPixel(x, y, f(x / (float)(w - 1), y / (float)(h - 1)));
        tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        var imp = (TextureImporter)AssetImporter.GetAtPath(path);
        imp.alphaIsTransparency = true;
        imp.wrapMode = TextureWrapMode.Clamp;
        imp.mipmapEnabled = false;
        imp.textureCompression = TextureImporterCompression.Uncompressed;
        imp.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    /// <summary>The game's preset pipelines in GraphicsPresetManager.Preset order (Ultra, Good, Toaster).</summary>
    public static RenderPipelineAsset[] GamePresetPipelines()
    {
        var names = new[] { "Ultra_URP", "Good_URP", "Toaster_URP" };
        var list = new RenderPipelineAsset[names.Length];
        for (int i = 0; i < names.Length; i++)
            foreach (var guid in AssetDatabase.FindAssets(names[i] + " t:UniversalRenderPipelineAsset"))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (System.IO.Path.GetFileNameWithoutExtension(path) != names[i]) continue;
                list[i] = AssetDatabase.LoadAssetAtPath<RenderPipelineAsset>(path);
                break;
            }
        return list;
    }

    /// <summary>A copy of the Ultra pipeline + renderer for the title scene, without the game's cavity outline and full-screen passes.</summary>
    private static UniversalRenderPipelineAsset BuildPipeline()
    {
        string urpPath = Gen + "/TitleMenu_URP.asset", rendPath = Gen + "/TitleMenu_Renderer.asset";
        string srcUrp = null;
        foreach (var guid in AssetDatabase.FindAssets("Ultra_URP t:UniversalRenderPipelineAsset")) { srcUrp = AssetDatabase.GUIDToAssetPath(guid); break; }
        if (srcUrp == null) { Debug.LogWarning("[TitleMenu] Ultra_URP not found - the title scene keeps the current pipeline."); return null; }
        var src = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(srcUrp);
        var so = new SerializedObject(src);
        var srcRend = so.FindProperty("m_RendererDataList").GetArrayElementAtIndex(0).objectReferenceValue;
        if (srcRend == null) return null;

        AssetDatabase.DeleteAsset(urpPath);
        AssetDatabase.DeleteAsset(rendPath);
        AssetDatabase.CopyAsset(srcUrp, urpPath);
        AssetDatabase.CopyAsset(AssetDatabase.GetAssetPath(srcRend), rendPath);
        var rend = AssetDatabase.LoadAssetAtPath<ScriptableRendererData>(rendPath);

        // Drop every feature except SSAO (soft contact shadows suit the flat geometry).
        var rso = new SerializedObject(rend);
        var feats = rso.FindProperty("m_RendererFeatures");
        var map = rso.FindProperty("m_RendererFeatureMap");
        var doomed = new List<Object>();
        for (int i = feats.arraySize - 1; i >= 0; i--)
        {
            var f = feats.GetArrayElementAtIndex(i).objectReferenceValue;
            if (f != null && f.GetType().Name == "ScreenSpaceAmbientOcclusion") continue;
            if (f != null) doomed.Add(f);
            feats.GetArrayElementAtIndex(i).objectReferenceValue = null;
            feats.DeleteArrayElementAtIndex(i);
            if (i < map.arraySize) map.DeleteArrayElementAtIndex(i);
        }
        rso.ApplyModifiedPropertiesWithoutUndo();
        foreach (var f in doomed) Object.DestroyImmediate(f, true);
        SoftenSsao(rend);
        EditorUtility.SetDirty(rend);

        var urp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(urpPath);
        var uso = new SerializedObject(urp);
        var listProp = uso.FindProperty("m_RendererDataList");
        listProp.arraySize = 1;
        listProp.GetArrayElementAtIndex(0).objectReferenceValue = rend;
        uso.FindProperty("m_DefaultRendererIndex").intValue = 0;
        // GPU Resident Drawer OFF: with it on, swapping from this pipeline to the game's while Main loads crashed Unity
        // (native crash in GPUResidentDrawer.PostPostLateUpdate, 2026-12-07). The game presets have it off too.
        var grd = uso.FindProperty("m_GPUResidentDrawerMode");
        if (grd != null) grd.intValue = 0;
        uso.FindProperty("m_SupportsLightCookies").boolValue = true;      // the mirror balls of the awards show
        uso.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(urp);
        AssetDatabase.SaveAssets();
        return urp;
    }

    /// <summary>
    /// The game's SSAO (applied after opaque, full strength, blue noise) draws black halos round the desk props at the
    /// close Settings shot. Here it is lit-aware, gentler and smoother.
    /// </summary>
    public static void SoftenSsao(ScriptableRendererData rend)
    {
        if (rend == null) return;
        foreach (var f in rend.rendererFeatures)
        {
            if (f == null || f.GetType().Name != "ScreenSpaceAmbientOcclusion") continue;
            var so = new SerializedObject(f);
            void Set(string n, System.Action<SerializedProperty> a) { var p = so.FindProperty("m_Settings." + n); if (p != null) a(p); }
            Set("AfterOpaque", p => p.boolValue = false);
            Set("AOMethod", p => p.enumValueIndex = 1);          // interleaved gradient: no blue-noise speckle
            Set("Intensity", p => p.floatValue = 0.55f);
            Set("Radius", p => p.floatValue = 0.22f);
            Set("DirectLightingStrength", p => p.floatValue = 0.1f);
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(f);
        }
    }

    // ══════════════════════════════════════════════════════════════════════════════════════
    // Camera rig + focal points
    // ══════════════════════════════════════════════════════════════════════════════════════

    private static TitleCameraController BuildCamera()
    {
        var go = new GameObject("TitleCamera");
        go.tag = "MainCamera";
        var cam = go.AddComponent<Camera>();
        cam.fieldOfView = 42f;
        cam.nearClipPlane = 0.08f;
        cam.farClipPlane = 900f;
        cam.clearFlags = CameraClearFlags.Skybox;
        var data = go.AddComponent<UniversalAdditionalCameraData>();
        data.renderPostProcessing = true;
        data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
        data.antialiasingQuality = AntialiasingQuality.High;
        go.AddComponent<AudioListener>();
        var rig = go.AddComponent<TitleCameraController>();
        var vol = GameObject.Find("TitlePostVolume");
        if (vol != null) rig.postVolume = vol.GetComponent<Volume>();

        var focals = new GameObject("CameraFocals").transform;
        // yaw offset turns the camera left so the subject sits in the right two thirds of the frame.
        Focal(rig, focals, "home", new Vector3(-3.6f, 2.15f, -6.2f), new Vector3(3.2f, 2.3f, 14f), -13f, 44f);
        Focal(rig, focals, "continue", new Vector3(-2.4f, 1.9f, -2.5f), new Vector3(3.6f, 2.0f, 14f), -13f, 42f);
        Focal(rig, focals, "dock", new Vector3(0.6f, 1.75f, 7.2f), new Vector3(6.5f, 0.6f, 32f), -12f, 46f);
        Focal(rig, focals, "racks", new Vector3(-8.0f, 2.9f, -8.6f), new Vector3(-8.0f, 2.4f, 12f), -15f, 48f);
        Focal(rig, focals, "forklift", new Vector3(2.0f, 2.3f, 1.4f), new Vector3(5.4f, 1.2f, 5.6f), -14f, 40f);
        Focal(rig, focals, "clipboard", ClipboardPos + new Vector3(-0.95f, 0.8f, -0.75f), ClipboardPos + new Vector3(0.05f, 0, 0.05f), -12f, 38f);
        Focal(rig, focals, "timeclock", new Vector3(8.4f, 1.75f, -8.4f), TimeClockPos + new Vector3(0, 0.05f, 0.4f), -13f, 40f);
        rig.startFocal = "home";
        var home = focals.Find("home");
        go.transform.SetPositionAndRotation(home.position, home.rotation);
        return rig;
    }

    private static void Focal(TitleCameraController rig, Transform parent, string id, Vector3 pos, Vector3 target, float yawOffset, float fov)
    {
        var t = new GameObject(id).transform;
        t.SetParent(parent, false);
        t.position = pos;
        t.rotation = Quaternion.AngleAxis(yawOffset, Vector3.up) * Quaternion.LookRotation(target - pos, Vector3.up);
        rig.focals.Add(new TitleCameraController.Focal { id = id, anchor = t, fov = fov, focusDistance = Vector3.Distance(pos, target) });
    }

    // ══════════════════════════════════════════════════════════════════════════════════════
    // UI
    // ══════════════════════════════════════════════════════════════════════════════════════

    private static void BuildUi(TitleCameraController rig)
    {
        string psPath = Gen + "/TitleMenuPanelSettings.asset";
        var ps = AssetDatabase.LoadAssetAtPath<PanelSettings>(psPath);
        if (ps == null)
        {
            var basePs = AssetDatabase.LoadAssetAtPath<PanelSettings>(BasePanelSettings);
            ps = basePs != null ? Object.Instantiate(basePs) : ScriptableObject.CreateInstance<PanelSettings>();
            AssetDatabase.CreateAsset(ps, psPath);
        }
        ps.scaleMode = PanelScaleMode.ScaleWithScreenSize;
        ps.referenceResolution = new Vector2Int(1920, 1080);
        ps.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
        ps.match = 0.5f;
        ps.sortingOrder = 0;
        EditorUtility.SetDirty(ps);

        var go = new GameObject("TitleMenuUI");
        var doc = go.AddComponent<UIDocument>();
        doc.panelSettings = ps;
        doc.visualTreeAsset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(UiDir + "/TitleMenu.uxml");
        var ctrl = go.AddComponent<TitleMenuController>();
        ctrl.cameraRig = rig;
        ctrl.gameSceneName = "Main";

        // Dock radio: the old menu's theme first, then the station's lo-fi rotation.
        var tracks = new List<AudioClip>();
        var titles = new List<string>();
        foreach (var (file, title) in RadioPlaylist)
        {
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(MusicDir + "/" + file);
            if (clip == null) { Debug.LogWarning($"[TitleMenu] Radio track not found: {file}"); continue; }
            tracks.Add(clip);
            titles.Add(title);
        }
        ctrl.radioTracks = tracks.ToArray();
        ctrl.radioTitles = titles.ToArray();
        BuildTheme();
    }

    private const string MusicDir = "Assets/_Project/Audio/BackgroundMusic";
    private static readonly (string file, string title)[] RadioPlaylist =
    {
        ("MainMenuCartoonMusic.mp3", "Company Theme  ·  The House Band"),
        ("nengjemping-lofi-music-background-hits-352712.mp3", "Loading Dock Lo-Fi"),
        ("coma-media-beautiful-relaxing-commerce-backgrounds_unity-93760.mp3", "Golden Hour Commerce"),
        ("coma-media-light-upbeat_silent-bloom-12790.mp3", "Forklift Sunrise"),
        ("coma-media-fresh-background-minimal_sonic-mirage-93762.mp3", "Overtime Minimal"),
        ("the_mountain-work-comedy-130041.mp3", "Shift Change Shuffle"),
        ("HappyTravellingMusic.mp3", "Outbound on the 710"),
    };

    private const string ThemeDir = Root + "/Resources";
    private const string FontDir = "Assets/_Project/Fonts/Plugins_Fonts/Fredoka,Grandstander,Winky_Rough,Work_Sans/Work_Sans/static";

    /// <summary>Resources/TitleMenuTheme: the fonts and words the loading screen needs between scenes.</summary>
    private static void BuildTheme()
    {
        EnsureFolder(ThemeDir);
        string path = ThemeDir + "/" + TitleMenuTheme.ResourcePath + ".asset";
        var theme = AssetDatabase.LoadAssetAtPath<TitleMenuTheme>(path);
        if (theme == null)
        {
            theme = ScriptableObject.CreateInstance<TitleMenuTheme>();
            AssetDatabase.CreateAsset(theme, path);
        }
        theme.black = AssetDatabase.LoadAssetAtPath<Font>(FontDir + "/WorkSans-Black.ttf");
        theme.extraBold = AssetDatabase.LoadAssetAtPath<Font>(FontDir + "/WorkSans-ExtraBold.ttf");
        theme.bold = AssetDatabase.LoadAssetAtPath<Font>(FontDir + "/WorkSans-Bold.ttf");
        theme.medium = AssetDatabase.LoadAssetAtPath<Font>(FontDir + "/WorkSans-Medium.ttf");
        if (theme.black == null) Debug.LogWarning("[TitleMenu] Work Sans fonts not found - the loading screen falls back to Lilita One.");
        EditorUtility.SetDirty(theme);
        AssetDatabase.SaveAssets();
    }

    // ══════════════════════════════════════════════════════════════════════════════════════
    // Helpers
    // ══════════════════════════════════════════════════════════════════════════════════════

    private static double Rand() => _rng.NextDouble();

    private static Transform Group(Transform parent, string name)
    {
        var t = new GameObject(name).transform;
        t.SetParent(parent, false);
        return t;
    }

    private static GameObject Box(Transform parent, string name, Vector3 pos, Vector3 size, Material m,
                                  float rotY = 0f, float rotX = 0f, float rotZ = 0f)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localRotation = Quaternion.Euler(rotX, rotY, rotZ);
        go.transform.localScale = size;
        go.GetComponent<MeshRenderer>().sharedMaterial = m;
        return go;
    }

    private static GameObject Cyl(Transform parent, string name, Vector3 pos, Vector3 scale, Material m, Vector3 euler = default)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        go.name = name;
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localRotation = Quaternion.Euler(euler);
        go.transform.localScale = scale;
        go.GetComponent<MeshRenderer>().sharedMaterial = m;
        return go;
    }

    /// <summary>Creates or updates a material asset (URP Lit unless another shader is named). Same name = same asset.</summary>
    private static Material Mat(string name, Color c, float smooth, Color? emission = null, float metallic = 0f, string shader = "Universal Render Pipeline/Lit")
    {
        if (Mats.TryGetValue(name, out var cached)) return cached;
        string path = $"{_matDir}/{name}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        var sh = Shader.Find(shader);
        if (m == null)
        {
            m = new Material(sh);
            AssetDatabase.CreateAsset(m, path);
        }
        else if (m.shader != sh) m.shader = sh;
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
        if (emission.HasValue && m.HasProperty("_EmissionColor"))
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", emission.Value);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;   // with None, URP switches the glow off when the material is saved
        }
        m.enableInstancing = true;
        EditorUtility.SetDirty(m);
        Mats[name] = m;
        return m;
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }

    private static void AddToBuildSettings(string path)
    {
        // The title screen is the boot scene (index 0). The old MainMenu scene stays on disk but out of the build:
        // nothing loads it any more (every "back to menu" goes through TitleMenuScene.Load).
        var list = new List<EditorBuildSettingsScene>();
        list.Add(new EditorBuildSettingsScene(path, true));
        foreach (var s in EditorBuildSettings.scenes)
        {
            if (s.path == path) continue;
            bool oldMenu = s.path.EndsWith("/MainMenu.unity");
            list.Add(new EditorBuildSettingsScene(s.path, oldMenu ? false : s.enabled));
        }
        EditorBuildSettings.scenes = list.ToArray();
    }
}
