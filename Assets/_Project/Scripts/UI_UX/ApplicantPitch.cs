using System.Collections.Generic;

/// <summary>
/// What an applicant says about themself on the Hiring Board (Mr Savage, 2026-12-16: give the board some life). One line from a good trait (the pitch), one from a bad
/// one (the slip that gives them away), so a card always reads the same. A new trait pair needs its two lines here.
/// </summary>
public static class ApplicantPitch
{
    static readonly Dictionary<TraitPair, (string good, string bad)> Lines = new()
    {
        [TraitPair.Overtime] = ("Sleep is a hobby. I'm between hobbies.", "Five o'clock means five o'clock."),
        [TraitPair.Habit] = ("Tuesday, 3 AM, sideways. I'm there.", "I eat the same lunch at the same minute."),
        [TraitPair.Outlook] = ("Rainy day? Free truck wash!", "It's Monday. It's always Monday."),
        [TraitPair.Stamina] = ("I don't do breaks. Okay, I do one break.", "Is there a chair in this job?"),
        [TraitPair.Skin] = ("My ex was a drill sergeant.", "Why did you say hello like that?"),
        [TraitPair.Hours] = ("Slow day? I'll take my couch, thanks.", "My landlord says hi. Every day."),
        [TraitPair.Learning] = ("Show me once. Maybe twice.", "Wait, what was the job again?"),
        [TraitPair.Clock] = ("On time is late. Early is on time.", "Traffic. Every single day."),
        [TraitPair.Safety] = ("I wear a hard hat in the shower.", "Close enough is good enough."),
        [TraitPair.Care] = ("I count the shrink wrap layers.", "Whoever put that rack there, it moved."),
        [TraitPair.Pay] = ("The work is its own reward.", "About the pay. And the advance."),
        [TraitPair.Cold] = ("I swim in January. On purpose.", "Is it cold in here? It's cold in here."),
        [TraitPair.Stomach] = ("I ate gas station sushi. Twice.", "What's that smell? Is that me?"),
        [TraitPair.Fists] = ("Let's all take a breath and a donut.", "Don't touch my pallet jack."),
        [TraitPair.Talk] = ("You have kind eyes. And a fair budget.", "Nice office. Did somebody die in it?"),
        [TraitPair.Snacks] = ("I brought donuts to the interview.", "Is that sandwich spoken for?"),
        [TraitPair.Jokes] = ("A pallet walks into a bar...", "Did you hear about the night crew?"),
        [TraitPair.Tidy] = ("I sweep the aisles for fun.", "Don't look in my car."),
        [TraitPair.Honesty] = ("I returned a shopping cart in the rain.", "Do you count your cases? Just asking."),
        [TraitPair.Rats] = ("I named the ones at my last job.", "There are no rats here. Right? RIGHT?"),
        [TraitPair.Bladder] = ("Haven't been since Tuesday.", "Before we start, where's the restroom?"),
        [TraitPair.Phone] = ("My phone has buttons. Big ones.", "Sorry, one sec, it's a really good video."),
        [TraitPair.Luck] = ("I found $20 on the way in.", "A bird got me on the way in. Twice."),
    };

    /// <summary>What a trait makes them say, null = nothing (the rare ones only come from the wheel).</summary>
    public static string Line(TraitPair p, bool good) => Lines.TryGetValue(p, out var l) ? good ? l.good : l.bad : null;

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
        EmployeeTraits.EnsureTraits(c.record);
        var good = c.record.traits.Find(t => t.good); var bad = c.record.traits.Find(t => !t.good);
        string a = (good != null ? Line(good.pair, true) : null) ?? "I'm ready to work.", b = bad != null ? Line(bad.pair, false) : null;
        return string.IsNullOrEmpty(b) ? $"“{a}”" : a.EndsWith("...") ? $"“{a} {b}”" : $"“{a} ... {b}”";
    }
}
