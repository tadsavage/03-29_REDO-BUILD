using System;
using System.Collections.Generic;
using GameCore.Economy;
using GameCore.Services;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GameCore.Building.Roof
{
    [Serializable]
    public class SkylightRecord
    {
        public int id, x, y, turns;
    }

    [Serializable]
    public class SkylightState
    {
        public int nextId = 1;
        public List<SkylightRecord> items = new();
    }

    /// <summary>
    /// The skylights the player puts on the roof (2026-12-25). Like the cooling units they are not grid objects. This is the list and where one
    /// may go; <see cref="SkylightService"/> keeps the pictures in step with it.
    /// </summary>
    public static class Skylights
    {
        public const int ItemId = 1017, Price = 6000;
        public const int Length = 2, Depth = 2;                       // squares
        public const float OpenWide = 2.2f, OpenDeep = 1.35f;         // the glass, metres
        public const string MoneyLine = "Skylights";

        static SkylightState s_state = new();
        public static int Version { get; private set; }

        public static IReadOnlyList<SkylightRecord> All => s_state.items;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Clear();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot() { SceneManager.sceneLoaded -= SceneLoaded; SceneManager.sceneLoaded += SceneLoaded; }

        static void SceneLoaded(Scene s, LoadSceneMode m) => Clear();

        public static void Clear() { s_state = new SkylightState(); Version++; }

        public static SkylightState Capture() => s_state;

        public static void Restore(SkylightState saved)
        {
            s_state = saved == null ? new SkylightState() : JsonUtility.FromJson<SkylightState>(JsonUtility.ToJson(saved));
            s_state.items ??= new();
            Version++;
        }

        public static SkylightRecord Get(int id) => s_state.items.Find(s => s.id == id);
        public static SkylightRecord NewRecord(RectInt rect, int turns) => new() { id = s_state.nextId++, x = rect.x, y = rect.y, turns = turns & 3 };
        public static void Add(SkylightRecord s) { s_state.items.Add(s); Version++; }
        public static void Remove(SkylightRecord s) { s_state.items.Remove(s); Version++; }
        public static void Moved() => Version++;

        public static RectInt Footprint(int x, int y) => new(x, y, Length, Depth);
        public static RectInt Footprint(SkylightRecord s) => Footprint(s.x, s.y);

        /// <summary>Why a skylight cannot go here, or null when it can.</summary>
        public static string Problem(RectInt rect, int ignoreId = 0)
        {
            var roof = RoofService.Instance;
            if (roof == null) return "It goes on the roof";
            bool wall = false; int roofed = 0;
            foreach (var c in rect.allPositionsWithin) { if (roof.HasRoofAt(c)) roofed++; else if (roof.HasWallAt(c)) wall = true; }
            if (roofed < rect.width * rect.height) return roofed > 0 && wall ? "Not on top of a wall" : "It goes on the roof";
            foreach (var s in s_state.items) if (s.id != ignoreId && Footprint(s).Overlaps(rect)) return "Another skylight is in the way";
            foreach (var u in CoolingService.Units) if (CoolingService.Footprint(u).Overlaps(rect)) return "A cooling unit is in the way";
            return null;
        }

        public static bool Overlaps(RectInt rect)
        {
            foreach (var s in s_state.items) if (Footprint(s).Overlaps(rect)) return true;
            return false;
        }

        /// <summary>The middle of the skylight, on the deck.</summary>
        public static Vector3 Top(RectInt rect)
        {
            var roof = RoofService.Instance; var g = roof.Grid;
            return new Vector3(g.Origin.x + (rect.x + rect.width * 0.5f) * g.CellSize, roof.DeckWorldY,
                               g.Origin.z + (rect.y + rect.height * 0.5f) * g.CellSize);
        }

        /// <summary>Where the light lands: straight under the skylight, on the floor or on the second floor deck. The sun stands overhead.</summary>
        public static Vector3 Landing(RectInt rect)
        {
            var top = Top(rect);
            var under = RoofService.Instance.Grid.WorldToCell(top);
            return new Vector3(top.x, SecondFloor.IsUnderDeck(under) ? SecondFloor.Top : SecondFloor.GroundTop, top.z);
        }

        /// <summary>The openings in the roof's shade, in metres from the grid origin. The sun stands straight overhead, so each opening sits
        /// right under its skylight.</summary>
        public static void Openings(List<Rect> into)
        {
            var roof = RoofService.Instance;
            if (roof == null || !roof.Built) return;
            var o = roof.Grid.Origin;
            foreach (var s in s_state.items)
            {
                var at = Landing(Footprint(s)) - o;
                var size = (s.turns & 1) == 0 ? new Vector2(OpenWide, OpenDeep) : new Vector2(OpenDeep, OpenWide);
                into.Add(new Rect(at.x - size.x * 0.5f, at.z - size.y * 0.5f, size.x, size.y));
            }
        }

        /// <summary>The building under it is gone. A building that is only open for the moment (a wall out, being extended) is not: the skylight
        /// waits, hidden, and is back when the roof is. Nor is a room built under it later: its walls hold it up, as with the cooling units.</summary>
        public static bool Lost(bool floor, bool wall) => !floor && !wall;

        public static int SellValue(MoneyService money) => money.CalculateRefund(Price);
    }

    /// <summary>Keeps the skylight pictures in step with the list, and sells one whose roof is gone.</summary>
    public class SkylightService : MonoBehaviour
    {
        const float RoofGraceSeconds = 6f;
        readonly Dictionary<int, Skylight> _views = new();
        readonly Dictionary<int, float> _noRoofSince = new();
        PlacementStateMachine _tools;
        int _version = -1, _roofVersion = -1;
        float _next;

        public static SkylightService Instance { get; private set; }
        public IEnumerable<Skylight> Views => _views.Values;
        public Skylight ViewOf(int id) => _views.TryGetValue(id, out var v) ? v : null;

        void Awake() => Instance = this;

        void LateUpdate()
        {
            var roof = RoofService.Instance;
            if (roof == null || !roof.Built || roof.Grid == null) return;
            bool slow = Time.unscaledTime >= _next;
            if (slow) _next = Time.unscaledTime + 0.5f;
            if (slow || _version != Skylights.Version || _roofVersion != roof.Version) Sync();
            _version = Skylights.Version; _roofVersion = roof.Version;
            if (slow) CheckRoofs(roof);
        }

        void Sync()
        {
            var gone = new List<int>();
            foreach (var kv in _views) if (kv.Value == null || Skylights.Get(kv.Key) != kv.Value.Record) gone.Add(kv.Key);
            foreach (var id in gone) { if (_views[id] != null) { _views[id].gameObject.SetActive(false); Destroy(_views[id].gameObject); } _views.Remove(id); }
            foreach (var s in Skylights.All)
            {
                if (_views.TryGetValue(s.id, out var v)) v.Seat();
                else if (Skylight.Create(s, transform) is { } made) _views[s.id] = made;
            }
        }

        // Not while something is in hand: a wall being moved is not a wall gone.
        void CheckRoofs(RoofService roof)
        {
            if (_tools == null) _tools = FindAnyObjectByType<PlacementStateMachine>();
            bool busy = _tools != null && _tools.HasToolInHand;
            for (int i = Skylights.All.Count - 1; i >= 0; i--)
            {
                var s = Skylights.All[i];
                bool roofed = true, lost = false;
                foreach (var c in Skylights.Footprint(s).allPositionsWithin)
                {
                    if (roof.HasRoofAt(c) || roof.HasWallAt(c)) continue;
                    roofed = false;
                    lost |= Skylights.Lost(roof.HasFloorAt(c), roof.HasWallAt(c));
                }
                var view = ViewOf(s.id); if (view != null) view.Roofed = roofed;
                if (!lost) { _noRoofSince.Remove(s.id); continue; }
                if (busy || !_noRoofSince.TryGetValue(s.id, out float since)) { _noRoofSince[s.id] = Time.unscaledTime; continue; }
                if (Time.unscaledTime - since < RoofGraceSeconds || !ServiceLocator.TryGet<MoneyService>(out var money) || money == null) continue;
                int pays = Skylights.SellValue(money);
                Skylights.Remove(s);
                _noRoofSince.Remove(s.id);
                money.Refund(pays, Skylights.MoneyLine);
                SystemsLogWindow.LogWarning($"A skylight had nothing left to stand on and was sold for ${pays:N0}.");
            }
        }

        public void SeeThroughWithRoof(HashSet<Renderer> ghosts)
        {
            var roof = RoofService.Instance;
            if (roof == null || ghosts.Count == 0) return;
            foreach (var v in _views.Values)
            {
                if (v == null) continue;
                foreach (var c in Skylights.Footprint(v.Record).allPositionsWithin)
                {
                    var chunk = roof.ChunkRendererAt(c);
                    if (chunk == null || !ghosts.Contains(chunk)) continue;
                    foreach (var r in v.Model) ghosts.Add(r);
                    break;
                }
            }
        }
    }
}
