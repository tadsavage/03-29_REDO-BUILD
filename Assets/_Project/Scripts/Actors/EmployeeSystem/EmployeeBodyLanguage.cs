using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Mood you can SEE (Mr Savage, 2026-12-15). Added to every employee by <see cref="AgentAnimation"/>. On top of whatever the Animator
/// plays, every frame (LateUpdate, after the Animator):
///  - POSTURE: tired people slump (chest forward, head hanging), fed-up people hunch and look down, happy people stand tall and
///    bob their head as they walk. Blended smoothly from morale and fatigue, so a crew going downhill visibly sags.
///  - PACE: the Animator plays at <see cref="WorkPace"/> speed, so slow walkers' feet match their slower walk.
///  - GESTURES while standing (not carrying, not on a machine, not on break): tired = yawn (hand to mouth) or a big stretch;
///    fed up = fist shake or a head shake; happy = fist pump. Each comes with a short emote over the head ("*yawn*", "#@%!",
///    "Woo!"). While walking, only the emote ("Zzz" when exhausted, "Ugh." when miserable).
/// Arms are aimed in WORLD space from the avatar's own axes (the <see cref="NegotiatorGestures"/> technique), so it works on
/// any bone orientation. Bones: Chest_M, Spine1_M, Neck_M, Head_M, Shoulder_/Elbow_/Wrist_ L/R on the modular rig.
/// Switch off with <see cref="Enabled"/>. Numbers below are first guesses, meant to be tuned by eye.
/// </summary>
[DefaultExecutionOrder(500)]   // after AgentAnimation's LateUpdate heading commit and the avatar rig's parameter copy
public class EmployeeBodyLanguage : MonoBehaviour
{
    public static bool Enabled = true;

    // Gesture timing (real seconds). The more extreme the mood, the more often.
    const float GapMin = 14f, GapMax = 40f;
    const float GestureSeconds = 2.6f;

    enum Gesture { None, Yawn, Stretch, FistShake, HeadShake, FistPump }

    EmployeeIdentity _identity;
    NavMeshAgent _agent;
    AgentAnimation _anim;
    Animator _logicAnimator;
    Animator[] _animators;

    Transform _rigRoot, _chest, _spine, _neck, _head;
    Transform _shR, _elR, _wrR, _shL, _elL, _wrL;
    float _nextBoneLook;

    // Smoothed mood weights (0..1).
    float _tired, _low, _happy;
    float _nextGesture;
    Gesture _gesture;
    float _gestureT;          // seconds into the current gesture
    float _nextWalkEmote;
    float _nextIdleClip;
    MoodClipPlayer _clips;

    /// <summary>Share of mood gestures played as a Mixamo clip instead of the code-driven pose (when the library has one).</summary>
    public static float ClipChance = 0.65f;
    float _phase;

    void Start()
    {
        _identity = GetComponent<EmployeeIdentity>();
        _agent = GetComponent<NavMeshAgent>();
        _anim = GetComponent<AgentAnimation>();
        _logicAnimator = GetComponent<Animator>();
        _phase = Random.value * 10f;
        _nextGesture = Time.time + Random.Range(6f, GapMax);
        _nextWalkEmote = Time.time + Random.Range(10f, 30f);
    }

