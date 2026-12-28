using UnityEngine;

/// <summary>What Furgy, Uncle Tug's corgi, does and when (2026-12-27). Numbers only, tested.</summary>
public static class TugDogRules
{
    public enum Doing { Nap, Walk, Sniff, Sit, Bark, Greet, Dodge }

    /// <summary>Real seconds between two rounds of barking, whatever the game speed: nobody wants a dog that never stops.</summary>
    public const float BarkPause = 20f;
    public const float BarkRange = 16f, DodgeRange = 5.5f, GreetRange = 22f, GreetAgain = 90f;
    public const float Trot = 1.5f, Run = 4.2f;

    public static bool MayBark(float now, float last, float distance, bool moving) => moving && distance <= BarkRange && now - last >= BarkPause;
    /// <summary>From the nearest point of a vehicle to the dog. <paramref name="to"/> = from the vehicle's own point to the dog, <paramref name="f"/> = its nose,
    /// <paramref name="v"/> = how it moves: where it will be in a second and a half counts as vehicle already.</summary>
    public static Vector3 Off(Vector3 to, Vector3 f, float back, float front, Vector3 v)
    {
        float ahead = Mathf.Clamp(Vector3.Dot(v, f) * 1.5f, -14, 14);
        return to - f * Mathf.Clamp(Vector3.Dot(to, f), -back + Mathf.Min(0, ahead), front + Mathf.Max(0, ahead));
    }

    /// <summary>Never across to the other side: already out of its path (it is 3.2 m wide), or right next to it.</summary>
    public static bool StayPut(Vector3 to, Vector3 f, float back, float front)
    {
        float along = Vector3.Dot(to, f);
        return Mathf.Abs(Vector3.Dot(to, Vector3.Cross(Vector3.up, f))) > 2.5f || (along > -back - 1.5f && along < front + 1.5f);
    }

    /// <summary>Which way to jump: always to the side the dog is on, never along the road in front of it (a truck is twice as fast as a corgi).</summary>
    public static Vector3 Aside(Vector3 to, Vector3 f) { Vector3 right = Vector3.Cross(Vector3.up, f); return Vector3.Dot(to, right) < 0 ? -right : right; }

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
