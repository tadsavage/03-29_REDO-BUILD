using System;
using System.Collections.Generic;

/// <summary>Which wall gets a billboard, where on it and which picture (2027-01-02). Nothing is saved: the same walls always give the same answer.</summary>
public static class SignRules
{
    /// <summary>A straight wall has to be longer than this many squares. Doors and windows count as wall.</summary>
    public const int LongerThan = 30;
    /// <summary>How many plain wall pieces side by side a billboard covers.</summary>
    public const int BoardCells = 4;

    /// <summary>Theme_Name = the picture in Resources/Signs (python Art/Tools/wall_signs.py). A new billboard = one line here and its picture.</summary>
    public static readonly string[] Posters =
    {
        "Safety_Days", "Safety_Forklift", "Safety_Back", "Safety_HardHat",
        "Theft_Gary", "Theft_Pants", "Theft_Camera", "Theft_Rat",
        "Morale_Teamwork", "Morale_HangIn", "Morale_Dream", "Morale_Valued",
    };
    public static string Theme(string poster) => poster.Substring(0, poster.IndexOf('_'));

    public static string RoomPicture(RoomType t) => "Room_" + (RoomRules.TierOf(t) != null ? "Restroom" : t.ToString());

    /// <summary>A straight piece of wall. Along x its squares are (From + i, Line), else (Line, From + i).</summary>
    public readonly struct Run
    {
        public readonly bool AlongX; public readonly int Line, From, Length;
        public Run(bool alongX, int line, int from, int length) { AlongX = alongX; Line = line; From = from; Length = length; }
    }

    public static List<Run> LongRuns(bool[,] walls)
    {
        var runs = new List<Run>();
        int w = walls.GetLength(0), h = walls.GetLength(1);
        for (int along = 0; along < 2; along++)
        {
            bool x = along == 0; int lines = x ? h : w, cells = x ? w : h;
            for (int line = 0; line < lines; line++)
                for (int i = 0, from = -1; i <= cells; i++)
                {
                    bool wall = i < cells && (x ? walls[i, line] : walls[line, i]);
                    if (wall) { if (from < 0) from = i; continue; }
                    if (from >= 0 && i - from > LongerThan) runs.Add(new Run(x, line, from, i - from));
                    from = -1;
                }
        }
        return runs;
    }

    /// <summary>The square the billboard starts at and the side it faces (+1 or -1 across the wall); false = no room for one.
    /// Every place has its own fixed lot and the highest wins, so a door put in elsewhere on the wall does not move the billboard.</summary>
    public static bool Spot(Run run, Func<int, int, bool> free, out int first, out int side)
    {
        first = side = 0; uint best = 0; bool found = false;
        for (int i = run.From; i + BoardCells <= run.From + run.Length; i++)
            for (int s = -1; s <= 1; s += 2)
            {
                uint lot = Lot(run.AlongX ? 1 : 2, run.Line, i, s);
                if (found && lot <= best) continue;
                bool ok = true;
                for (int k = 0; ok && k < BoardCells; k++) ok = free(i + k, s);
                if (ok) { found = true; best = lot; first = i; side = s; }
            }
        return found;
    }

    /// <summary>The next picture: one that hangs least often, of the theme that hangs least often, then by lot.</summary>
    public static string Poster(Run run, IReadOnlyCollection<string> hanging)
    {
        string best = null; (int, int, uint) low = default;
        for (int i = 0; i < Posters.Length; i++)
        {
            int same = 0, theme = 0;
            foreach (var p in hanging) { if (p == Posters[i]) same++; if (Theme(p) == Theme(Posters[i])) theme++; }
            var rank = (same, theme, Lot(run.AlongX ? 1 : 2, run.Line, i, 7));
            if (best == null || rank.CompareTo(low) < 0) { best = Posters[i]; low = rank; }
        }
        return best;
    }

    private static uint Lot(int a, int b, int c, int d)
    {
        unchecked
        {
            uint h = 2166136261;
            foreach (int v in stackalloc[] { a, b, c, d }) { h ^= (uint)v; h *= 16777619; h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15; }
            return h;
        }
    }
}
