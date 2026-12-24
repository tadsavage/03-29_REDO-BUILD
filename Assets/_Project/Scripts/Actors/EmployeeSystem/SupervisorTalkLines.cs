using System.Collections.Generic;
using T = TalkKind;
using R = TalkReaction;
using L = LeadPair;

/// <summary>What gets said when a supervisor walks over (2026-12-24). {0} = the worker, {1} = the supervisor, {2} = hours of overtime. A new line = one string.</summary>
public static class SupervisorTalkLines
{
    // ── the supervisor starts ─────────────────────────────────────────────────────────────────────────────

    public static readonly Dictionary<T, string[]> Openers = new()
    {
        [T.Overtime] = new[] { "{0}! Got plans tonight? Trick question.", "{0}, I need {2} more hours out of you.", "The boss wants {2} more hours. I'm just the messenger. The tall one.", "So, {0}. How do you feel about money?" },
        [T.SendHome] = new[] { "{0}, you're done for today. Go home.", "Boss says go home, {0}.", "{0}. Coat. Car. Couch.", "We're slow. You're off. Go see your dog." },
        [T.CheerUp] = new[] { "{0}! How are we doing? Be honest. Not too honest.", "You look like a wet cardboard box, {0}. Talk to me.", "Hey, {0}. Just checking you still have a pulse.", "The boss sent me to be nice to you. So: hi." },
        [T.Praise] = new[] { "{0}! Good work. Don't let it go to your head.", "I saw that row, {0}. Beautiful. I almost felt something.", "Whoever stacked this is a genius. Oh, it was you, {0}.", "Keep that up, {0}, and I'll learn your last name." },
        [T.Coach] = new[] { "Hold on, {0}. Let me show you something.", "Not quite, {0}. Watch my hands.", "Close, {0}. Close like a door with a foot in it.", "Let's do that one again, {0}. Together this time." },
        [T.Train] = new[] { "{0}, school's in. Bring your hands.", "Half an hour with me, {0}. You'll come out dangerous.", "Put that down, {0}. I'm going to teach you a thing.", "The boss is paying you to learn, {0}. Act surprised." },
        [T.GetMoving] = new[] { "{0}. I've seen glaciers with more hustle.", "Let's pick it up, {0}.", "{0}, are you working or posing for a statue?", "Trucks don't load themselves, {0}. I checked." },
    };

