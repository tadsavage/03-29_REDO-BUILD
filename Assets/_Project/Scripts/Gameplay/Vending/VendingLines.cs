using System.Collections.Generic;

public enum VendingSay { Good, Favourite, Junk, SameAgain, Empty, Stuck, Freed, VanComing, WatchGood, WatchJunk, Vendor }

/// <summary>What people say at and about the vending machine (2026-12-24). One more line = one more string.</summary>
public static class VendingLines
{
    private static readonly Dictionary<VendingSay, string[]> s_lines = new()
    {
        [VendingSay.Good] = new[] { "Actual food. In THIS building.", "This has a vegetable in it. I saw it move. No, it's just crisp.", "Okay, who's sleeping with the vending guy? Keep going.",
            "I'd marry this snack. My wife would understand.", "Somebody up there loves us.", "Fresh! I checked the date twice. Then I checked the year." },
        [VendingSay.Favourite] = new[] { "YES. My favorite. Nobody talk to me.", "Come to daddy.", "They have it! They finally have it!", "This is the only relationship I need.", "I'm not crying. Shut up. Eat your own." },
        [VendingSay.Junk] = new[] { "Mmm. Tastes like budget cuts.", "The first ingredient is 'color'.", "My doctor is going to hit me.", "It's food the way a pallet is furniture.",
            "Six bucks for this? The boss is robbing us one snack at a time.", "This expired in spirit.", "I can feel my arteries filing a complaint." },
        [VendingSay.SameAgain] = new[] { "This again. We should get a joint bank account.", "Same thing as yesterday. Like the job.", "I'm forty percent this snack by now.", "Variety is the spice of... somewhere else." },
        [VendingSay.Empty] = new[] { "Empty. Just like my paycheck.", "It's a refrigerator full of light. Great.", "Sold out? What am I supposed to eat, Kevin?", "Not one lousy peanut.", "An empty vending machine is how it starts. Then come the riots." },
        [VendingSay.Stuck] = new[] { "Oh, you did NOT.", "Drop it. DROP IT.", "I paid for that, you glass-faced thief!", "It's hanging there. It's mocking me." },
        [VendingSay.Freed] = new[] { "And stay down.", "That's how my dad fixed the TV.", "Violence: one. Machine: nothing." },
        [VendingSay.VanComing] = new[] { "Snack van! SNACK VAN!", "The vending guy's here! Act normal!", "I'd know that van anywhere.", "He's here! Everybody look hungry!", "Drop everything. Not the pallet. Everything else." },
        [VendingSay.WatchGood] = new[] { "Is that... real bread?", "Oh, he's got the good stuff.", "Slower. Put it in slower.", "I take back half of what I said about management." },
        [VendingSay.WatchJunk] = new[] { "Boo! BOO!", "More of that garbage? Really?", "I've seen better food in a sink.", "Does he have anything that used to be alive?" },
        [VendingSay.Vendor] = new[] { "Don't crowd the snacks, folks.", "Hands off till I close the door.", "I just drive the van. Blame your boss.", "Who's been kicking it again?", "Every place has one licker. Which one of you is it?" },
    };

    public static IEnumerable<string> All { get { foreach (var l in s_lines.Values) foreach (var s in l) yield return s; } }
    public static string[] Of(VendingSay what) => s_lines[what];
    public static string Pick(VendingSay what) { var l = s_lines[what]; return l[UnityEngine.Random.Range(0, l.Length)]; }
}
