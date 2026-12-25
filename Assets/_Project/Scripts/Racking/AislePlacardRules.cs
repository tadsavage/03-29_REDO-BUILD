using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Where the aisle placards hang and which way their arrows point. Plain geometry on the racks (no scene access), so it can be tested. One placard on each outer end of every section of rack: a double row shared by two aisles gets one per row.
/// </summary>
public static class AislePlacardRules
{
    /// <summary>One rack of any level, in world x / z.</summary>
    public struct Rack
    {
        public int Aisle;          // -1 = not in an aisle yet (orange): gets no placard, but still hides an end it stands against
        public Vector2 Facing;     // towards the aisle
        public Vector2 Travel;     // the aisle's direction of travel
        public Vector2 Min, Max;   // outline
        public float Floor, Top;
    }

    public struct Placard
    {
        public int Aisle;
        public bool Ahead;         // true = arrow up: travel goes away from whoever reads it; false = arrow down: it comes towards them
        public Vector3 Position;   // middle of the placard, on the rack's end
        public Vector3 Outward;    // the way the placard looks
    }

    public const float Width = 0.72f;
    public const float Height = 0.86f;
    public const float BelowTop = 0.12f;    // from the first level's top down to the placard
    public const float SectionGap = 2f;     // a wider gap in a row than this is a way through: both sides of it are ends
    public const float Touching = 0.6f;     // another rack this close to an end covers it

    public static string Number(int aisle) => aisle.ToString("00");

    public static List<Placard> Plan(IReadOnlyList<Rack> all)
    {
        var racks = OnTheFloor(all);
        var result = new List<Placard>();
        var rows = new Dictionary<(int aisle, int faceX, int faceZ, int line), List<Rack>>();
        foreach (var r in racks)
        {
            if (r.Aisle < 0 || r.Facing.sqrMagnitude < 0.01f || r.Travel.sqrMagnitude < 0.01f) continue;
            var face = Axis(r.Facing);
            int line = Mathf.RoundToInt(Vector2.Dot((r.Min + r.Max) * 0.5f, face));
            var key = (r.Aisle, (int)face.x, (int)face.y, line);
            if (!rows.TryGetValue(key, out var row)) rows[key] = row = new List<Rack>();
            row.Add(r);
        }

        foreach (var row in rows.Values)
        {
            var way = Axis(row[0].Travel);
            row.Sort((a, b) => Low(a, way).CompareTo(Low(b, way)));
            int first = 0;
            for (int i = 1; i <= row.Count; i++)
            {
                if (i < row.Count && Low(row[i], way) - High(row[i - 1], way) <= SectionGap) continue;
                Add(result, racks, row[first], -way, true);      // bays start here: travel goes in, away from the reader
                Add(result, racks, row[i - 1], way, false);      // bays end here: travel comes out towards the reader
                first = i;
            }
        }
        return result;
    }

    // By where they stand, not by their level number: a save can hold a stack whose level numbers are swapped.
    static List<Rack> OnTheFloor(IReadOnlyList<Rack> all)
    {
        var result = new List<Rack>();
        foreach (var r in all)
        {
            bool lowest = true;
            foreach (var o in all)
                if (o.Top < r.Top - 0.1f && Mathf.Min(r.Max.x, o.Max.x) - Mathf.Max(r.Min.x, o.Min.x) > 0.3f
                                         && Mathf.Min(r.Max.y, o.Max.y) - Mathf.Max(r.Min.y, o.Min.y) > 0.3f) { lowest = false; break; }
            if (lowest) result.Add(r);
        }
        return result;
    }

    static void Add(List<Placard> to, IReadOnlyList<Rack> racks, Rack end, Vector2 outward, bool ahead)
    {
        if (Covered(racks, end, outward)) return;
        var middle = (end.Min + end.Max) * 0.5f;
        var p = middle + outward * (High(end, outward) - Vector2.Dot(middle, outward));
        float y = Mathf.Max(end.Top - BelowTop - Height * 0.5f, end.Floor + Height * 0.5f);
        to.Add(new Placard { Aisle = end.Aisle, Ahead = ahead, Position = new Vector3(p.x, y, p.y), Outward = new Vector3(outward.x, 0f, outward.y) });
    }

    static bool Covered(IReadOnlyList<Rack> racks, Rack end, Vector2 outward)
    {
        var side = new Vector2(outward.y, -outward.x);
        float plane = High(end, outward), a = Low(end, side), b = High(end, side);
        foreach (var o in racks)
        {
            float near = Low(o, outward), overlap = Mathf.Min(b, High(o, side)) - Mathf.Max(a, Low(o, side));
            // The far edge test leaves out the rack itself and its own row behind it (uprights overlap by a few cm).
            if (overlap > 0.3f && High(o, outward) > plane + 0.3f && near < plane + Touching) return true;
        }
        return false;
    }

    static Vector2 Axis(Vector2 v) =>
        Mathf.Abs(v.x) >= Mathf.Abs(v.y) ? new Vector2(Mathf.Sign(v.x), 0f) : new Vector2(0f, Mathf.Sign(v.y));

    static float Low(Rack r, Vector2 way) => Mathf.Min(Vector2.Dot(r.Min, way), Vector2.Dot(r.Max, way));
    static float High(Rack r, Vector2 way) => Mathf.Max(Vector2.Dot(r.Min, way), Vector2.Dot(r.Max, way));
}
