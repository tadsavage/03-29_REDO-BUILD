using System.Collections.Generic;
using System.Linq;
using GameCore.Build;
using GameCore.Economy;
using GameCore.Services;
using UnityEngine;

/// <summary>
/// Uncle Tug's warehouse as a starting save: <see cref="Load"/> puts the ready building into the running game. The save is GENERATED: change
/// <see cref="TugWarehousePlan"/>, start a new company, then Tools > Campaign > Build Tug's Warehouse (in Play). Everything is placed with the
/// normal build commands, so it is the same as if the player had built it.
/// </summary>
public static class TugWarehouse
{
    public const string Resource = "Campaign/TugWarehouse";
    /// <summary>What the player starts with. First guess, to be tuned with the campaign.</summary>
    public const int StartCash = 60000;

    /// <summary>Set by the title menu just before it loads the game scene: start in Tug's building. Never saved, so it cannot send a later game there.</summary>
    public static bool EnterNext;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void ResetStatics() => EnterNext = false;

    /// <summary>Asked once by the game when it starts: true = came through the Tutorial page.</summary>
    public static bool TakeEntry() { bool enter = EnterNext; EnterNext = false; return enter; }

    public static bool Load()
    {
        var asset = Resources.Load<TextAsset>(Resource);
        var system = Object.FindAnyObjectByType<PlacementSystem>();
        if (asset == null || system == null) { Debug.LogWarning("[TugWarehouse] No starting save or no game to load it into."); return false; }
        system.DeserializeFromJson(asset.text);
        // The first thing the player sees: the front with the sign, the door and the junk.
        var cam = Object.FindAnyObjectByType<FreeLookCamera>();
        if (cam != null) cam.SetState(new CameraSaveData { focusPoint = new Vector3(9, 3, 24), yaw = -20, pitch = 22, distance = 38 });
        return true;
    }

#if UNITY_EDITOR
    [UnityEditor.MenuItem("Tools/Campaign/Load Tug's Warehouse (in Play)")] private static void LoadMenu() => Load();
    [UnityEditor.MenuItem("Tools/Campaign/Load Tug's Warehouse (in Play)", true)] private static bool CanLoad() => Application.isPlaying;
    [UnityEditor.MenuItem("Tools/Campaign/Build Tug's Warehouse (in Play, new company)")] private static void BuildMenu() => Debug.LogWarning(Build());
    [UnityEditor.MenuItem("Tools/Campaign/Build Tug's Warehouse (in Play, new company)", true)] private static bool CanBuild() => Application.isPlaying;

    /// <summary>Builds everything on the empty property. Returns what was placed and what was refused.</summary>
    public static string Build()
    {
        var grid = SceneLookup.Grid; var validator = SceneLookup.Validator(); var finalizer = SceneLookup.Finalizer();
        var fsm = Object.FindAnyObjectByType<PlacementStateMachine>();
        var menu = Object.FindAnyObjectByType<BuildMenuUI>();
        if (grid == null || validator == null || finalizer == null || fsm == null || menu == null || !ServiceLocator.TryGet<MoneyService>(out var money)) return "The game is not ready yet.";
        if (PlacedObjectRegistry.All.Any(p => p != null && p.data != null && p.data.id == TugWarehousePlan.Foundation)) return "The property is not empty: start a new company first.";
        var registry = menu.registry;
        money.RestoreCapital(5000000);

        int placed = 0; var refused = new List<string>();
        GameObject Put(TugWarehousePlan.Item it, bool lowest = false)
        {
            var data = registry.GetByID(it.Id);
            if (data == null) { refused.Add(it.Id + " unknown"); return null; }
            float deg = it.Rot * 90f;
            var cells = data.GetFootprintOffsets(-deg);
            var root = new Vector2Int(it.X, it.Y);
            if (lowest) root -= new Vector2Int(cells.Min(c => c.x), cells.Min(c => c.y));
            if (!validator.IsValidPlacement(root, cells, data)) { refused.Add($"{data.objName} at {root.x},{root.y}"); return null; }
            fsm.History.Push(new PlaceCommand(grid, finalizer, root, cells, data, deg, money));
            placed++;
            var made = grid.GetObjectsInCell(root)?.LastOrDefault(e => e.data == data).instance;
            if (made != null) TugLook.Mark(made.GetComponent<PlacedObject>());
            return made;
        }
        void All(IEnumerable<TugWarehousePlan.Item> items) { foreach (var i in items) Put(i); }

        All(TugWarehousePlan.Paving()); All(TugWarehousePlan.Ground()); All(TugWarehousePlan.Walls()); All(TugWarehousePlan.LaneSquares()); All(TugWarehousePlan.Yard()); All(TugWarehousePlan.Weeds());
        TugLook.DressDoor();

        var detector = Object.FindAnyObjectByType<RackCollectionDetector>();
        if (detector != null) detector.enabled = false;   // the addresses come from the plan: no setup window
        foreach (var r in TugWarehousePlan.Racks())
        {
            var po = Put(r, lowest: true)?.GetComponent<PlacedObject>();
            if (po == null) continue;
            RackSaveCodec.RestoreOnto(po, r.Rack); po.customData = r.Rack;
        }
        if (detector != null) detector.enabled = true;
        Object.FindAnyObjectByType<AisleInitializer>()?.RefreshAllRackLabelsAfterLoad();

        void Room(RoomType type, RectInt rect, Vector2Int door)
        {
            var furniture = Furnish(type, rect, door);
            if (furniture == null) { refused.Add("no furniture layout for " + type); return; }
            fsm.History.Push(new BuildRoomCommand(grid, finalizer, money, registry, BuildRoomCommand.Plan(grid, type, rect, door, furniture)));
            placed++;
        }
        Room(RoomType.BuyerOffice, TugWarehousePlan.Office, TugWarehousePlan.OfficeDoor);
        Room(RoomType.BreakRoom, TugWarehousePlan.BreakRoom, TugWarehousePlan.BreakDoor);
        Room(RoomType.DingyBathroom, TugWarehousePlan.Bathroom, TugWarehousePlan.BathDoor);

        All(TugWarehousePlan.Inside()); All(TugWarehousePlan.Machines());
        GameCore.Building.Roof.RoofService.Instance?.RebuildInstant();
        string no = RoofLadders.Problem(TugWarehousePlan.LadderWall, 0);
        if (no == null) { RoofLadders.Add(RoofLadders.New(TugWarehousePlan.LadderWall, 0)); placed++; } else refused.Add("roof ladder: " + no);
        return $"Tug's warehouse: {placed} placed, {refused.Count} refused{(refused.Count > 0 ? ": " + string.Join("; ", refused.Take(12)) : "")}.";
    }

