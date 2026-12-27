using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// What makes a posted security guard a character, not just a gate opener (Mr Savage, 2026-12-17). Added by <see cref="GuardPost"/>
/// next to <see cref="GuardController"/> and <see cref="GuardFlashlight"/>, removed when the guard leaves the post.
///
///  - Booth life: idle at the post, every 15-35 s they pass the time: music (note bubble), a stretch, a shoulder rub, paperwork, a coffee
///    (a mug in hand, a few sips), now and then a cigarette (the full Mixamo smoking routine, with smoke). Late at night a guard with
///    low Vigilance may nod off (head down, Z's) and jolt awake ("!") the moment a truck or car needs them.
///  - Gestures the gate code asks for: a salute for a worker arriving on time, a slow head shake and "?" for a late one, a nod to a truck
///    driver being waved in, and the standoff with a fired worker (hands on hips, "!", then pointing them off the property).
///  - Night: a light comes on in the shack (shack guard), and about once a game hour a guard takes the flashlight on a round of the yard
///    and the parking lot (the outbound guard if there are two; a lone guard only when nothing is waiting at the gate).
///
/// Everything is drawn over the animation in LateUpdate (bones aimed at targets) or played as a mood clip; nothing here moves the guard
/// except the patrol, which <see cref="GuardController.BeginPatrol"/> walks. Anything a truck or car needs wins at once.
/// </summary>
public class GuardFlair : MonoBehaviour
{
    private enum Habit { None, Clip, Coffee, Smoke, Doze }
    private enum Arms { None, Salute, Stance, Point }

    private GuardController _gc;
    private EmployeeIdentity _id;
    private Animator _vis;
    private EmoteBubble _bubble;
    private GuardFlashlight _torch;
    private static TruckYardManager s_yard;

    // habits
    private Habit _habit;
    private float _habitLeft, _habitT, _nextHabit, _lastSmoke = -999f;
    private bool _myClip;
    private Transform _mug, _cig, _lightHand;
    private bool _handAtMouth; private float _handAtMouthFor, _puffAt = -1f;
    private float _doze;   // 0..1 head down

    // gestures
    private Arms _arms;
    private float _armsW, _armsLeft, _armsT;
    private Transform _standoffTarget;
    private float _nodT = -1f, _shakeT = -1f, _shakeDelay;

    // night
    private Light _boothLight;
    private long _nextPatrolMin = -1;

    private string Who => _id != null && _id.Record != null ? _id.Record.employeeName : name;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { s_yard = null; }

    private void Awake()
    {
        _gc = GetComponent<GuardController>();
        _id = GetComponent<EmployeeIdentity>();
        _bubble = GetComponent<EmoteBubble>();
        _nextHabit = Time.time + Random.Range(6f, 14f);
    }

    // ── called by GuardController ─────────────────────────────────────────────────────────────────────

    /// <summary>A worker arriving on time: a crisp salute and a smile instead of the wave.</summary>
    public bool Salute(float seconds)
    {
        if (!FindRig()) return false;
        StartArms(Arms.Salute, Mathf.Max(1.8f, seconds));
        Emote("emote_faceHappy", 2f);
        return true;
    }

    /// <summary>Looking in at a late worker's window: a "?" and, halfway through, a slow shake of the head.</summary>
    public void SuspiciousLook(float lookSeconds)
    {
        Emote("emote_question", Mathf.Max(2f, lookSeconds));
        _shakeDelay = lookSeconds * 0.4f;
        _shakeT = 0f;
    }

    /// <summary>The curt wave a late worker gets.</summary>
    public void Grumble() { Emote("emote_anger", 1.8f); }

    /// <summary>A nod to the truck driver as he waves them in.</summary>
    public void Nod() { _nodT = 0f; }

    /// <summary>The fired worker at the gate: hands on hips and a hard stare, then pointing them off the property.</summary>
    public bool BeginStandoff(Transform target, float seconds)
    {
        if (!FindRig()) return false;
        _standoffTarget = target;
        StartArms(Arms.Stance, seconds);
        if (_bubble != null) { var s = EmoteLibrary.Get("emote_exclamation"); if (s != null) _bubble.SetPriority(s); }
        SystemsLogWindow.LogGuard($"{Who} squares up to the fired worker at the gate.");
        return true;
    }

