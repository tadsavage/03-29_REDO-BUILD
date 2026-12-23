using System;
using System.Collections.Generic;

/// <summary>What the comment writer may know about the author. Everything a comment claims must be true, so lines ask for what they need.</summary>
public struct SurveyAuthor
{
    public EmployeeRole role;
    public bool scheduled, nights, weekends, jumpyStarts, sixDays;
    public int daysHere;
    public bool lovesOvertime, hatesOvertime, grumpy, sensitive, creatureOfHabit;
}

public sealed class SurveyLine
{
    public int Mood;                        // -1 complaint, 0 neither, +1 happy
    public Feeling? About;
    public Func<SurveyAuthor, bool> Clue;   // null = gives nothing away
    public string Text;
}

/// <summary>
/// Every comment on the survey forms (2026-12-23). A complaint belongs to the feeling that bothers the author most, a compliment to the best one.
/// Lines with a clue let slip the job, the shift, how long they have been here or a trait. New line = one line here, 140 letters at most.
/// </summary>
public static class SurveyLines
{
    public static readonly List<SurveyLine> All = new();

    public static readonly string[] Scared =
    {
        "Everything is perfect. Nobody told me to write that.",
        "Everything is perfect. Please stop asking.",
        "I love it here. I love it here. I love it here.",
        "No complaints. Not one. I checked with my lawyer.",
        "Perfect. Ten out of ten. May I go now?",
    };

    private static void Add(int mood, Feeling? about, Func<SurveyAuthor, bool> clue, params string[] lines)
    { foreach (var l in lines) All.Add(new SurveyLine { Mood = mood, About = about, Clue = clue, Text = l }); }

    private static Func<SurveyAuthor, bool> Is(EmployeeRole r) => a => a.role == r;

