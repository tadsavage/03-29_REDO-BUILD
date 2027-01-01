using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using Random = UnityEngine.Random;

/// <summary>The boss in the bathroom (Mr Savage, 2026-12-28), all with F: stall doors, sitting down, urinals, flushing, washing hands. A line on screen says what F does.
/// Works while the game is paused, like walking. Hands and gossip: <see cref="BossHands"/>.</summary>
public sealed partial class JumpInPlayer
{
    private enum Doing { Nothing, Sit, Pee, Wash }

    private Doing _doing;
    private BathroomStall _stall;
    private BathroomUrinal _urinal;
    private BathroomSink _sink;
    private Vector3 _slideFrom, _slideTo;
    private float _slide = 1f, _yawFrom, _yawTo, _doingFor, _pose, _nextNoise, _eyes = EyeHeight;
    private bool _turnCamera, _leaving, _went;
    private int _noises;
    private bool _hummed, _askedOut;
    private const float HumAfter = 3.7f;          // half of a go at the urinal
    private AudioSource _noise, _trickle;
    private AudioClip[] _farts;
    private float[] _fartLengths;
    private int _lastFart;
    private readonly List<BoxCollider> _doorBlocks = new();
    private string _prompt;
    private Action _use;
    private bool _useKey;
    private GUIStyle _promptStyle, _keyStyle;

    /// <summary>In the middle of sitting, peeing or washing.</summary>
    private bool Busy => _doing != Doing.Nothing;

    /// <summary>Nothing solid between the boss's eyes and this point.</summary>
    public static bool InSight(Vector3 point)
    {
        if (s_active == null || s_active._solids == null || s_active._body == null) return false;
        Vector3 eye = s_active._body.transform.position + Vector3.up * EyeHeight, line = point - eye;
        return line.magnitude < 0.6f || !s_active._solids.SphereCast(eye, 0.05f, line.normalized, line.magnitude - 0.3f, out _);
    }

    // ── every frame ───────────────────────────────────────────────────────────────────────────────────────

    /// <summary>True while the boss is busy: the walker stands still then and the rest of Update waits.</summary>
    private bool BathroomUpdate(Keyboard keyboard)
    {
        StallDoors();
        bool keys = !Blocked();
        if (ScentUpdate(keyboard)) return false;
        if (!Busy)
        {
            FindUse();
            return false;
        }
        bool gone = _doing == Doing.Sit ? _stall == null : _doing == Doing.Pee ? _urinal == null : _sink == null;
        if (gone) { Finish(true); return false; }

        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
        var walker = _controller.transform;
        if (_slide < 1f)
        {
            _slide = Mathf.Min(1f, _slide + dt / 0.45f);
            float k = Mathf.SmoothStep(0f, 1f, _slide), yaw = Mathf.LerpAngle(_yawFrom, _yawTo, k);
            walker.SetPositionAndRotation(Vector3.Lerp(_slideFrom, _slideTo, k), Quaternion.Euler(0f, yaw, 0f));
            if (_turnCamera) _view.Place(yaw, Mathf.Lerp(_view.Pitch, 12f, k), _view.WantedDistance);
            if (_slide >= 1f && _leaving) { Finish(false); return false; }
        }
        _body.transform.SetPositionAndRotation(walker.position, walker.rotation);
        if (_visual != null) _visual.transform.localRotation = Quaternion.identity;
        _bodyTurn = 0f;
        _pose = Mathf.MoveTowards(_pose, _leaving ? 0f : 1f, dt * 2.6f);
        _eyes = Mathf.MoveTowards(_eyes, _doing == Doing.Sit && !_leaving ? 1.2f : EyeHeight, dt * 1.2f);
        _view.PivotHeight = _eyes; _view.PivotDrop = 0f;
        _animSpeed = 0f;
        if (_animator != null && _animator.runtimeAnimatorController != null && _animator.isActiveAndEnabled) _animator.SetFloat(SpeedParam, 0f);
        if (_steps != null && _steps.isPlaying) _steps.Stop();
        Vector3 pivot = walker.position + Vector3.up * _view.PivotHeight;
        _solids.Sight(pivot, pivot + Quaternion.Euler(_view.Pitch, _view.Yaw, 0f) * Vector3.back * _view.WantedDistance);
        _solids.Ceiling(walker.position, RoofAbove(walker.position));

        if (_leaving) { _prompt = null; _use = null; return true; }
        _doingFor += dt;
        Noises();
        switch (_doing)
        {
            case Doing.Sit: Offer("Get up", GetUp); break;
            case Doing.Pee: Offer("Zip up", GetUp); if (_doingFor > 7.4f) GetUp(); break;
            case Doing.Wash: Offer("Stop washing", GetUp); if (_doingFor > BossHandsRules.WashSeconds) GetUp(); break;
        }
        if (keys && _doing != Doing.Nothing && !_leaving && _doingFor > 0.5f &&
            (keyboard.wKey.wasPressedThisFrame || keyboard.sKey.wasPressedThisFrame || keyboard.spaceKey.wasPressedThisFrame)) GetUp();
        return true;
    }

