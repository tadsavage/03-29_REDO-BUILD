using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// What a worker does with their hands and a chair (Tad, 2026-12-13). Added to an employee on demand.
///
/// BREAK (started by <see cref="BreakService"/> once they reach the break room):
///  - Smokers (about 4 in 10, fixed per person) light a cigarette made out of thin air: a white stick with a glowing red tip.
///    Every few seconds they take a drag (hand to mouth, the tip flares) and a puff of smoke comes out of their mouth.
///  - Most grab a free coffee mug first (one each, first come first served), carry it and sip from it.
///  - Then they sit in the nearest free chair (one person per chair, first come first served); with none free they stand at their spot.
///  - The first sip and the first drag of a break each give a burst of energy: fatigue -1 and an "!!" bubble.
///  - End of break (<see cref="TryWrapUp"/>): the cigarette is put out (destroyed), they stand up and carry the mug back to the exact
///    place they took it from, and only then go back to work. Any other end (<see cref="Abort"/>) snaps the mug home at once.
///
/// DESK (the Buyer, from <see cref="BuyerService"/>): <see cref="SitAtDesk"/> sits her in her office chair, the monitor glows blue,
/// her hands type on the keyboard and every few seconds her right hand goes to the mouse and moves it.
///
/// THE POSE (procedural, layered on the Animator in LateUpdate like <see cref="BodyLean"/>): sitting plays the staff controllers'
/// existing "Drive_Sit" state (DriveStyle = 1) and moves the hips onto the seat; each arm is a two-bone IK to a point in front of the
/// body (lap, mug, mouth, keyboard, mouse). The NavMeshAgent stays on and stands where they stopped; only the body is moved onto the chair.
/// </summary>
[DefaultExecutionOrder(1000)]
public partial class BreakActivity : MonoBehaviour
{
    public const float SmokerShare = 0.4f;
    public const float CoffeeChance = 0.8f;

    private enum Mode { None, Break, Desk, Guest }
    private enum Step { Idle, LightUp, ToMug, ReachMug, ToChair, Settled, ToMugHome, PlaceMug, Lying, Dancing, Vending }
    private enum Hand { None, Lap, HoldMug, Sip, HoldCig, Drag, Type, Mouse, Reach, Press }

    private EmployeeIdentity _e;
    private AiNavigation _nav;
    private NavMeshAgent _agent;
    private Mode _mode;
    private Step _step;

    // Break
    private BreakRoom _room;
    private Transform _spot;
    private BreakMug _mug;
    private Transform _cig;
    private bool _sipped, _dragged;
    private float _nextSip, _sipLeft, _nextDrag, _dragLeft, _puffAt = -1f;
    private Action _onWrapped;

    // Chair
    private Seat _seat;
    private float _sit;             // 0 standing .. 1 seated (blend)
    private bool _wantSit;
    private Vector3 _sitRootPos;    // where the agent stood when they sat down: if it walks off, they stand up

    // Desk
    private BuyerOffice _office;
    private float _nextMouse, _mouseLeft;

    // Walking
    private Vector3 _walkTarget;
    private float _walkSince;
    private bool _walkArrived;
    private float _reachLeft;

    // Pose
    private Hand _right, _left;
    private float _wR, _wL;
    private Vector3 _tR, _tL;      // smoothed IK targets in the ROOT's local space
    private bool _tRSet, _tLSet;
    private Animator[] _anims;
    private Animator _visible;
    private float _phase;

    // ── public API ──────────────────────────────────────────────────────────────────────────────────────────

    public static BreakActivity For(EmployeeIdentity e)
    {
        if (e == null) return null;
        var a = e.GetComponent<BreakActivity>();
        return a != null ? a : e.gameObject.AddComponent<BreakActivity>();
    }

    public static BreakActivity Get(EmployeeIdentity e) => e != null ? e.GetComponent<BreakActivity>() : null;

    /// <summary>True while this component decides where the worker faces (seated, or walking to a mug / chair).</summary>
    public bool OwnsFacing => _mode != Mode.None && (_sit > 0f || _step == Step.ToMug || _step == Step.ToChair || _step == Step.ToMugHome || _step == Step.ReachMug || _step == Step.PlaceMug || _step == Step.Vending);
    /// <summary>On the way to a mug, a chair or the vending machine: the walk turns the body (AgentAnimation). With nobody turning it, they went sideways
    /// at a third of the speed (2026-12-24).</summary>
    public bool WalkingOver => _sit <= 0f && (_step == Step.ToMug || _step == Step.ToChair || _step == Step.ToMugHome || _step == Step.Vending)
        && Flat(transform.position, _walkTarget) > 0.8f && !_walkArrived;
    public bool IsSeated => _seat != null && _sit > 0.5f;
    /// <summary>On a break or at the desk: this component poses the body (mood clips stay off).</summary>
    public bool Busy => _mode != Mode.None;
    /// <summary>Playing the Mixamo "Smoking" routine at the start of a break (pack out, light up): the clip owns the body.</summary>
    public bool LightingUp => _mode == Mode.Break && _step == Step.LightUp;

    // Light-up routine (2026-12-15)
    private float _lightLeft;
    private Transform _lightHand;          // the hand the cigarette is in during the routine (the first one to reach the mouth)
    private bool _handAtMouth;
    private float _handAtMouthFor;
    /// <summary>Flat out on the floor for an hour (the player sent them, 2026-12-22): a looping clip owns the body.</summary>
    public bool Dancing => _mode == Mode.Break && _step == Step.Dancing;
    public bool Lying => _mode == Mode.Break && _step == Step.Lying;
    public bool AtDesk => _mode == Mode.Desk;

    private void Awake()
    {
        _e = GetComponent<EmployeeIdentity>();
        _nav = GetComponent<AiNavigation>();
        _agent = GetComponent<NavMeshAgent>();
        _phase = UnityEngine.Random.value * 10f;
    }

    private void OnDisable() => Abort();
    private void OnDestroy() => Abort();