    /// <summary>The wave, salute or standoff is over.</summary>
    public void EndGesture()
    {
        if (_arms == Arms.Stance || _arms == Arms.Point) { if (_bubble != null) _bubble.ClearPriority(); _standoffTarget = null; }
        _armsLeft = 0f;
    }

    /// <summary>Leaving the post: every prop gone, clip stopped, lights off.</summary>
    public void StopAll()
    {
        EndHabit(false);
        _arms = Arms.None; _armsW = 0f;
        if (_boothLight != null) Destroy(_boothLight.gameObject);
        _boothLight = null;
        if (_torch != null) _torch.Sweep = 0f;
        if (_bubble != null) _bubble.ClearPriority();
    }

    private void OnDestroy() { StopAll(); }

    // ── per frame ─────────────────────────────────────────────────────────────────────────────────────

    private void Update()
    {
        if (_gc == null) { _gc = GetComponent<GuardController>(); if (_gc == null) return; }
        if (!_gc.isActiveAndEnabled) return;

        UpdateBoothLight();
        if (_torch == null) _torch = GetComponent<GuardFlashlight>();
        if (_torch != null) _torch.Sweep = Mathf.MoveTowards(_torch.Sweep, _gc.IsPatrolling ? 1f : 0f, Time.deltaTime);

        bool idle = _gc.IdleAtPost;
        if (_habit != Habit.None && !idle) EndHabit(interrupted: true);

        if (idle && _habit == Habit.None)
        {
            if (TryPatrol()) return;
            if (Time.time >= _nextHabit) StartHabit();
        }
        TickHabit();

        if (_arms != Arms.None)
        {
            _armsT += Time.deltaTime;
            _armsLeft -= Time.deltaTime;
            if (_arms == Arms.Stance && _armsT > 3.2f) { _arms = Arms.Point; Emote("emote_exclamations", 2.5f); }
            _armsW = Mathf.MoveTowards(_armsW, _armsLeft > 0f ? 1f : 0f, Time.deltaTime / 0.3f);
            if (_armsLeft <= 0f && _armsW <= 0f) _arms = Arms.None;
        }
        if (_nodT >= 0f) { _nodT += Time.deltaTime; if (_nodT > 1.0f) _nodT = -1f; }
        if (_shakeT >= 0f)
        {
            if (_shakeDelay > 0f) _shakeDelay -= Time.deltaTime;
            else { _shakeT += Time.deltaTime; if (_shakeT > 2.0f) _shakeT = -1f; }
        }
    }

    private void StartArms(Arms a, float seconds)
    {
        _arms = a; _armsT = 0f; _armsLeft = seconds;
    }

    private void Emote(string sprite, float seconds)
    {
        if (_bubble == null) _bubble = GetComponent<EmoteBubble>();
        if (_bubble == null) return;
        var s = EmoteLibrary.Get(sprite);
        if (s != null) _bubble.Play(s, seconds);
    }

    // ── habits ────────────────────────────────────────────────────────────────────────────────────────

    private void StartHabit()
    {
        _nextHabit = Time.time + Random.Range(15f, 35f);
        _habitT = 0f;
        var r = _id != null ? _id.Record : null;

        // late at night, a guard who is not vigilant may nod off
        if (DayNightCycle.IsNight && NightOwlHours() && Random.value < GuardStats.DozeChance(r))
        {
            _habit = Habit.Doze; _habitLeft = Random.Range(25f, 45f);
            if (_bubble != null) { var z = EmoteLibrary.Get("emote_sleeps"); if (z != null) _bubble.SetPriority(z); }
            return;
        }
        // now and then a cigarette (not more than one every 4 minutes)
        if (Time.time - _lastSmoke > 240f && Random.value < 0.22f && StartSmoke()) return;

        float roll = Random.value;
        if (roll < 0.25f && StartCoffee()) return;
        if (roll < 0.45f && PlayHabitClip("Listening To Music", 9f, "emote_music")) return;
        if (roll < 0.62f && PlayHabitClip("Arm Stretching", 6f, null)) return;
        if (roll < 0.80f && PlayHabitClip("Searching Files High", 7f, "emote_dots3")) return;
        if (PlayHabitClip("Shoulder Rubbing", 6f, null)) return;
        _habit = Habit.None;
    }

    private static bool NightOwlHours()
    {
        if (!GameCore.Services.ServiceLocator.TryGet(out GameCore.Economy.SimulationTimeService c) || c == null) return false;
        return c.Hour >= 0 && c.Hour < 5;
    }

