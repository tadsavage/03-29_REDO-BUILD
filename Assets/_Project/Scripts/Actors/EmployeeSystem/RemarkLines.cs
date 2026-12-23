using System.Collections.Generic;

/// <summary>What kind of thing someone has to say.</summary>
public enum RemarkTone { Down, Fine, Up, Sulking, Leaving, Donuts, Pizza, UnderpaidPizza, FamilyDay, SameAgain }

public sealed class RemarkLine
{
    public RemarkTone Tone;
    public Feeling? About;        // null = whatever they feel
    public EmployeeRole? Job;     // null = anybody
    public string Text;
}

/// <summary>
/// Everything the crew says out loud (2026-12-23). A Down line belongs to the feeling that bothers them most and an Up line to the one that
/// pleases them most, so a joke is also a hint. New line = one line here. Keep them under about 100 letters, and never state a fact the
/// game cannot back up ("someone got hurt", "we have no break room").
/// </summary>
public static class RemarkLines
{
    public static readonly List<RemarkLine> All = new();

    private static void Add(RemarkTone tone, Feeling? about, params string[] lines) { foreach (var l in lines) All.Add(new RemarkLine { Tone = tone, About = about, Text = l }); }
    private static void Job(RemarkTone tone, EmployeeRole job, params string[] lines) { foreach (var l in lines) All.Add(new RemarkLine { Tone = tone, Job = job, Text = l }); }

