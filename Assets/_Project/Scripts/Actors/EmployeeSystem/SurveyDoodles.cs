using System;
using System.Collections.Generic;

/// <summary>
/// What people draw on their survey form when they should be writing (2026-12-23). A doodle is a little text: "l x,y x,y ..." = pen line,
/// "c x,y,r" = circle, on a grid of -10..10 with y down. <see cref="SurveyUI"/> draws it with a shaky hand. New doodle = one line here.
/// </summary>
public static class SurveyDoodles
{
    public sealed class Doodle { public string Name; public int Mood; public string Art; }   // Mood -1 unhappy, 0 anybody, +1 happy

    private static Doodle D(string name, int mood, string art) => new Doodle { Name = name, Mood = mood, Art = art };

    public static readonly List<Doodle> All = new()
    {
        D("angry face", -1, "c 0,0,9;l -6,-5 -2,-2;l 6,-5 2,-2;c -3,-1,0.8;c 3,-1,0.8;l -4,5 -2,3 0,2.5 2,3 4,5"),
        D("crying face", -1, "c 0,0,9;c -3,-2,0.8;c 3,-2,0.8;l -4,5 0,3 4,5;l -4,0 -5,3 -4,4 -3,3 -4,0"),
        D("skull", -1, "l -4,4 -7,1 -7,-4 -4,-8 4,-8 7,-4 7,1 4,4 4,8 -4,8 -4,4;c -3,-2,2;c 3,-2,2;l 0,1 -1,3 1,3 0,1;l -1.5,5 -1.5,8;l 1.5,5 1.5,8"),
        D("grave", -1, "l -6,9 -6,-4 -4,-8 0,-9 4,-8 6,-4 6,9;l -9,9 9,9;l -4,-2 -4,-5 -2.5,-4 -4,-3 -2.5,-2;l 0,-5 0,-2;l 2.5,-2 2.5,-5 4,-4 2.5,-3"),
        D("falling box", -1, "l -5,-9 4,-10 5,-4 -4,-3 -5,-9;l -7,-8 -7,-5;l 7,-9 7,-6;c 0,2,2;l 0,4 0,7;l -3,9.5 0,7 3,9.5;l -4,3 0,5 4,3"),
        D("fire", -1, "l -5,9 -7,4 -4,0 -4,3 -1,-3 0,-9 4,-2 5,1 7,-1 7,5 5,9 -5,9;l -2,9 -2,5 0,3 2,6 2,9"),
        D("boss with horns", -1, "c 0,1,7;l -5,-4 -7,-9 -2,-6;l 5,-4 7,-9 2,-6;l -4,-2 -1,0;l 4,-2 1,0;l -4,4 -2,5 0,4 2,5 4,4;l -1,8 0,10 1,8"),
        D("middle finger", -1, "l -5,9 -5,0 -3,-1 -2,0 -2,-9 0,-10 1,-9 1,0 3,-1 4,0 6,0 6,5 4,9 -5,9;l -5,3 -7,1 -7,-1 -5,0"),
        D("empty wallet", -1, "l -9,-3 9,-3 9,7 -9,7 -9,-3;l 9,0 4,0 4,4 9,4;l -3,-5 -5,-8;l 0,-5 0,-9;l 3,-5 5,-8"),
        D("days in prison", -1, "l -8,-6 -8,6;l -5,-6 -5,6;l -2,-6 -2,6;l 1,-6 1,6;l -10,5 3,-5;l 5,-6 5,6;l 8,-6 8,6"),
        D("stick figure asleep", -1, "c -6,5,2.5;l -3.5,5 5,6 9,5;l 5,6 9,8;l -10,9 10,9;l 0,-1 3,-1 0,2 3,2;l 4,-6 8,-6 4,-2 8,-2"),
        D("kicking a box", -1, "c -4,-7,2.2;l -4,-5 -5,2;l -5,2 -7,9;l -5,2 1,3;l -8,-3 -4,-2 0,-4;l 3,0 9,-2 10,4 4,6 3,0;l 1,-3 2,-6;l 4,-4 6,-7"),
        D("clock", 0, "c 0,0,9;l 0,-6 0,0 5,2;l 0,-9 0,-8;l 9,0 8,0;l 0,9 0,8;l -9,0 -8,0"),
        D("cat", 0, "l -6,-3 -6,-9 -2,-6 2,-6 6,-9 6,-3 5,3 0,5 -5,3 -6,-3;c -2.5,-2,0.8;c 2.5,-2,0.8;l -1,1 0,2 1,1;l -9,0 -5,1;l 9,0 5,1;l -9,3 -5,2;l 9,3 5,2"),
        D("forklift", 0, "l -8,5 -8,0 -4,0 -4,-7 2,-7 4,5 -8,5;l 6,-9 6,6 10,6;c -5,6,2.4;c 2,6,2.4;l -4,0 2,0"),
        D("box with eyes", 0, "l -7,-4 7,-4 7,7 -7,7 -7,-4;l -7,-4 -9,-8;l 7,-4 9,-8;c -3,0,1.4;c 3,0,1.4;l -2,4 0,5 2,4"),
        D("coffee cup", 0, "l -6,-2 5,-2 4,8 -5,8 -6,-2;l 5,0 9,0 8,5 4.5,5;l -3,-4 -2,-6 -4,-8;l 1,-4 2,-6 0,-8"),
        D("rat", 0, "l -6,4 -3,-1 3,-2 7,1 9,4 -6,4;c 5,-2,1.6;c 7,2,0.5;l -6,4 -9,2 -8,-2 -10,-5"),
        D("noughts and crosses", 0, "l -3,-9 -3,9;l 3,-9 3,9;l -9,-3 9,-3;l -9,3 9,3;l -8,-8 -5,-5;l -5,-8 -8,-5;c 0,0,1.8;l 5,5 8,8;l 8,5 5,8;c 6.5,-6.5,1.8;l -8,5 -5,8;l -5,5 -8,8"),
        D("smile", 1, "c 0,0,9;c -3,-2,0.8;c 3,-2,0.8;l -5,2 -3,5 0,6 3,5 5,2"),
        D("heart", 1, "l 0,8 -8,0 -8,-5 -4,-7 0,-3 4,-7 8,-5 8,0 0,8"),
        D("sun", 1, "c 0,0,4;l 0,-6 0,-9;l 0,6 0,9;l 6,0 9,0;l -6,0 -9,0;l 4.5,-4.5 7,-7;l -4.5,-4.5 -7,-7;l 4.5,4.5 7,7;l -4.5,4.5 -7,7"),
        D("flying forklift", 1, "l -6,4 -6,0 -2,0 -2,-5 3,-5 4,4 -6,4;l 6,-7 6,5 9,5;l -3,-1 -9,-7 -8,-3 -10,-3 -6,1;c -3,5,1.6;c 2,5,1.6"),
        D("flower", 1, "c 0,-4,1.8;c 0,-7.5,1.8;c 3.5,-4,1.8;c -3.5,-4,1.8;c 0,-0.8,1.8;l 0,1 0,9;l 0,6 4,3 0,7"),
        D("trophy", 1, "l -5,-8 5,-8 4,0 1,3 1,7 -1,7 -1,3 -4,0 -5,-8;l -4,9 4,9;l -5,-6 -8,-6 -7,-1 -4,-1;l 5,-6 8,-6 7,-1 4,-1"),
    };