    /// <summary>Arrived in the break room: smoke, fetch a mug, find a chair.</summary>
    public void BeginBreak(BreakRoom room, Transform spot, BreakKind kind = BreakKind.Normal)
    {
        Abort();
        if (room == null) return;
        _mode = Mode.Break;
        _room = room; _spot = spot;
        _sipped = _dragged = false;
        _vendTried = kind != BreakKind.Normal;

        if (kind == BreakKind.LieDown && TryLieDown()) return;
        if (kind == BreakKind.Coffee) { FetchMugOrSit(1f); return; }
        if (kind == BreakKind.Party || (kind == BreakKind.Pizza && UnityEngine.Random.value < 0.35f)) { StandStill(); _step = Step.Dancing; return; }
        if (kind == BreakKind.Normal && IsSmoker(_e))
        {
            _cig = BreakProps.MakeCigarette();
            _nextDrag = Time.time + UnityEngine.Random.Range(1.5f, 3f);
            if (TryStartLightUp()) return;
        }
        FetchMugOrSit();
    }

    /// <summary>Standing where they stopped, they play the whole "Smoking" clip once: pack out, light up, first drags.
    /// The cigarette stays hidden until a hand first reaches the mouth (the lighter / first drag), then rides in that hand.</summary>
    private bool TryStartLightUp()
    {
        var clip = MoodClipLibrary.Pick(MoodClipKind.LightUp);
        if (clip == null) return false;
        _lightLeft = Mathf.Clamp(clip.length, 3f, 18f);
        if (!MoodClipPlayer.For(this).Play(clip, _lightLeft)) return false;
        // Stand still for the routine: a worker still coasting from the walk in slid across the room while the clip played (2026-12-15).
        StandStill();
        _step = Step.LightUp;
        _right = _left = Hand.None;
        _lightHand = null; _handAtMouth = false; _handAtMouthFor = 0f;
        if (_cig != null) _cig.gameObject.SetActive(false);
        if (!Hanging) FireService.Cigarette(_e, _room != null ? 1f : 2.5f);   // now and then one ends up in the wrong bin
        return true;
    }

    /// <summary>No work, so they sit around (<see cref="HangoutService"/>). Looks like a break but is none: no energy, no snacks, no fire risk, until <see cref="Abort"/>.</summary>
    public bool Hanging { get; private set; }

    public void HangIn(BreakRoom room, Transform spot)
    {
        Abort();
        if (room == null) return;
        Hanging = true;
        _mode = Mode.Break;
        _room = room; _spot = spot;
        _vendTried = true;
        if (HangLightUp()) return;
        FetchMugOrSit(0.35f);
    }

    /// <summary>One after the other, standing where they are, until <see cref="Abort"/>.</summary>
    public void HangSmoke()
    {
        Abort();
        Hanging = true;
        _mode = Mode.Break;
        _vendTried = true;
        if (!HangLightUp()) _step = Step.Settled;
    }

    private bool HangLightUp()
    {
        if (!IsSmoker(_e)) return false;
        _cig = BreakProps.MakeCigarette();
        _nextDrag = Time.time + UnityEngine.Random.Range(1.5f, 3f);
        return TryStartLightUp();
    }

    /// <summary>One cigarette right here, where it is not allowed (<see cref="OfficeSmoking"/>), until <see cref="Abort"/>.</summary>
    public bool SmokeHere()
    {
        Abort();
        _mode = Mode.Break;
        _cig = BreakProps.MakeCigarette();
        _nextDrag = Time.time + UnityEngine.Random.Range(1.5f, 3f);
        if (TryStartLightUp()) return true;
        Abort();
        return false;
    }

    /// <summary>Hurt: down on their back where they are until <see cref="Abort"/> (<see cref="AmbulanceService"/>).</summary>
    public bool LieHurt()
    {
        Abort();
        _mode = Mode.Break;
        if (TryLieDown()) return true;
        _mode = Mode.None;
        return false;
    }

    /// <summary>Which way the feet point while lying (turned along with a stretcher).</summary>
    public void PointToes(Vector3 dir) { dir.y = 0f; if (Lying && dir.sqrMagnitude > 0.001f) _lieToes = dir.normalized; }

    private bool TryLieDown()
    {
        if (!PlayLying()) return false;
        StandStill();
        _lieToes = transform.forward;
        if (_agent != null) BreakRoom.LieRoom(transform.position, new NavMeshQueryFilter { agentTypeID = _agent.agentTypeID, areaMask = _agent.areaMask }, out _lieToes);
        _step = Step.Lying;
        _right = _left = Hand.None;
        return true;
    }

    private bool PlayLying()
    {
        var clip = MoodClipLibrary.Named("Laying Idle");
        if (clip == null) clip = MoodClipLibrary.Pick(MoodClipKind.Nap);
        return clip != null && MoodClipPlayer.For(this).Play(clip, 100000f, footIK: false);   // Abort ends it
    }

    private void StandStill()
    {
        _nav?.CancelSeekPosition();
        if (_agent != null && _agent.isActiveAndEnabled && _agent.isOnNavMesh) { _agent.ResetPath(); _agent.velocity = Vector3.zero; }
    }

    private void FetchMugOrSit(float coffeeChance = CoffeeChance)
    {
        if (_room == null) { _step = Step.Settled; return; }
        if (TryVending()) return;
        if (UnityEngine.Random.value <= coffeeChance && _room.TryTakeMug(_e, transform.position, out _mug))
        {
            _nextSip = Time.time + UnityEngine.Random.Range(2f, 4f);
            WalkTo(_room.StandPointNear(_mug.HomeCenter), Step.ToMug);
            return;
        }
        GoToChair();
    }

    /// <summary>Break is over. Puts the cigarette out and stands up; with a mug in hand, carries it back first and calls
    /// <paramref name="done"/> once it is home (returns true). Returns false when there is nothing to carry back (all tidied already).</summary>
    public bool TryWrapUp(Action done)
    {
        if (_mode != Mode.Break) { Abort(); return false; }
        PutOutCigarette();
        StandUp();
        if (_mug == null || _room == null) { Abort(); return false; }
        _onWrapped = done;
        _right = Hand.HoldMug;
        _left = Hand.None;
        WalkTo(_room.StandPointNear(_mug.HomeCenter), Step.ToMugHome);
        return true;
    }

    /// <summary>Ends everything at once: cigarette gone, mug snapped home, chair freed, standing, desk screen off.</summary>
    public void Abort()
    {
        if (_step == Step.LightUp || _step == Step.Lying || _step == Step.Dancing) { var clips = GetComponent<MoodClipPlayer>(); if (clips != null) clips.Stop(true); }
        LeaveMachine(); DropSnack();
        PutOutCigarette();
        if (_mug != null) { _mug.SnapHome(); _mug = null; }
        if (_office != null) { _office.SetScreen(false); _office = null; }
        StandUp(instant: true);
        _mode = Mode.None; _step = Step.Idle; Hanging = false;
        _right = _left = Hand.None;
        _room = null; _spot = null; _onWrapped = null;
        _puffAt = -1f;
    }

