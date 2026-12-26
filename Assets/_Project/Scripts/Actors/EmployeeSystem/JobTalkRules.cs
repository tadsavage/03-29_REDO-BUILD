using System;
using UnityEngine;

/// <summary>Where one person stands with the job: raise requests and how close they are to quitting (2026-12-23).
/// Saved on <see cref="EmployeeRecord.jobTalk"/>. Days are game days, which start at 1: 0 = never / none.</summary>
[Serializable]
public class JobTalk
{
    public bool asking;            // waiting for an answer about money
    public bool promised;          // ...and you told them to come back today
    public int askedDay, lastAskDay, lastAskLevel, promiseDay, refusals;
    public int sulkUntilDay;       // works slower before this day
    public int angryUntilDay;      // turned down badly: a good mood does not calm them before this day
    public int stage;              // 0 fine, 1 grumbling, 2 looking around, 3 gave notice
    public int daysUnder35, daysUnder28;
    public int noticeDay;          // the day they gave notice or walked out (the crew-wide pause reads it)
    public int lastDay;            // stage 3: their last day
    public long quitAtMinute;      // from this absolute game minute on they no longer work here (0 = staying)
    public bool saidGoodbye;
}

public enum RaiseAnswer { Yes, Half, Later, No, Ignored }
public enum RaiseReaction { Happy, Okay, Waits, Shrugs, Sulks, LooksAround }
public enum QuitStep { None, Grumbles, LooksAround, GivesNotice, WalksOut, CalmsDown, Stays, Leaves }

/// <summary>
/// The rules for raises and quitting (step 2 of docs/superpowers/specs/2026-12-23-morale-survey-design.md). Pure, no scene: tested and
/// simulated by JobTalkRulesTests. The game side is <see cref="JobTalkService"/>.
/// </summary>
public static class JobTalkRules
{
    public const int AskAfterDays = 5, AskAgainDays = 7, PromiseDays = 3, SulkDays = 2, AngryDays = 4;
    public const float AskUnderPaid = 35f;
    public const float GrumbleUnder = 35f, LookUnder = 28f, WalkOutUnder = 10f, CalmAt = 40f;
    public const int LookAfterDays = 2, CrewPauseDays = 2;
    public const float NoticeChance = 0.20f, CoolNoticeChance = 0.10f, WalkOutChance = 0.10f;
    public const float SulkPace = 0.9f;
    public const float YesLift = 15f, HalfLift = 5f, NoHit = 15f, BrokenPromiseHit = 25f, QuitFunHit = 3f;

    public static bool WantsRaise(JobTalk t, float paid, int daysHere, int skillLevel, int day, float gap = 1f) =>
        !t.asking && t.promiseDay == 0 && t.stage < 3 && t.quitAtMinute == 0 && daysHere >= AskAfterDays && paid < AskUnderPaid
        && (t.lastAskDay == 0 || skillLevel > t.lastAskLevel || day - t.lastAskDay >= AskAgainDays * gap);

    /// <summary>A little over the going rate, and never less than 5% more, in quarters.</summary>
    public static float RaiseTo(float wage, float goingRate) => Mathf.Ceil(Mathf.Max(goingRate * 1.02f, wage * 1.05f) * 4f - 0.001f) / 4f;

    public static float HalfWay(float wage, float raiseTo) => Mathf.Round((wage + raiseTo) * 0.5f * 100f) / 100f;

    public static void Ask(JobTalk t, int skillLevel, int day)
    {
        t.asking = true; t.askedDay = t.lastAskDay = day; t.lastAskLevel = skillLevel; t.promiseDay = 0;
    }

    /// <summary>How they take the answer. Only the state changes here; wage and feelings are the caller's.</summary>
    public static RaiseReaction Answer(JobTalk t, RaiseAnswer a, bool thickSkinned, bool touchy, int day)
    {
        bool wasPromised = t.promised;
        t.asking = t.promised = false;
        switch (a)
        {
            case RaiseAnswer.Yes: Calm(t); t.refusals = 0; return RaiseReaction.Happy;
            case RaiseAnswer.Half: t.refusals = 0; return RaiseReaction.Okay;
            case RaiseAnswer.Later when !wasPromised: t.promiseDay = day + PromiseDays; return RaiseReaction.Waits;
        }
        t.refusals++;
        if (touchy || t.refusals >= 2)
        {
            t.stage = Mathf.Max(t.stage, 2);
            t.angryUntilDay = day + AngryDays;
            return RaiseReaction.LooksAround;
        }
        if (thickSkinned) return RaiseReaction.Shrugs;
        t.sulkUntilDay = day + SulkDays;
        return RaiseReaction.Sulks;
    }

    /// <summary>What an answer does to Appreciated. An ignored request costs half; a broken promise always costs the full 25.</summary>
    public static float AppreciatedChange(RaiseAnswer a, bool promised) => a switch
    {
        RaiseAnswer.Yes => YesLift,
        RaiseAnswer.Half => HalfLift,
        RaiseAnswer.Later when !promised => 0f,
        _ => promised ? -BrokenPromiseHit : a == RaiseAnswer.Ignored ? -NoHit * 0.5f : -NoHit,
    };

    public static void Calm(JobTalk t)
    {
        t.stage = 0; t.daysUnder35 = t.daysUnder28 = 0; t.lastDay = 0; t.angryUntilDay = 0; t.sulkUntilDay = 0;
    }

    /// <summary>One game midnight. crewClear: nobody else gave notice or walked out in the last two days. roll: 0..1.</summary>
    public static QuitStep Midnight(JobTalk t, float morale, int day, bool crewClear, float roll)
    {
        if (t.quitAtMinute != 0) return QuitStep.None;
        bool calm = morale >= CalmAt && day >= t.angryUntilDay;
        if (t.stage >= 3)
        {
            if (calm) { Calm(t); return QuitStep.Stays; }
            return day > t.lastDay ? QuitStep.Leaves : QuitStep.None;
        }
        t.daysUnder35 = morale < GrumbleUnder ? t.daysUnder35 + 1 : 0;
        t.daysUnder28 = morale < LookUnder ? t.daysUnder28 + 1 : 0;
        if (calm)
        {
            bool was = t.stage > 0;
            if (was) Calm(t);
            return was ? QuitStep.CalmsDown : QuitStep.None;
        }
        if (crewClear && morale < WalkOutUnder && roll < WalkOutChance) { t.noticeDay = day; return QuitStep.WalksOut; }
        if (crewClear && t.stage == 2 && roll < (morale < GrumbleUnder ? NoticeChance : CoolNoticeChance))
        {
            t.stage = 3; t.noticeDay = day; t.lastDay = day + 1;   // today and tomorrow
            return QuitStep.GivesNotice;
        }
        if (t.stage < 2 && t.daysUnder28 >= LookAfterDays) { t.stage = 2; return QuitStep.LooksAround; }
        if (t.stage < 1 && t.daysUnder35 >= 1) { t.stage = 1; return QuitStep.Grumbles; }
        return QuitStep.None;
    }
}
