using System.Collections.Generic;

/// <summary>Everything people say when there is trouble with a supervisor (step 4). {0} = the supervisor, {1} = somebody else.</summary>
public static class TroubleLines
{
    public static readonly string[] Jealous =
    {
        "Oh sure, {1} breathes and gets a medal.", "Must be nice being {1}. Must be real nice.", "I should've been born {1}.", "{0} and {1}, sitting in a tree...", "What does {1} have that I don't? Don't answer that.",
        "I moved forty pallets. {1} moved an eyebrow.", "Get a room, you two. A break room.",
    };

    /// <summary>The complaint itself, by the weakness it is about.</summary>
    public static readonly Dictionary<LeadPair, string[]> Complaint = new()
    {
        [LeadPair.Teaching] = new[] { "{0} explained a box to me. A box. For ten minutes.", "{0} corrects how I walk. I've been walking for years.", "According to {0}, I hold a scanner wrong. It has ONE button." },
        [LeadPair.Fairness] = new[] { "Some people can nap on a pallet. I sneeze and it's a meeting.", "{0} has favorites. I am not one. I checked.", "The rules change depending on who {0} had lunch with." },
        [LeadPair.Temper] = new[] { "{0} yelled at me so loud my phone called an ambulance.", "I got screamed at in front of everybody. The forklift felt bad for me.", "{0} spits when shouting. I'd like goggles. Or a new boss." },
        [LeadPair.Backbone] = new[] { "{0} lets everybody do whatever. Guess who does the rest. Me.", "I asked {0} for a decision on Monday. We're both still waiting.", "Nobody listens to {0}. The rats listen more." },
        [LeadPair.Attention] = new[] { "{0} walked into a rack. Texting. Then blamed the rack.", "I waved for help. {0} liked it. With a thumb. On the phone.", "I know every ringtone {0} owns. I want them to stop." },
        [LeadPair.Example] = new[] { "{0} points at boxes. With a pen. That's the whole job, apparently.", "I've never seen {0} lift anything heavier than a clipboard.", "{0} said 'we' have a lot to do. Then left." },
    };
    public static readonly string[] ComplaintOther =
    {
        "{0} and I are not a match. Put that in the file.", "Every day with {0} costs me a year. I'm about ninety now.", "I'd like to report {0} for being {0}.",
    };
    public static readonly string[] Complaining =
    {
        "That's it. I'm writing this down. With a PEN.", "The boss is going to hear about {0}.", "One complaint about {0}, coming up. Extra spicy.",
    };

    // ── what the supervisor says when the player had a word ───────────────────────────────────────────────
    public static readonly Dictionary<BossAnswer, string[]> Answered = new()
    {
        [BossAnswer.Talk] = new[] { "Okay. I heard you. I'll work on it.", "Nobody ever told me that. Huh.", "Fine. New me. Starting... now-ish." },
        [BossAnswer.Course] = new[] { "A leadership course? Do they have snacks?", "I'm going to come back with a binder, aren't I.", "Trust falls. Great. My back." },
        [BossAnswer.Warn] = new[] { "Three days of smiling. I can do that. It'll hurt.", "Understood. Best behavior. Watch me.", "I got it, I got it. No more of... that." },
        [BossAnswer.Back] = new[] { "Finally, somebody who gets it!", "You heard the big boss! I'm doing GREAT!", "Vindicated!" },
        [BossAnswer.Thank] = new[] { "Did I just get a thank you? In a warehouse?", "I'm not crying. It's dust. Big dust.", "Just doing my job. Keep talking, though." },
    };
    public static readonly string[] Grown = { "I'm a changed boss. Ask anybody. Ask nicely.", "Turns out that was me the whole time. Huh.", "I feel lighter. And less hated." };

    // ── pranks ────────────────────────────────────────────────────────────────────────────────────────────
    public static readonly string[] Signs =
    {
        "KICK ME", "HONK IF I'M\nWRONG", "I PEAKED IN\nHIGH SCHOOL", "FRAGILE\nEGO", "THIS SIDE\nDOWN", "OUT OF\nORDER", "FREE TO A\nGOOD HOME", "WIDE LOAD", "ASK ME ABOUT\nMY CLIPBOARD", "BEST BEFORE:\n1987", "MY MOM STILL\nPACKS MY LUNCH",
    };
    public static readonly string[] Sneaking = { "Shhh...", "Tape. Paper. Destiny.", "Nobody saw me. NOBODY." };
    public static readonly string[] SeesSign =
    {
        "Don't. Say. Anything.", "Pfff-- hi, {0}! Nice day, {0}!", "I'm telling my grandkids about this.", "Nobody tell {0}. Ever.", "Ha! Somebody deserves a raise.", "I can't breathe. Look at {0}'s back.",
    };
    public static readonly string[] CushionLaugh = { "Was that YOU, {0}?!", "Somebody open a dock door!", "Bless you, {0}!", "Bring a mop! And a priest!" };
    public static readonly string[] CushionBoss = { "THAT WAS NOT ME!", "It was the floor! The FLOOR!", "Very funny. VERY funny. Who was it?!" };
    public static readonly string[] FindsSign = { "What's everybody laugh-- oh. OH. Who did this?!", "How long has this been there?! HOW LONG?", "Ha. Ha. Ha. I'm checking everyone for tape." };
    public static readonly string[] Caught = { "FREEZE! Drop the tape!", "Is that a sign? For ME? You shouldn't have. Really.", "I have a mirror on my clipboard, genius." };
    public static readonly string[] CaughtOut = { "I was... dusting you.", "It's a compliment! In some countries!", "My hand slipped. With tape on it." };

    // ── quitting over a boss, turning around ──────────────────────────────────────────────────────────────
    public static readonly string[] HadIt = { "It's {0} or me. And I've got a resume.", "I'm done with {0}. DONE. With a capital everything.", "Next job, I'm interviewing the boss." };
    public static readonly string[] TurnedAround = { "{0} believed in me. Nobody's done that since my dog.", "I used to be a real pain, huh? Thanks, {0}.", "I ironed my vest today. IRONED it. That's on {0}." };

    // ── fights ────────────────────────────────────────────────────────────────────────────────────────────
    public static readonly string[] BreakUpCalm = { "Hey. HEY. Hands down. Both of you. Breathe.", "That's enough. Nobody bleeds on my floor.", "Walk. You that way. You the other way. Now." };
    public static readonly string[] BreakUpHot = { "KNOCK IT OFF BEFORE I JOIN IN!", "SAVE IT FOR THE PARKING LOT! NO! NOT THE PARKING LOT!", "I'LL KNOCK YOUR HARD HATS TOGETHER!" };
    public static readonly string[] BreakUpWeak = { "Um. Guys? Could we maybe... not?", "I feel like we're all a little upset.", "Please? Pretty please?" };
    public static readonly string[] CatchesOne = { "OW! MY FACE! THAT'S MY WORK FACE!", "Who swung?! WHO SWUNG?!", "I saw stars. One had a write-up on it." };
}
