using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.UIElements;

/// <summary>The awards show between the title menu and the loading screen (2026-12-26, docs/superpowers/specs/2026-12-26-podium-show-design.md): the last play
/// session's five best on a podium, fifth first. Nobody on staff = a rat with popcorn. Click = next, Esc = straight to the game. The stage hangs far below the
/// title set, whose cameras, lights and screen are off from here on: the next thing is the loading screen.</summary>
public class PodiumShow : MonoBehaviour
{
    private const string Pref = "Podium.Show", JokesPref = "Podium.Jokes";
    private const float Intro = 3.6f, Person = 6.2f, Winner = 17.5f, Outro = 4.5f, PartyAt = 6.0f, Lens = 34f, WideLens = 46f, RatTime = 10f;
    private static readonly Vector3 FarAway = new(0f, -2000f, 0f);

    public static bool On { get => PlayerPrefs.GetInt(Pref, 1) == 1; set => PlayerPrefs.SetInt(Pref, value ? 1 : 0); }
    public static string SettingText => On ? "AWARDS SHOW: ON" : "AWARDS SHOW: OFF";
    /// <summary>For pictures: the show stands still.</summary>
    public static bool Hold;
    public static PodiumShow Current { get; private set; }

    private PodiumStage _stage;
    private PodiumCast _cast;
    private List<PodiumPlace> _places;          // fifth first
    private readonly List<PodiumActor> _actors = new();     // same order
    private Action _done;
    private VisualElement _black;
    private PodiumScreen _screen;
    private int _beat = -2;                     // -2 getting ready, -1 the sweep, then one per person, then the end
    private float _t, _in;
    private bool _ending, _lifted, _wide, _told, _boom;
    private Vector3 _at, _look, _vAt, _vLook;
    private AudioSource _sfx;
    private PodiumSound _sound;
    private bool _jump, _rolled, _danced, _horned, _tooted;
    private readonly List<AudioClip> _clips = new();
    private AudioClip _whoosh, _hit, _cheer, _boo, _fanfare, _crunch, _scurry, _groove;
    private float _chew;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { Hold = false; Current = null; }

    public int Beat => _beat;
    private bool Rat => _places.Count == 0;
    private int Beats => Rat ? 1 : _places.Count;

    /// <summary>Starts it over <paramref name="menu"/>, which has already faded to black. False = there is nothing to show it with, carry on.</summary>
    public static bool Play(UIDocument menu, List<PodiumPerson> crew, Action done)
    {
        if (Current != null) return false;
        var prefab = Resources.Load<GameObject>(PodiumStage.Path); var cast = Resources.Load<PodiumCast>(PodiumCast.Path);
        if (prefab == null || cast == null || menu == null) { Debug.LogWarning("[Podium] Resources/Podium is not complete: run Tools > Podium > Build Stage."); return false; }
        var go = new GameObject("PodiumShow");
        go.SetActive(false);        // settings first, then on
        var doc = go.AddComponent<UIDocument>();
        doc.panelSettings = menu.panelSettings; doc.sortingOrder = menu.sortingOrder + 1000;
        var show = go.AddComponent<PodiumShow>();
        Current = show;
        show._done = done; show._cast = cast;
        var used = new HashSet<int>(PlayerPrefs.GetString(JokesPref, "").Split(',').Select(s => int.TryParse(s, out int n) ? n : -1).Where(n => n >= 0));
        show._places = PodiumRules.Build(crew ?? new(), new System.Random(), used);
        PlayerPrefs.SetString(JokesPref, string.Join(",", used));
        go.SetActive(true);
        var root = doc.rootVisualElement;
        root.style.position = Position.Absolute;
        root.style.left = root.style.top = root.style.right = root.style.bottom = 0f;
        show._screen = new PodiumScreen(root);
        show._black = new VisualElement { pickingMode = PickingMode.Ignore, style = { position = Position.Absolute, left = 0f, top = 0f, right = 0f, bottom = 0f, backgroundColor = Color.black } };
        root.Add(show._black);
        show.StartCoroutine(show.GetReady(menu, prefab));
        return true;
    }

