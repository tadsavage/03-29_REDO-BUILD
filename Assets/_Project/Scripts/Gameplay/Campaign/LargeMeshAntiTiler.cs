using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Automatically applies stochastic hex-triangle anti-tiling (<c>Warehouse/AntiTileLit</c>) to large placed
/// and scene meshes whose materials use repeating textures, eliminating visible grid patterns to the human eye.
/// Also enables <c>_AntiTileBaseMap</c> on large <c>Warehouse/FoliageLife</c> ground meshes that tile a real texture
/// (while leaving colour-palette atlases on trees/flowers untouched).
/// </summary>
public class LargeMeshAntiTiler : MonoBehaviour
{
    /// <summary>Minimum footprint or vertical face area (m^2) before a mesh is treated as "large".</summary>
    public const float MinArea = 64f;

    /// <summary>Above this area (m^2), enables the second golden-angle-rotated stochastic layer.</summary>
    public const float DualScaleArea = 400f;

    /// <summary>Minimum UV or tiling span required to consider a texture repeating rather than a 0..1 atlas.</summary>
    private const float MinTileSpan = 1.3f;

    private readonly HashSet<PlacedObject> _donePlaced = new();
    private readonly HashSet<Renderer> _doneScene = new();
    private static readonly Dictionary<MatKey, Material> _cache = new();
    private static Shader _antiTileShader;
    private static readonly int IdAntiTileBaseMap = Shader.PropertyToID("_AntiTileBaseMap");

    private float _nextPlaced;
    private float _nextScene;

    private readonly struct MatKey : IEquatable<MatKey>
    {
        public readonly Texture BaseMap;
        public readonly Texture BumpMap;
        public readonly Color BaseColor;
        public readonly Vector4 BaseST;
        public readonly float Smoothness;
        public readonly float Metallic;
        public readonly float BumpScale;
        public readonly bool DualScale;

        public MatKey(Texture baseMap, Texture bumpMap, Color baseColor, Vector4 baseST,
                      float smoothness, float metallic, float bumpScale, bool dualScale)
        {
            BaseMap = baseMap;
            BumpMap = bumpMap;
            BaseColor = baseColor;
            BaseST = baseST;
            Smoothness = smoothness;
            Metallic = metallic;
            BumpScale = bumpScale;
            DualScale = dualScale;
        }

        public bool Equals(MatKey other) =>
            ReferenceEquals(BaseMap, other.BaseMap) &&
            ReferenceEquals(BumpMap, other.BumpMap) &&
            BaseColor.Equals(other.BaseColor) &&
            BaseST.Equals(other.BaseST) &&
            Mathf.Approximately(Smoothness, other.Smoothness) &&
            Mathf.Approximately(Metallic, other.Metallic) &&
            Mathf.Approximately(BumpScale, other.BumpScale) &&
            DualScale == other.DualScale;

        public override bool Equals(object obj) => obj is MatKey other && Equals(other);

        public override int GetHashCode()
        {
            unchecked
            {
                int h = BaseMap != null ? BaseMap.GetHashCode() : 0;
                h = (h * 397) ^ (BumpMap != null ? BumpMap.GetHashCode() : 0);
                h = (h * 397) ^ BaseColor.GetHashCode();
                h = (h * 397) ^ BaseST.GetHashCode();
                h = (h * 397) ^ Smoothness.GetHashCode();
                h = (h * 397) ^ Metallic.GetHashCode();
                h = (h * 397) ^ BumpScale.GetHashCode();
                h = (h * 397) ^ (DualScale ? 1 : 0);
                return h;
            }
        }
    }

    private void Update()
    {
        if (Time.unscaledTime < _nextPlaced || PlacementSystem.IsLoading) return;
        _nextPlaced = Time.unscaledTime + 0.5f;

        if (!EnsureShader()) return;

        _donePlaced.RemoveWhere(p => p == null);
        foreach (var po in PlacedObjectRegistry.All)
        {
            if (po == null || po.data == null || !_donePlaced.Add(po)) continue;
            Apply(po.gameObject, false);
        }

        if (Time.unscaledTime >= _nextScene)
        {
            _nextScene = Time.unscaledTime + 2.5f;
            ScanScene();
        }
    }

    private void ScanScene()
    {
        _doneScene.RemoveWhere(r => r == null);
        foreach (var r in FindObjectsByType<MeshRenderer>())
        {
            if (r == null || !_doneScene.Add(r)) continue;
            TryApplyToRenderer(r, false);
        }
    }

