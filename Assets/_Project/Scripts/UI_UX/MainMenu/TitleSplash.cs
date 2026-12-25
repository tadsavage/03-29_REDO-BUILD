using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

/// <summary>
/// FORK IT! boot splash + title card (2026-12-06, Tad: "make it look amazing, pro, best wow factor").
///
/// Plays once per app session on top of the main menu, in three acts, all built in code (no UXML/USS, no textures on disk
/// except the studio logo and a few sounds under Resources/Splash):
///   1. STUDIO STING  - dark screen, drifting dust, the SAVAGE DEV logo scales in with a light glint, "PRESENTS" tracks in.
///   2. TITLE CARD    - hazard bands slam in, the chunky extruded "FORK IT!" letters drop one by one (squash, sparks, shake),
///                      the "!" lands with a boom, flash and light rays; subtitle tracks in; "PRESS ANY KEY TO CLOCK IN" pulses.
///   3. DOCK DOOR     - any key slams a steel dock door down over the screen, then it rolls up to reveal the main menu.
/// Any key skips: during the sting it jumps to the title card, during the letter drop it lands every letter at once.
///
/// Everything runs on unscaled time (the game can start with Time.timeScale 0). Started by <see cref="MainMenuManager"/>;
/// not shown when returning to the menu from a game (MainMenuManager.SkipIntro).
/// </summary>
public class TitleSplash : MonoBehaviour
{
    // ── Session gate ──────────────────────────────────────────────────────────
    private static bool s_shownThisSession;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { s_shownThisSession = false; DebugFreezeAt = -1f; DebugDoorAt = -1f; }   // Domain Reload is off: reset per Play session

    /// <summary>Debug (screenshots): when >= 0 the master clock is held at this time. <see cref="DebugDoorAt"/> does the same inside the door act.</summary>
    public static float DebugFreezeAt = -1f;
    public static float DebugDoorAt = -1f;
    /// <summary>Debug: starts the door act (as if a key was pressed on the title card).</summary>
    public static void DebugStartDoor() { if (s_live != null && s_live._phase == Phase.Title) s_live.EnterDoor(); }
    private static TitleSplash s_live;

    /// <summary>True until the splash has been shown once this session.</summary>
    public static bool ShouldRun => !s_shownThisSession;

    /// <summary>Builds and plays the splash over <paramref name="menuDoc"/>'s panel.</summary>
    /// <param name="onTitleImpact">Called once when the "!" lands (start the menu music here).</param>
    /// <param name="onFinished">Called when the dock door has rolled up and the splash is gone.</param>
    public static TitleSplash Show(UIDocument menuDoc, StyleFontDefinition font, Action onTitleImpact, Action onFinished)
        => Show(menuDoc, font, null, onTitleImpact, onFinished);

    /// <summary>Builds and plays the startup lineup/rat cinematic, then the marquee title card and dock door.</summary>
    public static TitleSplash Show(UIDocument menuDoc, StyleFontDefinition font, LastSessionLineupData lineupData, Action onTitleImpact, Action onFinished)
    {
        s_shownThisSession = true;
        var go = new GameObject("TitleSplash");
        go.SetActive(false);                                   // configure the UIDocument BEFORE it enables (see CLAUDE.md UI rules)
        var doc = go.AddComponent<UIDocument>();
        doc.panelSettings = menuDoc != null ? menuDoc.panelSettings : null;
        doc.sortingOrder = (menuDoc != null ? menuDoc.sortingOrder : 0) + 1000;
        var splash = go.AddComponent<TitleSplash>();
        splash._font = font;
        splash._lineupData = lineupData;
        splash._onTitleImpact = onTitleImpact;
        splash._onFinished = onFinished;
        go.SetActive(true);
        return splash;
    }

    /// <summary>Debug helper: allows replaying the splash + lineup cinematic on the next TitleMenu load.</summary>
    public static void ResetSessionGate()
    {
        s_shownThisSession = false;
    }

    // ── Palette (FORK_IT color pallete.png, "Dark Mode Tech") ────────────────
    private static readonly Color Asphalt      = Hex(0x1E222A);
    private static readonly Color DeepAsphalt  = Hex(0x0B0D11);
    private static readonly Color SafetySteel  = Hex(0x2D323F);
    private static readonly Color OffWhite     = Hex(0xF5F6F9);
    private static readonly Color ForkYellow   = Hex(0xF2B705);
    private static readonly Color PopOrange    = Hex(0xFF7F11);
    private static readonly Color OrangeLight  = Hex(0xFF9C42);
    private static readonly Color ExtrudeNear  = Hex(0xB04A00);
    private static readonly Color ExtrudeFar   = Hex(0x4A1C00);
    private static readonly Color Warm         = Hex(0xFFC27A);

