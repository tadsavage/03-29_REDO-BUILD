using UnityEngine;

/// <summary>One colour per job, shared by the Hiring Board and the Employee Roster (2026-12-16).</summary>
public static class RoleColors
{
    public static Color For(EmployeeRole role)
    {
        switch (role)
        {
            case EmployeeRole.OrderSelector:       return new Color32(240, 126, 45, 255);
            case EmployeeRole.ReachTruckOperator:  return new Color32(76, 150, 214, 255);
            case EmployeeRole.DockStockerOperator: return new Color32(150, 110, 220, 255);
            case EmployeeRole.Receiver:            return new Color32(70, 190, 115, 255);
            case EmployeeRole.Security:            return new Color32(214, 76, 70, 255);
            case EmployeeRole.InventoryControl:    return new Color32(50, 185, 185, 255);
            case EmployeeRole.TruckDriver:         return new Color32(205, 150, 60, 255);
            case EmployeeRole.HR:                  return new Color32(226, 104, 166, 255);
            case EmployeeRole.Buyer:               return new Color32(214, 182, 50, 255);
            default:                               return new Color32(130, 150, 170, 255);
        }
    }

    /// <summary>The same hue, lighter: readable as text on the dark panels.</summary>
    public static Color Light(EmployeeRole role) => Color.Lerp(For(role), Color.white, 0.35f);
}
