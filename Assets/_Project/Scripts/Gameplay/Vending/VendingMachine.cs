using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// One vending machine on the floor (2026-12-24): what is on its shelves, the lit window, the running lights, the button that goes in, the item that falls,
/// the glass door the vendor opens, and its sounds. Added to the placed object by <see cref="VendingService"/>.
/// All places are in the model's own directions: metres, +Z out of the front, the window at +X and the buttons at -X.
/// </summary>
public class VendingMachine : MonoBehaviour
{
    private const int Shown = 4, PerShown = 3;   // items drawn in a slot, and how many each stands for
    private static readonly float[] Rows = { 1.378f, 1.057f, 0.759f };
    private static readonly float[] Cols = { 0.235f, 0.040f };
    private static readonly Vector3 Tray = new(0.14f, 0.27f, 0.245f), Hinge = new(0.385f, 1.213f, 0.226f);

    public VendingMachineState State;
    public readonly List<EmployeeIdentity> Line = new();
    /// <summary>The vendor has it open.</summary>
    public bool Serviced { get; private set; }
    /// <summary>Its parts are up (not while it is still landing).</summary>
    public bool Ready => _v != null;

    private PlacedObject _placed;
    private Transform _m, _v, _door, _flap, _fallen;
    private readonly Transform[] _buttons = new Transform[3];
    private readonly Vector3[] _buttonHome = new Vector3[3];
    private readonly Transform[] _items = new Transform[VendingRules.Slots * Shown];
    private readonly int[] _drawn = new int[VendingRules.Slots];
    private readonly Material[] _bulbs = new Material[3];
    private Material _back, _display;
    private Light _light;
    private AudioSource _audio, _hum;
    private float _age, _busy, _flash, _doorAt, _shake;
    private Color _flashColor;
    private int _pressed = -1;
    private float _press;

    private static readonly Dictionary<string, AudioClip> s_clips = new();
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => s_clips.Clear();

    public Vector2Int Cell => _placed != null ? new Vector2Int(_placed.gridX, _placed.gridY) : default;

    private void Awake()
    {
        _placed = GetComponent<PlacedObject>();
        foreach (var t in GetComponentsInChildren<Transform>(true))
            for (int i = 0; i < 3; i++) if (t.name == "vending_machine_button_" + (i + 1)) { _buttons[i] = t; _buttonHome[i] = t.localPosition; }
        _m = _buttons[0] != null ? _buttons[0].parent : transform;
        for (int i = 0; i < _drawn.Length; i++) _drawn[i] = -1;
    }

    private void OnDisable()
    {
        Line.Clear(); Serviced = false; _busy = 0f; _doorAt = 0f; _shake = 0f;
        if (_fallen != null) Destroy(_fallen.gameObject);
        if (_v != null) _v.localPosition = Vector3.zero;
    }

    private void OnDestroy()
    {
        foreach (var m in _bulbs) if (m != null) Destroy(m);
        if (_back != null) Destroy(_back);
        if (_display != null) Destroy(_display);
    }

    // ── where things are ──────────────────────────────────────────────────────────────────────────────────

    /// <summary>Where the nth person in line stands (0 = at the buttons), on the floor.</summary>
    public Vector3 Front(int n) => _m.TransformPoint(new Vector3(-0.08f - 0.18f * n, 0f, 0.80f + 0.85f * n));
    /// <summary>Where the buyer's feet are while pressing.</summary>
    public Vector3 Close => _m.TransformPoint(new Vector3(-0.14f, 0f, 0.66f));
    public Vector3 Face => _m.TransformPoint(new Vector3(0f, 1.2f, 0.2f));
    public Vector3 Out => _m.forward;
    public Vector3 ButtonPoint(int slot) => _m.TransformPoint(new Vector3(-0.30f, 1.40f - 0.095f * (slot / 2), 0.24f));
    public Vector3 TrayPoint => _m.TransformPoint(Tray + new Vector3(0f, 0.08f, 0.02f));
    public Vector3 SlotPoint(int slot) => _m.TransformPoint(SlotLocal(slot) + new Vector3(0f, 0.08f, 0.12f));
    private static Vector3 SlotLocal(int slot) => new(Cols[slot % 2], Rows[slot / 2], 0.125f);
    /// <summary>A spot in the half circle of people watching (side -1..1).</summary>
    public Vector3 Watch(float side, float far) => _m.TransformPoint(Quaternion.Euler(0f, side * 62f, 0f) * new Vector3(0f, 0f, far));