    /// <summary>Public entry point to anti-tile any large repeating-texture meshes under <paramref name="go"/>.</summary>
    public static void Apply(GameObject go, bool force)
    {
        if (go == null || !EnsureShader()) return;
        foreach (var r in go.GetComponentsInChildren<MeshRenderer>(true))
            TryApplyToRenderer(r, force);
    }

    private static void TryApplyToRenderer(MeshRenderer r, bool force)
    {
        if (r == null || !r.enabled) return;

        float area = LargestFaceArea(r.bounds.size);
        if (!force && area < MinArea) return;

        if (ShouldSkipObjectName(r.gameObject.name)) return;

        var mf = r.GetComponent<MeshFilter>();
        if (mf == null || mf.sharedMesh == null) return;

        var mats = r.sharedMaterials;
        if (mats == null || mats.Length == 0) return;

        bool anyChanged = false;
        float uvSpan = EstimateUvSpan(mf.sharedMesh);
        bool dualScale = area >= DualScaleArea;

        for (int i = 0; i < mats.Length; i++)
        {
            var m = mats[i];
            if (m == null || m.shader == null || m.renderQueue > 2500) continue;

            string shaderName = m.shader.name;

            // Already running our custom anti-tiled lit shader
            if (shaderName == "Warehouse/AntiTileLit") continue;

            // FoliageLife already runs domain-warped organic noise; turn on stochastic base-map sampling
            // ONLY if this mesh actually tiles a non-palette texture.
            if (shaderName == "Warehouse/FoliageLife")
            {
                Texture fTex = m.HasProperty("_BaseMap") ? m.GetTexture("_BaseMap") : null;
                if (fTex != null && fTex != Texture2D.whiteTexture && !IsLikelyAtlasOrPalette(m.name, fTex.name))
                {
                    Vector2 fScale = m.HasProperty("_BaseMap") ? m.GetTextureScale("_BaseMap") : Vector2.one;
                    if (force || IsRepeating(uvSpan, fScale))
                    {
                        m.SetFloat(IdAntiTileBaseMap, 1f);
                    }
                }
                continue;
            }

            // Skip custom Warehouse shaders (TugOld, Wear, Grime, RoofWater, RackDirt, FrontSign, Mirror, etc.)
            if (shaderName.StartsWith("Warehouse/", StringComparison.Ordinal)) continue;

            // Only convert standard opaque lit shaders
            if (!IsSupportedLitShader(shaderName)) continue;

            Texture baseMap = m.HasProperty("_BaseMap") ? m.GetTexture("_BaseMap") : m.mainTexture;
            if (baseMap == null || baseMap == Texture2D.whiteTexture) continue;
            if (IsLikelyAtlasOrPalette(m.name, baseMap.name)) continue;

            Vector2 texScale = m.HasProperty("_BaseMap") ? m.GetTextureScale("_BaseMap") : m.mainTextureScale;
            if (!force && !IsRepeating(uvSpan, texScale)) continue;

            mats[i] = GetOrCreateMaterial(m, baseMap, dualScale);
            anyChanged = true;
        }

        if (anyChanged)
            r.sharedMaterials = mats;
    }

    private static bool IsSupportedLitShader(string shaderName)
    {
        return shaderName == "Universal Render Pipeline/Lit" ||
               shaderName == "Universal Render Pipeline/Simple Lit" ||
               shaderName == "Standard";
    }

    private static float LargestFaceArea(Vector3 s)
    {
        float xz = s.x * s.z;
        float xy = s.x * s.y;
        float yz = s.y * s.z;
        return Mathf.Max(xz, Mathf.Max(xy, yz));
    }

    private static bool IsRepeating(float uvSpan, Vector2 texScale)
    {
        float maxScale = Mathf.Max(Mathf.Abs(texScale.x), Mathf.Abs(texScale.y));
        return maxScale >= MinTileSpan || uvSpan >= MinTileSpan;
    }

    private static float EstimateUvSpan(Mesh mesh)
    {
        if (mesh == null || !mesh.isReadable) return 0f;
        var uvs = mesh.uv;
        if (uvs == null || uvs.Length == 0) return 0f;

        float minU = float.MaxValue, maxU = float.MinValue;
        float minV = float.MaxValue, maxV = float.MinValue;
        int step = Mathf.Max(1, uvs.Length / 512); // sample up to ~512 verts for O(1) cost
        for (int i = 0; i < uvs.Length; i += step)
        {
            Vector2 uv = uvs[i];
            if (uv.x < minU) minU = uv.x;
            if (uv.x > maxU) maxU = uv.x;
            if (uv.y < minV) minV = uv.y;
            if (uv.y > maxV) maxV = uv.y;
        }
        return Mathf.Max(maxU - minU, maxV - minV);
    }