    private void Offer(string text, Action use) { _prompt = text; _use = use; _useKey = use != null; }

    /// <summary>F. False = nothing of the bathroom's is in front.</summary>
    private bool UseBathroom()
    {
        if (_scentUsed == Time.frameCount) return true;         // the F that shut the freshener list
        if (_use == null) return Busy;
        var use = _use;
        _use = null;
        use();
        return true;
    }

    // ── what F would do ───────────────────────────────────────────────────────────────────────────────────

    private float _best;

    private void FindUse()
    {
        _prompt = null; _use = null; _best = float.MaxValue;
        if (_inAir) return;
        Vector3 me = _body.transform.position;
        foreach (var d in GuardShackDoor.All)
        {
            if (d == null || !d.CanInteract(me)) continue;
            Try(d.DoorPoint, d.Shut ? "Open the door" : "Close the door", d.ToggleByPlayer);
        }
        foreach (var sp in SprinklerTestPanel.All)
        {
            if (sp == null || !sp.CanInteract(me)) continue;
            Try(sp.ButtonPoint, sp.Active ? "Stop sprinkler test" : "Test fire sprinklers", sp.Toggle);
        }
        var nearTruck = NearestDrivableReachTruck(me, 2.5f);
        if (nearTruck != null)
            Try(nearTruck.OperatorAnchor != null ? nearTruck.OperatorAnchor.position + Vector3.up * 1.1f : nearTruck.transform.position + Vector3.up * 1.1f,
                "Drive reach truck", () => TryMountReachTruck(nearTruck));
        if (Bathroom.All.Count == 0) return;
        foreach (var b in Bathroom.All)
        {
            if (b == null || Mathf.Abs(b.Middle.y - me.y) > 1f || (b.Middle - me).sqrMagnitude > 20f * 20f) continue;
            foreach (var s in b.Stalls) if (s != null) Stall(b, s, s.transform.InverseTransformPoint(me));
            var stand = b.Stand;
            if (stand != null && stand.Man != null && (stand.Man.position - me).sqrMagnitude < 2.2f * 2.2f)
                Try(stand.Man.position + Vector3.up * 1.4f, $"Ask {ScentRules.Name} for a freshener", () => OpenScents(stand));
            foreach (var s in b.Sinks)
            {
                if (s == null || s.User != null) continue;
                var at = s.transform.InverseTransformPoint(me);
                if (Mathf.Abs(at.x) < 0.8f && at.z > -1f && at.z < 0.8f) Try(s.tap.position, BossHands.Dirty ? "Wash your hands" : "Wash hands", () => Wash(s));
            }
            foreach (var u in b.Urinals)
            {
                if (u == null) continue;
                var at = u.transform.InverseTransformPoint(me);
                if (Mathf.Abs(at.x) > 0.7f || at.z < -1f || at.z > 0.6f) continue;
                if (u.NeedsFlush) Try(u.Bowl, "Flush", () => Flush(u)); else Try(u.Bowl, "Use the urinal", () => Pee(u));
            }
        }
    }