    // ── building the parts ────────────────────────────────────────────────────────────────────────────────

    private void Build()
    {
        var anim = _m.GetComponentInParent<Animator>();
        if (anim != null && anim.transform.IsChildOf(transform)) anim.enabled = false;
        foreach (Transform c in _m)   // the six products the model came with
            if (c.name.StartsWith("Flakes") || c.name == "Cola" || c.name == "Orange") c.gameObject.SetActive(false);

        _v = new GameObject("VendingParts").transform;
        _v.SetParent(_m, false);
        _back = VendingArt.Glow(Color.white); _display = VendingArt.Glow(Color.black);
        for (int i = 0; i < 3; i++) _bulbs[i] = VendingArt.Glow(Color.black);
        VendingArt.Box(_v, "Backlight", new Vector3(0.14f, 1.212f, 0.028f), new Vector3(0.43f, 0.90f, 0.004f), _back);
        for (int i = 0; i < 11; i++)
            VendingArt.Box(_v, "Bulb", new Vector3(-0.465f + i * 0.09f, 1.732f, 0.222f), Vector3.one * 0.034f, _bulbs[i % 3], "Sphere");
        VendingArt.Box(_v, "Display", new Vector3(-0.30f, 1.585f, 0.212f), new Vector3(0.23f, 0.085f, 0.014f), _display);
        VendingArt.Box(_v, "Coins", new Vector3(-0.30f, 1.06f, 0.200f), new Vector3(0.10f, 0.13f, 0.012f), VendingArt.Lit("#B9BEC6", 0.7f));
        VendingArt.Box(_v, "Coin slot", new Vector3(-0.30f, 1.08f, 0.207f), new Vector3(0.012f, 0.05f, 0.004f), VendingArt.Lit("#101216"));
        VendingArt.Box(_v, "Tray", new Vector3(0.14f, 0.36f, 0.215f), new Vector3(0.42f, 0.22f, 0.008f), VendingArt.Lit("#101216"));
        VendingArt.Box(_v, "Tray lip", new Vector3(0.14f, 0.252f, 0.250f), new Vector3(0.44f, 0.02f, 0.075f), VendingArt.Lit("#B9BEC6", 0.7f));
        _flap = new GameObject("Flap").transform;
        _flap.SetParent(_v, false); _flap.localPosition = new Vector3(0.14f, 0.47f, 0.222f);
        VendingArt.Box(_flap, "Plate", new Vector3(0f, -0.07f, 0f), new Vector3(0.40f, 0.13f, 0.006f), VendingArt.Lit("#5A616C", 0.6f));

        _door = new GameObject("Door").transform;
        _door.SetParent(_v, false); _door.localPosition = Hinge;
        var rim = VendingArt.Lit("#D7DBE2", 0.7f);
        const float w = 0.49f, h = 0.98f;
        VendingArt.Box(_door, "Glass", new Vector3(-w / 2f, 0f, 0f), new Vector3(w, h, 0.004f), VendingArt.Glass);
        VendingArt.Box(_door, "Rim", new Vector3(-w / 2f, h / 2f, 0f), new Vector3(w + 0.02f, 0.022f, 0.016f), rim);
        VendingArt.Box(_door, "Rim", new Vector3(-w / 2f, -h / 2f, 0f), new Vector3(w + 0.02f, 0.022f, 0.016f), rim);
        VendingArt.Box(_door, "Rim", new Vector3(0f, 0f, 0f), new Vector3(0.022f, h, 0.016f), rim);
        VendingArt.Box(_door, "Rim", new Vector3(-w, 0f, 0f), new Vector3(0.022f, h, 0.016f), rim);
        VendingArt.Box(_door, "Handle", new Vector3(-w, 0f, 0.022f), new Vector3(0.014f, 0.16f, 0.028f), VendingArt.Lit("#3A3F47", 0.6f));

        var lamp = new GameObject("Light");
        lamp.transform.SetParent(_v, false); lamp.transform.localPosition = new Vector3(0f, 1.3f, 0.7f);
        _light = lamp.AddComponent<Light>();
        _light.type = LightType.Point; _light.range = 2.6f; _light.shadows = LightShadows.None; _light.enabled = false;
        _audio = Source(); _hum = Source();
        _hum.loop = true; _hum.clip = Clip("VendHum");
    }

