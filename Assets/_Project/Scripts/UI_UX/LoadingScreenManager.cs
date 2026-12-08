using System.Collections;
using System.Collections.Generic;
using GameCore.TitleMenu;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Full-screen loading screen in the title-screen style (golden hour, shipping labels, hazard stripes).
///
/// Layers, back to front: the save's picture (slow zoom) or a warm gradient, a warm grade, turning sun rays, dust motes,
/// the logo label (top left), the headline block with a scanned barcode (left), the save's "polaroid" (right), a
/// hazard-striped progress bar with the forklift riding its edge, a status line, a shift tip, and the "ON THE CLOCK" stamp
/// that slams down when the game is ready.
///
/// API unchanged: <see cref="Spawn()"/> (the title screen passes a <see cref="Info"/>), <see cref="SetProgress"/>,
/// <see cref="CompleteAndHide"/> (GameContext calls it once the save has loaded). Everything runs on unscaled time.
/// The bar is time-driven with a minimum on-screen time, so it never jumps.
/// </summary>
public class LoadingScreenManager : MonoBehaviour
{
    public static LoadingScreenManager Instance { get; private set; }

    /// <summary>What is being loaded, as the title screen knows it.</summary>
    public class Info
    {
        public string headline = "CLOCKING IN";   // big word
        public string title;                      // save / company name
        public string detail;                     // "Day 4 · 12:13 AM · Slot 7"
        public Texture2D picture;                 // the save's thumbnail (optional)
    }

    // ── Palette (matches TitleMenu.uss) ───────────────────────────────
    private static readonly Color Ink = new Color32(30, 23, 18, 255);
    private static readonly Color Cream = new Color32(244, 236, 220, 255);
    private static readonly Color Orange = new Color32(214, 96, 34, 255);
    private static readonly Color Amber = new Color32(245, 166, 35, 255);
    private static readonly Color Sun = new Color(1f, 0.78f, 0.45f, 1f);

    // ── Layout (reference 1920 x 1080) ────────────────────────────────
    private const float BarW = 1180f, BarH = 30f, BarY = 150f;
    private const float ForkW = 132f, ForkH = 88f;
    private const float MinVisible = 2.6f;    // seconds before the bar may finish
    private const float FillSeconds = 2.4f;   // 0 -> 99% while waiting

    private static Info s_next;

    // ── State ─────────────────────────────────────────────────────────
    private Info _info;
    private CanvasGroup _group;
    private RectTransform _root, _fill, _fork, _sun, _picture, _polaroid, _laser, _stamp, _headline, _block;
    private RawImage _stripes, _pictureImg;
    private Text _percent, _status, _tip;
    private float _alive, _shown;      // seconds since the first frame / displayed bar fraction
    private bool _started, _completing;
    private float _statusAt, _tipAt;
    private int _statusIdx, _tipIdx;
    private TitleMenuTheme _theme;
    private readonly List<Texture2D> _owned = new List<Texture2D>();

    private class Mote { public RectTransform rt; public Image img; public Vector2 pos, vel; public float phase, size; }
    private readonly List<Mote> _motes = new List<Mote>();

    private class Puff { public RectTransform rt; public Image img; public float age = 9f; public Vector2 pos, vel; }
    private readonly List<Puff> _puffs = new List<Puff>();
    private float _puffTimer;

