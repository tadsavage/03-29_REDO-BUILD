/// <summary>How long the shift rules wait for a load to bring the crew back. A load that fails half way must not hold them for ever, but a SLOW
/// one must: a frame never counts for more than half a second, so one frame of 16 s (a slow PC) does not use the time up. When the wait ran out
/// before the crew was back, people were sent home twice and stayed switched off for good (block 47, 2026-12-27).</summary>
public class LoadHold
{
    public const float Seconds = 20f;
    public const float LongestStep = 0.5f;

    private float _left;
    public bool Holding => _left > 0f;

    public void Begin() => _left = Seconds;
    public void End() => _left = 0f;

    /// <summary>Once a frame.</summary>
    public void Step(float realSeconds)
    {
        if (_left <= 0f) return;
        _left -= realSeconds < LongestStep ? realSeconds : LongestStep;
    }
}

/// <summary>Doors for people only: machines never plan a route through them. Their frames are 12 cm too narrow for a forklift, but only the blockers
/// in the frame said so, and in block 48 forklifts drove at one all morning.</summary>
public static class PeopleDoor
{
    public static bool KeepsMachinesOut(int id, bool isDoor, AgentType allowed) =>
        isDoor && id != RoomRules.ShopDoorId && id != RoomRules.ShopDoorSideId && allowed != AgentType.None && (allowed & AgentType.MHE) == 0;
}
