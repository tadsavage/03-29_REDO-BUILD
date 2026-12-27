using System.Collections.Generic;
using GameCore.Building.Roof;
using GameCore.Economy;
using GameCore.Hud;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

/// <summary>
/// Somebody reached a new level (2026-12-25): the camera flies in, lights, music, confetti, the crew runs over, Tug gets on the intercom and the skill point smashes into the
/// skill window. About 8 seconds; any click or key ends it at once with the window open, Esc without it. Busy or somebody else already on: a card at the top right instead.
/// </summary>
public class LevelUpShow : MonoBehaviour, IUIPanel
{
    public enum Level { Every = 0, Fifth = 1, Card = 2 }
    private const string Pref = "LevelUp.Show";
    public static Level Setting { get => (Level)Mathf.Clamp(PlayerPrefs.GetInt(Pref, 0), 0, 2); set { PlayerPrefs.SetInt(Pref, (int)value); PlayerPrefs.Save(); } }
    public static string SettingText => Setting switch { Level.Fifth => "LEVEL-UP SHOW: EVERY 5TH", Level.Card => "LEVEL-UP SHOW: CARD ONLY", _ => "LEVEL-UP SHOW: EVERY LEVEL" };

    private const float WaitSeconds = 60f, TugAt = 1.5f, PointAt = 4.5f, HitAt = 5.3f, SettledAt = 6.2f, EndAt = 8f, AimHeight = 1.4f, CrewRange = 25f;
    private const int MostGuests = 6;

    private static LevelUpShow s_instance;
    private static readonly List<(string guid, int level, float since)> s_waiting = new();
    private static readonly Dictionary<string, int> s_cards = new();       // guid -> level: alerts until the points are spent
    private static readonly HashSet<string> s_running = new();             // people running over right now
    private static int s_lastLine = -1;

    // What Tug says, word for word as Mr Savage recorded it: line 1 = Resources/Audio/TugLevelUp1, and so on.
    private static readonly string[] Tug =
    {
        "Hey everybody, looks like somebody down there just got better at their job. Let's all try that.",
        "Hey everybody, this is Tug. We have a level up in the building. I repeat, we have a level up in the building. And no, there is no bonus. Just clapping.",
        "Would the crew please stop what they're doing and look impressed.",
        "All right, somebody leveled up. The rest of you, I know where you park.",
        "Well, well, well. Would you look at that, everybody. A skilled worker. I didn't think we could afford one.",
        "Level up on the floor! Put it on the fridge. Not my fridge.",
        "Holy moly, good news from the floor. Haven't had that all week.",
    };
    private static readonly string[] CrewLines = { "WOOOO!", "Look at you!", "About damn time!", "Show-off!", "Drinks are on them!", "Teach me that!", "Who's a big kid now?", "Level up, baby!", "Do it again!", "Now lift my boxes too!" };