    void LateUpdate()
    {
        var r = _identity != null ? _identity.Record : null;
        if (!Enabled || r == null) { SetAnimatorSpeed(1f); return; }

        if (_chest == null || _head == null || _shR == null) { if (Time.time >= _nextBoneLook) FindBones(); if (_chest == null) return; }

        float dt = Mathf.Min(Time.deltaTime, 0.1f);
        float k = 1f - Mathf.Exp(-1.5f * dt);
        _tired = Mathf.Lerp(_tired, Mathf.InverseLerp(55f, 95f, r.fatigue), k);
        _low = Mathf.Lerp(_low, Mathf.InverseLerp(42f, 12f, r.morale), k);
        _happy = Mathf.Lerp(_happy, Mathf.InverseLerp(62f, 88f, r.morale) * (1f - 0.7f * _tired), k);

        bool riding = _anim != null && !_anim.enabled;
        SetAnimatorSpeed(Time.time < _hurryUntil ? _hurry : riding ? 1f : WorkPace.For(r) * SkillEffects.Walk(r));
        if (riding || !IsVisible()) { _gesture = Gesture.None; return; }

        // Punching in at the time clock: held still by ShiftDutyService, so leftover agent speed is not walking (it cut the clip short).
        bool walking = _agent != null && _agent.enabled && _agent.velocity.sqrMagnitude > 0.04f && !ShiftDutyService.IsPunchingIn(_identity);
        bool carrying = Bool("CarryCase") || Bool("Carry") || Bool("CarryHold") || Bool("isReceiving");
        bool onBreak = BreakService.IsOnBreak(_identity) || SecurityGuardPatrol.OwnsBody(_identity);   // no yawning behind a radar gun
        float t = Time.time + _phase;

        // ── Mixamo clips (2026-12-15) ───────────────────────────────────────────────────────────────
        var ba = BreakActivity.Get(_identity);
        bool bodyBusy = ba != null && ba.Busy && !ba.LightingUp && !ba.Lying && !ba.Dancing && !ba.VendingClip;   // break chair / mug / cigarette / desk: BreakActivity poses the body (its light-up clip excepted)
        bool clipOn = _clips != null && _clips.IsPlaying;
        bool lying = ba != null && (ba.Lying || ba.Dancing || ba.VendingClip);   // a nudge from someone passing is not walking (it stood them up, 2026-12-22)
        if (clipOn && !lying && !HrService.OwnsBody(_identity) && !CrewStage.OwnsBody(_identity) && !AccidentService.IsLimping(_identity) && (walking || carrying || bodyBusy)) { _clips.Stop(true); }
        bool clipShowing = _clips != null && _clips.Weight > 0.5f;

        if (!clipShowing) Posture(walking, t);

        // Killing time before the shift (punched in, standing in the break room): chat, music, smoke, exercise or nap, back to back.
        if (ShiftDutyService.IsWaitingForShift(_identity) && !walking && !carrying && !bodyBusy && !clipOn && Time.time >= _nextIdleClip)
        {
            MoodClipKind kind = MoodClipKind.Chill;
            if (r.fatigue >= 80f && Random.value < 0.45f) kind = MoodClipKind.Nap;
            else if (r.fatigue <= 35f && r.morale >= 55f && Random.value < 0.35f) kind = MoodClipKind.Exercise;
            else if (_happy > 0.6f && Random.value < 0.3f) kind = MoodClipKind.Happy;
            else if (_low > 0.6f && Random.value < 0.4f) kind = MoodClipKind.Angry;
            float len = kind == MoodClipKind.Nap ? Random.Range(10f, 20f) : Random.Range(6f, 12f);
            _nextIdleClip = Time.time + (PlayClip(kind, len) ? len : 0f) + Random.Range(1f, 3f);
        }

        // ── Gestures ────────────────────────────────────────────────────────────────────────────────
        if (_gesture != Gesture.None)
        {
            if (walking || carrying) _gesture = Gesture.None;
            else
            {
                _gestureT += dt;
                if (_gestureT >= GestureSeconds) _gesture = Gesture.None;
                else PlayGesture(_gesture, _gestureT / GestureSeconds, t);
            }
        }
        else if (Time.time >= _nextGesture)
        {
            float strength = Mathf.Max(_tired, _low, _happy);
            _nextGesture = Time.time + Mathf.Lerp(GapMax, GapMin, strength) * Random.Range(0.7f, 1.3f);
            if (strength > 0.3f && !walking && !carrying && !onBreak && !clipOn)
            {
                var g = Pick();
                StartGesture(g);   // the emote, and the code-driven gesture...
                if (Random.value < ClipChance && PlayClip(ClipKindFor(g), -1f)) _gesture = Gesture.None;   // ...or a real clip instead
            }
        }

        if (walking && Time.time >= _nextWalkEmote)
        {
            _nextWalkEmote = Time.time + Random.Range(18f, 40f);
            if (_tired > 0.75f) Emote("Zzz", new Color(0.65f, 0.78f, 1f));
            else if (_low > 0.6f) Emote("Ugh.", EmployeeMorale.DownColor);
            else if (_happy > 0.7f && Random.value < 0.5f) Emote("La la la~", EmployeeMorale.UpColor);
        }
    }

