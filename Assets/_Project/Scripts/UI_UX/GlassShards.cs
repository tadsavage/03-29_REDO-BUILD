using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>Broken glass flying off a point on the screen: one mesh, about a second, then it takes itself away. Runs on unscaled time.</summary>
public class GlassShards : VisualElement
{
    private struct Bit { public Vector2 at, v, a, b, c; public float turn, spin; public Color col; }
    private const float Life = 1.15f, Gravity = 1500f;
    private readonly List<Bit> _bits = new();
    private float _age;

    public GlassShards(Vector2 from, int count = 40)
    {
        pickingMode = PickingMode.Ignore;
        style.position = Position.Absolute; style.left = style.top = style.right = style.bottom = 0f;
        for (int i = 0; i < count; i++)
        {
            float dir = Random.value * Mathf.PI * 2f, size = Random.Range(7f, 30f);
            Vector2 P(float around) => new Vector2(Mathf.Cos(around), Mathf.Sin(around)) * size * Random.Range(0.5f, 1.1f);
            float g = Random.value * 6f;
            _bits.Add(new Bit { at = from, v = new Vector2(Mathf.Cos(dir), Mathf.Sin(dir) - 0.35f) * Random.Range(220f, 1050f), a = P(g), b = P(g + Random.Range(1.6f, 2.4f)), c = P(g + Random.Range(3.4f, 4.4f)),
                turn = Random.value * 6f, spin = Random.Range(-14f, 14f), col = Color.Lerp(new Color(0.55f, 0.85f, 1f, 0.75f), new Color(1f, 1f, 1f, 0.95f), Random.value) });
        }
        generateVisualContent += Paint;
    }

    public bool Tick(float dt)
    {
        _age += dt;
        for (int i = 0; i < _bits.Count; i++)
        {
            var b = _bits[i];
            b.v.y += Gravity * dt; b.at += b.v * dt; b.turn += b.spin * dt;
            _bits[i] = b;
        }
        MarkDirtyRepaint();
        return _age < Life;
    }

    private void Paint(MeshGenerationContext m)
    {
        var mesh = m.Allocate(_bits.Count * 3, _bits.Count * 3);
        float left = 1f - Mathf.Clamp01((_age - Life * 0.55f) / (Life * 0.45f));
        for (int i = 0; i < _bits.Count; i++)
        {
            var b = _bits[i]; float s = Mathf.Sin(b.turn), c = Mathf.Cos(b.turn);
            Vector2 R(Vector2 p) => b.at + new Vector2(p.x * c - p.y * s, p.x * s + p.y * c);
            Vector2 p0 = R(b.a), p1 = R(b.b), p2 = R(b.c);
            bool flip = (p1.x - p0.x) * (p2.y - p0.y) - (p1.y - p0.y) * (p2.x - p0.x) < 0f;   // the other way round would not be drawn
            void V(Vector2 p, float a) { var k = b.col; k.a *= a * left; mesh.SetNextVertex(new Vertex { position = new Vector3(p.x, p.y, Vertex.nearZ), tint = k }); }
            V(p0, 1f); V(flip ? p2 : p1, 0.45f); V(flip ? p1 : p2, 0.8f);
            mesh.SetNextIndex((ushort)(i * 3)); mesh.SetNextIndex((ushort)(i * 3 + 1)); mesh.SetNextIndex((ushort)(i * 3 + 2));
        }
    }
}
