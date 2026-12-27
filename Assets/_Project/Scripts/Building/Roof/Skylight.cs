using System.Collections.Generic;
using GameCore.TitleMenu;
using UnityEngine;
using UnityEngine.Rendering;

namespace GameCore.Building.Roof
{
    /// <summary>One skylight: the glass on the roof (seen with the roof), and under it the shaft of light, the pool on the floor and the dust,
    /// made the way the title screen's are. The light itself is the real sun, through the opening in <see cref="RoofShade"/>.</summary>
    public class Skylight : MonoBehaviour
    {
        public static float ShaftAlpha = 0.055f, PoolAlpha = 0.2f, Glow = 2.2f, ToasterGlow = 0.7f;   // Glow: above 1 so that it survives the preset exposure; Toaster burns out at full
        /// <summary>How much of the light a room gets: a freezer all of it, a chiller (36 to 55 F) three quarters, any other room half (Mr Savage, 2026-12-27).</summary>
        public static float Toned = 0.5f, TonedChiller = 0.75f;
        public static float StrengthIn(GearClimate room) => room == GearClimate.Freezer ? 1f : room == GearClimate.Cooler ? TonedChiller : Toned;
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        static readonly Color Daylight = new(0.78f, 0.86f, 1f), Night = new(0.35f, 0.5f, 1f);   // bluish grey-white
        // across the glass (-0.5..0.5 wide, deep), width, strength
        static readonly Vector4[] Beams =
        {
            new(0f, 0f, 3.6f, 0.55f), new(-0.3f, 0.2f, 1.4f, 1f), new(0.32f, -0.15f, 1.7f, 0.85f),
            new(0.05f, -0.3f, 0.8f, 0.9f), new(-0.15f, -0.1f, 0.45f, 1f), new(0.22f, 0.25f, 0.65f, 0.75f),
        };

