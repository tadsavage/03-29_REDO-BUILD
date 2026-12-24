using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>What a clip is for. Picked by mood / situation in <see cref="EmployeeBodyLanguage"/> and <see cref="CrewReactions"/>.</summary>
public enum MoodClipKind
{
    Happy,          // dancing, laughing: a happy worker standing around
    Celebrate,      // cheering, clapping: the crew reacting to good news (an order shipped on time)
    Angry,          // yelling, banging a fist, arguing, taunting
    Sad,            // defeat, praying
    Tired,          // dizzy, rubbing a shoulder, stretching
    Chill,          // break room, standing: talking, water cooler, music, smoking
    Exercise,       // burpees, sit-ups: fresh people killing time
    Nap,            // lying down / sleeping: exhausted people killing time
    Seated,         // seated idle, talking, clapping, laughing (not used yet: the break-room chairs are posed by BreakActivity)
    Office,         // entering a code, searching files
    Fight,          // for the fights phase (not used yet)
    Hurt,           // for accidents / injuries (not used yet)
    LightUp,        // the full smoking routine (pack out, light, drags): start of a smoker's break
    PunchIn,        // keying a code into the time clock (TimeClock)
}

/// <summary>
/// The Mixamo clips Mr Savage downloaded (2026-12-15, `Assets/_Project/Animations/Anims/{Awake,Breakroom,Fighting,Happy,Injured,Sad,Tired}`),
/// sorted by what they are for. Lives in Resources so a build can load it. Rebuild with Tools > Employees > Rebuild Mood Clip Library after
/// adding clips: the sorting is by clip NAME (see the builder), so a new clip with an unknown name lands in no list until it is added there.
/// All clips are imported as Humanoid with the male body's avatar, so they play on men and women.
/// </summary>
[CreateAssetMenu(menuName = "Game/Mood Clip Library")]
public class MoodClipLibrary : ScriptableObject
{
    [Serializable]
    public class Entry
    {
        public MoodClipKind kind;
        public AnimationClip clip;
    }

    public List<Entry> entries = new List<Entry>();

    private static MoodClipLibrary s_instance;
    private static bool s_looked;

    public static MoodClipLibrary Instance
    {
        get
        {
            if (!s_looked || s_instance == null) { s_instance = Resources.Load<MoodClipLibrary>("MoodClipLibrary"); s_looked = true; }
            return s_instance;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { s_instance = null; s_looked = false; }

    /// <summary>A random clip of this kind, or null if the library has none.</summary>
    public static AnimationClip Pick(MoodClipKind kind)
    {
        var lib = Instance;
        if (lib == null) return null;
        int count = 0;
        foreach (var e in lib.entries) if (e != null && e.kind == kind && e.clip != null) count++;
        if (count == 0) return null;
        int pick = UnityEngine.Random.Range(0, count);
        foreach (var e in lib.entries)
            if (e != null && e.kind == kind && e.clip != null && pick-- == 0) return e.clip;
        return null;
    }

    /// <summary>The clip with exactly this name ("Talking", not "Sitting Talking"), or null.</summary>
    public static AnimationClip Exact(string name)
    {
        var lib = Instance;
        if (lib != null) foreach (var e in lib.entries) if (e != null && e.clip != null && e.clip.name == name) return e.clip;
        return null;
    }

    /// <summary>The clip whose name contains <paramref name="part"/>, or null.</summary>
    public static AnimationClip Named(string part)
    {
        var lib = Instance;
        if (lib == null) return null;
        foreach (var e in lib.entries)
            if (e != null && e.clip != null && e.clip.name.IndexOf(part, System.StringComparison.OrdinalIgnoreCase) >= 0) return e.clip;
        return null;
    }

    public static bool Has(MoodClipKind kind)
    {
        var lib = Instance;
        if (lib == null) return false;
        foreach (var e in lib.entries) if (e != null && e.kind == kind && e.clip != null) return true;
        return false;
    }
}
