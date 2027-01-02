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
    private static readonly Dictionary<(Texture, int, Color, int), Material> s_mats = new();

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

    /// <summary>Solid wall/corner/T/cross pieces (warehouse, office, bathroom) that should all share the same tan wall material instead of the door shader.</summary>
    public static bool IsSolidWallPiece(int id) =>
        id == TugWarehousePlan.Wall || id == TugWarehousePlan.Corner || id == 66 || id == 919 ||
        id == RoomRules.WallId || id == RoomRules.CornerId || id == RoomRules.TeeId ||
        id == RoomRules.BathWallId || id == RoomRules.BathCornerId || id == RoomRules.BathTeeId;

    /// <summary>Called for every piece a save puts back; does nothing to pieces without the mark.</summary>
    public static void Dress(PlacedObject po)
    {
        if (!IsOld(po) || po.data == null) return;
        s_old.Add(po);
        if (po.data.category == "Walls") Paint(po, IsSolidWallPiece(po.data.id) ? Wall : Door);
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
            Paint(po, IsSolidWallPiece(d.id) ? Wall : Door, true);
        }
        else if (d.category == "Parking") Paint(po, Road, true);
        else if (floor) Paint(po, Floor, true);
        else if (FloorLook(d.id) is int look and >= 0) Paint(po, look, true);
    }

    private const int Wall = 0, Door = 1, Floor = 2, Road = 3, Leaf = 4, Lines = 5;

    /// <summary>What else is worn in the player's building besides walls, foundations and asphalt: plain floor tiles like the floor, tiles with
    /// lines on them rubbed and dusty, and the metal that stands on the floor (barriers, door guards, stairs, chargers) rusty. -1 = stays clean.</summary>
    public static int FloorLook(int id)
    {
        switch (id)
        {
            case 34: case 200: return Floor;
            case 32: case 33: case 35: return Lines;                              // machine lane, walkway, shipping lane
            case 2: case 3: case 4: case 5: case 6: case 7: case 8: case 9:       // barriers and the guard round a rollup door
            case 24: case 25: case 26: case 27:                                   // fences
            case 65: case 920: case 1003: case 1004: case 1019: return Leaf;      // exit stairs, charger, the two stairs up, concrete steps
            default: return -1;
        }
    }

    /// <summary>Which old look a part of a door or window wall takes: the wall round the opening the wall's own, everything else that is solid
    /// (leaf, frame, rails) rust on its own colours. -1 = stays as it is: lamps, the door number (it has to be read), glass.</summary>
    public static int PartLook(string name, bool root, float height, bool wallColours, bool lit, bool glows, int queue)
    {
        if (!lit || glows || queue > 2500 || name.Contains("Light") || name.Contains("Bulb") || name.StartsWith("Truck") || name == "DoorNumber" || name == "Charging" || name == "DeadBattery" || name == "FullCharge") return -1;
        if (root || height >= 6f || name == "DoorParent") return Door;
        return wallColours && (name == "Over" || name == "Jamb") ? Door : Leaf;
    }

    private static void Paint(PlacedObject po, int kind, bool generic = false)
    {
        foreach (var r in po.GetComponentsInChildren<MeshRenderer>(true))
        {
            if (kind == Wall && r.transform != po.transform) continue;   // keep office window sills/rails/mullions in their own frame material
            if (r.name == WallSigns.Part) continue;
            var mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                var own = mats[i];
                if (own == null || own.shader == Shader || own.renderQueue > 2500) continue;
                int look = kind; float foot = 0f;
                if (kind == Leaf || kind == Lines)
                {
                    if (PartLook(r.gameObject.name, false, 0f, false, own.shader.name.EndsWith("Lit"), own.IsKeywordEnabled("_EMISSION"), own.renderQueue) < 0) continue;   // lamps, lane names
                }
                else if (kind == Door)
                {
                    look = PartLook(r.gameObject.name, r.transform == po.transform, r.bounds.size.y, own.mainTexture != null, own.shader.name.EndsWith("Lit"), own.IsKeywordEnabled("_EMISSION"), own.renderQueue);
                    if (look < 0) continue;
                    if (look == Door && r.transform != po.transform) foot = po.transform.InverseTransformPoint(r.transform.position).y;
                }
                mats[i] = Of(own, look, generic, foot);
            }
            r.sharedMaterials = mats;
        }
    }

    private static Shader s_shader;
    private static Shader Shader => s_shader != null ? s_shader : s_shader = Resources.Load<Shader>(Folder + "TugOld");
    private static Texture2D Tex(string name) => Resources.Load<Texture2D>(Folder + name);

    private static Material Of(Material own, int kind, bool generic, float foot)
    {
        var map = own.HasProperty("_BaseMap") ? own.GetTexture("_BaseMap") : own.HasProperty("_Albedo_Map") ? own.GetTexture("_Albedo_Map") : own.mainTexture;
        var key = (map != null ? map : Texture2D.whiteTexture, generic ? kind + 8 : kind, kind == Leaf && own.HasProperty("_BaseColor") ? own.GetColor("_BaseColor") : Color.white, Mathf.RoundToInt(foot * 100f));
        if (s_mats.TryGetValue(key, out var m) && m != null) return m;
        m = new Material(Shader) { name = "TugOld" + kind, globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack };
        m.SetTexture("_BaseMap", key.Item1);
        var b = TugWarehousePlan.Building;
        m.SetVector("_Rect", new Vector4(X(b.xMin), X(b.yMin), X(b.xMax - 1), X(b.yMax - 1)));
        m.SetFloat("_Mode", kind == Leaf ? 2 : kind >= Floor ? 1 : 0); m.SetFloat("_Foot", foot); m.SetFloat("_Keyed", kind == Door ? 1 : 0);
        m.SetFloat("_Generic", generic ? 1 : 0); m.SetFloat("_Painted", kind == Lines ? 1 : 0);
        if (kind < Floor) { m.SetTexture("_Front", Tex("TugFront")); m.SetTexture("_Side", Tex("TugWall")); m.SetTexture("_Inside", Tex("TugInside")); }
        else if (kind == Leaf) m.SetColor("_Tint", key.Item3);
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