        /// <summary>How strong a shaft is along its length (v = 1 at the glass, 0 at the floor): it reaches the floor, soft at both ends.</summary>
        public static float ShaftFade(float v) =>
            Mathf.Lerp(0.6f, 1f, v) * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 0.08f, v)) * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1f, 0.96f, v));

        /// <summary>The light opens into a cone: this many times as wide at the floor as at the glass.</summary>
        public const float Spread = 3f;
        public static float WidthAt(float v) => Mathf.Lerp(Spread, 1f, v);

        static Mesh s_cone;
        // The quad of a shaft, widening downwards; cut small so that the soft edge is not skewed.
        static Mesh Cone
        {
            get
            {
                if (s_cone != null) return s_cone;
                const int Cols = 4, Rows = 12;
                var points = new Vector3[(Cols + 1) * (Rows + 1)]; var uv = new Vector2[points.Length]; var tris = new int[Cols * Rows * 6];
                for (int y = 0, i = 0; y <= Rows; y++)
                    for (int x = 0; x <= Cols; x++, i++)
                    {
                        float u = x / (float)Cols, v = y / (float)Rows;
                        points[i] = new Vector3((u - 0.5f) * WidthAt(v), v - 0.5f, 0f);
                        uv[i] = new Vector2(u, v);
                    }
                for (int y = 0, t = 0; y < Rows; y++)
                    for (int x = 0; x < Cols; x++)
                    {
                        int a = y * (Cols + 1) + x, b = a + Cols + 1;
                        tris[t++] = a; tris[t++] = b; tris[t++] = a + 1;
                        tris[t++] = a + 1; tris[t++] = b; tris[t++] = b + 1;
                    }
                s_cone = new Mesh { name = "Skylight cone", vertices = points, uv = uv, triangles = tris };
                var white = new Color32[points.Length];
                for (int i = 0; i < white.Length; i++) white[i] = new Color32(255, 255, 255, 255);
                s_cone.colors32 = white;
                s_cone.RecalculateBounds();
                return s_cone;
            }
        }

        public SkylightRecord Record { get; private set; }
        public Renderer[] Model { get; private set; }
        public bool Carried;
        public bool Roofed = true;

        readonly List<TitleSunShaft> _shafts = new();
        GameObject _model, _light;
        MeshRenderer _pool;
        ParticleSystem _dust;
        Material _own;
        MaterialPropertyBlock _tint, _poolTint;
        Bounds _box;
        static Light s_sun;
        int _hotFrame = -10;
        bool _hot, _shown = true;
        Vector3 _top, _floor;
        int _turns = -1;
        GearClimate _room;
        float _tone = -1f;

        static GameObject s_prefab;
        public static GameObject Prefab => s_prefab != null ? s_prefab : s_prefab = Resources.Load<GameObject>("Prefabs/Skylight");

        public static Skylight Create(SkylightRecord record, Transform parent)
        {
            if (Prefab == null) { Debug.LogWarning("[Skylight] Resources/Prefabs/Skylight is missing: run Tools > Roof > Build Skylight"); return null; }
            var go = new GameObject("Skylight " + record.id);
            go.transform.SetParent(parent, false);
            CoolingUnit.NotFloor(go);
            var s = go.AddComponent<Skylight>();
            s.Record = record;
            s._model = Instantiate(Prefab, go.transform);
            s.Model = s._model.GetComponentsInChildren<Renderer>(true);
            s._own = s.Model[0].sharedMaterial;
            s._box = s._model.GetComponentInChildren<MeshFilter>().sharedMesh.bounds;
            foreach (var t in s._model.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = 2;
            foreach (var r in s.Model) r.shadowCastingMode = ShadowCastingMode.Off;   // it would shade its own light
            s.MakeLight();
            s.Seat();
            return s;
        }

        public void Seat()
        {
            var rect = Skylights.Footprint(Record);
            var top = Skylights.Top(rect);
            var floor = Skylights.Landing(rect);
            if (top == _top && floor == _floor && Record.turns == _turns) return;
            _top = top; _floor = floor; _turns = Record.turns;
            var turned = Quaternion.Euler(0f, Record.turns * 90f, 0f);
            _model.transform.SetPositionAndRotation(top, turned);

            var run = floor - top; float length = run.magnitude; var dir = run / length;
            for (int i = 0; i < Beams.Length; i++)
            {
                var b = Beams[i];
                var across = turned * new Vector3(b.x * Skylights.OpenWide * 0.7f, 0f, b.y * Skylights.OpenDeep * 0.7f);
                var sh = _shafts[i];
                var down = floor + across * Spread - (top + across);
                sh.origin = top + across; sh.direction = down.normalized; sh.length = down.magnitude; sh.width = b.z;
            }
            _pool.transform.SetPositionAndRotation(floor + Vector3.up * 0.03f, turned * Quaternion.Euler(90f, 0f, 0f));
            _pool.transform.localScale = new Vector3(Skylights.OpenWide * 1.7f, Skylights.OpenDeep * 2.1f, 1f) * Spread;
            _dust.transform.SetPositionAndRotation(top, Quaternion.LookRotation(dir, turned * Vector3.right));
            var shape = _dust.shape;   // radius 1 at the glass, Spread at the floor; the scale makes it the shape of the opening
            shape.scale = new Vector3(Skylights.OpenDeep * 0.55f, Skylights.OpenWide * 0.48f, 1f);
            shape.length = length * 0.94f;
            shape.angle = Mathf.Atan((Spread - 1f) / length) * Mathf.Rad2Deg;
            _dust.Clear(); _dust.Play();
        }

        void MakeLight()
        {
            _light = new GameObject("Light");
            _light.transform.SetParent(transform, false);
            var shaftMat = Resources.Load<Material>("Skylight/SkyShaft");
            for (int i = 0; i < Beams.Length; i++)
            {
                var sh = Quad("Shaft", shaftMat).gameObject.AddComponent<TitleSunShaft>();
                sh.GetComponent<MeshFilter>().sharedMesh = Cone;
                sh.seed = Record.id * 7.3f + i * 3.1f; sh.shimmer = 0.4f;
                _shafts.Add(sh);
            }
            _pool = Quad("Pool", Resources.Load<Material>("Skylight/SkyPool"));

            var go = new GameObject("Dust");
            go.transform.SetParent(_light.transform, false);
            _dust = go.AddComponent<ParticleSystem>();
            _dust.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = _dust.main;
            main.loop = true; main.prewarm = true; main.duration = 10f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(8f, 14f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.01f, 0.07f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.13f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.92f, 0.95f, 1f, 1f), new Color(0.72f, 0.8f, 0.95f, 0.8f));
            main.maxParticles = 110;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.useUnscaledTime = true;
            var em = _dust.emission; em.rateOverTime = 11f;
            var shape = _dust.shape; shape.shapeType = ParticleSystemShapeType.ConeVolume; shape.radius = 1f;
            var noise = _dust.noise; noise.enabled = true; noise.strength = 0.12f; noise.frequency = 0.3f; noise.scrollSpeed = 0.1f;
            var col = _dust.colorOverLifetime; col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                         new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, 0.2f), new GradientAlphaKey(1, 0.75f), new GradientAlphaKey(0, 1) });
            col.color = grad;
            var pr = go.GetComponent<ParticleSystemRenderer>();
            pr.sharedMaterial = Resources.Load<Material>("Skylight/SkyDust");
            pr.shadowCastingMode = ShadowCastingMode.Off;
            pr.receiveShadows = false;
        }

        MeshRenderer Quad(string name, Material mat)
        {
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            DestroyImmediate(q.GetComponent<Collider>());
            q.name = name; q.layer = 2;
            q.transform.SetParent(_light.transform, false);
            var mr = q.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return mr;
        }

        void Update()
        {
            var roof = RoofService.Instance;
            bool show = roof != null && roof.Visible && Roofed && !Carried;
            if (show != _shown) { _shown = show; foreach (var r in Model) r.enabled = show; }
            if (_light.activeSelf != show) _light.SetActive(show);   // no roof to be seen, no shafts, pool or dust either

            bool hot = Time.frameCount - _hotFrame <= 1;
            if (hot != _hot)
            {
                _hot = hot;
                _tint ??= new MaterialPropertyBlock();
                _tint.SetColor(BaseColor, new Color(1f, 0.35f, 0.3f));
                foreach (var r in Model) r.SetPropertyBlock(hot ? _tint : null);
            }

            // As strong as the sun; a faint blue at night.
            if (s_sun == null) s_sun = RenderSettings.sun != null ? RenderSettings.sun : FindSun();
            float day = s_sun != null && s_sun.enabled ? Mathf.Clamp01(s_sun.intensity) : 0f;
            var preset = GraphicsPresetManager.Instance;
            float glow = Glow * (preset != null && preset.CurrentPreset == GraphicsPresetManager.Preset.Toaster ? ToasterGlow : 1f);
            var colour = Color.Lerp(Night, Daylight, day) * glow;
            float strength = Mathf.Lerp(0.25f, 1f, day) * Tone();
            for (int i = 0; i < _shafts.Count; i++) { var c = colour; c.a = ShaftAlpha * Beams[i].w * strength; _shafts[i].color = c; }
            var p = colour; p.a = PoolAlpha * strength;
            _poolTint ??= new MaterialPropertyBlock();
            _poolTint.SetColor(BaseColor, p);
            _pool.SetPropertyBlock(_poolTint);
        }

        // Fades over a few seconds when the room under it turns into a freezer or a chiller, or warms up again.
        float Tone()
        {
            var room = CoolingService.Active ? CoolingService.RoomAt(_floor) : null;
            _room = room != null ? ColdGearRules.For(room.temp, _room) : GearClimate.None;
            float want = StrengthIn(_room);
            return _tone = _tone < 0f ? want : Mathf.MoveTowards(_tone, want, Time.unscaledDeltaTime * 0.15f);
        }

        static Light FindSun()
        {
            foreach (var l in FindObjectsByType<Light>()) if (l.type == LightType.Directional) return l;
            return null;
        }

        public void Highlight() => _hotFrame = Time.frameCount;

        /// <summary>The solid skylight under the mouse. See-through and hidden ones are left alone.</summary>
        public static Skylight UnderMouse()
        {
            var cam = Camera.main; var service = SkylightService.Instance;
            if (cam == null || service == null || UnityEngine.InputSystem.Mouse.current == null) return null;
            var ray = cam.ScreenPointToRay(UnityEngine.InputSystem.Mouse.current.position.ReadValue());
            Skylight best = null; float near = float.MaxValue;
            foreach (var s in service.Views)
            {
                if (s == null || !s._shown || s.Model[0].sharedMaterial != s._own) continue;
                var t = s.Model[0].transform;
                var local = new Ray(t.InverseTransformPoint(ray.origin), t.InverseTransformDirection(ray.direction));
                if (s._box.IntersectRay(local, out float d) && d < near) { near = d; best = s; }
            }
            return best;
        }
    }
}
