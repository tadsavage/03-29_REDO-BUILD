using UnityEngine;

/// <summary>The maintenance shop's roll-up door (2026-12-24): up while a machine or a person is close, down again after that. Picture and sound only:
/// the way through is always open to paths, and the shutter rolls up into its box, so it never sticks out over a lowered wall or a deck.</summary>
public class ShopDoor : MonoBehaviour
{
    /// <summary>At the top of the opening; the shutter hangs from it.</summary>
    public Transform roll;
    public AudioClip openClip, closeClip;

    private const float Seconds = 1.6f, Rolled = 0.05f, StayOpen = 1.5f;
    private float _clock, _up, _nextLook, _openUntil;
    private bool _open;
    private AudioSource _audio;

    private void Update()
    {
        _clock += JumpInPlayer.DoorDelta;
        if (_clock >= _nextLook)
        {
            _nextLook = _clock + 0.2f;
            if (SomebodyClose()) _openUntil = _clock + StayOpen;
            bool want = _clock < _openUntil;
            if (want != _open) { _open = want; Play(want ? openClip : closeClip); }
        }
        float goal = _open ? 1f : 0f;
        if (Mathf.Approximately(_up, goal)) return;
        _up = Mathf.MoveTowards(_up, goal, JumpInPlayer.DoorDelta / Seconds);
        roll.localScale = new Vector3(1f, Mathf.Lerp(1f, Rolled, _up), 1f);
    }

    private bool SomebodyClose()
    {
        if (JumpInPlayer.IsActive && Near(JumpInPlayer.Feet, 1.8f, 2f)) return true;
        foreach (var m in MachineCondition.All) if (m != null && Near(m.transform.position, 4.2f, 2.4f)) return true;
        if (EmployeeRegistry.Instance == null) return false;
        foreach (var e in EmployeeRegistry.Instance.All) if (e != null && e.isActiveAndEnabled && Near(e.transform.position, 1.8f, 2f)) return true;
        return false;
    }

    private bool Near(Vector3 p, float through, float aside)
    {
        var d = transform.InverseTransformPoint(p);
        return Mathf.Abs(d.z) < through && Mathf.Abs(d.x) < aside && Mathf.Abs(p.y - transform.position.y) < 2f;
    }

    private void Play(AudioClip clip)
    {
        if (clip == null) return;
        if (_audio == null)
        {
            _audio = gameObject.AddComponent<AudioSource>();
            _audio.playOnAwake = false; _audio.spatialBlend = 1f; _audio.rolloffMode = AudioRolloffMode.Linear; _audio.minDistance = 2f; _audio.maxDistance = 22f; _audio.dopplerLevel = 0f;
        }
        _audio.PlayOneShot(clip, 0.7f * AudioManager.GameVolumeLevel);
    }
}