    static RemarkLines()
    {
        // ── unhappy ──
        Add(RemarkTone.Down, null,
            "I'd call in sick, but I'm saving that for when I'm happy.",
            "I'm not saying it's slow, but my lunch has seniority.",
            "The forklift gets serviced more than I do.",
            "Living the dream. Not mine, but somebody's.",
            "I came in with a good attitude. It's in my locker.",
            "My horoscope said 'run'. I should have listened.",
            "Two more coffees and I can pretend to care again.");
        Add(RemarkTone.Down, Feeling.Appreciated,
            "Doing good work here is like wetting your pants in dark jeans. Warm feeling, nobody notices.",
            "Employee of the month is still the vending machine.",
            "I said good morning to the boss. The boss said 'who?'",
            "I got a pat on the back once. There was a sign stuck to it.",
            "They said we're a family. That explains the ignoring.",
            "If I vanished, they'd notice around inventory time.",
            "My best work is seen by pallets. They never clap either.",
            "A thank you costs nothing. Apparently we can't afford it.");
        Add(RemarkTone.Down, Feeling.Paid,
            "My paycheck and I have something in common. We're both gone by Friday.",
            "I showed my wallet my pay stub. It asked if I was okay.",
            "They pay me peanuts, and I've seen what we charge for peanuts.",
            "I move more money in one pallet than I make in a month.",
            "My piggy bank filed a missing persons report.",
            "I asked for more and they gave me more pallets.",
            "My landlord doesn't accept experience.");
        Add(RemarkTone.Down, Feeling.Schedule,
            "My dog barks at me now. We've never been introduced.",
            "I have a social life. It's on the schedule for spring.",
            "I saw the sun once. Overrated, I'm told.",
            "My bed sent a postcard. It misses me.",
            "My plants think I moved out.",
            "I set my alarm for 'why'.",
            "What day is it? No, don't tell me.");
        Add(RemarkTone.Down, Feeling.Safe,
            "I've had better breaks in my leg.",
            "The first aid kit knows my name.",
            "I wear the hard hat to bed now. Just in case.",
            "If something creaks, I leave. That's my whole safety plan.",
            "I told my insurance where I work. They hung up.",
            "Every rack here is one sneeze away from the news.",
            "I look both ways before I cross the break room.");
        Add(RemarkTone.Down, Feeling.Fun,
            "I've seen funerals with better energy.",
            "The highlight of my day was finding a different pen.",
            "Even the shrink wrap has more bounce than me.",
            "I counted ceiling lights. Twice. For fun.",
            "This place has the charm of a wet box.",
            "I named a pallet today. That's where I'm at.",
            "They said it would never be boring. They also said 'parking available'.");
        Job(RemarkTone.Down, EmployeeRole.OrderSelector,
            "I walked eleven miles today for soup. SOUP.",
            "My knees file a complaint at every bottom shelf.",
            "One case here, one case there. Did nobody think of just moving closer?");
        Job(RemarkTone.Down, EmployeeRole.ReachTruckOperator,
            "From up here I can see everything. Mostly people not working.",
            "Up, down, up, down. It's an elevator with worse music.",
            "I put it up. They want it down. We do this forever.");
        Job(RemarkTone.Down, EmployeeRole.Receiver,
            "I count the boxes. The boxes are fine. I am not.",
            "Whoever stacked this truck did it with their feet.",
            "I signed for forty pallets. Nobody signed up for me.");
        Job(RemarkTone.Down, EmployeeRole.DockStockerOperator,
            "Load it, they said. It'll fit, they said.",
            "I play the world's heaviest puzzle and nobody hands out a prize.",
            "The trailer goes places. I go back for another pallet.");

        // ── neither here nor there ──
        Add(RemarkTone.Fine, null,
            "It's not the best job. It's not the worst job. It's a job, all right.",
            "On a scale of one to ten, I'm at work.",
            "I've been here so long the tape gun answers to me.",
            "Fun fact: a pallet has no feelings. I've checked.",
            "If anyone asks, I'm on it. Whatever it is.",
            "Lift with your knees, they say. My knees say no.",
            "I dropped nothing today. The day is young.",
            "Somewhere in here is my good pen.",
            "I speak three languages: English, sarcasm and forklift.",
            "Is it lunch? It feels like lunch.",
            "My step counter just asked for a day off.",
            "Every box says 'this side up'. Nobody ever tells me that.");

        // ── happy ──
        Add(RemarkTone.Up, null,
            "I smiled at work today. HR is looking into it.",
            "Best job I ever had. I sold fireworks out of a hearse, so.",
            "I'd work here for free. Please don't tell payroll.",
            "I hummed all morning. Three people asked if I was a machine.",
            "Somebody pinch me. Not with the forklift.",
            "I told my family I love it here. They want me tested.");
        Add(RemarkTone.Up, Feeling.Appreciated,
            "The boss knows my name! And used it nicely!",
            "I got thanked today. I'm having it framed.",
            "I feel valued. Is there a cream for that?",
            "They treat me so well I checked for hidden cameras.");
        Add(RemarkTone.Up, Feeling.Paid,
            "Payday came and I still had money left. Is that legal?",
            "I bought the good cheese. The GOOD cheese.",
            "My bank called to ask if everything was all right. It is.",
            "With this wage I might even fix the car door. Both doors!");
        Add(RemarkTone.Up, Feeling.Schedule,
            "I saw my family this week. They're taller now.",
            "I sleep. At night. Like a rich person.",
            "I have plans this weekend. PLANS!",
            "Home for dinner again. The cat is suspicious.");
        Add(RemarkTone.Up, Feeling.Safe,
            "Still got all ten fingers. Counted twice.",
            "Quiet day. The first aid kit has dust on it.",
            "I haven't said 'ow' in days.",
            "Safest place I ever worked. My last job had a bear.");
        Add(RemarkTone.Up, Feeling.Fun,
            "New pallet jack smell. You can't buy that.",
            "I'd do this on my day off. Don't write that down.",
            "This crew is a circus, and I love the circus.",
            "I laughed so hard I had to put the pallet down.");
        Job(RemarkTone.Up, EmployeeRole.OrderSelector, "Fastest hands in aisle one. Nobody asked, but still.", "I can find the soup with my eyes closed. I don't. But I can.");
        Job(RemarkTone.Up, EmployeeRole.ReachTruckOperator, "Top shelf, first try. Did anyone see that? Anyone?", "They pay me to drive. As a kid I had to pay the fair.");
        Job(RemarkTone.Up, EmployeeRole.Receiver, "Every truck is like a birthday, but with paperwork.", "Count matched on the first go. I need to sit down.");
        Job(RemarkTone.Up, EmployeeRole.DockStockerOperator, "That trailer is packed so tight it squeaks. Beautiful.", "Backed in, dead straight. I should sell tickets.");

        // ── in the middle of something ──
        Add(RemarkTone.Sulking, null,
            "No no, I'm fine. This is my normal speed now.",
            "You get what you pay for. Watch closely.",
            "I'm working at the speed of my wage.",
            "Sorry, I left my hurry in the boss's office.");
        Add(RemarkTone.Leaving, null,
            "Is 'survived this place' one skill or two?",
            "Does anyone know another word for 'forklift'? It's for a friend. A resume friend.",
            "I'm not looking. I'm just holding the job ads and reading them.",
            "What's our fax number? Asking for my future.",
            "I shaved ten minutes off lunch for a phone interview. Efficiency!");

        // ── treats ──
        Add(RemarkTone.Donuts, null,
            "Donuts! I take back most of what I said.",
            "I had one. Fine, four.",
            "There's a hole in this one and I forgive it.",
            "Free coffee tastes like respect.",
            "Who took the jelly one? I have the forklift keys.");
        Add(RemarkTone.Pizza, null,
            "Pizza! Everybody act natural.",
            "I heard 'pizza' and my knees stopped hurting.",
            "Whoever ordered pineapple, we need to talk.",
            "I call the corner piece. It's round? I still call it.",
            "This is the best meeting I've ever been to.");
        Add(RemarkTone.UnderpaidPizza, null,
            "Thanks for the pizza. I'll pay rent in pepperoni.",
            "Can I get my slice as a direct deposit?",
            "Nice pizza. My electric company prefers cash.",
            "I'm taking two home. That's called dinner. And Thursday.");
        Add(RemarkTone.FamilyDay, null,
            "My kids think I drive the big one. Nobody correct them.",
            "My mom met the boss. She has notes.",
            "The bouncy castle holds more than you'd think.",
            "I won a goldfish. He starts Monday.",
            "My family finally believes I have a job.");
        Add(RemarkTone.SameAgain, null,
            "Again? Are we being fattened up for something?",
            "Not to sound ungrateful, but I dream in frosting now.",
            "Is something wrong? This much kindness means layoffs.",
            "Oh good. More of it.");

        // ── second batch (2026-12-23): warehouse mouths ──
        Add(RemarkTone.Down, null,
            "I'm one paper cut away from burning this bitch down.",
            "My ass has been dragging so long it needs its own steel toes.",
            "If one more person says 'happy Monday' I'm catching a charge.",
            "I've got two moods: hungry and shut the hell up.",
            "Whoever microwaved fish, I hope your chair is always wet.",
            "I'm not lazy. I'm on battery saver.");
        Add(RemarkTone.Down, Feeling.Appreciated,
            "I bust my ass and get a nod. A NOD.",
            "I could work naked and nobody would look up. I'm tempted.",
            "The boss walked past me and thanked the forklift.");
        Add(RemarkTone.Down, Feeling.Paid,
            "At this wage you're renting my body, not my enthusiasm.",
            "I'm so broke I faked a birthday for the free cake.",
            "My paycheck fits in my sock. With my foot in it.");
        Add(RemarkTone.Down, Feeling.Schedule,
            "I've been here so long my balls have a time card.",
            "My love life is on back order.",
            "The only thing I'm sleeping with is my alarm clock.");
        Add(RemarkTone.Down, Feeling.Safe,
            "Every time that rack creaks, I need new underwear.",
            "If I get squashed, delete my browser history.",
            "I clench from clock-in to clock-out.");
        Add(RemarkTone.Down, Feeling.Fun,
            "I've had more fun at a colonoscopy. They gave me a snack after.",
            "This job is like bad sex. Long, sweaty, and nobody says thanks.",
            "I'm bored shitless. Medically. I should see someone.");
        Job(RemarkTone.Down, EmployeeRole.OrderSelector,
            "Eleven miles a day and my ass is still this size.",
            "I bend over more than a yoga teacher, for worse money.");
        Job(RemarkTone.Down, EmployeeRole.ReachTruckOperator,
            "My butt went numb on Tuesday. I kind of miss it.",
            "I get it up all day long. Pallets. I mean pallets.");
        Job(RemarkTone.Down, EmployeeRole.Receiver,
            "This load was wrapped by a drunk with a grudge.",
            "Something in this trailer smells like regret and feet.");
        Job(RemarkTone.Down, EmployeeRole.DockStockerOperator,
            "It's a tight fit, but I've been told I have a gift.",
            "In and out, all day, and nobody even buys me dinner.");
        Add(RemarkTone.Fine, null,
            "That wasn't me. That was the brakes. ...It was me.",
            "I've peed in worse places than that toilet. Not many.",
            "Pull my finger. No? Suit yourself, professional.",
            "I'm wearing yesterday's pants and tomorrow's attitude.",
            "Don't use the second stall. Don't ask. Just don't.",
            "I had gas station sushi. If I run, clear a path.",
            "I've been scratching the same spot since lunch. We're close now.",
            "My back went out more than I did this year.",
            "Nobody talk to me until the coffee hits the other end.",
            "I've seen things in that break room fridge. One of them waved.");
        Add(RemarkTone.Up, null,
            "Damn, I look good in this vest.",
            "I'm on fire today. Not literally. This time.",
            "I'd kiss somebody right now. Calm down, I said I'd. I won't.");
        Add(RemarkTone.Up, Feeling.Appreciated,
            "The boss said I kick ass. I'm telling my mother.");
        Add(RemarkTone.Up, Feeling.Paid,
            "Drinks on me! One drink. A small one. We share.");
        Add(RemarkTone.Up, Feeling.Schedule,
            "I got laid AND eight hours of sleep. In one weekend!");
        Add(RemarkTone.Up, Feeling.Safe,
            "Not one near miss today. My underwear and I thank you all.");
        Add(RemarkTone.Up, Feeling.Fun,
            "You bunch of idiots are the best part of my day.");
        Add(RemarkTone.Sulking, null,
            "I'd hurry, but my ass is on strike.",
            "You'll get my full effort when I get my full money.",
            "I'm not slow. I'm being petty, and I'm good at it.");
        Add(RemarkTone.Leaving, null,
            "My 'I quit' speech has three swear words and a dance.",
            "I've already picked which desk I'm farting on when I go.",
            "Two more weeks of this shit, tops.");
    }

