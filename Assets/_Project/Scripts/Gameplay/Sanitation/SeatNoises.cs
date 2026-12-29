using System.Collections.Generic;

/// <summary>What is heard from the toilets. Fart Noises by Mr Savage: his own recordings, cut by Audio/Tools/fart_audio.py. (Mr Savage, 2026-12-28: "varying lengths and volume, some long, some short, a couple toots").
/// Plays whatever clips are in Resources/Bathrooms/Farts, any number: only their length counts, except that names starting with "Boss" have a voice in them and are not for the crew. Pure, tested.</summary>
public static class SeatNoises
{
    public const string Folder = "Bathrooms/Farts";
    public const float First = 0.7f;                         // seconds after sitting down
    public const float Long = 1.8f;                          // seconds and up = a long one
    public const float Quietest = 0.45f, Loudest = 1f;
    public const float PlopChance = 0.3f;

    public const float CrewLongest = 4f;                     // seconds: nobody waits longer for a crew member's flush

    /// <summary>May somebody on the crew be heard with this one?</summary>
    public static bool ForCrew(string clip, float length) => length <= CrewLongest && !clip.StartsWith("Boss");

    /// <summary>Which clip comes as number <paramref name="nth"/> (0 = the first): a short one to start, then a long one, then anything but the same again. -1 = there are none.</summary>
    public static int Pick(IReadOnlyList<float> lengths, int nth, int last, float roll)
    {
        var from = new List<int>();
        for (int i = 0; i < lengths.Count; i++)
            if (i != last && (nth > 1 || lengths[i] >= Long == (nth == 1))) from.Add(i);
        if (from.Count == 0) for (int i = 0; i < lengths.Count; i++) if (i != last || lengths.Count == 1) from.Add(i);
        return from.Count == 0 ? -1 : from[System.Math.Min(from.Count - 1, (int)(roll * from.Count))];
    }

    /// <summary>From sneaked out to proud. The opening pair is always heard well.</summary>
    public static float Volume(int nth, float roll) => nth < 2 ? 0.75f + 0.25f * roll : Quietest + (Loudest - Quietest) * roll;

    /// <summary>Seconds of peace after one: short at first, longer the longer they sit.</summary>
    public static float Pause(int nth, float roll) => nth < 2 ? 0.5f + 0.5f * roll : (nth < 9 ? 0.6f : 2f) + (nth < 9 ? 2.6f : 6f) * roll;
}
