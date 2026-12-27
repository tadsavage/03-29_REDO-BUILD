using GameCore.Economy;
using GameCore.Services;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Everybody on the crew notices the boss's new look once: the first time they see them on foot (Jump In) after the change, one at a time.
/// What each of them saw last is kept in their own record, so it is in the save. Also hands out the helmet for the first 24 hours of a game.</summary>
public class BossLookReactions : MonoBehaviour
{
    public const float SeesWithinMeters = 7f, MinGap = 7f, MaxGap = 16f;
    private const long FirstDayDone = 8 * 60 + 24 * 60;     // a game starts at 8:00 on day 1

    private static BossLookReactions s_instance;
    private static string s_look, s_name;
    private float _tick, _next = 2f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        s_instance = null; s_look = s_name = null;
        ManagerProfileStore.Saved -= Remember;
        ManagerProfileStore.Saved += Remember;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        if (s_instance != null) return;
        var go = new GameObject("BossLookReactions");
        DontDestroyOnLoad(go);
        s_instance = go.AddComponent<BossLookReactions>();
        Remember(ManagerProfileStore.Load());
    }

    private static void OnSceneLoaded(Scene s, LoadSceneMode m) => Remember(ManagerProfileStore.Load());

    private static void Remember(ManagerProfile p)
    {
        s_look = p != null ? BossLookRules.Memory(p) : null;
        s_name = p?.name;
    }

    private void Update()
    {
        _next -= Time.unscaledDeltaTime;
        if ((_tick -= Time.unscaledDeltaTime) > 0f) return;
        _tick = 0.5f;
        var crew = EmployeeRegistry.Instance;
        if (crew == null || !EmployeeFeelings.Active) return;
        ServiceLocator.TryGet(out SimulationTimeService clock);
        if (clock == null) return;
        if (clock.TotalMinutesElapsed >= FirstDayDone && AvatarUnlockManager.UnlockAchievementItem(AvatarUnlockManager.VetHelmet))
            UIToast.Show("You survived 24 hours. New headwear for your manager: the 24-Hour Vet Helmet.", 6f);
        if (s_look == null) return;

        bool onFoot = JumpInPlayer.IsActive && !JumpInPlayer.IntroPlaying && Time.timeScale > 0f && !UIModalGuard.IsCapturing;
        EmployeeIdentity nearest = null;
        float near = SeesWithinMeters;
        foreach (var e in crew.All)
        {
            var r = e != null ? e.Record : null;
            if (r == null) continue;
            if (string.IsNullOrEmpty(r.seenBossLook)) { r.seenBossLook = s_look; continue; }   // new here, or an old save: this is how they know the boss
            if (!onFoot || _next > 0f || r.seenBossLook == s_look) continue;
            float d = Vector3.Distance(e.transform.position, JumpInPlayer.Feet);
            if (d < near && CrewRemarks.CanSpeakUp(e)) { near = d; nearest = e; }
        }
        if (nearest != null) React(nearest, clock.Day);
    }

    private void React(EmployeeIdentity e, int day)
    {
        var r = e.Record;
        var change = BossLookRules.Compare(r.seenBossLook, s_look);
        r.seenBossLook = s_look;
        if (change == LookChange.None) return;
        bool knows = r.hireGameDay >= 0 && day - r.hireGameDay >= BossLookRules.KnowsBossAfterDays;
        CrewRemarks.SayOneOf(e, BossLookRules.Lines(change, knows), s_name);
        _next = Random.Range(MinGap, MaxGap);
    }
}
