using GameCore.Economy;
using GameCore.Services;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;

/// <summary>
/// Drivable Reach Truck operation for V mode (2026-12-30).
/// Left-click an unoccupied reach truck (or press F next to it) to mount onto OperatorAnchor:
///   - Operator stands tall (ducking suppressed), rotated 45° counter-clockwise.
///   - Camera pivot sits at eye level in first person; cage/mast/forks are ignored when zooming out.
///   - Camera turns smoothly with the reach truck (mouse drag overrides freely).
///   - Dead man pedal engages on mount, starting a subtle electric battery hum.
///   - WASD drives at reach-truck speed (3.2 m/s), Spacebar honks forklift honking.wav.
///   - Right hand tracks the tilting joystick; left hand holds the left front cage pole.
///   - Heavy chassis + tall mast collision + gravity: hard impacts/dock falls cause damage, sparks,
///     dust puffs, thud audio, and can set the truck on fire.
///   - Health bar driven by <see cref="MachineCondition"/>; pieces break off on hits, the forks snap off at 10%,
///     and at 0 it blows up and burns. Your mechanic or Crownson (1 day to arrive) repairs it.
/// </summary>
public sealed partial class JumpInPlayer
{
    private MHEOperatorSlot _drivingSlot;
    private GameObject _drivingTruck;
    private Transform _drivingAnchor;
    private Transform _joystickPivot;
    private AiNavigation _truckAi;
    private NavMeshAgent _truckAgent;
    private VehicleThrottleAudio _truckAudio;
    private MachineCondition _truckCondition;
    private ReachTruckDamageFX _truckFX;
    private Transform _truckChassis;
    private bool _truckAiWasEnabled;
    private bool _truckAgentWasEnabled;
    private bool _truckAgentUpdPos, _truckAgentUpdRot;
    private float _truckSpeed;           // signed m/s (+ = forward toward forks, - = reverse)
    private float _truckVelY;            // vertical velocity for gravity
    private float _prevTruckSpeed;
    // High-COG (14 ft mast) spring-damper tilt & wobble state (deg & deg/s)
    private float _tiltPitch, _tiltPitchVel;
    private float _tiltRoll, _tiltRollVel;
    private float _joyPitch, _joyRoll;   // smoothed joystick tilt angles (deg)
    private AudioSource _humSource;
    private AudioSource _hornSource;
    private AudioSource _thudSource;
    private AudioSource _scrapeSource;
    private GameObject _fpHandProxy;
    private int _mountFrame = -1;
    private float _lastImpactAt = -10f;
    private float _lastScrapeAt = -10f;
    private float _camShake;

    private static AudioClip s_thudClip;
    private static AudioClip s_scrapeClip;
    private static AudioClip s_blowoutClip;
    private static AudioClip s_synthHornClip;

    private const float ReachDriveSpeed = 3.2f;    // 20% slower than AI RT_Full speed (4.0 m/s)
    private const float ReachTurnSpeed = 84f;      // deg/s (-20% matching feel)
    private const float ReachAccel = 6.5f;         // weighty feel (~4-ton reach truck)
    private const float ReachDecel = 9.0f;
    private const float TruckGravity = 20f;        // m/s^2
    private const float JoyMaxPitch = 18f;         // forward/back tilt (deg)
    private const float JoyMaxRoll = 16f;          // left/right tilt (deg)
    private const float HumIdleVolume = 0.055f;    // subtle battery-powered dead man hum
    private const float HumDriveVolume = 0.125f;
    private const float OperatorYawOffset = -45f;  // 45° counter-clockwise stand-up stance
    private const float ForksSnapDamage = 90f;     // 10% life left

    // Measured directly from Assets/_Project/Prefabs/MHE/RT_Full.prefab ReachChassis/Handle mesh bounds.
    private static readonly Vector3 JoystickBaseLocal = new(0.000f, 1.158f, 0.008f);
    private static readonly Vector3 JoystickGripOffset = new(0.000f, 0.125f, 0.000f);
    // Left hand grip on the LEFT front/side cage pole (operator faces -Z, so +X is their left side).
    private static readonly Vector3 LeftPoleGripLocal = new(0.42f, 1.28f, -0.05f);

    public bool IsDrivingReachTruck => _drivingTruck != null;

    /// <summary>True when <paramref name="slot"/> is an unoccupied reach truck (RT_*).</summary>
    private static bool IsDrivableReachTruck(MHEOperatorSlot slot)
    {
        if (slot == null || slot.IsOccupied || slot.IsPalletJack) return false;
        string n = slot.gameObject.name;
        return n.StartsWith("RT_", System.StringComparison.OrdinalIgnoreCase)
            || n.IndexOf("Reach", System.StringComparison.OrdinalIgnoreCase) >= 0;
    }

