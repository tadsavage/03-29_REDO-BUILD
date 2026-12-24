using UnityEngine;

/// <summary>What the boss sends a supervisor over for.</summary>
public enum TalkKind { Overtime, SendHome, CheerUp, GetMoving, Praise, Coach, Train }

/// <summary>How it lands, best to worst.</summary>
public enum TalkReaction { Glad, Fine, Haggle, Sulk, Refuse, BlowUp }

/// <summary>What a supervisor does about a no when the player says nothing.</summary>
public enum TalkWay { Insist, TalkDown, Drop }

/// <summary>What the player can do about a no.</summary>
public enum StepIn { Sweeten, Drop, Insist }

/// <summary>Everything about one talk that matters for how it goes.</summary>
public struct TalkFacts
{
    public TalkKind kind;
    public int hours;                       // overtime only
    public float morale, fatigue;
    public int overtime;                    // 1 loves it, -1 hates it
    public int home;                        // 1 homebody, -1 needs the hours
    public bool upbeat, grumpy, sensitive;
    public float respect, fear;
    public Leadership lead;
    public int repeats;                     // the same visit earlier today
    public bool undeserved;                 // praise for nothing much
    public bool danger;                     // coached about working recklessly
}

/// <summary>What a talk leaves behind. Pace = a push for <see cref="SupervisorTalkRules.PushMinutes"/>.</summary>
public struct TalkEffect { public float morale, appreciated, fun, respect, fear, pace; }

/// <summary>
/// The numbers behind supervisors talking to people (step 2 of docs/superpowers/specs/2026-12-24-supervisors-design.md), with no scene in them.
/// Tested by SupervisorTalkRulesTests. The game side is <see cref="SupervisorTalks"/>.
/// </summary>
public static class SupervisorTalkRules
{
    public const float Luck = 0.35f;                 // each talk goes up to this much better or worse than it should
    public const float GladAt = 0.35f, FineAt = -0.20f, HaggleAt = -0.45f, SulkAt = -0.65f, RefuseAt = -1.0f;
    public const int GiveUpMinutes = 60, BeforeShiftEnd = 10, PushMinutes = 90;
    public const float CardSeconds = 30f;

    private static float Side(Leadership l, LeadPair p, float good, float bad) => SupervisorRules.Has(l, p, true) ? good : SupervisorRules.Has(l, p, false) ? bad : 0f;

    public static bool IsVisit(TalkKind k) => k is TalkKind.CheerUp or TalkKind.GetMoving || Teaches(k);

    /// <summary>Making somebody better. Never ends in a card: at worst they are not listening.</summary>
    public static bool Teaches(TalkKind k) => k is TalkKind.Praise or TalkKind.Coach or TalkKind.Train;

    /// <summary>How well this should go, before luck.</summary>
    public static float Score(in TalkFacts f)
    {
        float s = (f.morale - 50f) * 0.008f + (f.respect - 50f) * 0.010f + (f.upbeat ? 0.10f : 0f) - (f.grumpy ? 0.12f : 0f);
        var l = f.lead;
        s += Side(l, LeadPair.Temper, 0.12f, f.sensitive ? -0.32f : -0.22f) + Side(l, LeadPair.Teaching, 0.08f, -0.10f) + Side(l, LeadPair.Fairness, 0.08f, -0.05f)
           + Side(l, LeadPair.Backbone, 0.10f, -0.05f) + Side(l, LeadPair.Attention, 0.03f, -0.10f) + Side(l, LeadPair.Example, 0.12f, -0.10f);
        switch (f.kind)
        {
            case TalkKind.Overtime:
                s += f.overtime > 0 ? (f.hours <= 4 ? 0.70f : 0.35f)
                   : f.overtime < 0 ? (f.hours <= 2 ? -0.45f : f.hours <= 4 ? -0.70f : -0.95f)
                   : f.hours <= 2 ? 0f : f.hours <= 4 ? -0.15f : -0.35f;
                if (f.fatigue >= 70f) s -= 0.15f;
                break;
            case TalkKind.SendHome:
                s += f.home > 0 ? 0.40f : f.home < 0 ? -0.65f : 0.05f;
                if (f.fatigue >= 70f || f.morale < 35f) s += 0.35f;    // "you noticed"
                break;
            case TalkKind.CheerUp:
                s += 0.15f + Side(l, LeadPair.Backbone, 0f, 0.15f);    // a pushover is good at being nice
                break;
            case TalkKind.Praise: s += f.undeserved ? -0.30f : 0.30f; break;
            case TalkKind.Coach: s += -0.05f + Side(l, LeadPair.Teaching, 0.15f, -0.15f); break;
            case TalkKind.Train: s += 0.05f + Side(l, LeadPair.Teaching, 0.20f, -0.15f) - (f.fatigue >= 80f ? 0.20f : 0f); break;
            default:
                s += -0.15f + Side(l, LeadPair.Backbone, 0.10f, -0.10f);
                break;
        }
        return s - 0.35f * f.repeats;
    }

