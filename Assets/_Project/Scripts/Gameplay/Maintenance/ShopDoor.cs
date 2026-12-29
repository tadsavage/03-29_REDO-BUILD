using UnityEngine;

/// <summary>The maintenance shop's roll-up door (2026-12-24): up while a machine or a person is close, down again after that. Picture and sound only:
/// the way through is always open to paths, and the shutter rolls up into its box, so it never sticks out over a lowered wall or a deck.</summary>
public class ShopDoor : MonoBehaviour
{
    /// <summary>At the top of the opening; the shutter hangs from it.</summary>
    public Transform roll;
    public AudioClip openClip, closeClip;

    private const float Seconds = 1.6f, Rolled = 0.05f, StayOpen = 1.0f;
    private float _clock, _up, _openUntil;
    private bool _open;
    private AudioSource _audio;

    private void Update()
    {
        _clock += JumpInPlayer.DoorDelta;
        bool wantNow = DoorApproach.ShouldOpen(
            transform,
            Seconds,
            halfWidth: 2.1f,
            baseDepth: 1.8f,
            includeMachines: true,
            maxLookahead: 9.0f,
            leadMargin: 0.25f,
            sideSlack: 0.6f,
            maxVerticalDiff: 2.6f);
        if (wantNow) _openUntil = _clock + StayOpen;
        bool want = _clock < _openUntil;
        if (want != _open) { _open = want; Play(want ? openClip : closeClip); }

        float goal = _open ? 1f : 0f;
        if (Mathf.Approximately(_up, goal)) return;
        _up = Mathf.MoveTowards(_up, goal, JumpInPlayer.DoorDelta / Seconds);
        roll.localScale = new Vector3(1f, Mathf.Lerp(1f, Rolled, _up), 1f);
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