    private AudioSource Source()
    {
        var s = _v.gameObject.AddComponent<AudioSource>();
        s.playOnAwake = false; s.spatialBlend = 1f; s.rolloffMode = AudioRolloffMode.Linear; s.minDistance = 8f; s.maxDistance = 45f; s.dopplerLevel = 0f;
        return s;
    }

    private static AudioClip Clip(string name)
    {
        if (!s_clips.TryGetValue(name, out var c) || c == null) s_clips[name] = c = Resources.Load<AudioClip>("Vending/" + name);
        return c;
    }

    private void Sound(string name, float volume = 1f)
    {
        var c = Clip(name);
        if (c != null && _audio != null) _audio.PlayOneShot(c, volume * AudioManager.GameVolumeLevel);
    }

    // ── every frame ───────────────────────────────────────────────────────────────────────────────────────

    private void Update()
    {
        if (State == null) return;
        if (_v == null) { if ((_age += Time.unscaledDeltaTime) < 2f) return; Build(); }   // it may still be dropping into place
        float dt = Time.deltaTime, t = Time.time;
        for (int i = Line.Count - 1; i >= 0; i--) if (Line[i] == null) Line.RemoveAt(i);
        for (int s = 0; s < VendingRules.Slots; s++) Draw(s);

        _busy = Mathf.Max(0f, _busy - dt); _flash = Mathf.Max(0f, _flash - dt);
        bool busy = _busy > 0f || Serviced, empty = State.Stock == 0;
        float glow = empty && !busy ? (Mathf.PerlinNoise(t * 9f, 0.3f) > 0.4f ? 0.55f : 0.15f) : busy ? 1.9f + 0.35f * Mathf.Sin(t * 14f) : 1.05f;
        _back.SetColor("_BaseColor", new Color(0.80f, 0.93f, 1f) * glow);
        int step = (int)(t * (busy ? 11f : 1.6f));
        for (int i = 0; i < 3; i++)
        {
            bool on = !empty && (step + i) % 3 == 0;
            Color c = i == 0 ? new Color(1f, 0.35f, 0.2f) : i == 1 ? new Color(1f, 0.85f, 0.25f) : new Color(0.3f, 0.9f, 1f);
            _bulbs[i].SetColor("_BaseColor", c * (on ? (busy ? 3.2f : 1.7f) : 0.30f));
        }
        _display.SetColor("_BaseColor", _flash > 0f ? _flashColor * (Mathf.Repeat(t * 6f, 1f) < 0.6f ? 2.4f : 0.5f) : empty ? new Color(0.9f, 0.1f, 0.05f) : new Color(0.05f, 0.45f, 0.25f));
        _light.enabled = busy;
        if (busy) { _light.color = Color.Lerp(new Color(0.75f, 0.9f, 1f), new Color(1f, 0.75f, 0.35f), 0.5f + 0.5f * Mathf.Sin(t * 5f)); _light.intensity = 2.2f + 0.7f * Mathf.Sin(t * 14f); }

        bool hum = busy && Time.timeScale > 0f && _hum.clip != null;
        _hum.volume = 0.5f * AudioManager.GameVolumeLevel;
        if (hum && !_hum.isPlaying) _hum.Play(); else if (!hum && _hum.isPlaying) _hum.Stop();

        if (_pressed >= 0)
        {
            _press -= dt;
            var b = _buttons[_pressed];
            if (b != null) b.localPosition = _buttonHome[_pressed] + Vector3.back * (0.016f * Mathf.Clamp01(_press / 0.12f));
            if (_press <= 0f) _pressed = -1;
        }
        _doorAt = Mathf.MoveTowards(_doorAt, Serviced ? 1f : 0f, dt * 1.5f);
        _door.localRotation = Quaternion.Euler(0f, 115f * Mathf.SmoothStep(0f, 1f, _doorAt), 0f);
        _shake = Mathf.Max(0f, _shake - dt * 2.2f);
        if (_shake > 0f || _v.localPosition != Vector3.zero) _v.localPosition = new Vector3(Mathf.Sin(t * 60f) * 0.012f * _shake, 0f, 0f);
    }

    private void Draw(int slot)
    {
        var s = State.slots[slot];
        int key = s.product * 100 + s.count;
        if (_drawn[slot] == key) return;
        _drawn[slot] = key;
        var p = VendingRules.Find(s.product);
        int show = Mathf.CeilToInt(s.count / (float)PerShown);
        for (int i = 0; i < Shown; i++)
        {
            int n = slot * Shown + i;
            if (_items[n] == null) _items[n] = VendingArt.Item(p, _v);
            VendingArt.Show(_items[n], p);
            _items[n].localPosition = SlotLocal(slot) + new Vector3(i % 2 == 0 ? 0.046f : -0.046f, 0f, i < 2 ? 0.045f : -0.045f);
            _items[n].gameObject.SetActive(i < show);
        }
    }

