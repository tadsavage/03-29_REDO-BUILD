public enum PorterJob { None, EmptyBin, EmptyCan, Sweep, Patrol }

/// <summary>What a porter does next. One kind of trash in the bin at a time: the kind only changes when the bin is empty.</summary>
public static class PorterRules
{
    public static (PorterJob job, TrashKind kind) Next(bool hasJack, TrashLoad bin, bool dumpsterHasRoom, TrashKind? fullCanMost, TrashLoad onFloor)
    {
        if (!hasJack) return (PorterJob.None, default);

        bool empty = bin.Total == 0;
        var mine = bin.Most();
        var takeOut = dumpsterHasRoom ? (PorterJob.EmptyBin, mine) : (PorterJob.Patrol, mine);

        if (bin.Total >= LitterRules.JackCapacity) return takeOut;
        if (fullCanMost.HasValue && (empty || fullCanMost.Value == mine)) return (PorterJob.EmptyCan, fullCanMost.Value);
        if (fullCanMost.HasValue && dumpsterHasRoom) return takeOut;
        if (onFloor.Total == 0) return (PorterJob.Patrol, mine);
        if (empty) return (PorterJob.Sweep, onFloor.Most());
        return onFloor.Of(mine) > 0 ? (PorterJob.Sweep, mine) : takeOut;
    }
}
