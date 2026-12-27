using UnityEngine;

/// <summary>The sound of the awards show: Mr Savage's narration (one recording for the whole show, so the show's clock and his voice run together), boat horns that count
/// the places, fanfares. Everything else gets out of the way while he talks. Sounds: python Assets/_Project/Audio/Tools/podium_audio.py.</summary>
public class PodiumSound : MonoBehaviour
{
    /// <summary>The recording starts this long after the show does. Change this one number if his words come too early or too late.</summary>
    public const float VoiceAt = 1f;
    private const float Step = 0.05f, Under = 0.28f, HornUnder = 0.42f, TootEvery = 0.37f;

    private AudioSource _voice, _band, _horns, _music;
    private AudioClip _short, _long, _open, _sting, _big, _roll;
    private bool[] _talk = System.Array.Empty<bool>();
    private float _duck = 1f, _wait, _latest, _next;
    private int _toots;
    private bool _longOne, _begun;

    private static float Master => PlayerPrefs.GetFloat("GameVolume", 1f);
    public bool Talking { get; private set; }
    public float VoiceTime => _voice != null && _voice.isPlaying ? _voice.time : -1f;

    /// <summary>When in a full show of five this place comes up. With fewer people the narration jumps to the first one there is.</summary>
    public static float ShowTime(int place, float intro, float person) => place <= 0 ? 0f : intro + (5 - Mathf.Clamp(place, 1, 5)) * person;
    /// <summary>One short one for the first person shown, four for the fourth; the winner gets the long one (0).</summary>
    public static int Toots(int place) => place <= 1 ? 0 : 6 - Mathf.Min(place, 5);

    public static PodiumSound On(GameObject go, bool narrate, AudioClip groove)
    {
        var s = go.AddComponent<PodiumSound>();
        AudioSource Source() { var a = go.AddComponent<AudioSource>(); a.spatialBlend = 0f; a.playOnAwake = false; return a; }
        s._voice = Source(); s._voice.priority = 0; s._band = Source(); s._horns = Source(); s._music = Source(); s._music.loop = true; s._music.clip = groove;
        AudioClip Get(string n) => Resources.Load<AudioClip>("Podium/" + n);
        s._short = Get("HornShort"); s._long = Get("HornLong"); s._open = Get("FanfareOpen"); s._sting = Get("Sting"); s._big = Get("FanfareBig"); s._roll = Get("DrumRoll");
        if (narrate) { s._voice.clip = Get("Narration"); s.Listen(s._voice.clip); }
        return s;
    }

    /// <summary>Notes where he speaks, so that the rest can go quiet just before.</summary>
    private void Listen(AudioClip c)
    {
        if (c == null) return;
        var d = new float[c.samples * c.channels];
        if (!c.GetData(d, 0)) return;
        int n = Mathf.Max(1, (int)(c.frequency * Step) * c.channels);
        _talk = new bool[d.Length / n];
        for (int i = 0; i < _talk.Length; i++)
        {
            double sum = 0; for (int k = 0; k < n; k += 4) sum += d[i * n + k] * d[i * n + k];
            _talk[i] = System.Math.Sqrt(sum / (n / 4)) > 0.055;
        }
    }

    private bool Speaks(float from, float to)
    {
        for (int i = Mathf.Max(0, (int)(from / Step)); i <= (int)(to / Step) && i < _talk.Length; i++) if (_talk[i]) return true;
        return false;
    }

    public void Open() => Band(_open, 0.85f);
    public void Lift() => Band(_sting, 0.7f);
    public void Roll() => Band(_roll, 0.8f);
    public void Finale() => Band(_big, 0.95f);
    public void Dance() { if (!_music.isPlaying) _music.Play(); }
    public void LongHorn() { if (_long != null) _horns.PlayOneShot(_long, 0.8f * Master); }

    /// <summary>Somebody is up: a sting, then their horns, in a pause of the narration if there is one soon.</summary>
    public void Person(int place)
    {
        if (place != 1) Band(_sting, 0.6f);
        _longOne = place <= 1; _toots = Toots(place);
        _wait = _longOne ? 0.1f : 0.75f; _latest = 1.7f; _next = 0f;
    }

    public void Toot(int count) { _longOne = false; _toots = count; _wait = 0f; _latest = 1f; _next = 0f; }

    private void Band(AudioClip c, float volume) { if (c != null) _band.PlayOneShot(c, volume * Master); }

    /// <param name="show">Seconds into a full show of five.</param>
    /// <param name="jump">Somebody clicked on: the narration goes there too.</param>
    /// <param name="fade">1 = normal, 0 = the show is over.</param>
    public void Tick(float dt, float show, bool jump, float fade)
    {
        float want = show - VoiceAt;
        var c = _voice.clip;
        if (c != null && want >= 0f && want < c.length - 0.1f)
        {
            if (!_voice.isPlaying) { if (!_begun || jump) { _begun = true; _voice.Play(); _voice.time = want; } }
            else if (Mathf.Abs(_voice.time - want) > (jump ? 0.35f : 1f)) _voice.time = want;
        }
        else if (_voice.isPlaying && want < 0f) _voice.Stop();
        float at = _voice.isPlaying ? _voice.time : -10f;
        Talking = Speaks(at - 0.15f, at + 0.25f) && at >= 0f;
        _duck = Mathf.MoveTowards(_duck, Talking ? 0f : 1f, dt * (Talking ? 6f : 2.2f));
        _voice.volume = Master * fade;
        _band.volume = Mathf.Lerp(Under, 1f, _duck) * fade;
        _horns.volume = Mathf.Lerp(HornUnder, 1f, _duck) * fade;
        _music.volume = 0.5f * Mathf.Lerp(Under, 1f, _duck) * Master * fade;

        if (_toots <= 0 && !_longOne) return;
        _wait -= dt; _latest -= dt;
        if (_wait > 0f) return;
        if (_longOne) { _longOne = false; LongHorn(); return; }
        if (_next <= 0f && Talking && _latest > 0f) return;      // he is still talking
        _latest = 0f; _next -= dt;
        if (_next > 0f) return;
        if (_short != null) _horns.PlayOneShot(_short, 0.8f * Master);
        _toots--; _next = TootEvery;
    }
}