    private void Stall(Bathroom b, BathroomStall s, Vector3 at)
    {
        if (Mathf.Abs(at.x) > 1.3f || at.z < -1.2f || at.z > 1.9f) return;
        bool inside = s.Inside(_body.transform.position);
        if (s.Broken) { if (inside || (Mathf.Abs(at.x) < 0.6f && at.z < 1.3f)) Try(s.Bowl, "Out of order. Very out of order.", null); return; }
        if (inside || Mathf.Abs(at.x) < 0.95f)
        {
            if (s.User != null && s.Shut) Try(s.DoorPoint, "Knock", () => Knock(s));
            else Try(s.DoorPoint, s.Shut ? "Open the stall door" : "Close the stall door", () => s.Shut = !s.Shut);
        }
        if (s.User != null || !(inside || (!s.Shut && Mathf.Abs(at.x) < 0.5f && at.z < 1f))) return;
        if (s.NeedsFlush) Try(s.Bowl, "Flush", () => Flush(s)); else Try(s.Bowl, "Sit down", () => Sit(b, s));
        if (!s.NeedsFlush && _view.Distance < FirstPerson) Try(s.Button, "Flush", () => Flush(s), 7f);   // only when aimed at
    }

    /// <summary>Keeps the one most in front: of the crosshair in first person, of the character otherwise.</summary>
    private void Try(Vector3 at, string text, Action use, float within = 62f)
    {
        float score;
        if (_view.Distance < FirstPerson)
        {
            var line = at - _camera.transform.position;
            float angle = Vector3.Angle(_camera.transform.forward, line);
            if (angle > within) return;
            score = angle / 20f + line.magnitude * 0.15f;
        }
        else
        {
            var line = Vector3.ProjectOnPlane(at - _body.transform.position, Vector3.up);
            float angle = Vector3.Angle(_body.transform.forward, line);
            if (angle > 75f) return;
            score = line.magnitude + angle / 35f;
        }
        if (score >= _best) return;
        _best = score;
        Offer(text, use);
    }

    // ── doing it ──────────────────────────────────────────────────────────────────────────────────────────

    // ── the attendant's fresheners ────────────────────────────────────────────────────────────────────────

    private BathroomStand _scentStand;
    private int _scentPick = -1, _scentUsed;
    private bool _scentClosing, _scentAnswered;          // answered = he has just said why he is here

    private void OpenScents(BathroomStand stand)
    {
        _scentStand = stand; _scentPick = -1; _scentClosing = false; _scentAnswered = false;
        UIModalGuard.PushBlocking(this, () => _scentStand != null);       // the number keys are the list's, not the departments'
        stand.Offer();
    }

    private void CloseScents()
    {
        _scentStand = null;
        UIModalGuard.Pop(this);
    }

