using UnityEngine;

namespace GameCore.Hud
{
    /// <summary>How big a payday is: under $10,000 the studio audience laughs, over it the register rings, $15,000 shows some wealth, $30,000 gets the band.</summary>
    public enum PaydaySize { Laugh, Fair, Rich, Huge }

    /// <summary>Every number and every word of the payday show (Mr Savage, 2026-12-27). No scene, no drawing, so it is tested on its own. The show is <see cref="PaydayShow"/>.</summary>
    public static class PaydayRules
    {
        public const int FairFrom = 10000, RichFrom = 15000, HugeFrom = 30000;

        public static PaydaySize Size(int amount) =>
            amount >= HugeFrom ? PaydaySize.Huge : amount >= RichFrom ? PaydaySize.Rich : amount >= FairFrom ? PaydaySize.Fair : PaydaySize.Laugh;

        /// <summary>Real seconds on screen. When more orders are waiting to be shown it is over sooner.</summary>
        public static float Seconds(PaydaySize size, bool othersWaiting) => size switch
        {
            PaydaySize.Huge => othersWaiting ? 5.5f : 8.2f,
            PaydaySize.Rich => othersWaiting ? 3.6f : 5.4f,
            PaydaySize.Fair => othersWaiting ? 2.8f : 4.2f,
            _ => othersWaiting ? 3.0f : 4.8f,
        };

        /// <summary>How long the number runs up from zero. A small sum does not run: it just drops.</summary>
        public static float CountSeconds(PaydaySize size) => size switch { PaydaySize.Huge => 1.8f, PaydaySize.Rich => 1.1f, PaydaySize.Fair => 0.7f, _ => 0f };

        public static int Shown(int amount, float seconds, PaydaySize size)
        {
            float full = CountSeconds(size);
            if (full <= 0f || seconds >= full) return amount;
            float left = 1f - Mathf.Clamp01(seconds / full);
            return (int)(amount * (1.0 - left * left * left));
        }

        public static string Money(int amount) => amount < 0 ? $"-${-(long)amount:N0}" : $"${amount:N0}";

        /// <summary>"for order OG1", "for orders OG1, OG2", or just how many when the list would get long.</summary>
        public static string For(string orders)
        {
            int n = string.IsNullOrEmpty(orders) ? 0 : orders.Split(',').Length;
            return n == 0 ? "" : n == 1 ? $"for order {orders}" : n <= 3 ? $"for orders {orders}" : $"for {n} orders";
        }

        public static int Bills(PaydaySize size) => size == PaydaySize.Huge ? 120 : size == PaydaySize.Rich ? 45 : 0;
        public static int Coins(PaydaySize size) => size == PaydaySize.Huge ? 110 : size == PaydaySize.Rich ? 45 : size == PaydaySize.Fair ? 14 : 1;

        public static string Headline(PaydaySize size) => size switch { PaydaySize.Huge => "PAYDAY!", PaydaySize.Rich => "NICE HAUL!", PaydaySize.Fair => "PAID", _ => "THAT'S IT?" };

        public static string[] Lines(PaydaySize size) => size switch
        {
            PaydaySize.Huge => new[]
            {
                "Somebody call the yacht guy.", "Put on the good hard hat.", "Accounting just fainted.", "Smells like overtime and victory.", "Tonight we eat the NAME BRAND ramen.",
                "The forklift wants a raise.", "Try to act like this happens all the time.",
            },
            PaydaySize.Rich => new[]
            {
                "Look at you, moneybags.", "That's a lot of vending machine burritos.", "The bank is smiling. It's unsettling.", "Go on, make it rain. Then sweep it up.", "Real money. We checked.",
                "Fancy coffee this week. ONE cup.",
            },
            PaydaySize.Fair => new[]
            {
                "Not bad. Not yacht, but not bad.", "The lights stay on.", "Respectable. Your mother would nod.", "Honest money for honest pallets.", "That covers the donuts.",
            },
            _ => new[]
            {
                "Don't spend it all in one place.", "The pallets were worth more.", "We found more in the break room couch.", "Did they pay in coupons?", "Even the rats are embarrassed for you.",
                "The driver tipped better than that.", "Congratulations on your lemonade stand.",
            },
        };

        /// <summary>A line of this size, never the same one twice in a row.</summary>
        public static int NextLine(int count, int last, float roll)
        {
            if (count <= 1) return 0;
            bool skip = last >= 0 && last < count;
            int i = Mathf.Clamp((int)(roll * (skip ? count - 1 : count)), 0, skip ? count - 2 : count - 1);
            return skip && i >= last ? i + 1 : i;
        }
    }
}