    private UIDocument _back, _front;
    private AudioSource _music;
    private EmployeeIdentity _star;
    private Transform _aim;   // what the camera follows: above the star's head, so the sign does not cover them
    private int _level, _step;
    private float _t, _fade, _yaw;
    private bool _on, _skip, _quit, _opened, _cameraOut;
    private CameraSaveData _camera;
    private FreeLookCamera _cam;
    private PlacementStateMachine _fsm;
    private VisualElement _glow, _sign, _tug, _orb;
    private readonly List<CrewStage.Part> _crew = new();
    private readonly List<GlassShards> _glass = new();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { s_instance = null; s_waiting.Clear(); s_cards.Clear(); s_running.Clear(); }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        if (s_instance != null) return;
        var go = new GameObject("LevelUpShow");
        DontDestroyOnLoad(go);
        s_instance = go.AddComponent<LevelUpShow>();
        s_instance._music = go.AddComponent<AudioSource>();
        s_instance._music.playOnAwake = false; s_instance._music.spatialBlend = 0f;
        GrowthService.OnLevelUp += LeveledUp;   // GrowthService empties the list before every Play
    }

    public static bool Running => s_instance != null && s_instance._on;
    /// <summary>Faster on foot while running over to somebody's show.</summary>
    public static float RunFactor(EmployeeRecord r) => s_running.Count > 0 && r != null && s_running.Contains(r.employeeGuid) ? 2.4f : 1f;

    /// <summary>For testing: the show for this person, whatever the setting.</summary>
    public static void Test(EmployeeRecord r) => s_waiting.Insert(0, (r.employeeGuid, r.skillLevel, Time.unscaledTime));

    private static void LeveledUp(EmployeeRecord r, int level)
    {
        if (Setting == Level.Card || (Setting == Level.Fifth && level % 5 != 0)) { s_cards[r.employeeGuid] = level; return; }
        s_waiting.RemoveAll(w => w.guid == r.employeeGuid);
        s_waiting.Add((r.employeeGuid, level, Time.unscaledTime));
    }

    /// <summary>The cards of those who had no show. They go when the points are spent.</summary>
    public static void KeepAlerts()
    {
        if (s_cards.Count == 0 || EmployeeRegistry.Instance == null) return;
        foreach (var guid in new List<string>(s_cards.Keys))
        {
            var e = EmployeeRegistry.Instance.GetByGuid(guid);
            if (e == null || !GrowthService.Active || GrowthService.PointsLeft(e.Record) == 0) { s_cards.Remove(guid); continue; }
            var r = e.Record; int n = GrowthService.PointsLeft(r);
            HudAlerts.Keep("level:" + guid, HudAlertLevel.Good, $"{r.employeeName} is now level {r.skillLevel}", $"{n} skill point{(n == 1 ? "" : "s")} to spend.", e.transform.position, () => SkillTreeUI.Open(r), "Click to spend");
        }
    }

    // ── waiting ───────────────────────────────────────────────────────────────────────────────────────────

    private void Update()
    {
        RoofService.OpenForShow = _on || _cameraOut;   // a roof that is "always on" opens for the show and closes when the camera flies back
        if (_fade > 0f && _music.isPlaying) { _music.volume = Mathf.Max(0f, _music.volume - Time.unscaledDeltaTime / _fade); if (_music.volume <= 0f) { _music.Stop(); _fade = 0f; } }
        for (int i = _glass.Count - 1; i >= 0; i--) if (!_glass[i].Tick(Mathf.Min(Time.unscaledDeltaTime, 0.05f))) { _glass[i].RemoveFromHierarchy(); _glass.RemoveAt(i); }
        if (_on) { Run(); return; }
        if (_cameraOut && !SkillTreeUI.Shown) CameraBack();
        if (_wheelFor != null && !SkillTreeUI.Shown) { var r = _wheelFor; _wheelFor = null; TraitWheelUI.Open(r); }   // the points first, then the wheel
        if (s_waiting.Count == 0) return;
        if (!GrowthService.Active || EmployeeRegistry.Instance == null) { s_waiting.Clear(); return; }
        var w = s_waiting[0];
        var e = EmployeeRegistry.Instance.GetByGuid(w.guid);
        if (e == null || e.Record == null) { s_waiting.RemoveAt(0); return; }
        while (s_waiting.Count > 1) { s_cards[s_waiting[1].guid] = s_waiting[1].level; s_waiting.RemoveAt(1); }   // one show at a time, the others get a card
        if (Watchable(e) && Quiet()) { s_waiting.RemoveAt(0); Begin(e, w.level); }
        else if (Time.unscaledTime - w.since > WaitSeconds || !OnSite(e)) { s_waiting.RemoveAt(0); s_cards[w.guid] = w.level; }
    }

    private EmployeeRecord _wheelFor;
    private static bool OnSite(EmployeeIdentity e) => e != null && e.isActiveAndEnabled && !ShiftDutyService.IsHome(e);
    private static bool Watchable(EmployeeIdentity e) => OnSite(e) && Fine(e) && e.transform.position.y < 3f;   // upstairs people are not drawn from the ground view
    private static bool Fine(EmployeeIdentity e) => e.Record != null && BreakService.IsFit(e) && !AccidentService.IsHeld(e) && !AmbulanceService.IsPatient(e);

    /// <summary>The player is not in the middle of something.</summary>
    private bool Quiet()
    {
        if (Time.timeScale <= 0f || ShiftDutyService.Loading || UIModalGuard.IsBlockingWorld || UIModalGuard.IsCapturing || Time.timeSinceLevelLoad < 8f) return false;
        var keys = UIKeyBindingManager.Instance;
        if (keys == null || keys.AnyAuxiliaryOpen || keys.AnyPanelOpen ) return false;
        if (_fsm == null) _fsm = FindAnyObjectByType<PlacementStateMachine>();
        if (_fsm != null && _fsm.HasToolInHand) return false;
        return Mouse.current == null || !(Mouse.current.leftButton.isPressed || Mouse.current.rightButton.isPressed || Mouse.current.middleButton.isPressed);
    }

    // ── the show ──────────────────────────────────────────────────────────────────────────────────────────

    public bool IsOpen => _on;
    public void Show() { }
    /// <summary>Esc or Tab: over, and no window. Done in Update, because this is called while the open windows are being counted.</summary>
    public void Hide() { if (_on) _quit = true; }

    private void Begin(EmployeeIdentity e, int level)
    {
        RoofService.OpenForShow = true;
        _on = true; _star = e; _level = level; _t = 0f; _step = 0; _skip = _quit = _opened = false;
        UIKeyBindingManager.Instance?.RegisterAuxiliary(this);
        _back = Doc(_back, "back", 1f); _front = Doc(_front, "front", 3f);
        Fly(e);
        var root = _back.rootVisualElement; root.Clear(); _front.rootVisualElement.Clear();
        root.style.position = Position.Absolute; root.style.left = root.style.top = root.style.right = root.style.bottom = 0f;
        var catcher = new VisualElement { style = { position = Position.Absolute, left = 0f, top = 0f, right = 0f, bottom = 0f } };   // clicks end the show, they do not reach the floor
        root.Add(catcher);
        root.Add(_glow = new ShowGlow());
        root.Add(_sign = Sign(e.Record, level));
        root.Add(_tug = TugBar());
        HudFx.Pop(_sign, 2.2f, 420);
        ConfettiFx.Play(root, _sign); root.schedule.Execute(() => { if (_on) ConfettiFx.Play(root, _sign); }).StartingIn(1100);
        Play("LevelUpMusic");
        Invite(e);
    }

    private static UIDocument Doc(UIDocument doc, string name, float above)
    {
        if (doc != null) return doc;
        var go = new GameObject("[LevelUpShow " + name + "]") { hideFlags = HideFlags.HideInHierarchy };
        go.SetActive(false);
        DontDestroyOnLoad(go);
        doc = go.AddComponent<UIDocument>();
        doc.panelSettings = SharedPanelSettings.Find(); doc.sortingOrder = UILayers.WindowAboveHud + above;
        go.SetActive(true);
        doc.rootVisualElement.pickingMode = PickingMode.Ignore;
        var s = doc.rootVisualElement.style; s.position = Position.Absolute; s.left = s.top = s.right = s.bottom = 0f;
        return doc;
    }

    private void Fly(EmployeeIdentity e)
    {
        if (_cam == null) _cam = FindAnyObjectByType<FreeLookCamera>();
        if (_cam == null) return;
        if (!_cameraOut) _camera = _cam.GetState();
        _cameraOut = true;
        if (_aim == null) { _aim = new GameObject("[LevelUpShow aim]") { hideFlags = HideFlags.HideInHierarchy }.transform; DontDestroyOnLoad(_aim.gameObject); }
        Vector3 at = _aim.position = e.transform.position + Vector3.up * AimHeight;
        // from the front if nothing stands there, else from the side with the most room; steep, so racks do not hide them
        float front = e.transform.eulerAngles.y + 180f, best = front; int least = int.MaxValue;
        foreach (float turn in new[] { 0f, 35f, -35f, 75f, -75f, 120f, -120f, 180f })
        {
            int blocked = 0; Vector3 back = Quaternion.Euler(0f, front + turn, 0f) * Vector3.back;
            for (float d = 1.2f; d <= 5f; d += 0.6f) if (GameCore.Actors.MachineClearance.SolidAt(e.transform.position + back * d, out _)) blocked++;
            if (blocked < least) { least = blocked; best = front + turn; }
            if (blocked == 0) break;
        }
        _yaw = best;
        _cam.GlideTo(at, best, least > 2 ? 62f : 34f, 6.2f, 0.9f);
    }

    private void CameraBack()
    {
        _cameraOut = false;
        if (_cam == null || _camera == null) return;
        bool mine = _star == null || _cam.FollowTarget == _aim || _cam.FollowTarget == null && _t < 1f;
        if (mine) _cam.GlideTo(_camera.focusPoint, _camera.yaw, _camera.pitch, _camera.distance, 0.8f);   // moved it themself meanwhile: leave it there
        _star = null;
    }

    private void Invite(EmployeeIdentity star)
    {
        Vector3 c = star.transform.position; var cam = Camera.main;
        if (CrewStage.Available(star) && BreakService.IsBetweenJobs(star) && star.AssignedSlot == null)
            Join(new CrewStage.Part { e = star, spot = c, look = () => cam != null ? cam.transform.position : c, clips = new[] { "Cheering", "Silly Dancing", "Clapping" }, minutes = 30, patience = 0, what = "Level up!" });
        var near = new List<EmployeeIdentity>();
        foreach (var o in EmployeeRegistry.Instance.All)
            if (o != null && o != star && SameFloor.Distance(o.transform.position, c) < CrewRange && CrewStage.Available(o) && BreakService.IsBetweenJobs(o)) near.Add(o);
        near.Sort((a, b) => SameFloor.Distance(a.transform.position, c).CompareTo(SameFloor.Distance(b.transform.position, c)));
        int came = 0;
        foreach (var o in near)
        {
            if (came >= MostGuests) break;
            Vector3? at = null;
            foreach (float turn in new[] { 35f, -35f, 75f, -75f, 0f, 100f, -100f })   // round the back, so nobody stands in front of the star
            {
                var spot = CrewStage.Reachable(o, c + Quaternion.Euler(0f, _yaw + turn, 0f) * Vector3.forward * (came < 3 ? 1.7f : 2.6f), 0.9f);
                if (spot == null || _crew.Exists(p => (p.spot - spot.Value).sqrMagnitude < 0.8f)) continue;
                at = spot; break;
            }
            if (at == null) continue;
            if (Join(new CrewStage.Part { e = o, spot = at.Value, look = () => star != null ? star.transform.position : c, clips = new[] { "Clapping", "Cheering", "Silly Dancing", "Laughing" }, lines = CrewLines, lineGap = 4f, minutes = 30, patience = 0, what = "Cheering" }))
            { came++; s_running.Add(o.Record.employeeGuid); }
        }
    }
    private bool Join(CrewStage.Part p) { if (!CrewStage.Join(p)) return false; _crew.Add(p); return true; }

    private void Run()
    {
        _t += Mathf.Min(Time.unscaledDeltaTime, 0.1f);
        if (_star == null || !OnSite(_star) || !Fine(_star) || ShiftDutyService.Loading || UIModalGuard.IsBlockingWorld || EmployeeRegistry.Instance.GetByGuid(_star.Record.employeeGuid) != _star) { End(false); return; }
        if (_quit) { End(false); return; }
        if (_t > 0.35f && (Pressed() || _skip)) { End(true); return; }
        if (_aim != null) _aim.position = _star.transform.position + Vector3.up * AimHeight;
        if (_cam != null && _t > 0.95f && _step == 0) { _cam.SetFollowTarget(_aim); _step = 1; }
        _glow.style.rotate = new Rotate(_t * 9f);
        float out1 = Mathf.Clamp01((_t - PointAt + 0.3f) / 0.4f);
        _glow.style.opacity = Mathf.Min(1f, _t * 2.5f) * (1f - 0.75f * out1);
        _sign.style.translate = new Translate(0f, -460f * out1 * out1);
        _sign.style.scale = new Scale(Vector3.one * (1f + 0.025f * Mathf.Sin(_t * 9f)));
        if (_step <= 1 && _t >= TugAt) { _step = 2; TugTalks(); }
        if (_step == 2 && _t >= PointAt) { _step = 3; OpenWindow(); }
        if (_step == 3 || _step == 4) MovePoint();
        if (_step == 3 && _t >= HitAt) { _step = 4; Smash(); }
        if (_t >= EndAt) End(true);
    }

    private static bool Pressed()
    {
        var m = Mouse.current; var k = Keyboard.current;
        return (m != null && (m.leftButton.wasPressedThisFrame || m.rightButton.wasPressedThisFrame)) || (k != null && k.anyKey.wasPressedThisFrame && !k.escapeKey.wasPressedThisFrame && !k.tabKey.wasPressedThisFrame);
    }

    private void TugTalks()
    {
        int n = new System.Random().Next(Tug.Length);   // Unity's own dice start the same after every load
        if (n == s_lastLine) n = (n + 1) % Tug.Length; s_lastLine = n;
        ((Label)_tug[1]).text = Tug[n];
        _tug.style.display = DisplayStyle.Flex;
        HudFx.Slide(_tug, true, -200f);
        Intercom.Say("TugLevelUp" + (n + 1));
    }

    private void OpenWindow()
    {
        _opened = true;
        SkillTreeUI.Open(_star.Record);
        var win = SkillTreeUI.Window;
        if (win != null) win.experimental.animation.Start(0f, 1f, 420, (e, t) => { float k = 1f - t; e.style.translate = new Translate(0f, 900f * k * k * k); }).OnCompleted(() => win.style.translate = StyleKeyword.Null);
        if (SkillTreeUI.PointsBar != null) SkillTreeUI.PointsBar.style.opacity = 0.25f;
        _orb = new SkillOrb { style = { position = Position.Absolute, width = 210f, height = 210f } };
        _front.rootVisualElement.Add(_orb);
        Play2("PointWhoosh");
        MovePoint();
    }

    /// <summary>Big in the middle of the screen, winds up, then into the strip with the points.</summary>
    private void MovePoint()
    {
        if (_orb == null) return;
        var root = _front.rootVisualElement; var bar = SkillTreeUI.PointsBar;
        Vector2 mid = root.contentRect.size * 0.5f + new Vector2(0f, 60f), to = bar != null && bar.worldBound.width > 1f ? bar.worldBound.center : mid;
        if (_t < HitAt)
        {
            float k = Mathf.Clamp01((_t - PointAt) / (HitAt - PointAt)), go = Mathf.Clamp01((k - 0.55f) / 0.45f);
            float size = Mathf.Lerp(Mathf.Lerp(20f, 230f, Mathf.Clamp01(k * 3.3f)), 90f, go * go);
            Place(Vector2.Lerp(mid + new Vector2(0f, 60f * Mathf.Sin(k * Mathf.PI)), to, go * go * go), size, 1f);
        }
        else if (_t < SettledAt)
        {
            float k = (_t - HitAt) / (SettledAt - HitAt);
            Place(to + new Vector2(0f, -26f * Mathf.Abs(Mathf.Sin(k * Mathf.PI * 2f)) * (1f - k)), Mathf.Lerp(90f, 34f, k), 1f - Mathf.Clamp01((k - 0.7f) / 0.3f));
        }
        else { _orb.RemoveFromHierarchy(); _orb = null; }
    }
    private void Place(Vector2 c, float size, float alpha) { _orb.style.width = _orb.style.height = size; _orb.style.left = c.x - size * 0.5f; _orb.style.top = c.y - size * 0.5f; _orb.style.opacity = alpha; }

    private void Smash()
    {
        var bar = SkillTreeUI.PointsBar;
        if (bar == null) return;
        bar.style.opacity = 1f;
        var glass = new GlassShards(bar.worldBound.center);
        _front.rootVisualElement.Add(glass); _glass.Add(glass);
        HudFx.Shake(SkillTreeUI.Window, 16f, 520); HudFx.Pop(bar, 1.12f, 420);
        Play2("GlassBreak");
    }

    private void End(bool window)
    {
        _on = false;
        s_running.Clear();
        foreach (var p in _crew) CrewStage.Leave(p);
        _crew.Clear();
        _back.rootVisualElement.Clear();
        if (_orb != null) { _orb.RemoveFromHierarchy(); _orb = null; }
        if (_t < EndAt) _fade = 0.5f;
        if (window && !_opened) SkillTreeUI.Open(_star.Record);
        _wheelFor = window && _t >= EndAt && TraitWheel.Waiting(_star.Record) > 0 ? _star.Record : null;   // a skipped show leaves the spin to the alert card
        if (SkillTreeUI.PointsBar != null) SkillTreeUI.PointsBar.style.opacity = 1f;
        if (!window)
        {
            SkillTreeUI.Close();
            if (_star != null && _star.Record != null && GrowthService.PointsLeft(_star.Record) > 0) s_cards[_star.Record.employeeGuid] = _level;
            if (ShiftDutyService.Loading) { _cameraOut = false; _star = null; }   // the load brings its own camera
            else CameraBack();
        }
    }

    // ── pieces ────────────────────────────────────────────────────────────────────────────────────────────

    private void Play(string clip)
    {
        var c = HudFx.SoundsOn ? Resources.Load<AudioClip>("Skills/" + clip) : null;
        if (c == null) return;
        _fade = 0f; _music.clip = c; _music.volume = 0.75f * AudioManager.GameVolumeLevel; _music.Play();
    }
    private void Play2(string clip) { var c = HudFx.SoundsOn ? Resources.Load<AudioClip>("Skills/" + clip) : null; if (c != null) _music.PlayOneShot(c, 0.9f); }

    private static Label Big(string text, int size, Color c)
    {
        var l = JobTalkUI.Text(text, size, c, true);
        var f = Resources.Load<Font>("Resource_Fonts/LilitaOne-Regular");
        if (f != null) l.style.unityFontDefinition = new StyleFontDefinition(FontDefinition.FromFont(f));
        l.style.whiteSpace = WhiteSpace.NoWrap; l.style.unityTextAlign = TextAnchor.MiddleCenter;
        return l;
    }

    private static VisualElement Sign(EmployeeRecord r, int level)
    {
        var holder = new VisualElement { pickingMode = PickingMode.Ignore, style = { position = Position.Absolute, left = 0f, right = 0f, top = 78f, alignItems = Align.Center } };
        var s = new BulbSign { style = { paddingLeft = 60f, paddingRight = 60f, paddingTop = 24f, paddingBottom = 26f, backgroundColor = (Color)new Color32(200, 31, 53, 255), alignItems = Align.Center } };
        JobTalkUI.Box(s, new Color32(125, 15, 32, 255), 6f, 24f);
        var big = Big($"LEVEL {level}!", 96, new Color32(255, 225, 90, 255));
        big.style.textShadow = new TextShadow { offset = new Vector2(0f, 5f), blurRadius = 0f, color = new Color32(122, 58, 0, 255) };
        s.Add(big);
        s.Add(JobTalkUI.Text($"{r.employeeName}, {r.role.DisplayName()}", 24, Color.white, true));
        holder.Add(s);
        return holder;
    }

    private static VisualElement TugBar()
    {
        var b = new VisualElement { pickingMode = PickingMode.Ignore, style = { position = Position.Absolute, left = 0f, right = 0f, bottom = 0f, flexDirection = FlexDirection.Row, alignItems = Align.Center, justifyContent = Justify.Center,
            backgroundColor = new Color(0.05f, 0.08f, 0.11f, 0.96f), paddingTop = 20f, paddingBottom = 22f, paddingLeft = 40f, paddingRight = 40f, borderTopWidth = 3f, borderTopColor = (Color)new Color32(244, 200, 70, 255), display = DisplayStyle.None } };
        var who = JobTalkUI.Text("Tug Dudley, on the intercom:", 22, new Color32(244, 200, 70, 255), true); who.style.marginRight = 14f; who.style.flexShrink = 0f;
        var says = JobTalkUI.Text("", 22, JobTalkUI.Ink); says.style.flexShrink = 1f;
        b.Add(who); b.Add(says);
        return b;
    }
}

