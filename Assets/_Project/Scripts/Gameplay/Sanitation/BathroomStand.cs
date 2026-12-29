using System.Collections.Generic;
using UnityEngine;

/// <summary>The attendant's corner of the executive bathroom (2026-12-24): air fresheners, and a chair to have your shoes shined in.</summary>
public class BathroomStand : MonoBehaviour
{
    public Transform customer, attendant, shine, shoes;
    public Seat chair;
    public GameObject person;
    public RuntimeAnimatorController upright, crouched;   // the shine is done squatting
    public EmployeeIdentity User { get; set; }

    private Transform _man;
    private ToolHands _hands;
    private Animator _anim;
    private bool _shining;
    private int _lastLine = -1;
    private float _nextLine, _nextLook, _nextFiddle, _busyFor;
    private Vector3 _face;                  // which way he turns at his post
    private MoodClipPlayer _clips;
    private Bathroom _room;
    private HashSet<object> _inside;        // who was in the room at the last look
    private static readonly object BossKey = new();

    public Transform Man => _man;

    private AudioSource _hum;

    /// <summary>Picks his moment.</summary>
    public void AsksToHangOut()
    {
        _nextLine = 40f;                    // nothing else on top of it
        Say(ScentRules.HangOut);
    }

    /// <summary>He starts humming (Mr Savage's own recording), until the boss has left.</summary>
    public void Hum()
    {
        if (_man == null) return;
        if (_hum == null)
        {
            _hum = _man.gameObject.AddComponent<AudioSource>();
            _hum.clip = Resources.Load<AudioClip>("Bathrooms/ZachHum");
            _hum.playOnAwake = false; _hum.spatialBlend = 1f; _hum.minDistance = 4f; _hum.maxDistance = 25f;
        }
        if (_hum.clip != null && !_hum.isPlaying) _hum.Play();
    }

    /// <summary>What he does with himself, and whether he turns to the shelf for it.</summary>
    private static readonly (string clip, float seconds, bool shelf)[] Fiddles =
    {
        ("Searching Files High", 6f, true), ("Searching Files High", 4f, true), ("Listening To Music", 4.5f, false),
        ("Standing", 3.4f, false), ("Arm Stretching", 6f, false), ("Silly Dancing", 4f, false),
    };

    /// <summary>Puts the attendant at his post.</summary>
    public void Staff()
    {
        if (_man != null || person == null || !Application.isPlaying) return;
        _man = CleanupService.Extra(person, attendant.position, attendant.rotation, transform).transform;
        _hands = _man.gameObject.AddComponent<ToolHands>();
        _anim = _man.GetComponentInChildren<Animator>();
        if (_anim != null && upright != null) _anim.runtimeAnimatorController = upright;
        _nextLine = Random.Range(5f, 12f);
        _clips = MoodClipPlayer.For(_man);
        _face = attendant.forward;
        LeaveTPose();
    }

    /// <summary>The pack's controller starts on a T-pose and only leaves it as time passes: with the game paused he stood in it.</summary>
    private void LeaveTPose()
    {
        if (_anim == null || !_anim.isActiveAndEnabled) return;
        _anim.Play("Idle", 0, 0f);
        _anim.Update(0f);
    }

    /// <summary>Waves to whoever comes through the door, either way.</summary>
    private void Greet()
    {
        if (_room == null) foreach (var b in Bathroom.All) if (b != null && b.Stand == this) _room = b;
        if (_room == null) return;
        var now = new HashSet<object>();
        Transform came = null, went = null;
        void Look(object who, Transform t, Vector3 at)
        {
            if (Bathroom.At(at) != _room) { if (_inside != null && _inside.Contains(who)) went = t; return; }
            now.Add(who);
            if (_inside != null && !_inside.Contains(who)) came = t;
        }
        if (JumpInPlayer.IsActive) Look(BossKey, null, JumpInPlayer.Feet);
        bool bossCame = now.Contains(BossKey) && _inside != null && !_inside.Contains(BossKey);
        bool bossWent = !now.Contains(BossKey) && _inside != null && _inside.Contains(BossKey) && JumpInPlayer.IsActive;
        if (EmployeeRegistry.Instance != null)
            foreach (var e in EmployeeRegistry.Instance.All) if (e != null && e.isActiveAndEnabled) Look(e, e.transform, e.transform.position);
        _inside = now;
        if (_shining) return;
        if (bossCame || came != null) Wave(bossCame ? JumpInPlayer.Feet : came.position, ScentRules.Hello);
        else if (bossWent || went != null) Wave(bossWent ? JumpInPlayer.Feet : went.position, ScentRules.Bye);
    }