    /// <summary>Scribbled next to a question. Index 0 disagree, 1 not sure, 2 agree.</summary>
    public static readonly string[][] Scribbles =
    {
        new[] { "HA!", "lol", "LOL no", "nope", "as if", "hell no", "WHO?", "my ass" },
        new[] { "eh", "??", "meh", "define it", "ask later" },
        new[] { "yep!", "true", "damn right", "yes!!", "aw" },
    };

    /// <summary>The same form always gets the same drawings, in every session.</summary>
    public static int Seed(SurveyForm f)
    {
        unchecked
        {
            uint h = 2166136261;
            foreach (char c in (f?.author ?? "") + (f?.comment ?? "")) h = (h ^ c) * 16777619;
            return (int)(h & 0x7fffffff);
        }
    }

    /// <summary>-1 mostly complaints, +1 mostly happy.</summary>
    public static int Mood(SurveyForm f)
    {
        int sum = 0;
        foreach (int a in f.answers) sum += a;
        return sum <= 4 ? -1 : sum >= 7 ? 1 : 0;
    }

    /// <summary>A drawing for this mood that is not in skip. Unhappy people do not draw hearts, happy ones do not draw graves.</summary>
    public static Doodle Pick(int mood, Random rnd, params Doodle[] skip)
    {
        var fits = All.FindAll(d => (d.Mood == mood || d.Mood == 0) && Array.IndexOf(skip, d) < 0);
        return fits[rnd.Next(fits.Count)];
    }

    /// <summary>Strokes of a drawing. A circle is one entry with a radius, a line has radius 0 and its points as x,y,x,y...</summary>
    public static List<(float radius, float[] points)> Strokes(string art)
    {
        var all = new List<(float, float[])>();
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        foreach (var part in art.Split(';'))
        {
            var bits = part.Trim().Split(' ');
            var n = new List<float>();
            for (int i = 1; i < bits.Length; i++) foreach (var v in bits[i].Split(',')) n.Add(float.Parse(v, inv));
            if (bits[0] == "c") all.Add((n[2], new[] { n[0], n[1] })); else all.Add((0f, n.ToArray()));
        }
        return all;
    }
}
