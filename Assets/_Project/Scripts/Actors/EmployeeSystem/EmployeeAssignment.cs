/// <summary>
/// What an employee is currently tasked to do, set via the Actions dropdown
/// (EmployeeInfoUI) and carried out by EmployeeAssignmentService. Patrol is the universal
/// default (value 0, so legacy/unset records read as Patrol); the rest are role-gated —
/// see EmployeeRoleExtensions.RoleSpecificAssignment.
/// </summary>
public enum EmployeeAssignment
{
    Patrol,
    DriveReach,
    DriveDockstalker,
    OrderSelection,
    ReceiveInbound,
    GuardShack,        // 2026-12-17: a hired Security guard works the guard shack (GuardPost). Appended: values are saved as ints.
}

public static class EmployeeAssignmentExtensions
{
    /// <summary>Human-readable label for the Actions dropdown.</summary>
    public static string DisplayName(this EmployeeAssignment assignment) => assignment switch
    {
        EmployeeAssignment.Patrol           => "Patrol",
        EmployeeAssignment.DriveReach       => "Drive Reach",
        EmployeeAssignment.DriveDockstalker => "Drive Dockstalker",
        EmployeeAssignment.OrderSelection   => "Order Selection",
        EmployeeAssignment.ReceiveInbound   => "Go Receive Inbound",
        EmployeeAssignment.GuardShack       => "Work at Guard Shack",
        _                                   => assignment.ToString()
    };

    /// <summary>
    /// The single role-specific assignment available on top of the universal Patrol, or
    /// null for roles with no driving/picking capability yet. DockStockerOperator maps to
    /// DriveDockstalker (the dock stocker does both the inbound offload and the outbound loading;
    /// the old separate Loader role was retired).
    /// </summary>
    public static EmployeeAssignment? RoleSpecificAssignment(this EmployeeRole role) => role switch
    {
        EmployeeRole.ReachTruckOperator   => EmployeeAssignment.DriveReach,
        EmployeeRole.DockStockerOperator  => EmployeeAssignment.DriveDockstalker,
        EmployeeRole.OrderSelector       => EmployeeAssignment.OrderSelection,
        EmployeeRole.Receiver             => EmployeeAssignment.ReceiveInbound,
        EmployeeRole.Security             => EmployeeAssignment.GuardShack,
        _                                 => null
    };
}
