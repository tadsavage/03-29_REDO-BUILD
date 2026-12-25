using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

/// <summary>
/// Pro-sports TV–style startup lineup cinematic built in UI Toolkit with procedural textures and
/// synthesized audio. Plays on boot BEFORE <see cref="TitleSplash"/>'s "FORK IT!" marquee slam:
///
///   • Populated roster (≥ 1 employee): Showcases up to the top 5 performers ordered #5 → #2 → MVP last,
///     under sweeping spotlights, strobe flashes, billowing smoke, bursting confetti, rotating cards,
///     lower-third stat banners, screen shake, garbled PA announcer bursts, crowd cheers, and MVP fanfare.
///   • Empty roster (0 employees): Lonely spotlight on an empty stage with distant whistling wind and a
///     stylized rat eating popcorn that looks up, waves at the screen, and scurries off stage.
/// </summary>
public sealed class StartupLineupCinematic
{
    // ── Palette ───────────────────────────────────────────────────────────────
    private static readonly Color ArenaBg     = Hex(0x06080E);
    private static readonly Color StageDark   = Hex(0x121622);
    private static readonly Color ForkYellow  = Hex(0xF2B705);
    private static readonly Color PopOrange   = Hex(0xFF7F11);
    private static readonly Color MvpGold     = Hex(0xFFD54F);
    private static readonly Color OffWhite    = Hex(0xF5F6F9);
    private static readonly Color LiveRed     = Hex(0xFF3344);
    private static readonly Color CyanSpot    = Hex(0x3CD6FF);