    /// <summary>Scared people do not say no, they swallow it. When it does boil over, it boils over.</summary>
    private static bool Dares(in TalkFacts f) => f.fear < SupervisorRules.Feared;

    /// <summary>roll 0..1, higher is better luck.</summary>
    public static TalkReaction React(in TalkFacts f, float roll)
    {
        float s = Score(f) + (roll * 2f - 1f) * Luck;
        if (s >= GladAt) return TalkReaction.Glad;
        if (s >= FineAt) return TalkReaction.Fine;
        if (Teaches(f.kind)) return s >= HaggleAt ? TalkReaction.Fine : TalkReaction.Sulk;
        if (s >= HaggleAt) return Dares(f) ? TalkReaction.Haggle : TalkReaction.Sulk;
        if (s >= SulkAt) return TalkReaction.Sulk;
        if (s >= RefuseAt) return Dares(f) && !IsVisit(f.kind) ? TalkReaction.Refuse : TalkReaction.Sulk;
        return TalkReaction.BlowUp;
    }

    /// <summary>The real chance (0..1) of a no or a blow-up.</summary>
    public static float TroubleChance(in TalkFacts f) => Teaches(f.kind) ? 0f :
        Mathf.Clamp01(((Dares(f) && !IsVisit(f.kind) ? SulkAt : RefuseAt) - Score(f) + Luck) / (2f * Luck));

    /// <summary>Somebody who bargains gets two hours less, unless the supervisor doesn't bargain.</summary>
    public static int HoursAfterHaggle(int hours, TalkWay way) => way == TalkWay.Insist || hours <= 2 ? hours : hours - 2;

    /// <summary>On the morale overtime costs (a plus stays a plus).</summary>
    public static float OvertimeMorale(float normal, TalkReaction how, bool respected)
    {
        if (normal >= 0f) return how >= TalkReaction.Sulk ? 0f : normal;
        return normal * how switch { TalkReaction.Glad => 0.5f, TalkReaction.Fine => respected ? 0.75f : 1f, TalkReaction.Haggle => 1f, TalkReaction.Sulk => 1.4f, _ => 1.6f };
    }

    /// <summary>Paid extra for it: it still costs them the evening, but a quarter of the sting is left.</summary>
    public static float BonusMorale(float normal) => normal >= 0f ? normal : normal * 0.25f;

    public static TalkEffect Effect(TalkKind kind, TalkReaction how)
    {
        var e = how switch
        {
            TalkReaction.Glad => new TalkEffect { respect = 3f, fear = -2f, appreciated = 4f },
            TalkReaction.Fine => new TalkEffect { respect = 1f, appreciated = 1f },
            TalkReaction.Haggle => new TalkEffect { respect = 1f, fear = -1f, appreciated = 2f },
            TalkReaction.Sulk => new TalkEffect { respect = -2f, fear = 1f, appreciated = -3f },
            _ => default,    // decided by whoever steps in
        };
        switch (kind)
        {
            case TalkKind.SendHome: e.morale = how switch { TalkReaction.Glad => 2f, TalkReaction.Sulk => -3f, _ => 0f }; break;
            case TalkKind.CheerUp:
                e.morale = how switch { TalkReaction.Glad => 4f, TalkReaction.Fine => 2f, TalkReaction.Haggle => 1f, TalkReaction.Sulk => -2f, _ => 0f };
                e.fun = Mathf.Max(0f, e.morale);
                break;
            case TalkKind.Praise: e.morale = how switch { TalkReaction.Glad => 3f, TalkReaction.Fine => 1f, TalkReaction.Sulk => -1f, _ => 0f }; break;
            case TalkKind.Coach: e.morale = how == TalkReaction.Sulk ? -1f : 0f; break;
            case TalkKind.Train: e.morale = how switch { TalkReaction.Glad => 2f, TalkReaction.Sulk => -1f, _ => 0f }; break;
            case TalkKind.GetMoving:
                e.morale = how switch { TalkReaction.Fine => -1f, TalkReaction.Sulk => -3f, _ => 0f };
                e.pace = how switch { TalkReaction.Glad => 0.08f, TalkReaction.Fine or TalkReaction.Haggle => 0.05f, TalkReaction.Sulk => 0.02f, _ => 0f };
                if (how == TalkReaction.Fine) e.appreciated = 0f;
                break;
        }
        return e;
    }