    // ── a sale ────────────────────────────────────────────────────────────────────────────────────────────

    /// <summary>The button goes in, everything lights up.</summary>
    public void Press(int slot, bool ok)
    {
        _pressed = Mathf.Clamp(slot / 2, 0, 2); _press = 0.35f;
        _flash = 1.4f; _flashColor = ok ? new Color(0.2f, 1f, 0.4f) : new Color(1f, 0.15f, 0.1f);
        if (ok) _busy = 3f;
        Sound(ok ? "VendButton" : "VendNo");
    }

    /// <summary>One item comes off its shelf and falls into the tray, or hangs half way until <see cref="Kick"/>.</summary>
    public void Drop(int slot, VendingProduct p, bool stuck)
    {
        if (_fallen != null) Destroy(_fallen.gameObject);
        _fallen = VendingArt.Item(p, _v);
        _fallen.localPosition = SlotLocal(slot) + new Vector3(0f, 0f, 0.05f);
        Sound("VendWhirr");
        StartCoroutine(stuck ? Hang(_fallen) : Fall(_fallen));
    }

    public bool Landed { get; private set; }

    private IEnumerator Hang(Transform it)
    {
        Landed = false; _busy = 6f;
        Vector3 from = it.localPosition;
        for (float t = 0f; t < 1f && it != null; t += Time.deltaTime / 0.6f)
        {
            it.localPosition = from + new Vector3(0f, -0.02f * t, 0.035f * t);
            it.localRotation = Quaternion.Euler(38f * t, 0f, 9f * t);
            yield return null;
        }
    }

    private IEnumerator Fall(Transform it)
    {
        Landed = false; _busy = Mathf.Max(_busy, 2f);
        Vector3 from = it.localPosition; Quaternion rot = it.localRotation;
        for (float t = 0f; t < 1f && it != null; t += Time.deltaTime / 0.35f) { it.localPosition = from + new Vector3(0f, 0f, 0.03f * t); yield return null; }
        float y = from.y, v = 0f, spin = Random.Range(-1f, 1f) * 300f;
        while (it != null)
        {
            v += 9.8f * Time.deltaTime; y -= v * Time.deltaTime;
            if (y <= 0.30f) break;
            it.localPosition = new Vector3(Mathf.Lerp(Tray.x, from.x, (y - 0.3f) / Mathf.Max(0.01f, from.y - 0.3f)), y, 0.18f);
            rot *= Quaternion.Euler(0f, 0f, spin * Time.deltaTime);
            it.localRotation = rot;
            yield return null;
        }
        if (it == null) yield break;
        Sound("VendClunk");
        _shake = Mathf.Max(_shake, 0.25f);
        for (float t = 0f; t < 1f && it != null; t += Time.deltaTime / 0.35f)   // out through the flap, one small hop
        {
            it.localPosition = new Vector3(Tray.x, Tray.y + 0.05f * Mathf.Sin(t * Mathf.PI), Mathf.Lerp(0.18f, Tray.z, t));
            it.localRotation = Quaternion.Slerp(rot, Quaternion.Euler(-90f, 0f, 0f), t);
            _flap.localRotation = Quaternion.Euler(-65f * Mathf.Sin(t * Mathf.PI), 0f, 0f);
            yield return null;
        }
        _flap.localRotation = Quaternion.identity;
        Landed = true;
    }

    public void Kick(bool frees)
    {
        _shake = 1f; Sound("VendKick");
        if (frees && _fallen != null) { StopAllCoroutines(); StartCoroutine(Fall(_fallen)); }
    }

    /// <summary>Out of the tray and into somebody's hand (null = it is not there).</summary>
    public Transform Take()
    {
        var it = _fallen; _fallen = null; Landed = false;
        if (it != null) it.SetParent(null, true);
        return it;
    }

    // ── the vendor ────────────────────────────────────────────────────────────────────────────────────────

    public void Open(bool open)
    {
        if (Serviced == open) return;
        Serviced = open;
        Sound("VendDoor");
    }

    public void Filled(int slot) { _flash = 0.5f; _flashColor = new Color(0.2f, 1f, 0.4f); Sound("VendFill", 0.8f); }
}
