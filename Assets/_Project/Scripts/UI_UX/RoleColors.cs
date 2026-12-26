using UnityEngine;
using UnityEngine.UIElements;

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
            case EmployeeRole.Security:            return new Color32(52, 84, 190, 255);    // police blue (was red; 2026-12-17)
            case EmployeeRole.InventoryControl:    return new Color32(50, 185, 185, 255);
            case EmployeeRole.TruckDriver:         return new Color32(205, 150, 60, 255);
            case EmployeeRole.HR:                  return new Color32(226, 104, 166, 255);
            case EmployeeRole.Buyer:               return new Color32(214, 182, 50, 255);
            case EmployeeRole.RefrigerationTech:   return new Color32(96, 200, 240, 255);   // ice blue
            default:                               return new Color32(130, 150, 170, 255);
        }
    }

    /// <summary>The same hue, lighter: readable as text on the dark panels.</summary>
    public static Color Light(EmployeeRole role) => role == EmployeeRole.Security ? BadgeGold : Color.Lerp(For(role), Color.white, 0.35f);

    /// <summary>The gold of the security badge (trim, badge, stat pips).</summary>
    public static readonly Color BadgeGold = new Color32(236, 190, 64, 255);

    /// <summary>A gold badge with a navy star for Security staff (null for every other job): set on the Hiring Board,
    /// Roster and Staff Files cards so guards stand apart from the floor crew at a glance.</summary>
    public static VisualElement Badge(EmployeeRole role, float size)
    {
        if (role != EmployeeRole.Security) return null;
        var b = new VisualElement { name = "security-badge", pickingMode = PickingMode.Ignore };
        b.style.width = size; b.style.height = size;
        b.style.flexShrink = 0;
        b.tooltip = "Security";
        b.generateVisualContent += ctx =>
        {
            var r = b.contentRect;
            float s = Mathf.Min(r.width, r.height);
            if (s < 2f) return;
            var c = new Vector2(r.width / 2f, r.height / 2f);
            var p = ctx.painter2D;
            // shield: gold disc with a darker rim
            p.fillColor = new Color(0.45f, 0.32f, 0.05f, 1f);
            p.BeginPath(); p.Arc(c, s * 0.5f, 0f, 360f); p.Fill();
            p.fillColor = BadgeGold;
            p.BeginPath(); p.Arc(c, s * 0.42f, 0f, 360f); p.Fill();
            // five-point star
            p.fillColor = new Color32(30, 44, 105, 255);
            p.BeginPath();
            float ro = s * 0.33f, ri = ro * 0.42f;
            for (int i = 0; i < 10; i++)
            {
                float a = (-90f + i * 36f) * Mathf.Deg2Rad;
                float rr = i % 2 == 0 ? ro : ri;
                var pt = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * rr;
                if (i == 0) p.MoveTo(pt); else p.LineTo(pt);
            }
            p.ClosePath(); p.Fill();
        };
        return b;
    }
}