    public static readonly Dictionary<(T, L, bool), string> Style = new()
    {
        [(T.Overtime, L.Teaching, true)] = "{0}, stay {2} hours and I'll show you the good way to stack.",
        [(T.Overtime, L.Teaching, false)] = "Technically it's not extra time, {0}. Time is a flat circle.",
        [(T.Overtime, L.Fairness, true)] = "It's your turn for overtime, {0}. {2} hours. I had mine Tuesday.",
        [(T.Overtime, L.Fairness, false)] = "I'd ask my favorite, but I LIKE my favorite. {2} hours, {0}.",
        [(T.Overtime, L.Temper, true)] = "No pressure, {0}. Could you give us {2} hours?",
        [(T.Overtime, L.Temper, false)] = "{0}! YOU'RE STAYING! {2} HOURS! ISN'T THAT NICE!",
        [(T.Overtime, L.Backbone, true)] = "{2} hours of overtime, {0}. It'll suck. It pays. Yes or no?",
        [(T.Overtime, L.Backbone, false)] = "You probably can't stay {2} hours, right? No? Sorry. Unless?",
        [(T.Overtime, L.Attention, true)] = "You looked at the clock nine times, {0}. Bad news about that.",
        [(T.Overtime, L.Attention, false)] = "Hang on, babe. {0}, {2} hours. Thanks. No, not you, babe.",
        [(T.Overtime, L.Example, true)] = "I'm staying {2} hours, {0}. Stay with me?",
        [(T.Overtime, L.Example, false)] = "I need you {2} more hours. I can't, I have a thing.",

        [(T.SendHome, L.Teaching, true)] = "Lesson one, {0}: a tired back is a stupid back. Go home.",
        [(T.SendHome, L.Teaching, false)] = "Studies show people who aren't here work the least. Go be a study.",
        [(T.SendHome, L.Fairness, true)] = "Slow day, {0}. Somebody goes home, and it's your turn.",
        [(T.SendHome, L.Fairness, false)] = "Somebody has to go, {0}, and I like everyone else.",
        [(T.SendHome, L.Temper, true)] = "You're not in trouble, {0}. Go home and breathe.",
        [(T.SendHome, L.Temper, false)] = "{0}! GO HOME! GO! RELAX! THAT'S AN ORDER!",
        [(T.SendHome, L.Backbone, true)] = "Go home, {0}. We don't need you today. Tomorrow we do.",
        [(T.SendHome, L.Backbone, false)] = "You could maybe go home? If you want? The boss kind of insists?",
        [(T.SendHome, L.Attention, true)] = "You yawned with your whole skeleton, {0}. Home.",
        [(T.SendHome, L.Attention, false)] = "It says here, uh... go home, {0}. Smiley face.",
        [(T.SendHome, L.Example, true)] = "Go home, {0}. I'll finish your row myself.",
        [(T.SendHome, L.Example, false)] = "I've written you down as 'gone', {0}. So go.",

        [(T.CheerUp, L.Teaching, true)] = "You know what you're good at, {0}? Let me tell you.",
        [(T.CheerUp, L.Teaching, false)] = "Smiling uses seventeen muscles, {0}. You should use one.",
        [(T.CheerUp, L.Fairness, true)] = "I tell everybody this, because it's true: we need you, {0}.",
        [(T.CheerUp, L.Fairness, false)] = "You're easily in my top nine, {0}.",
        [(T.CheerUp, L.Temper, true)] = "Rough week, {0}? Take a minute. Boxes can wait.",
        [(T.CheerUp, L.Temper, false)] = "CHEER UP, {0}! I SAID CHEER UP!",
        [(T.CheerUp, L.Backbone, true)] = "You look miserable, {0}. What do you need?",
        [(T.CheerUp, L.Backbone, false)] = "You're doing SO great, {0}. Everyone is. I love everyone.",
        [(T.CheerUp, L.Attention, true)] = "You haven't sung all morning, {0}. You always sing.",
        [(T.CheerUp, L.Attention, false)] = "Look at this cat video, {0}. LOOK at him.",
        [(T.CheerUp, L.Example, true)] = "I've had weeks like yours, {0}. Hand me that end, let's talk.",
        [(T.CheerUp, L.Example, false)] = "On a scale of one to five, {0}, how motivated did I make you?",

        [(T.Praise, L.Teaching, true)] = "That stack is textbook, {0}. I'd frame it, but it's shipping.",
        [(T.Praise, L.Teaching, false)] = "That was correct, {0}. I would know. I'm usually correct.",
        [(T.Praise, L.Fairness, true)] = "I say this to whoever earns it, {0}. Today it's you.",
        [(T.Praise, L.Fairness, false)] = "See, everybody? THIS is why {0} is my favorite.",
        [(T.Praise, L.Temper, true)] = "Quietly great work, {0}. As always.",
        [(T.Praise, L.Temper, false)] = "{0}! THAT WAS GOOD! WHY ARE YOU FLINCHING?",
        [(T.Praise, L.Backbone, true)] = "Good work, {0}. I mean it. I never say it when I don't.",
        [(T.Praise, L.Backbone, false)] = "You're amazing, {0}. Everyone's amazing. The pallet's amazing.",
        [(T.Praise, L.Attention, true)] = "Zero mistakes since breakfast, {0}. I counted. Twice.",
        [(T.Praise, L.Attention, false)] = "Great job on the, uh... the thing, {0}.",
        [(T.Praise, L.Example, true)] = "I couldn't have done that row faster, {0}. And I tried.",
        [(T.Praise, L.Example, false)] = "You've earned a star, {0}. It's on my sheet. You can't see it.",

        [(T.Coach, L.Teaching, true)] = "Easy one to miss, {0}. Look, here's the trick.",
        [(T.Coach, L.Teaching, false)] = "Wrong, {0}. Let me explain why, from the beginning. Of time.",
        [(T.Coach, L.Fairness, true)] = "I'd show anybody this, {0}. Label, count, then move.",
        [(T.Coach, L.Fairness, false)] = "My favorite never does that, {0}. Watch how they do it.",
        [(T.Coach, L.Temper, true)] = "No drama, {0}. Let's just do that one again.",
        [(T.Coach, L.Temper, false)] = "{0}! NO! LIKE THIS! SEE? CALM AND SIMPLE!",
        [(T.Coach, L.Backbone, true)] = "That was wrong, {0}. This is right. Now you know.",
        [(T.Coach, L.Backbone, false)] = "It's sort of not quite wrong, {0}? But maybe like this?",
        [(T.Coach, L.Attention, true)] = "Your left hand let go early, {0}. Here, try again.",
        [(T.Coach, L.Attention, false)] = "Saw something, {0}. Forgot what. Do it better, though.",
        [(T.Coach, L.Example, true)] = "I did that my first week, {0}. Cost me a toe. Look here.",
        [(T.Coach, L.Example, false)] = "Step four of the sheet, {0}. I don't know what it means either.",

        [(T.Train, L.Teaching, true)] = "Got half an hour, {0}? I'll save you ten years.",
        [(T.Train, L.Teaching, false)] = "Class is in session, {0}. No questions. I have the answers.",
        [(T.Train, L.Fairness, true)] = "Everybody gets a turn with me, {0}. Yours is now.",
        [(T.Train, L.Fairness, false)] = "Private lesson, {0}. Don't tell the ones I like less.",
        [(T.Train, L.Temper, true)] = "Let's slow it down and get it right, {0}. No rush.",
        [(T.Train, L.Temper, false)] = "LESSON TIME, {0}! LEARNING IS FUN! HAVE FUN!",
        [(T.Train, L.Backbone, true)] = "You're good, {0}. You could be very good. Come here.",
        [(T.Train, L.Backbone, false)] = "Would you maybe like to learn something, {0}? Only if you want.",
        [(T.Train, L.Attention, true)] = "I've watched you all week, {0}. I have eleven notes.",
        [(T.Train, L.Attention, false)] = "Okay, {0}, there's a video for this. Hang on. It's loading.",
        [(T.Train, L.Example, true)] = "Grab the other end, {0}. We'll learn it by doing it.",
        [(T.Train, L.Example, false)] = "I'll read the manual, {0}. You do the lifting.",

        [(T.GetMoving, L.Teaching, true)] = "You're walking twice for one box, {0}. Watch this.",
        [(T.GetMoving, L.Teaching, false)] = "The shortest distance is a line, {0}. That's geometry.",
        [(T.GetMoving, L.Fairness, true)] = "Everybody's pulling, {0}. I need you pulling too.",
        [(T.GetMoving, L.Fairness, false)] = "Why can't you be more like my favorite, {0}?",
        [(T.GetMoving, L.Temper, true)] = "Little faster, {0}. Not fast. Just less... slow.",
        [(T.GetMoving, L.Temper, false)] = "{0}! MOVE! MY NANA IS LAPPING YOU!",
        [(T.GetMoving, L.Backbone, true)] = "You're slow today, {0}. Fix it, and we're good.",
        [(T.GetMoving, L.Backbone, false)] = "Could you go a teeny bit faster? No? This is fine too.",
        [(T.GetMoving, L.Attention, true)] = "Eleven minutes on one row, {0}. I counted. From over there.",
        [(T.GetMoving, L.Attention, false)] = "Faster, {0}! No, not you, Mom. Yes, I'm eating.",
        [(T.GetMoving, L.Example, true)] = "Race you to the end of the aisle, {0}. Loser buys coffee.",
        [(T.GetMoving, L.Example, false)] = "My chart says you're a sad face, {0}. Be a happy face.",
    };

