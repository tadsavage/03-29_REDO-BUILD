using System.Collections.Generic;
using UnityEngine;

/// <summary>What patrolling guards and their victims say. A new line = one more string. {0} = the worker's first name.</summary>
public static class GuardLines
{
    public static readonly string[] Trap = { "Speed trap. Act natural.", "Nobody speeds on my floor.", "Radar's hot. So am I in this vest.", "I calibrated this on a pigeon." };
    public static readonly string[] NothingCaught = { "Nobody. They know I'm here.", "Zero tickets. Fear works.", "A slow day. TOO slow." };
    public static readonly string[] Salute = { "Stay strong, soldier.", "At ease, barrier.", "Never moved. Never complained. Respect.", "Best employee in the building.", "You take the hits so we don't have to." };
    public static readonly string[] Look = { "Hmmm.", "Interesting. Very interesting.", "Nobody touch anything. This is evidence.", "Aha. A box. Just as I suspected." };
    public static readonly string[] WriteUp = { "Section 12: breathing without a vest.", "Smiling on company time. Noted.", "Boots: tied. Suspiciously tied.", "That's going in the report.", "How do you spell 'loitering'?", "Code 47: standing with intent.", "Shirt tucked in. Hiding something." };
    public static readonly string[] Smoke = { "Five minutes. Nobody saw me.", "Perimeter check. Yeah. That.", "I'm guarding this corner.", "Worst job I ever loved." };
    public static readonly string[] Caught = { "Uh... all clear here!", "Fire inspection! It passed.", "What smoke? That's fog.", "I was CONFISCATING it.", "Move along, nothing to smell here." };
    public static readonly string[] SmokedInPeace = { "Aaah. Back to protecting.", "Area secure.", "Same time in an hour." };
    public static readonly string[] Sniff = { "Somebody microwaved fish. WHO.", "Is anybody eating that?", "Smells like a crime. Or chili.", "I'll need to test this donut.", "This fridge has rights. I read them." };
    public static readonly string[] Twirl = { "Watch this.", "Ten years of practice.", "They teach you this at the academy.", "Check it out. Professional." };
    public static readonly string[] Dropped = { "...That was a drill.", "Nobody saw that.", "Gravity test. Passed.", "It does that.", "Tell nobody." };
    public static readonly string[] Creep = { "Shhh.", "Target in sight.", "I am the night. Even at noon.", "Silent. Like a panther.", "They'll never hear me." };
    public static readonly string[] Boo = { "AHA!", "FREEZE! ...Never mind.", "GOTCHA! Doing what? Your job?!", "I've been here the WHOLE time." };
    public static readonly string[] AllClear = { "Clear. For now.", "The pallets moved. I know they did.", "Too quiet back here.", "Nobody. That's how they get you." };
    public static readonly string[] Halt = { "HALT! Badge.", "You there! Papers!", "Hold it, {0}. If that IS your name.", "Badge. Slowly." };
    public static readonly string[] BadBadge = { "This photo is smiling. You're not.", "It says {0}. Convenient.", "Is this laminated at HOME?", "You blinked in this. Why?", "Fine. But I'm watching you, {0}." };
    public static readonly string[] Soda = { "Is that an UNREGISTERED beverage?", "Liquids! On MY floor!", "Step away from the soda.", "How many ounces is that? HOW MANY?" };
    public static readonly string[] Cone = { "Where did you get that cone?!", "That cone is government property. Probably.", "Hand over the cone. Nice and easy." };
    public static readonly string[] Taken = { "This goes to the lab.", "Evidence.", "You'll get it back after the trial.", "I'm doing this for your safety." };
    public static readonly string[] Logged = { "Evidence logged. Nobody drinks this. Except maybe me.", "Another one off the streets.", "Case closed." };

    public static readonly string[] Annoyed = { "Seriously? Again?", "I WORK here.", "You know me. We had lunch.", "Don't you have a gate to open?", "Go guard something.", "I've got forty cases to pick, Kojak.", "Real criminals are out there. Go find one.", "I'm telling HR. And your mother." };
    public static readonly string[] Speeding = { "It doesn't GO any faster!", "It's a forklift, not a Ferrari!", "Mail me the ticket!", "I'm late BECAUSE of you!", "Was that a hair dryer?!" };
    public static readonly string[] Startled = { "JESUS! Don't DO that!", "I almost dropped my... everything.", "What is WRONG with you?!", "My heart! My actual heart!" };
    public static readonly string[] MySoda = { "That was a two dollar soda!", "I'm THIRSTY, you animal!", "It's diet! IT'S DIET!", "I just got that!" };
    public static readonly string[] MyCone = { "I was MOVING it!", "It's a cone! We have fifty!", "It's not even mine!" };
    public static readonly string[] OnBreak = { "Dude. My BREAK.", "Get your nose out of my lunch.", "Can a person chew in peace?", "Did you just sniff my mug?" };
    public static readonly string[] Laugh = { "HA! Smooth.", "Ten out of ten.", "Somebody film that?", "Join the circus!" };

    private static readonly Queue<string> s_said = new();

    public static string Pick(string[] from, EmployeeIdentity about = null)
    {
        int n = Random.Range(0, from.Length);
        for (int i = 0; i < 6 && s_said.Contains(from[n]); i++) n = Random.Range(0, from.Length);       // not what was just said
        s_said.Enqueue(from[n]); if (s_said.Count > 14) s_said.Dequeue();
        string name = about != null && about.Record != null && !string.IsNullOrEmpty(about.Record.employeeName) ? about.Record.employeeName.Split(' ')[0] : "you";
        return from[n].Replace("{0}", name);
    }
}