    /// <summary>The Buyer sits at her desk and works on her computer. False when the chair is taken or missing.</summary>
    public bool SitAtDesk(BuyerOffice office)
    {
        if (office == null || office.Chair == null) return false;
        if (_mode == Mode.Desk && _office == office) return true;
        Abort();
        if (!office.Chair.TryClaim(_e)) return false;
        _mode = Mode.Desk;
        _office = office;
        _seat = office.Chair;
        SitDown();
        office.SetScreen(true);
        _nextMouse = Time.time + UnityEngine.Random.Range(2f, 5f);
        return true;
    }

    /// <summary>Across the desk from HR (2026-12-23): sits in this chair, hands free for the talking clips, until <see cref="Abort"/>.</summary>
    public bool SitAcross(Seat seat)
    {
        if (seat == null) return false;
        if (_mode == Mode.Guest && _seat == seat) return true;
        Abort();
        if (!seat.TryClaim(_e)) return false;
        _mode = Mode.Guest;
        _seat = seat;
        SitDown();
        return true;
    }

    public bool IsGuest => _mode == Mode.Guest;
    /// <summary>At the desk, but talking to somebody: hands off the keyboard.</summary>
    public bool Talking { get; set; }
    private bool Casual => _mode == Mode.Break || _mode == Mode.Guest;

    public void LeaveDesk() { if (_mode == Mode.Desk) Abort(); }

    /// <summary>Same person, same habit, every break.</summary>
    public static bool IsSmoker(EmployeeIdentity e)
    {
        string key = e != null && e.Record != null && !string.IsNullOrEmpty(e.Record.employeeGuid) ? e.Record.employeeGuid : (e != null ? e.name : "");
        uint h = 2166136261;
        foreach (char c in key) h = (h ^ c) * 16777619;
        return (h % 1000) / 1000f < SmokerShare;
    }

    // ── break steps ─────────────────────────────────────────────────────────────────────────────────────────

    private void GoToChair()
    {
        if (_room == null) { _step = Step.Settled; return; }
        var seat = _room.NearestFreeSeat(_e, transform.position);
        if (seat != null && seat.TryClaim(_e))
        {
            _seat = seat;
            WalkTo(_room.StandPointNear(seat.SeatPoint), Step.ToChair);
            return;
        }
        // No chair: back to the spot the break service gave them, and stand.
        if (_spot != null && Flat(transform.position, _spot.position) > 0.8f) WalkTo(_spot.position, Step.ToChair);
        else _step = Step.Settled;
    }

    private void WalkTo(Vector3 point, Step step)
    {
        _step = step;
        _walkSince = Time.time;
        _walkArrived = false;
        _walkTarget = point;
        if (_nav == null || _agent == null || !_agent.isActiveAndEnabled) { _walkArrived = true; return; }
        var filter = new NavMeshQueryFilter { agentTypeID = _agent.agentTypeID, areaMask = NavMesh.AllAreas };
        Vector3 floor = new Vector3(point.x, transform.position.y, point.z);
        if (NavMesh.SamplePosition(floor, out var hit, 1.5f, filter)) _walkTarget = hit.position;
        _nav.CancelSeekPosition();
        _nav.SetTaskBusy(true);
        _nav.SeekPosition(_walkTarget, () => _walkArrived = true);
    }

    /// <summary>Close enough to stop: the walk said so (and it is near), or the agent is at the point, or it gave up nearby.</summary>
    private bool Arrived(Vector3 goal, float near)
    {
        float d = Flat(transform.position, goal);
        if (d < 0.45f) return true;
        if (_walkArrived && d < near) return true;
        if (Time.time - _walkSince > 12f && d < near + 1f) return true;
        return false;
    }

    private bool WalkFailed => Time.time - _walkSince > 12f;

    private void Update()
    {
        if (_e == null || _mode == Mode.None) return;
        float now = Time.time;

        switch (_step)
        {
            case Step.LightUp:
                _right = _left = Hand.None;
                if ((_lightLeft -= Time.deltaTime) <= 0f)
                {
                    if (_cig != null) _cig.gameObject.SetActive(true);
                    _lightHand = null;
                    _dragged = true;   // the routine had the first drag
                    FetchMugOrSit();
                }
                break;
            case Step.Lying:
                if (!MoodClipPlayer.For(this).IsPlaying) PlayLying();   // something cut it: down again
                break;
            case Step.Dancing:
                var player = MoodClipPlayer.For(this);
                if (player.IsPlaying) break;
                var moves = MoodClipLibrary.Pick(UnityEngine.Random.value < 0.75f ? MoodClipKind.Happy : MoodClipKind.Celebrate);
                if (moves != null && !moves.name.Contains("Sitting")) player.Play(moves, moves.isLooping ? UnityEngine.Random.Range(5f, 9f) : moves.length);
                break;
            case Step.Vending:
                TickVending();
                break;
            case Step.ToMug:
                if (_mug == null) { GoToChair(); break; }
                if (Arrived(_walkTarget, 1.3f)) { _nav?.CancelSeekPosition(); _step = Step.ReachMug; _reachLeft = 0.6f; }
                else if (WalkFailed) { _mug.SnapHome(); _mug = null; GoToChair(); }
                break;
            case Step.ReachMug:
                _right = Hand.Reach;
                if (_mug != null) TurnToward(_mug.HomeCenter);
                if ((_reachLeft -= Time.deltaTime) <= 0f) { _right = Hand.HoldMug; GoToChair(); }
                break;
            case Step.ToChair:
                if (Arrived(_walkTarget, 1.4f))
                {
                    _nav?.CancelSeekPosition();
                    if (_seat != null) SitDown();
                    _step = Step.Settled;
                }
                else if (WalkFailed) { if (_seat != null) { _seat.Release(_e); _seat = null; } _step = Step.Settled; }
                break;
            case Step.ToMugHome:
                if (_mug == null) { FinishWrap(); break; }
                if (Arrived(_walkTarget, 1.3f) || WalkFailed) { _nav?.CancelSeekPosition(); _step = Step.PlaceMug; _reachLeft = 0.6f; }
                break;
            case Step.PlaceMug:
                _right = Hand.Reach;
                if (_mug != null) TurnToward(_mug.HomeCenter);
                if ((_reachLeft -= Time.deltaTime) <= 0f) FinishWrap();
                break;
        }

        if (_mode == Mode.Break && _step != Step.ToMugHome && _step != Step.PlaceMug && _step != Step.LightUp && _step != Step.Lying && _step != Step.Dancing && _step != Step.Vending) TickBreakHabits(now);
        if (_mode == Mode.Desk) TickDesk(now);
    }

