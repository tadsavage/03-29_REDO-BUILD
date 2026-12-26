using System.Collections.Generic;

/// <summary>
/// Everything said and written in the HR office (2026-12-23). Plain lists: a new line = one line here, 120 letters at most.
/// {0} in the "what happened" lines is never used: the facts come from the write-up itself. Lines in <see cref="True"/> are only used when they are true.
/// </summary>
public static class HrLines
{
    // ── HR asks ───────────────────────────────────────────────────────────────────────────────────────────
    public static readonly string[] AskWhat =
    {
        "Have a seat. No, the other seat. So. What happened?", "I have your side and everybody else's side. Start with yours.", "Before I type anything: tell me what happened.",
        "I got a call from the floor. I would love to hear it from you.", "This is a safe space. It is also a recorded space. What happened?", "Let's not make this weird. What happened out there?",
    };
    public static readonly string[] AskWhy =
    {
        "Okay. And why did that happen?", "Help me understand the thinking. Was there thinking?", "And the reason, in words I can put on a form?", "Why, though?", "What was going on with you?", "Walk me through the decision.",
    };
    public static readonly string[] AskWill =
    {
        "What are you going to do about it?", "So what changes, starting today?", "How do we make sure I never see you in this chair again?", "What do I write under 'plan of improvement'?", "Tell me what you'll do differently.", "I need one sentence that starts with 'I will'.",
    };

    // ── what happened, per infraction ─────────────────────────────────────────────────────────────────────
    public static readonly Dictionary<Infraction, string[]> What = new()
    {
        [Infraction.Late] = new[]
        {
            "I was late. In my defense, I was also asleep.", "I was on time for a different job. Mentally.", "My alarm went off. I also went off. The alarm lost.", "Traffic. Me, a red light and a raccoon that wouldn't move.",
            "I was in the parking lot on time. It took me a while to want to come in.", "The clock says late. My heart says fashionably.",
        },
        [Infraction.NoShow] = new[]
        {
            "I didn't come in. I also didn't call. I see now that those are two problems.", "I thought it was Sunday. All day. With confidence.", "I had one foot in the truck. The other foot had other plans.",
            "I was home. On the couch. I'm not going to insult you with a story.", "I called in sick. In my head. Very convincingly.", "Honestly? I looked at my boots and my boots looked at me, and we both sat down.",
        },
        [Infraction.Reckless] = new[]
        {
            "I took the corner a bit fast. The corner was fine.", "Nobody got hurt. That's got to count for something.", "I was running on no break and gas station coffee.", "I may have treated aisle two like a racetrack.",
            "I didn't see the supervisor. Which, okay, is sort of the point.", "I cut one corner. Then the pallet cut one too.",
        },
        [Infraction.HurtCoworker] = new[]
        {
            "I didn't see them. I looked. I just didn't look there.", "It happened so fast. I keep hearing it.", "They walked, I rolled, and we met in the middle.", "I honked. In my head. I should've honked out loud.",
            "I've been over it a hundred times. I should have stopped.", "I hit somebody. There's no funny way to say that. I tried.",
        },
        [Infraction.Inaccurate] = new[]
        {
            "I put the wrong label on the right box. So, half right.", "The case said beans. I believed it.", "I counted twelve. There were eleven. The twelfth one was me hoping.", "The sticker went on upside down and so did my day.",
            "I scanned my own lunch. It is now in inventory.", "Sixes and nines. That's it. That's the statement.",
        },
        [Infraction.Slacking] = new[]
        {
            "I was thinking. It looks like standing. It's thinking.", "I was guarding that wall. It's still there. You're welcome.", "I took five. Then five took me.", "I wasn't on my phone. I was near my phone. With my eyes.",
            "I was between tasks. A good ways between.", "I was resting my scanner hand. It's the hand I scan with.",
        },
        [Infraction.Harassment] = new[]
        {
            "I was being friendly. Loudly. Repeatedly.", "They said no. I heard 'not yet'. I get that it was 'no'.", "I thought we had a thing. Turns out I had a thing.", "It was a compliment. Then it was eleven compliments.",
            "I read the room. I read it wrong. It was a very clear room.", "Everybody laughs at my jokes. Except the person I told them to.",
        },
        [Infraction.Fighting] = new[]
        {
            "Words were said. Then other things were said, with hands.", "They started it. I just finished the paperwork.", "I don't remember swinging. My knuckles do.", "It wasn't a fight. It was a disagreement with footwork.",
            "I lost my temper. I also lost a button.", "You should see the other guy. Oh. You're seeing them next. Okay.",
        },
        [Infraction.Theft] = new[]
        {
            "It fell off the shelf. Into my jacket. Into my car.", "I was going to bring it back. As a container.", "I thought it was a sample. A twelve-pack sample.", "The case and I left at the same time. That's all I know.",
            "I borrowed it. With my mouth.", "Look, it was right there, and so was I.",
        },
    };

