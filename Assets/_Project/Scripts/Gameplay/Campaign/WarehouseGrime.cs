using System.Collections.Generic;
using GameCore.Building.Roof;
using GameCore.Inventory;
using GameCore.Services;
using UnityEngine;

/// <summary>
/// An unknown company's warehouse looks as tired as Uncle Tug's (Mr Savage, 2026-12-27), and cleans up by itself as reputation grows.
/// Looks only: nothing is saved, nobody minds, no sanitation. Walls, foundations and asphalt wear it (<see cref="TugLook.Wear"/>);
/// how much shows is one global number in the TugOld shader.
/// </summary>
public class WarehouseGrime : MonoBehaviour
{
    /// <summary>The reputation at which the last of the dirt is gone ("Respected"). Something shinier above that: later.</summary>
    public const int CleanAt = 300;
    public static float Clean(int reputation) => Mathf.Clamp01(reputation / (float)CleanAt);

    private readonly HashSet<PlacedObject> _worn = new();
    private Texture2D _indoor;
    private int _roofVersion = -1;
    private float _next;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Make()
    {
        Shader.SetGlobalFloat("_WhClean", 0f);
        Shader.SetGlobalTexture("_WhWear", Resources.Load<Texture2D>("Campaign/Look/TugWear"));
        var go = new GameObject("WarehouseGrime") { hideFlags = HideFlags.HideInHierarchy };
        DontDestroyOnLoad(go);
        go.AddComponent<WarehouseGrime>();
        go.AddComponent<WarehouseDirt>();
        go.AddComponent<WarehouseFoliage>();
        go.AddComponent<LargeMeshAntiTiler>();
        go.AddComponent<WarehouseFrontSign>();
        go.AddComponent<WarehouseFrontSign>().Back = true;
    }

    private void Update()
    {
        if (Time.unscaledTime < _next || PlacementSystem.IsLoading) return;
        _next = Time.unscaledTime + 0.25f;
        Shader.SetGlobalFloat("_WhClean", ServiceLocator.TryGet<ReputationService>(out var rep) ? Clean(rep.Score) : 0f);
        Indoors();
        _worn.RemoveWhere(p => p == null);
        foreach (var po in PlacedObjectRegistry.All)
            if (po != null && po.data != null && _worn.Add(po)) TugLook.Wear(po);
    }

    /// <summary>The squares under a roof, as a picture the shader can ask: which face of a wall is inside.</summary>
    private void Indoors()
    {
        var roof = RoofService.Instance;
        if (roof == null || !roof.Built || roof.Grid == null || roof.Walls == null || (_indoor != null && roof.Version == _roofVersion)) return;
        _roofVersion = roof.Version;
        int w = roof.Walls.GetLength(0), h = roof.Walls.GetLength(1);
        if (_indoor == null || _indoor.width != w || _indoor.height != h)
            _indoor = new Texture2D(w, h, TextureFormat.R8, false, true) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        var px = new byte[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                px[y * w + x] = roof.HasRoofAt(new Vector2Int(x, y)) ? (byte)255 : roof.Walls[x, y] ? (byte)128 : (byte)0;
        _indoor.SetPixelData(px, 0); _indoor.Apply(false);
        var o = roof.Grid.Origin; float cell = roof.Grid.CellSize;
        Shader.SetGlobalTexture("_WhIndoor", _indoor);
        Shader.SetGlobalVector("_WhGrid", new Vector4(o.x, o.z, 1f / (w * cell), 1f / (h * cell)));
    }
}
