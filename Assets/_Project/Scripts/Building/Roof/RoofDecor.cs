using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace GameCore.Building.Roof
{
    public class RoofDecor : MonoBehaviour
    {
        const string PrefabPath = "Prefabs/RoofAccessories";
        const int Seed = 72831;
        readonly List<(RectInt cells, Renderer[] renderers)> _clusters = new();
        GameObject _root, _prefab;
        int _roofVersion = -1, _obstaclesHash;
        bool _shown;

        /// <summary>The squares of the roof that are spoken for (accessories, cooling units, skylights, ladders); goes with <see cref="Version"/>.</summary>
        public static readonly List<RectInt> Taken = new();
        public static int Version { get; private set; }

        /// <summary>What it put on the roof, a set of renderers for each cluster.</summary>
        public IEnumerable<Renderer[]> Pieces { get { foreach (var c in _clusters) yield return c.renderers; } }

        void LateUpdate()
        {
            var roof = RoofService.Instance;
            if (roof == null || !roof.Built || roof.Grid == null) return;
            int obstacles = ObstaclesHash();
            if (_roofVersion != roof.Version || _obstaclesHash != obstacles)
            {
                _roofVersion = roof.Version;
                _obstaclesHash = obstacles;
                Rebuild(roof);
            }
            bool show = roof.Visible && !TugRoof.Covers;
            if (_root != null && show != _shown) { _shown = show; _root.SetActive(show); }
        }

        static int ObstaclesHash()
        {
            unchecked
            {
                int hash = 17;
                foreach (var u in CoolingService.Units)
                    hash = ((hash * 31 + u.x) * 31 + u.y) * 31 + u.turns;
                foreach (var l in RoofLadders.All)
                    hash = ((hash * 31 + l.x) * 31 + l.y) * 31 + l.side;
                return hash * 31 + Skylights.Version;
            }
        }

        void Rebuild(RoofService roof)
        {
            if (_root != null) { _root.SetActive(false); Destroy(_root); }
            _clusters.Clear();
            Taken.Clear(); Version++;
            _prefab = _prefab != null ? _prefab : Resources.Load<GameObject>(PrefabPath);
            if (_prefab == null)
            {
                Debug.LogWarning("[RoofDecor] Missing Resources/Prefabs/RoofAccessories; run Tools > Roof > Build Roof Accessories.");
                return;
            }

            var grid = roof.Grid;
            var mask = new bool[grid.Width, grid.Height];
            for (int x = 0; x < grid.Width; x++)
                for (int y = 0; y < grid.Height; y++)
                    mask[x, y] = roof.HasRoofAt(new Vector2Int(x, y));

            var blocked = new List<RectInt>();
            foreach (var u in CoolingService.Units)
            {
                var b = CoolingService.Footprint(u);
                blocked.Add(new RectInt(b.xMin - 2, b.yMin - 2, b.width + 4, b.height + 4));
            }
            // Nothing on a skylight, or between the sun and the patch it throws on the floor.
            foreach (var s in Skylights.All)
            {
                var b = Skylights.Footprint(s);
                blocked.Add(new RectInt(b.xMin - 1, b.yMin - 1, b.width + 2, b.height + 2));
                var at = grid.WorldToCell(Skylights.Landing(b));
                blocked.Add(new RectInt(at.x - 1, at.y - 1, 3, 3));
            }
            foreach (var l in RoofLadders.All)
            {
                var cell = new Vector2Int(l.x, l.y) - RoofLadders.Dir(l.side);
                blocked.Add(new RectInt(cell.x - 2, cell.y - 2, 5, 5));
            }

            Taken.AddRange(blocked);
            var models = new List<RoofDecorProp>();
            var props = new List<RoofDecorLayout.Prop>();
            foreach (Transform child in _prefab.transform)
            {
                // Ladders and electrical boxes require a wall or their own functional installation.
                if (child.name.Contains("Ladder |") || child.name.Contains("Electrical |")) continue;
                if (child.name.Contains("Skylight")) continue;   // the player buys those now (2026-12-25)
                var model = child.GetComponent<RoofDecorProp>();
                if (model == null || model.size.x <= 0f || model.size.y <= 0f) continue;
                models.Add(model);
                props.Add(new RoofDecorLayout.Prop { size = model.size, duct = child.name.Contains("Duct |") && child.name.Contains("straight") });
            }

            var layout = RoofDecorLayout.Create(mask, blocked, props, grid.CellSize, Seed);
            _root = new GameObject("Roof accessories") { layer = 2 };
            _root.transform.SetParent(transform, false);
            CoolingUnit.NotFloor(_root);
            foreach (var cluster in layout)
            {
                var renderers = new List<Renderer>();
                for (int i = 0; i < cluster.count; i++)
                {
                    var go = Instantiate(models[cluster.prop].gameObject, _root.transform);
                    Vector2 offset = RoofDecorLayout.ItemOffset(cluster, i, grid.CellSize);
                    go.transform.position = new Vector3(grid.Origin.x + offset.x, roof.DeckWorldY, grid.Origin.z + offset.y);
                    go.transform.rotation = Quaternion.Euler(0f, cluster.rotated ? 90f : 0f, 0f);
                    renderers.AddRange(go.GetComponentsInChildren<Renderer>(true));
                }
                _clusters.Add((cluster.cells, renderers.ToArray()));
                Taken.Add(cluster.cells);
            }
            _shown = roof.Visible && !TugRoof.Covers;
            _root.SetActive(_shown);
        }

        public void SeeThroughWithRoof(HashSet<Renderer> ghosts)
        {
            var roof = RoofService.Instance;
            if (roof == null) return;
            foreach (var cluster in _clusters)
            {
                bool ghost = false;
                foreach (var cell in cluster.cells.allPositionsWithin)
                {
                    var chunk = roof.ChunkRendererAt(cell);
                    if (chunk == null || !ghosts.Contains(chunk)) continue;
                    ghost = true;
                    break;
                }
                foreach (var renderer in cluster.renderers)
                {
                    if (renderer == null) continue;
                    renderer.shadowCastingMode = ghost ? ShadowCastingMode.Off : ShadowCastingMode.On;
                    if (ghost) ghosts.Add(renderer);
                }
            }
        }
    }
}