/// <summary>Turning rays of light in the middle, dark towards the edges.</summary>
public class ShowGlow : VisualElement
{
    private const int Rays = 18;
    public ShowGlow()
    {
        pickingMode = PickingMode.Ignore;
        style.position = Position.Absolute; style.left = Length.Percent(50f); style.top = Length.Percent(52f); style.width = style.height = 2600f; style.marginLeft = style.marginTop = -1300f;
        generateVisualContent += Paint;
    }

    private void Paint(MeshGenerationContext m)
    {
        Vector2 c = contentRect.center; float R = contentRect.width * 0.5f; const int N = 72;
        // the dark ring: nothing at 22%, strong from 75% on
        float[] at = { 0.22f, 0.45f, 0.75f, 1f }, dark = { 0f, 0.38f, 0.78f, 0.85f };
        var ring = m.Allocate((N + 1) * 4, N * 3 * 6);
        for (int i = 0; i <= N; i++)
            for (int k = 0; k < 4; k++) { float a = i * Mathf.PI * 2f / N; ring.SetNextVertex(V(c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * R * at[k], new Color(0.02f, 0.04f, 0.08f, dark[k]))); }
        for (int i = 0; i < N; i++)
            for (int k = 0; k < 3; k++)
            {
                int q = i * 4 + k;
                foreach (int x in new[] { q, q + 1, q + 5, q, q + 5, q + 4 }) ring.SetNextIndex((ushort)x);
            }
        var rays = m.Allocate(Rays * 4, Rays * 6); var gold = new Color(1f, 0.85f, 0.29f, 0.34f); var gone = gold; gone.a = 0f;
        for (int i = 0; i < Rays; i++)
        {
            float a = i * Mathf.PI * 2f / Rays, b = a + Mathf.PI * 0.9f / Rays;
            Vector2 A = new(Mathf.Cos(a), Mathf.Sin(a)), B = new(Mathf.Cos(b), Mathf.Sin(b));
            rays.SetNextVertex(V(c + A * R * 0.10f, gone)); rays.SetNextVertex(V(c + A * R * 0.78f, gone)); rays.SetNextVertex(V(c + B * R * 0.78f, gone)); rays.SetNextVertex(V(c + (A + B) * 0.5f * R * 0.24f, gold));
            foreach (int x in new[] { 0, 1, 3, 1, 2, 3 }) rays.SetNextIndex((ushort)(i * 4 + x));
        }
    }
    private static Vertex V(Vector2 p, Color c) => new() { position = new Vector3(p.x, p.y, Vertex.nearZ), tint = c };
}

