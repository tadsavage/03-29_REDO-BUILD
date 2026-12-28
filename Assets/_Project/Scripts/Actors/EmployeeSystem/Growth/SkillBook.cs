using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;

/// <summary>One skill. "{5}" in the text means 5 for every point in it.</summary>
public sealed class Skill { public string id, name, icon, text, joke; public int max, index; public bool later; public SkillTree tree; }

public sealed class SkillTree
{
    public readonly string id, name; public readonly Color color; public readonly int columns; public readonly Skill[] skills;
    public SkillTree(string id, string name, Color color, int columns, params Skill[] skills)
    {
        this.id = id; this.name = name; this.color = color; this.columns = columns; this.skills = skills;
        for (int i = 0; i < skills.Length; i++) { skills[i].tree = this; skills[i].index = i; skills[i].id = id + "." + skills[i].id; }
    }
}

/// <summary>
/// The skills there are and what opens what (2026-12-25). A tree is columns of three; a skill opens when the one above it is FULL (the yellow line in the window).
/// Texts, icons and colours come from docs/Skills_Design/data.js.
/// </summary>
public static class SkillBook
{
    private static Skill S(string id, string name, string icon, int max, string text, string joke, bool later = false) => new() { id = id, name = name, icon = icon, max = max, text = text, joke = joke, later = later };

    public static IReadOnlyList<SkillTree> All { get; } = new[]
    {
        new SkillTree("basics", "Warehouse Basics", new Color32(92, 155, 196, 255), 3,
            S("quick_feet", "Quick Feet", "shoe", 3, "Walks {5}% faster.", "Walks like the coffee is free."),
            S("safety_nerd", "Safety Nerd", "hat", 3, "Accident risk fills {10}% slower.", "Reads the handbook. For fun."),
            S("everybodys_friend", "Everybody's Friend", "heart", 3, "Likability +{8}.", "Remembers your birthday. And your dog's."),
            S("coffee_powered", "Coffee Powered", "coffee", 2, "Gets tired {10}% slower, and {1} more coffee a shift still helps.", "Runs on black coffee and spite."),
            S("janitors_best_friend", "Janitor's Best Friend", "broom", 2, "Cleans up {2} messes a shift on the way past.", "Cannot walk past a puddle."),
            S("hype_man", "Hype Man", "horn", 2, "Every truck finished: coworkers within 10 m work {4}% faster for half an hour.", "WOOOOO! PALLETS!"),
            S("self_starter", "Self-Starter", "next", 1, "With nothing to do in their job, helps out in another job they know.", "Allergic to standing around.", later: true),
            S("plumbers_buddy", "Plumber's Buddy", "plunger", 1, "Clears 6 out of 10 clogs without the plumber.", "Knows how to jiggle the handle."),
            S("born_leader", "Born Leader", "crown", 1, "Coworkers within 10 m work 5% faster.", "People just follow. Even to the restroom.")),
        new SkillTree("sel", "Order Selector", new Color32(240, 126, 45, 255), 2,
            S("pedal_down", "Pedal Down", "bolt", 3, "Pallet jack drives {5}% faster.", "Has never seen the brake."),
            S("fast_hands", "Fast Hands", "box", 3, "Picks cases {5}% faster.", "You blink, the pallet is done."),
            S("eagle_eye", "Eagle Eye", "eye", 3, "{20}% fewer mispicks.", "Reads barcodes with the naked eye."),
            S("strong_back", "Strong Back", "arm", 2, "Picking tires them {10}% less.", "Lifts with the legs. Mostly."),
            S("wrap_star", "Wrap Star", "wrap", 2, "Wraps pallets {25}% faster.", "Two laps, one spin, no regrets."),
            S("hot_streak", "Hot Streak", "flame", 1, "After 3 pallets without a mistake: 10% faster until the next break.", "Do not talk to them right now.")),
        new SkillTree("reach", "Reach Truck Operator", new Color32(76, 150, 214, 255), 2,
            S("heavy_foot", "Heavy Foot", "bolt", 3, "Reach truck drives {5}% faster.", "Zero hesitation. Some screaming."),
            S("high_rise", "High Rise", "lift", 3, "Forks go up and down {8}% faster.", "Top level? Already there."),
            S("slick_willy", "Slick Willy", "slick", 3, "Their truck takes {15}% less damage.", "Parks it in a phone booth."),
            S("light_on_the_pedal", "Light on the Pedal", "battery", 2, "Battery lasts {10}% longer.", "Coasts on charm."),
            S("snip_snip", "Snip Snip", "snip", 2, "Cuts the plastic wrap {25}% faster.", "Owns a knife with a name."),
            S("never_drives_empty", "Never Drives Empty", "loop", 1, "Always takes the closest job next.", "Hates the way back.")),
        new SkillTree("dock", "Dock Stocker Operator", new Color32(150, 110, 220, 255), 2,
            S("dock_whisperer", "Dock Whisperer", "truck", 3, "Empties trailers {5}% faster.", "Talks to the dock plate. It listens."),
            S("pallet_tetris_master", "Pallet Tetris Master", "blocks", 3, "Loads trailers {5}% faster.", "Waits all day for the long piece."),
            S("easy_on_the_machine", "Easy on the Machine", "slick", 3, "Their machine takes {15}% less damage.", "Says sorry to the bumper."),
            S("hurry_up_offense", "Hurry-Up Offense", "clock", 2, "{8}% faster when a truck is due out within the hour.", "Two-minute drill, every hour."),
            S("light_on_the_pedal", "Light on the Pedal", "battery", 2, "Battery lasts {10}% longer.", "Coasts on charm."),
            S("the_driver_likes_them", "The Driver Likes Them", "shake", 1, "Once a day a late truck they loaded gets 30 minutes extra before the fine.", "Brings the driver a donut.")),
        new SkillTree("recv", "Receiver", new Color32(70, 190, 115, 255), 2,
            S("fast_scanner", "Fast Scanner", "scan", 3, "Checks pallets in {5}% faster.", "Beep. Beep. Beep. Beep."),
            S("damage_detective", "Damage Detective", "eye", 3, "{2} in 100 pallets: finds damage the vendor pays for ($150).", "CSI: Aisle 3."),
            S("code_date_hawk", "Code-Date Hawk", "cal", 3, "Dated stock they receive keeps {1} day longer: they send back the old stuff.", "Smells Tuesday on a yogurt."),
            S("clipboard_sprint", "Clipboard Sprint", "shoe", 2, "{10}% less walking time between pallets.", "Paperwork at a jog."),
            S("nose_for_rats", "Nose for Rats", "rat", 2, "{25}% less chance that rats move in.", "\"That box just moved.\""),
            S("golden_stamp", "Golden Stamp", "stamp", 1, "Vendors trust the count: purchase orders cost 1% less.", "Nobody argues with the stamp.")),
    };