    // ── Posture ─────────────────────────────────────────────────────────────────────────────────────

    void Posture(bool walking, float t)
    {
        Vector3 right = _rigRoot.right;
        // Lean: + = forward. Tired slumps, fed up hunches, happy stands tall.
        float chestPitch = _tired * 11f + _low * 5f - _happy * 4f;
        float spinePitch = _tired * 5f + _low * 2f;
        float headPitch = _tired * 14f + _low * 9f - _happy * 6f;
        if (walking)
        {
            headPitch += Mathf.Sin(t * 9f) * 3.5f * _happy;          // happy bob in step
            chestPitch += Mathf.Sin(t * 4.5f) * 2.5f * _tired;       // tired sway
        }
        else headPitch += Mathf.Sin(t * 0.9f) * 2f * _tired;          // nodding off

        Rotate(_spine, right, spinePitch);
        Rotate(_chest, right, chestPitch);
        Rotate(_head != null ? _head : _neck, right, headPitch);
    }

    static void Rotate(Transform bone, Vector3 axis, float degrees)
    {
        if (bone == null || Mathf.Abs(degrees) < 0.01f) return;
        bone.rotation = Quaternion.AngleAxis(degrees, axis) * bone.rotation;
    }

    // ── Gestures ────────────────────────────────────────────────────────────────────────────────────

    Gesture Pick()
    {
        float roll = Random.value * (_tired + _low + _happy);
        if ((roll -= _tired) < 0f) return Random.value < 0.6f ? Gesture.Yawn : Gesture.Stretch;
        if ((roll -= _low) < 0f) return Random.value < 0.55f ? Gesture.FistShake : Gesture.HeadShake;
        return Gesture.FistPump;
    }

    void StartGesture(Gesture g)
    {
        _gesture = g; _gestureT = 0f;
        switch (g)
        {
            case Gesture.Yawn: Emote("*yawn*", new Color(0.65f, 0.78f, 1f)); break;
            case Gesture.Stretch: Emote("*stretch*", new Color(0.65f, 0.78f, 1f)); break;
            case Gesture.FistShake: Emote("#@%!", EmployeeMorale.DownColor); break;
            case Gesture.HeadShake: Emote("Ugh...", EmployeeMorale.DownColor); break;
            case Gesture.FistPump: Emote(Random.value < 0.5f ? "Woo!" : "Yeah!", EmployeeMorale.UpColor); break;
        }
    }