    private void TryMountReachTruck(MHEOperatorSlot slot)
    {
        if (slot == null || _drivingTruck != null || !IsDrivableReachTruck(slot)) return;

        var cond = MachineCondition.Of(slot);
        if (cond != null && cond.OutOfService)
        {
            if (cond.State == MachineState.OutsideOrdered)
            {
                long minsLeft = System.Math.Max(0, cond.OutsideDue - GameWeek.NowMinute);
                UIToast.Show($"Reach truck is out of service. Crownson gets here in about {minsLeft / 60}h {minsLeft % 60}m.", 3.5f);
                return;
            }
            if (MaintenanceShop.All.Count > 0)
            {
                UIToast.Show("This reach truck is <b>KAPUT</b>. Your mechanic fixes it: Maintenance > Repair.", 3.5f);
                return;
            }
            // No maintenance shop: Crownson.
            string no = MaintenanceService.WhyNoOutside(cond);
            if (no != null) UIToast.Show($"Reach truck is kaput. Crownson: {no}", 3.5f);
            else if (MaintenanceService.CallOutside(cond)) UIToast.Show("<b>Crownson</b> is called. They get here in a day.", 4.5f);
            return;
        }

        CancelPointClick();
        if (Busy) Finish(true);
        if (Climbing) LeaveClimb();

        _drivingSlot = slot;
        _drivingTruck = slot.gameObject;
        _drivingAnchor = slot.OperatorAnchor != null ? slot.OperatorAnchor : _drivingTruck.transform;
        _truckCondition = cond ?? (_drivingTruck.GetComponent<EquipmentBattery>() is { } bat ? MachineCondition.Attach(bat) : null);
        _truckFX = ReachTruckDamageFX.Attach(_drivingTruck);
        _truckFX?.SetDriving(true);
        _truckChassis = _drivingTruck.transform.Find("ReachChassis");
        _truckSpeed = 0f;
        _prevTruckSpeed = 0f;
        _truckVelY = 0f;
        _tiltPitch = _tiltPitchVel = _tiltRoll = _tiltRollVel = 0f;
        _joyPitch = _joyRoll = 0f;
        _camShake = 0f;
        _mountFrame = Time.frameCount;

        // Pause AI and NavMeshAgent while the player drives manually.
        _truckAi = _drivingTruck.GetComponent<AiNavigation>();
        if (_truckAi != null)
        {
            _truckAiWasEnabled = _truckAi.enabled;
            _truckAi.enabled = false;
        }
        _truckAgent = _drivingTruck.GetComponent<NavMeshAgent>();
        if (_truckAgent != null)
        {
            _truckAgentWasEnabled = _truckAgent.enabled;
            _truckAgentUpdPos = _truckAgent.updatePosition;
            _truckAgentUpdRot = _truckAgent.updateRotation;
            _truckAgent.enabled = false;
        }
        _truckAudio = _drivingTruck.GetComponent<VehicleThrottleAudio>();
        if (_truckAudio != null) _truckAudio.enabled = false;

        // Immediately ignore the reach truck's cage/canopy/mast in camera collision.
        if (_solids != null) _solids.SetIgnoreRoot(_drivingTruck.transform);
        else JumpInSolids.IgnoreRoot = _drivingTruck.transform;
        if (_view != null)
        {
            _view.ExtraIgnore = _drivingTruck.transform;
            _view.PivotHeight = EyeHeight;
            _view.PivotDrop = 0f;
        }

        if (_motor != null) _motor.enabled = false;
        if (_controller != null) _controller.enabled = false;

        _duck?.Undo();
        _drop = 0f;

        _joystickPivot = EnsureJoystickPivot(_drivingTruck.transform);
        StartTruckAudio();
        SyncBodyToTruck();

        if (_animator != null && _animator.runtimeAnimatorController != null && _animator.isActiveAndEnabled)
        {
            _animator.SetFloat(SpeedParam, 0f);
            _animator.CrossFadeInFixedTime(MoveState, 0.1f, 0);
        }

        UIToast.Show("Driving reach truck — WASD drive, Space horn, F step off.", 3.5f);
    }

    private void SprayPieces(Vector3 point, Vector3 normal, float strength01, int count)
    {
        if (_drivingTruck == null) return;
        ForkliftDebris.Spray(point, normal, strength01, count, _drivingTruck.transform.position.y, _solids != null ? _solids.Physics3D : (PhysicsScene?)null);
    }

    private float _lastCrashAt = -10f;

    private void ApplyTruckDamage(float amount, Vector3 hitPoint, bool fromFall)
    {
        if (_truckCondition == null || amount <= 0f) return;
        float before = _truckCondition.Damage;
        _truckCondition.AddDamage(amount);
        BossFile.Crashed(_truckCondition.Damage - before, Time.unscaledTime - _lastCrashAt > 2f);
        _lastCrashAt = Time.unscaledTime;
        float health = Mathf.Max(0f, 100f - _truckCondition.Damage);

        float hurt = Mathf.Clamp01(amount / 30f);
        _truckFX?.Shake(hurt);
        SprayPieces(hitPoint, _drivingTruck.transform.position - hitPoint, hurt, 1 + Mathf.RoundToInt(hurt * 5f));
        if (_truckCondition.Damage >= ForksSnapDamage && !_truckCondition.ForksOff)
        {
            _truckFX?.SnapForks();
            PlayImpactThud(1f);
            UIToast.Show("The <b>FORKS</b> snapped off!", 3.5f);
        }

        if (_truckCondition.Damage >= MaintenanceRules.Broken)
        {
            _truckSpeed = 0f;
            _truckCondition.SetState(MachineState.Broken);
            SprayPieces(_drivingTruck.transform.position + Vector3.up, Vector3.zero, 1f, 14);
            _truckFX?.Explode(RoofAbove(_drivingTruck.transform.position) ?? _drivingTruck.transform.position.y + 8f);
            BossFile.KilledForklift(_truckFX != null && _truckFX.Burning);
            _camShake = 0.35f;
            PlayBlowout(_drivingTruck.transform.position);
            StopTruckAudio();
            UIToast.Show(MaintenanceShop.All.Count > 0 ? "REACH TRUCK <b>KAPUT</b>! Put the fire out, then Maintenance > Repair."
                : "REACH TRUCK <b>KAPUT</b>! Put the fire out, then call Crownson (F on the truck).", 5f);
            DismountReachTruck();
        }
    }

