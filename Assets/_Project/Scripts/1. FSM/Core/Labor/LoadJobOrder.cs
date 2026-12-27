using System;

namespace GameCore.Labor
{
    /// <summary>
    /// Which loading job a free dock stocker takes next: the trailer with the EARLIEST deadline first, and only then door and lane
    /// letter. It used to be lane letter alone, across all trailers: OG2288's jobs in 1B to 2C were filed again and again and always
    /// came before OG2287's in 2D and 2E, whose deadline was earlier. Its three pallets were never fetched (2026-12-26).
    /// A lane whose last pass left pallets behind waits behind the others for a moment, so one bad lane cannot hold up every trailer.
    /// </summary>
    public static class LoadJobOrder
    {
        /// <summary>Scaled seconds a lane waits after a pass that could not fetch everything (10 game minutes).</summary>
        public const float PutOffSeconds = 30f;

        public static int Compare((bool putOff, int deadline, int door, string lane) a, (bool putOff, int deadline, int door, string lane) b)
        {
            if (a.putOff != b.putOff) return a.putOff ? 1 : -1;
            if (a.deadline != b.deadline) return a.deadline.CompareTo(b.deadline);
            if (a.door != b.door) return a.door.CompareTo(b.door);
            return string.CompareOrdinal(a.lane, b.lane);
        }
    }
}