    /// <summary>True while the list is up. It goes a frame after the key, so the same press does nothing else.</summary>
    private bool ScentUpdate(Keyboard k)
    {
        if (_scentStand == null) return false;
        _prompt = null; _use = null;
        _scentUsed = Time.frameCount;
        if (_scentClosing || Vector3.Distance(_body.transform.position, _scentStand.transform.position) > 5f) { CloseScents(); return true; }
        if (!Application.isFocused) return true;
        if (_scentAnswered)
        {
            // one thing to say, and then he carries straight on with the list
            if (k.digit1Key.wasPressedThisFrame || k.numpad1Key.wasPressedThisFrame) _scentPick = 0;
            if (_scentPick >= 0) { _scentPick = -1; _scentAnswered = false; _scentStand.CarriesOn(); }
            else if (k.escapeKey.wasPressedThisFrame) _scentClosing = true;
            return true;
        }
        if (k.digit1Key.wasPressedThisFrame || k.numpad1Key.wasPressedThisFrame) _scentPick = 0;
        if (k.digit2Key.wasPressedThisFrame || k.numpad2Key.wasPressedThisFrame) _scentPick = 1;
        if (k.digit3Key.wasPressedThisFrame || k.numpad3Key.wasPressedThisFrame) _scentPick = 2;
        if (k.digit4Key.wasPressedThisFrame || k.numpad4Key.wasPressedThisFrame) _scentPick = 3;
        bool ask = !BossHands.Scent.askedZach && (k.digit5Key.wasPressedThisFrame || k.numpad5Key.wasPressedThisFrame);
        if (ask || _scentPick == ScentRules.Names.Length)
        {
            BossHands.Scent.askedZach = true;                     // once: the first time you meet him
            _scentPick = -1; _scentAnswered = true;
            _scentStand.AskedIfHeWorksHere();
        }
        else if (_scentPick >= 0)
        {
            BossHands.Spray(_scentPick);
            MessService.Sound("Water", _body.transform.position + Vector3.up * 1.5f);
            _scentStand.Sprayed();
            _scentPick = -1; _scentClosing = true;
        }
        else if (k.fKey.wasPressedThisFrame || k.escapeKey.wasPressedThisFrame || k.wKey.wasPressedThisFrame || k.sKey.wasPressedThisFrame) _scentClosing = true;
        return true;
    }

    private void DrawScents()
    {
        if (_scentStand == null || _scentClosing) return;
        float k = Screen.height / 1080f, wide = 460f * k, row = 56f * k, pad = 14f * k;
        var back = new Color(0.05f, 0.08f, 0.15f, 0.9f);
        var title = new GUIStyle { font = ReadableFont.Bold, fontSize = Mathf.RoundToInt(24 * k), alignment = TextAnchor.MiddleCenter, normal = { textColor = new Color(1f, 0.80f, 0.25f) } };
        var line = new GUIStyle(title) { alignment = TextAnchor.MiddleLeft, normal = { textColor = Color.white }, hover = { textColor = new Color(1f, 0.80f, 0.25f) } };
        if (_scentAnswered)
        {
            var one = new Rect((Screen.width - wide) * 0.5f, Screen.height * 0.62f, wide, row + 2 * pad);
            GUI.DrawTexture(one, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, back, 0f, 12f * k);
            if (GUI.Button(new Rect(one.x + 2 * pad, one.y + pad, wide - 4 * pad, row), $"1.  \"{ScentRules.Reply}\"", line)) _scentPick = 0;
            return;
        }
        bool stranger = !BossHands.Scent.askedZach;
        var box = new Rect((Screen.width - wide) * 0.5f, Screen.height * 0.52f, wide, row * (ScentRules.Names.Length + (stranger ? 2 : 1)) + 2 * pad);
        GUI.DrawTexture(box, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, back, 0f, 12f * k);
        GUI.Label(new Rect(box.x, box.y + pad, wide, row), $"{ScentRules.Name}'s fresheners  (F = no thanks)", title);
        for (int i = 0; i < ScentRules.Names.Length; i++)
            if (GUI.Button(new Rect(box.x + 2 * pad, box.y + pad + row * (i + 1), wide - 4 * pad, row), $"{i + 1}.  {ScentRules.Names[i]}", line)) _scentPick = i;
        if (stranger && GUI.Button(new Rect(box.x + 2 * pad, box.y + pad + row * (ScentRules.Names.Length + 1), wide - 4 * pad, row), $"5.  \"{ScentRules.Question}\"", line))
            _scentPick = ScentRules.Names.Length;
    }

    private void Knock(BathroomStall s)
    {
        MessService.Sound("Knock", s.DoorPoint);
        if (s.User != null) BathroomService.Say(s.User, SanitationLines.Occupied);
    }

