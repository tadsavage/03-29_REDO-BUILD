using GameCore.Inventory;
using GameCore.Labor;

/// <summary>Where a pallet is standing (or riding) right now.</summary>
public enum PalletSpot { Floor, Rack, PickFace, Lane, Forks, Trailer }

/// <summary>Everything the pallet card needs to know to word itself. Collected by <see cref="PalletCard"/>, so the wording can be tested alone.</summary>
public struct PalletFacts
{
    public PalletLifecycle State;
    public PalletSpot Spot;
    public string SpotCode;      // "01-14-B1" in a rack, "1A-3" in a lane
    public string Machine;       // "Reach truck" while it rides one
    public string Driver;        // who drives that machine
    public WorkTaskType? Task;   // the live job on this pallet, if any
    public WorkTaskStatus TaskStatus;
    public string Worker;        // who has the job
    public string To;            // the job's own destination, null while it is not picked yet
    public bool Rotten;
    public bool Burnt;      // in a fire (with Rotten)
    public bool Rats;       // ruined by rats (with Rotten)
    public bool Frozen;     // froze (with Rotten)
    public string ColdWhy;  // how long it was outside its temperature zone, when that is what lost it
    public int DumpDoor;         // the door with the dumpster (or where it is coming to), 0 = none ordered
    public bool DumpReady;       // it stands there
}

/// <summary>The words on the pallet card: plain English, no codes the player has to look up.</summary>
public static class PalletCardText
{
    public static string Stamp(PalletLifecycle s) => s switch
    {
        PalletLifecycle.Unknown => "NOT RECEIVED",
        PalletLifecycle.InTransit => "ON THE MOVE",
        _ => PalletLifecycleResolver.Label(s),
    };

    public static string Stamp(PalletFacts f) => f.Rotten ? (f.Burnt ? "BURNT" : f.Rats ? "RATS" : f.Frozen ? "FROZEN" : "ROTTEN") : Stamp(f.State);

    public static (string title, string sub) Here(PalletFacts f)
    {
        switch (f.Spot)
        {
            case PalletSpot.Forks: return (string.IsNullOrEmpty(f.Machine) ? "On the move" : f.Machine, string.IsNullOrEmpty(f.Driver) ? "No driver" : f.Driver);
            case PalletSpot.Trailer: return ("Trailer", "Not unloaded yet");
            case PalletSpot.Rack:
            case PalletSpot.PickFace:
            case PalletSpot.Lane: return Address(f.SpotCode);
            default: return ("On the floor", "Not in a slot");
        }
    }

    /// <summary>Where the pallet goes next and the job that takes it there; job = null when nothing is planned.</summary>
    public static (string title, string sub, string job) Going(PalletFacts f)
    {
        bool known = !string.IsNullOrEmpty(f.To);
        switch (f.Task)
        {
            case WorkTaskType.Receive: return ("The racks", "After check-in", "Check in");
            case WorkTaskType.Putaway: return known ? With(f.To, "Put away") : ("The racks", "No slot yet", "Put away");
            case WorkTaskType.Replenish: return known ? With(f.To, "Restock") : ("Pick face", "Not picked yet", "Restock");
            case WorkTaskType.Dump: return ("Dumpster", f.DumpDoor > 0 ? $"Door {f.DumpDoor}" : "None ordered yet", "Dump");
            case WorkTaskType.PalletPick: return known ? With(f.To, "Pallet pick") : ("Staging", "No lane yet", "Pallet pick");
        }
        return f.Spot == PalletSpot.Forks ? ("Not known", "No job on it", null) : ("Staying put", "No move planned", null);
    }

    private static (string, string, string) With(string to, string job) { var a = Address(to); return (a.title, a.sub, job); }

    /// <summary>"01-14-B1" = rack, "01-14-00" = pick face, "2A" / "STG2A-3" = staging lane.</summary>
    public static (string title, string sub) Address(string code)
    {
        if (string.IsNullOrEmpty(code)) return ("Unknown", "");
        if (code.StartsWith("STG", System.StringComparison.OrdinalIgnoreCase)) code = code.Substring(3);
        var parts = code.Split('-');
        if (parts.Length == 3 && parts[2].Length > 0)
            return (code, (char.IsDigit(parts[2][0]) ? "Pick face, aisle " : "Rack, aisle ") + parts[0]);
        int n = 0;
        while (n < code.Length && char.IsDigit(code[n])) n++;
        return ("Lane " + code, n > 0 ? $"Door {code.Substring(0, n)} staging" : "Staging");
    }

    /// <summary>One sentence: what is going on with this pallet.</summary>
    public static string Sentence(PalletFacts f)
    {
        bool taken = f.TaskStatus == WorkTaskStatus.Assigned;
        string who = string.IsNullOrEmpty(f.Worker) ? "A reach truck driver" : f.Worker;

        if (f.Spot == PalletSpot.Trailer) return "Still on the truck.";
        if (f.Spot == PalletSpot.Forks)
        {
            string driver = !string.IsNullOrEmpty(f.Driver) ? f.Driver : who;
            switch (f.Task)
            {
                case WorkTaskType.Putaway: return $"{driver} is putting it away.";
                case WorkTaskType.Replenish: return $"{driver} is taking it to the pick face.";
                case WorkTaskType.PalletPick: return $"{driver} is taking it to the lane.";
                case WorkTaskType.Dump: return $"{driver} is holding their breath all the way to the dumpster.";
            }
            return f.State == PalletLifecycle.Unknown ? "Coming off the truck." : "Being moved.";
        }
        if (f.Task == WorkTaskType.Dump)
            return taken ? $"{who} has to come and get it. Poor soul."
                 : f.DumpDoor == 0 ? "On the list to be dumped, but there is no dumpster."
                 : f.DumpReady ? "Waiting for a reach truck driver to dump it." : "Waiting for the dumpster to get here.";
        if (f.Rotten && f.Burnt) return "Burnt black in the fire. Nobody eats that, it has to be dumped.";
        if (f.Rotten && f.Rats) return "Rats got into it. Health code: every case has to be destroyed.";
        if (f.Rotten && !string.IsNullOrEmpty(f.ColdWhy)) return f.ColdWhy;
        if (f.Rotten) return "It went bad. Nobody can pick it or ship it, and it stinks.";
        if (f.State == PalletLifecycle.Unknown)
            return f.Task == WorkTaskType.Receive && taken
                ? $"{(string.IsNullOrEmpty(f.Worker) ? "A receiver" : f.Worker)} is checking it in."
                : "Off the truck. A receiver has to check it in.";

        switch (f.Task)
        {
            case WorkTaskType.PalletPick:
                return taken ? $"{who} is on the way to fetch it."
                     : f.TaskStatus == WorkTaskStatus.Open ? "Held for an order. The move is not released yet."
                     : "Held for an order. Waiting for a reach truck driver.";
            case WorkTaskType.Replenish:
                return taken ? $"{who} is on the way to fetch it." : "Going to refill the pick face. Waiting for a reach truck driver.";
            case WorkTaskType.Putaway:
                return taken ? $"{who} is on the way to put it away." : "Checked in. Waiting for a reach truck driver to put it away.";
        }
        if (f.State == PalletLifecycle.Reserved) return "Order pickers are taking cases from it.";
        switch (f.Spot)
        {
            case PalletSpot.PickFace: return "Open for picking. No order needs it right now.";
            case PalletSpot.Rack: return "In stock. Any order can take it.";
            case PalletSpot.Lane: return "Checked in, but nobody has a job to move it.";
            default: return "Standing on the floor with no job.";
        }
    }
}
