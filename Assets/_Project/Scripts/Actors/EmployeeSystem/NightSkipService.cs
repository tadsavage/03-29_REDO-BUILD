using GameCore.Economy;
using GameCore.Services;
using UnityEngine;
using UnityEngine.UIElements;
using K = StaffUIKit;

/// <summary>
/// After hours (Tad, 2026-12-10): when the whole crew has gone home and nobody starts for a while, the screen fades to
/// black, a clock face spins through the night, and the game fades back in 30 minutes before the first shift so you
/// watch them walk in.
///
/// Starts when: shift rules are on (<see cref="ShiftDutyService.Active"/>: not during HAL blocks), the setting is on
/// (<see cref="Enabled"/>, a switch in the Shift Manager), the game is not paused, no window is blocking the world,
/// every schedulable worker is HOME, at least <see cref="AfterLastShiftMinutes"/> have passed since anyone was on the
/// clock, and the next shift is at least <see cref="MinGapMinutes"/> away.
///
/// The night still happens: the simulation keeps running underneath (wages, deadlines, trucks at the gate), it just
/// runs fast. TURBO (about a game hour per real second, physics off, the world camera drawing nothing) only while every
/// truck is standing still; while any truck is driving it drops to plain 8x so trucks never move in huge steps.
/// Stops at the wake time, when anyone comes on the clock (overtime, an early shift), when something else pauses the
/// game (the pause menu, a dialog), or when the player presses WAKE UP (then it waits for the next shift before skipping again).
/// </summary>
public class NightSkipService : MonoBehaviour
{
    public const int AfterLastShiftMinutes = 30;
    // The crew leaves home ArriveLeadMinutes before a shift (2026-12-15): wake a quarter hour before that.
    public const int WakeBeforeMinutes = ShiftDutyService.ArriveLeadMinutes + 15;
    public const int MinGapMinutes = 120;
    private const float TurboMaxDelta = 3f;       // scaled seconds per frame in turbo (60 game seconds)
    private const float TurboTimeScale = 100f;    // Unity's ceiling for Time.timeScale (it clamps anything above 100)
    private const float SafeTimeScale = 8f;
    private const float FadeSeconds = 0.8f;
    private const string PrefKey = "NightSkip.enabled";

    private static NightSkipService s_instance;

    public static bool Enabled
    {
        get => PlayerPrefs.GetInt(PrefKey, 1) == 1;
        set { PlayerPrefs.SetInt(PrefKey, value ? 1 : 0); PlayerPrefs.Save(); if (!value) s_instance?.Wake("switched off"); }
    }

    public static bool IsSkipping => s_instance != null && s_instance._skipping;

    // state
    private bool _skipping;
    private long _wakeAt;
    private long _lastWorking = -1;
    private bool _heldByPlayer;          // the player woke it: no new skip until someone is on the clock again
    private float _speedBefore = 1f, _maxDeltaBefore = 0.3333333f;
    private int _cullBefore;
    private bool _haveCull;   // -1 is a real mask ("Everything"), so it cannot double as "nothing saved"
    private Camera _cam;
    private SimulationMode? _physicsBefore;
    private float _setScale;
    private float _fade;                 // 0..1 overlay opacity
    private float _check;
    private Vector3[] _truckPos = new Vector3[0];