    private void FinishWrap()
    {
        var cb = _onWrapped;
        _onWrapped = null;
        Abort();
        cb?.Invoke();
    }

    private void TickBreakHabits(float now)
    {
        bool reaching = _step == Step.ReachMug;

        // Coffee: sip every few seconds.
        if (_snack != null) TickSnack(now);
        else if (_mug != null && !reaching && _step != Step.ToMug)
        {
            if (_sipLeft > 0f) { _sipLeft -= Time.deltaTime; _right = Hand.Sip; if (_sipLeft <= 0f) _right = Hand.HoldMug; }
            else
            {
                _right = Hand.HoldMug;
                if (now >= _nextSip && _left != Hand.Drag)
                {
                    _sipLeft = 1.6f;
                    _nextSip = now + UnityEngine.Random.Range(5f, 9f);
                    if (!_sipped) { _sipped = true; EnergyBurst("coffee"); }
                }
            }
        }
        else if (!reaching && _right != Hand.Reach) _right = _sit > 0f ? Hand.Lap : Hand.None;

        // Cigarette: a drag every few seconds, the smoke comes out a moment after the hand comes down.
        if (_cig != null)
        {
            if (_dragLeft > 0f)
            {
                _dragLeft -= Time.deltaTime;
                _left = Hand.Drag;
                if (_dragLeft <= 0f) { _left = Hand.HoldCig; _puffAt = now + 0.55f; }
            }
            else
            {
                _left = Hand.HoldCig;
                if (now >= _nextDrag && _right != Hand.Sip)
                {
                    _dragLeft = 1.3f;
                    _nextDrag = now + UnityEngine.Random.Range(4.5f, 8f);
                    if (!_dragged) { _dragged = true; EnergyBurst("cigarette"); }
                }
            }
            if (_puffAt > 0f && now >= _puffAt) { _puffAt = -1f; if (TryMouth(out var mouth)) BreakProps.Puff(mouth, transform.forward); }
        }
        else _left = _sit > 0f ? Hand.Lap : Hand.None;
    }

    private void TickDesk(float now)
    {
        if (Talking) { _right = _left = Hand.None; _mouseLeft = 0f; return; }
        if (_mouseLeft > 0f)
        {
            _mouseLeft -= Time.deltaTime;
            _right = Hand.Mouse;
            float t = now * 2.3f + _phase;
            _office?.NudgeMouse(transform.right * (Mathf.Sin(t) * 0.035f) + transform.forward * (Mathf.Sin(t * 1.7f) * 0.025f));
            if (_mouseLeft <= 0f) { _right = Hand.Type; _office?.NudgeMouse(Vector3.zero); }
        }
        else
        {
            _right = Hand.Type;
            if (now >= _nextMouse) { _mouseLeft = UnityEngine.Random.Range(1.5f, 3.2f); _nextMouse = now + UnityEngine.Random.Range(4f, 9f); }
        }
        _left = Hand.Type;
    }

    /// <summary>Coffee or a smoke perks them up: fatigue -1 and an excited bubble. Once per kind per break.</summary>
    private void EnergyBurst(string what)
    {
        if (Hanging) return;
        var r = _e != null ? _e.Record : null;
        if (r != null) r.fatigue = Mathf.Max(0f, r.fatigue - 1f);
        if (what == "coffee" && TryMouth(out var head))
        {
            // Something to catch the eye: sparks + a glowing ring + a floating "FATIGUE -1" over the head.
            Vector3 top = head + Vector3.up * 0.25f;
            BreakProps.EnergyBurst(top, transform.position.y);
            FloatingMoneyText.ShowText(top + Vector3.up * 0.3f, "FATIGUE -1", new Color(0.35f, 1f, 0.45f), 4.5f);
        }
        var bubble = GetComponentInChildren<EmoteBubble>();
        if (bubble != null && bubble.isActiveAndEnabled) bubble.Play(EmoteLibrary.Get("emote_exclamations"), 1.6f);
    }

    private void PutOutCigarette()
    {
        if (_cig != null) Destroy(_cig.gameObject);
        _cig = null;
        _dragLeft = 0f;
    }

    // ── sitting ─────────────────────────────────────────────────────────────────────────────────────────────

    private void SitDown()
    {
        if (_seat == null) return;
        _wantSit = true;
        _sitRootPos = transform.position;
        // Stop dead: the agent was still gliding to its stand point, and a drift of half a metre read as "walked off" below,
        // so the worker stood up again at once and never stayed in the chair (Tad, 2026-12-13).
        if (_agent != null && _agent.isActiveAndEnabled && _agent.isOnNavMesh) { _agent.ResetPath(); _agent.velocity = Vector3.zero; }
        SetDriveStyle(1);
    }

    private void StandUp(bool instant = false)
    {
        if (_seat != null) _seat.Release(_e);
        _seat = null;
        _wantSit = false;
        if (instant) _sit = 0f;
        SetDriveStyle(0);
    }

    private void SetDriveStyle(int style)
    {
        foreach (var anim in GetComponentsInChildren<Animator>(true))
        {
            if (anim == null || anim.runtimeAnimatorController == null || !anim.isActiveAndEnabled) continue;
            foreach (var p in anim.parameters)
                if (p.name == "DriveStyle" && p.type == AnimatorControllerParameterType.Int) { anim.SetInteger("DriveStyle", style); break; }
        }
    }

    // ── pose (after the Animator) ───────────────────────────────────────────────────────────────────────────

