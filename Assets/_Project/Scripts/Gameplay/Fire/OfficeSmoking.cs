using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

/// <summary>
/// The really bad ones smoke in the offices, right under the sign (Mr Savage, 2026-12-26). Smokers who are careless and unhappy, between two jobs, now and
/// then. It is a cigarette like any other for <see cref="FireService.Cigarette"/>, only riskier.
/// </summary>
public class OfficeSmoking : MonoBehaviour
{
    private const float ChancePerHour = 0.22f;
    private static OfficeSmoking s_instance;
    private long _hour = -1;
    private float _tick;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => s_instance = null;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        if (s_instance != null) return;
        var go = new GameObject("OfficeSmoking");
        DontDestroyOnLoad(go);
        s_instance = go.AddComponent<OfficeSmoking>();
    }

    public static bool IsBadEnough(float safety, float morale) => safety < 40f && morale < 45f;

    private void Update()
    {
        _tick -= Time.deltaTime;
        if (_tick > 0f) return;
        _tick = 1f;
        if (!EmployeeFeelings.Active || GameWeek.Service() == null || ShiftDutyService.Loading || EmployeeRegistry.Instance == null || FireService.Burning) return;
        long hour = GameWeek.NowMinute / 60;
        if (_hour < 0 || hour < _hour) { _hour = hour; return; }
        if (hour == _hour) return;
        _hour = hour;
        foreach (var e in new List<EmployeeIdentity>(EmployeeRegistry.Instance.All))
        {
            if (e == null || e.Record == null || e.SystemManaged || !BreakService.IsFloorRole(e.Record.role) || !BreakActivity.IsSmoker(e) || !IsBadEnough(e.Record.safety, e.Record.morale)) continue;
            if (Random.value < ChancePerHour && Begin(e)) return;      // one at a time is enough
        }
    }

    /// <summary>Off to the nearest office for a smoke. False when they are busy or there is no office they can walk to.</summary>
    public static bool Begin(EmployeeIdentity e)
    {
        if (s_instance == null || !CrewStage.Available(e) || !BreakService.IsBetweenJobs(e)) return false;
        RoomRecord best = null; float near = float.MaxValue; Vector3 at = default;
        foreach (var r in RoomService.All)
        {
            if (!NoSmokingSigns.IsOffice(r)) continue;
            var c = new Vector2Int(r.x + r.w / 2, r.y + r.h / 2);
            var p = MessService.Center(c, r.level); float d = SameFloor.Distance(p, e.transform.position);
            if (d < near && CrewStage.Reachable(e, p, 1.6f) is { } spot) { near = d; best = r; at = spot; }
        }
        if (best == null) return false;
        var sign = NoSmokingSigns.In(best);
        var part = new CrewStage.Part { e = e, spot = at, look = () => sign != null ? sign.position : at + Vector3.forward, what = "Smoking in the office", minutes = 14 };
        if (!CrewStage.Join(part)) return false;
        s_instance.StartCoroutine(Smoke(e, part));
        return true;
    }

    private static IEnumerator Smoke(EmployeeIdentity e, CrewStage.Part part)
    {
        while (!part.There) { if (part.Over) yield break; yield return null; }
        yield return new WaitForSeconds(0.8f);                          // reads the sign first
        if (part.Over) yield break;
        WorldSpeechBubbles.Show(e.transform, FireLines.OfficeSmoke[Random.Range(0, FireLines.OfficeSmoke.Length)], 4.5f);
        var act = BreakActivity.For(e);
        if (act == null || !act.SmokeHere()) { CrewStage.Leave(part); yield break; }
        while (!part.Over && act != null && act.LightingUp) yield return null;
        if (act != null) act.Abort();
        CrewStage.Leave(part);
    }
}