    private void DismountReachTruck()
    {
        if (_drivingTruck == null) return;

        StopTruckAudio();
        // no forks, no work: it stays put until it is repaired
        if (_truckCondition != null && _truckCondition.ForksOff && _truckCondition.State == MachineState.Working) _truckCondition.SetState(MachineState.Broken);
        if (_joystickPivot != null) _joystickPivot.localRotation = Quaternion.identity;
        if (_truckChassis != null) _truckChassis.localRotation = Quaternion.identity;
        _truckFX?.SetDriving(false);
        _joyPitch = _joyRoll = 0f;
        _tiltPitch = _tiltPitchVel = _tiltRoll = _tiltRollVel = 0f;
        _camShake = 0f;

        if (_fpHandProxy != null) { Destroy(_fpHandProxy); _fpHandProxy = null; }

        Vector3 exitPos = _drivingTruck.transform.TransformPoint(new Vector3(1.15f, 0f, 0.25f));
        exitPos.y = _drivingTruck.transform.position.y;
        float exitYaw = _drivingTruck.transform.eulerAngles.y;

        if (_truckAudio != null) _truckAudio.enabled = true;
        if (_truckAgent != null)
        {
            _truckAgent.enabled = _truckAgentWasEnabled;
            _truckAgent.updatePosition = _truckAgentUpdPos;
            _truckAgent.updateRotation = _truckAgentUpdRot;
            if (_truckAgent.enabled && NavMesh.SamplePosition(_drivingTruck.transform.position, out var hit, 3f, NavMesh.AllAreas))
                _truckAgent.Warp(hit.position);
        }
        if (_truckAi != null) _truckAi.enabled = _truckAiWasEnabled;

        if (_solids != null && JumpInSolids.IgnoreRoot == _drivingTruck.transform) _solids.SetIgnoreRoot(null);
        else if (JumpInSolids.IgnoreRoot == _drivingTruck.transform) JumpInSolids.IgnoreRoot = null;
        if (_view != null && _view.ExtraIgnore == _drivingTruck.transform) _view.ExtraIgnore = null;

        _drivingTruck = null;
        _drivingSlot = null;
        _drivingAnchor = null;
        _joystickPivot = null;
        _truckAi = null;
        _truckAgent = null;
        _truckAudio = null;
        _truckCondition = null;
        _truckFX = null;
        _truckChassis = null;
        _truckSpeed = 0f;
        _prevTruckSpeed = 0f;
        _truckVelY = 0f;

        if (_controller != null && _motor != null)
        {
            _motor.Teleport(exitPos, exitYaw);
            _motor.enabled = true;
            _controller.enabled = true;
        }
        if (_body != null) _body.transform.SetPositionAndRotation(exitPos, Quaternion.Euler(0f, exitYaw, 0f));
        if (_visual != null) { _visual.transform.localPosition = Vector3.zero; _visual.transform.localRotation = Quaternion.identity; }
        if (_view != null) { _view.PivotHeight = EyeHeight; _view.PivotDrop = 0f; }
        _lastGround = exitPos;
    }

    private void LeaveReachTruck()
    {
        if (_drivingTruck != null) DismountReachTruck();
    }