    private void Flush(BathroomStall s) { s.NeedsFlush = false; MessService.Sound("Flush", s.Bowl); }
    private void Flush(BathroomUrinal u) { u.NeedsFlush = false; MessService.Sound("UrinalFlush", u.Bowl); }

    private void Sit(Bathroom b, BathroomStall s)
    {
        if (s == null || s.User != null) return;
        _stall = s; s.Boss = true;
        var stand = s.StandPoint;
        Begin(Doing.Sit, new Vector3(stand.x, _body.transform.position.y, stand.z), s.seat.Forward, true);
        _farts = Resources.LoadAll<AudioClip>(SeatNoises.Folder);
        _fartLengths = Array.ConvertAll(_farts, c => c.length);
        _lastFart = -1;
        _nextNoise = SeatNoises.First;
        MessService.Sound("Zip", _body.transform.position + Vector3.up);
        if (b.Tier == BathroomTier.Executive && b.Stand != null) b.Stand.Say(SanitationLines.Pick(SanitationLines.AttendantOffer));
    }

    private void Pee(BathroomUrinal u)
    {
        if (u == null) return;
        _urinal = u;
        var stand = u.StandPoint;
        Begin(Doing.Pee, new Vector3(stand.x, _body.transform.position.y, stand.z), -u.transform.forward, false);
        _nextNoise = 0.9f;
        MessService.Sound("Zip", _body.transform.position + Vector3.up);
    }

    private void Wash(BathroomSink s)
    {
        if (s == null || s.User != null) return;
        _sink = s; s.Boss = true;
        var stand = s.StandPoint;
        Begin(Doing.Wash, new Vector3(stand.x, _body.transform.position.y, stand.z), -s.transform.forward, false);
        _nextNoise = 0.35f;
    }

    private void Begin(Doing what, Vector3 to, Vector3 facing, bool turnCamera)
    {
        _doing = what; _doingFor = 0f; _noises = 0; _leaving = false; _went = false; _hummed = false; _askedOut = false;
        _motor.enabled = false;
        _controller.enabled = false;
        Slide(to, facing, turnCamera);
    }

    private void Slide(Vector3 to, Vector3 facing, bool turnCamera)
    {
        _slideFrom = _controller.transform.position; _slideTo = to; _slide = 0f; _turnCamera = turnCamera;
        _yawFrom = _controller.transform.eulerAngles.y; _yawTo = Quaternion.LookRotation(facing).eulerAngles.y;
    }

    /// <summary>What is heard meanwhile, and when the hands start to count.</summary>
    private void Noises()
    {
        if (_doing == Doing.Wash)
        {
            if (_noises == 0 && _doingFor > _nextNoise) { _noises = 1; _sink.Run(true); _trickle = MessService.Loop("SinkRun", _sink.tap.position, 0.4f); }
            return;
        }
        if (!_askedOut && _doingFor >= BossHandsRules.DirtyAfter)
        {
            _askedOut = true;
            var here = Bathroom.At(_body.transform.position);
            if (here != null && here.Stand != null) here.Stand.AsksToHangOut();
        }
        if (!_hummed && _doingFor >= HumAfter)          // about halfway through, the attendant strikes up
        {
            _hummed = true;
            var room = Bathroom.At(_body.transform.position);
            if (room != null && room.Stand != null) room.Stand.Hum();
        }
        if (!_went && _doingFor >= BossHandsRules.DirtyAfter)
        {
            _went = true;
            BossHands.Went();
            if (_stall != null) _stall.NeedsFlush = true;
            if (_urinal != null) _urinal.NeedsFlush = true;
        }
        if (_doingFor < _nextNoise) return;
        if (_doing == Doing.Pee) { _nextNoise = float.MaxValue; _trickle = MessService.Loop("PeeLoop", _urinal.Bowl, 1f, 6f); return; }
        // it goes on for as long as they sit; now and then one lands
        if (_noises > 1 && Random.value < SeatNoises.PlopChance) MessService.Sound("Plop", _stall.Bowl);
        int fart = SeatNoises.Pick(_fartLengths, _noises, _lastFart, Random.value);
        if (fart < 0) { _nextNoise = float.MaxValue; return; }
        _noise = MessService.Sound(_farts[fart], _stall.Bowl, SeatNoises.Volume(_noises, Random.value));
        _nextNoise = _doingFor + _fartLengths[fart] + SeatNoises.Pause(_noises, Random.value);
        if (_noises == 1 && _trickle == null) _trickle = MessService.Loop("PeeLoop", _stall.Bowl, 1f, 6f);
        _lastFart = fart;
        _noises++;
    }