    private void LateUpdate()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) dt = 0f;

        // Walked off while seated (shift over, a recall, a break called from her desk): stand up.
        // A real departure takes them well past 2 m; a nudge from another agent or a settling path does not.
        if (_wantSit && Flat(transform.position, _sitRootPos) > 2.0f)
        {
            if (_mode == Mode.Desk || _mode == Mode.Guest) Abort(); else StandUp();
        }

        _sit = Mathf.MoveTowards(_sit, _wantSit && _seat != null ? 1f : 0f, dt * 2.2f);
        float wantR = _right == Hand.None ? 0f : 1f, wantL = _left == Hand.None ? 0f : 1f;
        _wR = Mathf.MoveTowards(_wR, wantR, dt * 3f);
        _wL = Mathf.MoveTowards(_wL, wantL, dt * 3f);
        LayOnFloor();
        if (_sit <= 0f && _wR <= 0f && _wL <= 0f && _cig == null && _mug == null && _bend <= 0f && _snack == null && _step != Step.Vending) return;

        CollectAnimators();
        if (_visible == null) return;

        // 1. Face the chair's way and put the hips on the seat.
        Seat seat = _seat;
        if (_sit > 0f && seat != null)
        {
            Quaternion face = Quaternion.LookRotation(seat.Forward, Vector3.up);
            transform.rotation = Quaternion.Slerp(transform.rotation, face, 1f - Mathf.Exp(-10f * dt));
            // A worker on a break sits a touch higher than the Buyer: their pelvis was sinking into the cushion (2026-12-13).
            Vector3 hipsAt = seat.SeatPoint + Vector3.up * (Casual ? 0.15f : 0.1f) - seat.Forward * (0.06f + (_mode == Mode.Desk ? DeskBackOff : 0f));
            foreach (var a in _anims)
            {
                var hips = a.GetBoneTransform(HumanBodyBones.Hips);
                if (hips == null) continue;
                // Some rigs (the Synty Buyer) keep the Hips bone down at the feet, with the pelvis mesh and upper legs far above it.
                // Putting THAT bone on the seat stood her on the chair (2026-12-14). Seat the upper legs, not the bone.
                Vector3 target = hipsAt;
                var ul = a.GetBoneTransform(HumanBodyBones.LeftUpperLeg); var ur = a.GetBoneTransform(HumanBodyBones.RightUpperLeg);
                if (ul != null && ur != null)
                {
                    float drop = hips.position.y - (ul.position.y + ur.position.y) * 0.5f;
                    if (Mathf.Abs(drop) > 0.15f) target.y += drop;
                }
                hips.position = Vector3.Lerp(hips.position, target, Smooth(_sit));
            }
        }

        BendDown(dt);

        // 2. Where each hand wants to be (from the visible body), smoothed in the root's space.
        float k = 1f - Mathf.Exp(-9f * dt);
        if (_right != Hand.None && TargetFor(_visible, _right, true, out var wr))
        {
            Vector3 l = transform.InverseTransformPoint(wr);
            _tR = _tRSet ? Vector3.Lerp(_tR, l, k) : l; _tRSet = true;
        }
        if (_left != Hand.None && TargetFor(_visible, _left, false, out var wl))
        {
            Vector3 l = transform.InverseTransformPoint(wl);
            _tL = _tLSet ? Vector3.Lerp(_tL, l, k) : l; _tLSet = true;
        }
        if (_wR <= 0f) _tRSet = false;
        if (_wL <= 0f) _tLSet = false;

        // 3. Two-bone IK on every humanoid body (the hidden base rig and the visible modular one move alike).
        foreach (var a in _anims)
        {
            if (_wR > 0f && _tRSet) ArmIK(a, true, transform.TransformPoint(_tR), Smooth(_wR));
            if (_wL > 0f && _tLSet) ArmIK(a, false, transform.TransformPoint(_tL), Smooth(_wL));
        }

        // 3b. Legs: the "Drive_Sit" clip leaves the legs hanging straight down through the chair. On a break the thighs go
        // forward and the feet go flat on the floor in front of the chair (the Buyer's legs stay as they were: they sit under her desk).
        if (_sit > 0f && seat != null)
        {
            Vector3 fwd = transform.forward, outw = transform.right;
            float floorY = transform.position.y + 0.09f;
            foreach (var a in _anims)
            {
                var hips = a.GetBoneTransform(HumanBodyBones.Hips);
                if (hips == null) continue;
                // At the desk only a rig whose legs would hang through the floor gets this; the others keep the pose they had.
                if (!Casual)
                {
                    var lf = a.GetBoneTransform(HumanBodyBones.LeftFoot);
                    if (lf == null || lf.position.y >= floorY - 0.05f) continue;
                }
                for (int side = 0; side < 2; side++)
                {
                    Vector3 foot = hips.position + fwd * 0.40f + outw * (side == 0 ? 0.11f : -0.11f);
                    foot.y = floorY;
                    LegIK(a, side == 0, foot, Smooth(_sit));
                }
            }
        }

        // 4. Props follow the visible hands.
        PlaceProps();
    }

    private static readonly HumanBodyBones[] LyingBones =
    {
        HumanBodyBones.Hips, HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.Head,
        HumanBodyBones.LeftUpperLeg, HumanBodyBones.RightUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.RightLowerLeg,
    };
    private const float LyingBodyHalf = 0.12f;   // middle of the body to its back
    private bool _wasLying;
    private AnimatorCullingMode? _culling;   // the visible Animator's own setting, put back when they are up again

    /// <summary>Where the hips lie relative to this object, flat, in its own directions (the clip's feet are near the pivot, not the hips).</summary>
    public Vector3 LyingHips
    {
        get
        {
            var hips = _visible != null ? _visible.GetBoneTransform(HumanBodyBones.Hips) : null;
            if (hips == null) return Vector3.zero;
            Vector3 d = Quaternion.Inverse(transform.rotation) * (hips.position - transform.position); d.y = 0f;
            return d;
        }
    }
    private Vector3 _lieToes = Vector3.forward;   // the way the feet point: along the clearest floor

    /// <summary>The lying clip came in upright and more than a metre up: a straight body that never tips over (2026-12-22: people "slept" in
    /// mid-air). Tip it onto its back, feet along <see cref="_lieToes"/>, and put its lowest part on the floor, also while it fades out.</summary>
    private void LayOnFloor()
    {
        if (Lying) _wasLying = true;
        if (!_wasLying) return;
        var clips = GetComponent<MoodClipPlayer>();
        float w = clips != null ? clips.Weight : 0f;
        if (w <= 0.01f)
        {
            if (!Lying) { _wasLying = false; if (_culling.HasValue && _visible != null) _visible.cullingMode = _culling.Value; _culling = null; }
            return;
        }

        CollectAnimators();
        if (_visible == null) return;
        // An Animator that was off screen writes the raw (upright) clip pose at the moment it comes into view, after this ran: they stood
        // up for a frame (seen on the stretcher, 2026-12-22). Keep it animating while they lie.
        if (!_culling.HasValue) { _culling = _visible.cullingMode; _visible.cullingMode = AnimatorCullingMode.AlwaysAnimate; }
        var hips = _visible.GetBoneTransform(HumanBodyBones.Hips);
        var head = _visible.GetBoneTransform(HumanBodyBones.Head);
        if (hips == null || head == null) return;

        if (Lying) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(_lieToes, Vector3.up), 1f - Mathf.Exp(-10f * Time.deltaTime));
        Vector3 right = transform.right;
        Vector3 torso = Vector3.ProjectOnPlane(head.position - hips.position, right);
        Vector3 want = Quaternion.AngleAxis(-90f * Smooth(w), right) * Vector3.up;   // up -> head back, face up
        hips.rotation = Quaternion.AngleAxis(Vector3.SignedAngle(torso, want, right), right) * hips.rotation;

        float low = float.MaxValue;
        foreach (var b in LyingBones)
        {
            var t = _visible.GetBoneTransform(b);
            if (t != null) low = Mathf.Min(low, t.position.y);
        }
        float drop = low - (transform.position.y + LyingBodyHalf);
        if (drop > 0f) hips.position += Vector3.down * (drop * Smooth(w));
    }

    private void LegIK(Animator a, bool right, Vector3 target, float weight)
    {
        var upper = a.GetBoneTransform(right ? HumanBodyBones.RightUpperLeg : HumanBodyBones.LeftUpperLeg);
        var lower = a.GetBoneTransform(right ? HumanBodyBones.RightLowerLeg : HumanBodyBones.LeftLowerLeg);
        var foot = a.GetBoneTransform(right ? HumanBodyBones.RightFoot : HumanBodyBones.LeftFoot);
        if (upper == null || lower == null || foot == null) return;
        Vector3 pole = transform.forward + Vector3.up * 0.35f;   // knees point forward

        Quaternion upper0 = upper.rotation, lower0 = lower.rotation, foot0 = foot.rotation;
        SolveTwoBone(upper, lower, foot, target, pole);
        // The sit clip can leave a foot turned right round (the Synty Buyer's pointed backwards, 2026-12-14): turn it about the vertical so
        // the toes point the way she faces.
        var toes = a.GetBoneTransform(right ? HumanBodyBones.RightToes : HumanBodyBones.LeftToes);
        if (toes != null)
        {
            Vector3 toeDir = Vector3.ProjectOnPlane(toes.position - foot.position, Vector3.up);
            Vector3 want = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
            if (toeDir.sqrMagnitude > 1e-6f && want.sqrMagnitude > 1e-6f)
                foot.rotation = Quaternion.AngleAxis(Vector3.SignedAngle(toeDir, want, Vector3.up), Vector3.up) * foot.rotation;
        }
        if (weight >= 0.999f) return;
        upper.rotation = Quaternion.Slerp(upper0, upper.rotation, weight);
        lower.rotation = Quaternion.Slerp(lower0, lower.rotation, weight);
        foot.rotation = Quaternion.Slerp(foot0, foot.rotation, weight);
    }

    private void CollectAnimators()
    {
        if (_anims != null && _visible != null && Array.TrueForAll(_anims, x => x != null)) return;
        var list = new List<Animator>();
        foreach (var a in GetComponentsInChildren<Animator>(true))
            if (a != null && a.isHuman && a.isActiveAndEnabled) list.Add(a);
        _anims = list.ToArray();
        _visible = null;
        var rig = GetComponentInChildren<ModularAvatarRig>(true);
        if (rig != null) _visible = rig.GetComponentInChildren<Animator>(true);
        if (_visible == null || !_visible.isHuman) _visible = _anims.Length > 0 ? _anims[_anims.Length - 1] : null;
    }

    private bool TryMouth(out Vector3 mouth)
    {
        mouth = default;
        CollectAnimators();
        var head = _visible != null ? _visible.GetBoneTransform(HumanBodyBones.Head) : null;
        if (head == null) return false;
        // The smoke starts a little in front of and above the lips, not on them (Tad, 2026-12-14).
        mouth = MouthPoint(head) + transform.forward * 0.28f + Vector3.up * 0.12f;   // further out (Tad, 2026-12-15: off their faces)
        return true;
    }

    /// <summary>Where the lips are: the upper-lip bone when the rig has one, else 12 cm below the head bone (the Polyperfect heads put it at the eyes/brow, not the mouth) and 10 cm forward.</summary>
    private Vector3 MouthPoint(Transform head)
    {
        var lip = FindDeepChild(head, "UpperLip_M");
        if (lip != null) return lip.position;
        return head.position + transform.forward * 0.1f - Vector3.up * 0.12f;
    }

    private static Transform FindDeepChild(Transform t, string n)
    {
        if (t.name == n) return t;
        foreach (Transform c in t) { var r = FindDeepChild(c, n); if (r != null) return r; }
        return null;
    }

    private bool TargetFor(Animator a, Hand hand, bool right, out Vector3 target)
    {
        target = default;
        var shoulder = a.GetBoneTransform(right ? HumanBodyBones.RightUpperArm : HumanBodyBones.LeftUpperArm);
        var hips = a.GetBoneTransform(HumanBodyBones.Hips);
        var head = a.GetBoneTransform(HumanBodyBones.Head);
        if (shoulder == null || hips == null || head == null) return false;
        Vector3 fwd = transform.forward, up = Vector3.up, outw = transform.right * (right ? 1f : -1f);
        Vector3 mouth = MouthPoint(head);
        float t = Time.time + _phase;

        switch (hand)
        {
            case Hand.Lap:     target = hips.position + fwd * 0.3f + outw * 0.14f + up * 0.1f; break;
            case Hand.HoldMug: target = shoulder.position + fwd * 0.3f - up * 0.3f - outw * 0.02f; break;
            case Hand.Sip:     target = mouth + fwd * 0.13f + outw * 0.03f - up * 0.05f; break;
            case Hand.HoldCig: target = shoulder.position + fwd * 0.2f - up * 0.06f + outw * 0.04f; break;
            case Hand.Drag:    target = mouth + fwd * 0.12f + outw * 0.03f - up * 0.05f; break;
            case Hand.Reach:
                if (_mug == null) return false;
                target = _mug.HomeCenter - fwd * 0.05f + up * 0.04f; break;
            case Hand.Press:   target = _pressAt - fwd * 0.13f; break;
            case Hand.Type:
            {
                var kb = _office != null ? _office.KeyboardPoint : null;
                if (kb == null) { target = hips.position + fwd * 0.4f + outw * 0.15f + up * 0.35f; break; }
                // Each hand taps on its half of the keyboard, out of step with the other.
                float tap = Mathf.Abs(Mathf.Sin(t * 13f + (right ? 0f : 1.3f))) * 0.018f;
                float drift = Mathf.Sin(t * 1.7f + (right ? 0f : 2f)) * 0.03f;
                target = kb.Value + outw * (0.12f + drift * 0.5f) - fwd * 0.07f + up * (0.03f + tap);
                break;
            }
            case Hand.Mouse:
            {
                var m = _office != null ? _office.MousePoint : null;
                if (m == null) goto case Hand.Type;
                target = m.Value - fwd * 0.07f + up * 0.04f;
                break;
            }
            default: return false;
        }
        return true;
    }

    /// <summary>Extra metres the Buyer sits back from her seat point at the desk. 0: the chair itself was moved back 0.25 in BuyerOffice.prefab (her legs clipped the desk, 2026-12-14), so she and the chair move together.</summary>
    public static float DeskBackOff = 0f;

    /// <summary>Degrees the Buyer's left hand is rolled about her forearm at the desk. 0 for the Polyperfect woman_business body she wears now (2026-12-14);
    /// the Synty suit she had before needed -90.</summary>
    public static float DeskLeftHandRoll = 0f;

    private void ArmIK(Animator a, bool right, Vector3 target, float weight)
    {
        var upper = a.GetBoneTransform(right ? HumanBodyBones.RightUpperArm : HumanBodyBones.LeftUpperArm);
        var lower = a.GetBoneTransform(right ? HumanBodyBones.RightLowerArm : HumanBodyBones.LeftLowerArm);
        var hand = a.GetBoneTransform(right ? HumanBodyBones.RightHand : HumanBodyBones.LeftHand);
        if (upper == null || lower == null || hand == null) return;
        Vector3 pole = transform.right * (right ? 0.6f : -0.6f) - Vector3.up - transform.forward * 0.35f;

        Quaternion upper0 = upper.rotation, lower0 = lower.rotation;
        SolveTwoBone(upper, lower, hand, target, pole);
        if (weight < 0.999f)
        {
            Quaternion upper1 = upper.rotation, lower1 = lower.rotation;
            upper.rotation = Quaternion.Slerp(upper0, upper1, weight);
            lower.rotation = Quaternion.Slerp(lower0, lower1, weight);
        }
        // At the desk the sit clip leaves a hand turned like it was gripping something: roll it about the forearm so the palm lies
        // flat on the keyboard / mouse (Tad, 2026-12-14). The palm is measured from the finger bones, so it works on any humanoid rig;
        // a rig without them falls back to the fixed roll.
        if (_mode == Mode.Desk)
        {
            Vector3 forearm = hand.position - lower.position;
            if (forearm.sqrMagnitude > 1e-6f)
            {
                forearm.Normalize();
                if (!FlattenPalm(a, right, hand, forearm, weight) && !right)
                    hand.rotation = Quaternion.AngleAxis(DeskLeftHandRoll * weight, forearm) * hand.rotation;
            }
        }
    }

    /// <summary>Rolls the hand about the forearm until its palm faces the desk. False when the rig has no finger bones to read the palm from.</summary>
    private static bool FlattenPalm(Animator a, bool right, Transform hand, Vector3 forearm, float weight)
    {
        var index = a.GetBoneTransform(right ? HumanBodyBones.RightIndexProximal : HumanBodyBones.LeftIndexProximal);
        var little = a.GetBoneTransform(right ? HumanBodyBones.RightLittleProximal : HumanBodyBones.LeftLittleProximal);
        var middle = a.GetBoneTransform(right ? HumanBodyBones.RightMiddleProximal : HumanBodyBones.LeftMiddleProximal);
        if (index == null || little == null || middle == null) return false;
        // Palm-down on a right hand: little finger outward, fingers forward -> (little - index) x (middle - wrist) points down. Mirrored for the left.
        Vector3 n = Vector3.Cross(little.position - index.position, middle.position - hand.position) * (right ? 1f : -1f);
        Vector3 np = Vector3.ProjectOnPlane(n, forearm), dp = Vector3.ProjectOnPlane(Vector3.down, forearm);
        if (np.sqrMagnitude < 1e-8f || dp.sqrMagnitude < 1e-8f) return true;
        hand.rotation = Quaternion.AngleAxis(Vector3.SignedAngle(np, dp, forearm) * weight, forearm) * hand.rotation;
        return true;
    }

    /// <summary>Analytic two-bone IK (law of cosines), then the elbow is swung toward <paramref name="pole"/>.</summary>
    internal static void SolveTwoBone(Transform a, Transform b, Transform c, Vector3 t, Vector3 pole)
    {
        Vector3 A = a.position, B = b.position, C = c.position;
        float lab = (B - A).magnitude, lbc = (C - B).magnitude;
        if (lab < 1e-4f || lbc < 1e-4f) return;
        float lat = Mathf.Clamp((t - A).magnitude, 0.01f, lab + lbc - 0.002f);

        float ac_ab_0 = Mathf.Acos(Mathf.Clamp(Vector3.Dot((C - A).normalized, (B - A).normalized), -1f, 1f));
        float ba_bc_0 = Mathf.Acos(Mathf.Clamp(Vector3.Dot((A - B).normalized, (C - B).normalized), -1f, 1f));
        float ac_ab_1 = Mathf.Acos(Mathf.Clamp((lbc * lbc - lab * lab - lat * lat) / (-2f * lab * lat), -1f, 1f));
        float ba_bc_1 = Mathf.Acos(Mathf.Clamp((lat * lat - lab * lab - lbc * lbc) / (-2f * lab * lbc), -1f, 1f));

        Vector3 axis = Vector3.Cross(C - A, B - A);
        if (axis.sqrMagnitude < 1e-8f) axis = Vector3.Cross(C - A, pole);
        if (axis.sqrMagnitude < 1e-8f) return;
        axis.Normalize();

        // Bend the elbow first (rotating the upper arm afterwards carries it along unchanged).
        b.rotation = Quaternion.AngleAxis((ba_bc_1 - ba_bc_0) * Mathf.Rad2Deg, axis) * b.rotation;
        a.rotation = Quaternion.AngleAxis((ac_ab_1 - ac_ab_0) * Mathf.Rad2Deg, axis) * a.rotation;
        // Swing the whole arm so the hand points at the target.
        a.rotation = Quaternion.FromToRotation(c.position - A, t - A) * a.rotation;

        // Twist about the shoulder-to-target line so the elbow points toward the pole.
        Vector3 at = (t - A).normalized;
        Vector3 e = Vector3.ProjectOnPlane(b.position - A, at);
        Vector3 p = Vector3.ProjectOnPlane(pole, at);
        if (e.sqrMagnitude > 1e-6f && p.sqrMagnitude > 1e-6f)
            a.rotation = Quaternion.AngleAxis(Vector3.SignedAngle(e, p, at), at) * a.rotation;
    }

    private void PlaceProps()
    {
        if (_visible == null) return;
        Vector3 fwd = transform.forward;
        PlaceSnack();

        // In hand from halfway through the grab until halfway through setting it down.
        bool inHand = _mug != null && _step != Step.ToMug
                      && !(_step == Step.ReachMug && _reachLeft > 0.3f)
                      && !(_step == Step.PlaceMug && _reachLeft < 0.3f);
        if (_mug != null && _step == Step.PlaceMug && _reachLeft < 0.3f) { _mug.SnapHome(); _mug.Holder = _e; }   // set down: home already
        if (inHand)
        {
            var hand = _visible.GetBoneTransform(HumanBodyBones.RightHand);
            var fore = _visible.GetBoneTransform(HumanBodyBones.RightLowerArm);
            if (hand != null && fore != null)
            {
                Vector3 dir = (hand.position - fore.position).normalized;
                Vector3 grip = hand.position + dir * 0.06f - transform.right * 0.02f;
                float sip = _right == Hand.Sip ? Smooth(Mathf.Clamp01(Mathf.Min(1.6f - _sipLeft, _sipLeft) / 0.4f)) : 0f;
                Quaternion upright = Quaternion.LookRotation(fwd, Vector3.up);
                Quaternion rot = Quaternion.AngleAxis(-38f * sip, transform.right) * upright * Quaternion.Inverse(Quaternion.LookRotation(Flat3(_mug.HomeRotation * Vector3.forward), Vector3.up)) * _mug.HomeRotation;
                _mug.HoldAt(grip, rot);
            }
        }

        if (_cig != null && _step == Step.LightUp) { TrackLightUp(); return; }
        if (_cig != null)
        {
            var hand = _visible.GetBoneTransform(HumanBodyBones.LeftHand);
            var fore = _visible.GetBoneTransform(HumanBodyBones.LeftLowerArm);
            if (hand != null && fore != null)
            {
                Vector3 dir = (hand.position - fore.position).normalized;
                Vector3 along = (dir + fwd * 0.6f - transform.right * 0.3f).normalized;
                _cig.position = hand.position + dir * 0.07f + along * 0.03f;
                _cig.rotation = Quaternion.FromToRotation(Vector3.up, along);
                // The tip flares while they draw on it.
                var ember = _cig.childCount > 0 ? _cig.GetChild(0) : null;
                if (ember != null)
                {
                    float flare = _left == Hand.Drag ? 1.35f + Mathf.Sin(Time.time * 20f) * 0.08f : 1f + Mathf.Sin(Time.time * 3f + _phase) * 0.05f;
                    ember.localScale = new Vector3(1.05f * flare, 0.3f * flare, 1.05f * flare);
                }
            }
        }
    }

    /// <summary>During the light-up clip: watch both hands. The first that comes to the mouth gets the cigarette; every time
    /// that hand leaves the mouth after a moment there, a puff of smoke comes out.</summary>
    private void TrackLightUp()
    {
        var head = _visible.GetBoneTransform(HumanBodyBones.Head);
        if (head == null) return;
        Vector3 mouth = MouthPoint(head);
        if (_lightHand == null)
        {
            foreach (var b in new[] { HumanBodyBones.RightHand, HumanBodyBones.LeftHand })
            {
                var h = _visible.GetBoneTransform(b);
                if (h != null && Vector3.Distance(h.position, mouth) < 0.2f) { _lightHand = h; _cig.gameObject.SetActive(true); break; }
            }
            if (_lightHand == null) return;
        }
        var fore = _lightHand.parent;
        Vector3 dir = fore != null ? (_lightHand.position - fore.position).normalized : transform.forward;
        Vector3 along = (dir + transform.forward * 0.4f).normalized;
        _cig.position = _lightHand.position + dir * 0.07f + along * 0.03f;
        _cig.rotation = Quaternion.FromToRotation(Vector3.up, along);

        bool near = Vector3.Distance(_lightHand.position, mouth) < 0.22f;
        if (near) _handAtMouthFor += Time.deltaTime;
        else if (_handAtMouth && _handAtMouthFor > 0.35f) _puffAt = Time.time + 0.45f;
        if (!near) _handAtMouthFor = 0f;
        _handAtMouth = near;
        var ember = _cig.childCount > 0 ? _cig.GetChild(0) : null;
        if (ember != null)
        {
            float flare = near ? 1.35f + Mathf.Sin(Time.time * 20f) * 0.08f : 1f;
            ember.localScale = new Vector3(1.05f * flare, 0.3f * flare, 1.05f * flare);
        }
        if (_puffAt > 0f && Time.time >= _puffAt) { _puffAt = -1f; if (TryMouth(out var m)) BreakProps.Puff(m, transform.forward); }
    }

    // ── helpers ─────────────────────────────────────────────────────────────────────────────────────────────

    private void TurnToward(Vector3 p)
    {
        Vector3 d = p - transform.position; d.y = 0f;
        if (d.sqrMagnitude < 0.01f) return;
        transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(d), 360f * Time.deltaTime);
    }

    private static float Smooth(float x) => x * x * (3f - 2f * x);
    private static float Flat(Vector3 a, Vector3 b) => SameFloor.Distance(a, b);
    private static Vector3 Flat3(Vector3 v) { v.y = 0f; return v.sqrMagnitude > 1e-6f ? v.normalized : Vector3.forward; }
}
