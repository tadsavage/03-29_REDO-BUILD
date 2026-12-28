/// <summary>What Furgy, Uncle Tug's corgi, does and when (2026-12-27). Numbers only, tested.</summary>
public static class TugDogRules
{
    public enum Doing { Nap, Walk, Sniff, Sit, Bark, Greet, Dodge }

    /// <summary>Real seconds between two rounds of barking, whatever the game speed: nobody wants a dog that never stops.</summary>
    public const float BarkPause = 20f;
    public const float BarkRange = 16f, DodgeRange = 5.5f, GreetRange = 22f, GreetAgain = 90f;
    public const float Trot = 1.5f, Run = 4.2f;

    public static bool MayBark(float now, float last, float distance, bool moving) => moving && distance <= BarkRange && now - last >= BarkPause;
    /// <summary>Steps aside for anything that rolls, and wakes up for it.</summary>
    public static bool MustDodge(float distance, bool moving) => moving && distance < DodgeRange;
    public static bool MayGreet(float now, float last, float distance) => distance <= GreetRange && now - last >= GreetAgain;

    /// <summary>After a walk: what now? <paramref name="roll"/> 0 to 1. Sleeps from 9 pm to 6 am, and likes a nap after lunch.</summary>
    public static Doing Next(int hour, float roll)
    {
        if (hour >= 21 || hour < 6) return Doing.Nap;
        float nap = hour is >= 12 and < 15 ? 0.35f : 0.12f;
        return roll < nap ? Doing.Nap : roll < 0.55f ? Doing.Sniff : roll < 0.75f ? Doing.Sit : Doing.Walk;
    }

    /// <summary>Game seconds it lasts.</summary>
    public static float Lasts(Doing d, float roll) => d switch { Doing.Nap => 45 + 60 * roll, Doing.Sniff => 3 + 4 * roll, Doing.Sit => 6 + 10 * roll, Doing.Bark => 2.4f, Doing.Greet => 5f, _ => 0 };
}