    // ── Bootstrap ─────────────────────────────────────────────────────

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (SceneManager.GetActiveScene().name != "Main") return;
        if (Instance != null) return;
        Spawn();
    }

    public static LoadingScreenManager Spawn() => Spawn(null);

    /// <summary>Shows the loading screen (or returns the one already up). <paramref name="info"/> fills its words and picture.</summary>
    public static LoadingScreenManager Spawn(Info info)
    {
        if (Instance != null) return Instance;
        s_next = info ?? new Info();
        var go = new GameObject("[LoadingScreen]");
        DontDestroyOnLoad(go);
        return go.AddComponent<LoadingScreenManager>();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        _info = s_next ?? new Info();
        s_next = null;
        _theme = TitleMenuTheme.Load();
        Build();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
        foreach (var t in _owned) if (t != null) Destroy(t);
    }

    // ── Public API ────────────────────────────────────────────────────

    /// <summary>Kept for callers; the bar is time-driven so it always starts at 0 and never jumps.</summary>
    public void SetProgress(float t) { }

    public void CompleteAndHide()
    {
        if (_completing) return;
        _completing = true;
        _phase = 1;
        _phaseT = 0f;
    }

    // ── Frame ─────────────────────────────────────────────────────────

    private void Update()
    {
        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
        if (!_started) { _started = true; DriveBar(0f); return; }   // count only time the player can see
        _alive += dt;

        if (!_completing) { _shown = Mathf.Min(0.99f, Mathf.Max(0f, _alive - 0.35f) / FillSeconds); DriveBar(_shown); }
        else if (TickComplete(dt)) return;   // destroyed this frame

        Ambient(dt);
        Intro();
    }

    // The finish (bar to 100%, ALL SET, stamp, fade) runs from Update, not a coroutine: in the first test the
    // coroutine stopped partway while Main was loading and the screen stayed up for ever at 47% (2026-12-07).
    private int _phase;          // 1 fill, 2 stamp, 3 hold + shake, 4 fade
    private float _phaseT;
    private Vector2 _shakeFrom;

    /// <summary>One frame of the finish. Returns true once the screen has been destroyed.</summary>
    private bool TickComplete(float dt)
    {
        _phaseT += dt;
        switch (_phase)
        {
            case 1:
                _shown = _alive < MinVisible
                    ? Mathf.Min(0.99f, Mathf.Max(0f, _alive - 0.35f) / FillSeconds)
                    : Mathf.MoveTowards(_shown, 1f, dt / 0.5f);
                DriveBar(_shown);
                if (_alive >= MinVisible && _shown >= 1f)
                {
                    DriveBar(1f);
                    if (_status != null) _status.text = "ALL SET";
                    if (_stamp != null) _stamp.gameObject.SetActive(true);
                    _phase = _stamp != null ? 2 : 3;
                    _phaseT = 0f;
                    if (_root != null) _shakeFrom = _root.anchoredPosition;
                }
                break;

            case 2:   // the stamp slams down
            {
                float k = TitleEase.OutBack(Mathf.Clamp01(_phaseT / 0.32f));
                _stamp.localScale = Vector3.one * Mathf.LerpUnclamped(2.2f, 1f, k);
                SetAlpha(_stamp, Mathf.Clamp01(_phaseT / 0.12f));
                if (_phaseT >= 0.32f)
                {
                    _stamp.localScale = Vector3.one;
                    SetAlpha(_stamp, 1f);
                    _phase = 3;
                    _phaseT = 0f;
                }
                break;
            }

            case 3:   // shake for 0.18 s, hold until 0.55 s
                if (_root != null)
                {
                    if (_phaseT < 0.18f && _stamp != null)
                    {
                        float k = 1f - _phaseT / 0.18f;
                        _root.anchoredPosition = _shakeFrom + new Vector2(Random.Range(-1f, 1f), Random.Range(-1f, 1f)) * 9f * k;
                    }
                    else _root.anchoredPosition = _shakeFrom;
                }
                if (_phaseT >= 0.55f) { _phase = 4; _phaseT = 0f; }
                break;

            case 4:   // fade out
            {
                float a = 1f - _phaseT * 2.4f;
                if (_group) _group.alpha = TitleEase.InOutSine(Mathf.Max(0f, a));
                if (a <= 0f) { Destroy(gameObject); return true; }
                break;
            }
        }
        return false;
    }

    private void DriveBar(float t)
    {
        if (_fill == null) return;
        float e = TitleEase.InOutCubic(Mathf.Clamp01(t));
        float w = BarW * e;
        _fill.sizeDelta = new Vector2(w, BarH);
        if (_stripes != null) _stripes.uvRect = new Rect(-_alive * 1.6f, 0f, Mathf.Max(0.01f, w / 48f), BarH / 48f);
        if (_fork != null) _fork.anchoredPosition = new Vector2(-BarW * 0.5f + w, BarY + BarH * 0.5f + 2f);
        if (_percent != null) _percent.text = $"{Mathf.RoundToInt(e * 100f)}%";
    }

    // Intro: headline slides in, polaroid drops, everything fades up from black (the title screen faded to black).
    private void Intro()
    {
        float t = _alive;
        if (_block != null)
        {
            float k = TitleEase.OutCubic(Mathf.Clamp01((t - 0.05f) / 0.6f));
            _block.anchoredPosition = new Vector2(Mathf.Lerp(-80f, 0f, k), _block.anchoredPosition.y);
            SetAlpha(_block, k);
        }
        if (_polaroid != null)
        {
            float k = Mathf.Clamp01((t - 0.25f) / 0.75f);
            float e = TitleEase.OutBack(k);
            _polaroid.anchoredPosition = new Vector2(_polaroid.anchoredPosition.x, Mathf.LerpUnclamped(-260f, 0f, e) + 20f);
            _polaroid.localEulerAngles = new Vector3(0, 0, Mathf.LerpUnclamped(-9f, 3.5f, e) + Mathf.Sin(t * 0.7f) * 0.4f);
            SetAlpha(_polaroid, Mathf.Clamp01(k * 3f));
        }
    }

    private void Ambient(float dt)
    {
        float t = _alive;
        if (_sun != null) _sun.localEulerAngles = new Vector3(0, 0, t * 2.2f);
        if (_picture != null) _picture.localScale = Vector3.one * (1.12f - 0.08f * Mathf.Clamp01(t / 12f));

        // Barcode laser sweep.
        if (_laser != null)
        {
            float p = Mathf.PingPong(t * 0.9f, 1f);
            _laser.anchoredPosition = new Vector2(Mathf.Lerp(-4f, 334f, TitleEase.InOutSine(p)), _laser.anchoredPosition.y);
        }

        foreach (var m in _motes)
        {
            m.pos += m.vel * dt;
            if (m.pos.y > 1130f) { m.pos.y = -40f; m.pos.x = Random.Range(0f, 1920f); }
            if (m.pos.x > 1960f) m.pos.x = -40f;
            m.rt.anchoredPosition = m.pos + new Vector2(Mathf.Sin(t * 0.6f + m.phase) * 14f, 0f);
            var c = Sun; c.a = (0.25f + 0.3f * Mathf.Sin(t * 1.3f + m.phase * 3f)) * Mathf.Clamp01(t / 0.8f);
            m.img.color = c;
        }

        // Status line and tips rotate.
        var statuses = _theme != null && _theme.statusLines != null && _theme.statusLines.Length > 0 ? _theme.statusLines : null;
        if (!_completing && _status != null && statuses != null && t >= _statusAt)
        {
            _status.text = statuses[_statusIdx++ % statuses.Length].ToUpper() + "...";
            _statusAt = t + 0.85f;
        }
        var tips = _theme != null && _theme.tips != null && _theme.tips.Length > 0 ? _theme.tips : null;
        if (_tip != null && tips != null)
        {
            if (t >= _tipAt) { _tip.text = tips[_tipIdx++ % tips.Length]; _tipAt = t + 4.5f; }
            float into = 4.5f - (_tipAt - t);
            var c = _tip.color; c.a = Mathf.Clamp01(into / 0.4f) * Mathf.Clamp01((_tipAt - t) / 0.4f); _tip.color = c;
        }

        // Dust behind the forklift.
        if (_fork != null && _shown < 1f)
        {
            _puffTimer -= dt;
            if (_puffTimer <= 0f && _fork != null)
            {
                _puffTimer = 0.09f;
                foreach (var p in _puffs)
                {
                    if (p.age < 0.5f) continue;
                    p.age = 0f;
                    p.pos = _fork.anchoredPosition + new Vector2(-ForkW * 0.45f + Random.Range(-5f, 5f), Random.Range(4f, 12f));
                    p.vel = new Vector2(Random.Range(-50f, -18f), Random.Range(18f, 44f));
                    break;
                }
            }
        }
        foreach (var p in _puffs)
        {
            if (p.age >= 0.5f) { if (p.img.enabled) p.img.enabled = false; continue; }
            p.age += dt;
            float k = p.age / 0.5f;
            p.img.enabled = true;
            p.rt.anchoredPosition = p.pos + p.vel * p.age;
            float s = Mathf.Lerp(14f, 60f, k);
            p.rt.sizeDelta = new Vector2(s, s);
            var c = new Color(0.92f, 0.84f, 0.72f, (k < 0.2f ? k / 0.2f : 1f - (k - 0.2f) / 0.8f) * 0.5f);
            p.img.color = c;
        }
    }

    // ── Build ─────────────────────────────────────────────────────────

    private void Build()
    {
        var cGo = new GameObject("Canvas");
        cGo.transform.SetParent(transform, false);
        var canvas = cGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 32000;   // above every game canvas while the scene loads
        cGo.AddComponent<GraphicRaycaster>();
        _group = cGo.AddComponent<CanvasGroup>();
        _group.blocksRaycasts = true;
        _group.interactable = false;
        var scaler = cGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;

        // Shake root: everything sits in a 1920 x 1080 box anchored bottom-left.
        _root = Rect("Root", cGo.transform);
        Stretch(_root);

        var black = Img("Black", _root, Color.black); Stretch(black.rectTransform);

        // Backdrop: the save's picture with a slow zoom, else a warm dusk gradient.
        if (_info.picture != null)
        {
            var pic = new GameObject("Picture").AddComponent<RawImage>();
            pic.transform.SetParent(_root, false);
            pic.texture = _info.picture;
            pic.color = new Color(1f, 0.86f, 0.7f, 1f);
            _picture = pic.rectTransform;
            Stretch(_picture);
            var fit = pic.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            fit.aspectRatio = _info.picture.width / (float)Mathf.Max(1, _info.picture.height);
        }
        var grade = Raw("Grade", _root, VerticalGradient(
            new Color(0.55f, 0.27f, 0.08f, _info.picture != null ? 0.55f : 1f),
            new Color(0.06f, 0.035f, 0.025f, _info.picture != null ? 0.93f : 1f)));
        Stretch(grade.rectTransform);
        var side = Raw("SideShade", _root, HorizontalShade());
        Stretch(side.rectTransform);

        // Turning sun rays from the top right.
        var sun = Raw("SunRays", _root, SunRays());
        sun.color = new Color(1f, 0.8f, 0.5f, 0.22f);
        _sun = sun.rectTransform;
        _sun.anchorMin = _sun.anchorMax = new Vector2(1f, 1f);
        _sun.sizeDelta = new Vector2(2600f, 2600f);
        _sun.anchoredPosition = new Vector2(-260f, -120f);
        var glow = Raw("SunGlow", _root, SoftDisc(128));
        glow.color = new Color(1f, 0.72f, 0.38f, 0.35f);
        var grt = glow.rectTransform;
        grt.anchorMin = grt.anchorMax = new Vector2(1f, 1f);
        grt.sizeDelta = new Vector2(1100f, 1100f);
        grt.anchoredPosition = new Vector2(-260f, -120f);

        // Dust motes.
        var disc = Sprite.Create(SoftDisc(32), new Rect(0, 0, 32, 32), new Vector2(0.5f, 0.5f));
        for (int i = 0; i < 46; i++)
        {
            var im = Img("Mote" + i, _root, Sun);
            im.sprite = disc;
            var m = new Mote { rt = im.rectTransform, img = im, phase = Random.Range(0f, 10f), size = Random.Range(3f, 9f) };
            m.rt.anchorMin = m.rt.anchorMax = Vector2.zero;
            m.rt.sizeDelta = new Vector2(m.size, m.size);
            m.pos = new Vector2(Random.Range(0f, 1920f), Random.Range(0f, 1080f));
            m.vel = new Vector2(Random.Range(4f, 22f), Random.Range(8f, 30f));
            _motes.Add(m);
        }

        BuildLogo();
        BuildHeadline();
        if (_info.picture != null) BuildPolaroid();
        BuildBar(disc);
        BuildStamp();
        DriveBar(0f);
    }

    private void BuildLogo()
    {
        var card = Img("Logo", _root, Cream).rectTransform;
        card.anchorMin = card.anchorMax = new Vector2(0f, 1f);
        card.pivot = new Vector2(0f, 1f);
        card.sizeDelta = new Vector2(330f, 128f);
        card.anchoredPosition = new Vector2(72f, -64f);
        card.localEulerAngles = new Vector3(0, 0, 1.5f);
        AddShadow(card.gameObject, 10f);
        var stripe = Raw("Hazard", card, HazardTexture());
        var srt = stripe.rectTransform;
        srt.anchorMin = new Vector2(0f, 1f); srt.anchorMax = new Vector2(1f, 1f); srt.pivot = new Vector2(0.5f, 1f);
        srt.sizeDelta = new Vector2(0f, 10f); srt.anchoredPosition = new Vector2(0f, -28f);
        stripe.uvRect = new Rect(0, 0, 330f / 20f, 10f / 20f);
        string owner = GameCore.TitleMenu.CompanyBrand.Owner(), kind = GameCore.TitleMenu.CompanyBrand.Kind;   // "TAD" / "DISTRIBUTION"
        Label(card, GameCore.TitleMenu.CompanyBrand.Sender(), Font(1), 15, Ink, new Vector2(18f, -8f), new Vector2(300f, 20f), TextAnchor.UpperLeft);
        Label(card, owner, Font(0), GameCore.TitleMenu.CompanyBrand.FitSize(owner, 40, 9f, 22), Ink, new Vector2(16f, -42f), new Vector2(320f, 46f), TextAnchor.UpperLeft);
        Label(card, kind, Font(0), GameCore.TitleMenu.CompanyBrand.FitSize(kind, 40, 9f, 22), Orange, new Vector2(16f, -80f), new Vector2(320f, 46f), TextAnchor.UpperLeft);
    }

    private void BuildHeadline()
    {
        _block = Rect("Headline", _root);
        _block.anchorMin = _block.anchorMax = new Vector2(0f, 0f);
        _block.pivot = new Vector2(0f, 0f);
        _block.sizeDelta = new Vector2(900f, 420f);
        _block.anchoredPosition = new Vector2(0f, 300f);
        _block.gameObject.AddComponent<CanvasGroup>();

        Label(_block, "NOW LOADING", Font(1), 22, Amber, new Vector2(80f, -10f), new Vector2(600f, 30f), TextAnchor.UpperLeft, 6);
        var head = Label(_block, (_info.headline ?? "CLOCKING IN").ToUpper(), Font(0), 112, Cream, new Vector2(72f, -40f), new Vector2(1100f, 130f), TextAnchor.UpperLeft);
        AddShadow(head.gameObject, 6f);
        _headline = head.rectTransform;

        string title = string.IsNullOrEmpty(_info.title) ? GameCore.TitleMenu.CompanyBrand.Sender() : _info.title;
        Label(_block, title.ToUpper(), Font(1), 34, Orange, new Vector2(80f, -180f), new Vector2(900f, 44f), TextAnchor.UpperLeft, 2);
        if (!string.IsNullOrEmpty(_info.detail))
            Label(_block, _info.detail, Font(3), 24, new Color(0.95f, 0.88f, 0.78f, 0.85f), new Vector2(80f, -226f), new Vector2(900f, 34f), TextAnchor.UpperLeft);

        // Barcode with a scanning laser.
        var code = Raw("Barcode", _block, Barcode());
        var crt = code.rectTransform;
        crt.anchorMin = crt.anchorMax = new Vector2(0f, 1f); crt.pivot = new Vector2(0f, 1f);
        crt.sizeDelta = new Vector2(330f, 46f); crt.anchoredPosition = new Vector2(80f, -280f);
        code.color = new Color(0.96f, 0.9f, 0.8f, 0.85f);
        var laser = Img("Laser", code.rectTransform, new Color(1f, 0.2f, 0.12f, 0.9f));
        _laser = laser.rectTransform;
        _laser.anchorMin = _laser.anchorMax = new Vector2(0f, 0.5f);
        _laser.sizeDelta = new Vector2(3f, 64f);
        var lg = Img("LaserGlow", _laser, new Color(1f, 0.3f, 0.15f, 0.25f)).rectTransform;
        lg.sizeDelta = new Vector2(16f, 70f);
    }

    private void BuildPolaroid()
    {
        _polaroid = Img("Polaroid", _root, new Color(0.97f, 0.95f, 0.9f, 1f)).rectTransform;
        _polaroid.anchorMin = _polaroid.anchorMax = new Vector2(1f, 0.5f);
        _polaroid.pivot = new Vector2(1f, 0.5f);
        _polaroid.sizeDelta = new Vector2(640f, 444f);
        _polaroid.anchoredPosition = new Vector2(-150f, 20f);
        _polaroid.gameObject.AddComponent<CanvasGroup>();
        AddShadow(_polaroid.gameObject, 16f);

        var photo = new GameObject("Photo").AddComponent<RawImage>();
        photo.transform.SetParent(_polaroid, false);
        photo.texture = _info.picture;
        _pictureImg = photo;
        var prt = photo.rectTransform;
        prt.anchorMin = prt.anchorMax = new Vector2(0.5f, 1f); prt.pivot = new Vector2(0.5f, 1f);
        prt.sizeDelta = new Vector2(600f, 338f); prt.anchoredPosition = new Vector2(0f, -20f);
        var caption = string.IsNullOrEmpty(_info.title) ? "" : _info.title;
        Label(_polaroid, caption, Font(1), 26, Ink, new Vector2(26f, -372f), new Vector2(588f, 34f), TextAnchor.UpperLeft);
        Label(_polaroid, "LAST SEEN ON THE FLOOR", Font(3), 15, new Color(0.45f, 0.38f, 0.32f, 1f), new Vector2(26f, -404f), new Vector2(588f, 22f), TextAnchor.UpperLeft, 3);

        // Tape strips.
        for (int i = 0; i < 2; i++)
        {
            var tape = Img("Tape" + i, _polaroid, new Color(0.93f, 0.86f, 0.62f, 0.72f)).rectTransform;
            tape.anchorMin = tape.anchorMax = new Vector2(i == 0 ? 0f : 1f, 1f);
            tape.sizeDelta = new Vector2(130f, 34f);
            tape.anchoredPosition = new Vector2(i == 0 ? 30f : -30f, 0f);
            tape.localEulerAngles = new Vector3(0, 0, i == 0 ? 32f : -28f);
        }
    }

    private void BuildBar(Sprite disc)
    {
        var bar = Rect("Bar", _root);
        bar.anchorMin = bar.anchorMax = new Vector2(0.5f, 0f);
        bar.sizeDelta = Vector2.zero;
        bar.anchoredPosition = Vector2.zero;

        RectTransform Box(string n, Color c, float x, float y, float w, float h)
        {
            var r = Img(n, bar, c).rectTransform;
            r.anchorMin = r.anchorMax = new Vector2(0.5f, 0f);
            r.pivot = new Vector2(0f, 0f);
            r.sizeDelta = new Vector2(w, h);
            r.anchoredPosition = new Vector2(x, y);
            return r;
        }
        Box("Border", Cream, -BarW * 0.5f - 5f, BarY - 5f, BarW + 10f, BarH + 10f);
        Box("Track", new Color(0.12f, 0.09f, 0.07f, 1f), -BarW * 0.5f, BarY, BarW, BarH);
        _fill = new GameObject("Fill").AddComponent<RectTransform>();
        _fill.SetParent(bar, false);
        _fill.anchorMin = _fill.anchorMax = new Vector2(0.5f, 0f);
        _fill.pivot = new Vector2(0f, 0f);
        _fill.anchoredPosition = new Vector2(-BarW * 0.5f, BarY);
        _fill.sizeDelta = new Vector2(0f, BarH);
        _fill.gameObject.AddComponent<RectMask2D>();
        _stripes = Raw("Stripes", _fill, HazardTexture());
        var st = _stripes.rectTransform;
        st.anchorMin = Vector2.zero; st.anchorMax = Vector2.one; st.offsetMin = st.offsetMax = Vector2.zero;
        var sheen = Img("Sheen", _fill, new Color(1f, 1f, 1f, 0.12f)).rectTransform;
        sheen.anchorMin = new Vector2(0f, 0.6f); sheen.anchorMax = Vector2.one; sheen.offsetMin = sheen.offsetMax = Vector2.zero;

        // Dust puffs, then the forklift on top of them.
        for (int i = 0; i < 14; i++)
        {
            var im = Img("Puff" + i, bar, Color.clear);
            im.sprite = disc;
            im.enabled = false;
            var r = im.rectTransform;
            r.anchorMin = r.anchorMax = new Vector2(0.5f, 0f);
            r.pivot = new Vector2(0.5f, 0f);
            _puffs.Add(new Puff { rt = r, img = im });
        }
        var forkTex = Resources.Load<Texture2D>("ForkSprite");
        var fork = new GameObject("Forklift").AddComponent<RawImage>();
        fork.transform.SetParent(bar, false);
        fork.texture = forkTex;
        if (forkTex == null) fork.color = Color.clear;
        _fork = fork.rectTransform;
        _fork.anchorMin = _fork.anchorMax = new Vector2(0.5f, 0f);
        _fork.pivot = new Vector2(0.5f, 0f);
        float aspect = forkTex != null ? forkTex.width / (float)forkTex.height : ForkW / ForkH;
        _fork.sizeDelta = new Vector2(ForkH * aspect, ForkH);
        _fork.localScale = new Vector3(-1f, 1f, 1f);

        _status = Label(bar, "", Font(1), 20, new Color(0.96f, 0.9f, 0.8f, 0.9f), new Vector2(-BarW * 0.5f, BarY - 22f), new Vector2(700f, 30f), TextAnchor.UpperLeft, 3, new Vector2(0.5f, 0f));
        _percent = Label(bar, "0%", Font(0), 28, Amber, new Vector2(BarW * 0.5f - 200f, BarY - 18f), new Vector2(200f, 36f), TextAnchor.UpperRight, 0, new Vector2(0.5f, 0f));

        Label(bar, "SHIFT TIP", Font(1), 16, Orange, new Vector2(-BarW * 0.5f, 92f), new Vector2(200f, 22f), TextAnchor.UpperLeft, 4, new Vector2(0.5f, 0f));
        _tip = Label(bar, "", Font(3), 22, new Color(0.96f, 0.9f, 0.8f, 1f), new Vector2(-BarW * 0.5f, 66f), new Vector2(BarW, 30f), TextAnchor.UpperLeft, 0, new Vector2(0.5f, 0f));
    }

    private void BuildStamp()
    {
        _stamp = Rect("Stamp", _root);
        _stamp.anchorMin = _stamp.anchorMax = new Vector2(0.5f, 0.5f);
        _stamp.sizeDelta = new Vector2(620f, 150f);
        _stamp.anchoredPosition = new Vector2(120f, 40f);
        _stamp.localEulerAngles = new Vector3(0, 0, -8f);
        _stamp.gameObject.AddComponent<CanvasGroup>();
        var red = new Color(0.86f, 0.24f, 0.12f, 0.92f);
        foreach (var edge in new[] { (0f, 0f, 1f, 0f), (0f, 1f, 1f, 1f), (0f, 0f, 0f, 1f), (1f, 0f, 1f, 1f) })
        {
            var r = Img("Edge", _stamp, red).rectTransform;
            r.anchorMin = new Vector2(edge.Item1, edge.Item2); r.anchorMax = new Vector2(edge.Item3, edge.Item4);
            r.sizeDelta = new Vector2(edge.Item1 == edge.Item3 ? 10f : 0f, edge.Item2 == edge.Item4 ? 10f : 0f);
        }
        var l = Label(_stamp, "ON THE CLOCK", Font(0), 84, red, Vector2.zero, new Vector2(620f, 150f), TextAnchor.MiddleCenter, 2, new Vector2(0.5f, 0.5f));
        l.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        l.rectTransform.anchoredPosition = Vector2.zero;
        // The text overflows its box (horizontalOverflow), so shrink it until it sits inside the border with a margin:
        // at 84 pt with double-space tracking it ran ~300 px past both edges of the 620 px stamp.
        const float stampInner = 620f - 2f * 10f - 2f * 28f;
        while (l.fontSize > 24 && l.preferredWidth > stampInner) l.fontSize -= 2;
        _stamp.gameObject.SetActive(false);
    }

    // ── Helpers ───────────────────────────────────────────────────────

    private Font Font(int weight)
    {
        Font f = null;
        if (_theme != null) f = weight == 0 ? _theme.black : weight == 1 ? _theme.extraBold : weight == 2 ? _theme.bold : _theme.medium;
        if (f == null) f = Resources.Load<Font>("Resource_Fonts/LilitaOne-Regular");
        if (f == null) f = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        return f;
    }

    private static RectTransform Rect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    private static void Stretch(RectTransform r) { r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero; }

    private static Image Img(string name, Transform parent, Color c)
    {
        var im = new GameObject(name).AddComponent<Image>();
        im.transform.SetParent(parent, false);
        im.color = c;
        im.raycastTarget = false;
        return im;
    }

    private static RawImage Raw(string name, Transform parent, Texture tex)
    {
        var im = new GameObject(name).AddComponent<RawImage>();
        im.transform.SetParent(parent, false);
        im.texture = tex;
        im.raycastTarget = false;
        return im;
    }

    private static Text Label(Transform parent, string text, Font font, int size, Color color, Vector2 pos, Vector2 box,
                              TextAnchor align, int spacing = 0, Vector2? anchor = null)
    {
        var t = new GameObject("Text").AddComponent<Text>();
        t.transform.SetParent(parent, false);
        t.font = font;
        t.fontSize = size;
        t.color = color;
        t.alignment = align;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.raycastTarget = false;
        t.text = spacing > 0 ? Spaced(text, spacing) : text;
        var r = t.rectTransform;
        var a = anchor ?? new Vector2(0f, 1f);
        r.anchorMin = r.anchorMax = a;
        r.pivot = new Vector2(0f, 1f);
        r.sizeDelta = box;
        r.anchoredPosition = pos;
        return t;
    }

    // Legacy Text has no letter-spacing: thin spaces stand in for it on small caps labels.
    private static string Spaced(string s, int amount)
    {
        if (string.IsNullOrEmpty(s)) return s;
        var gap = amount >= 4 ? "  " : " ";
        var sb = new System.Text.StringBuilder(s.Length * 3);
        for (int i = 0; i < s.Length; i++) { sb.Append(s[i]); if (i < s.Length - 1) sb.Append(gap); }
        return sb.ToString();
    }

    private static void AddShadow(GameObject go, float dist)
    {
        var sh = go.AddComponent<Shadow>();
        sh.effectColor = new Color(0f, 0f, 0f, 0.45f);
        sh.effectDistance = new Vector2(dist * 0.5f, -dist);
    }

    private static void SetAlpha(RectTransform r, float a)
    {
        var g = r.GetComponent<CanvasGroup>();
        if (g != null) g.alpha = a;
    }

    // ── Procedural textures ───────────────────────────────────────────

    private Texture2D NewTex(int w, int h, TextureWrapMode wrap = TextureWrapMode.Clamp)
    {
        var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = wrap, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.DontSave };
        _owned.Add(t);
        return t;
    }

    private Texture2D VerticalGradient(Color top, Color bottom)
    {
        var t = NewTex(2, 256);
        for (int y = 0; y < 256; y++)
        {
            var c = Color.Lerp(bottom, top, Mathf.SmoothStep(0f, 1f, y / 255f));
            t.SetPixel(0, y, c); t.SetPixel(1, y, c);
        }
        t.Apply();
        return t;
    }

    private Texture2D HorizontalShade()
    {
        var t = NewTex(256, 2);
        for (int x = 0; x < 256; x++)
        {
            float a = Mathf.Pow(1f - x / 255f, 1.8f) * 0.7f;
            var c = new Color(0.05f, 0.03f, 0.02f, a);
            t.SetPixel(x, 0, c); t.SetPixel(x, 1, c);
        }
        t.Apply();
        return t;
    }

    private Texture2D SunRays()
    {
        const int S = 512;
        var t = NewTex(S, S);
        float r0 = S * 0.5f;
        for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                float dx = x - r0 + 0.5f, dy = y - r0 + 0.5f;
                float d = Mathf.Sqrt(dx * dx + dy * dy) / r0;
                float ang = Mathf.Atan2(dy, dx);
                float ray = Mathf.Pow(Mathf.Max(0f, Mathf.Cos(ang * 9f)), 6f) * 0.8f + Mathf.Pow(Mathf.Max(0f, Mathf.Cos(ang * 5f + 1.3f)), 10f) * 0.5f;
                float a = Mathf.Clamp01(ray) * Mathf.Clamp01(1f - d) * Mathf.Clamp01(d * 6f);
                t.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        t.Apply();
        return t;
    }

    private Texture2D SoftDisc(int s)
    {
        var t = NewTex(s, s);
        float r = s * 0.5f;
        for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float dx = x - r + 0.5f, dy = y - r + 0.5f;
                float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy) / r);
                t.SetPixel(x, y, new Color(1f, 1f, 1f, a * a));
            }
        t.Apply();
        return t;
    }

    private Texture2D HazardTexture()
    {
        const int S = 48;
        var t = NewTex(S, S, TextureWrapMode.Repeat);
        var a = new Color32(240, 150, 30, 255);
        var b = new Color32(34, 26, 20, 255);
        for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
                t.SetPixel(x, y, ((x + y) % S) < S / 2 ? a : b);
        t.Apply();
        return t;
    }

    private Texture2D Barcode()
    {
        const int W = 330;
        var t = NewTex(W, 4);
        t.filterMode = FilterMode.Point;
        var rnd = new System.Random(4821377);
        int x = 0;
        while (x < W)
        {
            int bar = rnd.Next(1, 5), gap = rnd.Next(1, 4);
            for (int i = 0; i < bar && x < W; i++, x++) for (int y = 0; y < 4; y++) t.SetPixel(x, y, Color.white);
            for (int i = 0; i < gap && x < W; i++, x++) for (int y = 0; y < 4; y++) t.SetPixel(x, y, Color.clear);
        }
        t.Apply();
        return t;
    }
}
