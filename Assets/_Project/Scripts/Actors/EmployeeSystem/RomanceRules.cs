using System;
using System.Collections.Generic;

public enum RomanceStage { Crush, Affair, Couple, Married }

/// <summary>Two people at work. Saved in <see cref="HrState"/>.</summary>
[Serializable]
public class Romance
{
    public string a, b;
    public RomanceStage stage;
    public int since;                // game day this stage began
    public int weddingDay = -1;      // planned; married once it is over
    public int lastMet;
}

/// <summary>They were together. For a week they would rather not see each other.</summary>
[Serializable]
public class BreakUp { public string a, b; public int day; }

public enum RomanceTurn { Nothing, Begins, Fizzles, FoundOut, BreaksUp, Official, Engaged }
public enum Showdown { Yelling, FistFight, Shooting }

/// <summary>
/// How love goes in a warehouse (2026-12-23), numbers only. Once a day, per pair: crush > affair > couple > wedding, or it ends. About one affair in eight
/// lasts. Somebody who already has somebody gets found out sooner or later: mostly yelling, now and then fists, and hardly ever something much worse.
/// </summary>
public static class RomanceRules
{
    public const int CrushDays = 2, AffairDays = 4, CoupleDays = 10, IceDays = 7, ShootingGapDays = 100, MostRomances = 4;
    public const float NewCrush = 0.18f, CrushOn = 0.22f, CrushOff = 0.12f;
    public const float FoundOutTaken = 0.10f, FoundOut = 0.012f, AffairEnds = 0.055f, GoesOfficial = 0.032f;
    public const float CoupleEnds = 0.012f, Engaged = 0.07f, MarriageEnds = 0.0006f;
    public const float TakenChance = 0.25f;          // somebody at home
    public const float AffairPace = 0.95f, BreakUpFun = -15f, IceNoShow = 0.25f;
    public const float MarriedRaise = 0.5f, MarriedQuit = 0.08f, SpouseWalks = 0.3f;
    public const float FistChance = 0.18f, GunChance = 0.02f;

    /// <param name="luck">A Smooth Talker makes it likelier that a crush goes somewhere.</param>
    public static RomanceTurn Day(Romance r, int day, bool taken, float roll, float luck = 1f)
    {
        int days = day - r.since;
        switch (r.stage)
        {
            case RomanceStage.Crush:
                if (days < CrushDays) return RomanceTurn.Nothing;
                return roll < CrushOn * luck ? RomanceTurn.Begins : roll < CrushOn * luck + CrushOff ? RomanceTurn.Fizzles : RomanceTurn.Nothing;
            case RomanceStage.Affair:
                if (days < AffairDays) return RomanceTurn.Nothing;
                float found = taken ? FoundOutTaken : FoundOut;
                if (roll < found) return RomanceTurn.FoundOut;
                if (roll < found + AffairEnds) return RomanceTurn.BreaksUp;
                return !taken && roll < found + AffairEnds + GoesOfficial ? RomanceTurn.Official : RomanceTurn.Nothing;
            case RomanceStage.Couple:
                if (r.weddingDay >= 0) return RomanceTurn.Nothing;
                if (roll < CoupleEnds) return RomanceTurn.BreaksUp;
                return days >= CoupleDays && roll < CoupleEnds + Engaged ? RomanceTurn.Engaged : RomanceTurn.Nothing;
            default:
                return roll < MarriageEnds ? RomanceTurn.BreaksUp : RomanceTurn.Nothing;
        }
    }

    public static Showdown HowBad(float roll, int day, int lastShooting) =>
        roll < GunChance && day - lastShooting >= ShootingGapDays && day > 20 ? Showdown.Shooting : roll < GunChance + FistChance ? Showdown.FistFight : Showdown.Yelling;

    public static bool Has(Romance r, string guid) => r.a == guid || r.b == guid;
    public static string Other(Romance r, string guid) => r.a == guid ? r.b : r.a;
    public static bool Same(string a1, string b1, string a2, string b2) => (a1 == a2 && b1 == b2) || (a1 == b2 && b1 == a2);

    /// <summary>These two broke up within the week.</summary>
    public static bool OnIce(List<BreakUp> l, string a, string b, int day)
    {
        foreach (var x in l) if (day - x.day < IceDays && Same(x.a, x.b, a, b)) return true;
        return false;
    }
}
