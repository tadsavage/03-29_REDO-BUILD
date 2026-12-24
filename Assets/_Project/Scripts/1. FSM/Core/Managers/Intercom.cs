using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The warehouse loudspeakers (2026-12-23): the general manager's recorded calls, in Resources/Audio. One at a time, a second one waits its
/// turn. Its own source, because the shared effects source changes pitch under a long clip.
/// </summary>
public sealed class Intercom : MonoBehaviour
{
    public const string ComeToOffice = "HrIntercom", Donuts = "GmDonuts", Pizza = "GmPizza",
                        LoadersBehind = "GmLoadersBehind", SelectorsBehind = "GmSelectorsBehind";

    static Intercom s_instance;
    AudioSource _source;
    readonly Queue<AudioClip> _waiting = new();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => s_instance = null;

    public static bool Busy => s_instance != null && (s_instance._source.isPlaying || s_instance._waiting.Count > 0);
    public static string Playing => s_instance != null && s_instance._source.isPlaying ? s_instance._source.clip.name : null;

    public static void Say(string clipName)
    {
        if (!Application.isPlaying) return;
        if (s_instance == null)
        {
            var go = new GameObject("Intercom");
            DontDestroyOnLoad(go);
            s_instance = go.AddComponent<Intercom>();
            s_instance._source = go.AddComponent<AudioSource>();
            s_instance._source.playOnAwake = false;
        }
        var clip = Resources.Load<AudioClip>("Audio/" + clipName);
        if (clip == null || Playing == clip.name || s_instance._waiting.Contains(clip)) return;
        s_instance._waiting.Enqueue(clip);
        s_instance.Update();
    }

    void Update()
    {
        if (_source.isPlaying || _waiting.Count == 0) return;
        _source.clip = _waiting.Dequeue();
        _source.volume = AudioManager.GameVolumeLevel;
        _source.Play();
    }
}