    /// <summary>The pee or the tap stops.</summary>
    private void StopFlow()
    {
        if (_trickle != null) { _trickle.Stop(); Destroy(_trickle.gameObject); }
        _trickle = null;
    }

    /// <summary>Up again, a step away from it. From the toilet they turn round to the button.</summary>
    private void GetUp()
    {
        if (_leaving) return;
        if (_noise != null && _doing != Doing.Sit) _noise.Stop();         // the last one on the toilet is heard out
        StopFlow();
        Vector3 at = _controller.transform.position, facing = _controller.transform.forward;
        switch (_doing)
        {
            case Doing.Sit: if (_went) { MessService.Sound("Paper", _stall.Bowl); facing = -facing; } break;
            case Doing.Pee: at = _urinal.StepBack; MessService.Sound("Zip", at + Vector3.up); break;
            case Doing.Wash: _sink.Run(false); at = _sink.StepBack; if (_doingFor >= BossHandsRules.CleanAfter) BossHands.Washed(); break;
        }
        at.y = _controller.transform.position.y;
        _leaving = true;
        Slide(at, facing, _doing == Doing.Sit && _went);
    }

    /// <summary>The walker is the player's again. <paramref name="atOnce"/> = the room went away, or the player left (V).</summary>
    private void Finish(bool atOnce)
    {
        if (_stall != null) _stall.Boss = false;
        if (_sink != null) { _sink.Boss = false; _sink.Run(false); }
        if (atOnce && _noise != null) _noise.Stop();
        StopFlow();
        _stall = null; _urinal = null; _sink = null; _noise = _trickle = null;
        _doing = Doing.Nothing; _leaving = false; _slide = 1f; _pose = 0f; _eyes = EyeHeight;
        _prompt = null; _use = null;
        if (_view != null) _view.PivotHeight = EyeHeight;
        if (_motor == null || _controller == null) return;
        _motor.Teleport(_controller.transform.position, _controller.transform.eulerAngles.y);
        _motor.enabled = true;
    }

    private void LeaveBathroom()
    {
        if (Busy) Finish(true);
        if (_scentStand != null) CloseScents();
        foreach (var b in Bathroom.All) if (b != null) foreach (var s in b.Stalls) if (s != null) s.Boss = false;
        _doorBlocks.Clear();                 // they go with the walker's scene
        _prompt = null; _use = null;
        BossHands.LeftFoot();
    }

