using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The warehouse loudspeakers (2026-12-23): the general manager's recorded calls, in Resources/Audio. One at a time, a second one waits its
/// turn. Its own source, because the shared effects source changes pitch under a long clip.
/// </summary>
public sealed class Intercom : MonoBehaviour
{
    public const string ComeToOffice = "HrIntercom", Donuts = "GmDonuts", Pizza = "GmPizza",
                        LoadersBehind = "GmLoadersBehind", SelectorsBehind = "GmSelectorsBehind",
                        FireOne = "Fire911One", FireTwo = "Fire911Two";

    /// <summary>Two calls taking turns with a pause between them, for a number of rounds (the 911 calls, 2026-12-26).</summary>
    public sealed class Turns
    {
        readonly int _calls;
        int _said;
        public Turns(int rounds) => _calls = Mathf.Max(0, rounds) * 2;
        public bool Done => _said >= _calls;
        /// <summary>0 = the first clip, 1 = the second.</summary>
        public int Next() => _said++ % 2;
    }

    AudioClip[] _pair;
    Turns _turns;
    float _gap, _quietSince = -1f;

    static Intercom s_instance;
    AudioSource _source;
    readonly Queue<AudioClip> _waiting = new();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => s_instance = null;

    public static bool Busy => s_instance != null && (s_instance._source.isPlaying || s_instance._waiting.Count > 0);
    public static string Playing => s_instance != null && s_instance._source.isPlaying ? s_instance._source.clip.name : null;

    /// <summary>The first call now, the second <paramref name="gapSeconds"/> real seconds after it ends, and so on. Other calls wait until it is over.</summary>
    public static void Alternate(string first, string second, float gapSeconds, int rounds)
    {
        if (!Application.isPlaying) return;
        Make();
        var pair = new[] { Resources.Load<AudioClip>("Audio/" + first), Resources.Load<AudioClip>("Audio/" + second) };
        if (pair[0] == null || pair[1] == null) { Debug.LogWarning($"[Intercom] {first} or {second} is missing in Resources/Audio."); return; }
        if (!s_instance._source.isPlaying) s_instance._source.clip = null;
        s_instance._pair = pair; s_instance._turns = new Turns(rounds); s_instance._gap = gapSeconds; s_instance._quietSince = -1f;
    }

    /// <summary>No more turns. What is being said is said to the end.</summary>
    public static void StopAlternating() { if (s_instance != null) s_instance._turns = null; }
    public static bool Alternating => s_instance != null && s_instance._turns != null;
    /// <summary>Cut off in the middle of a word (another game was loaded).</summary>
    public static void Hush() { if (s_instance == null) return; s_instance._turns = null; s_instance._waiting.Clear(); s_instance._source.Stop(); }

    static void Make()
    {
        if (s_instance != null) return;
        var go = new GameObject("Intercom");
        DontDestroyOnLoad(go);
        s_instance = go.AddComponent<Intercom>();
        s_instance._source = go.AddComponent<AudioSource>();
        s_instance._source.playOnAwake = false;
    }

    public static void Say(string clipName)
    {
        if (!Application.isPlaying) return;
        Make();
        var clip = Resources.Load<AudioClip>("Audio/" + clipName);
        if (clip == null || Playing == clip.name || s_instance._waiting.Contains(clip)) return;
        s_instance._waiting.Enqueue(clip);
        s_instance.Update();
    }

    void Update()
    {
        if (_source.isPlaying) { _quietSince = -1f; return; }
        AudioClip next = null;
        if (_turns != null)
        {
            if (_turns.Done) { _turns = null; return; }
            if (_quietSince < 0f && _source.clip != null && System.Array.IndexOf(_pair, _source.clip) >= 0) _quietSince = Time.unscaledTime;
            if (_quietSince >= 0f && Time.unscaledTime - _quietSince < _gap) return;
            next = _pair[_turns.Next()];
        }
        else if (_waiting.Count > 0) next = _waiting.Dequeue();
        if (next == null) return;
        _source.clip = next;
        _source.volume = AudioManager.GameVolumeLevel;
        _source.Play();
    }
}