    /// <summary>One line that fits, not said lately if there is any choice. Lines about their own gripe or job come up more often.
    /// rolls are 0..1.</summary>
    public static string Pick(RemarkTone tone, Feeling about, EmployeeRole job, ICollection<string> recent, float roll)
    {
        string got = Pick(tone, about, job, recent, roll, false);
        return got ?? Pick(tone, about, job, recent, roll, true);
    }

    private static string Pick(RemarkTone tone, Feeling about, EmployeeRole job, ICollection<string> recent, float roll, bool allowRecent)
    {
        float total = 0f;
        foreach (var l in All) total += Weight(l, tone, about, job, recent, allowRecent);
        if (total <= 0f) return null;
        float at = roll * total;
        string last = null;
        foreach (var l in All)
        {
            float w = Weight(l, tone, about, job, recent, allowRecent);
            if (w <= 0f) continue;
            last = l.Text;
            if ((at -= w) < 0f) return last;
        }
        return last;
    }

    private static float Weight(RemarkLine l, RemarkTone tone, Feeling about, EmployeeRole job, ICollection<string> recent, bool allowRecent)
    {
        if (l.Tone != tone || (l.About.HasValue && l.About.Value != about) || (l.Job.HasValue && l.Job.Value != job)) return 0f;
        if (!allowRecent && recent != null && recent.Contains(l.Text)) return 0f;
        return l.About.HasValue || l.Job.HasValue ? 2f : 1f;
    }

    /// <summary>What mood they talk in. stage = <see cref="JobTalk.stage"/>.</summary>
    public static RemarkTone ToneFor(float morale, int stage, bool sulking) =>
        stage >= 2 ? RemarkTone.Leaving : sulking ? RemarkTone.Sulking : stage == 1 || morale < 45f ? RemarkTone.Down : morale >= 65f ? RemarkTone.Up : RemarkTone.Fine;
}