    /// <summary>The room's own furniture on the first squares that leave it usable.</summary>
    public static List<RoomRecord.Piece> Furnish(RoomType type, RectInt rect, Vector2Int door)
    {
        var ids = RoomRules.Comes(type, rect.width, rect.height);
        var done = new List<(int id, Vector2Int at, int turns)>();
        bool Next(int i)
        {
            if (i == ids.Length) return true;
            for (int y = rect.yMax - 2; y > rect.yMin; y--)
                for (int x = rect.xMin + 1; x < rect.xMax - 1; x++)
                    for (int t = 0; t < 4; t++)
                    {
                        var at = new Vector2Int(x, y);
                        if (ids[i] == RoomRules.DeskId)   // lies in front of the chair
                        {
                            var chair = done.Find(d => d.id == RoomRules.ChairId);
                            if (at != chair.at + RoomRules.Front(chair.turns) || t != chair.turns) continue;
                        }
                        if (RoomRules.IsWallPiece(ids[i]) && RoomRules.WallTurns(rect, door, ids[i], at, t, type) != t) continue;
                        done.Add((ids[i], at, t));
                        if (RoomRules.LayoutAllowed(rect, door, done, type) && Next(i + 1)) return true;
                        done.RemoveAt(done.Count - 1);
                    }
            return false;
        }
        return Next(0) ? done.Select(d => new RoomRecord.Piece(d.id, d.at.x, d.at.y, d.turns)).ToList() : null;
    }

    /// <summary>Writes the running game out as the starting save, without anything that belongs to the player's own settings.</summary>
    [UnityEditor.MenuItem("Tools/Campaign/Store As Tug's Starting Save (in Play)")]
    public static void Store()
    {
        var system = Object.FindAnyObjectByType<PlacementSystem>();
        var save = JsonUtility.FromJson<SaveData>(system.SerializeToJson());
        var plain = new SaveData();
        save.saveName = "Tug Dudley Warehousing"; save.money = StartCash; save.spentToday = 0; save.time = new TimeSnapshot();
        save.playtestState = null; save.devSettings = plain.devSettings; save.lastSessionLineup = plain.lastSessionLineup;
        save.gameVolume = plain.gameVolume; save.musicVolume = plain.musicVolume; save.graphicsPreset = plain.graphicsPreset; save.difficulty = plain.difficulty;
        save.resolutionIndex = plain.resolutionIndex; save.screenWidth = plain.screenWidth; save.screenHeight = plain.screenHeight;
        string dir = System.IO.Path.Combine(Application.dataPath, "_Project/Resources/Campaign");
        System.IO.Directory.CreateDirectory(dir);
        System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "TugWarehouse.json"), JsonUtility.ToJson(save));
        Debug.LogWarning($"[TugWarehouse] Stored: {save.placedObjects.Count} pieces, {save.rooms.Count} rooms. Unity picks the file up when Play ends.");
    }
#endif
}