    // ── why, per mood ─────────────────────────────────────────────────────────────────────────────────────
    public static readonly Dictionary<HrMood, string[]> Why = new()
    {
        [HrMood.Sorry] = new[]
        {
            "No excuse. I messed up.", "I've got nothing. It's on me.", "I wasn't thinking, and that's the whole report.", "I got sloppy. I know better. My mother raised me better.", "I was tired and I didn't say so. I should have said so.",
            "Because I'm an idiot. You can type that. I'll spell it.", "I cared about being fast and forgot about being good.", "I should've asked for help. I'm bad at that part.",
        },
        [HrMood.Sad] = new[]
        {
            "It's been a long month. I don't really want to get into it.", "I haven't been sleeping. The ceiling and I are on first-name terms.", "Things at home are loud. Here is loud too. There's no quiet anywhere.", "I don't know. I used to be good at this.",
            "Some mornings I just sit in the car a while.", "My dog's sick. I know that's not a reason. It feels like one.", "I guess I stopped thinking anybody would notice.", "I'm fine. That's what people say, right? I'm fine.",
        },
        [HrMood.Angry] = new[]
        {
            "Why? Because this place runs on duct tape and my knees, that's why.", "Ask the genius who made the schedule.", "Oh, NOW somebody wants to know how I'm doing.", "I do the work of three people and you noticed the one time. Congratulations.",
            "Because I'm done being polite about it. Write that down. Two L's in 'bullshit'.", "You ever pick four hundred cases on a bad knee? Didn't think so. Nice chair, by the way.", "Is this what we pay HR for? I want a chair. I want a door that closes.",
            "You want a reason? Pick one. They're stacked four high out there.",
        },
        [HrMood.Funny] = new[]
        {
            "Legally, I can't say. Practically, I also can't say.", "Mercury is in the microwave.", "I was possessed. By lunch.", "Same reason the chicken crossed the road. Nobody was watching.", "I have a rare condition. It's called Tuesday.",
            "My horoscope said take risks. I'm a Taurus. We're all like this.", "I blame the vending machine. I can't prove it. It knows.", "In my culture this is actually a sign of respect. My culture is second shift.",
        },
        [HrMood.Blaming] = new[]
        {
            "Everybody does it. I'm just the one who got seen.", "Talk to my supervisor. No, the other one. The one who points.", "The scanner's broken, the radio's broken and the coffee's a crime.", "It was like that when I got here.",
            "If the floor wasn't such a mess, we wouldn't be having this talk.", "Funny how it's never the favorites sitting in this chair.", "I was told to hurry. Then I hurried. Now I'm here.", "That's a day-shift problem. I inherited it.",
        },
        [HrMood.Crying] = new[]
        {
            "I'm sorry, I'm not... I'm not crying. It's the dust. There's so much dust.", "I just really need this job, okay?", "I practiced this in the truck and it went so much better.", "Everybody saw. Everybody was looking at me.", "Can I have one of those tissues? Can I have all of them?",
            "I try so hard. You don't know how hard I try.", "Please don't call my mom.", "I had a streak going of not crying at work. It was a good streak.",
        },
    };

