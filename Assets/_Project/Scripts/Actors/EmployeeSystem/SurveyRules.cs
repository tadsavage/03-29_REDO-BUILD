using System;
using System.Collections.Generic;
using UnityEngine;

public enum SurveyStyle { Listen, Praise, Promise, CrackDown }

/// <summary>One anonymous paper form. The author is saved, but the player only learns it by guessing right.</summary>
[Serializable]
public class SurveyForm
{
    public string author;                 // employeeGuid
    public int[] answers = new int[5];    // in Feeling order: 0 disagree, 1 not sure, 2 agree
    public string comment;
    public bool solved;                   // the player worked out who wrote it
    public string solvedName;
}

/// <summary>The survey the company is in, saved in SaveData.survey.</summary>
[Serializable]
public class SurveyState
{
    public int number;               // surveys run so far
    public bool running;             // people are filling it in tonight
    public int nextDay, offerDay;    // first day another may start / HR brings it up again
    public long resultsAt = -1;      // game minute the forms land on the desk
    public int score;
    public bool seen, shared, fear;  // fear: somebody was found out and shouted at, so the next forms give less away
    public List<SurveyForm> forms = new List<SurveyForm>();
}

/// <summary>What the survey did to one person, on EmployeeRecord.surveyTalk.</summary>
[Serializable]
public class SurveyTalk
{
    public int talkedNumber;         // the survey they were last spoken to about
    public bool liesNext;            // was cracked down on: the next form is perfect
    public int promiseDay;           // judged on this midnight, 0 = no promise
    public int promiseFeeling;
    public float promiseFrom;
    public long pushedUntil;         // works faster out of fear until this game minute
}

/// <summary>Numbers of the Associate Insight Survey (design: docs/superpowers/specs/2026-12-23-morale-survey-design.md). Pure maths, tested by SurveyRulesTests.</summary>
public static class SurveyRules
{
    public const int MinCrew = 5, EveryDays = 7, FollowUpDays = 3, ScoreLastsDays = 14, ResultsHour = 7;
    public const float AgreeAt = 55f, DisagreeUnder = 40f, AnswerNoise = 5f;
    public const float ListenLift = 15f, PraiseAppreciated = 10f, PraiseFun = 5f, AngryUnder = 25f;
    public const float PromiseLift = 20f, PromiseBroken = -30f, PromiseNeeds = 5f, NothingToFixAt = 45f, CrackDownHit = -25f, SharedLift = 5f;
    public const int PromiseDays = 3;
    public const float PushedPace = 1.10f;
    public const int PushedMinutes = 1440;
    public const float ClueChance = 0.75f, ClueChanceScared = 0.25f;

    public static readonly string[] Questions =
    {
        "I feel safe here.", "I am paid fairly.", "My schedule works for my life.", "My boss makes me feel appreciated.", "This job is fun.",
    };

    /// <summary>noise -1..1: people are not exact about their feelings.</summary>
    public static int Answer(float feeling, float noise)
    {
        float v = feeling + noise * AnswerNoise;
        return v >= AgreeAt ? 2 : v < DisagreeUnder ? 0 : 1;
    }

    /// <summary>0-100: agree 100, not sure 50, disagree 0, averaged over every answer of every form.</summary>
    public static int Score(List<SurveyForm> forms)
    {
        int sum = 0, n = 0;
        if (forms != null) foreach (var f in forms) foreach (int a in f.answers) { sum += a * 50; n++; }
        return n == 0 ? 0 : Mathf.RoundToInt((float)sum / n);
    }

    /// <summary>+1 people want to work here, -1 word got around, 0 nobody cares.</summary>
    public static int Reputation(int score) => score >= 60 ? 1 : score < 40 ? -1 : 0;
    public static float ApplicantFactor(int reputation) => reputation > 0 ? 1.25f : reputation < 0 ? 0.75f : 1f;
    public static int ExtraYears(int reputation) => reputation * 2;
    public static float Stars(int score) => Mathf.Clamp(Mathf.Round(score / 10f) / 2f, 0.5f, 5f);

    public static float AppreciatedChange(SurveyStyle s, bool rightPerson, float worst) => s switch
    {
        SurveyStyle.Listen => ListenLift * (rightPerson ? 2f : 1f),
        SurveyStyle.Praise => worst < AngryUnder ? 0f : PraiseAppreciated * (rightPerson ? 2f : 1f),
        SurveyStyle.Promise => PromiseLift,
        _ => CrackDownHit,
    };

    public static float FunChange(SurveyStyle s, bool rightPerson, float worst) =>
        s == SurveyStyle.Praise && worst >= AngryUnder ? PraiseFun * (rightPerson ? 2f : 1f) : 0f;

    /// <summary>Where a promise is measured from. The promise itself lifts Appreciated and that fades again, so there the bar sits higher: doing nothing is not enough, donuts are.</summary>
    public static float PromiseFrom(Feeling worst, float before) => worst == Feeling.Appreciated ? before + 10f : before;

    /// <summary>Kept = clearly better than on the day of the promise, or no longer a complaint.</summary>
    public static bool PromiseKept(float from, float now) => now >= from + PromiseNeeds || now >= NothingToFixAt;
}
