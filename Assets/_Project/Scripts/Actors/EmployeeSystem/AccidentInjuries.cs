using System.Collections.Generic;

/// <summary>What has to be true around someone for an injury to make sense.</summary>
[System.Flags]
public enum InjuryNeed { Any = 0, OnMachine = 1, NearRack = 2, NearDriver = 4, Food = 8 }

/// <summary>One way to get hurt: the injury and the thing that caused it always belong together (Mr Savage, 2026-12-22:
/// "not stretching should not result in a cut").</summary>
public readonly struct Injury
{
    public readonly AccidentSeverity sev;
    public readonly InjuryNeed need;
    public readonly string what, how;
    public Injury(AccidentSeverity sev, InjuryNeed need, string what, string how) { this.sev = sev; this.need = need; this.what = what; this.how = how; }
}

/// <summary>
/// The list of injuries. To add one, add a line: size, what must be around them, the injury, what happened.
/// In the text {own} = the machine they drive, {driver} = the coworker who hit them, {machine} = that coworker's machine.
/// Every size needs at least one <see cref="InjuryNeed.Any"/> line, so there is always something that fits (tested).
/// </summary>
public static class AccidentInjuries
{
    private const AccidentSeverity Small = AccidentSeverity.Minor, Medium = AccidentSeverity.Moderate, Serious = AccidentSeverity.Serious,
        Limb = AccidentSeverity.LostLimb, Death = AccidentSeverity.Fatal;
    private const InjuryNeed Any = InjuryNeed.Any, Own = InjuryNeed.OnMachine, Rack = InjuryNeed.NearRack, Hit = InjuryNeed.NearDriver, Food = InjuryNeed.Food;

    public static readonly Injury[] All =
    {
        new(Small, Any,  "Stiff back", "did not stretch before lifting"),
        new(Small, Any,  "Bruised knee", "slipped on a wet spot on the floor"),
        new(Small, Any,  "Scraped elbow", "tripped over a loose shoelace"),
        new(Small, Any,  "Cut finger", "the box cutter slipped"),
        new(Small, Rack, "Bumped head", "stood up under a rack beam"),
        new(Small, Rack, "Scratched arm", "brushed the sharp edge of a rack"),
        new(Small, Own,  "Banged shin", "missed the step getting off the {own}"),
        new(Small, Hit,  "Bruised hip", "bumped by {driver}'s {machine}"),
        new(Small, Food, "Upset stomach", "too many free donuts in the break room"),

        new(Medium, Any,  "Sprained ankle", "did not stretch before the job"),
        new(Medium, Any,  "Twisted knee", "did not stretch before the job"),
        new(Medium, Any,  "Strained back", "did not stretch before lifting"),
        new(Medium, Any,  "Sprained wrist", "slipped on a wet spot and landed on it"),
        new(Medium, Rack, "Concussion", "hit their head on a rack beam"),
        new(Medium, Rack, "Cut forehead", "walked into a rack beam"),
        new(Medium, Rack, "Cut scalp", "stood up under a rack beam"),
        new(Medium, Rack, "Deep cut on the arm", "caught it on the sharp edge of a rack"),
        new(Medium, Own,  "Whiplash", "braked the {own} too hard"),
        new(Medium, Hit,  "Bruised ribs", "pinned for a moment by {driver}'s {machine}"),
        new(Medium, Food, "Food poisoning", "bad free pizza in the break room"),
        new(Medium, Food, "Food poisoning", "old free donuts in the break room"),

        new(Serious, Any,  "Broken arm", "slipped on a wet spot and landed on it"),
        new(Serious, Any,  "Torn back muscle", "did not stretch before a heavy lift"),
        new(Serious, Rack, "Broken collarbone", "a case fell off the rack onto them"),
        new(Serious, Own,  "Broken arm", "fell off the {own}"),
        new(Serious, Hit,  "Broken leg", "hit by {driver}'s {machine}"),
        new(Serious, Hit,  "Crushed foot", "run over by {driver}'s {machine}"),

        new(Limb, Any,  "Lost a hand", "it was caught between two full pallets"),
        new(Limb, Rack, "Lost an arm", "a full pallet fell off the rack onto it"),
        new(Limb, Own,  "Lost a hand", "it was caught in the {own}"),
        new(Limb, Hit,  "Lost a foot", "run over by {driver}'s {machine}"),

        new(Death, Any,  "Heart attack", "collapsed after working too hard"),
        new(Death, Rack, "Crushed", "a full pallet fell off the rack onto them"),
        new(Death, Own,  "Crushed", "the {own} tipped over"),
        new(Death, Hit,  "Run over", "hit by {driver}'s {machine}"),
    };

    /// <summary>An injury of this size that fits what is around them. Something special to the spot is twice as likely as a general one.
    /// Food never mixes with the rest: it has its own roll.</summary>
    public static Injury Pick(AccidentSeverity sev, InjuryNeed around, float roll01)
    {
        bool food = (around & InjuryNeed.Food) != 0;
        var fits = new List<Injury>();
        foreach (var i in All)
        {
            if (i.sev != sev || (i.need == InjuryNeed.Food) != food) continue;
            if (food || i.need == InjuryNeed.Any) fits.Add(i);
            else if ((around & i.need) != 0) { fits.Add(i); fits.Add(i); }
        }
        if (fits.Count == 0) return Pick(sev, InjuryNeed.Any, roll01);   // (no food injury this bad)
        int n = (int)(roll01 * fits.Count);
        return fits[n < 0 ? 0 : n >= fits.Count ? fits.Count - 1 : n];
    }

    public static string Fill(string how, string own, string driver, string machine)
    {
        string s = how.Replace("{own}", own ?? "machine").Replace("{driver}", driver ?? "a coworker").Replace("{machine}", machine ?? "machine");
        return char.ToUpperInvariant(s[0]) + s.Substring(1);
    }
}
