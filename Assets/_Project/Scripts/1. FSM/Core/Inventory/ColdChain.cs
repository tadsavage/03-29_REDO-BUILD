namespace GameCore.Inventory
{
    /// <summary>Produce has to stay between 32 and 41 F (Mr Savage, 2026-12-29). Time outside adds up on each pallet, warm and cold apart, and is never
    /// given back. After <see cref="Limit"/> game hours on one side the pallet is lost: rotted (too warm) or frozen (too cold). Pure, tested.</summary>
    public static class ColdChain
    {
        public const float Ideal = 36f, Low = 32f, High = 41f;
        public const float Limit = 4f;                       // game hours on one side
        public const int CheckMinutes = 10;
        public const string Range = "32 to 41 F";

        public static bool Needs(Commodity c) => c == Commodity.Produce;

        /// <summary>+1 too warm, -1 too cold, 0 fine. A whole degree counts: the room shows whole degrees.</summary>
        public static int Side(float temp) => temp >= High + 0.5f ? 1 : temp <= Low - 0.5f ? -1 : 0;

        public static void Count(float temp, float hours, ref float warm, ref float cold)
        {
            int side = Side(temp);
            if (side > 0) warm += hours;
            else if (side < 0) cold += hours;
        }

        public static bool Rots(float warm) => warm >= Limit - 0.001f;
        public static bool Freezes(float cold) => cold >= Limit - 0.001f;
        public static bool Frozen(float warm, float cold) => Freezes(cold) && cold >= warm;

        /// <summary>Why it is lost, for the pallet card. Null while it is not.</summary>
        public static string Verdict(float warm, float cold) =>
            Frozen(warm, cold) ? $"Stayed outside its temperature zone ({Range}) for {cold:0.#} hours: too cold. Freezer rot."
            : Rots(warm) ? $"Stayed outside its temperature zone ({Range}) for {warm:0.#} hours: too warm. Rotted."
            : null;

        /// <summary>For a good pallet: where it stands now.</summary>
        public static string CardLine(float temp, float warm, float cold)
        {
            float worst = warm > cold ? warm : cold;
            string now = Side(temp) > 0 ? "TOO WARM" : Side(temp) < 0 ? "TOO COLD" : "good";
            return $"Keep {Range}. Here: {temp:0} F, {now}" + (worst > 0.05f ? $". Out of range {worst:0.#} of {Limit:0} h" : "");
        }
    }
}
