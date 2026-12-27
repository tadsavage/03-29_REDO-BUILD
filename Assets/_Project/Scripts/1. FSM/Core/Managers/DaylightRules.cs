using UnityEngine;

/// <summary>
/// The arithmetic of the day (Mr Savage, 2026-12-27: night lasts from 9 pm to 5 am). It is fully dark from nightFrom to
/// nightTo; dusk is the <c>twilight</c> hours BEFORE nightFrom, dawn the same number of hours AFTER nightTo. The sun crosses
/// the horizon in the middle of each.
/// </summary>
public static class DaylightRules
{
    public const float NightFrom = 21f, NightTo = 5f, Twilight = 1.5f;

    /// <summary>1 in full daylight, 0 at night, a smooth ramp through dawn and dusk.</summary>
    public static float DayStrength(float hour, float nightFrom = NightFrom, float nightTo = NightTo, float twilight = Twilight)
    {
        hour = Mathf.Repeat(hour, 24f);
        if (hour <= nightTo || hour >= nightFrom) return 0f;
        float t = Mathf.Max(0.01f, twilight);
        return Mathf.SmoothStep(0f, 1f, Mathf.Min(hour - nightTo, nightFrom - hour) / t);
    }

    /// <summary>The sun's angle: 0 rising, 90 overhead, 180 setting, 180 to 360 below the horizon.</summary>
    public static float SunPitch(float hour, float nightFrom = NightFrom, float nightTo = NightTo, float twilight = Twilight)
    {
        hour = Mathf.Repeat(hour, 24f);
        float sunrise = nightTo + twilight * 0.5f, sunset = nightFrom - twilight * 0.5f;
        float day = Mathf.Max(0.1f, sunset - sunrise);
        if (hour >= sunrise && hour <= sunset) return 180f * (hour - sunrise) / day;
        float since = hour > sunset ? hour - sunset : hour + 24f - sunset;
        return 180f + 180f * since / (24f - day);
    }
}