    private bool ReachTruckUpdate(Keyboard keyboard)
    {
        if (_drivingTruck == null) return false;

        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
        bool keys = !Blocked();

        float throttle = 0f;
        float steer = 0f;
        if (keys && keyboard != null)
        {
            if (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed) throttle += 1f;
            if (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed) throttle -= 1f;
            if (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed) steer += 1f;
            if (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed) steer -= 1f;
            // Hold Spacebar to loop the forklift horn incessantly while held down.
            UpdateHorn(keyboard.spaceKey.isPressed);
        }
        else
        {
            UpdateHorn(false);
        }

        float targetSpeed = throttle * ReachDriveSpeed;
        float rate = Mathf.Abs(targetSpeed) > Mathf.Abs(_truckSpeed) ? ReachAccel : ReachDecel;
        _truckSpeed = Mathf.MoveTowards(_truckSpeed, targetSpeed, rate * dt);

        float turnSign = _truckSpeed < -0.15f ? -1f : 1f;
        float yawDelta = 0f;
        if (Mathf.Abs(steer) > 0.01f)
        {
            yawDelta = steer * turnSign * ReachTurnSpeed * dt;
            _drivingTruck.transform.Rotate(0f, yawDelta, 0f, Space.World);
        }

        if (_view != null && Mathf.Abs(yawDelta) > 0.001f && !_view.IsTurning)
            _view.Place(_view.Yaw + yawDelta, _view.Pitch, _view.WantedDistance);

        if (Mathf.Abs(_truckSpeed) > 0.005f)
        {
            Vector3 fwd = -_drivingTruck.transform.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude > 0.001f)
            {
                fwd.Normalize();
                Vector3 moveDir = _truckSpeed >= 0f ? fwd : -fwd;
                float moveDist = Mathf.Abs(_truckSpeed) * dt;

                if (CheckTruckCollision(moveDir, moveDist, out RaycastHit hit))
                {
                    float impactSpeed = Mathf.Abs(_truckSpeed);
                    _drivingTruck.transform.position += moveDir * Mathf.Max(0f, hit.distance - 0.03f);
                    _drivingTruck.transform.position -= moveDir * Mathf.Min(0.08f, impactSpeed * 0.02f);
                    _truckSpeed = -_truckSpeed * 0.18f;

                    bool hardHit = impactSpeed > 0.55f && Time.unscaledTime - _lastImpactAt > 0.28f;
                    bool scraping = Time.unscaledTime - _lastScrapeAt > 0.10f;
                    if (hardHit)
                    {
                        _lastImpactAt = Time.unscaledTime;
                        _lastScrapeAt = Time.unscaledTime;
                        float s = Mathf.Clamp01(impactSpeed / ReachDriveSpeed);
                        PlayImpactThud(s);
                        ReachTruckDamageFX.SpawnImpact(hit.point, hit.normal, s, hard: true);
                        // Subtle high-COG teeter impulse on hard hit (halved so it feels heavy, not bouncy).
                        _tiltPitchVel += (_truckSpeed >= 0f ? -1f : 1f) * Mathf.Lerp(14f, 32f, s);
                        _tiltRollVel += (Random.value > 0.5f ? 1f : -1f) * Mathf.Lerp(5f, 12f, s);
                        _camShake = Mathf.Max(_camShake, Mathf.Lerp(0.06f, 0.22f, s));
                        ApplyTruckDamage(Mathf.Lerp(3f, 14f, s), hit.point, fromFall: false);
                        if (_drivingTruck == null) return true;
                    }
                    else if (scraping && Mathf.Abs(throttle) > 0.1f)
                    {
                        _lastScrapeAt = Time.unscaledTime;
                        PlayScrape(0.6f);
                        ReachTruckDamageFX.SpawnImpact(hit.point, hit.normal, 0.55f, hard: false);
                        _tiltPitchVel += (_truckSpeed >= 0f ? -1f : 1f) * 4f;
                    }
                }
                else
                {
                    _drivingTruck.transform.position += moveDir * moveDist;
                    BossFile.Drove(moveDist);
                }
            }
        }

        ApplyTruckGravity(dt);
        if (_drivingTruck == null) return true;

        // Subtle high-COG spring-damper tilt & wobble (cut in half with higher damping so it never feels bouncy).
        float accel = dt > 0.0001f ? (_truckSpeed - _prevTruckSpeed) / dt : 0f;
        _prevTruckSpeed = _truckSpeed;
        float targetTiltPitch = Mathf.Clamp(accel * 0.42f, -2.8f, 2.8f);
        float centrifugal = Mathf.Abs(_truckSpeed) * steer * turnSign;
        float targetTiltRoll = Mathf.Clamp(centrifugal * 1.2f, -4.2f, 4.2f);

        const float springK = 30f;
        const float damping = 8.5f;
        _tiltPitchVel += ((targetTiltPitch - _tiltPitch) * springK - _tiltPitchVel * damping) * dt;
        _tiltRollVel += ((targetTiltRoll - _tiltRoll) * springK - _tiltRollVel * damping) * dt;
        _tiltPitch = Mathf.Clamp(_tiltPitch + _tiltPitchVel * dt, -5.5f, 5.5f);
        _tiltRoll = Mathf.Clamp(_tiltRoll + _tiltRollVel * dt, -6.5f, 6.5f);
        if (_truckChassis != null)
            _truckChassis.localRotation = Quaternion.Euler(_tiltPitch, 0f, _tiltRoll);

        _duck?.Undo();
        _drop = 0f;
        SyncBodyToTruck();

        if (_view != null)
        {
            _view.PivotHeight = EyeHeight;
            _view.PivotDrop = 0f;
        }

        if (_camShake > 0.001f)
        {
            _camShake = Mathf.MoveTowards(_camShake, 0f, dt * 1.1f);
            if (_camera != null)
                _camera.transform.position += Random.insideUnitSphere * (_camShake * 0.25f);
        }

