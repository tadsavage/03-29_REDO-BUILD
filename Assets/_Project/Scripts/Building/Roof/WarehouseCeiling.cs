using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace GameCore.Building.Roof
{
    /// <summary>
    /// Procedural underside warehouse ceiling matching the Hanna-Barbera / illustrative gouache style of TugInside.png (2027-01-01):
    ///   - painted corrugated metal deck (TugCeiling.png) facing down,
    ///   - open-web steel bar-joist rafters & primary girders,
    ///   - seldom red fire-sprinkler pipe runs & grey electrical conduit with junction boxes,
    ///   - exact rectangular openings & framed well collars under every placed <see cref="Skylight"/> so the
    ///     existing light shafts, dust particles, and floor pools shine straight through.
    /// Follows <see cref="RoofService.Visible"/> and rebuilds automatically on roof or skylight changes.
    /// Zero colliders, Ignore Raycast layer, ShadowCastingMode.Off.
    /// </summary>
    public class WarehouseCeiling : MonoBehaviour
    {
        public static WarehouseCeiling Instance { get; private set; }

        // Heights relative to RoofService.DeckWorldY
        private const float DeckDrop = 0.08f;          // corrugated deck face below roof deck top
        private const float JoistDepth = 0.44f;        // open-web bar-joist depth
        private const float JoistSpacing = 3;          // cells between bar joists (along X)
        private const float GirderDepth = 0.56f;       // primary girder depth
        private const float GirderSpacing = 8;         // cells between primary girders (along Z)
        private const float DeckUvMeters = 6.5f;       // world-space size of one TugCeiling.png tile

        private const int SubDeck = 0;
        private const int SubSteel = 1;
        private const int SubPipe = 2;
        private const int SubConduit = 3;
        private const int SubWell = 4;
        private const int SubBrass = 5;
        private const int SubCount = 6;

        /// <summary>World-space nozzle positions of every pendant sprinkler head along the red pipes.</summary>
        public static readonly List<Vector3> SprinklerHeads = new();
        public static float CeilingDeckY { get; private set; }

        private GameObject _go;
        private MeshFilter _mf;
        private MeshRenderer _mr;
        private Mesh _mesh;
        private Material[] _mats;
        private ParticleSystem _dust;
        private ParticleSystemRenderer _dustRenderer;
        private Material _dustMat;
        private readonly Vector4[] _skylightBuf = new Vector4[16];

        private static readonly int IdSkylights = Shader.PropertyToID("_WhSkylights");
        private static readonly int IdSkylightCount = Shader.PropertyToID("_WhSkylightCount");
        private static readonly int IdCeilDeckY = Shader.PropertyToID("_WhCeilDeckY");

        private int _roofVersion = -1;
        private int _skyVersion = -1;
        private bool _lastVisible;
        private bool _hasDeck;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Instance = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            Ensure();
        }

        private static void OnSceneLoaded(Scene s, LoadSceneMode m) => Ensure();

        private static void Ensure()
        {
            if (Instance != null) return;
            if (SceneLookup.Grid == null) return;
            var go = new GameObject("WarehouseCeiling") { layer = 2 };
            Instance = go.AddComponent<WarehouseCeiling>();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (_mesh != null) Destroy(_mesh);
            if (_mats != null)
                foreach (var m in _mats) if (m != null) Destroy(m);
            if (_dustMat != null) Destroy(_dustMat);
        }

        private void LateUpdate()
        {
            var roof = RoofService.Instance;
            if (roof == null || !roof.Built || roof.Grid == null)
            {
                if (_mr != null && _mr.enabled) _mr.enabled = false;
                if (_dust != null && _dust.gameObject.activeSelf) _dust.gameObject.SetActive(false);
                return;
            }

            if (_roofVersion != roof.Version || _skyVersion != Skylights.Version)
            {
                _roofVersion = roof.Version;
                _skyVersion = Skylights.Version;
                Rebuild(roof);
            }

            bool vis = _hasDeck && roof.Visible;
            if (_mr != null && vis != _lastVisible)
            {
                _lastVisible = vis;
                _mr.enabled = vis;
                if (_dust != null) _dust.gameObject.SetActive(vis);
            }
        }

        private bool EnsureObjects()
        {
            if (_go != null) return true;
            var shader = Resources.Load<Shader>("Campaign/Look/CeilingDeck");
            if (shader == null) return false;

            var tex = Resources.Load<Texture2D>("Campaign/Look/TugCeiling");
            _mats = new Material[SubCount];
            // Darker, moodier corrugated deck recessed above subdued warm-grey open-web rafters
            _mats[SubDeck] = MakeMat(shader, "CeilingDeck", tex != null ? tex : Texture2D.whiteTexture, new Color(0.68f, 0.66f, 0.63f), 0.24f);
            _mats[SubSteel] = MakeMat(shader, "CeilingSteel", Texture2D.whiteTexture, new Color(0.68f, 0.66f, 0.62f), 0.36f);
            _mats[SubPipe] = MakeMat(shader, "CeilingSprinklerPipe", Texture2D.whiteTexture, new Color(0.54f, 0.15f, 0.12f), 0.38f);
            _mats[SubConduit] = MakeMat(shader, "CeilingConduit", Texture2D.whiteTexture, new Color(0.36f, 0.39f, 0.40f), 0.36f);
            _mats[SubWell] = MakeMat(shader, "CeilingSkylightWell", Texture2D.whiteTexture, new Color(0.88f, 0.87f, 0.83f), 0.66f);
            _mats[SubBrass] = MakeMat(shader, "CeilingSprinklerBrass", Texture2D.whiteTexture, new Color(0.76f, 0.58f, 0.25f), 0.58f);

            _go = new GameObject("CeilingMesh") { layer = 2 };
            _go.transform.SetParent(transform, false);
            _mf = _go.AddComponent<MeshFilter>();
            _mr = _go.AddComponent<MeshRenderer>();
            _mr.sharedMaterials = _mats;
            _mr.shadowCastingMode = ShadowCastingMode.Off;
            _mr.receiveShadows = false;
            _mesh = new Mesh { name = "WarehouseCeiling" };
            _mf.sharedMesh = _mesh;

            EnsureDustSystem();
            return true;
        }

        private void EnsureDustSystem()
        {
            if (_dust != null) return;
            var dShader = Resources.Load<Shader>("Campaign/Look/CeilingDust");
            if (dShader == null) return;
            _dustMat = new Material(dShader) { name = "CeilingDustMat" };

            var dgo = new GameObject("CeilingDust") { layer = 2 };
            dgo.transform.SetParent(transform, false);
            _dust = dgo.AddComponent<ParticleSystem>();
            _dust.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = _dust.main;
            main.loop = true;
            main.prewarm = true;
            main.duration = 12f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(9f, 16f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.02f, 0.09f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.045f, 0.115f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.88f, 0.86f, 0.80f, 0.9f), new Color(0.68f, 0.70f, 0.74f, 0.75f));
            main.maxParticles = 260;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.useUnscaledTime = true;
            main.gravityModifier = 0.002f;

            var em = _dust.emission;
            em.rateOverTime = 22f;

            var shape = _dust.shape;
            shape.shapeType = ParticleSystemShapeType.Box;

            var vel = _dust.velocityOverLifetime;
            vel.enabled = true;
            vel.x = new ParticleSystem.MinMaxCurve(-0.08f, 0.08f);
            vel.y = new ParticleSystem.MinMaxCurve(-0.05f, 0.01f);
            vel.z = new ParticleSystem.MinMaxCurve(-0.08f, 0.08f);

            var noise = _dust.noise;
            noise.enabled = true;
            noise.strength = 0.14f;
            noise.frequency = 0.25f;
            noise.scrollSpeed = 0.08f;

            var col = _dust.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.18f), new GradientAlphaKey(1f, 0.80f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;

            _dustRenderer = dgo.GetComponent<ParticleSystemRenderer>();
            _dustRenderer.sharedMaterial = _dustMat;
            _dustRenderer.shadowCastingMode = ShadowCastingMode.Off;
            _dustRenderer.receiveShadows = false;
        }

        private static Material MakeMat(Shader sh, string name, Texture tex, Color col, float minLight)
        {
            var m = new Material(sh) { name = name, globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack };
            m.SetTexture("_BaseMap", tex);
            m.SetColor("_BaseColor", col);
            m.SetFloat("_MinLight", minLight);
            return m;
        }

        private void Rebuild(RoofService roof)
        {
            if (!EnsureObjects()) return;

            var grid = roof.Grid;
            int w = grid.Width, h = grid.Height;
            float cs = grid.CellSize;
            Vector3 origin = grid.Origin;
            float yDeck = roof.DeckWorldY - DeckDrop;

            // Collect skylight cutout rects in world XZ & push them to the ceiling dust shader
            var cutouts = new List<Rect>(Skylights.All.Count);
            int skCount = 0;
            foreach (var s in Skylights.All)
            {
                var fp = Skylights.Footprint(s);
                var top = Skylights.Top(fp);
                Vector2 sz = (s.turns & 1) == 0
                    ? new Vector2(Skylights.OpenWide, Skylights.OpenDeep)
                    : new Vector2(Skylights.OpenDeep, Skylights.OpenWide);
                cutouts.Add(new Rect(top.x - sz.x * 0.5f, top.z - sz.y * 0.5f, sz.x, sz.y));
                if (skCount < _skylightBuf.Length)
                    _skylightBuf[skCount++] = new Vector4(top.x, top.z, sz.x * 0.5f, sz.y * 0.5f);
            }
            for (int i = skCount; i < _skylightBuf.Length; i++) _skylightBuf[i] = Vector4.zero;
            Shader.SetGlobalVectorArray(IdSkylights, _skylightBuf);
            Shader.SetGlobalInt(IdSkylightCount, skCount);
            Shader.SetGlobalFloat(IdCeilDeckY, roof.DeckWorldY);

            var mb = new Builder();

            // 1. Corrugated ceiling deck quads (facing DOWN), clipping cleanly around skylight openings
            int cellCount = 0;
            float minX = float.MaxValue, maxX = float.MinValue, minZ = float.MaxValue, maxZ = float.MinValue;
            for (int x = 0; x < w; x++)
                for (int y = 0; y < h; y++)
                {
                    if (!roof.HasRoofAt(new Vector2Int(x, y))) continue;
                    cellCount++;
                    float x0 = origin.x + x * cs, x1 = x0 + cs;
                    float z0 = origin.z + y * cs, z1 = z0 + cs;
                    if (x0 < minX) minX = x0; if (x1 > maxX) maxX = x1;
                    if (z0 < minZ) minZ = z0; if (z1 > maxZ) maxZ = z1;
                    var cellRect = new Rect(x0, z0, cs, cs);
                    // Subtle perimeter & rafter-bay ambient occlusion darkening on the deck above the rafters
                    bool nearEdge = !roof.HasRoofAt(new Vector2Int(x - 1, y)) || !roof.HasRoofAt(new Vector2Int(x + 1, y)) ||
                                    !roof.HasRoofAt(new Vector2Int(x, y - 1)) || !roof.HasRoofAt(new Vector2Int(x, y + 1));
                    float cAo = nearEdge ? 0.64f : 0.80f;
                    AddDeckRectWithHoles(mb, cellRect, yDeck, cutouts, 0, new Color(cAo, cAo * 0.99f, cAo * 0.97f, 1f), origin.x, origin.z, cs);
                }

            _hasDeck = cellCount > 0;
            if (!_hasDeck)
            {
                _mesh.Clear();
                _mr.enabled = false;
                if (_dust != null) _dust.gameObject.SetActive(false);
                _lastVisible = false;
                return;
            }

            if (_dust != null)
            {
                float bw = Mathf.Max(2f, maxX - minX - 1f);
                float bd = Mathf.Max(2f, maxZ - minZ - 1f);
                _dust.transform.position = new Vector3((minX + maxX) * 0.5f, yDeck - 1.55f, (minZ + maxZ) * 0.5f);
                var sh = _dust.shape;
                sh.scale = new Vector3(bw, 2.7f, bd);
                var em = _dust.emission;
                em.rateOverTime = Mathf.Clamp(cellCount * 0.35f, 16f, 42f);
                if (!_dust.isPlaying) _dust.Play();
            }

            // 2. Skylight well collars framing every cutout up into the roof glass
            foreach (var hole in cutouts)
            {
                float yTop = roof.DeckWorldY + 0.04f;
                float yBot = yDeck - 0.14f;
                float th = 0.09f;
                // Four inner walls facing inward + bottom trim ring
                mb.Quad(SubWell, new Vector3(hole.xMin, yBot, hole.yMin), new Vector3(hole.xMax, yBot, hole.yMin),
                                 new Vector3(hole.xMax, yTop, hole.yMin), new Vector3(hole.xMin, yTop, hole.yMin));
                mb.Quad(SubWell, new Vector3(hole.xMax, yBot, hole.yMax), new Vector3(hole.xMin, yBot, hole.yMax),
                                 new Vector3(hole.xMin, yTop, hole.yMax), new Vector3(hole.xMax, yTop, hole.yMax));
                mb.Quad(SubWell, new Vector3(hole.xMin, yBot, hole.yMax), new Vector3(hole.xMin, yBot, hole.yMin),
                                 new Vector3(hole.xMin, yTop, hole.yMin), new Vector3(hole.xMin, yTop, hole.yMax));
                mb.Quad(SubWell, new Vector3(hole.xMax, yBot, hole.yMin), new Vector3(hole.xMax, yBot, hole.yMax),
                                 new Vector3(hole.xMax, yTop, hole.yMax), new Vector3(hole.xMax, yTop, hole.yMin));
                // Clean trim frame around bottom of skylight opening
                mb.Box(SubWell, new Vector3(hole.center.x, yBot - 0.02f, hole.yMin - th * 0.5f), new Vector3(hole.width + th * 2f, 0.05f, th));
                mb.Box(SubWell, new Vector3(hole.center.x, yBot - 0.02f, hole.yMax + th * 0.5f), new Vector3(hole.width + th * 2f, 0.05f, th));
                mb.Box(SubWell, new Vector3(hole.xMin - th * 0.5f, yBot - 0.02f, hole.center.y), new Vector3(th, 0.05f, hole.height));
                mb.Box(SubWell, new Vector3(hole.xMax + th * 0.5f, yBot - 0.02f, hole.center.y), new Vector3(th, 0.05f, hole.height));
            }

            // 3. Open-web steel bar-joist rafters running along Z every JoistSpacing cells
            for (int x = 1; x < w; x += (int)JoistSpacing)
            {
                float wx = origin.x + x * cs;
                int runStart = -1;
                for (int y = 0; y <= h; y++)
                {
                    bool inside = y < h && roof.HasRoofAt(new Vector2Int(x, y)) && !OverlapsStripX(cutouts, wx, 0.14f, origin.z + y * cs, origin.z + (y + 1) * cs);
                    if (inside && runStart < 0) runStart = y;
                    else if (!inside && runStart >= 0)
                    {
                        float z0 = origin.z + runStart * cs, z1 = origin.z + y * cs;
                        AddBarJoistZ(mb, wx, z0, z1, yDeck, JoistDepth);
                        runStart = -1;
                    }
                }
            }

            // 4. Primary steel girders running along X every GirderSpacing cells
            for (int y = 2; y < h; y += (int)GirderSpacing)
            {
                float wz = origin.z + y * cs;
                int runStart = -1;
                for (int x = 0; x <= w; x++)
                {
                    bool inside = x < w && roof.HasRoofAt(new Vector2Int(x, y)) && !OverlapsStripZ(cutouts, wz, 0.22f, origin.x + x * cs, origin.x + (x + 1) * cs);
                    if (inside && runStart < 0) runStart = x;
                    else if (!inside && runStart >= 0)
                    {
                        float x0 = origin.x + runStart * cs, x1 = origin.x + x * cs;
                        float midX = (x0 + x1) * 0.5f, len = x1 - x0;
                        float yMid = yDeck - GirderDepth * 0.5f;
                        // I-beam web + wide lower flange (slightly subdued so girders sit comfortably in the ceiling)
                        mb.BoxCol(SubSteel, new Vector3(midX, yMid, wz), new Vector3(len, GirderDepth, 0.08f), new Color(0.78f, 0.77f, 0.74f, 1f));
                        mb.BoxCol(SubSteel, new Vector3(midX, yDeck - GirderDepth, wz), new Vector3(len, 0.06f, 0.24f), new Color(0.86f, 0.85f, 0.82f, 1f));
                        runStart = -1;
                    }
                }
            }

            // 5. Seldom red fire-sprinkler pipe runs (along X, suspended slightly under deck) + brass pendant sprinkler heads
            SprinklerHeads.Clear();
            CeilingDeckY = yDeck;
            for (int y = 3; y < h; y += 6)
            {
                float wz = origin.z + (y + 0.35f) * cs;
                float py = yDeck - JoistDepth - 0.06f;
                int runStart = -1;
                for (int x = 0; x <= w; x++)
                {
                    bool inside = x < w && roof.HasRoofAt(new Vector2Int(x, y)) && !OverlapsStripZ(cutouts, wz, 0.14f, origin.x + x * cs, origin.x + (x + 1) * cs);
                    if (inside && runStart < 0) runStart = x;
                    else if (!inside && runStart >= 0)
                    {
                        float x0 = origin.x + runStart * cs, x1 = origin.x + x * cs;
                        mb.Box(SubPipe, new Vector3((x0 + x1) * 0.5f, py, wz), new Vector3(x1 - x0, 0.09f, 0.09f));
                        // Periodic pipe coupling collars
                        for (float cx = x0 + 2.5f; cx < x1 - 1.0f; cx += 4.5f)
                            mb.Box(SubPipe, new Vector3(cx, py, wz), new Vector3(0.14f, 0.13f, 0.13f));
                        // Brass pendant sprinkler heads every ~4.0 m (nozzle + deflector disc)
                        for (float sx = x0 + 2.0f; sx < x1 - 1.2f; sx += 4.0f)
                        {
                            mb.Box(SubBrass, new Vector3(sx, py - 0.09f, wz), new Vector3(0.055f, 0.10f, 0.055f));
                            mb.Box(SubBrass, new Vector3(sx, py - 0.155f, wz), new Vector3(0.13f, 0.022f, 0.13f));
                            SprinklerHeads.Add(new Vector3(sx, py - 0.16f, wz));
                        }
                        runStart = -1;
                    }
                }
            }

            // 6. Seldom electrical conduit lines & small junction boxes (deterministic per building)
            for (int x = 2; x < w; x += 5)
            {
                if (((x * 17) & 3) == 0) continue; // keep conduit genuinely sparse ("seldom")
                float wx = origin.x + (x + 0.65f) * cs;
                float cy = yDeck - 0.16f;
                int runStart = -1;
                for (int y = 0; y <= h; y++)
                {
                    bool inside = y < h && roof.HasRoofAt(new Vector2Int(x, y)) && !OverlapsStripX(cutouts, wx, 0.10f, origin.z + y * cs, origin.z + (y + 1) * cs);
                    if (inside && runStart < 0) runStart = y;
                    else if (!inside && runStart >= 0)
                    {
                        float z0 = origin.z + runStart * cs, z1 = origin.z + y * cs;
                        mb.Box(SubConduit, new Vector3(wx, cy, (z0 + z1) * 0.5f), new Vector3(0.05f, 0.05f, z1 - z0));
                        // Occasional junction box
                        for (float cz = z0 + 3.2f; cz < z1 - 1.5f; cz += 7.5f)
                            mb.Box(SubConduit, new Vector3(wx, cy - 0.02f, cz), new Vector3(0.18f, 0.11f, 0.22f));
                        runStart = -1;
                    }
                }
            }

            mb.ApplyTo(_mesh);
            bool vis = roof.Visible;
            _mr.enabled = vis;
            if (_dust != null) _dust.gameObject.SetActive(vis);
            _lastVisible = vis;
        }

        // Recursively splits a ceiling deck rect around any intersecting skylight cutout
        private static void AddDeckRectWithHoles(Builder mb, Rect rect, float y, List<Rect> holes, int startIdx, Color baseCol, float ox, float oz, float cs)
        {
            if (rect.width < 0.01f || rect.height < 0.01f) return;
            for (int i = startIdx; i < holes.Count; i++)
            {
                var h = holes[i];
                if (!rect.Overlaps(h)) continue;
                float ix0 = Mathf.Max(rect.xMin, h.xMin), ix1 = Mathf.Min(rect.xMax, h.xMax);
                float iz0 = Mathf.Max(rect.yMin, h.yMin), iz1 = Mathf.Min(rect.yMax, h.yMax);
                if (ix0 > rect.xMin) AddDeckRectWithHoles(mb, Rect.MinMaxRect(rect.xMin, rect.yMin, ix0, rect.yMax), y, holes, i + 1, baseCol, ox, oz, cs);
                if (ix1 < rect.xMax) AddDeckRectWithHoles(mb, Rect.MinMaxRect(ix1, rect.yMin, rect.xMax, rect.yMax), y, holes, i + 1, baseCol, ox, oz, cs);
                if (iz0 > rect.yMin) AddDeckRectWithHoles(mb, Rect.MinMaxRect(ix0, rect.yMin, ix1, iz0), y, holes, i + 1, baseCol, ox, oz, cs);
                if (iz1 < rect.yMax) AddDeckRectWithHoles(mb, Rect.MinMaxRect(ix0, iz1, ix1, rect.yMax), y, holes, i + 1, baseCol, ox, oz, cs);
                return;
            }

            // Extra shadow darkening right above bar joists (every 3 cells in X) & girders (every 8 cells in Z)
            Color AoAt(float wx, float wz)
            {
                float gx = (wx - ox) / cs;
                float gz = (wz - oz) / cs;
                float dj = Mathf.Abs(((gx - 1f) % JoistSpacing + JoistSpacing) % JoistSpacing);
                dj = Mathf.Min(dj, JoistSpacing - dj);
                float dg = Mathf.Abs(((gz - 2f) % GirderSpacing + GirderSpacing) % GirderSpacing);
                dg = Mathf.Min(dg, GirderSpacing - dg);
                float k = 1f;
                if (dj < 0.45f) k *= Mathf.Lerp(0.68f, 1f, dj / 0.45f);
                if (dg < 0.65f) k *= Mathf.Lerp(0.65f, 1f, dg / 0.65f);
                return new Color(baseCol.r * k, baseCol.g * k, baseCol.b * k, 1f);
            }

            // Emit downward-facing quad with seamless world-space UVs and vertex AO
            float u0 = rect.xMin / DeckUvMeters, u1 = rect.xMax / DeckUvMeters;
            float v0 = rect.yMin / DeckUvMeters, v1 = rect.yMax / DeckUvMeters;
            mb.QuadUVCol(SubDeck,
                new Vector3(rect.xMin, y, rect.yMin),
                new Vector3(rect.xMax, y, rect.yMin),
                new Vector3(rect.xMax, y, rect.yMax),
                new Vector3(rect.xMin, y, rect.yMax),
                new Vector2(u0, v0), new Vector2(u1, v0), new Vector2(u1, v1), new Vector2(u0, v1),
                AoAt(rect.xMin, rect.yMin), AoAt(rect.xMax, rect.yMin), AoAt(rect.xMax, rect.yMax), AoAt(rect.xMin, rect.yMax));
        }

        private static void AddBarJoistZ(Builder mb, float wx, float z0, float z1, float yDeck, float depth)
        {
            float len = z1 - z0;
            if (len < 0.2f) return;
            float midZ = (z0 + z1) * 0.5f;
            float yTop = yDeck - 0.05f;
            float yBot = yDeck - depth;

            // Darker top chord tucked into deck shadow, subdued lower chord catching soft bounce light
            mb.BoxCol(SubSteel, new Vector3(wx, yTop, midZ), new Vector3(0.09f, 0.06f, len), new Color(0.68f, 0.67f, 0.65f, 1f));
            mb.BoxCol(SubSteel, new Vector3(wx, yBot, midZ), new Vector3(0.11f, 0.06f, len), new Color(0.86f, 0.85f, 0.82f, 1f));

            // Alternating diagonal open-web struts (lightweight low-poly truss feel)
            float step = 0.85f;
            bool up = true;
            for (float z = z0; z < z1 - 0.1f; z += step)
            {
                float zn = Mathf.Min(z + step, z1);
                Vector3 a = new Vector3(wx, up ? yBot : yTop, z);
                Vector3 b = new Vector3(wx, up ? yTop : yBot, zn);
                mb.Strut(SubSteel, a, b, 0.036f, new Color(0.78f, 0.77f, 0.75f, 1f));
                up = !up;
            }
        }

        private static bool OverlapsStripX(List<Rect> holes, float wx, float halfW, float z0, float z1)
        {
            var r = Rect.MinMaxRect(wx - halfW, z0, wx + halfW, z1);
            for (int i = 0; i < holes.Count; i++) if (r.Overlaps(holes[i])) return true;
            return false;
        }

        private static bool OverlapsStripZ(List<Rect> holes, float wz, float halfD, float x0, float x1)
        {
            var r = Rect.MinMaxRect(x0, wz - halfD, x1, wz + halfD);
            for (int i = 0; i < holes.Count; i++) if (r.Overlaps(holes[i])) return true;
            return false;
        }

        // ---------------------------------------------------------------- lightweight mesh builder

        private sealed class Builder
        {
            private readonly List<Vector3> _v = new();
            private readonly List<Vector3> _n = new();
            private readonly List<Vector2> _uv = new();
            private readonly List<Color> _c = new();
            private readonly List<int>[] _tris = new List<int>[SubCount];

            public Builder() { for (int i = 0; i < SubCount; i++) _tris[i] = new List<int>(); }

            public void Quad(int sub, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {
                QuadUVCol(sub, a, b, c, d, Vector2.zero, new Vector2(1, 0), Vector2.one, new Vector2(0, 1), Color.white, Color.white, Color.white, Color.white);
            }

            public void QuadUVCol(int sub, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud, Color ca, Color cb, Color cc, Color cd)
            {
                Vector3 n = Vector3.Cross(b - a, c - a);
                if (n.sqrMagnitude < 1e-10f) n = Vector3.Cross(c - a, d - a);
                n.Normalize();
                int i = _v.Count;
                _v.Add(a); _v.Add(b); _v.Add(c); _v.Add(d);
                _n.Add(n); _n.Add(n); _n.Add(n); _n.Add(n);
                _uv.Add(ua); _uv.Add(ub); _uv.Add(uc); _uv.Add(ud);
                _c.Add(ca); _c.Add(cb); _c.Add(cc); _c.Add(cd);
                var t = _tris[sub];
                t.Add(i); t.Add(i + 1); t.Add(i + 2);
                t.Add(i); t.Add(i + 2); t.Add(i + 3);
            }

            public void Box(int sub, Vector3 center, Vector3 size) => BoxCol(sub, center, size, Color.white);

            public void BoxCol(int sub, Vector3 center, Vector3 size, Color col)
            {
                Vector3 h = size * 0.5f;
                Vector3 p000 = center + new Vector3(-h.x, -h.y, -h.z);
                Vector3 p100 = center + new Vector3( h.x, -h.y, -h.z);
                Vector3 p101 = center + new Vector3( h.x, -h.y,  h.z);
                Vector3 p001 = center + new Vector3(-h.x, -h.y,  h.z);
                Vector3 p010 = center + new Vector3(-h.x,  h.y, -h.z);
                Vector3 p110 = center + new Vector3( h.x,  h.y, -h.z);
                Vector3 p111 = center + new Vector3( h.x,  h.y,  h.z);
                Vector3 p011 = center + new Vector3(-h.x,  h.y,  h.z);

                QuadUVCol(sub, p000, p100, p101, p001, Vector2.zero, Vector2.right, Vector2.one, Vector2.up, col, col, col, col); // bottom
                QuadUVCol(sub, p010, p011, p111, p110, Vector2.zero, Vector2.right, Vector2.one, Vector2.up, col, col, col, col); // top
                QuadUVCol(sub, p000, p010, p110, p100, Vector2.zero, Vector2.right, Vector2.one, Vector2.up, col, col, col, col); // -Z
                QuadUVCol(sub, p101, p111, p011, p001, Vector2.zero, Vector2.right, Vector2.one, Vector2.up, col, col, col, col); // +Z
                QuadUVCol(sub, p001, p011, p010, p000, Vector2.zero, Vector2.right, Vector2.one, Vector2.up, col, col, col, col); // -X
                QuadUVCol(sub, p100, p110, p111, p101, Vector2.zero, Vector2.right, Vector2.one, Vector2.up, col, col, col, col); // +X
            }

            public void Strut(int sub, Vector3 a, Vector3 b, float thick, Color col)
            {
                Vector3 dir = b - a;
                float len = dir.magnitude;
                if (len < 1e-4f) return;
                dir /= len;
                Vector3 side = Mathf.Abs(dir.x) < 0.9f ? Vector3.Cross(dir, Vector3.right).normalized : Vector3.Cross(dir, Vector3.forward).normalized;
                Vector3 up = Vector3.Cross(side, dir).normalized;
                float h = thick * 0.5f;
                Vector3 s = side * h, u = up * h;

                QuadUVCol(sub, a - s - u, b - s - u, b + s - u, a + s - u, Vector2.zero, Vector2.right, Vector2.one, Vector2.up, col, col, col, col);
                QuadUVCol(sub, a + s - u, b + s - u, b + s + u, a + s + u, Vector2.zero, Vector2.right, Vector2.one, Vector2.up, col, col, col, col);
                QuadUVCol(sub, a + s + u, b + s + u, b - s + u, a - s + u, Vector2.zero, Vector2.right, Vector2.one, Vector2.up, col, col, col, col);
                QuadUVCol(sub, a - s + u, b - s + u, b - s - u, a - s - u, Vector2.zero, Vector2.right, Vector2.one, Vector2.up, col, col, col, col);
            }

            public void ApplyTo(Mesh mesh)
            {
                mesh.Clear();
                mesh.indexFormat = _v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
                mesh.SetVertices(_v);
                mesh.SetNormals(_n);
                mesh.SetUVs(0, _uv);
                mesh.SetColors(_c);
                mesh.subMeshCount = SubCount;
                for (int i = 0; i < SubCount; i++) mesh.SetTriangles(_tris[i], i, false);
                mesh.RecalculateBounds();
            }
        }
    }
}