    private static Color Hex(int rgb, float a = 1f) =>
        new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, a);
    private static Color A(Color c, float a) { c.a = a; return c; }

    // ── Timing (seconds, unscaled) ────────────────────────────────────────────
    private const float IntroHold       = 1.15f;
    private const float PerformerDur    = 2.15f;
    private const float MvpDur          = 3.45f;
    private const float OutroFade       = 0.55f;
    private const float RatTotalDur     = 5.9f;

    // ── Runtime state ─────────────────────────────────────────────────────────
    public bool IsFinished { get; private set; }
    private readonly bool _isRatMode;
    private readonly List<EmployeeSessionStats> _lineup;
    private readonly StyleFontDefinition _font;
    private readonly AudioSource _sfx;
    private readonly AudioSource _bed;
    private readonly List<Texture2D> _textures = new();
    private readonly List<AudioClip> _clips = new();

    private Texture2D _coneTex, _glowTex, _smokeTex, _dotTex;
    private AudioClip _crowdClip, _hitClip, _mvpHitClip, _fanfareClip, _windClip, _crunchClip, _scurryClip;
    private AudioClip[] _announcerClips;

    private float _t;
    private int _currentIndex = -1;
    private float _cardAge;
    private float _trauma;
    private float _flash;
    private bool _crowdStarted;
    private bool _outroStarted;
    private float _outroT;
    private int _lastCrunchBeat = -1;
    private bool _ratScurryPlayed;

    // ── Visual elements ───────────────────────────────────────────────────────
    private VisualElement _root, _shake, _flashEl, _stage;
    private VisualElement _spotL, _spotR, _spotTop, _spotMvp;
    private VisualElement _introBanner, _cardHost, _lowerThird, _skipHint, _crawlText;
    private VisualElement _pedestal, _cardBox, _silhouetteBody, _silhouetteVest, _silhouetteHat, _crown;
    private Label _rankLabel, _nameLabel, _roleLabel, _tasksLabel, _scoreLabel, _mvpBanner;

    // Rat fallback elements.
    private VisualElement _ratStage, _ratRoot, _ratHead, _ratPaw, _ratTail, _ratEarL, _ratEarR, _ratPopcornBucket, _ratSpot;
    private Label _ratCaption;

    private sealed class FxParticle
    {
        public VisualElement El;
        public Vector2 Pos, Vel;
        public float Rot, Spin, Life, Age, Gravity, Drag, Width, Height;
        public Color Col;
        public bool Alive;
    }
    private readonly List<FxParticle> _confetti = new();
    private readonly List<FxParticle> _smoke = new();
    private readonly List<FxParticle> _kernels = new();

    public StartupLineupCinematic(
        VisualElement parent,
        StyleFontDefinition font,
        LastSessionLineupData data,
        AudioSource sfxSource,
        AudioSource bedSource)
    {
        _font = font;
        _sfx = sfxSource;
        _bed = bedSource;

        _lineup = LastSessionLineupData.BuildTopLineup(data != null ? data.entries : null, 5);
        _isRatMode = _lineup.Count == 0;

        BuildTextures();
        BuildAudio();
        BuildUi(parent);

        if (_isRatMode)
        {
            if (_bed != null && _windClip != null)
            {
                _bed.clip = _windClip;
                _bed.volume = 0.55f;
                _bed.loop = true;
                _bed.Play();
            }
        }
        else
        {
            PlayOneShot(_hitClip, 0.72f, 0.92f);
            _trauma = 0.55f;
            _flash = 0.45f;
        }
    }

    public void Dispose()
    {
        if (_bed != null && _bed.isPlaying) _bed.Stop();
        if (_root != null) _root.RemoveFromHierarchy();
        foreach (var t in _textures) if (t != null) UnityEngine.Object.Destroy(t);
        _textures.Clear();
        foreach (var c in _clips) if (c != null) UnityEngine.Object.Destroy(c);
        _clips.Clear();
    }

    public void SkipStep()
    {
        if (IsFinished || _outroStarted) return;

        if (_isRatMode)
        {
            StartOutro();
            return;
        }

        if (_t < IntroHold)
        {
            _t = IntroHold;
            return;
        }

        // Jump to next performer or finish.
        if (_currentIndex + 1 < _lineup.Count)
        {
            float target = IntroHold + (_currentIndex + 1) * PerformerDur;
            _t = target;
            ShowPerformer(_currentIndex + 1);
        }
        else
        {
            StartOutro();
        }
    }

    public void SkipAll()
    {
        if (IsFinished) return;
        IsFinished = true;
        if (_bed != null && _bed.isPlaying) _bed.Stop();
        if (_root != null) _root.style.display = DisplayStyle.None;
    }

    public void Tick(float dt)
    {
        if (IsFinished) return;
        _t += dt;

        if (_outroStarted)
        {
            _outroT += dt;
            float p = Mathf.Clamp01(_outroT / OutroFade);
            _root.style.opacity = 1f - p;
            if (_bed != null) _bed.volume = Mathf.Lerp(_isRatMode ? 0.55f : 0.62f, 0f, p);
            if (p >= 1f)
            {
                IsFinished = true;
                if (_bed != null && _bed.isPlaying) _bed.Stop();
                _root.style.display = DisplayStyle.None;
            }
            return;
        }

        if (_isRatMode)
            UpdateRat(dt);
        else
            UpdateLineup(dt);

        UpdateParticles(dt);
        UpdateShakeAndFlash(dt);
    }

    // ─────────────────────────────────────────────────────────────────────────
    // Populated Roster: Pro-Sports TV Lineup
    // ─────────────────────────────────────────────────────────────────────────

    private void UpdateLineup(float dt)
    {
        if (!_crowdStarted && _t >= 0.35f)
        {
            _crowdStarted = true;
            if (_bed != null && _crowdClip != null)
            {
                _bed.clip = _crowdClip;
                _bed.volume = 0.62f;
                _bed.loop = true;
                _bed.Play();
            }
        }

        // Sweeping spotlights & smoke always animate.
        float spotSweep = Mathf.Sin(_t * 1.45f) * 26f;
        float spotSweep2 = Mathf.Sin(_t * 1.15f + 1.4f) * 28f;
        _spotL.style.rotate = new Rotate(new Angle(-24f + spotSweep));
        _spotR.style.rotate = new Rotate(new Angle(24f - spotSweep2));
        _spotTop.style.rotate = new Rotate(new Angle(Mathf.Sin(_t * 0.9f) * 14f));

        // Crawl ticker.
        float crawlX = Mathf.Repeat(_t * 190f, 2600f);
        _crawlText.style.translate = new Translate(1920f - crawlX, 0f);

        // Intro hype title before performer #5 drops in.
        if (_t < IntroHold)
        {
            float inP = Mathf.Clamp01(_t / 0.35f);
            float outP = Mathf.Clamp01((_t - (IntroHold - 0.25f)) / 0.25f);
            _introBanner.style.opacity = inP * (1f - outP);
            float sc = Mathf.LerpUnclamped(0.75f, 1.04f, EaseOutBack(inP));
            _introBanner.style.scale = new Scale(new Vector2(sc, sc));
            return;
        }
        _introBanner.style.display = DisplayStyle.None;

        float lineupT = _t - IntroHold;
        int targetIdx = 0;
        float elapsed = 0f;
        for (int i = 0; i < _lineup.Count; i++)
        {
            bool isMvp = i == _lineup.Count - 1;
            float dur = isMvp ? MvpDur : PerformerDur;
            if (lineupT < elapsed + dur)
            {
                targetIdx = i;
                break;
            }
            elapsed += dur;
            targetIdx = i + 1;
        }

        if (targetIdx >= _lineup.Count)
        {
            StartOutro();
            return;
        }

        if (targetIdx != _currentIndex)
            ShowPerformer(targetIdx);

        _cardAge += dt;
        bool currentIsMvp = _currentIndex == _lineup.Count - 1;
        float activeDur = currentIsMvp ? MvpDur : PerformerDur;
        float enterP = Mathf.Clamp01(_cardAge / 0.32f);
        float exitP = Mathf.Clamp01((_cardAge - (activeDur - 0.26f)) / 0.26f);

        // Dramatic card slam + rotating gladiator pedestal sway under spotlights.
        float pop = Mathf.LerpUnclamped(0.62f, currentIsMvp ? 1.08f : 1.0f, EaseOutBack(enterP));
        float spinPhase = _cardAge * (currentIsMvp ? 2.4f : 2.9f);
        float fakeYaw = Mathf.Sin(spinPhase) * (currentIsMvp ? 0.16f : 0.20f);
        float scaleX = pop * (1f - Mathf.Abs(fakeYaw) * 0.45f);
        float bobY = Mathf.Sin(_cardAge * 3.4f) * 8f - Mathf.Lerp(28f, 0f, enterP);

        _cardBox.style.scale = new Scale(new Vector2(scaleX, pop));
        _cardBox.style.translate = new Translate(Mathf.Lerp(-120f, 0f, EaseOutCubic(enterP)) + Mathf.Lerp(0f, 160f, exitP), bobY);
        _cardBox.style.rotate = new Rotate(new Angle(fakeYaw * 16f));
        _cardBox.style.opacity = enterP * (1f - exitP);

        _pedestal.style.scale = new Scale(new Vector2(Mathf.Lerp(0.4f, currentIsMvp ? 1.25f : 1f, enterP), 1f));
        _pedestal.style.opacity = enterP * (1f - exitP);

        // Lower-third slides in crisply right after slam.
        float ltP = Mathf.Clamp01((_cardAge - 0.08f) / 0.26f);
        _lowerThird.style.translate = new Translate(Mathf.Lerp(-760f, 0f, EaseOutCubic(ltP)) + Mathf.Lerp(0f, -760f, exitP), 0f);
        _lowerThird.style.opacity = ltP * (1f - exitP);

        // Count-up stat animation.
        var stats = _lineup[_currentIndex];
        float countP = Mathf.Clamp01((_cardAge - 0.15f) / 0.65f);
        int shownTasks = Mathf.RoundToInt(Mathf.Lerp(0f, stats.wqTasksCompleted, EaseOutCubic(countP)));
        _tasksLabel.text = $"{shownTasks}";
        _scoreLabel.text = $"SCORE {Mathf.Lerp(0f, stats.underlyingScore, EaseOutCubic(countP)):0}";

        // Extra strobe pulse + golden MVP glow.
        if (currentIsMvp)
        {
            float pulse = 0.62f + 0.38f * Mathf.Sin(_cardAge * 7.5f);
            _spotMvp.style.opacity = pulse;
            _mvpBanner.style.opacity = Mathf.Clamp01((_cardAge - 0.12f) / 0.22f) * (1f - exitP);
            _mvpBanner.style.scale = new Scale(Vector2.one * (1f + 0.06f * Mathf.Sin(_cardAge * 9f)));
            if (_cardAge > 0.75f && _cardAge < 0.80f && _confetti.Count < 140)
                SpawnConfettiBurst(new Vector2(960f, 300f), 45, true);
        }
        else
        {
            _spotMvp.style.opacity = 0f;
            _mvpBanner.style.opacity = 0f;
        }
    }

    private void ShowPerformer(int index)
    {
        _currentIndex = index;
        _cardAge = 0f;

        var p = _lineup[index];
        int rank = _lineup.Count - index; // e.g., 5, 4, 3, 2, 1
        bool isMvp = index == _lineup.Count - 1;
        Color accent = isMvp ? MvpGold : GetRoleColor(p.role);

        _rankLabel.text = isMvp ? "★ MVP ★" : $"#{rank}";
        _rankLabel.style.color = isMvp ? MvpGold : accent;
        _nameLabel.text = string.IsNullOrEmpty(p.employeeName) ? "WAREHOUSE PRO" : p.employeeName.ToUpperInvariant();
        _roleLabel.text = p.role.DisplayName().ToUpperInvariant();
        _roleLabel.style.backgroundColor = A(accent, 0.22f);
        _roleLabel.style.color = isMvp ? MvpGold : OffWhite;

        _crown.style.display = isMvp ? DisplayStyle.Flex : DisplayStyle.None;
        _silhouetteVest.style.backgroundColor = accent;
        _silhouetteHat.style.backgroundColor = isMvp ? MvpGold : ForkYellow;
        _cardBox.style.borderTopColor = accent;
        _cardBox.style.borderBottomColor = accent;
        _cardBox.style.borderLeftColor = accent;
        _cardBox.style.borderRightColor = accent;

        // Flash, shake, confetti & smoke!
        _flash = isMvp ? 0.92f : 0.50f;
        _trauma = isMvp ? 1.0f : 0.62f;
        SpawnConfettiBurst(new Vector2(300f, 920f), isMvp ? 55 : 22, isMvp);
        SpawnConfettiBurst(new Vector2(1620f, 920f), isMvp ? 55 : 22, isMvp);
        SpawnSmokeBurst(isMvp ? 14 : 8);

        // Audio hits + garbled PA announcer burst.
        PlayOneShot(isMvp ? _mvpHitClip : _hitClip, isMvp ? 1.0f : 0.78f, isMvp ? 1.0f : UnityEngine.Random.Range(0.92f, 1.08f));
        if (_announcerClips != null && _announcerClips.Length > 0)
            PlayOneShot(_announcerClips[index % _announcerClips.Length], isMvp ? 0.95f : 0.76f, isMvp ? 0.96f : UnityEngine.Random.Range(0.92f, 1.12f));
        if (isMvp)
            PlayOneShot(_fanfareClip, 0.92f, 1.0f);
    }

    // ─────────────────────────────────────────────────────────────────────────
    // Empty Roster: Rat Eating Popcorn Fallback
    // ─────────────────────────────────────────────────────────────────────────

    private void UpdateRat(float dt)
    {
        float t = _t;

        // Subtle lonely spotlight sway.
        _ratSpot.style.rotate = new Rotate(new Angle(Mathf.Sin(t * 0.75f) * 3.5f));

        // Beat 1: Chewing popcorn (0.0 – 2.2s)
        if (t < 2.2f)
        {
            float chew = Mathf.Abs(Mathf.Sin(t * 10.5f));
            _ratHead.style.translate = new Translate(0f, -chew * 7f);
            _ratHead.style.rotate = new Rotate(new Angle(-4f + chew * 6f));
            _ratTail.style.rotate = new Rotate(new Angle(Mathf.Sin(t * 3.2f) * 8f));
            _ratPaw.style.rotate = new Rotate(new Angle(-25f - chew * 22f));

            int beat = Mathf.FloorToInt(t / 0.65f);
            if (beat != _lastCrunchBeat)
            {
                _lastCrunchBeat = beat;
                PlayOneShot(_crunchClip, 0.62f, UnityEngine.Random.Range(0.92f, 1.12f));
                SpawnPopcornKernel(new Vector2(905f, 650f));
            }
            _ratCaption.style.opacity = Mathf.Clamp01((t - 0.5f) / 0.6f) * 0.55f;
            _ratCaption.text = "ROSTER: EMPTY";
        }
        // Beat 2: Notices the camera / ears perk up (2.2 – 3.2s)
        else if (t < 3.2f)
        {
            float p = Mathf.Clamp01((t - 2.2f) / 0.25f);
            _ratHead.style.translate = new Translate(0f, Mathf.Lerp(0f, -14f, p));
            _ratHead.style.rotate = new Rotate(new Angle(Mathf.Lerp(-4f, 6f, p)));
            _ratEarL.style.scale = new Scale(new Vector2(1f, Mathf.Lerp(1f, 1.24f, p)));
            _ratEarR.style.scale = new Scale(new Vector2(1f, Mathf.Lerp(1f, 1.24f, p)));
            _ratPaw.style.rotate = new Rotate(new Angle(0f));
            _ratCaption.text = "...OH. HEY.";
            _ratCaption.style.opacity = 0.78f;
        }
        // Beat 3: Waves cheerfully at the screen (3.2 – 4.5s)
        else if (t < 4.5f)
        {
            float wave = Mathf.Sin((t - 3.2f) * 14f) * 28f;
            _ratPaw.style.rotate = new Rotate(new Angle(65f + wave));
            _ratPaw.style.translate = new Translate(10f, -18f);
            _ratHead.style.rotate = new Rotate(new Angle(4f + Mathf.Sin((t - 3.2f) * 5f) * 4f));
            _ratCaption.text = "HIRE SOMEBODY ALREADY!";
            _ratCaption.style.opacity = 0.88f;
        }
        // Beat 4: Startled hop & scurries off stage right (4.5 – 5.9s)
        else
        {
            if (!_ratScurryPlayed)
            {
                _ratScurryPlayed = true;
                PlayOneShot(_scurryClip, 0.88f, 1.05f);
                SpawnSmokeBurst(6);
            }
            float p = Mathf.Clamp01((t - 4.5f) / 1.05f);
            float hop = t < 4.72f ? -Mathf.Sin(((t - 4.5f) / 0.22f) * Mathf.PI) * 38f : -Mathf.Abs(Mathf.Sin(t * 28f)) * 14f;
            float runX = p * p * 1250f;
            _ratRoot.style.translate = new Translate(runX, hop);
            _ratRoot.style.scale = new Scale(new Vector2(1.08f, 0.92f));
            _ratPopcornBucket.style.rotate = new Rotate(new Angle(Mathf.Lerp(0f, -24f, Mathf.Clamp01((t - 4.5f) / 0.35f))));
            _ratCaption.style.opacity = 1f - p;

            if (t >= RatTotalDur)
                StartOutro();
        }
    }

    private void StartOutro()
    {
        if (_outroStarted) return;
        _outroStarted = true;
        _outroT = 0f;
    }

    // ─────────────────────────────────────────────────────────────────────────
    // FX & Audio helpers
    // ─────────────────────────────────────────────────────────────────────────

    private void PlayOneShot(AudioClip clip, float vol, float pitch)
    {
        if (clip == null || _sfx == null) return;
        _sfx.pitch = pitch;
        _sfx.PlayOneShot(clip, vol);
    }

    private void SpawnConfettiBurst(Vector2 origin, int count, bool goldHeavy)
    {
        Color[] palette = goldHeavy
            ? new[] { MvpGold, ForkYellow, PopOrange, OffWhite, Hex(0xFFE082) }
            : new[] { ForkYellow, PopOrange, CyanSpot, OffWhite, Hex(0xFF4F87), Hex(0x52FF9C) };

        for (int i = 0; i < count; i++)
        {
            float ang = UnityEngine.Random.Range(-150f, -30f) * Mathf.Deg2Rad;
            float spd = UnityEngine.Random.Range(420f, 1180f);
            float w = UnityEngine.Random.Range(9f, 18f);
            float h = UnityEngine.Random.Range(6f, 12f);
            Color c = palette[UnityEngine.Random.Range(0, palette.Length)];

            var el = new VisualElement { pickingMode = PickingMode.Ignore };
            el.style.position = Position.Absolute;
            el.style.width = w;
            el.style.height = h;
            el.style.backgroundColor = c;
            _stage.Add(el);

            _confetti.Add(new FxParticle
            {
                El = el,
                Pos = origin + new Vector2(UnityEngine.Random.Range(-40f, 40f), UnityEngine.Random.Range(-20f, 20f)),
                Vel = new Vector2(Mathf.Cos(ang) * spd, Mathf.Sin(ang) * spd),
                Rot = UnityEngine.Random.Range(0f, 360f),
                Spin = UnityEngine.Random.Range(-540f, 540f),
                Life = UnityEngine.Random.Range(1.8f, 3.2f),
                Gravity = UnityEngine.Random.Range(320f, 520f),
                Drag = 1.6f,
                Width = w,
                Height = h,
                Col = c,
                Alive = true,
            });
        }
    }

    private void SpawnSmokeBurst(int count)
    {
        for (int i = 0; i < count; i++)
        {
            float size = UnityEngine.Random.Range(220f, 420f);
            var el = new VisualElement { pickingMode = PickingMode.Ignore };
            el.style.position = Position.Absolute;
            el.style.width = size;
            el.style.height = size;
            el.style.backgroundImage = new StyleBackground(_smokeTex);
            el.style.unityBackgroundImageTintColor = A(OffWhite, 0.22f);
            _stage.Add(el);

            _smoke.Add(new FxParticle
            {
                El = el,
                Pos = new Vector2(UnityEngine.Random.Range(260f, 1660f), UnityEngine.Random.Range(740f, 980f)),
                Vel = new Vector2(UnityEngine.Random.Range(-95f, 95f), UnityEngine.Random.Range(-55f, -18f)),
                Life = UnityEngine.Random.Range(1.9f, 3.1f),
                Width = size,
                Height = size,
                Col = OffWhite,
                Alive = true,
            });
        }
    }

    private void SpawnPopcornKernel(Vector2 origin)
    {
        var el = new VisualElement { pickingMode = PickingMode.Ignore };
        el.style.position = Position.Absolute;
        el.style.width = 14;
        el.style.height = 12;
        el.style.backgroundColor = Hex(0xFFE78A);
        el.style.borderTopLeftRadius = 6; el.style.borderTopRightRadius = 6;
        el.style.borderBottomLeftRadius = 4; el.style.borderBottomRightRadius = 4;
        _ratStage.Add(el);

        _kernels.Add(new FxParticle
        {
            El = el,
            Pos = origin,
            Vel = new Vector2(UnityEngine.Random.Range(-90f, 90f), UnityEngine.Random.Range(-220f, -130f)),
            Life = 0.8f,
            Gravity = 680f,
            Alive = true,
        });
    }

    private void UpdateParticles(float dt)
    {
        StepList(_confetti, dt, isConfetti: true, isSmoke: false);
        StepList(_smoke, dt, isConfetti: false, isSmoke: true);
        StepList(_kernels, dt, isConfetti: false, isSmoke: false);
    }

    private void StepList(List<FxParticle> list, float dt, bool isConfetti, bool isSmoke)
    {
        for (int i = list.Count - 1; i >= 0; i--)
        {
            var p = list[i];
            p.Age += dt;
            if (p.Age >= p.Life)
            {
                p.El.RemoveFromHierarchy();
                list.RemoveAt(i);
                continue;
            }
            if (p.Drag > 0f) p.Vel *= Mathf.Exp(-p.Drag * dt);
            p.Vel.y += p.Gravity * dt;
            if (isConfetti) p.Pos.x += Mathf.Sin(p.Age * 9f + i) * 38f * dt;
            p.Pos += p.Vel * dt;
            p.Rot += p.Spin * dt;

            float lifeU = p.Age / p.Life;
            p.El.style.left = p.Pos.x;
            p.El.style.top = p.Pos.y;
            if (isConfetti)
            {
                p.El.style.rotate = new Rotate(new Angle(p.Rot));
                p.El.style.opacity = 1f - lifeU * lifeU;
            }
            else if (isSmoke)
            {
                float alpha = Mathf.Sin(lifeU * Mathf.PI) * 0.24f;
                p.El.style.unityBackgroundImageTintColor = A(p.Col, alpha);
                float sc = Mathf.Lerp(0.8f, 1.55f, lifeU);
                p.El.style.scale = new Scale(new Vector2(sc, sc));
            }
            else
            {
                p.El.style.opacity = 1f - lifeU;
            }
        }
    }

    private void UpdateShakeAndFlash(float dt)
    {
        _trauma = Mathf.Max(0f, _trauma - dt * 1.9f);
        float mag = _trauma * _trauma * 24f;
        _shake.style.translate = new Translate(
            UnityEngine.Random.Range(-mag, mag),
            UnityEngine.Random.Range(-mag, mag));

        _flash = Mathf.Max(0f, _flash - dt * 2.6f);
        _flashEl.style.opacity = _flash * _flash * 0.8f;
    }

    // ─────────────────────────────────────────────────────────────────────────
    // UI Builders
    // ─────────────────────────────────────────────────────────────────────────

    private void BuildUi(VisualElement parent)
    {
        _root = new VisualElement { name = "startup-lineup-cinematic", pickingMode = PickingMode.Ignore };
        Fill(_root);
        _root.style.backgroundColor = ArenaBg;
        _root.style.overflow = Overflow.Hidden;
        parent.Add(_root);

        _shake = new VisualElement { pickingMode = PickingMode.Ignore };
        Fill(_shake);
        _root.Add(_shake);

        _stage = new VisualElement { pickingMode = PickingMode.Ignore };
        Fill(_stage);
        _shake.Add(_stage);

        if (_isRatMode)
            BuildRatUi();
        else
            BuildLineupUi();

        _flashEl = new VisualElement { pickingMode = PickingMode.Ignore };
        Fill(_flashEl);
        _flashEl.style.backgroundColor = Color.white;
        _flashEl.style.opacity = 0f;
        _root.Add(_flashEl);

        _skipHint = MakeLabel(_isRatMode ? "ANY KEY TO SKIP" : "ANY KEY: NEXT  ·  ESC: TITLE", 18, A(OffWhite, 0.55f));
        _skipHint.style.position = Position.Absolute;
        _skipHint.style.right = 44;
        _skipHint.style.bottom = 30;
        _skipHint.style.letterSpacing = 3;
        _root.Add(_skipHint);
    }

    private void BuildLineupUi()
    {
        // Arena floor glow.
        var floor = new VisualElement { pickingMode = PickingMode.Ignore };
        floor.style.position = Position.Absolute;
        floor.style.left = 0; floor.style.right = 0; floor.style.bottom = 0; floor.style.height = 290;
        floor.style.backgroundColor = StageDark;
        floor.style.borderTopWidth = 3;
        floor.style.borderTopColor = A(ForkYellow, 0.35f);
        _stage.Add(floor);

        // Sweeping volumetric spotlights.
        _spotL = MakeSpot(new Color(0.24f, 0.84f, 1f, 0.28f), 260, -140, 560, 1280);
        _spotR = MakeSpot(new Color(1f, 0.50f, 0.08f, 0.28f), 1100, -140, 560, 1280);
        _spotTop = MakeSpot(new Color(1f, 0.90f, 0.65f, 0.20f), 680, -180, 580, 1260);
        _spotMvp = MakeSpot(new Color(1f, 0.84f, 0.25f, 0.44f), 620, -160, 700, 1280);
        _spotMvp.style.opacity = 0f;
        _stage.Add(_spotL); _stage.Add(_spotR); _stage.Add(_spotTop); _stage.Add(_spotMvp);

        // Broadcast top bar.
        var topBar = new VisualElement { pickingMode = PickingMode.Ignore };
        topBar.style.position = Position.Absolute;
        topBar.style.left = 0; topBar.style.right = 0; topBar.style.top = 0; topBar.style.height = 68;
        topBar.style.backgroundColor = Hex(0x0B0E17, 0.92f);
        topBar.style.borderBottomWidth = 3; topBar.style.borderBottomColor = ForkYellow;
        topBar.style.flexDirection = FlexDirection.Row;
        topBar.style.alignItems = Align.Center;
        topBar.style.paddingLeft = 40; topBar.style.paddingRight = 40;
        _stage.Add(topBar);

        var liveDot = new VisualElement { pickingMode = PickingMode.Ignore };
        liveDot.style.width = 16; liveDot.style.height = 16;
        liveDot.style.backgroundColor = LiveRed;
        liveDot.style.borderTopLeftRadius = 8; liveDot.style.borderTopRightRadius = 8;
        liveDot.style.borderBottomLeftRadius = 8; liveDot.style.borderBottomRightRadius = 8;
        liveDot.style.marginRight = 12;
        topBar.Add(liveDot);

        topBar.Add(MakeLabel("LIVE  ·  WAREHOUSE ARENA", 24, OffWhite, 4));
        var spacer = new VisualElement { pickingMode = PickingMode.Ignore };
        spacer.style.flexGrow = 1;
        topBar.Add(spacer);
        topBar.Add(MakeLabel("SHIFT MVP COUNTDOWN", 22, ForkYellow, 4));

        // Intro hype banner.
        _introBanner = new VisualElement { pickingMode = PickingMode.Ignore };
        Fill(_introBanner);
        _introBanner.style.alignItems = Align.Center;
        _introBanner.style.justifyContent = Justify.Center;
        var introTop = MakeLabel("LADIES & GENTLEMEN", 34, ForkYellow, 10);
        var introMain = MakeLabel("YOUR STARTING LINEUP", 92, OffWhite, 6);
        introMain.style.textShadow = new TextShadow { offset = new Vector2(0, 8), blurRadius = 22, color = A(PopOrange, 0.65f) };
        _introBanner.Add(introTop);
        _introBanner.Add(introMain);
        _stage.Add(_introBanner);

        // Pedestal ring.
        _pedestal = new VisualElement { pickingMode = PickingMode.Ignore };
        _pedestal.style.position = Position.Absolute;
        _pedestal.style.left = 680; _pedestal.style.top = 770;
        _pedestal.style.width = 560; _pedestal.style.height = 84;
        _pedestal.style.borderTopLeftRadius = 280; _pedestal.style.borderTopRightRadius = 280;
        _pedestal.style.borderBottomLeftRadius = 280; _pedestal.style.borderBottomRightRadius = 280;
        _pedestal.style.backgroundColor = A(ForkYellow, 0.16f);
        _pedestal.style.borderTopWidth = 6; _pedestal.style.borderBottomWidth = 6;
        _pedestal.style.borderLeftWidth = 6; _pedestal.style.borderRightWidth = 6;
        _pedestal.style.borderTopColor = ForkYellow; _pedestal.style.borderBottomColor = PopOrange;
        _pedestal.style.borderLeftColor = ForkYellow; _pedestal.style.borderRightColor = PopOrange;
        _pedestal.style.opacity = 0f;
        _stage.Add(_pedestal);

        // Performer showcase card host.
        _cardHost = new VisualElement { pickingMode = PickingMode.Ignore };
        Fill(_cardHost);
        _cardHost.style.alignItems = Align.Center;
        _cardHost.style.justifyContent = Justify.Center;
        _stage.Add(_cardHost);

        _cardBox = new VisualElement { pickingMode = PickingMode.Ignore };
        _cardBox.style.width = 430; _cardBox.style.height = 510;
        _cardBox.style.marginTop = -40;
        _cardBox.style.backgroundColor = Hex(0x131826, 0.94f);
        _cardBox.style.borderTopWidth = 6; _cardBox.style.borderBottomWidth = 6;
        _cardBox.style.borderLeftWidth = 6; _cardBox.style.borderRightWidth = 6;
        _cardBox.style.borderTopLeftRadius = 22; _cardBox.style.borderTopRightRadius = 22;
        _cardBox.style.borderBottomLeftRadius = 22; _cardBox.style.borderBottomRightRadius = 22;
        _cardBox.style.alignItems = Align.Center;
        _cardBox.style.paddingTop = 26;
        _cardBox.style.opacity = 0f;
        _cardHost.Add(_cardBox);

        _rankLabel = MakeLabel("#5", 52, ForkYellow, 6);
        _cardBox.Add(_rankLabel);

        // MVP Crown.
        _crown = new VisualElement { pickingMode = PickingMode.Ignore };
        _crown.style.width = 96; _crown.style.height = 36;
        _crown.style.backgroundColor = MvpGold;
        _crown.style.marginTop = 4;
        _crown.style.borderTopLeftRadius = 6; _crown.style.borderTopRightRadius = 6;
        _crown.style.display = DisplayStyle.None;
        _cardBox.Add(_crown);

        // Stylized athlete/worker silhouette.
        var fig = new VisualElement { pickingMode = PickingMode.Ignore };
        fig.style.width = 220; fig.style.height = 300;
        fig.style.marginTop = 18;
        fig.style.alignItems = Align.Center;
        _cardBox.Add(fig);

        _silhouetteHat = new VisualElement { pickingMode = PickingMode.Ignore };
        _silhouetteHat.style.width = 112; _silhouetteHat.style.height = 42;
        _silhouetteHat.style.backgroundColor = ForkYellow;
        _silhouetteHat.style.borderTopLeftRadius = 56; _silhouetteHat.style.borderTopRightRadius = 56;
        _silhouetteHat.style.borderBottomLeftRadius = 6; _silhouetteHat.style.borderBottomRightRadius = 6;
        fig.Add(_silhouetteHat);

        var head = new VisualElement { pickingMode = PickingMode.Ignore };
        head.style.width = 86; head.style.height = 86;
        head.style.marginTop = -8;
        head.style.backgroundColor = Hex(0x2B3345);
        head.style.borderTopLeftRadius = 43; head.style.borderTopRightRadius = 43;
        head.style.borderBottomLeftRadius = 43; head.style.borderBottomRightRadius = 43;
        fig.Add(head);

        _silhouetteBody = new VisualElement { pickingMode = PickingMode.Ignore };
        _silhouetteBody.style.width = 176; _silhouetteBody.style.height = 170;
        _silhouetteBody.style.marginTop = 8;
        _silhouetteBody.style.backgroundColor = Hex(0x1E2534);
        _silhouetteBody.style.borderTopLeftRadius = 44; _silhouetteBody.style.borderTopRightRadius = 44;
        _silhouetteBody.style.alignItems = Align.Center;
        _silhouetteBody.style.justifyContent = Justify.Center;
        fig.Add(_silhouetteBody);

        _silhouetteVest = new VisualElement { pickingMode = PickingMode.Ignore };
        _silhouetteVest.style.width = 132; _silhouetteVest.style.height = 128;
        _silhouetteVest.style.backgroundColor = PopOrange;
        _silhouetteVest.style.borderTopLeftRadius = 18; _silhouetteVest.style.borderTopRightRadius = 18;
        _silhouetteVest.style.alignItems = Align.Center;
        _silhouetteVest.style.justifyContent = Justify.Center;
        _silhouetteBody.Add(_silhouetteVest);

        var stripe = new VisualElement { pickingMode = PickingMode.Ignore };
        stripe.style.width = 132; stripe.style.height = 16;
        stripe.style.backgroundColor = A(OffWhite, 0.72f);
        _silhouetteVest.Add(stripe);

        // MVP flash banner above card.
        _mvpBanner = MakeLabel("MOST VALUABLE FORKER", 44, MvpGold, 10);
        _mvpBanner.style.position = Position.Absolute;
        _mvpBanner.style.top = 112;
        _mvpBanner.style.left = 0; _mvpBanner.style.right = 0;
        _mvpBanner.style.unityTextAlign = TextAnchor.MiddleCenter;
        _mvpBanner.style.textShadow = new TextShadow { offset = new Vector2(0, 4), blurRadius = 18, color = A(MvpGold, 0.75f) };
        _mvpBanner.style.opacity = 0f;
        _stage.Add(_mvpBanner);

        // Broadcast lower-third stat card.
        _lowerThird = new VisualElement { pickingMode = PickingMode.Ignore };
        _lowerThird.style.position = Position.Absolute;
        _lowerThird.style.left = 86; _lowerThird.style.bottom = 118;
        _lowerThird.style.width = 660;
        _lowerThird.style.backgroundColor = Hex(0x0B0F1A, 0.94f);
        _lowerThird.style.borderLeftWidth = 10; _lowerThird.style.borderLeftColor = ForkYellow;
        _lowerThird.style.paddingLeft = 26; _lowerThird.style.paddingRight = 26;
        _lowerThird.style.paddingTop = 18; _lowerThird.style.paddingBottom = 18;
        _lowerThird.style.opacity = 0f;
        _stage.Add(_lowerThird);

        _roleLabel = MakeLabel("ORDER SELECTOR", 20, OffWhite, 4);
        _roleLabel.style.alignSelf = Align.FlexStart;
        _roleLabel.style.paddingLeft = 10; _roleLabel.style.paddingRight = 10;
        _roleLabel.style.paddingTop = 4; _roleLabel.style.paddingBottom = 4;
        _lowerThird.Add(_roleLabel);

        _nameLabel = MakeLabel("TUG DUDLEY", 56, OffWhite, 2);
        _nameLabel.style.marginTop = 6;
        _lowerThird.Add(_nameLabel);

        var statsRow = new VisualElement { pickingMode = PickingMode.Ignore };
        statsRow.style.flexDirection = FlexDirection.Row;
        statsRow.style.alignItems = Align.FlexEnd;
        statsRow.style.marginTop = 8;
        _lowerThird.Add(statsRow);

        _tasksLabel = MakeLabel("0", 62, ForkYellow, 1);
        statsRow.Add(_tasksLabel);
        var tasksUnit = MakeLabel("WQ TASKS COMPLETED", 22, A(OffWhite, 0.78f), 3);
        tasksUnit.style.marginLeft = 14; tasksUnit.style.marginBottom = 10;
        statsRow.Add(tasksUnit);

        _scoreLabel = MakeLabel("SCORE 0", 20, A(CyanSpot, 0.9f), 3);
        _scoreLabel.style.marginTop = 4;
        _lowerThird.Add(_scoreLabel);

        // Bottom broadcast crawl ticker.
        var crawlBar = new VisualElement { pickingMode = PickingMode.Ignore };
        crawlBar.style.position = Position.Absolute;
        crawlBar.style.left = 0; crawlBar.style.right = 0; crawlBar.style.bottom = 0; crawlBar.style.height = 56;
        crawlBar.style.backgroundColor = Hex(0x090C14, 0.95f);
        crawlBar.style.borderTopWidth = 2; crawlBar.style.borderTopColor = A(OffWhite, 0.25f);
        crawlBar.style.overflow = Overflow.Hidden;
        crawlBar.style.justifyContent = Justify.Center;
        _stage.Add(crawlBar);

        _crawlText = MakeLabel("   ★ TONIGHT'S LINEUP: TOP 5 WORK QUEUE FINISHERS   ★   ZERO PALLETS DROPPED (PROBABLY)   ★   WHO WILL TAKE HOME MVP?!   ★   ", 22, ForkYellow, 4);
        _crawlText.style.whiteSpace = WhiteSpace.NoWrap;
        crawlBar.Add(_crawlText);
    }

    private void BuildRatUi()
    {
        _ratStage = new VisualElement { pickingMode = PickingMode.Ignore };
        Fill(_ratStage);
        _ratStage.style.backgroundColor = Hex(0x05060A);
        _stage.Add(_ratStage);

        // Lonely narrow spotlight.
        _ratSpot = MakeSpot(new Color(1f, 0.90f, 0.65f, 0.34f), 640, -140, 640, 1180);
        _ratStage.Add(_ratSpot);

        // Wooden empty stage floor.
        var wood = new VisualElement { pickingMode = PickingMode.Ignore };
        wood.style.position = Position.Absolute;
        wood.style.left = 260; wood.style.right = 260; wood.style.bottom = 0; wood.style.height = 290;
        wood.style.backgroundColor = Hex(0x2B2118);
        wood.style.borderTopWidth = 6; wood.style.borderTopColor = Hex(0x4E3C2B);
        _ratStage.Add(wood);

        // Rat character container.
        _ratRoot = new VisualElement { pickingMode = PickingMode.Ignore };
        _ratRoot.style.position = Position.Absolute;
        _ratRoot.style.left = 820; _ratRoot.style.top = 600;
        _ratRoot.style.width = 280; _ratRoot.style.height = 220;
        _ratStage.Add(_ratRoot);

        // Tail.
        _ratTail = new VisualElement { pickingMode = PickingMode.Ignore };
        _ratTail.style.position = Position.Absolute;
        _ratTail.style.left = -82; _ratTail.style.top = 152;
        _ratTail.style.width = 110; _ratTail.style.height = 14;
        _ratTail.style.backgroundColor = Hex(0xB58A8A);
        _ratTail.style.borderTopLeftRadius = 8; _ratTail.style.borderBottomLeftRadius = 8;
        _ratTail.style.transformOrigin = new TransformOrigin(new Length(100, LengthUnit.Percent), new Length(50, LengthUnit.Percent));
        _ratRoot.Add(_ratTail);

        // Body.
        var body = new VisualElement { pickingMode = PickingMode.Ignore };
        body.style.position = Position.Absolute;
        body.style.left = 26; body.style.top = 92;
        body.style.width = 136; body.style.height = 104;
        body.style.backgroundColor = Hex(0x6E737E);
        body.style.borderTopLeftRadius = 60; body.style.borderTopRightRadius = 60;
        body.style.borderBottomLeftRadius = 38; body.style.borderBottomRightRadius = 38;
        _ratRoot.Add(body);

        // Head group.
        _ratHead = new VisualElement { pickingMode = PickingMode.Ignore };
        _ratHead.style.position = Position.Absolute;
        _ratHead.style.left = 74; _ratHead.style.top = 24;
        _ratHead.style.width = 120; _ratHead.style.height = 98;
        _ratRoot.Add(_ratHead);

        _ratEarL = MakeEar(8, -14);
        _ratEarR = MakeEar(68, -14);
        _ratHead.Add(_ratEarL);
        _ratHead.Add(_ratEarR);

        var skull = new VisualElement { pickingMode = PickingMode.Ignore };
        skull.style.position = Position.Absolute;
        skull.style.left = 0; skull.style.top = 10;
        skull.style.width = 112; skull.style.height = 84;
        skull.style.backgroundColor = Hex(0x7B818E);
        skull.style.borderTopLeftRadius = 44; skull.style.borderTopRightRadius = 48;
        skull.style.borderBottomLeftRadius = 38; skull.style.borderBottomRightRadius = 42;
        _ratHead.Add(skull);

        var eyeL = MakeEye(36, 30);
        var eyeR = MakeEye(66, 30);
        skull.Add(eyeL);
        skull.Add(eyeR);

        var nose = new VisualElement { pickingMode = PickingMode.Ignore };
        nose.style.position = Position.Absolute;
        nose.style.left = 98; nose.style.top = 42;
        nose.style.width = 20; nose.style.height = 16;
        nose.style.backgroundColor = Hex(0xF09EA7);
        nose.style.borderTopLeftRadius = 10; nose.style.borderTopRightRadius = 10;
        nose.style.borderBottomLeftRadius = 10; nose.style.borderBottomRightRadius = 10;
        skull.Add(nose);

        // Waving paw.
        _ratPaw = new VisualElement { pickingMode = PickingMode.Ignore };
        _ratPaw.style.position = Position.Absolute;
        _ratPaw.style.left = 140; _ratPaw.style.top = 122;
        _ratPaw.style.width = 26; _ratPaw.style.height = 54;
        _ratPaw.style.backgroundColor = Hex(0xC9A7A7);
        _ratPaw.style.borderTopLeftRadius = 13; _ratPaw.style.borderTopRightRadius = 13;
        _ratPaw.style.borderBottomLeftRadius = 10; _ratPaw.style.borderBottomRightRadius = 10;
        _ratPaw.style.transformOrigin = new TransformOrigin(new Length(50, LengthUnit.Percent), new Length(100, LengthUnit.Percent));
        _ratRoot.Add(_ratPaw);

        // Striped popcorn bucket sitting in front.
        _ratPopcornBucket = new VisualElement { pickingMode = PickingMode.Ignore };
        _ratPopcornBucket.style.position = Position.Absolute;
        _ratPopcornBucket.style.left = 980; _ratPopcornBucket.style.top = 690;
        _ratPopcornBucket.style.width = 96; _ratPopcornBucket.style.height = 110;
        _ratPopcornBucket.style.backgroundColor = Hex(0xD9382E);
        _ratPopcornBucket.style.borderTopWidth = 10; _ratPopcornBucket.style.borderTopColor = OffWhite;
        _ratPopcornBucket.style.borderBottomLeftRadius = 10; _ratPopcornBucket.style.borderBottomRightRadius = 10;
        _ratStage.Add(_ratPopcornBucket);

        for (int i = 0; i < 4; i++)
        {
            var puff = new VisualElement { pickingMode = PickingMode.Ignore };
            puff.style.position = Position.Absolute;
            puff.style.left = 6 + i * 20; puff.style.top = -22 + (i % 2) * 5;
            puff.style.width = 28; puff.style.height = 24;
            puff.style.backgroundColor = Hex(0xFFE78A);
            puff.style.borderTopLeftRadius = 12; puff.style.borderTopRightRadius = 12;
            puff.style.borderBottomLeftRadius = 10; puff.style.borderBottomRightRadius = 10;
            _ratPopcornBucket.Add(puff);
        }

        _ratCaption = MakeLabel("ROSTER: EMPTY", 32, A(OffWhite, 0.55f), 8);
        _ratCaption.style.position = Position.Absolute;
        _ratCaption.style.left = 0; _ratCaption.style.right = 0; _ratCaption.style.bottom = 140;
        _ratCaption.style.unityTextAlign = TextAnchor.MiddleCenter;
        _ratStage.Add(_ratCaption);
    }

    private VisualElement MakeEar(float x, float y)
    {
        var ear = new VisualElement { pickingMode = PickingMode.Ignore };
        ear.style.position = Position.Absolute;
        ear.style.left = x; ear.style.top = y;
        ear.style.width = 42; ear.style.height = 42;
        ear.style.backgroundColor = Hex(0x6E737E);
        ear.style.borderTopLeftRadius = 21; ear.style.borderTopRightRadius = 21;
        ear.style.borderBottomLeftRadius = 21; ear.style.borderBottomRightRadius = 21;
        ear.style.alignItems = Align.Center; ear.style.justifyContent = Justify.Center;
        var inner = new VisualElement { pickingMode = PickingMode.Ignore };
        inner.style.width = 24; inner.style.height = 24;
        inner.style.backgroundColor = Hex(0xE89CA8);
        inner.style.borderTopLeftRadius = 12; inner.style.borderTopRightRadius = 12;
        inner.style.borderBottomLeftRadius = 12; inner.style.borderBottomRightRadius = 12;
        ear.Add(inner);
        return ear;
    }

    private VisualElement MakeEye(float x, float y)
    {
        var e = new VisualElement { pickingMode = PickingMode.Ignore };
        e.style.position = Position.Absolute;
        e.style.left = x; e.style.top = y;
        e.style.width = 14; e.style.height = 14;
        e.style.backgroundColor = Color.black;
        e.style.borderTopLeftRadius = 7; e.style.borderTopRightRadius = 7;
        e.style.borderBottomLeftRadius = 7; e.style.borderBottomRightRadius = 7;
        return e;
    }

    private VisualElement MakeSpot(Color tint, float left, float top, float width, float height)
    {
        var el = new VisualElement { pickingMode = PickingMode.Ignore };
        el.style.position = Position.Absolute;
        el.style.left = left; el.style.top = top;
        el.style.width = width; el.style.height = height;
        el.style.backgroundImage = new StyleBackground(_coneTex);
        el.style.unityBackgroundImageTintColor = tint;
        el.style.transformOrigin = new TransformOrigin(new Length(50, LengthUnit.Percent), new Length(0, LengthUnit.Percent));
        return el;
    }

    private Label MakeLabel(string text, int size, Color color, float letterSpacing = 0f)
    {
        var l = new Label(text) { pickingMode = PickingMode.Ignore };
        l.style.fontSize = size;
        l.style.color = color;
        l.style.letterSpacing = letterSpacing;
        if (_font.value.font != null || _font.value.fontAsset != null) l.style.unityFontDefinition = _font;
        return l;
    }

    private static void Fill(VisualElement el)
    {
        el.style.position = Position.Absolute;
        el.style.left = 0; el.style.right = 0; el.style.top = 0; el.style.bottom = 0;
    }

    private static Color GetRoleColor(EmployeeRole role) => role switch
    {
        EmployeeRole.DockStockerOperator => PopOrange,
        EmployeeRole.ReachTruckOperator  => CyanSpot,
        EmployeeRole.OrderSelector       => ForkYellow,
        EmployeeRole.Receiver            => Hex(0x52FF9C),
        EmployeeRole.SanitationPorter    => Hex(0xB88CFF),
        _                                => OffWhite,
    };

    // ─────────────────────────────────────────────────────────────────────────
    // Procedural Textures & Audio
    // ─────────────────────────────────────────────────────────────────────────

    private void BuildTextures()
    {
        _coneTex = Track(MakeConeTexture(128, 256));
        _glowTex = Track(MakeRadialTexture(128, 2.2f));
        _smokeTex = Track(MakeRadialTexture(96, 1.45f));
        _dotTex = Track(MakeRadialTexture(64, 2.0f));
    }

    private void BuildAudio()
    {
        if (_isRatMode)
        {
            _windClip = Track(StartupCinematicAudio.CreateWhistlingWind());
            _crunchClip = Track(StartupCinematicAudio.CreatePopcornCrunch());
            _scurryClip = Track(StartupCinematicAudio.CreateRatScurry());
        }
        else
        {
            _crowdClip = Track(StartupCinematicAudio.CreateCrowdCheer());
            _hitClip = Track(StartupCinematicAudio.CreateWhooshHit(false));
            _mvpHitClip = Track(StartupCinematicAudio.CreateWhooshHit(true));
            _fanfareClip = Track(StartupCinematicAudio.CreateMvpFanfare());
            _announcerClips = new[]
            {
                Track(StartupCinematicAudio.CreateAnnouncerBurst(1.45f, 11)),
                Track(StartupCinematicAudio.CreateAnnouncerBurst(1.50f, 23)),
                Track(StartupCinematicAudio.CreateAnnouncerBurst(1.55f, 37)),
                Track(StartupCinematicAudio.CreateAnnouncerBurst(1.60f, 53)),
                Track(StartupCinematicAudio.CreateAnnouncerBurst(1.95f, 99)),
            };
        }
    }

    private Texture2D Track(Texture2D t) { _textures.Add(t); return t; }
    private AudioClip Track(AudioClip c) { _clips.Add(c); return c; }

    private static Texture2D MakeConeTexture(int w, int h)
    {
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < h; y++)
        {
            float v = y / (float)(h - 1); // 0 bottom, 1 top apex
            float halfWidth = Mathf.Lerp(0.49f, 0.06f, v);
            float vertical = Mathf.Pow(v, 0.72f) * Mathf.Clamp01((1f - v) * 4.5f + 0.3f);
            for (int x = 0; x < w; x++)
            {
                float u = Mathf.Abs(x / (float)(w - 1) - 0.5f);
                float edge = 1f - Mathf.Clamp01(u / halfWidth);
                float alpha = edge * edge * vertical;
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
            }
        }
        tex.Apply();
        return tex;
    }

    private static Texture2D MakeRadialTexture(int size, float power)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = (x / (float)(size - 1)) * 2f - 1f;
                float dy = (y / (float)(size - 1)) * 2f - 1f;
                float d = Mathf.Clamp01(Mathf.Sqrt(dx * dx + dy * dy));
                float a = Mathf.Pow(1f - d, power);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        }
        tex.Apply();
        return tex;
    }

    private static float EaseOutCubic(float t) { t = 1f - Mathf.Clamp01(t); return 1f - t * t * t; }
    private static float EaseOutBack(float t, float s = 1.6f) { t = Mathf.Clamp01(t) - 1f; return 1f + (s + 1f) * t * t * t + s * t * t; }
}