    private bool PlayHabitClip(string namePart, float maxSeconds, string emote)
    {
        var clip = ClipNamed(namePart);
        if (clip == null) return false;
        float secs = clip.isLooping ? maxSeconds : Mathf.Min(clip.length, maxSeconds);
        if (!MoodClipPlayer.For(this).Play(clip, secs)) return false;
        _myClip = true;
        _habit = Habit.Clip; _habitLeft = secs;
        if (emote != null) Emote(emote, Mathf.Min(secs, 4f));
        return true;
    }

    private bool StartCoffee()
    {
        if (!FindRig()) return false;
        var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        go.name = "GuardMug";
        var col = go.GetComponent<Collider>(); if (col != null) Destroy(col);
        go.transform.localScale = new Vector3(0.075f, 0.05f, 0.075f);   // 10 cm tall, 7.5 cm across
        var rend = go.GetComponent<Renderer>();
        if (rend != null)
        {
            rend.sharedMaterial = BreakProps.Paper;
            rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var mpb = new MaterialPropertyBlock();
            mpb.SetColor("_BaseColor", new Color(0.16f, 0.24f, 0.55f));   // a navy "SECURITY" mug
            mpb.SetColor("_Color", new Color(0.16f, 0.24f, 0.55f));
            rend.SetPropertyBlock(mpb);
        }
        _mug = go.transform;
        _habit = Habit.Coffee; _habitLeft = 14f;
        return true;
    }

    private bool StartSmoke()
    {
        if (!FindRig()) return false;
        var clip = MoodClipLibrary.Pick(MoodClipKind.LightUp);
        if (clip == null) return false;
        float secs = Mathf.Clamp(clip.length, 3f, 18f);
        if (!MoodClipPlayer.For(this).Play(clip, secs)) return false;
        _myClip = true;
        _cig = BreakProps.MakeCigarette();
        _cig.gameObject.SetActive(false);
        _lightHand = null; _handAtMouth = false; _handAtMouthFor = 0f; _puffAt = -1f;
        _habit = Habit.Smoke; _habitLeft = secs;
        if (Random.value < 0.5f) WorldSpeechBubbles.Show(transform, FireLines.ShackSmoke[Random.Range(0, FireLines.ShackSmoke.Length)], 4f);   // right beside the sign
        _lastSmoke = Time.time;
        return true;
    }

    private void TickHabit()
    {
        if (_habit == Habit.None) return;
        _habitT += Time.deltaTime;
        _habitLeft -= Time.deltaTime;
        if (_habit == Habit.Doze) _doze = Mathf.MoveTowards(_doze, 1f, Time.deltaTime / 1.5f);
        if (_habitLeft <= 0f) EndHabit(false);
    }

    private void EndHabit(bool interrupted)
    {
        if (_habit == Habit.Doze)
        {
            if (_bubble != null) _bubble.ClearPriority();
            if (interrupted && _doze > 0.5f)
            {
                Emote("emote_exclamation", 1.5f);   // jolts awake
                SystemsLogWindow.LogGuard($"{Who} jolts awake at the gate.");
            }
        }
        if (_myClip) { var p = GetComponent<MoodClipPlayer>(); if (p != null) p.Stop(quick: interrupted); }
        _myClip = false;
        if (_mug != null) Destroy(_mug.gameObject);
        if (_cig != null) Destroy(_cig.gameObject);
        _mug = null; _cig = null; _lightHand = null;
        _habit = Habit.None;
        if (!interrupted) _doze = 0f;
    }

    // ── bones (after the animation) ───────────────────────────────────────────────────────────────────

