using System.Collections.Generic;
using UnityEngine;

/// <summary>Everything the Boss File says (a new joke = one more line in a list). No numbers are decided here.</summary>
public static class BossLines
{
    public const string NoTrend = "One day of data. That's not a trend, that's a Tuesday.\nCome back tomorrow.";

    public static string MeatSub(BossFacts f) => f.day < 3 ? "Still looking for the light switch." : f.day < 10 ? "You know where the bathroom is now." : f.day < 30 ? "They have stopped asking who you are." : "You are part of the furniture.";
    public static string PotatoSub(BossFacts f) => f.record.incidents == 0 ? "Suspiciously clean. We are watching you." : f.record.incidents < 5 ? "Audited by nobody, believed by everybody." : "Exhibit A.";

    public static string Respect(float v) => v < 25 ? "They call you \"that guy\"." : v < 45 ? "They nod. Sometimes." : v < 60 ? "They laugh at your jokes. Politely." : v < 80 ? "They'd help you move a couch." : "They'd take a pallet for you.";
    public static string Fear(float v) => v < 15 ? "A golden retriever with keys." : v < 35 ? "They sit up when you walk in." : v < 60 ? "The break room goes quiet." : v < 80 ? "People hide in the freezer." : "Even the rats clock in on time.";

    public static string Grade(string g) => g switch
    {
        "A+" => "Suspicious. Did you write this yourself?", "A" => "Frame it. Hang it in the bathroom.", "B" => "Better than the last guy. Low bar.",
        "C" => "Perfectly average. Like the coffee.", "D" => "D is for \"Do you even work here?\"", _ => "F is for forklift. And for you."
    };

    public static string Streak(int days) => days == 0 ? "Nice going." : days < 3 ? "Don't get cocky." : days < 7 ? "Who took your keys?" : "We're as shocked as you.";

    public static string ThreatName(int v) => v < 10 ? "House Trained" : v < 25 ? "Mildly Concerning" : v < 45 ? "Hide The Keys" : v < 70 ? "OSHA Has Questions" : "Call A Lawyer";

    public static string Hr(BossFacts f, int i)
    {
        if (i == 0) return "HR has not commented yet.";
        var l = new List<string>
        {
            "\"No comment.\" Then a long sigh.", "\"Is this being recorded?\"", "\"We have a folder. The folder has a folder.\"", "\"Legally, I have to say 'great leader'.\"",
            "\"Which time?\"", "\"I work remote now. Because of this.\"", "\"Everything is fine. Please stop asking.\"",
        };
        if (f.record.incidents > 0) l.Add("\"The rack filed a complaint too.\"");
        if (f.record.firesStarted > 0) l.Add("\"The fire department knows our coffee order.\"");
        if (f.record.caughtUnwashed > 0) l.Add("\"We ordered a second soap dispenser. For the boss.\"");
        if (f.record.peopleFired > 0) l.Add("\"I just learned their names, too.\"");
        if (f.record.pizzasBought > 0) l.Add("\"The pizza was good. I'll give them that.\"");
        return l[(i * 5 + f.day) % l.Count];
    }

    public static string[] Damage(int v) => v == 0 ? new[] { "Not a scratch. Have you even driven it?", "Insurance sent a thank you card." }
        : new[] { "It was like that when I got here.", "Think of it as redecorating.", $"That's {Mathf.Max(1, v / 6)} lunches!" };
    public static string[] Forklifts(int v) => v == 0 ? new[] { "They're still scared of you.", "Give it time." } : new[] { "It knew the risks.", "It's on a farm now. Upstate.", "Press F." };
    public static string[] Fires(int v) => v == 0 ? new[] { "Only you can prevent you.", "Smokey is proud." } : new[] { "Free heating!", "The marshmallows were NOT planned.", "It's called team warming." };
    public static string[] Hands(int v) => v == 0 ? new[] { "Clean hands. Or nobody was looking.", "We checked the soap." } : new[] { "It was only number one!", "That's how you build immunity.", "Fist bumps only." };
    public static string[] Pizza(int v) => v == 0 ? new[] { "Zero. ZERO. Cheap ass.", "The crew remembers." } : new[] { "Instead of a raise. Classic.", "Pineapple was a mistake.", "Morale tastes like pepperoni." };
    public static string[] Fired(int v) => v == 0 ? new[] { "Nobody. You big softie.", "Dave is pushing it, though." } : new[] { "It's not you, it's... no, it's you.", "They took a stapler.", "\"Pursuing other opportunities.\"" };

    /// <summary>The boss's own version of events. Adds up to 100.</summary>
    public static List<(string name, int share, Color color)> Blame(BossFacts f)
    {
        int me = f.record.incidents == 0 ? 0 : Mathf.Min(1 + f.record.incidents / 5, 4);
        return new List<(string, int, Color)>
        {
            ("The rack jumped out", 46, BossFileView.Blue), ("Gravity", 23, BossFileView.Violet), ("The last shift", 18, BossFileView.Gold), ("Dave", 13 - me, BossFileView.Green), ("The boss", me, BossFileView.Red),
        };
    }
}
