using System.Text.RegularExpressions;
using GameCore.Labor;
using UnityEngine;

/// <summary>Every word about somebody on the podium. The real ones come out of the person's own history (<see cref="EmployeeCareer.Note"/>): one line in
/// <see cref="Stories"/> per kind of note, a note nobody listed is simply not told. The made-up ones are for fourth and fifth place only and are never saved.</summary>
public static class PodiumLines
{
    private readonly struct Kind
    {
        public readonly Regex note; public readonly string line; public readonly float points;
        public Kind(string note, float points, string line = null) { this.note = new Regex("^" + note, RegexOptions.CultureInvariant); this.points = points; this.line = line; }
    }

    // {1}, {2} = what the note's brackets caught. No line = it only counts.
    private static readonly Kind[] Stories =
    {
        new(@"Put out the fire (.+?) \(", 25f, "{name} put out the fire {1}. The fire department charges $1,200 a visit."),
        new(@"Fought the fire (.+?), ", 12f, "{name} fought the fire {1} instead of running from it."),
        new(@"Broke up a fight between (.+)", 10f, "{name} broke up a fight between {1}."),
        new(@"Caught a punch between (.+)", 8f, "{name} stepped between {1} and caught the punch."),
        new(@"Turned (.+) around$", 8f, "{name} turned {1} around. That does not happen often."),
        new(@"Reached level (\d+)", 5f, "{name} reached level {1}."),
        new(@"Recovered and back to work", 4f, "{name} got hurt, got better and came back. Anyway."),
        new(@"Two clean weeks", 4f, "{name} stayed out of trouble for two whole weeks."),
        new(@"Married (.+?), right here", 3f, "{name} married {1}, right here on the floor."),
        new(@"Officially together with (.+)", 2f, "{name} and {1} are officially a couple."),
        new(@"Took back their notice", 2f, "{name} quit, thought about it and stayed."),
        new(@"Raise: (\S+) to (\S+) an hour", 1f, "{name} got a raise, from {1} to {2} an hour."),
        new(@"Shot ", -60f), new(@"Stole ", -20f), new(@"Did not show up", -15f), new(@"Fist fight", -12f),
        new(@"Injured: ", -6f), new(@"Blew up at", -5f), new(@"Small accident", -4f), new(@"Went home in protest", -3f), new(@"Gave notice", -3f),
    };

    private static bool Find(string note, out Kind kind, out Match m)
    {
        foreach (var k in Stories) { m = k.note.Match(note ?? ""); if (m.Success) { kind = k; return true; } }
        kind = default; m = null; return false;
    }

    public static float Points(string note) => Find(note, out var k, out _) ? k.points : 0f;

    /// <summary>The best true thing that happened to them, or null.</summary>
    public static string Story(PodiumPerson p)
    {
        string best = null; float top = 0f;
        foreach (var n in p.notes)
        {
            if (!Find(n.text, out var k, out var m) || k.line == null || k.points < top) continue;     // a later one of the same worth wins
            top = k.points;
            best = Fill(k.line, p.rec);
            for (int i = 1; i < m.Groups.Count; i++) best = best.Replace("{" + i + "}", m.Groups[i].Value.TrimEnd('.'));
        }
        return best;
    }

    /// <summary>The numbers in a sentence. Always true, also when there are none.</summary>
    public static string Facts(PodiumPerson p)
    {
        string job = p.rec.role.DisplayName(), n = p.rec.employeeName;
        if (p.minutes <= 0) return $"{n} hasn't clocked in yet and is already on the podium.";
        string hours = Hours(p.minutes);
        string s = p.cases > 0 ? $"{n} picked {p.cases:N0} case{(p.cases == 1 ? "" : "s")} in {hours}."
                 : p.pallets > 0 ? $"{n} moved {p.pallets:N0} pallet{(p.pallets == 1 ? "" : "s")} in {hours}."
                 : p.jobs > 0 ? $"{n} finished {p.jobs:N0} job{(p.jobs == 1 ? "" : "s")} in {hours}."
                 : $"{n} put in {hours} as {job}.";
        float pace = PodiumRules.Pace(p);
        if (!GrowthService.ByTheHour(p.rec.role) && pace >= 1.2f) s += $" That is {Mathf.RoundToInt((pace - 1f) * 100f)}% above normal for the job.";
        return s;
    }

    public static string Hours(int minutes)
    {
        if (minutes < 60) return $"{minutes} minute{(minutes == 1 ? "" : "s")}";
        float h = Mathf.Round(minutes / 6f) / 10f;
        return $"{h:0.#} hour{(h == 1f ? "" : "s")}";
    }

