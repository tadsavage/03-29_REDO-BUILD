using System.Collections.Generic;
using GameCore.Building.Roof;
using UnityEngine;

/// <summary>What a cooling unit looks like on the roof: seen only with the roof, fans turning while it runs, dark smoke when it is broken.
/// The prefab is made by Tools > Cooling > Build Cooling Unit.</summary>
public class CoolingUnit : MonoBehaviour
{
    const float FullSpeed = 520f;                        // degrees a second
    static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
    static GameObject s_prefab;

    public CoolingUnitRecord Record { get; private set; }
    public Renderer[] Renderers { get; private set; }
    /// <summary>On the player's mouse: the ghost stands in for it.</summary>
    public bool Carried;
    public bool Roofed = true;

    readonly List<Transform> _fans = new();
    Material _own;
    Bounds _box;
    float _speed, _puff;
    int _hotFrame = -10;
    bool _hot, _shown = true;
    ParticleSystem _smoke;
    AudioSource _hum;
    static AudioClip s_humClip;
    MaterialPropertyBlock _tint;

    public static GameObject Prefab => s_prefab != null ? s_prefab : s_prefab = Resources.Load<GameObject>("Prefabs/CoolingUnit");

    /// <summary>Left out of the walkable floor. The NavMesh is made from everything drawn: ice and tools on the floor once cut the break room off (2026-12-25).</summary>
    public static void NotFloor(GameObject go) { var m = go.AddComponent<Unity.AI.Navigation.NavMeshModifier>(); m.ignoreFromBuild = true; m.applyToChildren = true; }

    public static CoolingUnit Create(CoolingUnitRecord record)
    {
        if (Prefab == null) { Debug.LogWarning("[Cooling] Resources/Prefabs/CoolingUnit is missing: run Tools > Cooling > Build Cooling Unit"); return null; }
        var go = Instantiate(Prefab);
        go.name = "CoolingUnit " + record.id;
        var u = go.AddComponent<CoolingUnit>();
        u.Record = record;
        u.Renderers = go.GetComponentsInChildren<Renderer>(true);
        u._own = u.Renderers[0].sharedMaterial;
        NotFloor(go);
        foreach (var t in go.GetComponentsInChildren<Transform>(true)) { t.gameObject.layer = 2; if (t.name.StartsWith("Fan")) u._fans.Add(t); }
        u._box = go.GetComponentInChildren<MeshFilter>().sharedMesh.bounds;
        u.Seat();
        u.Show(false);
        return u;
    }

    public static (Vector3 at, Quaternion turned) Pose(RectInt rect, int turns)
    {
        var roof = RoofService.Instance; var grid = roof != null ? roof.Grid : null;
        if (grid == null) return (Vector3.zero, Quaternion.identity);
        var at = grid.Origin + new Vector3((rect.x + rect.width * 0.5f) * grid.CellSize, 0f, (rect.y + rect.height * 0.5f) * grid.CellSize);
        at.y = roof.DeckWorldY;
        return (at, Quaternion.Euler(0f, turns * 90f, 0f));
    }

    public void Seat() { var (at, turned) = Pose(CoolingService.Footprint(Record), Record.turns); transform.SetPositionAndRotation(at, turned); }

    void Update()
    {
        var roof = RoofService.Instance;
        Show(roof != null && roof.Visible && Roofed && !Carried);

        _speed = Mathf.MoveTowards(_speed, Carried ? 0f : CoolingService.FanSpeed(Record) * FullSpeed, FullSpeed * 0.25f * Time.deltaTime);
        Hum();
        if (!_shown) return;
        if (_speed > 0f) for (int i = 0; i < _fans.Count; i++) _fans[i].Rotate(0f, (i % 2 == 0 ? _speed : -_speed) * Time.deltaTime, 0f, Space.Self);

        bool hot = Time.frameCount - _hotFrame <= 1;
        if (hot != _hot) { _hot = hot; Tint(hot); }

        // See-through units throw no shadow on the floor below.
        var shadows = Solid ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
        if (Renderers[0].shadowCastingMode != shadows) foreach (var r in Renderers) r.shadowCastingMode = shadows;

        if (Record.Stage != CoolingStage.Broken || (_puff -= Time.deltaTime) > 0f) return;
        _puff = 0.12f;
        if (_smoke == null) _smoke = MakeSmoke();
        if (_smoke != null) _smoke.Emit(1);
    }

