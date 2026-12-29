using UnityEngine;

/// <summary>What people say about bathrooms, puddles and cleaning (2026-12-24). A new line = one line here. {who} = whoever did it.</summary>
public static class SanitationLines
{
    public static string Pick(string[] of) => of[Random.Range(0, of.Length)];

    public static readonly string[] Dingy =
    {
        "I touched nothing. NOTHING.", "Something in there moved.", "I hovered. My legs are shaking.", "Who draws that well with a pen?",
        "The wall says call Debbie. Poor Debbie.", "I need a shower after that.", "The seat was warm AND wet.", "I've seen gas stations cry less.",
        "There's one sheet of paper. We share it.", "I held my breath for four minutes.",
    };
    public static readonly string[] Executive =
    {
        "It washed me. I feel seen.", "I may never go at home again.", "He handed me a towel. A WARM towel.", "I smell like a rich man's car.",
        "The bidet and I are in love.", "My butt has never been treated better.", "Marble. For pooping. What a country.", "I tipped him my lunch money.",
    };
    public static readonly string[] InLine =
    {
        "Hurry up in there!", "I'm crossing my legs here.", "Is he reading a book?", "It's a code brown, people.", "Some of us had chili.", "I'm about to make a decision.",
        "Knock knock. Seriously.",
    };
    public static readonly string[] Occupied =
    {
        "OCCUPIED!", "Somebody's in here!", "Give me a minute! Or ten!", "Boss? Is that you? Go away!", "Come back with a plunger!", "I'm on my break! Legally!",
    };
    public static readonly string[] CannotWait = { "Forget it. I'll hold it.", "Too late to matter now.", "I'm going to sweat it out." };
    public static readonly string[] NoWash = { "{who} did NOT wash their hands.", "Dry hands, {who}? Really?", "Remind me not to shake hands with {who}.", "{who} just walked right past the sink." };
    public static readonly string[] Bush =
    {
        "Nobody look over here.", "This bush and I are friends now.", "We ship millions and I pee on a shrub.", "I think that was poison ivy.", "The squirrel is judging me.",
        "A toilet. That's all I ask.", "Windy today. Bad idea.",
    };
    public static readonly string[] Clogged =
    {
        "Uh... it's coming back up.", "Nobody go in there. Nobody.", "It was like that when I got here!", "I regret the burrito.", "Abort! ABORT!", "That was not all me.",
    };
    public static readonly string[] Stepped =
    {
        "Oh God. It's in my sock.", "That's not mud. THAT'S NOT MUD.", "I'm burning these boots.", "It's warm. Why is it WARM?", "I'm walking in {who}'s lunch.",
        "I quit. No I don't. But I want to.", "It splashed. It SPLASHED.", "Who did this? {who}!", "I just had these cleaned!",
    };
    public static readonly string[] Shine = { "Look at those shoes! I can see my nose in them.", "Shiny boots. I'm the boss now.", "He called me sir." };
    public static readonly string[] AttendantOffer =
    {
        "Minty Julep or New Forklift, sir?", "Fresh towel?", "A mint? You need a mint.", "Stinky Strawberry. Trust me. Take two.", "Those boots have seen things. Sit.", "A freshener. For the next guy's sake.",
    };
    public static readonly string[] AttendantAlone =
    {
        "Air fresheners! Get 'em before you go!", "I've smelled things, man.", "Shoe shine! Boots too!", "Slow day. Thank God.",
        // Zach, being no help at all (Mr Savage, 2026-12-29: 30 weird ones)
        "My dad doesn't get any of my jokes. He laughs, but he doesn't understand them. He's just laughing because everybody else is.",   // Mr Savage's own
        "Tigers love pepper. They hate cinnamon.",   // Mr Savage's own
        "I'd rob a funeral home for you.",   // Mr Savage's own
        "Is your middle name Honeybaked?",   // Mr Savage's own
        "I would start a revolution, but I just bought a hammock.",   // Mr Savage's own
        "I've been in here since 2019. What year did you think it was?",
        "I named the hand dryer Linda. Linda's been distant lately.",
        "Your left kidney sounds healthy. Don't ask how I know.",
        "I keep a list of who doesn't flush. It's laminated.",
        "Do you want to see my collection of other people's buttons?",
        "I was a mime for six years. I don't want to talk about it.",
        "Sometimes I wear the plunger as a hat. For morale.",
        "The third stall knows what you did.",
        "My wife left me for a urinal cake salesman. Good benefits.",
        "I've already picked out your eulogy. It's short.",
        "That mint has been in my sock since lunch. Still want it?",
        "I smelled your coworker's future. It isn't good.",
        "If you hear scratching in the wall, that's my roommate.",
        "I'm legally not allowed within fifty feet of a petting zoo.",
        "You have very washable hands. I mean that.",
        "I practise your signature when it's slow.",
        "This isn't my bow tie. I don't know whose it is.",
        "I once held a towel for a ghost. He didn't tip either.",
        "I put your name in my will. You get the plunger.",
        "Want to hear me gargle the national anthem?",
        "I've got a ferret in my jacket. He's off duty.",
        "The soap is mostly soap today.",
        "I timed you. We need to talk about fibre.",
        "My therapist said to stop following people to the sink. So I wait here.",
        "I can tell what you had for breakfast. It was a mistake.",
        "Some nights I flush them all at once and conduct.",
        "I'm not saying I live in the ceiling. I'm saying don't look up.",
        "Is it weird that I miss you when you hold it?",
        "Grandma's ashes are in the air freshener. Spray responsibly.",
        "I sold one of those toilets. Don't tell the boss. Oh. Hi, boss.",
    };
    public static readonly string[] CleanerStart = { "Ladies and gentlemen, the professional is here.", "I have a degree, you know.", "What did you people EAT?", "Stand back. I've seen worse.", "Every. Single. Week." };
    public static readonly string[] Unblocked = { "Got it! Don't ask what it was.", "It was a sock. Why was it a sock?", "And... it's going down. Beautiful.", "That's a whole roll of paper." };
    public static readonly string[] CleanerDone = { "Good as new. Don't lick it.", "Clean. Until lunch.", "You're welcome.", "Spotless. Now wipe your feet." };
    public static readonly string[] PlumberStart = { "Yep. That's a toilet.", "Oof. Six hundred bucks. At least.", "Who's got the biggest boots here?" };
    public static readonly string[] PlumberDone = { "There's your problem. And your bill.", "Tell them: ONLY paper.", "See you next week." };
}