        float targetPitch = throttle * -JoyMaxPitch;
        float targetRoll = steer * -JoyMaxRoll;
        float joyLerp = 1f - Mathf.Exp(-14f * dt);
        _joyPitch = Mathf.Lerp(_joyPitch, targetPitch, joyLerp);
        _joyRoll = Mathf.Lerp(_joyRoll, targetRoll, joyLerp);
        if (_joystickPivot != null)
            _joystickPivot.localRotation = Quaternion.Euler(_joyPitch, 0f, _joyRoll);

        if (_humSource != null && _humSource.isPlaying)
        {
            float speed01 = Mathf.Clamp01(Mathf.Abs(_truckSpeed) / ReachDriveSpeed);
            _humSource.pitch = Mathf.Lerp(0.78f, 1.18f, speed01);
            _humSource.volume = Mathf.Lerp(HumIdleVolume, HumDriveVolume, speed01) * AudioManager.GameVolumeLevel;
        }

        if (_steps != null && _steps.isPlaying) _steps.Stop();
        Vector3 pivot = _body.transform.position + Vector3.up * EyeHeight;
        _solids.Sight(pivot, pivot + Quaternion.Euler(_view.Pitch, _view.Yaw, 0f) * Vector3.back * _view.WantedDistance);
        _solids.Ceiling(_body.transform.position, RoofAbove(_body.transform.position));

        Offer("Step off reach truck", DismountReachTruck);

        if (keys && keyboard != null && keyboard.fKey.wasPressedThisFrame && Time.frameCount != _mountFrame)
        {
            DismountReachTruck();
            return true;
        }