    // ── after a no ────────────────────────────────────────────────────────────────────────────────────────

    public static TalkWay OwnWay(Leadership l) =>
        SupervisorRules.Has(l, LeadPair.Temper, false) ? TalkWay.Insist
        : SupervisorRules.Has(l, LeadPair.Backbone, false) ? TalkWay.Drop
        : SupervisorRules.Has(l, LeadPair.Temper, true) || SupervisorRules.Has(l, LeadPair.Teaching, true) || SupervisorRules.Has(l, LeadPair.Example, true) ? TalkWay.TalkDown
        : TalkWay.Insist;

    public static float TalkDownChance(Leadership l, float respect, bool blewUp) =>
        Mathf.Clamp(0.35f + respect * 0.005f + Side(l, LeadPair.Temper, 0.10f, 0f) + Side(l, LeadPair.Teaching, 0.10f, 0f) - (blewUp ? 0.20f : 0f), 0.05f, 0.95f);

    /// <summary>The chance somebody who said no to overtime gives in when it is not a question any more. Otherwise they walk out.</summary>
    public static float CaveChance(float respect, float fear, bool blewUp) => Mathf.Clamp(0.20f + fear * 0.005f + respect * 0.003f - (blewUp ? 0.25f : 0f), 0.05f, 0.95f);

    /// <summary>The boss paying, dropping it or backing the supervisor. Overtime morale comes on top.</summary>
    public static TalkEffect After(TalkKind kind, StepIn how)
    {
        var e = how switch
        {
            StepIn.Sweeten => new TalkEffect { respect = -2f, fear = -3f, appreciated = 6f },
            StepIn.Drop => new TalkEffect { respect = -3f, fear = -5f, appreciated = 3f },
            _ => new TalkEffect { respect = -4f, fear = 8f, appreciated = -6f },
        };
        if (kind == TalkKind.SendHome) e.morale = how == StepIn.Sweeten ? 4f : how == StepIn.Insist ? -6f : 0f;
        else if (IsVisit(kind)) e.morale = how == StepIn.Sweeten ? 1f : how == StepIn.Insist ? -5f : -1f;
        if (kind == TalkKind.GetMoving) e.pace = how == StepIn.Sweeten ? 0.03f : how == StepIn.Insist ? 0.04f : 0f;
        return e;
    }

    /// <summary>The supervisor talked them round without help.</summary>
    public static TalkEffect TalkedRound(TalkKind kind) => new TalkEffect { respect = 4f, fear = -3f, appreciated = 2f, pace = kind == TalkKind.GetMoving ? 0.04f : 0f };

    /// <summary>What sweetening costs: a bonus of an hour's wage per hour of overtime ($50 at least), or the rest of the shift paid. Coffee is free.</summary>
    public static int SweetenCost(TalkKind kind, float wage, int hours, float hoursLeft) =>
        kind == TalkKind.Overtime ? Mathf.Max(50, Mathf.RoundToInt(wage * hours / 5f) * 5) : kind == TalkKind.SendHome ? Mathf.Max(20, Mathf.RoundToInt(wage * Mathf.Clamp(hoursLeft, 0f, 12f) / 5f) * 5) : 0;
}