    // ── what will you do, per mood ────────────────────────────────────────────────────────────────────────
    public static readonly Dictionary<HrMood, string[]> Will = new()
    {
        [HrMood.Sorry] = new[]
        {
            "I'll set two alarms. And I'll ask my mother to call.", "I'll slow down and do it right. You have my word.", "I'll make it up to the crew. First round of coffee's on me.", "I will not be in this chair again. It's a very uncomfortable chair.",
            "I'll check it twice. Then I'll check the checking.", "I'll say something when I'm not okay. Out loud. With words.",
        },
        [HrMood.Sad] = new[]
        {
            "I'll try. That's what I've got right now.", "I'll show up. Showing up is the hard part.", "I'll keep my head down.", "I'll do better. I've said that before, I know. I mean it a bit more now.", "I'll go to bed early. Then I'll lie there, but early.", "I'll be okay. I'll get there.",
        },
        [HrMood.Angry] = new[]
        {
            "I will walk out that door and do my job, same as always, while you type.", "I'll do exactly what my job says. Not one inch more. Enjoy that.", "What am I going to do? I'm going to remember this.", "I will count to ten. I've started. I'm at two.",
            "You fix the schedule, I'll fix my attitude. You go first.", "I'll put a smile on. It's going to look like this. See? Nobody wants this.",
        },
        [HrMood.Funny] = new[]
        {
            "I will become a better person. By Thursday. Friday at the latest.", "I'll do that thing where I stop doing the thing.", "I will write 'I will not' a hundred times. On the clock.", "I'll take up yoga. Or a helmet.", "I'll be so good you'll get suspicious.",
            "New me. Same boots. Different attitude. Same lunch.",
        },
        [HrMood.Blaming] = new[]
        {
            "I'll do my part when they do theirs.", "I'll start carrying a camera. For my protection.", "Get me a scanner that scans and we'll talk.", "I'll stay away from certain people. They know who they are. So do you.", "I'll follow the rules. Somebody show me the rules.",
            "I'll be perfect. Then you'll have to look at everybody else.",
        },
        [HrMood.Crying] = new[]
        {
            "I'll be so good. I'll be the best one. You'll see.", "I'll fix it. I'll fix all of it. Can I go wash my face?", "I'll do anything. Not weekends. Okay, weekends.", "I'll bring a better tissue next time. There won't be a next time!", "I'll be strong. Starting in a minute.",
            "I promise. I pinky promise. Is that a legal thing here?",
        },
    };

    // ── written on the form ───────────────────────────────────────────────────────────────────────────────
    public static readonly Dictionary<HrMood, string[]> Comment = new()
    {
        [HrMood.Sorry] = new[]
        {
            "I'm sorry. You're right. I'll set two alarms. And ask my mother to call.", "My fault. No notes.", "Sorry to the crew, sorry to the boss, sorry to the pallet.", "I read all of it and I agree, sadly.", "It won't happen again. I put it on my hand in marker.", "I deserved this one.",
        },
        [HrMood.Sad] = new[]
        {
            "I don't have anything to add.", "I'm trying.", "You could've just asked me how I was doing.", "Signed. Can I go home now?", "I used to like it here.", "It's fine. Everything's fine.",
        },
        [HrMood.Angry] = new[]
        {
            "Take this write-up and shove it up your ass. Sideways. Laminate it first.", "I'm signing this so you'll stop breathing at me.", "This paper is worth more than my raise was.", "See you in court, or in the parking lot, whichever has parking.",
            "Frame it. Hang it next to your participation trophy.", "I have wiped with better paper than this.",
        },
        [HrMood.Funny] = new[]
        {
            "10/10 meeting. Chair was a 3.", "I would like to thank the academy.", "Please file this under 'fiction'.", "Do I get a stamp? Five stamps and a free coffee?", "My lawyer says hi. My lawyer is my cousin. My cousin is a barber.", "I was framed. By my own hands.",
        },
        [HrMood.Blaming] = new[]
        {
            "Not my fault. See: everybody else.", "I sign under protest and bad lighting.", "Ask who ELSE was there. Go on. Ask.", "The real problem works days.", "I'm only signing because the pen was already moving.", "For the record, the scanner started it.",
        },
        [HrMood.Crying] = new[]
        {
            "sorry sorry sorry sorry", "(the ink is smudged here)", "Please don't put this on the fridge.", "I'm not mad, I'm just leaking.", "I liked my file when it was empty.", "Can I have the pen? It was nice to me.",
        },
    };

