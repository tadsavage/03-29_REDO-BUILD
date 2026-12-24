using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

public class ShadeMeshTests
{
    const float Cell = 1f, Deck = 8f, Top = 9f, Floor = 1f;
    static readonly HashSet<Vector2Int> None = new();
    readonly List<Vector3> _v = new(); readonly List<int> _t = new();

    // A 7 x 7 ring of walls with a 5 x 5 roof in it.
    void Build(HashSet<Vector2Int> holes = null, HashSet<Vector2Int> openCells = null, List<WallOpening> openings = null)
    {
        var roof = new bool[9, 9]; var walls = new bool[9, 9];
        for (int x = 1; x <= 7; x++) for (int y = 1; y <= 7; y++) if (x is 1 or 7 || y is 1 or 7) walls[x, y] = true; else roof[x, y] = true;
        ShadeMesh.Build(roof, walls, holes ?? None, openCells ?? None, openings ?? new(), Cell, Deck, Top, Floor, _v, _t);
    }

    bool Hits(Vector3 from, Vector3 dir)
    {
        for (int i = 0; i < _t.Count; i += 3)
        {
            Vector3 a = _v[_t[i]], e1 = _v[_t[i + 1]] - a, e2 = _v[_t[i + 2]] - a, p = Vector3.Cross(dir, e2);
            float det = Vector3.Dot(e1, p); if (Mathf.Abs(det) < 1e-7f) continue;
            var s = from - a; float u = Vector3.Dot(s, p) / det; if (u < -1e-5f || u > 1.00001f) continue;
            var q = Vector3.Cross(s, e1); float v = Vector3.Dot(dir, q) / det; if (v < -1e-5f || u + v > 1.00001f) continue;
            if (Vector3.Dot(e2, q) / det > 1e-4f) return true;
        }
        return false;
    }

    static readonly Vector3 Up = Vector3.up, Slanted = new(-0.7f, 1f, 0f);

    [Test] public void NoSunReachesTheFloorAnywhereUnderAClosedRoof()
    {
        Build();
        for (float x = 1.6f; x < 7.4f; x += 0.37f) for (float z = 1.6f; z < 7.4f; z += 0.37f)
        {
            Assert.IsTrue(Hits(new Vector3(x, Floor, z), Up), $"straight up at {x}, {z}");
            Assert.IsTrue(Hits(new Vector3(x, Floor, z), Slanted), $"slanted at {x}, {z}: roof or wall");
        }
    }

    [Test] public void OutsideStaysInTheSun() { Build(); Assert.IsFalse(Hits(new Vector3(1.2f, Floor, 4f), Up)); Assert.IsFalse(Hits(new Vector3(0.5f, Floor, 4f), Slanted)); }

    [Test] public void ASkylightLetsTheSunThroughAndOnlyThere()
    {
        Build(new HashSet<Vector2Int> { new(4, 4) });
        Assert.IsFalse(Hits(new Vector3(4.5f, Floor, 4.5f), Up));
        Assert.IsTrue(Hits(new Vector3(3.5f, Floor, 4.5f), Up)); Assert.IsTrue(Hits(new Vector3(5.5f, Floor, 4.5f), Up));
    }

    [Test] public void AWindowLetsASlantedRayThroughAtItsOwnHeight()
    {
        var window = new WallOpening { a = new Vector3(1.5f, 0f, 4f), b = new Vector3(1.5f, 0f, 5f), hole = new Rect(0.1f, 3f, 0.8f, 2f), glass = true };
        Build(null, new HashSet<Vector2Int> { new(1, 4) }, new List<WallOpening> { window });
        Vector3 toSun = Slanted;                          // the wall at x = 1.5 is on the sunny side
        Vector3 Floorpoint(float height) => new(1.5f + 0.7f * height, Floor, 4.5f);
        Assert.IsFalse(Hits(Floorpoint(4f), toSun), "through the glass");
        Assert.IsTrue(Hits(Floorpoint(2f), toSun), "below the window");
        Assert.IsTrue(Hits(Floorpoint(5.8f), toSun), "above the window");
    }
}