    /// <summary>A shut stall door holds the player up, from both sides (its leaf alone is never solid), and nobody else picks the stall the boss is in.</summary>
    private void StallDoors()
    {
        Vector3 me = _body.transform.position;
        int used = 0;
        foreach (var b in Bathroom.All)
        {
            if (b == null || (b.Middle - me).sqrMagnitude > 20f * 20f) continue;
            foreach (var s in b.Stalls)
            {
                if (s == null) continue;
                s.Boss = _stall == s || s.Inside(me);
                if (!s.IsClosed) continue;
                var at = s.transform.InverseTransformPoint(me);
                if (Mathf.Abs(at.x) < 0.9f && Mathf.Abs(at.z - BathroomStall.DoorZ) < 0.29f) continue;      // standing in the doorway: never squeezed
                if (used == _doorBlocks.Count)
                {
                    var go = new GameObject("StallDoorBlock");
                    SceneManager.MoveGameObjectToScene(go, _solids.Scene);
                    var box = go.AddComponent<BoxCollider>();
                    box.size = new Vector3(1.0f, 2f, 0.05f);
                    _doorBlocks.Add(box);
                }
                var block = _doorBlocks[used++];
                block.enabled = true;
                block.size = new Vector3(1.0f, 2f, 0.05f);
                block.transform.SetPositionAndRotation(s.transform.TransformPoint(-0.07f, 1.2f, BathroomStall.DoorZ), s.transform.rotation);
            }
        }
        foreach (var d in GuardShackDoor.All)
        {
            if (d == null || !d.IsClosed || (d.DoorPoint - me).sqrMagnitude > 20f * 20f) continue;
            if (d.InThreshold(me)) continue;      // standing in the doorway: never squeezed
            if (used == _doorBlocks.Count)
            {
                var go = new GameObject("StallDoorBlock");
                SceneManager.MoveGameObjectToScene(go, _solids.Scene);
                var box = go.AddComponent<BoxCollider>();
                box.size = new Vector3(1.0f, 2f, 0.05f);
                _doorBlocks.Add(box);
            }
            var block = _doorBlocks[used++];
            block.enabled = true;
            d.GetClosedBlock(out var wp, out var wr, out var sz);
            block.size = sz;
            block.transform.SetPositionAndRotation(wp, wr);
        }
        for (int i = used; i < _doorBlocks.Count; i++) if (_doorBlocks[i] != null) _doorBlocks[i].enabled = false;
    }

    // ── the body, after the Animator ──────────────────────────────────────────────────────────────────────

    private void BathroomPose()
    {
        if (!Busy || _pose <= 0f || _visual == null || !_visual.activeInHierarchy || _animator == null || !_animator.isHuman) return;
        float w = Mathf.SmoothStep(0f, 1f, _pose), t = Time.unscaledTime;
        var body = _visual.transform; Vector3 fwd = body.forward, right = body.right;
        Transform B(HumanBodyBones b) => _animator.GetBoneTransform(b);
        var hips = B(HumanBodyBones.Hips); var spine = B(HumanBodyBones.Spine); var head = B(HumanBodyBones.Head);
        var thighL = B(HumanBodyBones.LeftUpperLeg); var thighR = B(HumanBodyBones.RightUpperLeg);
        if (hips == null || thighL == null || thighR == null) return;
        void Bow(Transform b, float degrees) { if (b != null) b.rotation = Quaternion.AngleAxis(degrees * w, right) * b.rotation; }

        if (_doing == Doing.Sit && _stall != null)
        {
            var seat = _stall.seat;
            var to = seat.SeatPoint + Vector3.up * 0.15f - fwd * 0.06f;
            float drop = hips.position.y - (thighL.position.y + thighR.position.y) * 0.5f;
            if (Mathf.Abs(drop) > 0.15f) to.y += drop;                                    // the suited boss's hips bone sits at the feet
            hips.position = Vector3.Lerp(hips.position, to, w);
            Bow(spine, 16f + Mathf.Sin(t * 1.3f) * 1.5f);
            float strain = _noise != null && _noise.isPlaying ? 1f : 0f;
            Bow(head, 6f + strain * (8f + Mathf.Sin(t * 31f) * 1.2f));
            for (int side = -1; side <= 1; side += 2)
            {
                bool r = side > 0;
                var thigh = r ? thighR : thighL; var shin = B(r ? HumanBodyBones.RightLowerLeg : HumanBodyBones.LeftLowerLeg); var foot = B(r ? HumanBodyBones.RightFoot : HumanBodyBones.LeftFoot);
                if (shin == null || foot == null) continue;
                var flat = foot.rotation;
                var floor = new Vector3(to.x, body.position.y + 0.09f, to.z) + fwd * 0.44f + right * (0.13f * side);
                Bend(thigh, shin, foot, floor, fwd + Vector3.up * 0.35f, w);
                foot.rotation = flat;
                Hand(r, shin.position + Vector3.up * 0.10f - fwd * 0.06f, w);             // on the knees
            }
            return;
        }
        if (_doing == Doing.Pee)
        {
            Bow(spine, -4f); Bow(head, 16f + Mathf.Sin(t * 0.7f) * 5f);
            var at = (thighL.position + thighR.position) * 0.5f + fwd * 0.17f + Vector3.up * 0.05f;
            Hand(true, at + right * 0.05f, w); Hand(false, at - right * 0.05f, w);
            return;
        }
        if (_doing != Doing.Wash || _sink == null) return;
        Bow(spine, 14f); Bow(head, 10f);
        float rub = Mathf.Sin(t * 11f) * 0.045f;
        Hand(true, _sink.tap.position + right * 0.05f + fwd * rub, w); Hand(false, _sink.tap.position - right * 0.05f - fwd * rub, w);
    }

