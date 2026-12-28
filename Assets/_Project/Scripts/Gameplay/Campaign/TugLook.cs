using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The old look of Uncle Tug's warehouse: rust, stains, bricked-up door, cracked asphalt (2026-12-27). It belongs to the pieces that came with
/// the building: they carry <see cref="Tag"/> in PlacedObject.customData, so it is saved with them, and everything the player buys stays clean.
/// Pictures: python Art/Tools/tug_look.py. The dock door keeps its number in customData, so it is known by its place.
/// </summary>
public static class TugLook
{
    public const string Tag = "tug";
    private const string Folder = "Campaign/Look/";
    private static readonly HashSet<PlacedObject> s_old = new();
    private static readonly Dictionary<(Texture, int), Material> s_mats = new();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset() { s_old.Clear(); s_mats.Clear(); }

    public static bool IsOld(PlacedObject po) => po != null && po.customData == Tag;

    /// <summary>Old pieces that still stand.</summary>
    public static IEnumerable<PlacedObject> Old
    {
        get
        {
            s_old.RemoveWhere(p => p == null);
            foreach (var p in s_old) if (p.gameObject.activeInHierarchy) yield return p;
        }
    }

    public static int OldWalls { get { int n = 0; foreach (var p in Old) if (p.data != null && p.data.category == "Walls") n++; return n; } }

    /// <summary>What gets the mark when the building is made: its walls, floor and asphalt. The dock door is known by its place.</summary>
    public static bool Marks(int id, string category) => id != TugWarehousePlan.DockDoor && (category == "Walls" || category == "Parking" || id == TugWarehousePlan.Foundation);

    public static void Mark(PlacedObject po) { if (po == null || po.data == null || !Marks(po.data.id, po.data.category)) return; po.customData = Tag; Dress(po); }

    /// <summary>A wall the game itself swaps for another shape (a T, a window of an office) stays as old as it was.</summary>
    public static void Inherit(PlacedObject from, GameObject to)
    {
        if (!IsOld(from) || to == null) return;
        var po = to.GetComponent<PlacedObject>();
        if (po != null) { po.customData = Tag; Dress(po); }
    }

    /// <summary>Called for every piece a save puts back; does nothing to pieces without the mark.</summary>
    public static void Dress(PlacedObject po)
    {
        if (!IsOld(po) || po.data == null) return;
        s_old.Add(po);
        if (po.data.category == "Walls") Paint(po, po.data.id == TugWarehousePlan.Wall || po.data.id == TugWarehousePlan.Corner ? Wall : Door);
        else Paint(po, po.data.category == "Parking" ? Road : Floor);
    }

    /// <summary>Tug's own dock door, once the walls beside it are there.</summary>
    public static void DressDoor()
    {
        if (OldWalls == 0) return;
        foreach (var po in PlacedObjectRegistry.All)
            if (po != null && po.data != null && po.data.id == TugWarehousePlan.DockDoor && po.level == 0 && po.gridX == TugWarehousePlan.DoorX && po.gridY == TugWarehousePlan.Front) Paint(po, Door);
    }

    /// <summary>The same look for a piece of the player's own building (<see cref="WarehouseGrime"/>). No mark: it is not saved and takes
    /// no part in Tug's roof or yard. How much of it shows is the global _WhClean.</summary>
    public static void Wear(PlacedObject po)
    {
        if (po == null || po.data == null || IsOld(po)) return;
        var d = po.data;
        bool floor = d.objName != null && d.objName.StartsWith("Foundation");
        if (d.category == "Walls")
        {
            if (d.id == TugWarehousePlan.DockDoor && OldWalls > 0 && po.level == 0 && po.gridX == TugWarehousePlan.DoorX && po.gridY == TugWarehousePlan.Front) return;   // Tug's own: DressDoor
            Paint(po, d.id == TugWarehousePlan.Wall || d.id == TugWarehousePlan.Corner ? Wall : Door, true);
        }
        else if (d.category == "Parking") Paint(po, Road, true);
        else if (floor) Paint(po, Floor, true);
    }

    private const int Wall = 0, Door = 1, Floor = 2, Road = 3;

    private static void Paint(PlacedObject po, int kind, bool generic = false)
    {
        foreach (var r in po.GetComponentsInChildren<MeshRenderer>(true))
        {
            // Of a door only the wall round it, never the leaf, the lamps, the number.
            if (kind == Door && r.bounds.size.y < 6f && r.gameObject.name != "DoorParent" && r.transform != po.transform) continue;   // the piece itself always: an office window is half a wall high
            var mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                var own = mats[i];
                if (own == null || own.shader == Shader || own.renderQueue > 2500) continue;
                mats[i] = Of(own, kind, generic);
            }
            r.sharedMaterials = mats;
        }
    }

    private static Shader s_shader;
    private static Shader Shader => s_shader != null ? s_shader : s_shader = Resources.Load<Shader>(Folder + "TugOld");
    private static Texture2D Tex(string name) => Resources.Load<Texture2D>(Folder + name);

    private static Material Of(Material own, int kind, bool generic)
    {
        var map = own.HasProperty("_BaseMap") ? own.GetTexture("_BaseMap") : own.HasProperty("_Albedo_Map") ? own.GetTexture("_Albedo_Map") : own.mainTexture;
        var key = (map != null ? map : Texture2D.whiteTexture, generic ? kind + 4 : kind);
        if (s_mats.TryGetValue(key, out var m) && m != null) return m;
        m = new Material(Shader) { name = "TugOld" + kind, globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack };
        m.SetTexture("_BaseMap", key.Item1);
        var b = TugWarehousePlan.Building;
        m.SetVector("_Rect", new Vector4(X(b.xMin), X(b.yMin), X(b.xMax - 1), X(b.yMax - 1)));
        m.SetFloat("_Mode", kind >= Floor ? 1 : 0); m.SetFloat("_Keyed", kind == Door ? 1 : 0);
        m.SetFloat("_Generic", generic ? 1 : 0);
        if (kind < Floor) { m.SetTexture("_Front", Tex("TugFront")); m.SetTexture("_Side", Tex("TugWall")); m.SetTexture("_Inside", Tex("TugInside")); }
        else
        {
            m.SetTexture("_Dirt", Tex(kind == Road ? "TugAsphalt" : "TugFloor"));
            m.SetVector("_Size", new Vector4(16, 8, kind == Road ? 12 : 10, 9));
            m.SetColor("_Tint", kind == Road ? Color.white : new Color(1.02f, 0.98f, 0.9f));
        }
        return s_mats[key] = m;
    }

    /// <summary>World x (or z) of the middle of a square.</summary>
    public static float X(float cell) => -66.3f + (cell + 0.5f) * 1.325f;
}
