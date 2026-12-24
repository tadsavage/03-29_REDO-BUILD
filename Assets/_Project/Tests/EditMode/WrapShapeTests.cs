using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

public class WrapShapeTests
{
    private static WrapShape.Box Box(float x, float y, float z, float w, float h, float l, float yaw = 0f)
    {
        var c = new Vector3[8]; var q = Quaternion.Euler(0f, yaw, 0f);
        for (int i = 0; i < 8; i++)
            c[i] = new Vector3(x, y, z) + q * new Vector3(((i & 1) - 0.5f) * w, ((i & 2) >> 1) * h, (((i & 4) >> 2) - 0.5f) * l);
        return new WrapShape.Box(c);
    }

    private static bool Inside(Vector2[] ring, Vector2 p)
    {
        for (int i = 0; i < ring.Length; i++)
        {
            Vector2 a = ring[i], b = ring[(i + 1) % ring.Length];
            if ((b.x - a.x) * (p.y - a.y) - (b.y - a.y) * (p.x - a.x) < -1e-5f) return false;
        }
        return true;
    }

    [Test] public void NoCaseCornerPokesThrough()
    {
        var boxes = new List<WrapShape.Box> { Box(-0.3f, 0.165f, 0.2f, 0.5f, 0.3f, 0.4f, 4f), Box(0.3f, 0.165f, -0.2f, 0.5f, 0.3f, 0.4f, 87f) };
        var ring = WrapShape.Outline(boxes, 0.3f, 0.1f);
        foreach (var b in boxes) foreach (var c in b.Corners) Assert.IsTrue(Inside(ring, new Vector2(c.x, c.z)));
    }

    [Test] public void StraightCasesAreWrappedTight()
    {
        foreach (var p in WrapShape.Outline(new[] { Box(0f, 0f, 0f, 1.2f, 1f, 1f) }, 0.5f, 0.1f))
        {
            Assert.LessOrEqual(Mathf.Abs(p.x), 0.6f + WrapShape.Slack + 0.001f);
            Assert.LessOrEqual(Mathf.Abs(p.y), 0.5f + WrapShape.Slack + 0.001f);
        }
    }

    [Test] public void AShortStackPullsTheFilmInAboveIt()
    {
        var boxes = new[] { Box(0f, 0f, 0f, 1.2f, 0.4f, 1f), Box(-0.4f, 0.4f, 0f, 0.4f, 1f, 1f) };
        float Right(float y) { float m = -9f; foreach (var p in WrapShape.Outline(boxes, y, 0.1f)) m = Mathf.Max(m, p.x); return m; }
        Assert.Greater(Right(0.45f), 0.6f);    // still round the wide layer's top edge
        Assert.Less(Right(1f), 0f);
    }

    [Test] public void TheFilmCoversFromTheWoodToOverTheTop()
    {
        var m = WrapShape.Build(new[] { Box(0f, 0f, 0f, 1.2f, 1.5f, 1f) });
        Assert.Less(m.bounds.min.y, 0.1f);
        Assert.AreEqual(1.5f + WrapShape.Slack, m.bounds.max.y, 0.001f);
        // faces point outward: the first triangle's normal looks away from the middle
        var v = m.vertices; var t = m.triangles;
        var n = Vector3.Cross(v[t[1]] - v[t[0]], v[t[2]] - v[t[0]]);
        Assert.Greater(Vector3.Dot(n, new Vector3(v[t[0]].x, 0f, v[t[0]].z)), 0f);
        Object.DestroyImmediate(m);
    }

    [Test] public void AnEmptyPalletGetsNone() => Assert.IsNull(WrapShape.Build(new List<WrapShape.Box>()));

    [Test] public void TurnCountsRoundThePallet()
    {
        Assert.AreEqual(0f, WrapShape.Turn(Vector3.right), 0.001f);
        Assert.AreEqual(0.25f, WrapShape.Turn(Vector3.forward), 0.001f);
        Assert.AreEqual(0.75f, WrapShape.Turn(Vector3.back), 0.001f);
    }

    [Test] public void TheWalkGoesOnceRoundInTheRightDirection()
    {
        var p = WrapShape.Loop(0.95f, 1f, -2.9f, 0.7f);
        float area = 0f;
        for (int i = 0; i < p.Count; i++)
        {
            Vector3 a = p[i], b = p[(i + 1) % p.Count];
            area += (a.x * b.z - b.x * a.z) * 0.5f;
            Assert.LessOrEqual(Mathf.Abs(a.x), 0.951f);
            Assert.That(a.z, Is.InRange(-2.901f, 1.001f));
        }
        Assert.That(area, Is.InRange(6.5f, 1.9f * 3.9f));
    }
}
