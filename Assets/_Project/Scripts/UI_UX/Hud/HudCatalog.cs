using System.Collections.Generic;
using UnityEngine.InputSystem;

namespace GameCore.Hud
{
    /// <summary>
    /// The bridge from the HUD to the real windows (HUD phase 1, 2026-12-20). The catalog only names actions by id;
    /// <see cref="HudActionsRuntime"/> knows which window each id opens. Kept as an interface so the catalog and any
    /// layout drawing it can be tested without a scene.
    /// </summary>
    public interface IHudActions
    {
        void Open(string actionId);
        bool IsOpen(string actionId);
        int Badge(string actionId);
    }

    public sealed class HudAction
    {
        public string Id, Label, Subtitle, IconFolder, IconFile;
    }

    public sealed class HudDepartment
    {
        public string Id, Label, IconFolder, IconFile;
        public Key Hotkey;
        public bool DevOnly;
        public IReadOnlyList<HudAction> Actions;
        /// <summary>The hotkey as text: lets tests (which do not reference the Input System) read it.</summary>
        public string HotkeyName => Hotkey.ToString();
    }

    /// <summary>
    /// WHAT the HUD contains: departments in core-loop order, their windows, hotkeys and icons (Mr Savage chose layout A,
    /// the department dock, 2026-12-20; spec docs/superpowers/specs/2026-12-20-hud-redesign-design.md). HOW it is drawn
    /// lives in a layout class (<see cref="DepartmentDockLayout"/>); a different layout (B: command strip, C: side ledger)
    /// is another presenter over this same list. A new window = one action line here + one case in HudActionsRuntime.
    /// The first action of a department is the window its hotkey opens.
    /// </summary>
    public static class HudCatalog
    {
        private static HudAction A(string id, string label, string sub, string folder, string file) =>
            new HudAction { Id = id, Label = label, Subtitle = sub, IconFolder = folder, IconFile = file };

        private static HudDepartment D(string id, string label, Key key, string folder, string file, params HudAction[] actions) =>
            new HudDepartment { Id = id, Label = label, Hotkey = key, IconFolder = folder, IconFile = file, Actions = actions };

        public static readonly IReadOnlyList<HudDepartment> Departments = new[]
        {
            D("purchasing", "Buyers", Key.Digit1, "Hud", "bar_inbound_orders",
                A("contracts", "Customer Offers", "contracts and open orders", "Hud", "bar_outbound_orders"),
                A("purchasing", "Buy Inventory", "purchase orders and vendors", "Hud", "bar_inbound_orders"),
                A("scheduler", "Scheduler", "book doors, release orders", "Hud", "bar_order_scheduler"),
                A("item_listing", "Item Listing", "every item and its stock", "Hud", "bar_item_listing")),
            D("staff", "Staff", Key.Digit2, "Hud", "bar_roster",
                A("hiring", "Hiring Board", "applicants", "Hud", "bar_hiring_board"),
                A("staff_files", "Staff Files", "everyone ever hired", "Hud", "bar_employees"),
                A("skills", "Skills", "levels and skill points", "Hud", "bar_skills"),
                A("treats", "Treats", "donuts, pizza, family day", "Hud", "bar_treats"),
                A("vending", "Vending", "snacks: order, profit, mood", "Hud", "bar_vending"),
                A("awards", "Records & Awards", "best days, daily winners", "Hud", "bar_awards"),
                A("survey", "Survey", "what they really think", "Hud", "bar_survey"),
                A("aod", "Wardrobe (AOD)", "outfits", "Hud", "bar_aod")),
            D("work", "Operations", Key.Digit3, "Hud", "bar_work_queue",
                A("work_queue", "Work Queue", "every open task", "Hud", "bar_work_queue"),
                A("roster", "On the Floor Roster", "who is working now", "Hud", "bar_roster"),
                A("shifts", "Shifts Setup", "schedules", "Hud", "bar_shifts")),
            D("inventory", "Inventory", Key.Digit4, "Hud", "bar_item_listing",
                A("new_item", "New Item & Slots", "pick faces", "Hud", "bar_new_item"),
                A("capacity", "Capacity", "space used", "Hud", "bar_report_capacity"),
                A("pallet_builder", "Pallet Builder", "how pallets stack", "Hud", "bar_pallet_builder"),
                A("report_money", "Money Report", "profit and costs", "Hud", "bar_report_financial"),
                A("report_ops", "Operations Report", "speed and accuracy", "Hud", "bar_report_operational")),
            D("dock", "Food Safety", Key.Digit5, "Hud", "bar_dumpster",
                A("dumpster", "Dumpster", "throw out rotten stock", "Hud", "bar_dumpster"),
                A("pests", "Pest Control", "rats and the exterminator", "Hud", "bar_pests")),
            D("reports", "Maintenance", Key.Digit6, "Hud", "bar_maintenance",
                A("maintenance", "PMs", "planned maintenance", "Hud", "bar_maintenance"),
                A("repair", "Repair", "damage and Crownson", "Hud", "bar_maintenance")),
            D("build", "Build", Key.B, "Hud", "tab_build"),
            new HudDepartment
            {
                Id = "dev", Label = "Dev Tools", Hotkey = Key.Digit7, IconFolder = "Hud", IconFile = "tab_devtools", DevOnly = true,
                Actions = new[]
                {
                    A("dev_console", "Dev console", "", "Tools", "dev_console"),
                    A("dev_settings", "Dev settings", "", "Tools", "dev_settings"),
                    A("hal", "HAL 9000", "", "Tools", "dev_hal"),
                    A("balance", "Balance", "", "Tools", "dev_balance"),
                    A("item_creator", "Item creator", "", "Hud", "bar_item_creator"),
                    A("objectives", "Objectives", "show or hide", "Hud", "bar_objectives"),
                    A("warehouse_material", "Warehouse material", "", "Hud", "bar_warehouse_material"),
                },
            },
        };

        public static HudDepartment Find(string id)
        {
            foreach (var d in Departments) if (d.Id == id) return d;
            return null;
        }
    }
}