    private static bool ShouldSkipObjectName(string name)
    {
        if (string.IsNullOrEmpty(name)) return false;
        return name.IndexOf("Sky", StringComparison.OrdinalIgnoreCase) >= 0 ||
               name.IndexOf("Cloud", StringComparison.OrdinalIgnoreCase) >= 0 ||
               name.IndexOf("Water", StringComparison.OrdinalIgnoreCase) >= 0 ||
               name.IndexOf("Bulb", StringComparison.OrdinalIgnoreCase) >= 0 ||
               name.IndexOf("Decal", StringComparison.OrdinalIgnoreCase) >= 0 ||
               name.IndexOf("Road", StringComparison.OrdinalIgnoreCase) >= 0;
    }

    private static bool IsLikelyAtlasOrPalette(string matName, string texName)
    {
        string combined = $"{matName}|{texName}";
        return combined.IndexOf("Atlas", StringComparison.OrdinalIgnoreCase) >= 0 ||
               combined.IndexOf("Palette", StringComparison.OrdinalIgnoreCase) >= 0 ||
               combined.IndexOf("Polygon", StringComparison.OrdinalIgnoreCase) >= 0 ||
               combined.IndexOf("Generic_", StringComparison.OrdinalIgnoreCase) >= 0 ||
               combined.IndexOf("Synty", StringComparison.OrdinalIgnoreCase) >= 0 ||
               combined.IndexOf("LOW-POLY", StringComparison.OrdinalIgnoreCase) >= 0 ||
               combined.IndexOf("LPAP", StringComparison.OrdinalIgnoreCase) >= 0 ||
               combined.IndexOf("Trim", StringComparison.OrdinalIgnoreCase) >= 0 ||
               combined.IndexOf("Decal", StringComparison.OrdinalIgnoreCase) >= 0;
    }

    private static Material GetOrCreateMaterial(Material src, Texture baseMap, bool dualScale)
    {
        Texture bumpMap = src.HasProperty("_BumpMap") ? src.GetTexture("_BumpMap") : null;
        Color baseColor = src.HasProperty("_BaseColor")
            ? src.GetColor("_BaseColor")
            : (src.HasProperty("_Color") ? src.GetColor("_Color") : Color.white);
        Vector2 scale = src.HasProperty("_BaseMap") ? src.GetTextureScale("_BaseMap") : src.mainTextureScale;
        Vector2 offset = src.HasProperty("_BaseMap") ? src.GetTextureOffset("_BaseMap") : src.mainTextureOffset;
        Vector4 st = new Vector4(scale.x, scale.y, offset.x, offset.y);
        float smoothness = src.HasProperty("_Smoothness") ? src.GetFloat("_Smoothness") : 0.25f;
        float metallic = src.HasProperty("_Metallic") ? src.GetFloat("_Metallic") : 0f;
        float bumpScale = src.HasProperty("_BumpScale") ? src.GetFloat("_BumpScale") : 1f;

        var key = new MatKey(baseMap, bumpMap, baseColor, st, smoothness, metallic, bumpScale, dualScale);
        if (_cache.TryGetValue(key, out var cached) && cached != null)
            return cached;

        var m = new Material(_antiTileShader)
        {
            name = $"AntiTile_{(dualScale ? "Dual" : "Hex")}_{src.name}",
            globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack
        };
        m.SetTexture("_BaseMap", baseMap);
        m.SetTextureScale("_BaseMap", scale);
        m.SetTextureOffset("_BaseMap", offset);
        m.SetColor("_BaseColor", baseColor);
        m.SetFloat("_Smoothness", smoothness);
        m.SetFloat("_Metallic", metallic);
        m.SetFloat("_DualScale", dualScale ? 1f : 0f);
        m.SetFloat("_CellScale", dualScale ? 0.55f : 0.7f);
        m.SetFloat("_RotationStrength", 1f);
        m.SetFloat("_ScaleJitter", 0.14f);
        m.SetFloat("_Contrast", 5.5f);
        m.SetFloat("_WarpAmount", 0.22f);
        m.SetFloat("_MacroStrength", 0.45f);

        if (bumpMap != null)
        {
            m.SetTexture("_BumpMap", bumpMap);
            m.SetFloat("_BumpScale", bumpScale);
            m.SetFloat("_UseBumpMap", 1f);
        }
        else
        {
            m.SetFloat("_UseBumpMap", 0f);
        }

        _cache[key] = m;
        return m;
    }

    private static bool EnsureShader()
    {
        if (_antiTileShader != null) return true;
        _antiTileShader = Resources.Load<Shader>("Campaign/Look/AntiTileLit");
        return _antiTileShader != null;
    }
}