    static SurveyLines()
    {
        var pick = Is(EmployeeRole.OrderSelector); var reach = Is(EmployeeRole.ReachTruckOperator);
        var dock = Is(EmployeeRole.DockStockerOperator); var recv = Is(EmployeeRole.Receiver); var guard = Is(EmployeeRole.Security);

        // ── complaints that give the job away ──
        Add(-1, Feeling.Safe, pick, "Forklifts to the left of me, forklifts to the right, and here I am with a case of soup.");
        Add(-1, Feeling.Safe, reach, "I put a ton of beans over people's heads for a living. Ask THEM if they feel safe.");
        Add(-1, Feeling.Safe, dock, "I drive into dark trailers all day. One day something will drive out.");
        Add(-1, Feeling.Safe, recv, "I stand behind trucks with a clipboard. The clipboard is my only protection.");
        Add(-1, Feeling.Safe, guard, "I guard the gate. Who guards me? I'm asking for me.");
        Add(-1, Feeling.Paid, pick, "I picked a cart worth more than my car. Then I walked to my car.");
        Add(-1, Feeling.Paid, reach, "My view is top shelf. My paycheck is floor level.");
        Add(-1, Feeling.Paid, dock, "I load a fortune onto trucks every day. It waves goodbye. So does my rent.");
        Add(-1, Feeling.Paid, recv, "I check every delivery for shortages. Then I check my pay stub. Found one.");
        Add(-1, Feeling.Paid, guard, "I stop people from stealing. At this wage I'm starting to see their side.");
        Add(-1, Feeling.Schedule, pick, "I pick orders so late that the soup and I both expire soon.");
        Add(-1, Feeling.Schedule, reach, "I've spent more time with my reach truck than with my family. It listens better, but still.");
        Add(-1, Feeling.Schedule, dock, "The trailers get to leave. I just load them and wave.");
        Add(-1, Feeling.Schedule, recv, "Trucks get an appointment. I get 'can you stay'.");
        Add(-1, Feeling.Schedule, guard, "The gate gets to close. I don't.");
        Add(-1, Feeling.Appreciated, pick, "I walked eleven miles today for soup. SOUP. Did anyone say thanks? The soup didn't either.");
        Add(-1, Feeling.Appreciated, reach, "I can put a pallet on a shelf thirty feet up without a scratch. Reaction so far: a cough.");
        Add(-1, Feeling.Appreciated, dock, "Us loaders built that trailer like a cathedral. Nobody looked. They just shut the door.");
        Add(-1, Feeling.Appreciated, recv, "I count the boxes. The boxes are fine. I am not. Nobody counted me.");
        Add(-1, Feeling.Appreciated, guard, "I say good morning to every car. The cars are nicer than management.");
        Add(-1, Feeling.Fun, pick, "I beep a box. I walk. I beep a box. If this is fun, I'd like to see your idea of a party.");
        Add(-1, Feeling.Fun, reach, "Up, down, up, down. From up here I can see everything. Mostly people not laughing.");
        Add(-1, Feeling.Fun, dock, "In the trailer, out of the trailer. My life is a doorbell.");
        Add(-1, Feeling.Fun, recv, "Today I counted 48 boxes. The most exciting one was dented.");
        Add(-1, Feeling.Fun, guard, "A squirrel came through the gate. That was my whole month.");

        // ── complaints that give the hours, the time here or the person away ──
        Add(-1, Feeling.Schedule, a => a.scheduled && a.nights, "I work nights. The owls and I are on first names now.", "I haven't seen daylight in so long that my shadow quit.");
        Add(-1, Feeling.Schedule, a => a.scheduled && a.weekends, "Everybody loves the weekend. I hear about it on Monday, at work, where I also was on the weekend.");
        Add(-1, Feeling.Schedule, a => a.jumpyStarts, "My shift starts at a different time every day. My dog thinks I'm a burglar.");
        Add(-1, Feeling.Schedule, a => a.sixDays, "I'm here so many days a week that I get mail.");
        Add(-1, Feeling.Schedule, a => !a.scheduled, "I don't have a schedule. I just live here now. Where do I put my toothbrush?");
        Add(-1, Feeling.Schedule, a => a.hatesOvertime, "Overtime is a lovely word if you remove the 'over' and the 'time'.");
        Add(-1, Feeling.Schedule, a => a.creatureOfHabit, "I like one thing: the same thing. Every day. Is that so hard?");
        Add(-1, null, a => a.nights && a.scheduled, "Written at night, in the dark, by somebody the day shift thinks is a ghost story.");
        Add(-1, null, a => a.daysHere <= 5, "I just started here. Is it too late to say I was looking for a different building?", "First week. My locker still has the last guy's sandwich. I get why he ran.");
        Add(-1, null, a => a.daysHere >= 14, "I've been here long enough to know better. And yet.", "I've been here since the paint was wet. The paint has had more attention.");
        Add(-1, null, a => a.grumpy, "I don't complain. I report. Constantly.", "People say I'm grumpy. People are right. Next question.");
        Add(-1, Feeling.Appreciated, a => a.sensitive, "Somebody said 'nice job' in a TONE. I've thought about it for days.");
        Add(-1, null, a => a.lovesOvertime, "I ask for overtime because going home means explaining this place to my family.");

        // ── complaints that give nothing away ──
        Add(-1, Feeling.Safe, null, "I hold my breath under the racks. I'm getting good at it.", "My emergency contact has started calling ME.", "Safety first, says the poster. It fell on me.");
        Add(-1, Feeling.Paid, null, "I looked up what others pay. Then I had to lie down.", "My wallet is an onion. I open it and cry.", "Pay me like you miss me.");
        Add(-1, Feeling.Schedule, null, "My calendar has one word on it, all month. It's this place.", "My couch filed for separation.");
        Add(-1, Feeling.Appreciated, null, "The last person to thank me here was the vending machine. 'Thank you.' I nearly cried.", "I exist. Just putting it in writing.", "Is this form the attention? Is this it?");
        Add(-1, Feeling.Fun, null, "Fun? I had to look it up. We don't stock it.", "I once saw somebody smile here. It was gas.", "This survey is the most fun I've had all week, and I want you to think about that.");
        Add(-1, null, null, "I have thoughts. HR said to keep them under one page.", "Ask me again after lunch. I'll be worse.");

        // ── neither ──
        Add(0, null, pick, "It's fine. My feet disagree, but they weren't asked.");
        Add(0, null, reach, "It has its ups and downs. That's a reach truck joke. I'll be here all week.");
        Add(0, null, dock, "Some days you load the trailer. Some days the trailer loads you.");
        Add(0, null, recv, "Received this form. No damage. Signed for it.");
        Add(0, null, guard, "Nothing got in. Nothing got out. Including me.");
        Add(0, null, a => a.nights && a.scheduled, "The night shift is okay. We're all okay. Don't turn on the big lights.");
        Add(0, null, null, "It's a job. It has a door. I use it twice a day.", "Not bad. Not good. Beige.", "I've had worse. I've also had soup.", "Pen works. No other comments.", "Could be better. Could be raining inside.");

        // ── happy ──
        Add(1, null, pick, "I walk all day and get paid for it. My cousin pays a gym for that. Who's the smart one now?");
        Add(1, null, reach, "I drive a giant robot arm and somebody gives me money. Eight-year-old me is losing it.");
        Add(1, null, dock, "Nothing beats a perfectly packed trailer. I took a picture. It's my phone background.");
        Add(1, null, recv, "Every truck is a present. I get to open ALL of them.");
        Add(1, null, guard, "I press a button and a gate goes up. I have never felt so powerful.");
        Add(1, null, a => a.nights && a.scheduled, "Nights are the best. No traffic, no sun, no aunt calling.");
        Add(1, null, a => a.daysHere <= 5, "First week and I already have a favorite pallet.");
        Add(1, null, a => a.daysHere >= 14, "Still here, still like it. Somebody should study me.");
        Add(1, null, a => a.lovesOvertime, "Is there more overtime? I'm just asking. I'm always just asking.");
        Add(1, Feeling.Safe, null, "I went home with all my fingers again. Love that for me.");
        Add(1, Feeling.Paid, null, "The pay is good. I bought the cheese that comes in its own box.");
        Add(1, Feeling.Schedule, null, "I get to see my kids. They've asked for less, but still.");
        Add(1, Feeling.Appreciated, null, "Somebody here said thank you and meant it. I checked behind me. It was for me.", "My boss knows my name. My own grandma can't say that.");
        Add(1, Feeling.Fun, null, "I laughed so hard I had to clock out for it.", "I'd do this for free. Please don't tell payroll.");
        Add(1, null, null, "Great place. I've stopped telling people, they were getting jealous.", "I'm happy here and I'd like that kept confidential.");

        // ── second batch (2026-12-23): ruder, still true ──
        // ruder ones that still give the job away
        Add(-1, Feeling.Safe, pick, "Got bumped by a pallet jack today. It never even bought me dinner.");
        Add(-1, Feeling.Paid, pick, "I touch a thousand boxes a day and the only one I can afford is the empty one.");
        Add(-1, Feeling.Schedule, pick, "I've walked so many aisles this week that my feet filed for divorce.");
        Add(-1, Feeling.Appreciated, pick, "I bend over for this company all day long. Literally. Bottom shelf. Say something nice about it.");
        Add(-1, Feeling.Fun, pick, "My scanner beeps more than my heart monitor would. Both are getting slower.");
        Add(-1, Feeling.Safe, reach, "Forty feet up with a wobbly pallet and a full bladder. Ask me again if I feel safe.");
        Add(-1, Feeling.Paid, reach, "I get it up higher than anybody in this building, and this is what I'm paid?");
        Add(-1, Feeling.Schedule, reach, "I've sat on this truck so long that my butt has the seat's logo on it.");
        Add(-1, Feeling.Appreciated, reach, "I slid a pallet into a hole with an inch to spare. My spouse was impressed. You weren't.");
        Add(-1, Feeling.Fun, reach, "I named my reach truck Brenda. Brenda and I need to see other people.");
        Add(-1, Feeling.Safe, dock, "There's a gap between the dock and the trailer. I've lost a boot, a phone and my dignity in it.");
        Add(-1, Feeling.Paid, dock, "I stuff trailers all night and go home to an empty fridge. There's a joke in there. It's me.");
        Add(-1, Feeling.Schedule, dock, "Backing in, pulling out, twelve hours a day. My chiropractor bought a boat.");
        Add(-1, Feeling.Appreciated, dock, "I got twenty-six pallets in there without lube. A round of applause would be nice.");
        Add(-1, Feeling.Fun, dock, "I've seen the inside of more trailers than a country singer. No songs about it yet.");
        Add(-1, Feeling.Safe, recv, "I opened a trailer and a pallet of pickles fell out. I still smell like a deli. It was close.");
        Add(-1, Feeling.Paid, recv, "I sign for a million bucks of freight with a pen I had to buy myself.");
        Add(-1, Feeling.Schedule, recv, "'One more truck.' That's what my gravestone will say. 'One more truck.'");
        Add(-1, Feeling.Appreciated, recv, "I found the shortage, the damage and the wrong pallet. What did I get? A fart from the driver.");
        Add(-1, Feeling.Fun, recv, "The drivers tell me jokes. They're all about my mother. That's still the best part of the day.");
        Add(-1, Feeling.Safe, guard, "My only weapon is a flashlight and a bad attitude. The flashlight is out of batteries.");
        Add(-1, Feeling.Paid, guard, "I guard millions of dollars and I had to borrow gas money. You see the problem.");
        Add(-1, Feeling.Schedule, guard, "I've been in this little shack so long that I pay it rent in my dreams.");
        Add(-1, Feeling.Appreciated, guard, "Every person you fire comes and yells at ME. I'm the building's punching bag. You're welcome.");
        Add(-1, Feeling.Fun, guard, "I've started frisking the pigeons. One of them liked it.");
        Add(1, null, pick, "My ass has never looked better. Eleven miles a day. Thank you, soup.");
        Add(1, null, reach, "I get to drive around all day and look down on people. Living the damn dream.");
        Add(1, null, dock, "Packed it so tight the doors wouldn't shut. I've never been so proud of a rear end.");
        Add(1, null, recv, "I love the smell of a fresh trailer in the morning. My therapist says that's fine.");
        Add(1, null, guard, "I made a truck driver say please today. I'm still riding that high.");
        Add(0, null, pick, "I walked, I picked, I scratched. Repeat.");
        Add(0, null, dock, "In, out, in, out. It's a living. Don't make it weird.");
        Add(0, null, reach, "I dropped nothing on anybody. You're welcome. That's all I've got.");
        Add(-1, Feeling.Safe, null,
            "I've signed a will on the back of a packing slip. My cousin gets the boots.",
            "I pucker every time something beeps behind me. I'm in great shape down there.",
            "If I die here, prop me up by the time clock. I want the overtime.",
            "The racks wobble. I wobble. One of us is on medication.",
            "I pray before every shift, and I'm not even religious. I pray to the forklift.");
        Add(-1, Feeling.Paid, null,
            "For this money I'm only bringing half my ass to work. The other half is job hunting.",
            "My paycheck is like a bad date. Short, disappointing, and I still have to buy my own dinner.",
            "I'd sell feet pics, but after this job nobody wants to see those feet.",
            "Whoever set my wage owes me an apology and a sandwich.",
            "I got my pay and laughed so hard I pulled something. Can't afford to have it looked at.",
            "Raise the pay or lower the bullshit. I'm flexible.");
        Add(-1, Feeling.Schedule, null,
            "My sex life is now a rumor. Thanks for the hours.",
            "I'm only seeing my spouse in the driveway. We high five.",
            "I've been wearing the same underwear since Tuesday. That's not a joke, that's your schedule.",
            "I fell asleep on the toilet here. Best nap of my week. Four stars.");
        Add(-1, Feeling.Appreciated, null,
            "I could set my pants on fire and the only question would be if the order is done.",
            "I've had more affection from the shrink wrap.",
            "My ex ignored me too, but at least my ex was hot.",
            "A simple 'good job' would do. Or 'nice ass'. I'm not picky any more.",
            "You called me 'buddy' again. You don't know my name, do you? It's fine. It's not fine.");
        Add(-1, Feeling.Fun, null,
            "I've had more fun at the dentist. He at least buys me a numb face first.",
            "Two people farted in the break room today and it was the social event of the season.",
            "I'd call it a shithole, but holes have depth.",
            "I've started betting on which pallet leans first. I'm down forty bucks.",
            "The most action I get here is the hand dryer.");
        Add(-1, null, null,
            "If this is anonymous, kiss my ass. If it isn't, great job, boss, love the tie.",
            "I drew you a picture instead. It says more than I legally can.",
            "Is there a box for 'all of it'? There should be a box for 'all of it'.",
            "I wiped my hands on this form before I filled it in. You'll want to wash yours.",
            "Sorry about the stain. It's coffee. Let's say it's coffee.",
            "This place would drive a nun to drink. I know, because I was fine before.");
        Add(0, null, null,
            "Filled this in on the toilet. On the clock. We both know that's the best part of this job.",
            "Six out of ten. Would clock in again, mostly because of rent.",
            "I've got no complaints that wouldn't get me fired.",
            "Somebody in here smells like onions. I'm not saying who. It might be me.",
            "It pays, it's dry, and nobody has bitten me yet.",
            "This is fine. Said the dog, in the fire, holding this pen.",
            "I like about a third of you.",
            "The toilet paper here is see-through. Otherwise, solid operation.");
        Add(1, Feeling.Safe, null,
            "Nobody has dropped a damn thing on me all week. I feel like royalty.");
        Add(1, Feeling.Paid, null,
            "Got paid, paid the bills, had money left. I thought I'd stolen it.");
        Add(1, Feeling.Schedule, null,
            "I'm home so much my spouse asked if I could work more. That's on them, not on you.");
        Add(1, Feeling.Appreciated, null,
            "My boss said I kick ass. I'm getting it on a mug.");
        Add(1, Feeling.Fun, null,
            "I peed a little laughing today. No regrets. Clean-up on aisle two.");
        Add(1, null, null,
            "I love you guys. I've had one beer. It's still true.",
            "Best bunch of weirdos I've ever worked with. Don't change a damn thing.",
            "If you fire me I'm coming back anyway. I know where the door is.");
    }

