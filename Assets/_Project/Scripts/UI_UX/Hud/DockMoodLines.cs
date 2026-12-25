using System.Collections.Generic;

namespace GameCore.Hud
{
    /// <summary>What is behind an effect on the living side dock.</summary>
    public enum DockCause { None, Cash, CashBack, Morale, Fireman, Marshmallows, Happy, Payday, Weather, Fireflies }

    /// <summary>
    /// The words of the hover tooltips on the living side dock (Mr Savage, 2026-12-25: snide and campy, but it must be plain what drives the
    /// effect). Each tooltip is three parts: a headline that NAMES the cause, a quip, and the facts with what makes it stop.
    /// A new joke = one more line in a list. No scene, tested on its own.
    /// </summary>
    public static class DockMoodLines
    {
        /// <param name="level">Heat 1-3 for Cash, smoke 1-2 for Morale; ignored by the rest.</param>
        public static string Title(DockCause c, int level) => c switch
        {
            DockCause.Cash => level >= 3 ? "YOU'RE BROKE, DUMMY!" : level == 2 ? "CASH IS GETTING LOW, DUMMY!" : "WATCH YOUR CASH, DUMMY!",
            DockCause.CashBack => "CASH IS BACK UP. PSSSHHH.",
            DockCause.Morale => level >= 2 ? "YOUR CREW HATES IT HERE, DUMMY!" : "FIX YOUR MORALE, DUMMY!",
            DockCause.Fireman => "NO CASH AND NO MORALE!",
            DockCause.Marshmallows => "BROKE, BUT THE CREW IS HAPPY",
            DockCause.Happy => "THE CREW IS HAPPY. WEIRD.",
            DockCause.Payday => "PAYDAY, BABY!",
            DockCause.Weather => "MORALE IS BACK UP!",
            DockCause.Fireflies => "A PERFECT NIGHT",
            _ => "",
        };

        static readonly string[] Cash1 =
        {
            "That warm glow? That's not ambiance, sweetheart. That's your savings leaving.",
            "It's not a mood light. It's a mood: panic.",
            "Your wallet is running a fever. Have you tried making money?",
            "Feeling toasty? That's what poor feels like.",
        };
        static readonly string[] Cash2 =
        {
            "Sparks! And not the romantic kind. Your bank account is grinding metal.",
            "The accountant has started bringing marshmallows to meetings.",
            "Ooh, pretty sparks! Said nobody with a budget.",
            "You're one fancy vending machine away from living in a trailer. The dock kind.",
        };
        static readonly string[] Cash3 =
        {
            "No, the equipment is not on fire, dummy. Your bank account is.",
            "Stop, drop and INVOICE somebody!",
            "Put the extinguisher down, hero. It doesn't work on debt.",
            "This is fine. Everything is fine. The bank would like a word.",
            "Burning through cash isn't supposed to be a visual effect, darling.",
        };
        static readonly string[] BackUp =
        {
            "That hiss is just your bank account having a cold shower.",
            "It's only steam. Look at you, almost solvent!",
            "Crisis averted. Do try not to celebrate by buying something.",
        };
        static readonly string[] Morale1 =
        {
            "That's not the grill, genius. That's your crew, quietly smoldering.",
            "Where there's smoke, there's somebody updating a resume.",
            "Nobody burned the popcorn. You burned the people.",
            "They're not on a smoke break. They ARE the smoke break.",
        };
        static readonly string[] Morale2 =
        {
            "Black smoke. When it turns white they've elected a new boss.",
            "Hell called. It wants its working conditions back.",
            "Your crew is so burned out it's coming through the woodwork.",
            "Somebody wrote your name on the punching bag. We don't even own a punching bag.",
        };
        static readonly string[] Fire =
        {
            "The fire department knows you by first name now. It isn't a compliment.",
            "He can put out the flames, honey. He can't put out your management style.",
            "Congratulations, you've achieved both kinds of dumpster fire.",
        };
        static readonly string[] Mallow =
        {
            "You can't afford lunch, so they're toasting it over your finances.",
            "Your money's on fire and they brought snacks. Marry this crew.",
            "Rome burned with a fiddle. You get a guy with a stick.",
        };
        static readonly string[] Joy =
        {
            "People smiling at work. Should we call somebody?",
            "Fabulous! It's practically a parade in here. Don't ruin it.",
            "Whatever you're doing, keep doing it. Unless it's in the coffee.",
        };
        static readonly string[] Coins =
        {
            "Cha-CHING! Try not to blow it all on potted plants.",
            "It's raining money! Hallelujah! Get a bucket, dummy!",
            "Look who can finally afford the good toilet paper.",
        };
        static readonly string[] Sky =
        {
            "The storm has passed. The crew has decided to let you live.",
            "A rainbow! In a warehouse! Somebody pinch the forklift.",
            "They forgave you. Don't let it go to your head, it's crowded in there.",
        };
        static readonly string[] Bugs =
        {
            "Every order out on time, and nature sent little lights. Don't get used to it.",
            "Relax, they're fireflies. For once nothing's actually on fire.",
            "Glowing bugs for a glowing report. Who ARE you?",
        };
        static readonly string[] Nothing = { "" };

        public static IReadOnlyList<string> Quips(DockCause c, int level) => c switch
        {
            DockCause.Cash => level >= 3 ? Cash3 : level == 2 ? Cash2 : Cash1,
            DockCause.CashBack => BackUp,
            DockCause.Morale => level >= 2 ? Morale2 : Morale1,
            DockCause.Fireman => Fire,
            DockCause.Marshmallows => Mallow,
            DockCause.Happy => Joy,
            DockCause.Payday => Coins,
            DockCause.Weather => Sky,
            DockCause.Fireflies => Bugs,
            _ => Nothing,
        };

        /// <summary>The plain truth under the joke: the number that drives it and when it stops.</summary>
        public static string CashFact(int cash, int level)
        {
            string s = $"Cash: {Money(cash)}. ";
            if (level >= 3) s += $"The flames go out at {Out(3)}. ";
            else if (level == 2) s += $"The sparks stop at {Out(2)}. ";
            return s + $"The glow is gone at {Out(1)}. Ship orders, spend less.";
        }
        static string Out(int level) => Money(DockMoodRules.HeatBelow[level - 1] + DockMoodRules.CashMargin);

        public static string MoraleFact(float morale, int level) =>
            $"Crew morale: {morale:0} of 100. " + (level >= 2 ? $"The black smoke thins at {DockMoodRules.SmokeBelow[1] + DockMoodRules.MoraleMargin:0}. " : "")
            + $"The smoke clears at {DockMoodRules.SmokeBelow[0] + DockMoodRules.MoraleMargin:0}.";

        /// <summary>The crew's lowest feeling, and what to do about it.</summary>
        public static string Gripe(Feeling worst) => "Biggest gripe: " + worst switch
        {
            Feeling.Safe => "they don't feel safe. Give them their breaks and stop the accidents.",
            Feeling.Paid => "the pay. Raise some wages, Scrooge.",
            Feeling.Schedule => "their hours. Less overtime, steadier shifts.",
            Feeling.Appreciated => "nobody appreciates them. Try Staff > Treats.",
            _ => "it's no fun here. A break room and on-time orders help.",
        };

        public static string Money(int v) => v < 0 ? $"-${-(long)v:N0}" : $"${v:N0}";
    }
}