    private void Wave(Vector3 at, string[] lines)
    {
        var to = at - _man.position; to.y = 0f;
        if (to.sqrMagnitude > 0.01f) _face = to.normalized;
        _clips.Play(MoodClipLibrary.Exact("Waving"), 2.5f);
        _busyFor = 2.8f;
        Say(SanitationLines.Pick(lines));
    }

    /// <summary>Turns to you and offers a spray.</summary>
    public void Offer()
    {
        if (_man == null) return;
        var to = JumpInPlayer.Feet - _man.position; to.y = 0f;
        if (to.sqrMagnitude > 0.01f) _face = to.normalized;
        _clips.Play(MoodClipLibrary.Exact("Talking"), 3f);
        _busyFor = 6f;
        Say(SanitationLines.Pick(ScentRules.Offer));
    }

    /// <summary>The boss wants to know whether he really works here.</summary>
    public void AskedIfHeWorksHere()
    {
        _busyFor = 8f; _nextLine = 40f;
        Say(ScentRules.Answer);
    }

    /// <summary>He carries straight on.</summary>
    public void CarriesOn()
    {
        _busyFor = 6f; _nextLine = 40f;
        Say(ScentRules.CarriesOn);
    }

    public void Sprayed()
    {
        _busyFor = 3f;
        Say(SanitationLines.Pick(ScentRules.Sprayed));
    }

    public void Say(string line) { if (_man != null) WorldSpeechBubbles.Show(_man, line, Mathf.Clamp(3f + line.Length * 0.05f, 4f, 8f)); }

    /// <summary>He comes round and polishes the shoes of whoever sits in the chair, until called with false.</summary>
    public void ShineShoes(bool on) => _shining = on;

    private void Update()
    {
        if (_man == null) return;
        var post = _shining ? shine : attendant;
        bool live = JumpInPlayer.IsActive;          // with the boss on foot he carries on while the game is paused
        if (_anim != null) _anim.updateMode = live ? AnimatorUpdateMode.UnscaledTime : AnimatorUpdateMode.Normal;
        _clips.Unscaled = live;
        float dt = live ? Mathf.Min(Time.unscaledDeltaTime, 0.1f) : Time.deltaTime;
        bool there = (_man.position - post.position).sqrMagnitude < 0.01f;
        if (!there || _shining)
        {
            _clips.Stop(true);
            AmbulanceService.Walk(_man, _anim, post.position, post.position + post.forward * 3f);
            _face = post.forward;
        }
        else
        {
            if (_anim != null) _anim.SetBool("isWalking", false);
            _man.rotation = Quaternion.RotateTowards(_man.rotation, Quaternion.LookRotation(_face), 300f * dt);
        }
        var pose = _shining && there ? crouched : upright;
        if (pose != null && _anim != null && _anim.runtimeAnimatorController != pose) { _anim.runtimeAnimatorController = pose; LeaveTPose(); }
        if ((_nextLook -= dt) <= 0f) { _nextLook = 0.3f; Greet(); }
        if (_hum != null && _hum.isPlaying && (!live || _inside != null && !_inside.Contains(BossKey))) _hum.Stop();
        _busyFor -= dt;
        if (there && !_shining && _busyFor <= 0f)
        {
            _face = attendant.forward;
            if ((_nextFiddle -= dt) <= 0f)
            {
                var f = Fiddles[Random.Range(0, Fiddles.Length)];
                if (f.shelf) _face = -attendant.forward;
                _clips.Play(MoodClipLibrary.Exact(f.clip), f.seconds);
                _busyFor = f.seconds;
                _nextFiddle = Random.Range(2f, 6f);
            }
        }
        if (_shining && there) _hands.Rub(shoes); else if (!_shining) _hands.Rub(null);
        // he talks more often while the boss is in there to hear it
        if ((_nextLine -= dt) > 0f) return;
        bool heard = live && _inside != null && _inside.Contains(BossKey);
        _nextLine = heard ? Random.Range(12f, 25f) : Random.Range(45f, 110f);
        if (User != null) return;
        int n = SanitationLines.AttendantAlone.Length, pick = Random.Range(0, n);
        if (pick == _lastLine) pick = (pick + 1) % n;
        _lastLine = pick;
        Say(SanitationLines.AttendantAlone[pick]);
    }
}
