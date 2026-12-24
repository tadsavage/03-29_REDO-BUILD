using System.Collections.Generic;

/// <summary>
/// What an applicant says about themself on the Hiring Board (Mr Savage, 2026-12-16: give the board some life). One line from their
/// strength (the pitch), one from their weakness (the slip that gives them away). Picked by the trait word, so a card always reads the
/// same; an unknown word falls back to a generic line. Add a line here when a trait is added to strengths.json / weaknesses.json.
/// </summary>
public static class ApplicantPitch
{
    static readonly Dictionary<string, string> Pitch = new Dictionary<string, string>(System.StringComparer.OrdinalIgnoreCase)
    {
        { "Quick Learner",      "Show me once. Maybe twice." },
        { "Hard Worker",        "I don't do breaks. Okay, I do one break." },
        { "Reliable",           "Haven't missed a shift since 2009." },
        { "Team Player",        "I'll cover your shift. And your lunch." },
        { "Detail Oriented",    "I count the shrink wrap layers." },
        { "Forklift Certified", "Licensed, laminated, and a little proud of it." },
        { "Punctual",           "On time is late. Early is on time." },
        { "Strong Back",        "Stack it high, I'll lift it." },
        { "Stays Calm",         "Truck on fire? Fine. Let's load it." },
        { "Organized",          "My sock drawer has a pick path." },
        { "Safety First",       "I wear a hard hat in the shower." },
        { "Fast Picker",        "I pick faster than you can say 'pallet'." },
        { "Good Memory",        "I know every slot in this building by heart." },
        { "Problem Solver",     "Jammed dock door? Give me a wrench." },
        { "Early Bird",         "I'll unlock the place if you let me." },
        { "Tidy",               "I sweep the aisles for fun." },
        { "Motivated",          "Put me in, coach!" },
        { "Heavy Lifter",       "Pallet jack? I am the pallet jack." },
        { "Sharp Eye",          "I'll spot a damaged case from the parking lot." },
        { "Steady Hands",       "I could thread a needle with a reach truck." },
    };

    static readonly Dictionary<string, string> Slip = new Dictionary<string, string>(System.StringComparer.OrdinalIgnoreCase)
    {
        { "Perfectionist",   "I will re-wrap your pallet." },
        { "Slightly Clumsy", "Whoever put that rack there, it moved." },
        { "Forgetful",       "Wait, what was the job again?" },
        { "Impatient",       "Is this interview almost done?" },
        { "Stubborn",        "My way is the right way." },
        { "Talkative",       "So anyway, my cousin's dog..." },
        { "Easily Bored",    "Do you have anything more exciting?" },
        { "Slow Starter",    "Coffee first. Then we talk." },
        { "Disorganized",    "My résumé is in here somewhere." },
        { "Overconfident",   "I could run this place, honestly." },
        { "Daydreamer",      "Sorry, I was thinking about boats." },
        { "Hates Mornings",  "Night shift, right? Please?" },
        { "Cuts Corners",    "Close enough is good enough." },
        { "Short Temper",    "Don't touch my pallet jack." },
        { "Gossips",         "Did you hear about the night crew?" },
        { "Always Late",     "Traffic. Every single day." },
        { "Snack Thief",     "Is that donut spoken for?" },
        { "Loud",            "WHAT? SORRY, I'M EXCITED!" },
        { "Distracted",      "Ooh, is that a forklift?" },
        { "Stubborn Mule",   "I don't do 'new procedures'." },
    };

    /// <summary>Supervisors sell their leadership instead (2026-12-24).</summary>
    public static string LeadLine(LeadPair p, bool good) => p switch
    {
        LeadPair.Teaching => good ? "Give me your worst picker and two weeks." : "I'll explain the interview to you.",
        LeadPair.Fairness => good ? "Same rules for everyone. Even my cousin." : "My cousin needs a job too, by the way.",
        LeadPair.Temper => good ? "Last yelled in 1998. It was a goal." : "I'M A VERY CALM PERSON!",
        LeadPair.Backbone => good ? "Your dock is a mess. I can fix it." : "I'm great! If that's okay with you.",
        LeadPair.Attention => good ? "Your left shoe's untied. So is your plan." : "Sorry, one sec, gotta take this.",
        _ => good ? "I'll be the one carrying the heavy end." : "I bring my own clipboard.",
    };

    public static string For(HiringCandidate c)
    {
        if (c == null) return "";
        var lead = SupervisorService.TraitsOf(c.record);
        if (lead != null && lead.traits.Count == 2) return $"“{LeadLine(lead.traits[0].pair, lead.traits[0].good)} ... {LeadLine(lead.traits[1].pair, lead.traits[1].good)}”";
        string a = c.strength != null && Pitch.TryGetValue(c.strength, out var p) ? p : "I'm ready to work.";
        string b = c.weakness != null && Slip.TryGetValue(c.weakness, out var s) ? s : "";
        return string.IsNullOrEmpty(b) ? $"“{a}”" : $"“{a} ... {b}”";
    }
}
