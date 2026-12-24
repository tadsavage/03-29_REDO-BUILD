using System.Collections.Generic;
using UnityEngine;

namespace GameCore.Gameplay.Cases
{
    /// <summary>The case itself: a box with a tiny rounded edge that is exactly as big as asked (nothing sticks
    /// out), standing on its own origin. One mesh, one material.</summary>
    public static class CaseModel
    {
        private const float Edge = .0028f;
        public const string MaterialPath = "Cases/CaseAtlas";

        /// <param name="x">Where the X side's print is in the texture (0..1); z and top likewise.</param>
        public static Mesh BuildMesh(Vector3 size, Rect x, Rect z, Rect top)
        {
            float b = Mathf.Min(Edge, Mathf.Min(size.x, Mathf.Min(size.y, size.z)) * .1f);
            var half = size / 2f;
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            var up = Vector3.up;

            // corner[axis, sx, sy, sz] = the face's own vertex at that corner
            int[,,,] own = new int[3, 2, 2, 2];
            for (int a = 0; a < 3; a++)
                for (int k = 0; k < 8; k++)
                    own[a, k & 1, (k >> 1) & 1, (k >> 2) & 1] = Add(a, a, k);
            for (int a = 0; a < 3; a++)
                for (int s = 0; s < 2; s++)
                {
                    int Q(int i, int j) => a == 0 ? own[0, s, i, j] : a == 1 ? own[1, i, s, j] : own[2, i, j, s];
                    Quad(Q(0, 0), Q(0, 1), Q(1, 1), Q(1, 0));
                }

            // edges: painted with the print of the side they belong to (X first, then Z, never the top)
            int[,,,] rim = new int[3, 2, 2, 2];     // 0 = X print on Z vertex, 1 = X print on Y vertex, 2 = Z print on Y vertex
            for (int k = 0; k < 8; k++)
            {
                int i = k & 1, j = (k >> 1) & 1, l = (k >> 2) & 1;
                rim[0, i, j, l] = Add(2, 0, k); rim[1, i, j, l] = Add(1, 0, k); rim[2, i, j, l] = Add(1, 2, k);
            }
            for (int p = 0; p < 2; p++)
                for (int q = 0; q < 2; q++)
                {
                    Quad(own[0, p, 0, q], own[0, p, 1, q], rim[0, p, 1, q], rim[0, p, 0, q]);
                    Quad(own[0, p, q, 0], own[0, p, q, 1], rim[1, p, q, 1], rim[1, p, q, 0]);
                    Quad(own[2, 0, p, q], own[2, 1, p, q], rim[2, 1, p, q], rim[2, 0, p, q]);
                }
            for (int k = 0; k < 8; k++) { int i = k & 1, j = (k >> 1) & 1, l = (k >> 2) & 1; Tri(own[0, i, j, l], rim[0, i, j, l], rim[1, i, j, l]); }

            var mesh = new Mesh { name = "Case" };
            mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetUVs(0, uv); mesh.SetTriangles(t, 0);
            mesh.RecalculateBounds();
            return mesh;

            int Add(int faceAxis, int printAxis, int k)
            {
                var sign = new Vector3((k & 1) * 2 - 1, ((k >> 1) & 1) * 2 - 1, ((k >> 2) & 1) * 2 - 1);
                var p = Vector3.Scale(half - Vector3.one * b, sign);
                p[faceAxis] = half[faceAxis] * sign[faceAxis];
                var nor = Vector3.zero; nor[faceAxis] = sign[faceAxis];
                float U(int axis) => (p[axis] + half[axis]) / size[axis];
                Vector2 q; Rect r;
                if (printAxis == 0) { r = x; q = new Vector2(sign.x > 0 ? U(2) : 1f - U(2), U(1)); }
                else if (printAxis == 2) { r = z; q = new Vector2(sign.z > 0 ? 1f - U(0) : U(0), U(1)); }
                else { r = top; q = new Vector2(U(0), U(2)); }
                v.Add(p + up * half.y); n.Add(nor); uv.Add(new Vector2(r.x + q.x * r.width, r.y + q.y * r.height));
                return v.Count - 1;
            }
            void Quad(int a, int c, int d, int e) { Tri(a, c, d); Tri(a, d, e); }
            void Tri(int a, int c, int d)
            {
                var o = (v[a] + v[c] + v[d]) / 3f - up * half.y;
                bool outward = Vector3.Dot(Vector3.Cross(v[c] - v[a], v[d] - v[a]), o) > 0f;
                t.Add(a); t.Add(outward ? c : d); t.Add(outward ? d : c);
            }
        }

        /// <summary>One case with its own small texture (items made by the player). Main thread.</summary>
        public static Texture2D PaintOwn(CaseLook look, CaseRaster icon, CaseStamps kit, Vector3 size, float ppm, out Rect x, out Rect z, out Rect top)
        {
            var sides = new[] { CaseArt.PaintXSide(look, icon, kit, size, ppm), CaseArt.PaintZSide(look, icon, kit, size, ppm), CaseArt.PaintTop(look, icon, kit, size, ppm) };
            const int pad = 4; int w = 0, h = 0;
            foreach (var s in sides) { w = Mathf.Max(w, s.W + pad * 2); h += s.H + pad * 2; }
            w = (w + 3) & ~3; h = (h + 3) & ~3;
            var px = new Color32[w * h]; var r = new Rect[3]; int y = pad;
            for (int i = 0; i < 3; i++)
            {
                sides[i].CopyTo(px, w, pad, y, pad);
                r[i] = new Rect((float)pad / w, (float)y / h, (float)sides[i].W / w, (float)sides[i].H / h);
                y += sides[i].H + pad * 2;
            }
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, true) { name = "CaseOwn", anisoLevel = 4, wrapMode = TextureWrapMode.Clamp };
            tex.SetPixels32(px); tex.Apply(true);
            x = r[0]; z = r[1]; top = r[2];
            return tex;
        }

        public static void SetUp(Material mat, Texture tex)
        {
            mat.SetTexture("_BaseMap", tex); mat.mainTexture = tex;
            mat.SetColor("_BaseColor", Color.white);
            mat.SetFloat("_Metallic", 0f);
            mat.SetFloat("_Smoothness", 1f);                    // times the texture's fourth channel
            mat.SetFloat("_SmoothnessTextureChannel", 1f);
            mat.EnableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A");
        }
    }
}