    private void LateUpdate()
    {
        if (_habit != Habit.Doze && _doze > 0f) _doze = Mathf.MoveTowards(_doze, 0f, Time.deltaTime / 0.25f);   // snaps up when woken
        bool any = _arms != Arms.None || _mug != null || _cig != null || _doze > 0f || _nodT >= 0f || (_shakeT >= 0f && _shakeDelay <= 0f);
        if (!any || !FindRig()) return;

        Vector3 f = transform.forward, r = transform.right, u = Vector3.up;
        var head = _vis.GetBoneTransform(HumanBodyBones.Head);
        var rs = _vis.GetBoneTransform(HumanBodyBones.RightUpperArm);
        var ls = _vis.GetBoneTransform(HumanBodyBones.LeftUpperArm);

        // head: doze, nod, shake
        if (head != null)
        {
            float pitch = 32f * Smooth(_doze);
            if (_nodT >= 0f) pitch += Mathf.Sin(Mathf.Clamp01(_nodT / 1.0f) * Mathf.PI * 2f) * 14f * (1f - _nodT / 1.0f) + 6f * Mathf.Sin(Mathf.Clamp01(_nodT) * Mathf.PI);
            if (pitch != 0f) head.rotation = Quaternion.AngleAxis(pitch, r) * head.rotation;
            if (_shakeT >= 0f && _shakeDelay <= 0f)
            {
                float yaw = Mathf.Sin(_shakeT * Mathf.PI * 3f) * 22f * Mathf.Sin(Mathf.Clamp01(_shakeT / 2f) * Mathf.PI);
                head.rotation = Quaternion.AngleAxis(yaw, u) * head.rotation;
            }
            if (_doze > 0f)
            {
                var spine = _vis.GetBoneTransform(HumanBodyBones.Spine);
                if (spine != null) spine.rotation = Quaternion.AngleAxis(8f * Smooth(_doze), r) * spine.rotation;
            }
        }

        // arms: salute / stance / point
        if (_arms != Arms.None && _armsW > 0f && rs != null && head != null)
        {
            float w = Smooth(_armsW);
            Vector3 S = rs.position, H = head.position;
            switch (_arms)
            {
                case Arms.Salute:
                    AimArm(HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand,
                           S + r * 0.24f + f * 0.10f + u * 0.03f, H + u * 0.12f + f * 0.13f + r * 0.06f, w);   // fingertips at the cap brim
                    break;
                case Arms.Stance:
                    FaceStandoff();
                    HandOnHip(rs, +1f, w);
                    if (ls != null) HandOnHip(ls, -1f, w);
                    break;
                case Arms.Point:
                {
                    FaceStandoff();
                    if (ls != null) HandOnHip(ls, -1f, w);
                    Vector3 dir = PointDir(S);
                    AimArm(HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, S + dir * 0.28f, S + dir * 0.62f, w);
                    break;
                }
            }
        }

        // coffee: held at the chest, a sip every few seconds
        if (_mug != null && rs != null && head != null)
        {
            float t = _habitT % 4.5f;
            float sip = t > 2.2f && t < 3.9f ? Mathf.Sin((t - 2.2f) / 1.7f * Mathf.PI) : 0f;
            float lift = Smooth(Mathf.Clamp01(_habitT / 0.6f)) * Smooth(Mathf.Clamp01(_habitLeft / 0.6f));
            Vector3 S = rs.position;
            Vector3 mouth = head.position - u * 0.10f + f * 0.09f;
            Vector3 elbowHold = S - u * 0.26f + f * 0.03f + r * 0.05f, handHold = S - u * 0.22f + f * 0.30f - r * 0.03f;
            Vector3 elbowSip = S - u * 0.20f + f * 0.12f + r * 0.11f, handSip = mouth + f * 0.07f - u * 0.03f;
            AimArm(HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand,
                   Vector3.Lerp(elbowHold, elbowSip, sip), Vector3.Lerp(handHold, handSip, sip), lift);
            var hand = _vis.GetBoneTransform(HumanBodyBones.RightHand);
            var fore = _vis.GetBoneTransform(HumanBodyBones.RightLowerArm);
            if (hand != null && fore != null)
            {
                Vector3 along = (hand.position - fore.position).normalized;
                _mug.position = hand.position + along * 0.05f - r * 0.01f;
                _mug.rotation = Quaternion.AngleAxis(-40f * sip, r) * Quaternion.LookRotation(f, u);
            }
        }

        if (_cig != null && head != null) TrackCigarette(head);
    }