    void PlayGesture(Gesture g, float u, float t)
    {
        // Ease in over the first 20%, out over the last 25%.
        float w = Mathf.Clamp01(u / 0.2f) * Mathf.Clamp01((1f - u) / 0.25f);
        w = w * w * (3f - 2f * w);
        Vector3 right = _rigRoot.right;

        switch (g)
        {
            case Gesture.Yawn:
                // Right hand to the mouth, head tips back.
                AimArm(_shR, _elR, _wrR, +1f, D(0.15f, -0.55f, 0.75f), D(-0.55f, 0.75f, 0.35f), w);
                Rotate(_head, right, -18f * w);
                Rotate(_chest, right, -6f * w);
                break;
            case Gesture.Stretch:
                // Both arms straight up, chest back.
                AimArm(_shR, _elR, _wrR, +1f, D(0.25f, 1f, -0.05f), D(0.1f, 1f, -0.05f), w);
                AimArm(_shL, _elL, _wrL, -1f, D(0.25f, 1f, -0.05f), D(0.1f, 1f, -0.05f), w);
                Rotate(_chest, right, -10f * w);
                Rotate(_head, right, -12f * w);
                break;
            case Gesture.FistShake:
            {
                // Right fist jabbed forward at head height, shaking; chest and head lean in (aggressive, unlike the happy pump
                // whose arm goes straight up - first try looked the same as the pump, 2026-12-15).
                float s = Mathf.Sin(t * 22f);
                AimArm(_shR, _elR, _wrR, +1f, D(0.25f, 0.05f, 1f), D(0.02f + s * 0.15f, 0.75f, 0.65f + s * 0.2f), w);
                Rotate(_chest, right, 7f * w);
                Rotate(_head, right, 6f * w);
                Rotate(_chest, _rigRoot.up, s * 3f * w);
                break;
            }
            case Gesture.HeadShake:
                Rotate(_head, _rigRoot.up, Mathf.Sin(t * 14f) * 22f * w);
                Rotate(_head, right, 8f * w);
                break;
            case Gesture.FistPump:
            {
                // Two quick pumps of the right fist.
                float pump = Mathf.Abs(Mathf.Sin(u * Mathf.PI * 4f));
                AimArm(_shR, _elR, _wrR, +1f, D(0.55f, 0.15f + pump * 0.6f, 0.35f), D(0.05f, 1f, 0.1f), w);
                Rotate(_chest, right, -5f * w);
                break;
            }
        }
    }

    // A direction in the character's (outward, up, forward) terms; outward is mirrored per arm by AimArm.
    static Vector3 D(float o, float y, float z) => new Vector3(o, y, z);

    void AimArm(Transform sh, Transform el, Transform wr, float side, Vector3 upperLocal, Vector3 foreLocal, float w)
    {
        if (sh == null || el == null || wr == null || w <= 0.001f) return;
        Vector3 Out(Vector3 v) => (_rigRoot.right * side * v.x + _rigRoot.up * v.y + _rigRoot.forward * v.z).normalized;
        Aim(sh, el.position - sh.position, Out(upperLocal), w);
        Aim(el, wr.position - el.position, Out(foreLocal), w);
    }

    static void Aim(Transform bone, Vector3 current, Vector3 target, float w)
    {
        if (current.sqrMagnitude < 1e-8f) return;
        Quaternion full = Quaternion.FromToRotation(current.normalized, target) * bone.rotation;
        bone.rotation = Quaternion.Slerp(bone.rotation, full, w);
    }

    // ── Clips ───────────────────────────────────────────────────────────────────────────────────────

    static MoodClipKind ClipKindFor(Gesture g) => g switch
    {
        Gesture.Yawn or Gesture.Stretch => MoodClipKind.Tired,
        Gesture.FistShake => MoodClipKind.Angry,
        Gesture.HeadShake => Random.value < 0.5f ? MoodClipKind.Sad : MoodClipKind.Angry,
        _ => MoodClipKind.Happy,
    };

    /// <summary>Plays a random clip of this kind. <paramref name="seconds"/> &lt; 0: a one-shot clip plays once, a loop 3.5-6 s.</summary>
    public bool PlayClip(MoodClipKind kind, float seconds)
    {
        var clip = MoodClipLibrary.Pick(kind);
        if (clip == null) return false;
        if (seconds < 0f) seconds = clip.isLooping ? Random.Range(3.5f, 6f) : clip.length;
        if (_clips == null) _clips = MoodClipPlayer.For(this);
        return _clips.Play(clip, seconds);
    }

    /// <summary>Fades out whatever clip is playing (the time clock ends its punch-in clip this way).</summary>
    public void StopClip() { if (_clips != null) _clips.Stop(); }

