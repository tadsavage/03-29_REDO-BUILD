using GameCore.Inventory;
using UnityEngine;

/// <summary>
/// The crew reacts to what happens in the warehouse (2026-12-15, Mr Savage: "lots of visual", cheering / clapping / booing).
///  - An order SHIPS ON TIME: everyone on site gets +1 morale, and those standing with free hands cheer, clap or (very happy) dance
///    for a few seconds. Miserable people (morale &lt; 30) don't join in.
///  - An order ships LATE (fined): standing people who care (morale &gt;= 40) groan, a fed-up few yell or bang a fist. No morale change.
/// Uses <see cref="EmployeeBodyLanguage.PlayClip"/> (the Mixamo clips in <see cref="MoodClipLibrary"/>). Off during HAL blocks.
/// </summary>
public static class CrewReactions
{
    public static bool Enabled = true;
    public const float OnTimeMorale = 1f;
    public const float OnTimeFun = 0.5f, LateFun = -2f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Hook()
    {
        // Static event + Domain Reload off: detach first so a second Play session does not react twice.
        OrderService.OnOrderShipped -= OnShipped;
        OrderService.OnOrderShipped += OnShipped;
    }

    private static void OnShipped(OrderData order)
    {
        if (!Enabled || order == null || EmployeeRegistry.Instance == null || HalIsPlaying()) return;
        bool late = order.HasBeenFined;
        string id = order.OrderNumber ?? order.OrderId;
        int cheered = 0;

        foreach (var e in EmployeeRegistry.Instance.All)
        {
            var r = e != null ? e.Record : null;
            if (r == null || e.SystemManaged || r.status != EmploymentStatus.Active || ShiftDutyService.IsHome(e)) continue;
            var body = e.GetComponent<EmployeeBodyLanguage>();

            EmployeeFeelings.Add(e, Feeling.Fun, late ? LateFun : OnTimeFun);
            if (!late)
            {
                EmployeeMorale.Change(e, OnTimeMorale, $"{id} shipped on time", show: false);   // one log line instead of a "+1 morale" over every head
                if (body == null || r.morale < 30f || !body.CanReact()) continue;
                var kind = r.morale >= 80f && Random.value < 0.5f ? MoodClipKind.Happy : MoodClipKind.Celebrate;
                if (body.PlayClip(kind, Random.Range(3f, 4.5f))) cheered++;
            }
            else
            {
                if (body == null || r.morale < 40f || !body.CanReact()) continue;
                if (r.morale < 55f && Random.value < 0.5f) body.PlayClip(MoodClipKind.Angry, -1f);
                else body.Say(Random.value < 0.5f ? "Aw, man..." : "Late again?", EmployeeMorale.DownColor);
            }
        }

        if (!late && cheered > 0) SystemsLogWindow.Log($"{id} shipped on time - the crew cheers ({cheered} on the floor). +{OnTimeMorale:0} morale for everyone on site.");
    }

    private static bool HalIsPlaying()
    {
        var bot = GameCore.Diagnostics.PlaytestBot.Instance;
        return bot != null && bot.Running && !bot.ObserveOnly;
    }
}
