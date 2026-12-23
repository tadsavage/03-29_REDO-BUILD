using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

/// <summary>
/// Plays one Mixamo clip on top of an employee's normal animation (2026-12-15), without touching the staff Animator controllers: a small
/// PlayableGraph with its own output on the VISIBLE avatar Animator, faded in and out by output weight, so the controller underneath
/// keeps running and takes over again when the clip ends. Added on demand by <see cref="EmployeeBodyLanguage"/>.
/// Anything that needs the body back (they start walking, board a machine, pick something up) calls <see cref="Stop"/>.
/// </summary>
public class MoodClipPlayer : MonoBehaviour
{
    const float FadeIn = 0.35f, FadeOut = 0.35f;

    PlayableGraph _graph;
    AnimationPlayableOutput _output;
    Animator _target;
    AnimationClip _clip;
    float _weight, _left, _fadeOut = FadeOut;
    bool _playing;

    /// <summary>True while a clip is showing (also during its fade out).</summary>
    public bool IsPlaying => _playing || _weight > 0.01f;
    public float Weight => _weight;
    public AnimationClip Clip => _clip;

    /// <summary>Runs in real time, so also while the game is paused (the HR meeting, 2026-12-23).</summary>
    public bool Unscaled
    {
        get => _unscaled;
        set { _unscaled = value; if (_graph.IsValid()) _graph.SetTimeUpdateMode(value ? DirectorUpdateMode.UnscaledGameTime : DirectorUpdateMode.GameTime); }
    }
    bool _unscaled;

    public static MoodClipPlayer For(Component c)
    {
        var p = c.GetComponent<MoodClipPlayer>();   // not ??: a missing component is Unity's fake null
        return p != null ? p : c.gameObject.AddComponent<MoodClipPlayer>();
    }

    /// <summary>Plays <paramref name="clip"/> for <paramref name="seconds"/> real game seconds (looped if it is a looping clip).</summary>
    public bool Play(AnimationClip clip, float seconds, bool footIK = true)
    {
        if (clip == null) return false;
        var anim = VisibleAnimator();
        if (anim == null) return false;
        Build(anim);
        if (!_graph.IsValid()) return false;

        var old = _output.GetSourcePlayable();
        var p = AnimationClipPlayable.Create(_graph, clip);
        p.SetApplyFootIK(footIK);
        p.SetTime(0);
        _output.SetSourcePlayable(p);
        if (old.IsValid()) old.Destroy();
        _clip = clip;
        _left = Mathf.Max(0.5f, seconds);
        _playing = true;
        _fadeOut = FadeOut;
        if (!_graph.IsPlaying()) _graph.Play();
        return true;
    }

    /// <summary>Fades the clip out (fast if <paramref name="quick"/>).</summary>
    public void Stop(bool quick = false)
    {
        _playing = false;
        if (quick) _fadeOut = 0.12f;
    }

    /// <summary>Fades it out over this many game seconds.</summary>
    public void Stop(float fadeSeconds) { _playing = false; _fadeOut = Mathf.Max(0.05f, fadeSeconds); }

    void Update()
    {
        if (!_graph.IsValid()) return;
        float dt = _unscaled ? Mathf.Min(Time.unscaledDeltaTime, 0.1f) : Time.deltaTime;
        if (_playing)
        {
            _left -= dt;
            if (_left <= 0f) _playing = false;
            _weight = Mathf.MoveTowards(_weight, 1f, dt / FadeIn);
        }
        else _weight = Mathf.MoveTowards(_weight, 0f, dt / _fadeOut);

        if (_target == null) { Teardown(); return; }
        _output.SetWeight(_weight);
        if (!_playing && _weight <= 0f) { _graph.Stop(); _clip = null; }
    }

    void Build(Animator anim)
    {
        if (_graph.IsValid() && _target == anim) return;
        Teardown();
        _target = anim;
        _graph = PlayableGraph.Create($"Mood_{name}");
        _graph.SetTimeUpdateMode(_unscaled ? DirectorUpdateMode.UnscaledGameTime : DirectorUpdateMode.GameTime);
        _output = AnimationPlayableOutput.Create(_graph, "Mood", anim);
        _output.SetWeight(0f);
        _weight = 0f;
    }

    void Teardown()
    {
        if (_graph.IsValid()) _graph.Destroy();
        _target = null; _clip = null; _playing = false; _weight = 0f;
    }

    void OnDisable() => Teardown();
    void OnDestroy() => Teardown();

    /// <summary>The Animator that draws the body: the modular avatar's own one when there is one, else this object's.</summary>
    Animator VisibleAnimator()
    {
        var rig = GetComponentInChildren<ModularAvatarRig>();
        if (rig != null)
        {
            var a = rig.GetComponent<Animator>();
            if (a != null && a.isHuman) return a;
        }
        foreach (var a in GetComponentsInChildren<Animator>())
            if (a != null && a.isHuman && a.gameObject != gameObject) return a;
        var own = GetComponent<Animator>();
        return own != null && own.isHuman ? own : null;
    }
}