    // ── the worker answers ────────────────────────────────────────────────────────────────────────────────

    public static readonly Dictionary<(T, R), string[]> Reaction = new()
    {
        [(T.Overtime, R.Glad)] = new[] { "For you, {1}? Sure. Also for the money.", "Time and a half? Say it slower.", "Yes! My in-laws are visiting. Make it more." },
        [(T.Overtime, R.Fine)] = new[] { "Yeah, okay. The couch will wait.", "Fine. But I'm eating at my station.", "{2} hours. Sure. What's a sunset anyway." },
        [(T.Overtime, R.Haggle)] = new[] { "I've got a thing tonight. Can we shave a bit off?", "What do I get out of it? Besides the money. And the back pain.", "Let's negotiate. I watched a video about it." },
        [(T.Overtime, R.Sulk)] = new[] { "Sure. Whatever. I love it here. Can't you tell.", "Great. I'll tell my kids to draw me from memory.", "Fine. FINE. It's fine." },
        [(T.Overtime, R.Refuse)] = new[] { "No. It's a whole sentence, {1}. Look it up.", "Not a chance. I've got a bathtub with my name on it.", "I'd rather lick the dock plate." },
        [(T.Overtime, R.BlowUp)] = new[] { "{2} MORE HOURS? I'D RATHER EAT THE PALLET!", "YOU STAY! YOU STAND AROUND ALL DAY, YOU MUST BE RESTED!", "I HAVE A LIFE, {1}! IT'S SMALL, BUT IT'S MINE!" },

        [(T.SendHome, R.Glad)] = new[] { "Really? I could kiss you. I won't. But I could.", "My feet just cried a little. Thank you, {1}.", "I was asleep since ten anyway." },
        [(T.SendHome, R.Fine)] = new[] { "Okay. See you tomorrow.", "Don't have to tell me twice. Well. You did.", "Home it is. The dog wins." },
        [(T.SendHome, R.Haggle)] = new[] { "Then I pick my own shift next week. Deal?", "Okay, but you owe me one, {1}.", "Fine, but I'm taking a donut for the road." },
        [(T.SendHome, R.Sulk)] = new[] { "So I'm not needed. Cool. Cool cool cool.", "Great, half a paycheck. I'll buy half a sandwich.", "What did I do? No, tell me. No, don't." },
        [(T.SendHome, R.Refuse)] = new[] { "I can't go home, {1}. I need these hours.", "No way. Rent doesn't go home early.", "I'm staying. I'll sweep. I'll sweep the sweepers." },
        [(T.SendHome, R.BlowUp)] = new[] { "I NEED THAT MONEY! ASK MY LANDLORD! HE'S HUGE!", "SEND YOURSELF HOME, {1}! NOBODY WOULD NOTICE!", "I DROVE AN HOUR TO BE HERE FOR THIS?" },

        [(T.CheerUp, R.Glad)] = new[] { "You know what? That actually helped. Weird.", "Aw, {1}. Now I've got forklift dust in my eye.", "Nobody's said that to me since my hamster." },
        [(T.CheerUp, R.Fine)] = new[] { "Thanks, {1}. I'm okay. Mostly boxes.", "Appreciate it. Can I go back to not talking now?", "Huh. Thanks." },
        [(T.CheerUp, R.Haggle)] = new[] { "You know what would REALLY cheer me up? Coffee.", "Nice words. Do they come with a coffee?" },
        [(T.CheerUp, R.Sulk)] = new[] { "Did the boss make you say that?", "Thanks, I'm cured.", "Is this a seminar? It feels like a seminar." },
        [(T.CheerUp, R.BlowUp)] = new[] { "CHEER UP? HAVE YOU SEEN THIS PLACE? HAVE YOU SEEN YOU?", "I WAS FINE UNTIL YOU SHOWED UP, {1}!" },

        [(T.GetMoving, R.Glad)] = new[] { "You're right. Watch me. No, really, watch.", "Okay, {1}. Challenge accepted.", "I was waiting for somebody to notice. On it!" },
        [(T.GetMoving, R.Fine)] = new[] { "Yep. Going. Look at me go.", "All right, all right.", "Moving. This is me moving." },
        [(T.GetMoving, R.Haggle)] = new[] { "I run on coffee, {1}, and the tank's empty.", "Coffee first. Then I'm a rocket." },
        [(T.GetMoving, R.Sulk)] = new[] { "You want fast or you want good? Pick one. You get neither.", "Oh, NOW somebody's watching.", "Yes, your majesty." },
        [(T.GetMoving, R.BlowUp)] = new[] { "YOU TRY IT, {1}! HERE! HERE'S A BOX! GO ON!", "I'VE BEEN ON MY FEET SINCE BEFORE YOU HAD COFFEE!" },

        [(T.Praise, R.Glad)] = new[] { "Say it again, {1}. Slower. Into my phone.", "I'm not crying. It's the shrink wrap.", "Somebody noticed! Mark the calendar!" },
        [(T.Praise, R.Fine)] = new[] { "Thanks, {1}. It's just boxes. But thanks.", "Cool. Does it come with money?", "Huh. Nice. Okay." },
        [(T.Praise, R.Sulk)] = new[] { "You say that to everybody, {1}.", "What do you want? What's this about?", "I've been standing still for an hour, but sure." },

        [(T.Coach, R.Glad)] = new[] { "OH. That's how. I've been doing that wrong since birth.", "That's so much easier. I hate that it's easier.", "Thanks for not yelling, {1}. I was ready for yelling." },
        [(T.Coach, R.Fine)] = new[] { "Got it. Label out. Label out. Label out.", "Okay, okay. Makes sense.", "Right. Won't happen again. Today." },
        [(T.Coach, R.Sulk)] = new[] { "I know how to do my job, {1}.", "It's a box. It got there. Relax.", "Sure. Your way. Like everything." },

        [(T.Train, R.Glad)] = new[] { "Yes! Teach me the thing with the corner!", "Paid to learn? My mother was wrong about me.", "Finally. I've been faking it for weeks." },
        [(T.Train, R.Fine)] = new[] { "All right. Show me.", "Okay, but I'm not taking notes.", "Sure. Beats lifting." },
        [(T.Train, R.Sulk)] = new[] { "I've done this for years, {1}.", "Is there a test? I'll fail it on purpose.", "Great. School. I left school for a reason." },
    };