        UpdateFirstPersonHandVisibility();
        return true;
    }

    private void ApplyTruckGravity(float dt)
    {
        if (_drivingTruck == null) return;
        Vector3 pos = _drivingTruck.transform.position;
        Vector3 origin = pos + Vector3.up * 0.75f;
        float groundY = float.MinValue;
        bool foundGround = false;

        var hits = Physics.RaycastAll(origin, Vector3.down, 12f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < hits.Length; i++)
        {
            var h = hits[i];
            if (h.collider == null || h.normal.y < 0.65f) continue;
            if (h.collider.transform.IsChildOf(_drivingTruck.transform) || IsOwnCollider(h.collider)) continue;
            if (h.point.y > groundY) { groundY = h.point.y; foundGround = true; }
        }

        if (_solids != null && _solids.Physics3D.Raycast(origin, Vector3.down, out var sh, 12f, Physics.AllLayers, QueryTriggerInteraction.Ignore))
        {
            if (sh.normal.y >= 0.65f && sh.point.y > groundY) { groundY = sh.point.y; foundGround = true; }
        }

        if (!foundGround) return;

        float above = pos.y - groundY;
        if (above > 0.04f || _truckVelY > 0.01f)
        {
            _truckVelY -= TruckGravity * dt;
            float nextY = pos.y + _truckVelY * dt;
            if (nextY <= groundY)
            {
                float impactVel = Mathf.Abs(_truckVelY);
                pos.y = groundY;
                _truckVelY = 0f;
                _drivingTruck.transform.position = pos;
                if (impactVel > 1.8f)
                {
                    float s = Mathf.Clamp01(impactVel / 8f);
                    PlayImpactThud(s);
                    ReachTruckDamageFX.SpawnImpact(pos + Vector3.up * 0.12f, Vector3.up, s, hard: true);
                    _tiltPitchVel += (Random.value > 0.5f ? 1f : -1f) * Mathf.Lerp(13f, 28f, s);
                    _tiltRollVel += (Random.value > 0.5f ? 1f : -1f) * Mathf.Lerp(11f, 24f, s);
                    _camShake = Mathf.Max(_camShake, Mathf.Lerp(0.10f, 0.30f, s));
                    // Driving off a dock causes serious damage (35–75 points) and can ignite a fire!
                    if (impactVel > 3.2f)
                    {
                        float dmg = Mathf.Lerp(32f, 75f, Mathf.InverseLerp(3.2f, 8.5f, impactVel));
                        ApplyTruckDamage(dmg, pos + Vector3.up * 0.5f, fromFall: true);
                    }
                }
            }
            else
            {
                pos.y = nextY;
                _drivingTruck.transform.position = pos;
            }
        }
        else if (above >= -0.45f)
        {
            pos.y = groundY;
            _truckVelY = 0f;
            _drivingTruck.transform.position = pos;
        }
    }

    private bool CheckTruckCollision(Vector3 moveDir, float moveDist, out RaycastHit bestHit)
    {
        bestHit = default;
        if (_drivingTruck == null) return false;

        Quaternion rot = _drivingTruck.transform.rotation;
        float castDist = moveDist + 0.14f;
        float bestDist = float.MaxValue;
        RaycastHit hitResult = default;
        bool found = false;

        Vector3 chassisCenter = _drivingTruck.transform.TransformPoint(new Vector3(0f, 0.95f, -0.35f));
        Vector3 chassisHalf = new Vector3(0.52f, 0.72f, 0.90f);

        Vector3 mastCenter = _drivingTruck.transform.TransformPoint(new Vector3(0f, 2.40f, -0.58f));
        Vector3 mastHalf = new Vector3(0.36f, 1.40f, 0.28f);

        void TestBox(Vector3 center, Vector3 half)
        {
            var hits = Physics.BoxCastAll(center, half, moveDir, rot, castDist,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits.Length; i++)
            {
                var h = hits[i];
                if (h.collider == null || h.distance <= 0.0001f) continue;
                if (h.collider.transform.IsChildOf(_drivingTruck.transform)) continue;
                if (IsOwnCollider(h.collider)) continue;
                if (h.normal.y > 0.75f) continue;
                if (h.distance < bestDist) { bestDist = h.distance; hitResult = h; found = true; }
            }

            if (_solids != null && _solids.Physics3D.BoxCast(center, half, moveDir, out var sh, rot, castDist,
                Physics.AllLayers, QueryTriggerInteraction.Ignore))
            {
                if (sh.distance > 0.0001f && sh.normal.y <= 0.75f && sh.distance < bestDist)
                {
                    bestDist = sh.distance;
                    hitResult = sh;
                    found = true;
                }
            }
        }

        TestBox(chassisCenter, chassisHalf);
        TestBox(mastCenter, mastHalf);
        bestHit = hitResult;
        return found;
    }

    private void ReachTruckPose()
    {
        if (_drivingTruck == null || _visual == null || _animator == null || !_animator.isHuman) return;

        var spine = _animator.GetBoneTransform(HumanBodyBones.Spine);
        var chest = _animator.GetBoneTransform(HumanBodyBones.Chest);
        Vector3 right = _visual.transform.right;
        Vector3 fwd = _visual.transform.forward;

        float accelLean = (-_joyPitch / JoyMaxPitch) * 6f;
        float steerLean = (-_joyRoll / JoyMaxRoll) * 7f;
        LedgeClimbPose.ApplyBoneRot(spine, accelLean * 0.6f, right);
        LedgeClimbPose.ApplyBoneRot(chest, accelLean * 0.4f, right);
        LedgeClimbPose.ApplyBoneRot(spine, steerLean * 0.6f, fwd);
        LedgeClimbPose.ApplyBoneRot(chest, steerLean * 0.4f, fwd);

        Vector3 gripTarget = _joystickPivot != null
            ? _joystickPivot.TransformPoint(JoystickGripOffset)
            : _drivingTruck.transform.TransformPoint(JoystickBaseLocal + JoystickGripOffset);

        Vector3 poleR = (right * 0.65f - Vector3.up * 0.55f - fwd * 0.45f).normalized;
        LedgeClimbPose.SolveTwoBoneIK(
            _animator.GetBoneTransform(HumanBodyBones.RightUpperArm),
            _animator.GetBoneTransform(HumanBodyBones.RightLowerArm),
            _animator.GetBoneTransform(HumanBodyBones.RightHand),
            gripTarget, poleR, 1f);

        Vector3 leftGripTarget = _drivingTruck.transform.TransformPoint(LeftPoleGripLocal);
        Vector3 poleL = (-right * 0.70f - Vector3.up * 0.45f - fwd * 0.50f).normalized;
        LedgeClimbPose.SolveTwoBoneIK(
            _animator.GetBoneTransform(HumanBodyBones.LeftUpperArm),
            _animator.GetBoneTransform(HumanBodyBones.LeftLowerArm),
            _animator.GetBoneTransform(HumanBodyBones.LeftHand),
            leftGripTarget, poleL, 1f);

        if (_fpHandProxy != null && _fpHandProxy.activeSelf)
        {
            _fpHandProxy.transform.position = gripTarget;
            _fpHandProxy.transform.rotation = _joystickPivot != null
                ? _joystickPivot.rotation
                : _drivingTruck.transform.rotation;
        }
    }

    private void SyncBodyToTruck()
    {
        if (_drivingAnchor == null || _body == null || _controller == null) return;
        Quaternion standRot = _drivingAnchor.rotation * Quaternion.Euler(0f, OperatorYawOffset, 0f);
        _controller.transform.SetPositionAndRotation(_drivingAnchor.position, standRot);
        _body.transform.SetPositionAndRotation(_drivingAnchor.position, standRot);
        if (_visual != null)
        {
            _visual.transform.localPosition = Vector3.zero;
            _visual.transform.localRotation = Quaternion.identity;
        }
        _bodyTurn = 0f;
    }

    private static Transform EnsureJoystickPivot(Transform truckRoot)
    {
        var chassis = truckRoot.Find("ReachChassis");
        if (chassis == null) return null;

        var existing = chassis.Find("HandlePivot");
        if (existing != null) return existing;

        var handle = chassis.Find("Handle");
        if (handle == null) return null;

        var pivot = new GameObject("HandlePivot").transform;
        pivot.SetParent(chassis, false);
        pivot.localPosition = JoystickBaseLocal;
        pivot.localRotation = Quaternion.identity;
        handle.SetParent(pivot, true);
        return pivot;
    }

    private void StartTruckAudio()
    {
        if (_drivingTruck == null) return;

        if (_humSource == null)
        {
            _humSource = _drivingTruck.AddComponent<AudioSource>();
            _humSource.loop = true;
            _humSource.playOnAwake = false;
            _humSource.spatialBlend = 0.65f;
            _humSource.minDistance = 1.5f;
            _humSource.maxDistance = 14f;
        }
        AudioClip runClip = null;
        if (_truckAudio != null)
        {
            var field = typeof(VehicleThrottleAudio).GetField("runningClip",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            if (field != null) runClip = field.GetValue(_truckAudio) as AudioClip;
        }
        if (runClip == null) runClip = Resources.Load<AudioClip>("Audio/forklift_running");
        if (runClip != null)
        {
            _humSource.clip = runClip;
            _humSource.volume = HumIdleVolume * AudioManager.GameVolumeLevel;
            _humSource.pitch = 0.78f;
            _humSource.Play();
        }

        if (_hornSource == null)
        {
            _hornSource = _drivingTruck.AddComponent<AudioSource>();
            _hornSource.loop = false;
            _hornSource.playOnAwake = false;
            _hornSource.spatialBlend = 0.5f;
            _hornSource.minDistance = 3f;
            _hornSource.maxDistance = 28f;
        }

        if (_thudSource == null)
        {
            _thudSource = _drivingTruck.AddComponent<AudioSource>();
            _thudSource.loop = false;
            _thudSource.playOnAwake = false;
            _thudSource.spatialBlend = 0.2f; // loud and clear right at the operator
            _thudSource.minDistance = 4f;
            _thudSource.maxDistance = 30f;
        }

        if (_scrapeSource == null)
        {
            _scrapeSource = _drivingTruck.AddComponent<AudioSource>();
            _scrapeSource.loop = false;
            _scrapeSource.playOnAwake = false;
            _scrapeSource.spatialBlend = 0.2f;
            _scrapeSource.minDistance = 4f;
            _scrapeSource.maxDistance = 24f;
        }
    }

    private void StopTruckAudio()
    {
        if (_humSource != null) { _humSource.Stop(); Destroy(_humSource); _humSource = null; }
        if (_hornSource != null) { _hornSource.Stop(); Destroy(_hornSource); _hornSource = null; }
        if (_thudSource != null) { _thudSource.Stop(); Destroy(_thudSource); _thudSource = null; }
        if (_scrapeSource != null) { _scrapeSource.Stop(); Destroy(_scrapeSource); _scrapeSource = null; }
    }

    private void UpdateHorn(bool held)
    {
        if (_hornSource == null) return;
        if (held)
        {
            AudioClip clip = (_truckAudio != null && _truckAudio.HonkClip != null)
                ? _truckAudio.HonkClip
                : VehicleThrottleAudio.SharedHonkClip;
            if (clip == null) clip = GetSynthHornClip();
            if (_hornSource.clip != clip) _hornSource.clip = clip;
            _hornSource.loop = true;
            _hornSource.volume = 0.85f * Mathf.Max(0.35f, AudioManager.GameVolumeLevel);
            if (!_hornSource.isPlaying) _hornSource.Play();
        }
        else if (_hornSource.isPlaying)
        {
            _hornSource.Stop();
        }
    }

    private static void PlayBlowout(Vector3 pos)
    {
        s_blowoutClip ??= BuildBlowoutClip();
        AudioSource.PlayClipAtPoint(s_blowoutClip, pos + Vector3.up * 0.9f, Mathf.Max(0.65f, AudioManager.GameVolumeLevel));
    }

    /// <summary>Synthesizes a punchy little engine/battery blowout explosion + steam hiss when health hits 0.</summary>
    private static AudioClip BuildBlowoutClip()
    {
        const int sr = 44100;
        const float dur = 1.05f;
        int n = (int)(sr * dur);
        float[] data = new float[n];
        uint rng = 4242u;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)sr;
            float boom = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(130f, 28f, Mathf.Clamp01(t / 0.45f)) * t) * Mathf.Exp(-t * 6.5f);
            float crack = Mathf.Sin(2f * Mathf.PI * 340f * t) * Mathf.Exp(-t * 22f) * 0.35f;
            rng = rng * 1664525u + 1013904223u;
            float noise = ((rng & 0xFFFF) / 32768f - 1f);
            float burst = noise * Mathf.Exp(-t * 9f) * 0.75f;
            float hiss = noise * Mathf.Exp(-t * 2.4f) * 0.22f * Mathf.Clamp01(t / 0.08f);
            data[i] = Mathf.Clamp((boom + crack + burst + hiss) * 0.95f, -1f, 1f);
        }
        var clip = AudioClip.Create("RT_Blowout", n, 1, sr, false);
        clip.SetData(data, 0);
        return clip;
    }

    private void PlayImpactThud(float strength01)
    {
        if (_thudSource == null) return;
        s_thudClip ??= BuildThudClip();
        _thudSource.pitch = Mathf.Lerp(0.82f, 1.08f, Random.value);
        _thudSource.PlayOneShot(s_thudClip, Mathf.Lerp(0.55f, 1.0f, strength01) * Mathf.Max(0.35f, AudioManager.GameVolumeLevel));
    }

    private void PlayScrape(float strength01)
    {
        if (_scrapeSource == null) return;
        s_scrapeClip ??= BuildScrapeClip();
        _scrapeSource.pitch = Mathf.Lerp(0.85f, 1.25f, Random.value);
        _scrapeSource.PlayOneShot(s_scrapeClip, Mathf.Lerp(0.35f, 0.75f, strength01) * Mathf.Max(0.35f, AudioManager.GameVolumeLevel));
    }

    private static AudioClip BuildScrapeClip()
    {
        const int sr = 44100;
        const float dur = 0.16f;
        int n = (int)(sr * dur);
        float[] data = new float[n];
        uint rng = 9001u;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)sr;
            float env = Mathf.Sin(Mathf.PI * t / dur);
            rng = rng * 1664525u + 1013904223u;
            float grit = ((rng & 0xFFFF) / 32768f - 1f);
            float screech = Mathf.Sin(2f * Mathf.PI * (640f + 90f * Mathf.Sin(t * 40f)) * t) * 0.25f;
            data[i] = Mathf.Clamp((grit * 0.55f + screech) * env, -1f, 1f);
        }
        var clip = AudioClip.Create("RT_Scrape", n, 1, sr, false);
        clip.SetData(data, 0);
        return clip;
    }

    private static AudioClip BuildThudClip()
    {
        const int sr = 44100;
        const float dur = 0.38f;
        int n = (int)(sr * dur);
        float[] data = new float[n];
        uint rng = 1337u;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)sr;
            float sub = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(115f, 38f, t / dur) * t) * Mathf.Exp(-t * 14f);
            float clank = Mathf.Sin(2f * Mathf.PI * 260f * t) * Mathf.Exp(-t * 28f) * 0.45f;
            rng = rng * 1664525u + 1013904223u;
            float noise = ((rng & 0xFFFF) / 32768f - 1f) * Mathf.Exp(-t * 32f) * 0.55f;
            data[i] = Mathf.Clamp((sub + clank + noise) * 0.9f, -1f, 1f);
        }
        var clip = AudioClip.Create("RT_ImpactThud", n, 1, sr, false);
        clip.SetData(data, 0);
        return clip;
    }

    private static AudioClip GetSynthHornClip()
    {
        if (s_synthHornClip != null) return s_synthHornClip;
        const int sr = 44100;
        const float dur = 0.28f;
        int n = (int)(sr * dur);
        float[] data = new float[n];
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)sr;
            float env = Mathf.Min(1f, t / 0.015f) * Mathf.Min(1f, (dur - t) / 0.04f);
            float wave = Mathf.Sin(2f * Mathf.PI * 410f * t) * 0.55f + Mathf.Sin(2f * Mathf.PI * 520f * t) * 0.45f;
            data[i] = Mathf.Clamp(wave * env * 0.65f, -1f, 1f);
        }
        s_synthHornClip = AudioClip.Create("RT_Horn", n, 1, sr, false);
        s_synthHornClip.SetData(data, 0);
        return s_synthHornClip;
    }

    /// <summary>World-space floating health bar is now drawn by <see cref="ReachTruckDamageFX"/> above the reach truck.</summary>
    private void DrawReachTruckHealth() { }

    private void UpdateFirstPersonHandVisibility()
    {
        bool fp = _view != null && _view.Distance < FirstPerson;
        if (!fp)
        {
            if (_fpHandProxy != null) _fpHandProxy.SetActive(false);
            return;
        }

        if (_fpHandProxy == null)
        {
            _fpHandProxy = new GameObject("[ReachTruckFPHand]") { hideFlags = HideFlags.DontSave };
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var gloveMat = new Material(shader);
            gloveMat.color = new Color(0.95f, 0.36f, 0.08f);

            var sleeveMat = new Material(shader);
            sleeveMat.color = new Color(0.16f, 0.16f, 0.18f);

            var palm = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(palm.GetComponent<Collider>());
            palm.transform.SetParent(_fpHandProxy.transform, false);
            palm.transform.localPosition = new Vector3(0f, 0.02f, 0.02f);
            palm.transform.localScale = new Vector3(0.09f, 0.065f, 0.11f);
            palm.GetComponent<Renderer>().sharedMaterial = gloveMat;

            var wrist = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(wrist.GetComponent<Collider>());
            wrist.transform.SetParent(_fpHandProxy.transform, false);
            wrist.transform.localPosition = new Vector3(0.01f, -0.01f, -0.14f);
            wrist.transform.localRotation = Quaternion.Euler(82f, -6f, 0f);
            wrist.transform.localScale = new Vector3(0.068f, 0.14f, 0.068f);
            wrist.GetComponent<Renderer>().sharedMaterial = sleeveMat;
        }

        _fpHandProxy.SetActive(true);
    }

    private static MHEOperatorSlot NearestDrivableReachTruck(Vector3 worldPos, float maxDist = 2.6f)
    {
        MHEOperatorSlot best = null;
        float bestSq = maxDist * maxDist;
        var all = MHEOperatorSlot.All;
        for (int i = 0; i < all.Count; i++)
        {
            var s = all[i];
            if (!IsDrivableReachTruck(s)) continue;
            float sq = (s.transform.position - worldPos).sqrMagnitude;
            if (sq < bestSq) { bestSq = sq; best = s; }
        }
        return best;
    }
}
