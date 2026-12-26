using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace GameCore.Building.Roof
{
    public class RoofDecor : MonoBehaviour
    {
        const string PrefabPath = "Prefabs/RoofAccessories";
        const string ShaftShaderPath = "Roof/SkylightShaft";
        const int Seed = 72831;
        const float SkylightFrameInset = 0.12f;
        const float ShaftSpread = 1.12f;
        const float ShaftBaseIntensity = 0.14f;
        const float ShaftMaxLength = 24f;

        private struct ClusterEntry
        {
            public RectInt cells;
            public Renderer[] renderers;
            public bool isSkylight;
        }

        private struct ShaftEntry
        {
            public Rect openingGrid;   // grid-local XZ metres
            public MeshFilter mf;
            public Mesh mesh;
        }

        private static readonly int ColorID = Shader.PropertyToID("_Color");
        private static readonly int IntensityID = Shader.PropertyToID("_Intensity");
        private static Light s_cachedSun;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { s_cachedSun = null; }

        readonly List<ClusterEntry> _clusters = new();
        readonly List<ShaftEntry> _shafts = new();
        readonly List<Rect> _skylightOpenings = new();
        GameObject _root, _shaftRoot, _prefab;
        Material _shaftMat;
        int _roofVersion = -1, _obstaclesHash;
        bool _shown;
        Vector3 _lastSunDir;
        float _lastShaftDrop = -1f;
        float _nextSunLookup;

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
            bool show = roof.Visible;
            if (_root != null && show != _shown) { _shown = show; _root.SetActive(show); }
            UpdateShafts(roof, show);
        }

        void OnDestroy()
        {
            ClearShafts();
            if (_shaftMat != null) { Destroy(_shaftMat); _shaftMat = null; }
        }

        void ClearShafts()
        {
            for (int i = 0; i < _shafts.Count; i++)
                if (_shafts[i].mesh != null) Destroy(_shafts[i].mesh);
            _shafts.Clear();
            if (_shaftRoot != null) { _shaftRoot.SetActive(false); Destroy(_shaftRoot); _shaftRoot = null; }
            _lastSunDir = Vector3.zero;
            _lastShaftDrop = -1f;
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
                return hash;
            }
        }

        void Rebuild(RoofService roof)
        {
            if (_root != null) { _root.SetActive(false); Destroy(_root); }
            ClearShafts();
            _clusters.Clear();
            _skylightOpenings.Clear();
            _prefab = _prefab != null ? _prefab : Resources.Load<GameObject>(PrefabPath);
            if (_prefab == null)
            {
                Debug.LogWarning("[RoofDecor] Missing Resources/Prefabs/RoofAccessories; run Tools > Roof > Build Roof Accessories.");
                roof.SetSkylightOpenings(null);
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
            foreach (var l in RoofLadders.All)
            {
                var cell = new Vector2Int(l.x, l.y) - RoofLadders.Dir(l.side);
                blocked.Add(new RectInt(cell.x - 2, cell.y - 2, 5, 5));
            }

            var models = new List<RoofDecorProp>();
            var props = new List<RoofDecorLayout.Prop>();
            var isSkylightModel = new List<bool>();
            foreach (Transform child in _prefab.transform)
            {
                // Ladders and electrical boxes require a wall or their own functional installation.
                if (child.name.Contains("Ladder |") || child.name.Contains("Electrical |")) continue;
                var model = child.GetComponent<RoofDecorProp>();
                if (model == null || model.size.x <= 0f || model.size.y <= 0f) continue;
                models.Add(model);
                isSkylightModel.Add(child.name.Contains("Skylight"));
                props.Add(new RoofDecorLayout.Prop { size = model.size, duct = child.name.Contains("Duct |") && child.name.Contains("straight") });
            }

            var layout = RoofDecorLayout.Create(mask, blocked, props, grid.CellSize, Seed);
            _root = new GameObject("Roof accessories") { layer = 2 };
            _root.transform.SetParent(transform, false);
            CoolingUnit.NotFloor(_root);

            foreach (var cluster in layout)
            {
                bool isSkylight = isSkylightModel[cluster.prop];
                var renderers = new List<Renderer>();
                for (int i = 0; i < cluster.count; i++)
                {
                    var go = Instantiate(models[cluster.prop].gameObject, _root.transform);
                    Vector2 offset = RoofDecorLayout.ItemOffset(cluster, i, grid.CellSize);
                    go.transform.position = new Vector3(grid.Origin.x + offset.x, roof.DeckWorldY, grid.Origin.z + offset.y);
                    go.transform.rotation = Quaternion.Euler(0f, cluster.rotated ? 90f : 0f, 0f);
                    var rends = go.GetComponentsInChildren<Renderer>(true);
                    if (isSkylight)
                    {
                        // Skylight prefabs are single merged meshes (curb + glazing): never cast opaque shadow blobs over their own opening.
                        for (int r = 0; r < rends.Length; r++)
                            if (rends[r] != null) rends[r].shadowCastingMode = ShadowCastingMode.Off;

                        float hw = Mathf.Max(0.15f, cluster.itemSize.x * 0.5f - SkylightFrameInset);
                        float hd = Mathf.Max(0.15f, cluster.itemSize.y * 0.5f - SkylightFrameInset);
                        _skylightOpenings.Add(Rect.MinMaxRect(offset.x - hw, offset.y - hd, offset.x + hw, offset.y + hd));
                    }
                    renderers.AddRange(rends);
                }
                _clusters.Add(new ClusterEntry { cells = cluster.cells, renderers = renderers.ToArray(), isSkylight = isSkylight });
            }

            roof.SetSkylightOpenings(_skylightOpenings);
            BuildShafts(roof);

            _shown = roof.Visible;
            _root.SetActive(_shown);
        }

        void BuildShafts(RoofService roof)
        {
            if (_skylightOpenings.Count == 0) return;
            EnsureShaftMaterial();
            if (_shaftMat == null) return;

            _shaftRoot = new GameObject("SkylightShafts") { layer = 2 };
            _shaftRoot.transform.SetParent(transform, false);
            CoolingUnit.NotFloor(_shaftRoot);

            for (int i = 0; i < _skylightOpenings.Count; i++)
            {
                var go = new GameObject($"SkylightShaft_{i}") { layer = 2 };
                go.transform.SetParent(_shaftRoot.transform, false);
                var mf = go.AddComponent<MeshFilter>();
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = _shaftMat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                var mesh = new Mesh { name = "SkylightShaft" };
                mesh.MarkDynamic();
                mf.sharedMesh = mesh;
                _shafts.Add(new ShaftEntry { openingGrid = _skylightOpenings[i], mf = mf, mesh = mesh });
            }
            UpdateShafts(roof, roof.Visible);
        }

        void EnsureShaftMaterial()
        {
            if (_shaftMat != null) return;
            var shader = Resources.Load<Shader>(ShaftShaderPath);
            if (shader == null)
            {
                Debug.LogWarning("[RoofDecor] Missing shader Resources/" + ShaftShaderPath);
                return;
            }
            _shaftMat = new Material(shader) { hideFlags = HideFlags.DontSave };
        }

        void UpdateShafts(RoofService roof, bool roofVisible)
        {
            if (_shaftRoot == null || _shafts.Count == 0 || _shaftMat == null) return;

            var sun = FindSun();
            float sunIntensity = sun != null && sun.isActiveAndEnabled ? sun.intensity : 0f;
            Vector3 sunDir = sun != null ? sun.transform.forward : Vector3.down;
            // Shafts point downward from the skylight (-Y component must be negative enough to enter the warehouse).
            float downDot = -sunDir.y;
            float elevT = Mathf.Clamp01(Mathf.InverseLerp(0.08f, 0.45f, downDot));
            float elevFade = elevT * elevT * (3f - 2f * elevT);
            float strength = Mathf.Clamp01(sunIntensity / 1.15f) * elevFade;

            bool show = roofVisible && sun != null && sun.isActiveAndEnabled && strength > 0.005f;
            if (_shaftRoot.activeSelf != show) _shaftRoot.SetActive(show);
            if (!show) return;

            var tint = sun.color;
            tint.a = 1f;
            _shaftMat.SetColor(ColorID, tint);
            _shaftMat.SetFloat(IntensityID, ShaftBaseIntensity * strength);

            float floorY = roof.Grid != null ? roof.Grid.Origin.y + 0.05f : 0.05f;
            float drop = Mathf.Clamp(roof.DeckWorldY - floorY, 0.5f, ShaftMaxLength);
            if (Vector3.Dot(sunDir, _lastSunDir) > 0.9998f && Mathf.Abs(drop - _lastShaftDrop) < 0.02f)
                return;

            _lastSunDir = sunDir;
            _lastShaftDrop = drop;

            // Horizontal shift along the sun ray for a vertical drop of `drop` metres.
            float invDown = 1f / Mathf.Max(0.25f, downDot);
            Vector3 rayOffset = sunDir * (drop * invDown);
            if (rayOffset.magnitude > ShaftMaxLength) rayOffset = rayOffset.normalized * ShaftMaxLength;
            float yTop = roof.DeckWorldY - 0.03f;
            float yBot = yTop - drop;
            Vector3 origin = roof.Grid.Origin;

            for (int i = 0; i < _shafts.Count; i++)
            {
                var entry = _shafts[i];
                if (entry.mesh == null) continue;
                FillShaftMesh(entry.mesh, origin, entry.openingGrid, yTop, yBot, rayOffset);
                entry.mf.sharedMesh = entry.mesh;
            }
        }

        private static readonly Vector3[] s_shaftVerts = new Vector3[16];
        private static readonly Vector3[] s_shaftNormals = new Vector3[16];
        private static readonly Vector2[] s_shaftUvs = new Vector2[16];
        private static readonly int[] s_shaftTris =
        {
            0, 1, 2, 0, 2, 3,
            4, 5, 6, 4, 6, 7,
            8, 9, 10, 8, 10, 11,
            12, 13, 14, 12, 14, 15
        };

        private static void FillShaftMesh(Mesh mesh, Vector3 gridOrigin, Rect opening, float yTop, float yBot, Vector3 rayOffset)
        {
            float cx = gridOrigin.x + opening.center.x;
            float cz = gridOrigin.z + opening.center.y;
            float hwTop = opening.width * 0.5f;
            float hdTop = opening.height * 0.5f;
            float hwBot = hwTop * ShaftSpread;
            float hdBot = hdTop * ShaftSpread;
            float bx = cx + rayOffset.x;
            float bz = cz + rayOffset.z;

            Vector3 t0 = new Vector3(cx - hwTop, yTop, cz - hdTop);
            Vector3 t1 = new Vector3(cx + hwTop, yTop, cz - hdTop);
            Vector3 t2 = new Vector3(cx + hwTop, yTop, cz + hdTop);
            Vector3 t3 = new Vector3(cx - hwTop, yTop, cz + hdTop);

            Vector3 b0 = new Vector3(bx - hwBot, yBot, bz - hdBot);
            Vector3 b1 = new Vector3(bx + hwBot, yBot, bz - hdBot);
            Vector3 b2 = new Vector3(bx + hwBot, yBot, bz + hdBot);
            Vector3 b3 = new Vector3(bx - hwBot, yBot, bz + hdBot);

            SetShaftFace(0, t0, t1, b1, b0);
            SetShaftFace(4, t1, t2, b2, b1);
            SetShaftFace(8, t2, t3, b3, b2);
            SetShaftFace(12, t3, t0, b0, b3);

            mesh.Clear();
            mesh.SetVertices(s_shaftVerts);
            mesh.SetNormals(s_shaftNormals);
            mesh.SetUVs(0, s_shaftUvs);
            mesh.SetTriangles(s_shaftTris, 0, false);
            mesh.RecalculateBounds();
        }

        private static void SetShaftFace(int i, Vector3 tA, Vector3 tB, Vector3 bB, Vector3 bA)
        {
            Vector3 n = Vector3.Cross(bA - tA, tB - tA).normalized;
            s_shaftVerts[i] = tA; s_shaftVerts[i + 1] = tB; s_shaftVerts[i + 2] = bB; s_shaftVerts[i + 3] = bA;
            s_shaftNormals[i] = n; s_shaftNormals[i + 1] = n; s_shaftNormals[i + 2] = n; s_shaftNormals[i + 3] = n;
            s_shaftUvs[i] = new Vector2(0f, 0f);
            s_shaftUvs[i + 1] = new Vector2(1f, 0f);
            s_shaftUvs[i + 2] = new Vector2(1f, 1f);
            s_shaftUvs[i + 3] = new Vector2(0f, 1f);
        }

        private Light FindSun()
        {
            if (RenderSettings.sun != null && RenderSettings.sun.type == LightType.Directional)
            {
                s_cachedSun = RenderSettings.sun;
                return s_cachedSun;
            }
            if (s_cachedSun != null && s_cachedSun.isActiveAndEnabled && s_cachedSun.type == LightType.Directional)
                return s_cachedSun;
            if (Time.unscaledTime < _nextSunLookup) return s_cachedSun;
            _nextSunLookup = Time.unscaledTime + 2f;

            Light best = null;
            foreach (var l in FindObjectsByType<Light>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (l.type != LightType.Directional) continue;
                if (best == null || l.intensity > best.intensity) best = l;
            }
            s_cachedSun = best;
            return best;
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
                    // Skylights never cast opaque shadows over their deck opening.
                    renderer.shadowCastingMode = (cluster.isSkylight || ghost) ? ShadowCastingMode.Off : ShadowCastingMode.On;
                    if (ghost) ghosts.Add(renderer);
                }
            }
        }
    }
}
