using UnityEngine;
using GameCore.Services;

/// <summary>The boss's record in the running game: the things that count call in here.</summary>
public static class BossFile
{
    private static BossRecord s_record = new BossRecord();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        s_record = new BossRecord();
        UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnScene;
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnScene;
    }

    private static void OnScene(UnityEngine.SceneManagement.Scene s, UnityEngine.SceneManagement.LoadSceneMode m) => s_record = new BossRecord();

    public static BossRecord Capture() => s_record;
    public static void Restore(BossRecord record) => s_record = record ?? new BossRecord();

    /// <summary>Everything the screens show, with the titles brought up to date.</summary>
    public static BossFacts Facts()
    {
        var f = Now();
        BossFileRules.Update(f);
        if (GameWeek.Service() != null) BossFileRules.Note(f, f.day);
        return f;
    }

    private static BossFacts Now()
    {
        float morale = 0f; int people = 0;
        if (EmployeeRegistry.Instance != null)
            foreach (var e in EmployeeRegistry.Instance.All)
                if (e != null && e.Record != null && !e.SystemManaged) { morale += e.Record.morale; people++; }
        return new BossFacts
        {
            record = s_record,
            day = Mathf.Max(1, GameWeek.Today),
            reputation = ServiceLocator.TryGet(out GameCore.Inventory.ReputationService rep) ? rep.Score : 0,
            crewMorale = people > 0 ? morale / people : 50f,
            vetHelmet = AvatarUnlockManager.IsUnlocked(AvatarUnlockManager.VetHelmet),
        };
    }

    /// <summary>Midnight: a day on which nobody opened the file still gets its point in the charts.</summary>
    public static void NewDay(int day)
    {
        if (day > 1) BossFileRules.Note(Now(), day - 1);
        Changed();
    }

    private static void Changed() { if (GameWeek.Service() != null) Facts(); }

    /// <summary>The player drove into something (or off something).</summary>
    public static void Crashed(float damage, bool newIncident)
    {
        if (newIncident) s_record.incidents++;
        s_record.lastIncidentDay = Mathf.Max(1, GameWeek.Today);
        s_record.propertyDamage += Mathf.RoundToInt(damage * BossFileRules.DollarsPerDamagePoint);
        Changed();
    }

    public static void Drove(float metres) => s_record.metresDriven += metres;
    public static void KilledForklift(bool fire) { s_record.forkliftsKilled++; if (fire) s_record.firesStarted++; Changed(); }
    public static void CaughtUnwashed() { s_record.caughtUnwashed++; Changed(); }
    public static void BoughtPizza() { s_record.pizzasBought++; Changed(); }
    public static void FiredSomebody() { s_record.peopleFired++; Changed(); }
}