    private IEnumerator GetReady(UIDocument menu, GameObject prefab)
    {
        yield return null;
        foreach (var c in FindObjectsByType<Camera>(FindObjectsInactive.Exclude)) c.enabled = false;
        foreach (var l in FindObjectsByType<Light>(FindObjectsInactive.Exclude)) l.enabled = false;
        foreach (var a in FindObjectsByType<AudioListener>(FindObjectsInactive.Exclude)) a.enabled = false;
        menu.rootVisualElement.style.display = DisplayStyle.None;
        _stage = Instantiate(prefab, FarAway, Quaternion.identity, transform).GetComponent<PodiumStage>();
        _stage.forklift.SetActive(false); _stage.rat.SetActive(Rat);
        RenderPipelineManager.beginContextRendering += Air;
        yield return null;
        foreach (var p in _places)
        {
            GameObject body = null;
            try { body = _cast.Build(p.who.rec); } catch (Exception e) { Debug.LogException(e); }
            if (body == null) body = new GameObject(p.who.rec.employeeName);      // an empty step is better than no show
            _actors.Add(PodiumActor.Put(body, p.who.rec, _stage.stands[p.place - 1]));
            FootContactShadow.Attach(body, _stage.stands[p.place - 1]);
            yield return null;
        }
        _sfx = gameObject.AddComponent<AudioSource>(); _sfx.spatialBlend = 0f; _sfx.playOnAwake = false;
        AudioClip Keep(AudioClip c) { _clips.Add(c); return c; }
        _whoosh = Keep(StartupCinematicAudio.CreateWhooshHit(false)); _crunch = Keep(StartupCinematicAudio.CreatePopcornCrunch());
        yield return null;
        if (!Rat)
        {
            _hit = Keep(StartupCinematicAudio.CreateWhooshHit(true)); _fanfare = Keep(StartupCinematicAudio.CreateMvpFanfare()); yield return null;
            _cheer = Keep(StartupCinematicAudio.CreateCrowdCheer(4.5f)); _boo = Keep(StartupCinematicAudio.CreateBoo()); yield return null;
            _scurry = Keep(StartupCinematicAudio.CreateRatScurry()); _groove = Keep(StartupCinematicAudio.CreateDiscoLoop());
        }
        _sound = PodiumSound.On(gameObject, !Rat, _groove);
        if (!Rat) _stage.disco.WarmUp(true);
        for (int i = 0; i < 4; i++) yield return null;      // shaders and skinning settle behind the black
        if (!Rat) _stage.disco.WarmUp(false);
        Begin(Rat ? 0 : -1);
        Pose(out _at, out _look);
        if (Rat) _at += new Vector3(-1.6f, 0.9f, -2.2f);
    }

    private void OnDestroy()
    {
        RenderPipelineManager.beginContextRendering -= Air;
        foreach (var c in _clips) if (c != null) Destroy(c);
        if (Current == this) Current = null;
    }

    /// <summary>The title's own sky keeps writing its colours: ours go last, right before drawing.</summary>
    private void Air(ScriptableRenderContext _, List<Camera> __)
    {
        if (_stage == null) return;
        RenderSettings.ambientMode = AmbientMode.Trilight;
        float room = _stage.disco.Room;
        RenderSettings.ambientSkyColor = _stage.sky * room; RenderSettings.ambientEquatorColor = _stage.equator * room; RenderSettings.ambientGroundColor = _stage.ground * room;
        RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Linear; RenderSettings.fogColor = _stage.haze * room;
        RenderSettings.fogStartDistance = _stage.hazeFrom; RenderSettings.fogEndDistance = _stage.hazeTo;
    }

    // ── the running order ──

    private void Begin(int beat)
    {
        _beat = beat; _t = 0f; _wide = _told = _lifted = _boom = _rolled = _danced = _horned = _tooted = false; _jump = true;
        _screen.HidePanel();
        if (beat >= Beats) { End(); return; }
        if (Rat) { _screen.Title("TONIGHT'S PODIUM", "Nobody on staff"); return; }
        if (beat < 0) { _screen.Title("THE PODIUM", "Best of your last play session"); _sound.Open(); return; }
        _screen.HideTitle();
        Sound(_whoosh, 0.35f);
        _sound.Person(_places[beat].place);
        var star = _actors[beat];
        int boos = 0;
        for (int i = 0; i < _actors.Count; i++)
        {
            if (i == beat) continue;
            float after = UnityEngine.Random.Range(1.1f, 1.8f);
            if (PodiumRules.Boos(_actors[i].Who.employeeGuid, star.Who)) { boos++; _actors[i].Boo(star.transform.position, after, (i + beat) % 2 == 0); }
            else _actors[i].Clap(star.transform.position, after, (i + beat) % 2 == 1);
        }
        bool booed = boos * 2 > _actors.Count - 1;
        star.Shine(booed, 0.9f, beat + _places[beat].who.rec.employeeName.Length);
        _booed = boos > 0; _cheered = boos < _actors.Count - 1 || _actors.Count == 1; _sounded = false;
    }
    private bool _booed, _cheered, _sounded;

    private bool IsWinner => !Rat && _beat == Beats - 1;
    private float Length => Rat ? RatTime : _beat < 0 ? Intro : IsWinner ? Winner + Outro : Person;

