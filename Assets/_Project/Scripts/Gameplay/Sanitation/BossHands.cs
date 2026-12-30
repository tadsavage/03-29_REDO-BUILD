using System.Collections.Generic;
using UnityEngine;

/// <summary>Watches the on-foot boss come out of a bathroom (2026-12-28). Unwashed hands and a witness = the word goes round from one employee to the next for two
/// game days, or until somebody sees the boss wash. Rules and lines: <see cref="BossHandsRules"/>. Stands still while the game is paused; off in HAL blocks.</summary>
public class BossHands : MonoBehaviour
{
    private static BossHands s_instance;
    private Bathroom _in;
    private float _watch, _spread, _nextToBoss = 4f, _nextAbout = 30f, _nextSniff;

    /// <summary>They went and have not washed since.</summary>
    public static bool Dirty { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { s_instance = null; Dirty = false; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        if (s_instance != null) return;
        var go = new GameObject("BossHands");
        DontDestroyOnLoad(go);
        s_instance = go.AddComponent<BossHands>();
    }

    public static BossGossip Talk { get { var s = MessService.Capture(); return s.boss ??= new BossGossip(); } }
    private static string Boss => ManagerProfileStore.Load()?.name;

    public static void Went() => Dirty = true;

    /// <summary>Washed. Whoever sees it clears the boss's name.</summary>
    public static void Washed()
    {
        Dirty = false;
        if (s_instance != null) s_instance._watch = 0f;
        if (!MessService.Active || GameWeek.Service() == null || !Talk.Alive(GameWeek.NowMinute) || Witness() is not { } who) return;
        BossHandsRules.Forget(Talk);
        Speak(who, BossHandsRules.Redeemed);
        SystemsLogWindow.Log($"{who.Record.employeeName} saw the boss wash their hands. All is forgiven.");
    }

    /// <summary>Back to the view from above.</summary>
    public static void LeftFoot() { Dirty = false; if (s_instance != null) { s_instance._in = null; s_instance._watch = 0f; } }

    public static BossScent Scent { get { var s = MessService.Capture(); return s.scent ??= new BossScent(); } }

    /// <summary>The attendant sprays the boss with one of the bottles.</summary>
    public static void Spray(int scent)
    {
        if (!MessService.Active || GameWeek.Service() == null) return;
        var worn = Scent;
        if (worn.seed == 0) worn.seed = Random.Range(1, 1000000);
        ScentRules.Spray(worn, scent, GameWeek.NowMinute);
        if (s_instance != null) s_instance._nextSniff = 3f;
    }

    /// <summary>Whoever gets near the freshly sprayed boss says what they think, on foot, paused or not. It counts once for each person.</summary>
    private void Sniff(float real)
    {
        if (!JumpInPlayer.IsActive || JumpInPlayer.IntroPlaying || !MessService.Active || GameWeek.Service() == null || EmployeeRegistry.Instance == null) return;
        var worn = Scent;
        if (!worn.Alive(GameWeek.NowMinute) || (_nextSniff -= real) > 0f) return;
        _nextSniff = 1f;
        EmployeeIdentity near = null; float least = ScentRules.SniffMetres;
        foreach (var e in EmployeeRegistry.Instance.All)
        {
            if (e == null || e.Record == null || worn.smelled.Contains(e.Record.employeeGuid) || !CrewRemarks.CanSpeakUp(e)) continue;
            float d = Vector3.Distance(e.transform.position, JumpInPlayer.Feet);
            if (d < least) { least = d; near = e; }
        }
        if (near == null) return;
        _nextSniff = Random.Range(9f, 16f);
        worn.smelled.Add(near.Record.employeeGuid);
        CrewRemarks.SayOneOf(near, ScentRules.Lines(worn.luck), Boss);
        if (worn.luck != 0) EmployeeFeelings.Add(near, Feeling.Appreciated, worn.luck * ScentRules.Appreciated);
    }

    private void Update()
    {
        Sniff(Mathf.Min(Time.unscaledDeltaTime, 0.1f));
        if (Time.timeScale <= 0f || !MessService.Active || GameWeek.Service() == null || ShiftDutyService.Loading || EmployeeRegistry.Instance == null) return;
        float real = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
        bool onFoot = JumpInPlayer.IsActive && !JumpInPlayer.IntroPlaying;
        if (onFoot)
        {
            var now = Bathroom.At(JumpInPlayer.Feet);
            if (_in != null && now == null && Dirty) _watch = BossHandsRules.WitnessSeconds;
            _in = now;
            if (_in == null && _watch > 0f)
            {
                _watch -= real;
                if (Witness() is { } who) Caught(who);
                else if (_watch <= 0f) Dirty = false;          // got away with it
            }
        }
        long minute = GameWeek.NowMinute;
        if (!Talk.Alive(minute)) { if (Talk.until > 0) BossHandsRules.Forget(Talk); return; }
        if ((_spread -= Time.deltaTime) <= 0f) { _spread = BossHandsRules.SpreadEvery; Spread(); }
        Remarks(real, onFoot);
    }

    private void Caught(EmployeeIdentity who)
    {
        _watch = 0f; Dirty = false;
        BossFile.CaughtUnwashed();
        bool again = Talk.Alive(GameWeek.NowMinute);
        BossHandsRules.Caught(Talk, who.Record.employeeGuid, who.Record.employeeName, GameWeek.NowMinute);
        Speak(who, again ? BossHandsRules.Again : BossHandsRules.Seen);
        SystemsLogWindow.Log($"{who.Record.employeeName} saw the boss leave the bathroom without washing their hands. Word gets around.");
        _nextToBoss = Random.Range(8f, 14f); _nextAbout = Random.Range(15f, 30f);
    }

    /// <summary>Whoever sees the boss right now, the nearest.</summary>
    private static EmployeeIdentity Witness()
    {
        if (!JumpInPlayer.IsActive || EmployeeRegistry.Instance == null) return null;
        EmployeeIdentity best = null; float least = float.MaxValue;
        foreach (var e in EmployeeRegistry.Instance.All)
        {
            if (!Awake(e)) continue;
            var gap = JumpInPlayer.Feet - e.transform.position;
            if (Mathf.Abs(gap.y) > 1.5f) continue;
            gap.y = 0f;
            float d = gap.magnitude;
            if (d >= least || !BossHandsRules.Sees(d, Vector3.Angle(e.transform.forward, gap)) || !JumpInPlayer.InSight(e.transform.position + Vector3.up * 1.6f)) continue;
            least = d; best = e;
        }
        return best;
    }

    private static bool Awake(EmployeeIdentity e) =>
        e != null && e.isActiveAndEnabled && e.Record != null && ShiftDutyService.IsOnProperty(e) && !AccidentService.IsDown(e) && !AmbulanceService.IsPatient(e);

    private static void Spread()
    {
        var learned = new List<EmployeeIdentity>();
        foreach (var a in EmployeeRegistry.Instance.All)
        {
            if (!Awake(a) || Talk.Knows(a.Record.employeeGuid)) continue;
            foreach (var b in EmployeeRegistry.Instance.All)
                if (b != a && Awake(b) && Talk.Knows(b.Record.employeeGuid) && BossHandsRules.Spreads(Vector3.Distance(a.transform.position, b.transform.position), Random.value)) { learned.Add(a); break; }
        }
        foreach (var e in learned) BossHandsRules.Tell(Talk, e.Record.employeeGuid);
    }

    private void Remarks(float real, bool onFoot)
    {
        _nextToBoss -= real; _nextAbout -= real;
        EmployeeIdentity near = null, far = null; float least = 7f; int n = 0;
        if (_nextToBoss > 0f && _nextAbout > 0f) return;
        foreach (var e in EmployeeRegistry.Instance.All)
        {
            if (e == null || e.Record == null || !Talk.Knows(e.Record.employeeGuid) || !CrewRemarks.CanSpeakUp(e)) continue;
            float d = onFoot ? Vector3.Distance(e.transform.position, JumpInPlayer.Feet) : float.MaxValue;
            if (d < least) { least = d; near = e; }
            else if (Random.Range(0, ++n) == 0) far = e;
        }
        if (_nextToBoss <= 0f)
        {
            _nextToBoss = near != null ? Random.Range(12f, 24f) : 1f;
            if (near != null) { CrewRemarks.SayOneOf(near, BossHandsRules.ToBoss, Boss); return; }
        }
        if (_nextAbout > 0f) return;
        _nextAbout = far != null ? Random.Range(35f, 70f) : 3f;
        if (far != null) CrewRemarks.SayOneOf(far, BossHandsRules.AboutBoss, Boss);
    }

    /// <summary>Said at once, whatever they are doing.</summary>
    private static void Speak(EmployeeIdentity e, string[] of)
    {
        string name = Boss;
        WorldSpeechBubbles.Show(e.transform, SanitationLines.Pick(of).Replace("{0}", string.IsNullOrWhiteSpace(name) ? "the boss" : name), 6f);
    }
}