    /// <summary>An old refrigerator with a big fan on it: only heard from close by, winds up and down with the fans.</summary>
    void Hum()
    {
        bool on = _speed > 1f && Time.timeScale > 0f;
        if (_hum == null)
        {
            if (!on) return;
            if (s_humClip == null) s_humClip = Resources.Load<AudioClip>("Cold/CoolingHum");
            if (s_humClip == null) return;
            _hum = gameObject.AddComponent<AudioSource>();
            _hum.clip = s_humClip; _hum.loop = true; _hum.playOnAwake = false; _hum.spatialBlend = 1f; _hum.dopplerLevel = 0f;
            _hum.rolloffMode = AudioRolloffMode.Linear; _hum.minDistance = 5f; _hum.maxDistance = 26f;
        }
        if (!on) { if (_hum.isPlaying) _hum.Pause(); return; }
        float k = _speed / FullSpeed;
        _hum.volume = 0.55f * Mathf.Sqrt(k); _hum.pitch = Mathf.Lerp(0.55f, 1f, k);
        if (!_hum.isPlaying) { _hum.time = Record.id * 1.37f % s_humClip.length; _hum.Play(); }
    }

    ParticleSystem MakeSmoke()
    {
        var ps = DustPuff.Make("Smoke", transform);
        if (ps == null) return null;
        ps.transform.localPosition = new Vector3(1.15f, 2.5f, 0.5f);
        var main = ps.main;
        main.useUnscaledTime = false;
        main.startColor = new Color(0.10f, 0.10f, 0.11f, 0.95f);
        main.startLifetime = new ParticleSystem.MinMaxCurve(2.2f, 3.4f);
        main.startSize = new ParticleSystem.MinMaxCurve(1.4f, 2.6f);
        main.startSpeed = 0.25f;
        main.gravityModifier = -0.09f;
        return ps;
    }

    bool Solid => Renderers[0] != null && Renderers[0].sharedMaterial == _own;

    void Show(bool on)
    {
        if (on == _shown) return;
        _shown = on;
        foreach (var r in Renderers) if (r != null) r.enabled = on;
        if (!on && _smoke != null) _smoke.Clear();
    }

    void Tint(bool hot)
    {
        _tint ??= new MaterialPropertyBlock();
        _tint.SetColor(BaseColor, new Color(1f, 0.35f, 0.3f));
        foreach (var r in Renderers) r.SetPropertyBlock(hot ? _tint : null);
    }

    /// <summary>Lit red this frame: the Delete tool points at it.</summary>
    public void Highlight() => _hotFrame = Time.frameCount;

    /// <summary>The solid unit under the mouse. See-through and hidden ones are left alone, so what is below them can be clicked.</summary>
    public static CoolingUnit UnderMouse()
    {
        var cam = Camera.main;
        if (cam == null || UnityEngine.InputSystem.Mouse.current == null) return null;
        var ray = cam.ScreenPointToRay(UnityEngine.InputSystem.Mouse.current.position.ReadValue());
        CoolingUnit best = null; float near = float.MaxValue;
        foreach (var u in CoolingService.Views)
        {
            if (u == null || !u._shown || !u.Solid) continue;
            var local = new Ray(u.transform.InverseTransformPoint(ray.origin), u.transform.InverseTransformDirection(ray.direction));
            if (u._box.IntersectRay(local, out float d) && d < near) { near = d; best = u; }
        }
        return best;
    }
}