    private void Hand(bool r, Vector3 to, float w)
    {
        var u = _animator.GetBoneTransform(r ? HumanBodyBones.RightUpperArm : HumanBodyBones.LeftUpperArm); var l = _animator.GetBoneTransform(r ? HumanBodyBones.RightLowerArm : HumanBodyBones.LeftLowerArm);
        var h = _animator.GetBoneTransform(r ? HumanBodyBones.RightHand : HumanBodyBones.LeftHand);
        if (u != null && l != null && h != null) Bend(u, l, h, to - _visual.transform.forward * 0.06f, _visual.transform.right * (r ? 0.7f : -0.7f) - Vector3.up, w);
    }

    private static void Bend(Transform a, Transform b, Transform c, Vector3 to, Vector3 pole, float w)
    {
        Quaternion a0 = a.rotation, b0 = b.rotation;
        BreakActivity.SolveTwoBone(a, b, c, to, pole);
        a.rotation = Quaternion.Slerp(a0, a.rotation, w); b.rotation = Quaternion.Slerp(b0, b.rotation, w);
    }

    // ── the line on screen ────────────────────────────────────────────────────────────────────────────────

    private void DrawPrompt()
    {
        if (string.IsNullOrEmpty(_prompt) || Event.current.type != EventType.Repaint || UIModalGuard.IsCapturing) return;
        float k = Screen.height / 1080f;
        _promptStyle ??= new GUIStyle { font = ReadableFont.Bold, alignment = TextAnchor.MiddleLeft, normal = { textColor = Color.white } };
        _keyStyle ??= new GUIStyle { font = ReadableFont.Bold, alignment = TextAnchor.MiddleCenter, normal = { textColor = new Color(0.07f, 0.10f, 0.17f) } };
        _promptStyle.fontSize = _keyStyle.fontSize = Mathf.RoundToInt(26 * k);
        float text = _promptStyle.CalcSize(new GUIContent(_prompt)).x, key = _useKey ? 40f * k : 0f, gap = _useKey ? 14f * k : 0f, pad = 16f * k, high = 60f * k;
        var box = new Rect((Screen.width - text - key - gap - 2 * pad) * 0.5f, Screen.height * 0.66f, text + key + gap + 2 * pad, high);
        GUI.DrawTexture(box, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, new Color(0.05f, 0.08f, 0.15f, 0.82f), 0f, 12f * k);
        if (_useKey)
        {
            var cap = new Rect(box.x + pad, box.y + 10f * k, key, 40f * k);
            GUI.DrawTexture(cap, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, new Color(1f, 0.80f, 0.25f), 0f, 8f * k);
            GUI.Label(cap, "F", _keyStyle);
        }
        GUI.Label(new Rect(box.x + pad + key + gap, box.y, text + 4f, high), _prompt, _promptStyle);
    }
}