    /// <summary>For crowd reactions: may this person drop what they are doing for a moment? (standing, free hands, not on a machine)</summary>
    public bool CanReact()
    {
        if (!Enabled || _identity == null || !IsVisible()) return false;
        if (_anim != null && !_anim.enabled) return false;
        var ba = BreakActivity.Get(_identity);
        if (ba != null && ba.Busy) return false;
        if (Bool("CarryCase") || Bool("Carry") || Bool("CarryHold") || Bool("isReceiving")) return false;
        return _agent == null || !_agent.enabled || _agent.velocity.sqrMagnitude <= 0.04f;
    }

    /// <summary>A floating word over the head (crowd reactions).</summary>
    public void Say(string text, Color color) => Emote(text, color);

    // ── Helpers ─────────────────────────────────────────────────────────────────────────────────────

    void Emote(string text, Color color)
    {
        if (!IsVisible()) return;
        FloatingMoneyText.ShowText(transform.position + Vector3.up * 2.0f, text, color, 2.8f);
    }

    SkinnedMeshRenderer[] _skins;
    System.Collections.Generic.HashSet<int> _boolParams;
    RuntimeAnimatorController _paramsFor;

    // Visible = ANY body part is drawn. The first skinned mesh is often the hidden logic-only worker mesh under the modular
    // avatar (WorkerFemaleMesh, disabled), which made everyone read as invisible on the first try.
    bool IsVisible()
    {
        if (ShiftDutyService.IsHome(_identity)) return false;
        if (_skins == null) _skins = GetComponentsInChildren<SkinnedMeshRenderer>();
        foreach (var s in _skins) if (s != null && s.enabled && s.gameObject.activeInHierarchy) return true;
        return false;
    }

    bool Bool(string name)
    {
        if (_logicAnimator == null || !_logicAnimator.isActiveAndEnabled) return false;
        if (_boolParams == null || _paramsFor != _logicAnimator.runtimeAnimatorController)
        {
            _paramsFor = _logicAnimator.runtimeAnimatorController;
            _boolParams = new System.Collections.Generic.HashSet<int>();
            foreach (var p in _logicAnimator.parameters)
                if (p.type == AnimatorControllerParameterType.Bool) _boolParams.Add(p.nameHash);
        }
        int h = Animator.StringToHash(name);
        return _boolParams.Contains(h) && _logicAnimator.GetBool(h);
    }

    float _hurry = 1f, _hurryUntil = -1f;

    /// <summary>Faster legs for a quick scripted job, for as long as this keeps being called.</summary>
    public void Hurry(float factor) { _hurry = factor; _hurryUntil = Time.time + 0.2f; }

    void SetAnimatorSpeed(float s)
    {
        if (_animators == null || _animators.Length == 0 || Time.frameCount % 120 == 0) { _animators = GetComponentsInChildren<Animator>(); _skins = null; }
        foreach (var a in _animators) if (a != null && !Mathf.Approximately(a.speed, s)) a.speed = s;
    }

    void FindBones()
    {
        _nextBoneLook = Time.time + 2f;   // the avatar can be built a few frames after spawn, or rebuilt in the AOD
        var rig = GetComponentInChildren<ModularAvatarRig>();
        Transform root = rig != null ? rig.transform : transform;
        _rigRoot = transform;
        _chest = Find(root, "Chest_M"); _spine = Find(root, "Spine1_M"); _neck = Find(root, "Neck_M"); _head = Find(root, "Head_M");
        _shR = Find(root, "Shoulder_R"); _elR = Find(root, "Elbow_R"); _wrR = Find(root, "Wrist_R");
        _shL = Find(root, "Shoulder_L"); _elL = Find(root, "Elbow_L"); _wrL = Find(root, "Wrist_L");
    }

    static Transform Find(Transform root, string name)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name == name) return t;
        return null;
    }
}