    private static readonly Dictionary<string, Skill> s_byId = Index();
    private static Dictionary<string, Skill> Index() { var d = new Dictionary<string, Skill>(); foreach (var t in All) foreach (var s in t.skills) d[s.id] = s; return d; }

    private static string TreeOf(EmployeeRole role) => role switch
    {
        EmployeeRole.OrderSelector => "sel", EmployeeRole.ReachTruckOperator => "reach", EmployeeRole.DockStockerOperator => "dock", EmployeeRole.Receiver => "recv", _ => null,
    };

    /// <summary>Warehouse Basics, then the tree of their job when it has one.</summary>
    public static IReadOnlyList<SkillTree> For(EmployeeRole role)
    {
        var l = new List<SkillTree> { All[0] }; string job = TreeOf(role);
        foreach (var t in All) if (t.id == job) l.Add(t);
        return l;
    }

    public static Skill Get(string id) => id != null && s_byId.TryGetValue(id, out var s) ? s : null;
    public static Skill Above(Skill s) => s.index < s.tree.columns ? null : s.tree.skills[s.index - s.tree.columns];
    public static Skill Below(Skill s) => s.index + s.tree.columns < s.tree.skills.Length ? s.tree.skills[s.index + s.tree.columns] : null;

    private static SkillRank Entry(EmployeeGrowth g, string id) { if (g?.skills != null) foreach (var x in g.skills) if (x.id == id) return x; return null; }
    public static int Rank(EmployeeGrowth g, string id) => Entry(g, id)?.n ?? 0;
    public static int Spent(EmployeeGrowth g) { int n = 0; if (g?.skills != null) foreach (var x in g.skills) n += x.n; return n; }
    /// <summary>One point for each level gained: a new hire at level 1 has none, the first comes at level 2 (Mr Savage, 2026-12-26). What somebody has learned already stays.</summary>
    public static int Left(EmployeeGrowth g, int level) => Mathf.Max(0, Mathf.Clamp(level, 1, GrowthRules.Top) - 1 - Spent(g));

    public static bool IsOpen(EmployeeGrowth g, Skill s) { var a = Above(s); return a == null || Rank(g, a.id) >= a.max; }

    /// <summary>Why no point can go in here now, null = it can.</summary>
    public static string WhyNot(EmployeeGrowth g, int level, Skill s) =>
        s.later ? "Not available yet." : Rank(g, s.id) >= s.max ? "Full." : !IsOpen(g, s) ? $"First fill {Above(s).name}." : Left(g, level) <= 0 ? "No points left." : null;

    public static bool Spend(EmployeeGrowth g, int level, string id)
    {
        var s = Get(id);
        if (s == null || WhyNot(g, level, s) != null) return false;
        var e = Entry(g, id);
        if (e == null) g.skills.Add(e = new SkillRank { id = id });
        e.n++;
        return true;
    }

    /// <summary>Not while the skill below it has points: that one stands on this one being full.</summary>
    public static bool TakeBack(EmployeeGrowth g, string id)
    {
        var s = Get(id); var e = Entry(g, id);
        if (s == null || e == null || e.n <= 0) return false;
        var b = Below(s);
        if (b != null && Rank(g, b.id) > 0) return false;
        if (--e.n == 0) g.skills.Remove(e);
        return true;
    }

    public static void Retrain(EmployeeGrowth g) => g.skills.Clear();

    /// <summary>What is learned now, to go back to later with <see cref="Restore"/>.</summary>
    public static List<SkillRank> Copy(EmployeeGrowth g)
    {
        var l = new List<SkillRank>();
        if (g?.skills != null) foreach (var x in g.skills) l.Add(new SkillRank { id = x.id, n = x.n });
        return l;
    }
    /// <summary>Back to an earlier <see cref="Copy"/>: points placed since then are free again.</summary>
    public static void Restore(EmployeeGrowth g, List<SkillRank> then) { g.skills.Clear(); foreach (var x in then) g.skills.Add(new SkillRank { id = x.id, n = x.n }); }

    public static string Describe(Skill s, int ranks) => Regex.Replace(s.text, @"\{(\d+)\}", m => (int.Parse(m.Groups[1].Value) * ranks).ToString());
}