    /// <summary>The smoking routine: the cigarette appears in whichever hand first reaches the mouth; each time that hand leaves the mouth
    /// after a drag, a puff of smoke comes out (as in the break room, <c>BreakActivity.TrackLightUp</c>).</summary>
    private void TrackCigarette(Transform head)
    {
        Vector3 mouth = MouthPoint(head);
        if (_lightHand == null)
        {
            foreach (var b in new[] { HumanBodyBones.RightHand, HumanBodyBones.LeftHand })
            {
                var h = _vis.GetBoneTransform(b);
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
        if (_puffAt > 0f && Time.time >= _puffAt)
        {
            _puffAt = -1f;
            BreakProps.Puff(MouthPoint(head) + transform.forward * 0.28f + Vector3.up * 0.12f, transform.forward);
        }
    }

    private Vector3 MouthPoint(Transform head)
    {
        var lip = FindDeep(head, "UpperLip_M");
        if (lip != null) return lip.position;
        return head.position - Vector3.up * 0.12f + transform.forward * 0.10f;
    }

    private static Transform FindDeep(Transform t, string n)
    {
        if (t.name == n) return t;
        foreach (Transform c in t) { var r = FindDeep(c, n); if (r != null) return r; }
        return null;
    }

    private void HandOnHip(Transform shoulder, float side, float w)
    {
        Vector3 f = transform.forward, r = transform.right, u = Vector3.up;
        Vector3 S = shoulder.position;
        Vector3 elbow = S + r * side * 0.20f - u * 0.20f - f * 0.05f;
        Vector3 hand = S - u * 0.46f + r * side * 0.03f + f * 0.03f;
        if (side > 0f) AimArm(HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, elbow, hand, w);
        else AimArm(HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, elbow, hand, w);
    }

    private void FaceStandoff()
    {
        if (_standoffTarget == null) return;
        Vector3 d = _standoffTarget.position - transform.position; d.y = 0f;
        if (d.sqrMagnitude > 0.01f) transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(d.normalized), 200f * Time.deltaTime);
    }

    /// <summary>Off the property: toward the yard exit (the outbound road), a little down.</summary>
    private Vector3 PointDir(Vector3 from)
    {
        var y = Yard();
        Vector3 to = y != null && y.YardExit.HasValue ? y.YardExit.Value : from - transform.right * 10f;
        Vector3 d = to - from; d.y = 0f;
        if (d.sqrMagnitude < 0.01f) d = -transform.right;
        d.Normalize();
        // never point behind him: at most 100 degrees off his facing
        Vector3 fwd = transform.forward; fwd.y = 0f;
        if (Vector3.Angle(fwd, d) > 100f) d = Vector3.RotateTowards(fwd.normalized, d, 100f * Mathf.Deg2Rad, 0f);
        return (d + Vector3.down * 0.18f).normalized;
    }

    /// <summary>Turns the upper arm so the elbow heads for <paramref name="elbowAt"/>, then the forearm so the hand heads for
    /// <paramref name="handAt"/>, blended by <paramref name="w"/>.</summary>
    private void AimArm(HumanBodyBones upper, HumanBodyBones lower, HumanBodyBones handBone, Vector3 elbowAt, Vector3 handAt, float w)
    {
        var up = _vis.GetBoneTransform(upper);
        var lo = _vis.GetBoneTransform(lower);
        var hd = _vis.GetBoneTransform(handBone);
        if (up == null || lo == null || hd == null || w <= 0f) return;
        Quaternion q1 = Quaternion.FromToRotation(lo.position - up.position, elbowAt - up.position);
        up.rotation = Quaternion.Slerp(Quaternion.identity, q1, w) * up.rotation;
        Quaternion q2 = Quaternion.FromToRotation(hd.position - lo.position, handAt - lo.position);
        lo.rotation = Quaternion.Slerp(Quaternion.identity, q2, w) * lo.rotation;
    }

    private bool FindRig()
    {
        if (_vis != null && _vis.isActiveAndEnabled) return true;
        _vis = null;
        foreach (var a in GetComponentsInChildren<Animator>(true))
            if (a != null && a.isHuman && a.transform != transform && a.isActiveAndEnabled) { _vis = a; break; }
        return _vis != null;
    }

    private static float Smooth(float x) { x = Mathf.Clamp01(x); return x * x * (3f - 2f * x); }

    private static AnimationClip ClipNamed(string namePart)
    {
        var lib = MoodClipLibrary.Instance;
        if (lib == null) return null;
        foreach (var e in lib.entries)
            if (e != null && e.clip != null && e.clip.name.IndexOf(namePart, System.StringComparison.OrdinalIgnoreCase) >= 0) return e.clip;
        return null;
    }

    private static TruckYardManager Yard()
    {
        if (s_yard == null) s_yard = FindAnyObjectByType<TruckYardManager>();
        return s_yard;
    }

    // ── night: booth light and patrol ─────────────────────────────────────────────────────────────────

    private void UpdateBoothLight()
    {
        bool want = _gc.Post == 0 && DayNightCycle.IsNight && _gc.PostedAnchor != null;
        if (want && _boothLight == null)
        {
            var go = new GameObject("GuardBoothLight");
            var anchor = _gc.PostedAnchor;
            go.transform.SetParent(anchor.parent != null ? anchor.parent : anchor, false);
            go.transform.position = anchor.position + Vector3.up * 2.3f;
            _boothLight = go.AddComponent<Light>();
            _boothLight.type = LightType.Point;
            _boothLight.color = new Color(1f, 0.86f, 0.62f);
            _boothLight.range = 5.5f;
            _boothLight.intensity = 3f;
            _boothLight.shadows = LightShadows.None;
        }
        if (_boothLight != null && _boothLight.enabled != want) _boothLight.enabled = want;
    }

    private bool TryPatrol()
    {
        if (!DayNightCycle.IsNight) { _nextPatrolMin = -1; return false; }
        if (!GameCore.Services.ServiceLocator.TryGet(out GameCore.Economy.SimulationTimeService c) || c == null) return false;
        long now = c.TotalMinutesElapsed;
        if (_nextPatrolMin < 0) { _nextPatrolMin = now + Random.Range(5, 20); return false; }
        if (now < _nextPatrolMin) return false;

        // Who walks: the outbound guard while the shack guard minds the gate; a lone guard only when nothing waits at the gate.
        var shack = GuardController.Shack; var outb = GuardController.Outbound;
        if (_gc.Post == 0 && outb != null) { _nextPatrolMin = now + 60; return false; }
        var yard = Yard();
        if (_gc.Post == 0 || shack == null)
            if (yard != null && yard.GateQueue != null && yard.GateQueue.Count > 0) { _nextPatrolMin = now + 10; return false; }

        _nextPatrolMin = now + Random.Range(50, 75);
        var pts = PatrolPoints();
        if (pts.Count == 0) return false;
        EndHabit(false);
        return _gc.BeginPatrol(pts);
    }

    /// <summary>Up to three NavMesh points the guard can walk to: the nearest and farthest parking stall within 50 m, and a spot beside
    /// the inbound gate; else a ring round the shack.</summary>
    private List<Vector3> PatrolPoints()
    {
        var pts = new List<Vector3>();
        Vector3 start = _gc.DoorOutPoint != Vector3.zero ? _gc.DoorOutPoint : transform.position;
        var ag = GetComponent<NavMeshAgent>();
        _filter = new NavMeshQueryFilter { agentTypeID = ag != null ? ag.agentTypeID : 0, areaMask = NavMesh.AllAreas };
        if (!NavMesh.SamplePosition(start, out var sh, 4f, _filter)) return pts;
        Vector3 from = sh.position;

        var stalls = FindObjectsByType<ParkingStall>();   // once per patrol, not per frame
        ParkingStall near = null, far = null; float dn = float.MaxValue, df = 0f;
        foreach (var s in stalls)
        {
            if (s == null) continue;
            float d = Vector3.Distance(s.transform.position, from);
            if (d > 50f) continue;
            if (d < dn) { dn = d; near = s; }
            if (d > df) { df = d; far = s; }
        }
        if (far != null) TryAdd(pts, from, far.transform.position);
        if (near != null && near != far) TryAdd(pts, from, near.transform.position);
        var y = Yard();
        if (y != null && y.GateStopPosition.HasValue)
        {
            Vector3 g = y.GateStopPosition.Value;
            Vector3 side = Vector3.Cross(Vector3.up, (y.GateEnterNoTurnPosition ?? g + Vector3.forward) - g).normalized;
            TryAdd(pts, from, g + side * 3.5f);
        }
        if (pts.Count < 2)
            for (int i = 0; i < 8 && pts.Count < 3; i++)
            {
                float a = i * 45f * Mathf.Deg2Rad;
                TryAdd(pts, from, from + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 12f);
            }
        return pts;
    }

    private NavMeshQueryFilter _filter;

    private void TryAdd(List<Vector3> pts, Vector3 from, Vector3 p)
    {
        if (!NavMesh.SamplePosition(p, out var h, 3f, _filter)) return;
        var path = new NavMeshPath();
        if (!NavMesh.CalculatePath(from, h.position, _filter, path) || path.status != NavMeshPathStatus.PathComplete) return;
        foreach (var q in pts) if (Vector3.Distance(q, h.position) < 4f) return;
        pts.Add(h.position);
    }
}
