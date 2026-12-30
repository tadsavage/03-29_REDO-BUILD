/// <summary>What people say when it burns (2026-12-26). A new joke = one line.</summary>
public static class FireLines
{
    public static readonly string[] Fight =
    {
        "Pull, aim, squeeze, pray!", "Not on my shift, you hot bastard!", "I watched the training video. TWICE.", "Eat foam!", "I've put out worse at my mother-in-law's!",
        "Somebody film this, I look great!", "Cover me! I don't know what that means here, but cover me!", "Die! Die! DIE!", "This is above my pay grade!",
    };
    public static readonly string[] Empty = { "It's empty! It's EMPTY!", "That's all she wrote!", "Who buys the small ones?!", "I'm out! Spit on it!" };
    public static readonly string[] Won = { "And THAT is how it's done.", "I want a raise and a cold beer.", "Employee of the damn century.", "I smell like barbecue. I am the barbecue.", "Hero? Yes. Write it down." };
    public static readonly string[] Out =
    {
        "I'm not dying for eighteen bucks an hour!", "Women, children and forklift drivers first!", "My sandwich is in there!", "Is this a paid break?", "I left my vape in there!",
        "Walk, don't run. RUN!", "Told them it smelled funny.", "Did anybody get the donuts out?", "If the time clock burns, I was here all week.", "Does this mean we go home?", "Somebody count us!",
        "I didn't do it. Nobody asked, but I didn't.", "Smells like overtime.",
    };
    public static readonly string[] Film =
    {
        "Worldstar!", "Hold on, I'm live.", "Burn, baby, burn.", "Closer... closer... oh that's GOOD.", "Hashtag Monday.", "Eleven likes already!", "Can it burn a bit to the left?",
        "This is the best day I ever had here.", "I hope it gets the time clock.", "Say hi to my followers!",
    };
    public static readonly string[] FiremenIn = { "Coming through! Mind the hose!", "Who parked a forklift in the fire lane?", "Evening, ladies. Where's the barbecue?", "Everybody back! This is not a show!" };
    public static readonly string[] FiremenOut =
    {
        "Next time, try an ashtray.", "You people have an extinguisher, right? RIGHT?", "The bill is in the mail.", "I've seen cleaner crack houses.", "We'll send you a calendar.", "Smells like somebody's lunch. And eyebrows.",
        "See you next month.",
    };
    public static readonly string[] FiremenLate = { "Oh. It's out. Still gotta bill you.", "You called us for THAT?", "Nice work. The fee's the same." };
    public static readonly string[] CleanerStart = { "I mop up ashes now. Great.", "Who had the bright idea with the cigarette?", "It's black. It's all black.", "That used to be a chair, I think." };
    public static readonly string[] CleanerDone = { "Good as new. If you squint.", "I coughed up a crayon.", "Done. Now somebody buy furniture.", "Next person who smokes in here eats the butt." };
    public static readonly string[] OfficeSmoke =
    {
        "No smoking? It's a suggestion.", "The sign says 'no smoking'. I'm SMOKING. Different tense.", "Nice office. Needs ash.", "They never use this room anyway.", "The boss can kiss my butt. This one.",
        "I can't read. Nobody can prove I can.", "Best view in the building.",
    };
    public static readonly string[] ShackSmoke = { "That sign's for visitors.", "I AM security.", "Report me. To me." };

    public static string Cause(FirePlace p, string who) => p switch
    {
        FirePlace.Roof => "A cooling unit caught fire.",
        FirePlace.Shop => "Something in the shop went up.",
        FirePlace.Wires => "Rats chewed through a wire.",
        FirePlace.Machine => "A forklift blew up.",
        _ => string.IsNullOrEmpty(who) ? "Somebody threw a cigarette in the wrong bin." : $"{who} threw a cigarette in the wrong bin.",
    };
}
