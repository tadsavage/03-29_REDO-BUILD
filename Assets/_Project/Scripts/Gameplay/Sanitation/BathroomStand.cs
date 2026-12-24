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
    private float _nextLine;

    public Transform Man => _man;

    /// <summary>Puts the attendant at his post.</summary>
    public void Staff()
    {
        if (_man != null || person == null || !Application.isPlaying) return;
        _man = CleanupService.Extra(person, attendant.position, attendant.rotation, transform).transform;
        _hands = _man.gameObject.AddComponent<ToolHands>();
        _anim = _man.GetComponentInChildren<Animator>();
        if (_anim != null && upright != null) _anim.runtimeAnimatorController = upright;
        _nextLine = Time.time + Random.Range(5f, 20f);
    }

    public void Say(string line) { if (_man != null) WorldSpeechBubbles.Show(_man, line, 4f); }

    /// <summary>He comes round and polishes the shoes of whoever sits in the chair, until called with false.</summary>
    public void ShineShoes(bool on) => _shining = on;

    private void Update()
    {
        if (_man == null) return;
        var post = _shining ? shine : attendant;
        AmbulanceService.Walk(_man, _anim, post.position, post.position + post.forward * 3f);
        bool there = (_man.position - post.position).sqrMagnitude < 0.01f;
        var pose = _shining && there ? crouched : upright;
        if (pose != null && _anim != null && _anim.runtimeAnimatorController != pose) _anim.runtimeAnimatorController = pose;
        if (_shining && there) _hands.Rub(shoes); else if (!_shining) _hands.Rub(null);
        if (Time.time < _nextLine) return;
        _nextLine = Time.time + Random.Range(45f, 110f);
        if (User == null) Say(SanitationLines.Pick(SanitationLines.AttendantAlone));
    }
}