    /// <summary>best / worst: the author's feelings. Lines already on another form of the same survey are avoided while there is a choice.</summary>
    public static string Pick(SurveyAuthor a, Feeling worst, float worstValue, Feeling best, float bestValue, bool scared, HashSet<string> used, Func<float> roll)
    {
        int mood = worstValue < SurveyRules.DisagreeUnder ? -1 : bestValue >= SurveyRules.AgreeAt ? 1 : 0;
        Feeling? about = mood < 0 ? worst : mood > 0 ? best : null;
        bool clue = roll() < (scared ? SurveyRules.ClueChanceScared : SurveyRules.ClueChance);
        for (int pass = 0; pass < 6; pass++)
        {
            bool wantClue = pass < 2 || pass == 3 ? clue : pass == 2 || pass == 4 ? !clue : false;
            bool strict = pass == 0 || pass == 2;      // about exactly this feeling first, then lines about anything
            bool fresh = pass < 3;
            var fits = new List<string>();
            foreach (var l in All)
            {
                if (l.Mood != mood || (l.Clue != null) != wantClue) continue;
                if (l.Clue != null && !l.Clue(a)) continue;
                if (l.About.HasValue ? l.About != about : strict && about.HasValue) continue;
                if (fresh && used != null && used.Contains(l.Text)) continue;
                fits.Add(l.Text);
            }
            if (fits.Count == 0) continue;
            string pick = fits[Math.Min(fits.Count - 1, (int)(roll() * fits.Count))];
            used?.Add(pick);
            return pick;
        }
        return "No comment. That's the comment.";
    }
}