    public static string Fill(string line, EmployeeRecord r)
    {
        bool she = r.gender == EmployeeGender.Female;
        return line.Replace("{name}", r.employeeName).Replace("{he}", she ? "she" : "he").Replace("{He}", she ? "She" : "He")
                   .Replace("{his}", she ? "her" : "his").Replace("{His}", she ? "Her" : "His").Replace("{him}", she ? "her" : "him");
    }

    /// <summary>Nobody works here: the rat has the whole place to itself.</summary>
    public static readonly string[] Rat =
    {
        "Nobody works here yet. He got the best seat in the house.",
        "No crew, no winners. He is staying for the popcorn.",
        "Employee of the month, by default.",
    };

    public const int FifthOnly = 49;

    /// <summary>Mr Savage's 50 (2026-12-26), word for word.</summary>
    public static readonly string[] Jokes =
    {
        "{name} got all of {his} pee in the toilet. Witnesses confirm it.",
        "{name} went a whole day sober. The shaking was mistaken for enthusiasm.",
        "{name} still has all ten fingers. That's a department record.",
        "{name} found the missing safety manual. It was holding up the microwave.",
        "{name} worked eight hours without crying in the freezer. Seven and a half, but we rounded.",
        "{name} read the warning label. After. But {he} read it.",
        "{name} only used the emergency eyewash for contact lenses today.",
        "{name} was not mentioned in a single police report.",
        "{name} reported a gas smell. It was {him}. Still, good instincts.",
        "{name} returned a borrowed kidney belt. The kidney is still missing.",
        "{name} has gone 24 hours without being pronounced dead.",
        "{name} lifted with {his} legs. {His} back sent flowers.",
        "{name} stopped the baler in time. Mostly.",
        "{name} clocked in for a dead coworker. That's teamwork.",
        "{name} updated {his} emergency contact to \"don't bother\".",
        "{name} passed the drug test. Nobody has asked whose cup it was.",
        "{name} ate the break room egg salad and lived. The doctors want to write a paper.",
        "{name} put {his} hard hat on the right way round. After eleven years.",
        "{name} heard a scream in aisle 3 and finished {his} sandwich first. Work-life balance.",
        "{name} turned the \"days since last accident\" sign back to zero with {his} good hand.",
        "{name} attended the whole safety meeting. Unconscious, but in the room.",
        "{name} was told to go to hell and asked if it was paid time off.",
        "{name} found a tooth in the shrink wrap machine. Nobody has claimed it. Everybody is checking.",
        "{name} finally got the forklift certificate. We hope to get the wall back soon.",
        "{name} fell asleep on a pallet and was nearly shipped to Tulsa. {He} was disappointed when we caught it.",
        "{name} washed {his} hands. The sink has filed a complaint.",
        "{name} asked about the pension plan. We haven't laughed like that in years.",
        "{name} hugged the vending machine for nine minutes. We let {him} have that.",
        "{name} brought {his} emotional support crowbar and only needed it twice.",
        "{name} was replaced by a cone for three hours. Output went up. We're keeping both.",
        "{name} drank from the mop bucket on a dare. It was the cleanest thing in the building.",
        "{name} donated blood today. Not on purpose.",
        "{name} kept {his} shirt on. All day. Thank you.",
        "{name} wrote a will on a packing slip. Everything goes to the raccoon by the dumpster.",
        "{name} smiled at a customer. The customer is pressing charges.",
        "{name} caught a falling case with {his} face. Zero product damage.",
        "{name} got the ladder back from {his} ex. The ladder looked relieved.",
        "{name} survived the elevator inspection. We don't have an elevator.",
        "{name} only microwaved fish once. The hearing is Tuesday.",
        "{name} wore a harness today. Not for work.",
        "{name} talked a coworker down from the top rack. Then up again. {He} gets bored.",
        "{name} has outlived three supervisors and one plant.",
        "{name} found the source of the smell. We've notified the family.",
        "{name} went to the bathroom and came back the same day.",
        "{name} asked what the big red button does. We'll rebuild.",
        "{name} said \"good morning\" and meant it. HR is looking into it.",
        "{name} made the coffee. Two people can see through time now.",
        "{name} hasn't blinked since the night shift. Terrific focus.",
        "{name} chewed through a pallet strap when the knife broke. The dentist sends {his} thanks.",
        "{name} showed up. Look at who's in fifth and tell me that's nothing.",
    };
}
