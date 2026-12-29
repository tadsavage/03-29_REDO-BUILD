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
    public const float Size = 3f;              // depth: three times the first box (Mr Savage, 2026-12-28)
    public const float Wide = 2.25f;           // width: a quarter narrower than Size (Mr Savage, same day)
    public const float Tall = 1.5f;            // height: half of that, three times was too tall (Mr Savage, same day)
    private const float SlotHeight = 1.10f;    // the box grows around the card slot, which stays at hand height
    private const float FaceOut = 0.14f * Size;   // how far the clock's face stands out from the wall

    /// <summary>Where a part of the clock goes and how big it is, from its numbers on the first, small box.</summary>
    public static (Vector3 pos, Vector3 size) Scaled(Vector3 pos, Vector3 size)
    {
        bool square = Mathf.Approximately(size.x, size.y);   // the little lamp stays square
        return (new Vector3(pos.x * Wide, SlotHeight + (pos.y - SlotHeight) * Tall, pos.z * Size),
                new Vector3(size.x * Wide, square ? size.y * Wide : size.y * Tall, size.z * Size));
    }

    [System.Serializable]
    public class Mount
    {
        public Transform visual;   // the clock hanging on the wall
        public Transform stand;    // where the person at the front stands, facing the clock; its forward = the way the line runs
    }

    public Mount[] mounts = new Mount[0];
    /// <summary>The drag-out break room this clock is in (a fixed room's clock is a child of it).</summary>
    [System.NonSerialized] public BreakRoom room;

    private static readonly List<TimeClock> s_all = new();
    public static IReadOnlyList<TimeClock> All => s_all;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => s_all.Clear();

    private readonly List<EmployeeIdentity> _line = new();
    private int _active = -1;
    private float _recheckAt;

    private void OnEnable() { if (!s_all.Contains(this)) s_all.Add(this); _recheckAt = 0f; }
    private void OnDisable() { s_all.Remove(this); _line.Clear(); _punchT = -1f; }

    // ── placeholder look (a Blender model replaces it later): a grey box with a display and a blinking red light ──
    private readonly List<Renderer> _lights = new();
    private static Material s_body, s_screen, s_lightOn, s_lightOff, s_lightOk;

    private void Awake()
    {
        foreach (var m in mounts)
        {
            if (m == null || m.visual == null) continue;
            if (m.visual.GetComponentInChildren<Renderer>(true) == null) BuildBox(m.visual);
            else if (m.visual.Find("ClockLight") is { } light) { EnsureMaterials(); _lights.Add(light.GetComponent<Renderer>()); }   // box saved in the prefab
        }
    }

    private void BuildBox(Transform parent)
    {
        EnsureMaterials();
        // local +Z = out of the wall; y = height above the floor. Hung at hand height (keypad ~1.1 m) so the "Entering Code" clip's
        // left hand lands on it (2026-12-15).
        Part(parent, "ClockBody", new Vector3(0f, 1.18f, 0.07f), new Vector3(0.30f, 0.40f, 0.14f), s_body);
        Part(parent, "ClockScreen", new Vector3(0f, 1.26f, 0.142f), new Vector3(0.20f, 0.09f, 0.01f), s_screen);
        Part(parent, "ClockSlot", new Vector3(0f, 1.10f, 0.142f), new Vector3(0.16f, 0.025f, 0.01f), s_screen);
        _lights.Add(Part(parent, "ClockLight", new Vector3(0.10f, 1.34f, 0.15f), new Vector3(0.035f, 0.035f, 0.025f), s_lightOn));
    }

    private static Renderer Part(Transform parent, string name, Vector3 pos, Vector3 size, Material mat)
    {
        (pos, size) = Scaled(pos, size);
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
        s_lightOk = Make(unlit, new Color(0.15f, 1f, 0.25f));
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
        // Sounds and the green light run on real time like the 5 s punch, and stand still while the game is paused.
        float dt = Time.timeScale > 0f ? Time.unscaledDeltaTime : 0f;
        _greenLeft = Mathf.Max(0f, _greenLeft - dt);
        if (_punchT >= 0f)
        {
            _punchT += dt;
            while (_nextKey < KeyTimes.Length && _punchT >= KeyTimes[_nextKey])
            {
                PlaySound(s_key, 0.55f, 0.94f + 0.12f * Random.value);   // a key press, each a hair different
                _nextKey++;
            }
            if (_nextKey >= KeyTimes.Length) _punchT = -1f;
        }

        if (_lights.Count == 0) return;
        bool on = Mathf.Repeat(Time.unscaledTime, 1.2f) < 0.35f;   // a short red blink every 1.2 s
        foreach (var r in _lights) if (r != null) r.sharedMaterial = _greenLeft > 0f ? s_lightOk : on ? s_lightOn : s_lightOff;
    }

    // ── punching in: the keypad clip, key beeps, then a stamp and a two-tone "accepted" beep (Mr Savage, 2026-12-15) ──
    private static readonly float[] KeyTimes = { 0.75f, 1.05f, 1.3f, 1.6f, 2.0f };   // real seconds after the person reaches the clock
    private float _punchT = -1f, _greenLeft;
    private int _nextKey;
    private AudioSource _audio;
    private static AudioClip s_key, s_accept;

    /// <summary>The person at the front starts punching in: plays the keypad clip on them and the key beeps.</summary>
    public void BeginPunch(EmployeeIdentity e)
    {
        _punchT = 0f; _nextKey = 0;
        var body = e != null ? e.GetComponent<EmployeeBodyLanguage>() : null;
        // Long on purpose: the clip runs on game time (fast at 3x) and the punch on real time; Punched / walking off stops it.
        if (body != null) body.PlayClip(MoodClipKind.PunchIn, 60f);
    }

    /// <summary>Done: the clock stamps the card, beeps twice and flashes green; the keypad clip fades out.</summary>
    public void Punched(EmployeeIdentity e)
    {
        _punchT = -1f;
        _greenLeft = 1.2f;
        PlaySound(s_accept, 0.8f, 1f);
        var body = e != null ? e.GetComponent<EmployeeBodyLanguage>() : null;
        if (body != null) body.StopClip();
    }

    private void PlaySound(AudioClip clip, float volume, float pitch)
    {
        if (!Application.isPlaying) return;
        EnsureSounds();
        if (_audio == null)
        {
            var go = new GameObject("TimeClockAudio");
            go.transform.SetParent(transform, false);
            _audio = go.AddComponent<AudioSource>();
            _audio.playOnAwake = false;
            _audio.spatialBlend = 1f;                      // comes from the clock
            _audio.rolloffMode = AudioRolloffMode.Linear;
            _audio.minDistance = 8f;
            _audio.maxDistance = 45f;
            _audio.dopplerLevel = 0f;
        }
        var m = Active;
        _audio.transform.position = m != null && m.visual != null ? m.visual.position + Vector3.up * 1.35f : transform.position;
        _audio.pitch = pitch;
        _audio.PlayOneShot(clip, volume);
    }

    private static void EnsureSounds()
    {
        if (s_key != null) return;
        const int rate = 22050;
        // key press: a soft plastic tick and a short 1.3 kHz keypad beep
        s_key = Synth("TimeClockKey", 0.11f, rate, (t, rng) =>
        {
            float s = t < 0.006f ? (float)(rng.NextDouble() * 2 - 1) * 0.35f : 0f;
            if (t > 0.008f && t < 0.085f)
            {
                float a = t - 0.008f, env = Mathf.Clamp01(a / 0.004f) * Mathf.Clamp01((0.077f - a) / 0.012f);
                s += Mathf.Sign(Mathf.Sin(2f * Mathf.PI * 1320f * a)) * 0.16f * env + Mathf.Sin(2f * Mathf.PI * 1320f * a) * 0.18f * env;
            }
            return s;
        });
        // accepted: a mechanical "ka-chunk" stamp, then beep-BEEP (rising)
        s_accept = Synth("TimeClockAccept", 0.62f, rate, (t, rng) =>
        {
            float s = 0f;
            if (t < 0.02f) s += (float)(rng.NextDouble() * 2 - 1) * 0.55f * Mathf.Exp(-t * 160f);                  // "ka"
            s += Mathf.Sin(2f * Mathf.PI * 95f * t) * 0.55f * Mathf.Exp(-t * 30f);                                      // body thump
            if (t > 0.07f && t < 0.10f) s += (float)(rng.NextDouble() * 2 - 1) * 0.5f * Mathf.Exp(-(t - 0.07f) * 120f); // "chunk"
            if (t > 0.07f) s += Mathf.Sin(2f * Mathf.PI * 70f * (t - 0.07f)) * 0.5f * Mathf.Exp(-(t - 0.07f) * 25f);
            s += Beep(t - 0.24f, 0.09f, 1175f) + Beep(t - 0.36f, 0.20f, 1568f);
            return s;
        });

        static float Beep(float a, float len, float f)
        {
            if (a < 0f || a > len) return 0f;
            float env = Mathf.Clamp01(a / 0.005f) * Mathf.Clamp01((len - a) / 0.02f);
            return (Mathf.Sin(2f * Mathf.PI * f * a) * 0.28f + Mathf.Sin(2f * Mathf.PI * f * 2f * a) * 0.06f) * env;
        }
    }

    private static AudioClip Synth(string name, float seconds, int rate, System.Func<float, System.Random, float> f)
    {
        int n = Mathf.CeilToInt(seconds * rate);
        var data = new float[n];
        var rng = new System.Random(1234);
        for (int i = 0; i < n; i++) data[i] = Mathf.Clamp(f((float)i / rate, rng), -1f, 1f);
        var clip = AudioClip.Create(name, n, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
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
        var room = this.room != null ? this.room : GetComponentInParent<BreakRoom>();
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

    /// <summary>Where the person punching in stands: the stand spot, nudged so the punch-in clip's LEFT hand (it reaches ~0.44 m
    /// forward and ~0.12 m to the left) lands on the clock.</summary>
    public Vector3 PunchSpot
    {
        get
        {
            var m = Active;
            if (m == null || m.visual == null) return FrontSpot;
            Vector3 toward = m.visual.position - m.stand.position; toward.y = 0f;
            float d = toward.magnitude;
            if (d < 0.01f) return FrontSpot;
            toward /= d;
            Vector3 right = Vector3.Cross(Vector3.up, toward);
            // wanted: the face of the clock 0.46 m in front of the hips
            float step = Mathf.Clamp(d - FaceOut - 0.46f, -0.2f, 0.25f);
            return m.stand.position + toward * step + right * 0.12f;
        }
    }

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