/// <summary>A sign with light bulbs round the edge that run round and round.</summary>
public class BulbSign : VisualElement
{
    private int _n;
    public BulbSign()
    {
        pickingMode = PickingMode.Ignore;
        generateVisualContent += Paint;
        schedule.Execute(() => { _n++; MarkDirtyRepaint(); }).Every(110);
    }

    private void Paint(MeshGenerationContext m)
    {
        var p = m.painter2D; float w = layout.width - 12f, h = layout.height - 12f; const float inset = 11f;

        float W = w - inset * 2f, H = h - inset * 2f, all = 2f * (W + H); int n = Mathf.RoundToInt(all / 26f / 3f) * 3;
        for (int i = 0; i < n; i++)
        {
            float d = all * i / n;
            Vector2 at = d < W ? new(d, 0f) : d < W + H ? new(W, d - W) : d < 2f * W + H ? new(2f * W + H - d, H) : new(0f, all - d);
            at += new Vector2(inset + 6f, inset + 6f);
            bool on = (i + 3 * 1000 - _n) % 3 != 0;
            p.fillColor = on ? new Color(1f, 0.93f, 0.62f) : new Color(0.62f, 0.32f, 0.12f);
            p.BeginPath(); p.Arc(at, on ? 6f : 4.5f, 0f, 360f); p.Fill();
        }
    }
}
