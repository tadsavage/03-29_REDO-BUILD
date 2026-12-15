using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// The time clock on the outside of a break room wall (Mr Savage, 2026-12-15). Workers coming in for a shift
/// (<see cref="ShiftDutyService"/>) walk to it, line up along the wall, and the one at the front punches in, then goes to work
/// (or waits in the break room if the shift has not started yet).
///
/// It hangs on the outside of the break room's right wall (as you face the open front), put there by Tools > Breakroom > Add Time Clock.
/// The look is a placeholder box with a blinking red light, built in <see cref="Awake"/> (a Blender model will replace it).
/// Two mounts: the wall's outside face, and its inside face for when something blocks the outside (a rail, a bin, another room).
/// The first whose stand spot can be walked to from the break room is used and the other is hidden; with neither, workers skip
/// the clock and go straight on.
/// </summary>
public class TimeClock : MonoBehaviour
{
    public const float Spacing = 0.85f;        // metres between people in the line
    public const float PunchSeconds = 5f;      // REAL seconds at the clock (Mr Savage, 2026-12-15); the timer stands still while paused

    [System.Serializable]
    public class Mount
    {
        public Transform visual;   // the clock hanging on the wall
        public Transform stand;    // where the person at the front stands, facing the clock; its forward = the way the line runs
    }

    public Mount[] mounts = new Mount[0];

    private static readonly List<TimeClock> s_all = new();
    public static IReadOnlyList<TimeClock> All => s_all;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => s_all.Clear();

    private readonly List<EmployeeIdentity> _line = new();
    private int _active = -1;
    private float _recheckAt;

    private void OnEnable() { if (!s_all.Contains(this)) s_all.Add(this); _recheckAt = 0f; }
    private void OnDisable() { s_all.Remove(this); _line.Clear(); }

    // ── placeholder look (a Blender model replaces it later): a grey box with a display and a blinking red light ──
    private readonly List<Renderer> _lights = new();
    private static Material s_body, s_screen, s_lightOn, s_lightOff;

    private void Awake()
    {
        foreach (var m in mounts)
            if (m != null && m.visual != null && m.visual.GetComponentInChildren<Renderer>(true) == null) BuildBox(m.visual);
    }

    private void BuildBox(Transform parent)
    {
        EnsureMaterials();
        // local +Z = out of the wall; y = height above the floor
        Part(parent, "ClockBody", new Vector3(0f, 1.35f, 0.07f), new Vector3(0.30f, 0.40f, 0.14f), s_body);
        Part(parent, "ClockScreen", new Vector3(0f, 1.43f, 0.142f), new Vector3(0.20f, 0.09f, 0.01f), s_screen);
        Part(parent, "ClockSlot", new Vector3(0f, 1.27f, 0.142f), new Vector3(0.16f, 0.025f, 0.01f), s_screen);
        _lights.Add(Part(parent, "ClockLight", new Vector3(0.10f, 1.51f, 0.15f), new Vector3(0.035f, 0.035f, 0.025f), s_lightOn));
    }