    private static Color Hex(int rgb, float a = 1f) =>
        new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, a);
    private static Color A(Color c, float a) { c.a = a; return c; }

    // ── Timeline (seconds of unscaled time) ──────────────────────────────────
    private const float StingLogoIn    = 0.45f;
    private const float StingGlint     = 1.35f;
    private const float StingPresents  = 1.55f;
    private const float StingOut       = 3.25f;
    private const float TitleStart     = 3.85f;   // title card begins (sting fully gone)
    private const float BandsIn        = 0.05f;   // relative to TitleStart
    private const float FirstLetter    = 0.45f;
    private const float LetterStagger  = 0.095f;
    private const float FallTime       = 0.30f;
    private const float FallHeight     = 1150f;
    private const float SubtitleDelay  = 0.55f;   // after the final impact
    private const float PromptDelay    = 1.35f;
    private const float DoorFall       = 0.30f;
    private const float DoorHold       = 0.45f;
    private const float DoorRise       = 1.05f;

    private const string TitleText = "FORK IT!";
    private const float GrainAlpha = 0.014f;

    // ── State ─────────────────────────────────────────────────────────────────
    private enum Phase { Lineup, Sting, Title, Door, Done }
    private Phase _phase = Phase.Sting;
    private float _t;                 // master clock
    private float _doorT;             // clock inside the door act
    private float _trauma, _flash, _glowBurst;
    private bool _finalImpactDone, _doorSlammed, _doorOpenSfx;
    private float _finalImpactTime = -1f;

    private StyleFontDefinition _font;
    private LastSessionLineupData _lineupData;
    private StartupLineupCinematic _lineup;
    private Action _onTitleImpact, _onFinished;
    private AudioSource _sfx, _bed;
    private AudioClip _boom, _doorClose, _doorOpen, _letterHit, _chime;
    private bool _chimePlayed;

    private readonly List<Texture2D> _ownedTextures = new();
    private Texture2D _dotTex, _glowTex, _vignetteTex, _raysTex, _stripeTex, _grainTex, _ribTex, _bandTex;

    // ── Visual tree ───────────────────────────────────────────────────────────
    private VisualElement _root, _shake, _bg, _stingLayer, _titleLayer, _fxLayer, _door, _flashEl, _grain, _vignette;
    private VisualElement _logo, _logoGlint, _logoGlow, _presents;
    private VisualElement _titleGlow, _rays, _bandTop, _bandBottom, _bandTopStripes, _bandBottomStripes, _titleSweep;
    private VisualElement _ruleLeft, _ruleRight;
    private Label _presentsLabel, _subtitle, _prompt, _footerLeft, _footerRight;
    private VisualElement _doorLight;

    private class Letter
    {
        public VisualElement Box;
        public float Start;        // fall start (relative to TitleStart)
        public float RestRot;
        public float Side;         // +1 / -1 for the wobble
        public bool Landed;
        public bool IsSpace;
    }
    private readonly List<Letter> _letters = new();

    private class Particle
    {
        public VisualElement El;
        public Vector2 Pos, Vel;
        public float Life, Age, Size, Gravity, Drag, Grow;
        public Color Col;
        public bool Alive;
    }
    private readonly List<Particle> _sparks = new();
    private readonly List<Particle> _motes = new();
    private readonly List<Particle> _bokeh = new();

    // ─────────────────────────────────────────────────────────────────────────
    // Build
    // ─────────────────────────────────────────────────────────────────────────

    private void OnEnable()
    {
        var doc = GetComponent<UIDocument>();
        if (doc == null || doc.rootVisualElement == null) { Finish(); return; }

        LoadAssets();
        MakeTextures();
        Build(doc.rootVisualElement);

        if (_lineupData != null)
        {
            _stingLayer.style.display = DisplayStyle.None;
            _titleLayer.style.display = DisplayStyle.None;
            _lineup = new StartupLineupCinematic(_root, _font, _lineupData, _sfx, _bed);
            _phase = Phase.Lineup;
        }
    }

    private void OnDestroy()
    {
        _lineup?.Dispose();
        _lineup = null;
        foreach (var t in _ownedTextures) if (t != null) Destroy(t);
        _ownedTextures.Clear();
    }

    private void LoadAssets()
    {
        _boom      = Resources.Load<AudioClip>("Splash/SplashBoom");
        _doorClose = Resources.Load<AudioClip>("Splash/SplashDoorClose");
        _doorOpen  = Resources.Load<AudioClip>("Splash/SplashDoorOpen");
        _letterHit = Resources.Load<AudioClip>("Splash/SplashLetter");
        _chime     = Resources.Load<AudioClip>("Splash/SplashChime");
        _sfx = gameObject.AddComponent<AudioSource>();
        _sfx.playOnAwake = false;
        _sfx.spatialBlend = 0f;
        _sfx.ignoreListenerPause = true;

        _bed = gameObject.AddComponent<AudioSource>();
        _bed.playOnAwake = false;
        _bed.spatialBlend = 0f;
        _bed.ignoreListenerPause = true;

        // Lilita One (the game's title font), shipped under Resources so it loads in a build.
        var font = Resources.Load<Font>("Splash/SplashFont");
        if (font != null) _font = new StyleFontDefinition(FontDefinition.FromFont(font));
    }

    private void Play(AudioClip clip, float vol, float pitch = 1f)
    {
        if (clip == null || _sfx == null) return;
        _sfx.pitch = pitch;
        _sfx.PlayOneShot(clip, vol);
    }

    private void Build(VisualElement docRoot)
    {
        _root = new VisualElement { name = "title-splash", pickingMode = PickingMode.Position };
        Fill(_root);
        _root.style.backgroundColor = Color.black;
        _root.style.overflow = Overflow.Hidden;
        docRoot.Add(_root);

        _shake = new VisualElement { pickingMode = PickingMode.Ignore };
        Fill(_shake);
        _shake.style.left = -40; _shake.style.right = -40; _shake.style.top = -40; _shake.style.bottom = -40;   // room to shake
        _root.Add(_shake);

        // Background: deep asphalt with a warm out-of-focus glow and drifting bokeh (warehouse lights, out of focus).
        _bg = new VisualElement { pickingMode = PickingMode.Ignore };
        Fill(_bg);
        _bg.style.backgroundColor = DeepAsphalt;
        _bg.style.opacity = 0f;
        _shake.Add(_bg);
        var bgGlow = Img(_glowTex, A(SafetySteel, 0.95f));
        Centered(bgGlow, 2600, 1700);
        _bg.Add(bgGlow);

        for (int i = 0; i < 18; i++)
        {
            var p = new Particle { Size = UnityEngine.Random.Range(70f, 280f) };
            p.Col = UnityEngine.Random.value < 0.6f ? A(Warm, UnityEngine.Random.Range(0.035f, 0.11f)) : A(OffWhite, UnityEngine.Random.Range(0.025f, 0.07f));
            p.Pos = new Vector2(UnityEngine.Random.Range(0f, 2000f), UnityEngine.Random.Range(0f, 1160f));
            p.Vel = new Vector2(UnityEngine.Random.Range(-9f, 9f), UnityEngine.Random.Range(-6f, 3f));
            p.El = Img(_dotTex, p.Col);
            p.El.style.position = Position.Absolute;
            p.El.style.width = p.Size; p.El.style.height = p.Size;
            p.Alive = true;
            _bg.Add(p.El);
            _bokeh.Add(p);
        }

        // Dust motes (both acts): tiny soft dots rising slowly.
        var moteLayer = new VisualElement { pickingMode = PickingMode.Ignore };
        Fill(moteLayer);
        _shake.Add(moteLayer);
        for (int i = 0; i < 70; i++)
        {
            var p = new Particle { Size = UnityEngine.Random.Range(2f, 7f) };
            p.Col = A(OffWhite, UnityEngine.Random.Range(0.08f, 0.32f));
            p.Pos = new Vector2(UnityEngine.Random.Range(0f, 2000f), UnityEngine.Random.Range(0f, 1160f));
            p.Vel = new Vector2(UnityEngine.Random.Range(-6f, 6f), UnityEngine.Random.Range(-22f, -6f));
            p.Age = UnityEngine.Random.Range(0f, 10f);
            p.El = Img(_dotTex, p.Col);
            p.El.style.position = Position.Absolute;
            p.El.style.width = p.Size; p.El.style.height = p.Size;
            p.Alive = true;
            moteLayer.Add(p.El);
            _motes.Add(p);
        }

        BuildSting();
        BuildTitle();

        _fxLayer = new VisualElement { pickingMode = PickingMode.Ignore };
        Fill(_fxLayer);
        _shake.Add(_fxLayer);
        for (int i = 0; i < 140; i++)
        {
            var p = new Particle { El = Img(_dotTex, Color.white) };
            p.El.style.position = Position.Absolute;
            p.El.style.display = DisplayStyle.None;
            _fxLayer.Add(p.El);
            _sparks.Add(p);
        }

        BuildDoor();

        _vignette = Img(_vignetteTex, Color.white);
        Fill(_vignette);
        _root.Add(_vignette);

        _grain = new VisualElement { pickingMode = PickingMode.Ignore };
        Fill(_grain);
        _grain.style.backgroundImage = new StyleBackground(_grainTex);
        _grain.style.backgroundRepeat = new BackgroundRepeat(Repeat.Repeat, Repeat.Repeat);
        _grain.style.backgroundSize = new BackgroundSize(new Length(256), new Length(256));
        _grain.style.opacity = GrainAlpha;
        _root.Add(_grain);

        _flashEl = new VisualElement { pickingMode = PickingMode.Ignore };
        Fill(_flashEl);
        _flashEl.style.backgroundColor = Color.white;
        _flashEl.style.opacity = 0f;
        _root.Add(_flashEl);
    }

    private void BuildSting()
    {
        _stingLayer = new VisualElement { pickingMode = PickingMode.Ignore };
        Fill(_stingLayer);
        _stingLayer.style.alignItems = Align.Center;
        _stingLayer.style.justifyContent = Justify.Center;
        _shake.Add(_stingLayer);

        _logoGlow = Img(_glowTex, A(Hex(0x9FC3E6), 0f));
        Centered(_logoGlow, 1300, 1300);
        _stingLayer.Add(_logoGlow);

        var logoTex = Resources.Load<Texture2D>("Splash/SavageDevLogo");
        float lw = 470f, lh = logoTex != null ? lw * logoTex.height / Mathf.Max(1, logoTex.width) : 460f;

        _logo = new VisualElement { pickingMode = PickingMode.Ignore };
        _logo.style.width = lw; _logo.style.height = lh;
        _logo.style.opacity = 0f;
        if (logoTex != null)
        {
            _logo.style.backgroundImage = new StyleBackground(logoTex);
            _logo.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);
        }
        _stingLayer.Add(_logo);

        // The glint runs inside the logo's own rounded card (the PNG has a transparent margin round it), so it never shows on the background.
        var glintClip = new VisualElement { pickingMode = PickingMode.Ignore };
        glintClip.style.position = Position.Absolute;
        glintClip.style.left = lw * 0.06f; glintClip.style.right = lw * 0.05f;
        glintClip.style.top = lh * 0.05f; glintClip.style.bottom = lh * 0.04f;
        glintClip.style.overflow = Overflow.Hidden;
        float rad = lw * 0.09f;
        glintClip.style.borderTopLeftRadius = rad; glintClip.style.borderTopRightRadius = rad;
        glintClip.style.borderBottomLeftRadius = rad; glintClip.style.borderBottomRightRadius = rad;
        _logo.Add(glintClip);
        _logoGlint = Img(_bandTex, A(Color.white, 0.42f));
        _logoGlint.style.position = Position.Absolute;
        _logoGlint.style.width = 130; _logoGlint.style.height = lh * 1.8f;
        _logoGlint.style.top = -lh * 0.4f;
        _logoGlint.style.rotate = new Rotate(new Angle(22f));
        glintClip.Add(_logoGlint);

        _presents = new VisualElement { pickingMode = PickingMode.Ignore };
        _presents.style.marginTop = 46;
        _presents.style.flexDirection = FlexDirection.Row;
        _presents.style.alignItems = Align.Center;
        _stingLayer.Add(_presents);
        _presentsLabel = MakeLabel("PRESENTS", 26, A(OffWhite, 0.8f));
        _presents.Add(_presentsLabel);
    }

    private void BuildTitle()
    {
        _titleLayer = new VisualElement { pickingMode = PickingMode.Ignore };
        Fill(_titleLayer);
        _titleLayer.style.alignItems = Align.Center;
        _titleLayer.style.justifyContent = Justify.Center;
        _titleLayer.style.display = DisplayStyle.None;
        _shake.Add(_titleLayer);

        _rays = Img(_raysTex, A(Warm, 0f));
        Centered(_rays, 2300, 2300);
        _rays.style.top = new Length(50, LengthUnit.Percent);
        _rays.style.marginTop = -1150 - 60;
        _titleLayer.Add(_rays);

        _titleGlow = Img(_glowTex, A(PopOrange, 0f));
        Centered(_titleGlow, 1700, 950);
        _titleGlow.style.marginTop = -475 - 60;
        _titleLayer.Add(_titleGlow);

        // Hazard bands top and bottom: stripes scroll inside a clipped bar.
        _bandTop = MakeBand(out _bandTopStripes);
        _bandTop.style.top = 120;
        _titleLayer.Add(_bandTop);
        _bandBottom = MakeBand(out _bandBottomStripes);
        _bandBottom.style.bottom = 120;
        _titleLayer.Add(_bandBottom);

        // The title word.
        var titleBlock = new VisualElement { pickingMode = PickingMode.Ignore };
        titleBlock.style.alignItems = Align.Center;
        titleBlock.style.marginTop = -40;
        _titleLayer.Add(titleBlock);

        var row = new VisualElement { pickingMode = PickingMode.Ignore };
        row.style.flexDirection = FlexDirection.Row;
        row.style.alignItems = Align.FlexEnd;
        row.style.overflow = Overflow.Visible;
        titleBlock.Add(row);

        float[] rest = { -4f, 2.5f, -2f, 3.5f, 0f, -3f, 2f, 7f };
        int idx = 0;
        for (int i = 0; i < TitleText.Length; i++)
        {
            char c = TitleText[i];
            var L = new Letter { RestRot = rest[i % rest.Length], Side = (i % 2 == 0) ? 1f : -1f };
            if (c == ' ')
            {
                L.IsSpace = true;
                L.Box = new VisualElement { pickingMode = PickingMode.Ignore };
                L.Box.style.width = 70;
                row.Add(L.Box);
                _letters.Add(L);
                continue;
            }
            L.Start = FirstLetter + idx * LetterStagger + (c == '!' ? 0.22f : 0f);   // the bang waits a beat
            idx++;
            L.Box = BuildLetter(c.ToString());
            row.Add(L.Box);
            _letters.Add(L);
        }

        // Light sweep across the title (forklift headlight), clipped to the title area.
        var sweepClip = new VisualElement { pickingMode = PickingMode.Ignore };
        sweepClip.style.position = Position.Absolute;
        sweepClip.style.left = -60; sweepClip.style.right = -60; sweepClip.style.top = 10; sweepClip.style.bottom = 40;
        sweepClip.style.overflow = Overflow.Hidden;
        row.Add(sweepClip);
        _titleSweep = Img(_bandTex, A(Color.white, 0.16f));
        _titleSweep.style.position = Position.Absolute;
        _titleSweep.style.width = 220; _titleSweep.style.height = 520;
        _titleSweep.style.top = -80;
        _titleSweep.style.rotate = new Rotate(new Angle(18f));
        _titleSweep.style.left = -400;
        sweepClip.Add(_titleSweep);

        // Subtitle with yellow rules either side.
        var subRow = new VisualElement { pickingMode = PickingMode.Ignore };
        subRow.style.flexDirection = FlexDirection.Row;
        subRow.style.alignItems = Align.Center;
        subRow.style.marginTop = 6;
        titleBlock.Add(subRow);
        _ruleLeft = Rule(); subRow.Add(_ruleLeft);
        _subtitle = MakeLabel("WAREHOUSE  MANAGEMENT  SIMULATOR", 30, A(OffWhite, 0f));
        _subtitle.style.marginLeft = 26; _subtitle.style.marginRight = 26;
        subRow.Add(_subtitle);
        _ruleRight = Rule(); subRow.Add(_ruleRight);

        _prompt = MakeLabel("PRESS ANY KEY TO CLOCK IN", 30, A(ForkYellow, 0f));
        _prompt.style.position = Position.Absolute;
        _prompt.style.bottom = 210;
        _prompt.style.letterSpacing = 6;
        _prompt.style.textShadow = new TextShadow { offset = new Vector2(0, 0), blurRadius = 18, color = A(ForkYellow, 0.55f) };
        _titleLayer.Add(_prompt);

        _footerLeft = MakeLabel("© 2026 SAVAGE DEV", 18, A(OffWhite, 0f));
        _footerLeft.style.position = Position.Absolute;
        _footerLeft.style.left = 96; _footerLeft.style.bottom = 64;
        _footerLeft.style.letterSpacing = 3;
        _titleLayer.Add(_footerLeft);

        _footerRight = MakeLabel("v" + Application.version, 18, A(OffWhite, 0f));
        _footerRight.style.position = Position.Absolute;
        _footerRight.style.right = 96; _footerRight.style.bottom = 64;
        _footerRight.style.letterSpacing = 3;
        _titleLayer.Add(_footerRight);
    }

    /// <summary>One chunky letter: soft drop shadow, 9-step extrude, orange face with outline, lighter top half for a two-tone shine.</summary>
    private VisualElement BuildLetter(string ch)
    {
        const int size = 285;
        var box = new VisualElement { pickingMode = PickingMode.Ignore };
        box.style.transformOrigin = new TransformOrigin(new Length(50, LengthUnit.Percent), new Length(88, LengthUnit.Percent));
        box.style.marginLeft = -2; box.style.marginRight = -2;

        var shadow = LetterLabel(ch, size, A(Color.black, 0.5f));
        shadow.style.position = Position.Absolute;
        shadow.style.translate = new Translate(22, 30);
        box.Add(shadow);

        const int steps = 9;
        for (int k = steps; k >= 1; k--)
        {
            var ex = LetterLabel(ch, size, Color.Lerp(ExtrudeNear, ExtrudeFar, (k - 1) / (float)(steps - 1)));
            ex.style.position = Position.Absolute;
            ex.style.translate = new Translate(k * 1.7f, k * 2.1f);
            if (k == steps) { ex.style.unityTextOutlineWidth = 3; ex.style.unityTextOutlineColor = Hex(0x1A0A00); }
            box.Add(ex);
        }

        var face = LetterLabel(ch, size, PopOrange);
        face.style.unityTextOutlineWidth = 3;
        face.style.unityTextOutlineColor = Hex(0x2A1205);
        box.Add(face);   // in flow: gives the box its size

        var shineClip = new VisualElement { pickingMode = PickingMode.Ignore };
        shineClip.style.position = Position.Absolute;
        shineClip.style.left = 0; shineClip.style.right = 0; shineClip.style.top = 0;
        shineClip.style.height = new Length(43, LengthUnit.Percent);
        shineClip.style.overflow = Overflow.Hidden;
        box.Add(shineClip);
        var shine = LetterLabel(ch, size, OrangeLight);
        shine.style.unityTextOutlineWidth = 3;
        shine.style.unityTextOutlineColor = Hex(0x2A1205);
        shine.style.position = Position.Absolute;
        shine.style.left = 0; shine.style.top = 0;
        shineClip.Add(shine);

        box.style.opacity = 0f;
        return box;
    }

    private Label LetterLabel(string ch, int size, Color col)
    {
        var l = new Label(ch) { pickingMode = PickingMode.Ignore };
        l.style.fontSize = size;
        l.style.color = col;
        l.style.paddingLeft = 0; l.style.paddingRight = 0; l.style.paddingTop = 0; l.style.paddingBottom = 0;
        l.style.marginLeft = 0; l.style.marginRight = 0; l.style.marginTop = 0; l.style.marginBottom = 0;
        l.style.unityTextAlign = TextAnchor.MiddleCenter;
        if (_font.value.font != null || _font.value.fontAsset != null) l.style.unityFontDefinition = _font;
        return l;
    }

    private VisualElement MakeBand(out VisualElement stripes)
    {
        var band = new VisualElement { pickingMode = PickingMode.Ignore };
        band.style.position = Position.Absolute;
        band.style.left = 0; band.style.right = 0;
        band.style.height = 40;
        band.style.overflow = Overflow.Hidden;
        band.style.borderTopWidth = 3; band.style.borderBottomWidth = 3;
        band.style.borderTopColor = Hex(0x0A0B0E); band.style.borderBottomColor = Hex(0x0A0B0E);
        stripes = new VisualElement { pickingMode = PickingMode.Ignore };
        stripes.style.position = Position.Absolute;
        stripes.style.left = -128; stripes.style.right = -128; stripes.style.top = 0; stripes.style.bottom = 0;
        stripes.style.backgroundImage = new StyleBackground(_stripeTex);
        stripes.style.backgroundRepeat = new BackgroundRepeat(Repeat.Repeat, Repeat.Repeat);
        stripes.style.backgroundSize = new BackgroundSize(new Length(60), new Length(60));
        band.Add(stripes);
        var sheen = new VisualElement { pickingMode = PickingMode.Ignore };
        sheen.style.position = Position.Absolute;
        sheen.style.left = 0; sheen.style.right = 0; sheen.style.top = 0; sheen.style.height = 8;
        sheen.style.backgroundColor = A(Color.white, 0.12f);
        band.Add(sheen);
        return band;
    }

    private VisualElement Rule()
    {
        var r = new VisualElement { pickingMode = PickingMode.Ignore };
        r.style.height = 4;
        r.style.width = 0;
        r.style.backgroundColor = ForkYellow;
        r.style.borderTopLeftRadius = 2; r.style.borderTopRightRadius = 2;
        r.style.borderBottomLeftRadius = 2; r.style.borderBottomRightRadius = 2;
        return r;
    }

    /// <summary>A steel sectional dock door: ribbed panels, a row of lit windows, DOCK 01 stencil, hazard bottom rail.</summary>
    private void BuildDoor()
    {
        _door = new VisualElement { pickingMode = PickingMode.Ignore };
        _door.style.position = Position.Absolute;
        _door.style.left = 0; _door.style.right = 0; _door.style.top = 0;
        _door.style.height = new Length(100, LengthUnit.Percent);
        _door.style.backgroundColor = Hex(0x4A515E);
        _door.style.backgroundImage = new StyleBackground(_ribTex);
        _door.style.backgroundRepeat = new BackgroundRepeat(Repeat.Repeat, Repeat.Repeat);
        _door.style.backgroundSize = new BackgroundSize(new Length(256), new Length(150));
        _door.style.display = DisplayStyle.None;
        _shake.Add(_door);

        var windows = new VisualElement { pickingMode = PickingMode.Ignore };
        windows.style.position = Position.Absolute;
        windows.style.left = 0; windows.style.right = 0;
        windows.style.top = new Length(30, LengthUnit.Percent);
        windows.style.flexDirection = FlexDirection.Row;
        windows.style.justifyContent = Justify.Center;
        _door.Add(windows);
        for (int i = 0; i < 7; i++)
        {
            var w = new VisualElement { pickingMode = PickingMode.Ignore };
            w.style.width = 150; w.style.height = 52;
            w.style.marginLeft = 22; w.style.marginRight = 22;
            w.style.backgroundColor = Hex(0x15181E);
            w.style.borderTopWidth = 5; w.style.borderBottomWidth = 5; w.style.borderLeftWidth = 5; w.style.borderRightWidth = 5;
            var frame = Hex(0x2A2F38);
            w.style.borderTopColor = frame; w.style.borderBottomColor = frame; w.style.borderLeftColor = frame; w.style.borderRightColor = frame;
            w.style.borderTopLeftRadius = 6; w.style.borderTopRightRadius = 6; w.style.borderBottomLeftRadius = 6; w.style.borderBottomRightRadius = 6;
            var glow = Img(_glowTex, A(Warm, 0.55f));
            glow.style.position = Position.Absolute;
            glow.style.left = -10; glow.style.right = -10; glow.style.top = -6; glow.style.bottom = -26;
            w.Add(glow);
            windows.Add(w);
        }

        var stencilBox = new VisualElement { pickingMode = PickingMode.Ignore };
        stencilBox.style.position = Position.Absolute;
        stencilBox.style.left = 0; stencilBox.style.right = 0;
        stencilBox.style.top = new Length(48, LengthUnit.Percent);
        stencilBox.style.alignItems = Align.Center;
        _door.Add(stencilBox);
        var stencil = MakeLabel("DOCK 01", 150, A(ForkYellow, 0.9f));
        stencil.style.letterSpacing = 28;
        stencil.style.paddingLeft = 34; stencil.style.paddingRight = 22;
        stencil.style.borderTopWidth = 8; stencil.style.borderBottomWidth = 8; stencil.style.borderLeftWidth = 8; stencil.style.borderRightWidth = 8;
        var sc = A(ForkYellow, 0.9f);
        stencil.style.borderTopColor = sc; stencil.style.borderBottomColor = sc; stencil.style.borderLeftColor = sc; stencil.style.borderRightColor = sc;
        stencil.style.textShadow = new TextShadow { offset = new Vector2(4, 5), blurRadius = 0, color = A(Color.black, 0.45f) };
        stencilBox.Add(stencil);
        var stencilSub = MakeLabel("FORK IT!  LOGISTICS  -  CLEARANCE 14'", 26, A(OffWhite, 0.55f));
        stencilSub.style.marginTop = 18;
        stencilSub.style.letterSpacing = 8;
        stencilBox.Add(stencilSub);

        var rail = new VisualElement { pickingMode = PickingMode.Ignore };
        rail.style.position = Position.Absolute;
        rail.style.left = 0; rail.style.right = 0; rail.style.bottom = 54; rail.style.height = 56;
        rail.style.backgroundImage = new StyleBackground(_stripeTex);
        rail.style.backgroundRepeat = new BackgroundRepeat(Repeat.Repeat, Repeat.Repeat);
        rail.style.backgroundSize = new BackgroundSize(new Length(72), new Length(72));
        rail.style.borderTopWidth = 6; rail.style.borderTopColor = Hex(0x23272F);
        _door.Add(rail);
        var seal = new VisualElement { pickingMode = PickingMode.Ignore };
        seal.style.position = Position.Absolute;
        seal.style.left = 0; seal.style.right = 0; seal.style.bottom = 40; seal.style.height = 14;
        seal.style.backgroundColor = Hex(0x08090B);
        _door.Add(seal);

        var topShade = Img(_glowTex, A(Color.black, 0f));   // placeholder layer kept for symmetry; shading comes from the vignette
        topShade.style.display = DisplayStyle.None;
        _door.Add(topShade);

        // Warm light spilling under the door while it rolls up.
        _doorLight = Img(_glowTex, A(Warm, 0f));
        _doorLight.style.position = Position.Absolute;
        _doorLight.style.left = -200; _doorLight.style.right = -200;
        _doorLight.style.bottom = -260; _doorLight.style.height = 520;
        _door.Add(_doorLight);
    }

    // ─────────────────────────────────────────────────────────────────────────
    // Run
    // ─────────────────────────────────────────────────────────────────────────

    private void Update()
    {
        if (_root == null || _phase == Phase.Done) return;
        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
        _t += dt;
        s_live = this;
        if (DebugFreezeAt >= 0f) _t = DebugFreezeAt;

        HandleInput();

        switch (_phase)
        {
            case Phase.Lineup:
                _lineup?.Tick(dt);
                if (_lineup == null || _lineup.IsFinished)
                {
                    _lineup?.Dispose();
                    _lineup = null;
                    _t = TitleStart;
                    EnterTitle();
                }
                return;
            case Phase.Sting: UpdateSting(); if (_t >= TitleStart) EnterTitle(); break;
            case Phase.Title: UpdateTitle(); break;
            case Phase.Door:  UpdateTitle(); UpdateDoor(dt); break;
        }

        UpdateAmbient(dt);
        UpdateSparks(dt);
        UpdateShakeAndFlash(dt);
    }

    private bool AnyPress()
    {
        var kb = Keyboard.current;
        if (kb != null && kb.anyKey.wasPressedThisFrame) return true;
        var m = Mouse.current;
        if (m != null && (m.leftButton.wasPressedThisFrame || m.rightButton.wasPressedThisFrame)) return true;
        var gp = Gamepad.current;
        if (gp != null && (gp.buttonSouth.wasPressedThisFrame || gp.startButton.wasPressedThisFrame)) return true;
        return false;
    }

    private void HandleInput()
    {
        if (!AnyPress()) return;
        if (_phase == Phase.Lineup)
        {
            var kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame)
                _lineup?.SkipAll();
            else
                _lineup?.SkipStep();
            return;
        }
        if (_phase == Phase.Sting)
        {
            _t = TitleStart;                      // skip the sting
            EnterTitle();
            return;
        }
        if (_phase == Phase.Title)
        {
            float rel = _t - TitleStart;
            float lastLand = LastLetterLand();
            if (rel < lastLand)
            {
                // Land everything now: jump the clock to just after the bang.
                _t = TitleStart + lastLand + 0.001f;
                return;
            }
            if (rel > lastLand + 0.35f) EnterDoor();
        }
    }

    // ── Act 1: studio sting ──────────────────────────────────────────────────
    private void UpdateSting()
    {
        float t = _t;
        float inP = Mathf.Clamp01((t - StingLogoIn) / 0.75f);
        float outP = Mathf.Clamp01((t - StingOut) / 0.55f);

        float s = Mathf.LerpUnclamped(0.82f, 1f, EaseOutBack(inP, 1.4f)) * Mathf.Lerp(1f, 1.07f, EaseInCubic(outP));
        _logo.style.opacity = EaseOutCubic(inP) * (1f - EaseInCubic(outP));
        _logo.style.scale = new Scale(new Vector2(s, s));
        _logo.style.translate = new Translate(0, Mathf.Lerp(18f, 0f, EaseOutCubic(inP)));

        // Glint sweeps once across the logo, then a soft second pass.
        float g1 = Mathf.Clamp01((t - StingGlint) / 0.65f);
        _logoGlint.style.left = Mathf.Lerp(-320f, 700f, EaseInOutCubic(g1));
        _logoGlint.style.opacity = (g1 > 0f && g1 < 1f) ? 1f : 0f;

        float glow = Mathf.Clamp01((t - StingLogoIn - 0.4f) / 0.5f) * (1f - outP);
        float pulse = 0.18f + 0.05f * Mathf.Sin(t * 2.2f);
        _logoGlow.style.unityBackgroundImageTintColor = A(Hex(0x9FC3E6), glow * pulse);

        if (!_chimePlayed && t >= StingLogoIn + 0.35f) { _chimePlayed = true; Play(_chime, 0.55f, 0.85f); }

        float pr = Mathf.Clamp01((t - StingPresents) / 0.9f);
        _presentsLabel.style.letterSpacing = Mathf.Lerp(34f, 14f, EaseOutCubic(pr));
        _presentsLabel.style.color = A(OffWhite, 0.8f * EaseOutCubic(pr) * (1f - outP));

        _bg.style.opacity = 0.35f * EaseOutCubic(Mathf.Clamp01(t / 1.2f)) * (1f - outP);
    }

    // ── Act 2: title card ────────────────────────────────────────────────────
    private void EnterTitle()
    {
        _phase = Phase.Title;
        _stingLayer.style.display = DisplayStyle.None;
        _titleLayer.style.display = DisplayStyle.Flex;
        _trauma = Mathf.Max(_trauma, 0.35f);
    }

    private float LastLetterLand()
    {
        float m = 0f;
        foreach (var L in _letters) if (!L.IsSpace) m = Mathf.Max(m, L.Start + FallTime);
        return m;
    }

    private void UpdateTitle()
    {
        float rel = _t - TitleStart;
        _bg.style.opacity = EaseOutCubic(Mathf.Clamp01(rel / 0.6f));

        // Hazard bands slam in from opposite sides, stripes scroll for ever.
        float bp = Mathf.Clamp01((rel - BandsIn) / 0.38f);
        float bx = Mathf.Lerp(2200f, 0f, EaseOutCubic(bp));
        _bandTop.style.translate = new Translate(-bx, 0);
        _bandBottom.style.translate = new Translate(bx, 0);
        float scroll = Mathf.Repeat(_t * 46f, 60f);
        _bandTopStripes.style.translate = new Translate(scroll - 60f, 0);
        _bandBottomStripes.style.translate = new Translate(-scroll, 0);
        if (bp >= 1f && !_bandsLanded) { _bandsLanded = true; _trauma = Mathf.Max(_trauma, 0.45f); Play(_letterHit, 0.6f, 0.7f); }

        // Letters.
        for (int i = 0; i < _letters.Count; i++)
        {
            var L = _letters[i];
            if (L.IsSpace) continue;
            float lt = rel - L.Start;
            bool isBang = i == _letters.Count - 1;
            if (lt < 0f) { L.Box.style.opacity = 0f; continue; }
            L.Box.style.opacity = 1f;

            if (lt < FallTime)
            {
                float p = lt / FallTime;
                float y = -FallHeight * (1f - p * p);
                L.Box.style.translate = new Translate(0, y);
                L.Box.style.scale = new Scale(new Vector2(0.88f, 1.16f));
                L.Box.style.rotate = new Rotate(new Angle(L.RestRot + L.Side * 14f * (1f - p)));
                continue;
            }

            float d = lt - FallTime;
            if (!L.Landed)
            {
                L.Landed = true;
                OnLetterLanded(L, isBang);
            }
            float squash = (isBang ? 0.42f : 0.3f) * Mathf.Exp(-8.5f * d) * Mathf.Cos(21f * d);
            float wob = L.Side * (isBang ? 16f : 10f) * Mathf.Exp(-6.5f * d) * Mathf.Cos(17f * d);
            float bob = Mathf.Sin(_t * 2.4f + i * 0.62f) * 6f * Mathf.Clamp01((d - 0.5f) / 1.2f);
            float hop = -Mathf.Max(0f, Mathf.Sin(d * 9f)) * 26f * Mathf.Exp(-5f * d);   // a little rebound hop
            L.Box.style.translate = new Translate(0, bob + hop);
            L.Box.style.scale = new Scale(new Vector2(1f + squash, 1f - squash));
            L.Box.style.rotate = new Rotate(new Angle(L.RestRot + wob));
        }

        // After the bang: glow, rays, subtitle, prompt, footers, sweep.
        float since = _finalImpactDone ? _t - _finalImpactTime : -1f;
        float on = since < 0 ? 0f : 1f;

        _glowBurst = Mathf.Max(0f, _glowBurst - Time.unscaledDeltaTime * 1.4f);
        float glowA = on * (0.13f + 0.04f * Mathf.Sin(_t * 1.7f)) * EaseOutCubic(Mathf.Clamp01(since / 0.5f)) + _glowBurst * 0.45f;
        _titleGlow.style.unityBackgroundImageTintColor = A(PopOrange, glowA);
        _titleGlow.style.scale = new Scale(Vector2.one * (1f + _glowBurst * 0.25f));

        _rays.style.rotate = new Rotate(new Angle(_t * 5f));
        _rays.style.unityBackgroundImageTintColor = A(Warm, on * 0.05f * EaseOutCubic(Mathf.Clamp01(since / 1.0f)) + _glowBurst * 0.12f);

        float sp = since < 0 ? 0f : Mathf.Clamp01((since - SubtitleDelay) / 0.9f);
        _subtitle.style.letterSpacing = Mathf.Lerp(30f, 9f, EaseOutCubic(sp));
        _subtitle.style.color = A(OffWhite, 0.88f * EaseOutCubic(sp));
        float rw = 150f * EaseOutCubic(Mathf.Clamp01((since - SubtitleDelay - 0.25f) / 0.6f));
        _ruleLeft.style.width = rw; _ruleRight.style.width = rw;

        float pp = since < 0 ? 0f : Mathf.Clamp01((since - PromptDelay) / 0.6f);
        float pulse = 0.72f + 0.28f * Mathf.Cos((_t - _finalImpactTime - PromptDelay) * 3.4f);
        float promptA = pp * Mathf.Lerp(1f, pulse, Mathf.Clamp01((since - PromptDelay - 0.6f) / 0.4f));
        if (_phase == Phase.Door) promptA *= Mathf.Clamp01(1f - _doorT / 0.15f);
        _prompt.style.color = A(ForkYellow, promptA);
        _prompt.style.textShadow = new TextShadow { offset = Vector2.zero, blurRadius = 18, color = A(ForkYellow, 0.55f * promptA) };
        _prompt.style.translate = new Translate(0, Mathf.Lerp(16f, 0f, EaseOutCubic(pp)));

        float fa = 0.45f * pp;
        _footerLeft.style.color = A(OffWhite, fa);
        _footerRight.style.color = A(OffWhite, fa);

        // Headlight sweep every 4.2 s once the title is up.
        if (since > 0.35f)
        {
            float cyc = Mathf.Repeat(since - 0.35f, 4.2f) / 1.1f;
            _titleSweep.style.left = Mathf.Lerp(-400f, 1900f, EaseInOutCubic(Mathf.Clamp01(cyc)));
            _titleSweep.style.opacity = cyc < 1f ? 1f : 0f;
        }
    }
    private bool _bandsLanded;

    private void OnLetterLanded(Letter L, bool isBang)
    {
        Vector2 at = LetterBase(L);
        if (!isBang)
        {
            _trauma = Mathf.Max(_trauma, 0.32f);
            Play(_letterHit, 0.7f, UnityEngine.Random.Range(0.9f, 1.15f));
            Burst(at, 14, 520f, 0.7f);
            DustPuff(at, 3);
            return;
        }

        // THE BANG.
        _finalImpactDone = true;
        _finalImpactTime = TitleStart + LastLetterLand();   // from the timeline, not the frame (a skip or a frozen clock lands it exactly)
        _trauma = 1f;
        _flash = 0.75f;
        _glowBurst = 1f;
        Play(_boom, 1f);
        Burst(at, 60, 1100f, 1.0f);
        DustPuff(at, 6);
        // Sparks from every letter too.
        foreach (var o in _letters) if (!o.IsSpace && o != L) Burst(LetterBase(o), 6, 600f, 0.6f);
        try { _onTitleImpact?.Invoke(); } catch (Exception e) { Debug.LogException(e); }
    }

    private Vector2 LetterBase(Letter L)
    {
        var wb = L.Box.worldBound;
        var p = new Vector2(wb.center.x, wb.yMax - wb.height * 0.14f);
        return _fxLayer.WorldToLocal(p);
    }

    // ── Act 3: dock door ─────────────────────────────────────────────────────
    private void EnterDoor()
    {
        _phase = Phase.Door;
        _doorT = 0f;
        _door.style.display = DisplayStyle.Flex;
        Play(_doorClose, 0.9f, 1.15f);
    }

    private void UpdateDoor(float dt)
    {
        _doorT += dt;
        if (DebugDoorAt >= 0f) _doorT = DebugDoorAt;
        float h = _shake.resolvedStyle.height;
        if (float.IsNaN(h) || h < 10f) h = 1160f;

        float y;
        if (_doorT < DoorFall)
        {
            float p = _doorT / DoorFall;
            y = -h * (1f - p * p * p);
        }
        else if (_doorT < DoorFall + DoorHold)
        {
            if (!_doorSlammed)
            {
                _doorSlammed = true;
                _trauma = 1f;
                _flash = 0.25f;
                DustPuff(new Vector2(_fxLayer.resolvedStyle.width * 0.25f, h - 40f), 4);
                DustPuff(new Vector2(_fxLayer.resolvedStyle.width * 0.5f, h - 40f), 4);
                DustPuff(new Vector2(_fxLayer.resolvedStyle.width * 0.75f, h - 40f), 4);
                Burst(new Vector2(_fxLayer.resolvedStyle.width * 0.5f, h - 30f), 30, 900f, 0.6f);
                // Behind a closed door nothing of the title shows: drop it so the menu is what the door reveals.
                _titleLayer.style.display = DisplayStyle.None;
                _bg.style.display = DisplayStyle.None;
                _root.style.backgroundColor = new Color(0, 0, 0, 0);
            }
            float d = _doorT - DoorFall;
            y = -Mathf.Abs(Mathf.Sin(d * 16f)) * 34f * Mathf.Exp(-9f * d);   // bounce on the floor
        }
        else
        {
            if (!_doorOpenSfx) { _doorOpenSfx = true; Play(_doorOpen, 0.9f); }
            float p = Mathf.Clamp01((_doorT - DoorFall - DoorHold) / DoorRise);
            float e = EaseInOutCubic(p);
            y = -(h + 120f) * e;
            _doorLight.style.unityBackgroundImageTintColor = A(Warm, 0.5f * Mathf.Sin(Mathf.Clamp01(p * 1.6f) * Mathf.PI));
            _vignette.style.opacity = 1f - e;
            _grain.style.opacity = GrainAlpha * (1f - e);
            if (p >= 1f) { Finish(); return; }
        }
        _door.style.translate = new Translate(0, y);
    }

    private void Finish()
    {
        if (_phase == Phase.Done) return;
        _phase = Phase.Done;
        try { _onFinished?.Invoke(); } catch (Exception e) { Debug.LogException(e); }
        Destroy(gameObject);
    }

    // ── Ambient, particles, shake ────────────────────────────────────────────
    private void UpdateAmbient(float dt)
    {
        float w = _shake.resolvedStyle.width, h = _shake.resolvedStyle.height;
        if (float.IsNaN(w) || w < 10f) { w = 2000f; h = 1160f; }

        foreach (var p in _motes)
        {
            p.Age += dt;
            p.Pos += (p.Vel + new Vector2(Mathf.Sin(p.Age * 0.7f + p.Size) * 8f, 0f)) * dt;
            if (p.Pos.y < -20f) { p.Pos.y = h + 20f; p.Pos.x = UnityEngine.Random.Range(0f, w); }
            if (p.Pos.x < -20f) p.Pos.x = w + 20f; else if (p.Pos.x > w + 20f) p.Pos.x = -20f;
            float tw = 0.6f + 0.4f * Mathf.Sin(p.Age * 1.9f + p.Pos.x);
            p.El.style.translate = new Translate(p.Pos.x, p.Pos.y);
            p.El.style.unityBackgroundImageTintColor = A(p.Col, p.Col.a * tw);
        }
        foreach (var p in _bokeh)
        {
            p.Pos += p.Vel * dt;
            if (p.Pos.x < -p.Size) p.Pos.x = w; else if (p.Pos.x > w) p.Pos.x = -p.Size;
            if (p.Pos.y < -p.Size) p.Pos.y = h; else if (p.Pos.y > h) p.Pos.y = -p.Size;
            p.El.style.translate = new Translate(p.Pos.x, p.Pos.y);
        }
        if (_grain != null)
            _grain.style.backgroundPositionX = new BackgroundPosition(BackgroundPositionKeyword.Left, new Length(UnityEngine.Random.Range(0f, 256f)));
        if (_grain != null)
            _grain.style.backgroundPositionY = new BackgroundPosition(BackgroundPositionKeyword.Top, new Length(UnityEngine.Random.Range(0f, 256f)));
    }

    private void Burst(Vector2 at, int count, float speed, float life)
    {
        for (int n = 0; n < count; n++)
        {
            var p = FreeSpark();
            if (p == null) return;
            float ang = UnityEngine.Random.Range(200f, 340f) * Mathf.Deg2Rad;   // upward fan
            float v = UnityEngine.Random.Range(0.3f, 1f) * speed;
            p.Pos = at + new Vector2(UnityEngine.Random.Range(-60f, 60f), 0f);
            p.Vel = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * v;
            p.Life = UnityEngine.Random.Range(0.55f, 1f) * life;
            p.Age = 0f;
            p.Size = UnityEngine.Random.Range(4f, 11f);
            p.Gravity = 2400f;
            p.Drag = 1.6f;
            p.Grow = 0f;
            float r = UnityEngine.Random.value;
            p.Col = r < 0.45f ? ForkYellow : r < 0.8f ? PopOrange : Hex(0xFFF2C8);
            Spawn(p);
        }
    }

    private void DustPuff(Vector2 at, int count)
    {
        for (int n = 0; n < count; n++)
        {
            var p = FreeSpark();
            if (p == null) return;
            p.Pos = at + new Vector2(UnityEngine.Random.Range(-90f, 90f), UnityEngine.Random.Range(-10f, 10f));
            p.Vel = new Vector2(UnityEngine.Random.Range(-160f, 160f), UnityEngine.Random.Range(-90f, -20f));
            p.Life = UnityEngine.Random.Range(0.7f, 1.2f);
            p.Age = 0f;
            p.Size = UnityEngine.Random.Range(60f, 120f);
            p.Gravity = 0f;
            p.Drag = 2.5f;
            p.Grow = 140f;
            p.Col = A(Hex(0xB9B2A6), 0.22f);
            Spawn(p);
        }
    }

    private Particle FreeSpark()
    {
        foreach (var p in _sparks) if (!p.Alive) return p;
        return null;
    }

    private static void Spawn(Particle p)
    {
        p.Alive = true;
        p.El.style.display = DisplayStyle.Flex;
        p.El.style.width = p.Size; p.El.style.height = p.Size;
    }

    private void UpdateSparks(float dt)
    {
        foreach (var p in _sparks)
        {
            if (!p.Alive) continue;
            p.Age += dt;
            if (p.Age >= p.Life) { p.Alive = false; p.El.style.display = DisplayStyle.None; continue; }
            p.Vel.y += p.Gravity * dt;
            p.Vel *= Mathf.Exp(-p.Drag * dt);
            p.Pos += p.Vel * dt;
            float k = p.Age / p.Life;
            float size = p.Size + p.Grow * k;
            p.El.style.width = size; p.El.style.height = size;
            p.El.style.translate = new Translate(p.Pos.x - size * 0.5f, p.Pos.y - size * 0.5f);
            float a = p.Col.a * (1f - k * k);
            p.El.style.unityBackgroundImageTintColor = A(p.Col, a);
        }
    }

    private void UpdateShakeAndFlash(float dt)
    {
        _trauma = Mathf.Max(0f, _trauma - dt * 1.8f);
        float s = _trauma * _trauma;
        float n = Time.unscaledTime * 38f;
        float x = (Mathf.PerlinNoise(n, 0.3f) - 0.5f) * 2f * 30f * s;
        float y = (Mathf.PerlinNoise(0.7f, n) - 0.5f) * 2f * 30f * s;
        float r = (Mathf.PerlinNoise(n, n * 0.5f) - 0.5f) * 2f * 0.9f * s;
        _shake.style.translate = new Translate(x, y);
        _shake.style.rotate = new Rotate(new Angle(r));

        _flash = Mathf.Max(0f, _flash - dt * 3.2f);
        _flashEl.style.opacity = _flash;
    }

    // ─────────────────────────────────────────────────────────────────────────
    // Helpers: elements
    // ─────────────────────────────────────────────────────────────────────────

    private static void Fill(VisualElement e)
    {
        e.style.position = Position.Absolute;
        e.style.left = 0; e.style.top = 0; e.style.right = 0; e.style.bottom = 0;
    }

    private static void Centered(VisualElement e, float w, float h)
    {
        e.style.position = Position.Absolute;
        e.style.width = w; e.style.height = h;
        e.style.left = new Length(50, LengthUnit.Percent);
        e.style.top = new Length(50, LengthUnit.Percent);
        e.style.marginLeft = -w * 0.5f; e.style.marginTop = -h * 0.5f;
    }

    private static VisualElement Img(Texture2D tex, Color tint)
    {
        var e = new VisualElement { pickingMode = PickingMode.Ignore };
        e.style.backgroundImage = new StyleBackground(tex);
        e.style.unityBackgroundImageTintColor = tint;
        e.style.backgroundSize = new BackgroundSize(Length.Percent(100), Length.Percent(100));
        return e;
    }

    private Label MakeLabel(string text, int size, Color col)
    {
        var l = new Label(text) { pickingMode = PickingMode.Ignore };
        l.style.fontSize = size;
        l.style.color = col;
        l.style.unityTextAlign = TextAnchor.MiddleCenter;
        l.style.paddingLeft = 0; l.style.paddingRight = 0; l.style.paddingTop = 0; l.style.paddingBottom = 0;
        l.style.marginLeft = 0; l.style.marginRight = 0; l.style.marginTop = 0; l.style.marginBottom = 0;
        if (_font.value.font != null || _font.value.fontAsset != null) l.style.unityFontDefinition = _font;
        return l;
    }

    // ─────────────────────────────────────────────────────────────────────────
    // Helpers: procedural textures (generated once, destroyed with the splash)
    // ─────────────────────────────────────────────────────────────────────────

    private void MakeTextures()
    {
        _dotTex = NewTex(64, 64, TextureWrapMode.Clamp, (x, y, w, h) =>
        {
            float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(w * 0.5f, h * 0.5f)) / (w * 0.5f);
            float a = Mathf.Clamp01(1f - d);
            return new Color(1, 1, 1, a * a * (3f - 2f * a));
        });
        _glowTex = NewTex(256, 256, TextureWrapMode.Clamp, (x, y, w, h) =>
        {
            float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(w * 0.5f, h * 0.5f)) / (w * 0.5f);
            float a = Mathf.Clamp01(1f - d);
            return new Color(1, 1, 1, Mathf.Pow(a, 2.2f));
        });
        _vignetteTex = NewTex(256, 256, TextureWrapMode.Clamp, (x, y, w, h) =>
        {
            float dx = (x + 0.5f) / w - 0.5f, dy = (y + 0.5f) / h - 0.5f;
            float d = Mathf.Sqrt(dx * dx + dy * dy) / 0.7071f;
            float a = Mathf.SmoothStep(0.35f, 1.05f, d);
            return new Color(0, 0, 0, a * 0.85f);
        });
        _raysTex = NewTex(512, 512, TextureWrapMode.Clamp, (x, y, w, h) =>
        {
            float dx = x + 0.5f - w * 0.5f, dy = y + 0.5f - h * 0.5f;
            float r = Mathf.Sqrt(dx * dx + dy * dy) / (w * 0.5f);
            float ang = Mathf.Atan2(dy, dx);
            float ray = Mathf.Pow(Mathf.Clamp01(0.5f + 0.5f * Mathf.Cos(ang * 14f)), 3f);
            float fall = Mathf.Clamp01(1f - r) * Mathf.Clamp01(r * 4f);
            return new Color(1, 1, 1, ray * fall);
        });
        Color yel = ForkYellow, blk = Hex(0x15171C);
        _stripeTex = NewTex(64, 64, TextureWrapMode.Repeat, (x, y, w, h) => ((x + y) % 64) < 32 ? yel : blk, FilterMode.Bilinear);
        _grainTex = NewTex(256, 256, TextureWrapMode.Repeat, (x, y, w, h) =>
        {
            float v = UnityEngine.Random.value;
            return new Color(v, v, v, 1f);
        });
        _bandTex = NewTex(128, 8, TextureWrapMode.Clamp, (x, y, w, h) =>
        {
            float u = (x + 0.5f) / w;
            float a = Mathf.Sin(u * Mathf.PI);
            return new Color(1, 1, 1, a * a);
        });
        // Door rib: one 150 px tall panel per tile: lit top edge, body falling off, dark groove, a fine vertical brushed texture.
        _ribTex = NewTex(256, 150, TextureWrapMode.Repeat, (x, y, w, h) =>
        {
            int fromTop = h - 1 - y;
            float baseV = Mathf.Lerp(0.36f, 0.27f, fromTop / (float)h);
            if (fromTop < 3) baseV = 0.10f;                       // groove
            else if (fromTop < 7) baseV = 0.55f;                  // highlight lip
            else if (fromTop > h - 10) baseV *= 0.78f;            // shade above the next groove
            if (fromTop > 60 && fromTop < 64) baseV *= 0.85f;     // mid-panel stiffener
            float brushed = (Mathf.PerlinNoise(x * 0.9f, 3.1f) - 0.5f) * 0.035f;
            float v = Mathf.Clamp01(baseV + brushed);
            return new Color(v * 0.96f, v, v * 1.07f, 1f);
        });
    }

    private Texture2D NewTex(int w, int h, TextureWrapMode wrap, Func<int, int, int, int, Color> f, FilterMode filter = FilterMode.Bilinear)
    {
        var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = wrap, filterMode = filter, hideFlags = HideFlags.DontSave };
        var px = new Color[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                px[y * w + x] = f(x, y, w, h);
        t.SetPixels(px);
        t.Apply(false, false);
        _ownedTextures.Add(t);
        return t;
    }

    // ── Easing ────────────────────────────────────────────────────────────────
    private static float EaseOutCubic(float x) { x = Mathf.Clamp01(x); return 1f - Mathf.Pow(1f - x, 3f); }
    private static float EaseInCubic(float x) { x = Mathf.Clamp01(x); return x * x * x; }
    private static float EaseInOutCubic(float x) { x = Mathf.Clamp01(x); return x < 0.5f ? 4f * x * x * x : 1f - Mathf.Pow(-2f * x + 2f, 3f) / 2f; }
    private static float EaseOutBack(float x, float c1 = 1.70158f)
    {
        x = Mathf.Clamp01(x);
        float c3 = c1 + 1f;
        return 1f + c3 * Mathf.Pow(x - 1f, 3f) + c1 * Mathf.Pow(x - 1f, 2f);
    }
}