    // ── the supervisor again ──────────────────────────────────────────────────────────────────────────────

    public static readonly string[] AfterGlad = { "That's what I like to hear.", "You're a legend, {0}.", "I'll tell the boss it was hard work." };
    public static readonly string[] AfterFine = { "Good talk.", "Thanks, {0}.", "Perfect. Back to it." };
    public static readonly string[] HaggleYield = { "Okay. {2} hours, and I never said that.", "Deal. {2} hours. You should sell cars.", "{2} hours, then. Don't tell the others." };
    public static readonly string[] HaggleHold = { "This isn't a flea market. {2} hours.", "Nice try, {0}. {2} hours.", "I admire it. Still {2} hours." };
    public static readonly string[] HaggleHome = { "Deal. Now go, before I remember what I agreed to.", "Sure, sure. Go." };
    public static readonly string[] HaggleCoffee = { "One coffee. Go. It's medicinal.", "Fine, coffee. Then you're a new person." };
    public static readonly string[] AfterSulk = { "I'll take that as a yes.", "Great attitude. Framing it.", "...I'll let you have that one." };

    public static readonly string[] Insist = { "I wasn't asking, {0}.", "That was the polite version. This is the other one.", "We can do this quietly, or in front of everybody." };
    public static readonly string[] InsistHot = { "IT WASN'T A QUESTION!", "DO I LOOK LIKE A SUGGESTION BOX?", "ONE OF US IS THE SUPERVISOR! IT'S ME!" };
    public static readonly string[] TalkDown = { "Okay. Sit on that box a second. What's really going on?", "I hear you. I'd be mad too. Help me out here.", "Breathe, {0}. Tell me what would make this work." };
    public static readonly string[] DropIt = { "Okay. Forget I asked.", "You know what, never mind. We'll manage.", "Fine, fine. I was never here." };
    public static readonly string[] BossPays = { "The boss heard you, {0}, and the boss has a wallet.", "Hold on... okay. The boss just made it worth your while." };
    public static readonly string[] BossCoffee = { "The boss says get a coffee. On the house. All the coffee's on the house." };
    public static readonly string[] BossDrops = { "The boss says drop it. So it's dropped.", "Boss just called. You win, {0}." };