    // UI
    private UIDocument _doc;
    private VisualElement _root, _face, _hourHand, _minHand;
    private Label _digital, _wakeLine, _note;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => s_instance = null;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (s_instance != null) return;
        foreach (var orphan in Resources.FindObjectsOfTypeAll<NightSkipService>())
            if (orphan != null) DestroyImmediate(orphan.gameObject);
        var go = new GameObject("[NightSkipService]") { hideFlags = HideFlags.HideInHierarchy };
        go.SetActive(false);   // configure the document before it first draws (CLAUDE.md, second UIDocument rules)
        DontDestroyOnLoad(go);
        s_instance = go.AddComponent<NightSkipService>();
        s_instance._doc = go.AddComponent<UIDocument>();
        s_instance._doc.panelSettings = SharedPanelSettings.Find();
        s_instance._doc.sortingOrder = UILayers.WindowAboveHud + 6f;
        go.SetActive(true);
        s_instance.Build();
    }

    private void OnDestroy()
    {
        if (_skipping) RestoreWorld();
        if (s_instance == this) s_instance = null;
    }

    // ── loop ──────────────────────────────────────────────────────────────────────────────────────────────

    private void Update()
    {
        UpdateOverlay();

        if (_skipping) { SkipTick(); return; }

        _check -= Time.unscaledDeltaTime;
        if (_check > 0f) return;
        _check = 0.5f;
        if (ShouldStart(out long next)) Begin(next);
    }

    private bool ShouldStart(out long nextStart)
    {
        nextStart = -1;
        if (!Enabled || !ShiftDutyService.Active || EmployeeRegistry.Instance == null) return false;
        if (!ServiceLocator.TryGet(out SimulationTimeService clock) || clock == null) return false;
        long now = clock.TotalMinutesElapsed;

        int crew = 0;
        bool anyWorking = false, allHome = true;
        long next = long.MaxValue;
        foreach (var e in EmployeeRegistry.Instance.All)
        {
            if (!ShiftManagerPanel.IsScheduleable(e)) continue;
            crew++;
            var r = e.Record;
            if (ShiftClock.ShouldBeWorking(r, now) || !ShiftClock.IsScheduled(r)) anyWorking = true;
            if (!ShiftDutyService.IsHome(e)) allHome = false;
            if (ShiftClock.NextWindowAfter(r, now, out long from, out _) && from < next) next = from;
        }

        if (anyWorking || crew == 0) { _lastWorking = now; _heldByPlayer = false; return false; }
        if (_lastWorking < 0) _lastWorking = now;   // first look after a load: give them the grace period too
        if (_heldByPlayer || !allHome) return false;
        if (now - _lastWorking < AfterLastShiftMinutes) return false;
        if (next == long.MaxValue || next - now < MinGapMinutes) return false;
        if (Time.timeScale <= 0f || UIModalGuard.IsBlockingWorld || OvertimeAskModal.IsOpen) return false;

        nextStart = next;
        return true;
    }

    private void Begin(long nextStart)
    {
        _skipping = true;
        _wakeAt = nextStart - WakeBeforeMinutes;
        _speedBefore = Mathf.Max(1f, Time.timeScale);
        _maxDeltaBefore = Time.maximumDeltaTime;
        _cam = Camera.main;
        _haveCull = _cam != null;
        _cullBefore = _haveCull ? _cam.cullingMask : 0;
        _physicsBefore = null;

        string when = GameWeek.Clock((int)(nextStart % 1440));
        _wakeLine.text = $"Crew back at {when} ({GameWeek.Long[GameWeek.DayOfWeek((int)(nextStart / 1440) + 1)]})";
        SystemsLogWindow.Log($"Everyone has gone home - skipping ahead to {GameWeek.Clock((int)(_wakeAt % 1440))}, {WakeBeforeMinutes} minutes before the {when} shift.");
        if (AudioManager.Has("SchedulerDayChange")) AudioManager.Play("SchedulerDayChange");
        _check = 0f;
    }

    private void SkipTick()
    {
        var c = GameWeek.Service();
        if (c == null) { Wake("clock gone"); return; }
        long now = c.TotalMinutesElapsed;

        // Someone else paused the game (a dialog, the pause button): stand down.
        if (_setScale > 0f && !Mathf.Approximately(Time.timeScale, _setScale)) { Wake("the game was paused", restoreSpeed: false); return; }
        if (!Enabled || !ShiftDutyService.Active) { Wake("shift rules off"); return; }
        if (now >= _wakeAt) { Wake("morning"); return; }

        _check -= Time.unscaledDeltaTime;
        if (_check <= 0f)
        {
            _check = 0.5f;
            foreach (var e in EmployeeRegistry.Instance.All)
                if (ShiftManagerPanel.IsScheduleable(e) && ShiftClock.ShouldBeWorking(e.Record, now)) { Wake("someone is on the clock"); return; }
        }

        // Fade in first, then speed up once the screen is dark.
        if (_fade < 0.98f) { Apply(SafeTimeScale, turbo: false); return; }
        bool trucksStill = TrucksStill();
        long left = _wakeAt - now;
        Apply(trucksStill && left > 20 ? TurboTimeScale : SafeTimeScale, turbo: trucksStill && left > 20);
        if (_cam != null) _cam.cullingMask = 0;
        _note.text = trucksStill ? "Trucks and orders keep running while you're away." : "A truck is on the move - slowing down so it parks safely.";
    }

    private void Apply(float scale, bool turbo)
    {
        Time.maximumDeltaTime = turbo ? TurboMaxDelta : _maxDeltaBefore;
        if (turbo && _physicsBefore == null) { _physicsBefore = Physics.simulationMode; Physics.simulationMode = SimulationMode.Script; }
        if (!turbo && _physicsBefore != null) { Physics.simulationMode = _physicsBefore.Value; _physicsBefore = null; }
        Time.timeScale = scale;
        _setScale = Time.timeScale;   // what Unity actually took (it clamps), so the "someone paused" check compares like with like
    }

    /// <summary>True while no truck moved since the last frame and none is in a driving state.</summary>
    private bool TrucksStill()
    {
        var trucks = TruckController.ActiveTrucks();
        bool still = true;
        if (_truckPos.Length != trucks.Length) { _truckPos = new Vector3[trucks.Length]; still = false; }
        for (int i = 0; i < trucks.Length; i++)
        {
            var p = trucks[i].transform.position;
            if ((p - _truckPos[i]).sqrMagnitude > 0.0004f) still = false;
            _truckPos[i] = p;
            switch (trucks[i].State)
            {
                case TruckController.TruckState.Idle:
                case TruckController.TruckState.Docked:
                case TruckController.TruckState.WaitingForDoor:
                case TruckController.TruckState.Queuing:
                case TruckController.TruckState.GuardCheck:
                    break;
                default:
                    still = false;
                    break;
            }
        }
        return still;
    }

    private void WakeByPlayer()
    {
        _heldByPlayer = true;
        Wake("woken by the player");
    }

    private void Wake(string why, bool restoreSpeed = true)
    {
        if (!_skipping) return;
        _skipping = false;
        float paused = Time.timeScale;
        RestoreWorld();
        if (restoreSpeed)
        {
            var top = FindAnyObjectByType<TopBarUI>();
            if (top != null) top.SetGameSpeed(_speedBefore); else Time.timeScale = _speedBefore;
        }
        else Time.timeScale = paused;
        _setScale = 0f;
        var c = GameWeek.Service();
        if (c != null) SystemsLogWindow.Log((why == "morning" ? $"Back to it - {GameWeek.Label(c.Day)}, {c.TimeString}. The crew is on the way in." : $"Night skip stopped at {GameWeek.Label(c.Day)}, {c.TimeString} ({why}).") );
    }

    private void RestoreWorld()
    {
        Time.maximumDeltaTime = _maxDeltaBefore;
        if (_physicsBefore != null) { Physics.simulationMode = _physicsBefore.Value; _physicsBefore = null; }
        if (_cam != null && _haveCull) _cam.cullingMask = _cullBefore;
        _cam = null;
        _haveCull = false;
    }

    // ── overlay ──────────────────────────────────────────────────────────────────────────────────────────

    private void UpdateOverlay()
    {
        if (_root == null) return;
        float target = _skipping ? 1f : 0f;
        _fade = Mathf.MoveTowards(_fade, target, Time.unscaledDeltaTime / FadeSeconds);
        _root.style.display = _fade > 0.001f ? DisplayStyle.Flex : DisplayStyle.None;
        _root.pickingMode = _skipping ? PickingMode.Position : PickingMode.Ignore;
        _root.style.opacity = _fade;
        if (_fade <= 0.001f) return;

        var c = GameWeek.Service();
        if (c == null) return;
        float minutes = c.Hour * 60 + c.Minute;
        _minHand.style.rotate = new Rotate(new Angle(c.Minute * 6f, AngleUnit.Degree));
        _hourHand.style.rotate = new Rotate(new Angle((minutes % 720f) * 0.5f, AngleUnit.Degree));
        _digital.text = $"{GameWeek.Label(c.Day)}   {c.TimeString}";
    }

    private void Build()
    {
        var doc = _doc != null ? _doc.rootVisualElement : null;
        if (doc == null) return;
        doc.style.position = Position.Absolute;
        doc.style.left = doc.style.top = doc.style.right = doc.style.bottom = 0;
        doc.pickingMode = PickingMode.Ignore;

        _root = new VisualElement();
        _root.style.position = Position.Absolute;
        _root.style.left = _root.style.top = _root.style.right = _root.style.bottom = 0;
        _root.style.backgroundColor = new Color(0.01f, 0.015f, 0.03f, 1f);
        _root.style.alignItems = Align.Center;
        _root.style.justifyContent = Justify.Center;
        _root.style.display = DisplayStyle.None;
        _root.style.opacity = 0f;
        doc.Add(_root);

        var title = K.Text("AFTER HOURS", 22, K.Subtle, true);
        title.style.letterSpacing = 6;
        title.style.marginBottom = 26;
        _root.Add(title);

        const float size = 340f;
        _face = new VisualElement();
        _face.style.width = size; _face.style.height = size;
        _face.style.backgroundColor = new Color(0.06f, 0.08f, 0.12f, 1f);
        K.Box(_face, new Color(0.55f, 0.66f, 0.80f, 1f), 6, size / 2f);
        _root.Add(_face);

        for (int i = 0; i < 12; i++)
        {
            bool major = i % 3 == 0;
            var arm = new VisualElement { pickingMode = PickingMode.Ignore };
            arm.style.position = Position.Absolute;
            arm.style.left = size / 2f - 6f - 1f; arm.style.top = 0; arm.style.width = 2; arm.style.height = size - 12f;
            arm.style.left = (size - 12f) / 2f - 1f;
            arm.style.rotate = new Rotate(new Angle(i * 30f, AngleUnit.Degree));
            var tick = new VisualElement { pickingMode = PickingMode.Ignore };
            tick.style.position = Position.Absolute;
            tick.style.top = 10; tick.style.left = major ? -2 : -1;
            tick.style.width = major ? 6 : 4; tick.style.height = major ? 24 : 14;
            tick.style.backgroundColor = major ? K.Title : K.Faint;
            K.Radius(tick, 2);
            arm.Add(tick);
            _face.Add(arm);
        }

        _hourHand = Hand(size - 12f, 92f, 12f, K.Title);
        _minHand = Hand(size - 12f, 138f, 7f, K.Orange);
        _face.Add(_hourHand);
        _face.Add(_minHand);
        var hub = new VisualElement { pickingMode = PickingMode.Ignore };
        hub.style.position = Position.Absolute;
        hub.style.width = 22; hub.style.height = 22;
        hub.style.left = (size - 12f) / 2f - 11f; hub.style.top = (size - 12f) / 2f - 11f;
        hub.style.backgroundColor = K.Orange;
        K.Radius(hub, 11);
        _face.Add(hub);

        _digital = K.Text("", 30, K.Title, true);
        _digital.style.marginTop = 30;
        _root.Add(_digital);
        _wakeLine = K.Text("", 20, K.Warn, true);
        _wakeLine.style.marginTop = 8;
        _root.Add(_wakeLine);
        _note = K.Text("", 15, K.Subtle);
        _note.style.marginTop = 6;
        _root.Add(_note);

        var wake = K.Primary("WAKE UP NOW", WakeByPlayer, 16);
        wake.style.marginTop = 26;
        _root.Add(wake);
        var hint = K.Text("Turn the night skip off in the Shift Manager (Staff > Shifts).", 13, K.Faint);
        hint.style.marginTop = 10;
        _root.Add(hint);
    }

    /// <summary>A clock hand: a full-face-sized pivot element rotated about its centre, holding a bar from the centre up.</summary>
    private static VisualElement Hand(float faceInner, float length, float width, Color color)
    {
        var pivot = new VisualElement { pickingMode = PickingMode.Ignore };
        pivot.style.position = Position.Absolute;
        pivot.style.left = 0; pivot.style.top = 0;
        pivot.style.width = faceInner; pivot.style.height = faceInner;
        var bar = new VisualElement { pickingMode = PickingMode.Ignore };
        bar.style.position = Position.Absolute;
        bar.style.width = width; bar.style.height = length;
        bar.style.left = faceInner / 2f - width / 2f;
        bar.style.top = faceInner / 2f - length + width / 2f;
        bar.style.backgroundColor = color;
        K.Radius(bar, width / 2f);
        pivot.Add(bar);
        return pivot;
    }
}
