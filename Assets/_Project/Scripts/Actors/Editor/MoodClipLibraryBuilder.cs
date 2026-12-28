using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Tools > Employees > Rebuild Mood Clip Library (2026-12-15). Imports every FBX under the mood clip folders as Humanoid (avatar copied from
/// the male body, root locked so clips play in place, loop off for one-shot reactions), then sorts the clips into
/// Assets/_Project/Resources/MoodClipLibrary.asset by NAME. To use a new clip: drop it in one of the folders, add its name to a list below,
/// run the menu.
/// </summary>
public static class MoodClipLibraryBuilder
{
    private const string AssetPath = "Assets/_Project/Resources/MoodClipLibrary.asset";
    private const string BodyFbx = "Assets/_Project/__Avatar_System2.0/Male/2. FBX/Male_Regular_Body.fbx";
    private static readonly string[] Folders =
    {
        "Assets/_Project/Animations/Anims/Awake", "Assets/_Project/Animations/Anims/Breakroom", "Assets/_Project/Animations/Anims/Fighting",
        "Assets/_Project/Animations/Anims/Happy", "Assets/_Project/Animations/Anims/Injured", "Assets/_Project/Animations/Anims/Sad",
        "Assets/_Project/Animations/Anims/Tired",
    };
    // An older Mixamo import that already works (Humanoid), added to the break room.
    private const string SmokingFbx = "Assets/_Project/Animations/Anims/MaximoImports/WorkerNew@Smoking.fbx";

    private static readonly Dictionary<string, MoodClipKind[]> Sort = new Dictionary<string, MoodClipKind[]>
    {
        // Happy
        { "Bboy Hip Hop Move", new[] { MoodClipKind.Happy } },
        { "Hip Hop Dancing", new[] { MoodClipKind.Happy } },
        { "Robot Hip Hop Dance", new[] { MoodClipKind.Happy } },
        { "Shuffling", new[] { MoodClipKind.Happy } },
        { "Silly Dancing", new[] { MoodClipKind.Happy } },
        { "Laughing", new[] { MoodClipKind.Happy, MoodClipKind.Chill } },
        { "Cheering", new[] { MoodClipKind.Celebrate, MoodClipKind.Happy } },
        { "Clapping", new[] { MoodClipKind.Celebrate } },
        // Angry / sad
        { "Angry", new[] { MoodClipKind.Angry } },
        { "Banging Fist", new[] { MoodClipKind.Angry } },
        { "Yelling", new[] { MoodClipKind.Angry } },
        { "Standing Arguing", new[] { MoodClipKind.Angry } },
        { "Taunt", new[] { MoodClipKind.Angry } },
        { "Waving", new[] { MoodClipKind.Fight } },   // the gate guard's wave (by name, GuardController); never random moods
        { "Insult", new[] { MoodClipKind.Fight } },   // the rude gesture: only the fired-worker gate scene plays it (by name), never random moods
        { "Defeat", new[] { MoodClipKind.Sad } },
        { "Defeated", new[] { MoodClipKind.Sad } },
        { "Praying", new[] { MoodClipKind.Sad } },
        { "Surprised", new[] { MoodClipKind.Sad } },
        // Tired
        { "Dizzy Idle", new[] { MoodClipKind.Tired } },
        { "Shoulder Rubbing", new[] { MoodClipKind.Tired } },
        { "Arm Stretching", new[] { MoodClipKind.Tired, MoodClipKind.Chill } },
        { "Sleeping Idle", new[] { MoodClipKind.Nap } },
        { "Laying Idle", new[] { MoodClipKind.Nap } },
        { "Laying Breathless", new[] { MoodClipKind.Nap, MoodClipKind.Hurt } },
        // Break room / killing time
        { "Talking", new[] { MoodClipKind.Chill } },
        { "Talking At Watercooler", new[] { MoodClipKind.Chill } },
        { "Listening To Music", new[] { MoodClipKind.Chill } },
        { "Standing", new[] { MoodClipKind.Chill } },
        { "Smoking", new[] { MoodClipKind.Chill } },
        { "Burpee", new[] { MoodClipKind.Exercise } },
        { "Situps", new[] { MoodClipKind.Exercise } },
        { "Running", new[] { MoodClipKind.Exercise } },
        { "Seated Idle", new[] { MoodClipKind.Seated } },
        { "Sitting", new[] { MoodClipKind.Seated } },
        { "Sitting Talking", new[] { MoodClipKind.Seated } },
        { "Sitting Clap", new[] { MoodClipKind.Seated } },
        { "Sitting Laughing", new[] { MoodClipKind.Seated } },
        { "Entering Code", new[] { MoodClipKind.Office, MoodClipKind.PunchIn } },
        { "Searching Files High", new[] { MoodClipKind.Office } },
        // Fights
        { "Action Idle To Fight Idle", new[] { MoodClipKind.Fight } },
        { "Bouncing Fight Idle", new[] { MoodClipKind.Fight } },
        { "Boxing", new[] { MoodClipKind.Fight } },
        { "Fist Fight A", new[] { MoodClipKind.Fight } },
        { "Zombie Punching", new[] { MoodClipKind.Fight } },
        { "Dodging Right", new[] { MoodClipKind.Fight } },
        { "Short Left Side Step", new[] { MoodClipKind.Fight } },
        { "Kick To The Groin", new[] { MoodClipKind.Fight } },
        { "Big Side Hit", new[] { MoodClipKind.Hurt } },
        { "Receiving An Uppercut", new[] { MoodClipKind.Hurt } },
        { "Shoved Reaction With Spin", new[] { MoodClipKind.Hurt } },
        // Hurt
        { "Dying", new[] { MoodClipKind.Hurt } },
        { "Fall Flat", new[] { MoodClipKind.Hurt } },
        { "Tripping", new[] { MoodClipKind.Hurt } },
        { "Injured Walk", new[] { MoodClipKind.Hurt } },
        { "Injured Run", new[] { MoodClipKind.Hurt } },
        { "Drunk Walk", new[] { MoodClipKind.Hurt } },
        { "Zombie Crawl", new[] { MoodClipKind.Hurt } },
        { "Zombie Stumbling", new[] { MoodClipKind.Hurt } },
        { "Fallen Idle", new[] { MoodClipKind.Hurt } },
        { "Death From Back Headshot", new[] { MoodClipKind.Hurt } },
        { "Sad Walk", new[] { MoodClipKind.Hurt } },
    };

    // Clips that stay on one spot keep the hips' sway IN the pose, so the feet stay planted (2026-12-27, measured foot by foot: the feet
    // slide less with it). Never a clip that travels or turns (walks, falls, Running): that is the "moonwalking" below.
    private static readonly HashSet<string> KeepSway = new HashSet<string>
    {
        "Angry", "Bouncing Fight Idle", "Cheering", "Defeat", "Defeated", "Dizzy Idle", "Entering Code", "Hip Hop Dancing", "Laughing",
        "Listening To Music", "Silly Dancing", "Standing Arguing", "Surprised", "Talking", "Talking At Watercooler", "Waving", "Yelling",
    };

    // Played once, not looped.
    private static readonly HashSet<string> OneShot = new HashSet<string>
    {
        "Big Side Hit", "Dodging Right", "Kick To The Groin", "Receiving An Uppercut", "Short Left Side Step", "Shoved Reaction With Spin",
        "Defeated", "Dying", "Fall Flat", "Tripping", "Surprised", "Defeat", "Death From Back Headshot", "Action Idle To Fight Idle", "Taunt", "Insult",
    };

    [MenuItem("Tools/Employees/Rebuild Mood Clip Library")]
    public static void Rebuild() => Debug.Log(RebuildReport());

    /// <summary>Same as the menu, returns the report (handy from scripts).</summary>
    public static string RebuildReport()
    {
        Avatar avatar = null;
        foreach (var o in AssetDatabase.LoadAllAssetsAtPath(BodyFbx)) if (o is Avatar a) avatar = a;
        if (avatar == null) return "[MoodClipLibrary] No avatar on " + BodyFbx;

        var lib = AssetDatabase.LoadAssetAtPath<MoodClipLibrary>(AssetPath);
        if (lib == null)
        {
            lib = ScriptableObject.CreateInstance<MoodClipLibrary>();
            AssetDatabase.CreateAsset(lib, AssetPath);
        }
        lib.entries.Clear();

        var paths = new List<string>();
        foreach (var g in AssetDatabase.FindAssets("t:Model", Folders)) paths.Add(AssetDatabase.GUIDToAssetPath(g));
        paths.Add(SmokingFbx);

        var unsorted = new List<string>();
        int clips = 0;
        foreach (var p in paths)
        {
            string name = ClipName(p);
            if (p != SmokingFbx) Import(p, name, avatar);
            AnimationClip clip = null;
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath(p))
                if (o is AnimationClip c && !c.name.StartsWith("__preview")) { clip = c; break; }
            if (clip == null) { unsorted.Add(name + " (no clip)"); continue; }
            if (!Sort.TryGetValue(name.Replace(" (1)", ""), out var kinds)) { unsorted.Add(name); continue; }
            // Mr Savage's full smoking routine (Breakroom/…@Smoking, pack out + lighter + drags) is the break's light-up clip.
            if (name == "Smoking" && p.Contains("/Breakroom/")) kinds = new[] { MoodClipKind.LightUp, MoodClipKind.Chill };
            foreach (var k in kinds) lib.entries.Add(new MoodClipLibrary.Entry { kind = k, clip = clip });
            clips++;
        }
        EditorUtility.SetDirty(lib);
        AssetDatabase.SaveAssets();
        return $"[MoodClipLibrary] {clips} clip(s) sorted into {lib.entries.Count} entries." + (unsorted.Count > 0 ? " Not sorted: " + string.Join(", ", unsorted) : "");
    }

    private static string ClipName(string path)
    {
        string name = System.IO.Path.GetFileNameWithoutExtension(path);
        int at = name.IndexOf('@');
        return at >= 0 ? name.Substring(at + 1) : name;
    }

    private static void Import(string path, string name, Avatar avatar)
    {
        var mi = AssetImporter.GetAtPath(path) as ModelImporter;
        if (mi == null) return;
        bool loop = !OneShot.Contains(name.Replace(" (1)", ""));
        bool sway = KeepSway.Contains(name.Replace(" (1)", ""));
        bool changed = mi.animationType != ModelImporterAnimationType.Human || mi.avatarSetup != ModelImporterAvatarSetup.CopyFromOther || mi.sourceAvatar != avatar;
        mi.animationType = ModelImporterAnimationType.Human;
        mi.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
        mi.sourceAvatar = avatar;
        mi.importAnimation = true;
        mi.materialImportMode = ModelImporterMaterialImportMode.None;
        var clips = mi.clipAnimations.Length > 0 ? mi.clipAnimations : mi.defaultClipAnimations;
        foreach (var c in clips)
        {
            // Turning and sideways travel are NOT baked into the pose (Mr Savage, 2026-12-15: smokers "moonwalked"): they go to root
            // motion, which the avatar Animator never applies (applyRootMotion off), so a clip plays on the spot, facing where the
            // worker faces. Height stays baked so sitting / lying clips keep their level.
            if (c.name != name || c.loopTime != loop || c.lockRootRotation || c.lockRootPositionXZ != sway) changed = true;
            c.name = name; c.loopTime = loop;
            c.lockRootRotation = false; c.lockRootHeightY = true; c.lockRootPositionXZ = sway;
            c.keepOriginalOrientation = true; c.keepOriginalPositionY = true; c.keepOriginalPositionXZ = true;
        }
        mi.clipAnimations = clips;
        if (changed) mi.SaveAndReimport();
    }
}