    private static Renderer Part(Transform parent, string name, Vector3 pos, Vector3 size, Material mat)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        var col = go.GetComponent<Collider>();
        if (col != null) { if (Application.isPlaying) Destroy(col); else DestroyImmediate(col); }
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = size;
        var r = go.GetComponent<Renderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return r;
    }

    private static void EnsureMaterials()
    {
        if (s_body != null) return;
        var lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        var unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? lit;
        s_body = Make(lit, new Color(0.30f, 0.32f, 0.35f));
        s_screen = Make(lit, new Color(0.08f, 0.10f, 0.12f));
        s_lightOn = Make(unlit, new Color(1f, 0.08f, 0.05f));
        s_lightOff = Make(unlit, new Color(0.30f, 0.04f, 0.03f));
        static Material Make(Shader sh, Color c)
        {
            var m = new Material(sh);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Color")) m.SetColor("_Color", c);
            return m;
        }
    }

    private void Update()
    {
        if (_lights.Count == 0) return;
        bool on = Mathf.Repeat(Time.unscaledTime, 1.2f) < 0.35f;   // a short red blink every 1.2 s
        foreach (var r in _lights) if (r != null) r.sharedMaterial = on ? s_lightOn : s_lightOff;
    }

    /// <summary>A mount is usable when its stand spot is walkable floor right there (not inside the room behind the wall).</summary>
    public bool IsUsable { get { Pick(); return _active >= 0; } }

    private void Pick()
    {
        if (Time.unscaledTime < _recheckAt && _active >= 0) return;
        if (_line.Count > 0 && _active >= 0) return;   // never move the clock while people queue at it
        _recheckAt = Time.unscaledTime + 4f;
        int pick = -1;
        for (int i = 0; i < mounts.Length && pick < 0; i++)
            if (mounts[i] != null && mounts[i].stand != null && Walkable(mounts[i].stand.position, 0.45f, out var at) && Reachable(at)) pick = i;
        if (pick == _active) return;
        _active = pick;
        for (int i = 0; i < mounts.Length; i++)
            if (mounts[i] != null && mounts[i].visual != null) mounts[i].visual.gameObject.SetActive(i == _active || _active < 0 && i == 0);
    }

    /// <summary>Open floor is not enough: a gap between a rail and the wall is walkable mesh nobody can get into. The spot must be on
    /// a full path from the break room's floor (where people already walk for their breaks).</summary>
    private bool Reachable(Vector3 at)
    {
        var room = GetComponentInParent<BreakRoom>();
        if (room == null) return true;
        if (!Walkable(room.StandPointNear(room.transform.position), 1f, out var from)) return true;   // nothing to test from: trust it
        var filter = new NavMeshQueryFilter { agentTypeID = EmployeeCar.HumanAgent, areaMask = NavMesh.AllAreas };
        var path = new NavMeshPath();
        return NavMesh.CalculatePath(from, at, filter, path) && path.status == NavMeshPathStatus.PathComplete;
    }

    private static bool Walkable(Vector3 p, float within, out Vector3 at)
    {
        var filter = new NavMeshQueryFilter { agentTypeID = EmployeeCar.HumanAgent, areaMask = NavMesh.AllAreas };
        at = p;
        if (!NavMesh.SamplePosition(p, out var hit, within, filter)) return false;
        if (Mathf.Abs(hit.position.y - p.y) > 0.8f) return false;
        at = hit.position;
        return true;
    }

    /// <summary>The usable clock nearest <paramref name="p"/>, or null (no break room, or every clock is blocked in).</summary>
    public static TimeClock Nearest(Vector3 p)
    {
        TimeClock best = null; float bestD = float.MaxValue;
        foreach (var c in s_all)
        {
            if (c == null || !c.IsUsable) continue;
            float d = (c.FrontSpot - p).sqrMagnitude;
            if (d < bestD) { bestD = d; best = c; }
        }
        return best;
    }

    private Mount Active => _active >= 0 && _active < mounts.Length ? mounts[_active] : null;

    public Vector3 FrontSpot => Active != null ? Active.stand.position : transform.position;

    /// <summary>Which way the person at the front faces: at the clock.</summary>
    public Quaternion FacingClock
    {
        get
        {
            var m = Active;
            if (m == null || m.visual == null) return transform.rotation;
            Vector3 d = m.visual.position - m.stand.position; d.y = 0f;
            return d.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(d.normalized, Vector3.up) : transform.rotation;
        }
    }

    /// <summary>Joins the line (once) and returns the place in it: 0 = at the clock.</summary>
    public int Join(EmployeeIdentity e)
    {
        _line.RemoveAll(x => x == null);
        if (!_line.Contains(e)) _line.Add(e);
        return _line.IndexOf(e);
    }

    public void Leave(EmployeeIdentity e) => _line.Remove(e);

    public int Count => _line.Count;

    /// <summary>Where the person at <paramref name="place"/> in line stands: along the wall behind the one at the clock.</summary>
    public Vector3 SpotFor(int place)
    {
        var m = Active;
        if (m == null) return transform.position;
        Vector3 basePos = m.stand.position;
        if (place == 0) return basePos;
        // Along the wall first; if something stands there (a rail, a bin), the line runs straight out from the wall instead.
        Vector3 outward = basePos - (m.visual != null ? m.visual.position : basePos); outward.y = 0f;
        outward = outward.sqrMagnitude > 0.0001f ? outward.normalized : -m.stand.right;
        Vector3[] dirs = { m.stand.forward, outward, -m.stand.forward };
        foreach (var dir in dirs)
        {
            if (!Walkable(basePos + dir * Spacing, 0.4f, out _)) continue;
            Vector3 last = basePos;
            for (int i = 1; i <= place; i++)
            {
                if (Walkable(basePos + dir * (Spacing * i), 0.4f, out var at)) last = at;
                else break;   // the run of open floor ends: the rest bunch up at the last good spot
            }
            return last;
        }
        return basePos;
    }
}