    private void Update()
    {
        if (_beat < -1 || _stage == null) return;
        float dt = Hold ? 0f : Mathf.Min(Time.unscaledDeltaTime, 0.05f);
        _t += dt; _in += dt;
        _black.style.opacity = _ending ? Mathf.MoveTowards(_black.resolvedStyle.opacity, 1f, dt / 0.55f) : 1f - Mathf.Clamp01(_in / 0.7f);
        if (!_ending) Listen(); else if (_black.resolvedStyle.opacity >= 0.999f) { Finish(); return; }
        if (!_ending && _t >= Length) Begin(_beat + 1);

        if (Rat) TickRat(dt);
        else if (_beat >= 0 && _beat < Beats) TickPerson();
        float party = IsWinner || (!Rat && _beat >= Beats) ? _t - PartyAt : -1f;
        _stage.disco.Tick(dt, party, _beat >= 0);
        float fade = _ending ? 1f - _black.resolvedStyle.opacity : 1f;
        if (!Rat && !Hold) _sound.Tick(dt, PodiumSound.ShowTime(_beat < 0 ? 0 : _places[Mathf.Min(_beat, Beats - 1)].place, Intro, Person) + _t, _jump, fade);
        _jump = false;
        _sfx.volume = (_sound.Talking ? 0.35f : 1f) * fade;
        Pose(out var at, out var look);
        float smooth = _beat < 0 ? 0.5f : 0.42f;
        _at = Vector3.SmoothDamp(_at, at, ref _vAt, smooth, 100f, Mathf.Max(dt, 1e-5f)); _look = Vector3.SmoothDamp(_look, look, ref _vLook, smooth, 100f, Mathf.Max(dt, 1e-5f));
        var cam = _stage.cam.transform;
        cam.localPosition = _at;
        cam.localRotation = Quaternion.LookRotation(_look - _at);
        _stage.cam.fieldOfView = Mathf.Lerp(_stage.cam.fieldOfView, _wide ? WideLens : Lens, 1f - Mathf.Exp(-3.5f * dt));
        _stage.disco.Face(_stage.cam);
        var target = Rat ? _stage.rat.transform.position : _beat >= 0 ? _actors[Mathf.Min(_beat, Beats - 1)].transform.position + Vector3.up : _stage.stands[0].position + Vector3.up;
        _stage.spot.transform.rotation = Quaternion.Slerp(_stage.spot.transform.rotation, Quaternion.LookRotation(target - _stage.spot.transform.position), 1f - Mathf.Exp(-5f * dt));
    }

    private void Listen()
    {
        if (_in < 0.4f) return;
        var k = Keyboard.current; var m = Mouse.current; var g = Gamepad.current;
        if ((k != null && k.escapeKey.wasPressedThisFrame) || (g != null && g.startButton.wasPressedThisFrame)) { End(); return; }
        if ((m != null && m.leftButton.wasPressedThisFrame) || (k != null && (k.spaceKey.wasPressedThisFrame || k.enterKey.wasPressedThisFrame)) || (g != null && g.buttonSouth.wasPressedThisFrame)) Next();
    }

    public void Next() { if (_beat >= -1 && !_ending) Begin(_beat + 1); }
    public void End() { if (_ending) return; _ending = true; }

    private void Finish()
    {
        _beat = -2;
        _black.style.opacity = 1f;      // stays, under the loading screen, until the scene goes
        var done = _done; _done = null;
        done?.Invoke();
    }

    private void TickPerson()
    {
        var place = _places[_beat]; var actor = _actors[_beat];
        if (!_told && _t > 1.05f) { _told = true; _screen.ShowPanel(place); }
        if (!_sounded && _t > 1.4f) { _sounded = true; if (_cheered) Sound(_cheer, IsWinner ? 0.8f : 0.45f); if (_booed) Sound(_boo, 0.5f); }
        if (IsWinner)
        {
            if (!_lifted && _t > 2.6f) { _lifted = true; actor.Lift(_stage.forklift.transform); Sound(_fanfare, 0.5f); _sound.Lift(); }
            if (!_rolled && _t > PartyAt + PodiumDisco.Blackout - 2.35f) { _rolled = true; _sound.Roll(); }
            if (!_wide && _t > PartyAt) { _wide = true; _screen.HidePanel(); }                 // lights out, the camera backs away
            if (!_boom && _t > PartyAt + PodiumDisco.Blackout)                                // and on, far too bright
            {
                _boom = true;
                _stage.confetti.Play(); Sound(_hit, 0.8f); Sound(_cheer, 0.8f); _sound.Finale();
                for (int i = 0; i < _actors.Count; i++) _actors[i].Dance(_beat - i, 0.25f + 0.18f * (_beat - i));
            }
            float party = _t - PartyAt;
            if (!_danced && party > PodiumDisco.Blackout + 2.9f) { _danced = true; _sound.Dance(); }     // on the fanfare's last chord
            if (!_horned && party > 5.2f && !_sound.Talking) { _horned = true; _sound.LongHorn(); }
            if (!_tooted && party > 10.2f) { _tooted = true; _sound.Toot(3); }
            float rats = _t - PartyAt - 2.2f;
            if (rats > 0f && Mathf.Floor(rats / 1.3f) != Mathf.Floor((rats - Mathf.Min(Time.unscaledDeltaTime, 0.05f)) / 1.3f)) Sound(_scurry, 0.5f);
            if (_t > Winner) _screen.Title("NOW GET BACK TO WORK", "", true);
        }
        _screen.Follow(_stage.cam, actor.Head, _wide);
    }

