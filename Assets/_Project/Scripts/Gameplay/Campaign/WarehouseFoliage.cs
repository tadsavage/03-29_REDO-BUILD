using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Ties grass, trees, shrubs, plants, vines, and flowerbeds to the company's reputation via the global _WhClean
/// set by <see cref="WarehouseGrime"/> (2026-12-29): dead/brown/sparse at reputation 0, regrowing in patchy green
/// spots in the middle, and lush, vibrant, and blooming at 300. Swaps onto a cached FoliageLife material at runtime
/// without modifying any prefabs or shared palette assets on disk.
/// </summary>
public class WarehouseFoliage : MonoBehaviour
{
    public const int KindGrass = 0, KindTree = 1, KindFlowerbed = 2;

    private readonly HashSet<PlacedObject> _done = new();
    private readonly HashSet<Renderer> _sceneDone = new();
    private readonly Dictionary<(Texture, Color, int, bool), Material> _mats = new();
    private Shader _shader;
    private float _next;
    private float _nextScene;

    /// <summary>Foliage kind for a placed item id, or -1 if it is not foliage.</summary>
    public static int KindForId(int id)
    {
        switch (id)
        {
            case 40: case 41: case 42: case 43:       // grd_Grass1..4
            case 71: case 72: case 73:                // veg_GrassReed, veg_GrassReg, veg_GrassStalk
            case 932:                                 // g2_Grass (only Dio_Grass submesh)
                return KindGrass;
            case 70: case 74: case 76: case 77: case 78: case 79:   // trees, shrub, vine
            case 970:                                 // OfficePlant
                return KindTree;
            case 38:                                  // grd_Flowerbed
                return KindFlowerbed;
            default:
                return -1;
        }
    }

    private void Update()
    {
        if (Time.unscaledTime < _next || PlacementSystem.IsLoading) return;
        _next = Time.unscaledTime + 0.5f;
        if (!EnsureShader()) return;

        _done.RemoveWhere(p => p == null);
        foreach (var po in PlacedObjectRegistry.All)
        {
            if (po == null || po.data == null || !_done.Add(po)) continue;
            int kind = KindForId(po.data.id);
            if (kind >= 0) Dress(po.gameObject, kind, po.data.id == 932, po.data.id == 970);
        }

        if (Time.unscaledTime >= _nextScene)
        {
            _nextScene = Time.unscaledTime + 2f;
            DressSceneFoliage();
        }
    }

    private void DressSceneFoliage()
    {
        _sceneDone.RemoveWhere(r => r == null);
        foreach (var r in FindObjectsByType<MeshRenderer>())
        {
            if (r == null || _sceneDone.Contains(r)) continue;
            var mats = r.sharedMaterials;
            bool changed = false;
            for (int i = 0; i < mats.Length; i++)
            {
                var m = mats[i];
                if (m == null || m.shader == _shader || m.renderQueue > 2500) continue;
                int kind = KindForMaterialName(m.name);
                if (kind < 0) continue;
                mats[i] = Of(m, kind);
                changed = true;
            }
            if (changed)
            {
                r.sharedMaterials = mats;
                _sceneDone.Add(r);
            }
        }
    }

    private static int KindForMaterialName(string matName)
    {
        if (string.IsNullOrEmpty(matName)) return -1;
        if (matName.Contains("Neighborhood_Grass") || matName.Contains("Dio_Grass")) return KindGrass;
        if (matName.Contains("PalettesVegetationPackFree")) return KindTree;
        return -1;
    }

    private void Dress(GameObject go, int kind, bool onlyDioGrass, bool clayPot = false)
    {
        foreach (var r in go.GetComponentsInChildren<MeshRenderer>(true))
        {
            var mats = r.sharedMaterials;
            bool changed = false;
            for (int i = 0; i < mats.Length; i++)
            {
                var m = mats[i];
                if (m == null || m.shader == _shader || m.renderQueue > 2500) continue;
                if (onlyDioGrass && !m.name.Contains("Dio_Grass")) continue;
                mats[i] = Of(m, kind, clayPot);
                changed = true;
            }
            if (changed) r.sharedMaterials = mats;
        }
    }

    private bool EnsureShader()
    {
        if (_shader != null) return true;
        _shader = Resources.Load<Shader>("Campaign/Look/FoliageLife");
        return _shader != null;
    }

    private Material Of(Material own, int kind, bool clayPot = false)
    {
        // Support URP (_BaseMap), Synty/Generic_Basic (_Albedo_Map), and legacy (_MainTex)
        Texture map = own.HasProperty("_BaseMap") ? own.GetTexture("_BaseMap") : null;
        if (map == null && own.HasProperty("_Albedo_Map")) map = own.GetTexture("_Albedo_Map");
        if (map == null && own.HasProperty("_MainTex")) map = own.GetTexture("_MainTex");
        if (map == null) map = own.mainTexture;

        var col = own.HasProperty("_BaseColor") ? own.GetColor("_BaseColor") : (own.HasProperty("_Color") ? own.GetColor("_Color") : Color.white);
        var key = (map != null ? map : Texture2D.whiteTexture, col, kind, clayPot);
        if (_mats.TryGetValue(key, out var cached) && cached != null) return cached;

        var m = new Material(_shader)
        {
            name = $"FoliageLife_{kind}_{(clayPot ? "Clay_" : "")}{own.name}",
            globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack
        };
        m.SetTexture("_BaseMap", key.Item1);
        m.SetColor("_BaseColor", col);
        m.SetFloat("_FoliageKind", kind);
        m.SetFloat("_ClayPot", clayPot ? 1f : 0f);
        if (own.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", own.GetFloat("_Smoothness"));
        return _mats[key] = m;
    }
}
