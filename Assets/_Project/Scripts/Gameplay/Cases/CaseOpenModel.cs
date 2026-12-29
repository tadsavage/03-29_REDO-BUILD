using System.Collections.Generic;
using UnityEngine;

namespace GameCore.Gameplay.Cases
{
    /// <summary>A case without a lid: board walls you can look into, and the goods lying in it (Mr Savage, 2026-12-28).
    /// One mesh, the shared material, exactly as big as asked: nothing sticks out, so cases stack like closed ones.
    /// The third print ("top") holds the goods' skin (left) and the inside of the box (right).</summary>
    public static class CaseOpenModel
    {
        public const float SkinShare = .75f;
        public const int MostTriangles = 1100;

        public static Mesh BuildMesh(Vector3 size, Rect x, Rect z, Rect skin, FreshLook look, int seed)
        {
            var b = new Builder(skin);
            float hx = size.x / 2f, hz = size.z / 2f, h = size.y;
            float wall = size.x > .9f ? .016f : .006f, ix = hx - wall, iz = hz - wall;
            var (_, _, half, stretch) = Fit(ix, iz, look);
            float tall = half * look.Squash;
            float bed = Mathf.Max(h * .25f, h - .004f - tall - Mathf.Min(tall * .35f, .03f));

            // outside (same way round as CaseModel: readable from both sides)
            foreach (float s in new[] { -1f, 1f })
            {
                b.Quad(new(s * hx, 0, -hz), new(s * hx, 0, hz), new(s * hx, h, hz), new(s * hx, h, -hz), Vector3.right * s, s > 0 ? x : Flip(x));
                b.Quad(new(-hx, 0, s * hz), new(hx, 0, s * hz), new(hx, h, s * hz), new(-hx, h, s * hz), Vector3.forward * s, s > 0 ? Flip(z) : z);
                b.Flat(new(s * hx, h, -hz), new(s * hx, h, hz), new(s * ix, h, iz), new(s * ix, h, -iz), Vector3.up, .92f);
                b.Flat(new(-hx, h, s * hz), new(hx, h, s * hz), new(ix, h, s * iz), new(-ix, h, s * iz), Vector3.up, .92f);
                b.Flat(new(s * ix, bed, -iz), new(s * ix, bed, iz), new(s * ix, h, iz), new(s * ix, h, -iz), Vector3.left * s, .72f);
                b.Flat(new(-ix, bed, s * iz), new(ix, bed, s * iz), new(ix, h, s * iz), new(-ix, h, s * iz), Vector3.back * s, .72f);
            }
            b.Flat(new(-hx, 0, -hz), new(hx, 0, -hz), new(hx, 0, hz), new(-hx, 0, hz), Vector3.down, .92f);
            b.Flat(new(-ix, bed, -iz), new(ix, bed, -iz), new(ix, bed, iz), new(-ix, bed, iz), Vector3.up, .2f);

            var rnd = new System.Random(seed);
            foreach (var p in Places(ix, iz, look, rnd))
            {
                float r = half * p.size;
                if (look.Shape == FreshShape.Block) b.Block(new(p.x, bed, p.z), r, Mathf.Min(r * 1.7f, h - .004f - bed), p.turn);
                else b.Ball(new(p.x, bed + Mathf.Max(0f, h - .004f - bed - tall) * p.lift, p.z), r, tall * p.size, stretch, p.turn, look.Radius > .1f ? 10 : look.Radius > .04f ? 8 : look.Radius > .03f ? 6 : 5, look.Radius > .03f ? 3 : 2);
            }
            var mesh = new Mesh { name = "OpenCase" };
            mesh.SetVertices(b.V); mesh.SetNormals(b.N); mesh.SetUVs(0, b.Uv); mesh.SetTriangles(b.T, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>The box is built first: 14 faces. Everything after them is goods.</summary>
        private const int BoxCorners = 56, BoxIndices = 84;
        private static readonly Dictionary<Mesh, Mesh> s_boxes = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ForgetBoxes() => s_boxes.Clear();

        public static bool IsOpenCase(Mesh mesh, Material mat) => mesh.vertexCount > 200 && mat != null && mat.name.StartsWith("CaseAtlasFresh");

        /// <summary>The same case without its goods, for cases that have another one standing on them.</summary>
        public static Mesh BoxOnly(Mesh full)
        {
            if (s_boxes.TryGetValue(full, out var box) && box != null) return box;
            List<Vector3> v = new(), n = new(); var uv = new List<Vector2>(); var t = new List<int>();
            full.GetVertices(v); full.GetNormals(n); full.GetUVs(0, uv); full.GetTriangles(t, 0);
            box = new Mesh { name = full.name + "_Box", hideFlags = HideFlags.DontSave };
            box.SetVertices(v, 0, BoxCorners); box.SetNormals(n, 0, BoxCorners); box.SetUVs(0, uv, 0, BoxCorners); box.SetTriangles(t, 0, BoxIndices, 0);
            return s_boxes[full] = box;
        }

        /// <summary>How many lie side by side, and their real half width and length: they grow or shrink a little until they touch.</summary>
        public static (int nx, int nz, float r, float stretch) Fit(float ix, float iz, FreshLook look)
        {
            int nx = Mathf.Max(1, Mathf.RoundToInt(ix / look.Radius));
            float r = ix / nx;
            int nz = Mathf.Max(1, Mathf.RoundToInt(iz / (r * look.Stretch)));          // long goods lie along z
            return (nx, nz, r, iz / nz / r);
        }

        /// <summary>Rows of goods filling the box.</summary>
        public static List<(float x, float z, float size, float turn, float lift)> Places(float ix, float iz, FreshLook look, System.Random rnd)
        {
            var list = new List<(float, float, float, float, float)>();
            var (nx, nz, r, stretch) = Fit(ix, iz, look);
            for (int i = 0; i < nx; i++)
                for (int j = 0; j < nz; j++)
                {
                    float size = .95f + (float)rnd.NextDouble() * .04f, slack = r * (1f - size);
                    float x = -ix + r * (2 * i + 1) + slack * Rand(rnd), z = -iz + r * stretch * (2 * j + 1) + slack * Rand(rnd);
                    float turn = look.Shape == FreshShape.Block ? Rand(rnd) * 7f : stretch < 2f ? Rand(rnd) * 8f : Rand(rnd) * 1.2f;
                    list.Add((x, z, size * (look.Shape == FreshShape.Block ? .92f : 1f), turn, (float)rnd.NextDouble()));
                }
            return list;
        }

        private static float Rand(System.Random r) => (float)r.NextDouble() * 2f - 1f;
        private static Rect Flip(Rect r) => new(r.xMax, r.y, -r.width, r.height);

        private sealed class Builder
        {
            public readonly List<Vector3> V = new(), N = new(); public readonly List<Vector2> Uv = new(); public readonly List<int> T = new();
            private readonly Rect _s;
            public Builder(Rect skin) { _s = skin; }

            public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 n, Rect uv)
            {
                int i = V.Count;
                V.Add(a); V.Add(b); V.Add(c); V.Add(d);
                for (int k = 0; k < 4; k++) N.Add(n);
                Uv.Add(new(uv.x, uv.y)); Uv.Add(new(uv.x + uv.width, uv.y)); Uv.Add(new(uv.x + uv.width, uv.y + uv.height)); Uv.Add(new(uv.x, uv.y + uv.height));
                Tri(i, i + 1, i + 2); Tri(i, i + 2, i + 3);
            }

            /// <summary>One plain colour out of the inside-of-the-box column: 1 = bright board, 0 = the dark between the goods.</summary>
            public void Flat(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 n, float bright) =>
                Quad(a, b, c, d, n, new Rect(_s.x + _s.width * (SkinShare + 1f) / 2f, _s.y + _s.height * bright, 0f, 0f));

            /// <summary>The upper half of a ball: what shows of an orange in a box of oranges.</summary>
            public void Ball(Vector3 at, float r, float tall, float stretch, float turn, int sides, int rings)
            {
                int first = V.Count; var q = Quaternion.Euler(0f, turn, 0f);
                for (int k = 0; k < rings; k++)
                {
                    float el = Mathf.PI / 2f * k / rings, y = Mathf.Sin(el), w = Mathf.Cos(el);
                    for (int s = 0; s <= sides; s++)
                    {
                        float a = Mathf.PI * 2f * s / sides, cx = Mathf.Cos(a) * w, cz = Mathf.Sin(a) * w;
                        V.Add(at + q * new Vector3(cx * r, y * tall, cz * r * stretch));
                        N.Add((q * new Vector3(cx / r, y / tall, cz / (r * stretch))).normalized);
                        Uv.Add(Skin((float)s / sides, y));
                    }
                }
                int row = sides + 1;
                for (int k = 0; k + 1 < rings; k++)
                    for (int s = 0; s < sides; s++)
                    {
                        int a = first + k * row + s, b = a + row;
                        Tri(a, a + 1, b + 1); Tri(a, b + 1, b);
                    }
                int last = first + (rings - 1) * row;
                for (int s = 0; s < sides; s++)
                {
                    int tip = V.Count;
                    V.Add(at + Vector3.up * tall); N.Add(Vector3.up); Uv.Add(Skin((s + .5f) / sides, 1f));
                    Tri(last + s, last + s + 1, tip);
                }
            }

            public void Block(Vector3 at, float r, float tall, float turn)
            {
                var q = Quaternion.Euler(0f, turn, 0f); float t = r * .78f;
                Vector3 P(float x, float y, float z) => at + q * new Vector3(x, y, z);
                for (int k = 0; k < 4; k++)
                {
                    var o = Quaternion.Euler(0f, 90f * k, 0f);
                    Vector3 a = o * new Vector3(-r, 0, -r), b = o * new Vector3(r, 0, -r), c = o * new Vector3(t, tall, -t), d = o * new Vector3(-t, tall, -t);
                    Quad(P(a.x, a.y, a.z), P(b.x, b.y, b.z), P(c.x, c.y, c.z), P(d.x, d.y, d.z), q * o * new Vector3(0f, r - t, -tall).normalized, SkinRect(.02f, .1f, .46f, .6f));
                }
                Quad(P(-t, tall, -t), P(t, tall, -t), P(t, tall, t), P(-t, tall, t), Vector3.up, SkinRect(.52f, .55f, .46f, .42f));
            }

            private Vector2 Skin(float u, float v) => new(_s.x + _s.width * SkinShare * Mathf.Lerp(.012f, .988f, u), _s.y + _s.height * Mathf.Lerp(.015f, .985f, v));
            private Rect SkinRect(float u, float v, float w, float h) => new(_s.x + _s.width * SkinShare * u, _s.y + _s.height * v, _s.width * SkinShare * w, _s.height * h);

            private void Tri(int a, int b, int c)
            {
                bool right = Vector3.Dot(Vector3.Cross(V[b] - V[a], V[c] - V[a]), N[a] + N[b] + N[c]) > 0f;
                T.Add(a); T.Add(right ? b : c); T.Add(right ? c : b);
            }
        }
    }
}