    private void TickRat(float dt)
    {
        if (!_told && _t > 1.2f) { _told = true; _screen.ShowRat(PodiumLines.Rat[UnityEngine.Random.Range(0, PodiumLines.Rat.Length)]); }
        _screen.Follow(_stage.cam, _stage.ratHead.position + Vector3.up * 0.25f, false, 320f);
        float before = _chew;
        _chew += dt;
        // nose in the bucket, up again, chew
        if (Mathf.Floor(before / 2.1f + 0.5f) != Mathf.Floor(_chew / 2.1f + 0.5f)) { _stage.crumbs.Play(); Sound(_crunch, 0.8f); }
        float c = Mathf.Repeat(_chew, 2.1f);
        if (c > 1.35f && Mathf.Floor(before / 0.24f) != Mathf.Floor(_chew / 0.24f)) Sound(_crunch, 0.35f);
    }

    private void LateUpdate()
    {
        if (_stage == null || !Rat) return;
        float c = Mathf.Repeat(_chew, 2.1f) / 2.1f;
        float dip = Mathf.Pow(Mathf.Clamp01(Mathf.Sin(c * Mathf.PI)), 3f) * 34f, munch = c > 0.62f || c < 0.12f ? Mathf.Sin(_chew * 26f) * 3.5f : 0f;
        _stage.ratHead.rotation = Quaternion.AngleAxis(dip - 12f + munch, _stage.rat.transform.right * -1f) * _stage.ratHead.rotation;
    }

    /// <summary>Where the camera wants to be now, in the stage's own space.</summary>
    private void Pose(out Vector3 at, out Vector3 look)
    {
        if (Rat)
        {
            var r = _stage.rat.transform.localPosition;
            look = r + new Vector3(0.55f, 0.42f, 0f);
            at = r + new Vector3(0.35f, 0.75f, Mathf.Lerp(-3.4f, -2.6f, Mathf.Clamp01(_t / 6f)));
            return;
        }
        if (_beat < 0)
        {
            float u = Mathf.Clamp01(_t / Intro); u = u * u * (3f - 2f * u);
            look = new Vector3(Mathf.Lerp(-1.2f, 0.8f, u), 1.75f, 0f);
            at = new Vector3(Mathf.Lerp(-5.5f, 3.2f, u), Mathf.Lerp(3.4f, 2.1f, u), Mathf.Lerp(-9.6f, -8.2f, u));
            return;
        }
        int i = Mathf.Min(_beat, Beats - 1);
        var s = _stage.stands[_places[i].place - 1].localPosition;
        if (_wide || _beat >= Beats) { float back = Mathf.Clamp01((_t - PartyAt) / 6f); look = new Vector3(0f, 2.55f, 0f); at = new Vector3(Mathf.Sin((_t - PartyAt) * 0.35f) * 0.7f, 1.6f, Mathf.Lerp(-7.0f, -8.4f, back)); return; }
        if (_lifted) { look = new Vector3(s.x + 0.5f, s.y + 1.42f, 0f); at = new Vector3(s.x + 0.2f, s.y + 1.2f, -5.3f); return; }    // the forklift has to fit in
        bool close = _t > 1.1f;
        const float aside = 0.62f;      // they stand left of the middle, the panel right of their head
        look = new Vector3(s.x + aside, s.y + (close ? 1.08f : 1.0f), 0f);
        at = new Vector3(s.x + aside * 0.4f, s.y + 1.3f, close ? -4.1f : -5.9f);
    }

    private void Sound(AudioClip c, float volume) { if (c != null && !Hold) _sfx.PlayOneShot(c, volume * PlayerPrefs.GetFloat("GameVolume", 1f)); }
}