    // ── lessons ───────────────────────────────────────────────────────────────────────────────────────────

    public static readonly string[] LessonBoss = { "Heavy ones first. Always. Tattoo it somewhere.", "Knees, {0}. You have two. Use both.", "Look where it's going, not where it is.", "Now you try. I'll stand over here. Further. There.", "See the gap? That gap is how pallets die.", "Corners first, {0}. Then the rest behaves.", "Slow is smooth. Smooth is home by five." };
    public static readonly string[] LessonWorker = { "Like this? Oh. OH.", "Wait, do that again?", "So I've been lifting it upside down. Good to know.", "My hands get it. My brain's catching up.", "Did you see that? Tell me you saw that.", "I'm going to be unbearable about this." };
    public static readonly string[] LessonBored = { "Uh-huh.", "Fascinating. Truly.", "Is it lunch?", "I'm listening. With one ear. The bad one." };
    public static readonly string[] LessonEnd = { "That's it, {0}. You're less of a danger already.", "Good. Do it like that and I'll retire happy.", "Class dismissed. Go show off." };
    public static readonly string[] LessonEndBad = { "Well. You were here. That's something.", "We'll try again when you're awake, {0}." };
    public static readonly string[] GoRest = { "{0}, you're asleep standing up. Coffee. Go.", "Coffee, {0}. That's not a question.", "You just said good night to a pallet, {0}. Take a break.", "{0}, sit down before you fall down." };

    // ── the last word ─────────────────────────────────────────────────────────────────────────────────────

    public static readonly string[] CavesIn = { "...Fine. But I'm not going to be pleasant about it.", "Okay! Okay. Wow.", "You're lucky I need this job." };
    public static readonly string[] WalksOut = { "Then I'm going home. Good luck with your boxes.", "You know what I'm not? Here. Bye.", "Clock me out. I'm done for today." };
    public static readonly string[] TalkedRound = { "...All right. Since you asked like a human.", "Okay. Yeah. Sorry, {1}. Long week.", "Fine. You're not the worst, {1}." };
    public static readonly string[] Sweetened = { "Well, why didn't you open with that?", "NOW we're talking.", "I take back most of what I said." };
    public static readonly string[] Dropped = { "Thank you. Finally, some sense.", "Good. Great. As you were.", "That's what I thought." };
    public static readonly string[] SentHomeMad = { "Fine! I'm going! I'm GONE!", "I'll remember this. I've got a notebook." };
    public static readonly string[] VisitMad = { "Sir, yes sir. Whatever, sir.", "I'm writing this down in my diary." };
}