    // ── only when it is true ──────────────────────────────────────────────────────────────────────────────
    public enum Fact { AskedForRaise, BrokenPromise, Underpaid, Exhausted, NoBreakRoom, HurtHere, CleanFile, LongFile, Overtime, NewHere, LongTime, LookingAround }
    public static readonly Dictionary<Fact, string[]> True = new()
    {
        [Fact.AskedForRaise] = new[] { "I asked for a raise. I got a 'no' and a thumbs up. So this is the thumbs-up version of me.", "You turned down my raise. My effort got turned down too. Funny how that works." },
        [Fact.BrokenPromise] = new[] { "I was promised a raise. In person. With eye contact. So forgive me if promises feel flexible.", "Somebody shook my hand on a raise. Never saw the hand again." },
        [Fact.Underpaid] = new[] { "You know what this job pays down the road? More. It pays more.", "For what you pay me, this IS my best." },
        [Fact.Exhausted] = new[] { "I'm so tired I waved at a mannequin on the way in. I'm so tired there wasn't a mannequin.", "I'm running on fumes. The fumes are also tired." },
        [Fact.NoBreakRoom] = new[] { "I'd rest in the break room, but somebody forgot to build one.", "My break room is a bucket. I sit on the bucket. That's the room." },
        [Fact.HurtHere] = new[] { "I got hurt on this floor. I came back anyway. Put that in the file.", "This building already took a piece of me. Now it wants a signature." },
        [Fact.CleanFile] = new[] { "Look in my file. Go on. It's empty. It was my favorite thing about it.", "First time in this chair. I'd like it to be the last." },
        [Fact.LongFile] = new[] { "You and me should get matching mugs, the time we spend in here.", "Put it with the others. You're going to need a bigger drawer." },
        [Fact.Overtime] = new[] { "I stay late every time you people ask. Every time. Where's THAT form?", "Count my overtime this month and then count to ten." },
        [Fact.NewHere] = new[] { "I just started here. Nobody showed me anything. A guy pointed at a wall and left.", "I'm new. I still get lost on the way to the bathroom." },
        [Fact.LongTime] = new[] { "All the days I've given this place, and we're doing this over one.", "I was here before that desk was. Before you were. Before the good vending machine." },
        [Fact.LookingAround] = new[] { "I'll be honest, I've been looking at other jobs. One of them has a window.", "My resume is in the printer tray. You might want to get that." },
    };

    // ── the end of the meeting ────────────────────────────────────────────────────────────────────────────
    public static readonly string[] QuitAtDesk =
    {
        "You know what? Keep the pen. I quit.", "I'm not signing that. I'm not signing anything ever again. I'm out.", "Here's my badge. It opens the side door. Nothing else in this place works either.",
        "I quit. Tell the vending machine I'll miss it. Only the vending machine.", "Print one more form. The goodbye one.",
    };
    public static readonly string[] Fired =
    {
        "Wait. That was the last one? I thought there were more steps.", "You can't fire me, I was about to... no. No, I've got nothing.", "Fine. I'm taking the stapler.", "I gave this place my best... days. I gave it days.", "Good luck finding somebody who knows which door sticks.",
    };
    public static readonly string[] LetOff = { "Seriously? I owe you one, boss.", "I'll name my next kid after you. Or my truck.", "Wow. Okay. Thank you. I'm leaving before you change your mind." };
    public static readonly string[] Signed = { "There. Signed. Can I go?", "Same time next week? Kidding. Please, no.", "Back to work, then.", "Nice pen." };

    public static readonly string[] SupervisorCalls =
    {
        "Hey! Yeah, you. HR. Let's walk.", "Put that down. HR wants a word.", "You. Me. HR. Bring your excuses.", "Don't make me say it on the radio. HR, now.", "Come on. Long walk, short talk.",
    };
    public static readonly string[] SupervisorSpots =
    {
        "I SAW that.", "Uh-huh. Writing that down.", "Nope. Nope, nope, nope.", "You know I have eyes, right? Two of them.", "That's going in the notebook.", "What in the forklift was THAT?",
    };
    public static readonly string[] SupervisorWalks =
    {
        "I'm not lurking. I'm supervising.", "Don't mind me. Actually, do.", "Looks good. Keep looking good.", "If you've got time to lean, you've got time to clean. My dad said that. He got fired.", "I'm watching you. In a supportive way.", "Vests on, people. The vest is not a suggestion.",
        "Whose sandwich is on the charger?", "I used to pick four hundred an hour. In the snow. Indoors.",
    };
    public static readonly string[] CalledIn = { "HR wants to see me. That's never cake.", "The walk of shame. Hi, everybody.", "If I'm not back in ten minutes, avenge me.", "Going to HR. Tell my locker I love it." };
    public static readonly string[] SentHome = { "HR's not here, so I go home? That's... is that a punishment?", "Sent home till HR gets in. Like a dog with a note.", "Great. A day off with dread in it." };

    public static string Pick(string[] from, float roll) => from[System.Math.Min(from.Length - 1, (int)(roll * from.Length))];
}
