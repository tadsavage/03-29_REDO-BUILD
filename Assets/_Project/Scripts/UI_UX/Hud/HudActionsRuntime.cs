using System.Linq;
using GameCore.Inventory;
using GameCore.Labor;
using GameCore.Services;
using UnityEngine;

namespace GameCore.Hud
{
    /// <summary>
    /// The real windows behind each HUD action id (HUD phase 1, 2026-12-20). Every Open call is exactly what the old
    /// rail button called, so panel exclusivity, Tab-closes-all and the Shift Manager's unsaved-changes prompt still apply.
    /// Badges read services already in memory; <see cref="DepartmentDockLayout"/> polls them about once a second.
    /// </summary>
    public sealed class HudActionsRuntime : IHudActions
    {
        private readonly BuildMenuUI _menu;
        private readonly System.Action _toggleWarehouseMaterial;
        private readonly System.Func<bool> _warehouseMaterialOpen;
        private TopBarUI _topBar;
        private float _nextTopBarFind;

        public HudActionsRuntime(BuildMenuUI menu, System.Action toggleWarehouseMaterial, System.Func<bool> warehouseMaterialOpen)
        {
            _menu = menu;
            _toggleWarehouseMaterial = toggleWarehouseMaterial;
            _warehouseMaterialOpen = warehouseMaterialOpen;
        }

        // Numbered panel slots registered with UIKeyBindingManager (TopBarUI / HiringBoardUI / EmployeeRosterUI / EmployeeListPanelController).
        private static int Slot(string id) => id switch
        {
            "hiring" => 2, "roster" => 3, "staff_files" => 4, "new_item" => 5, "shifts" => 6,
            "work_queue" => 7, "contracts" => 8, "purchasing" => 9, "scheduler" => 0, _ => -1,
        };

        private static ReportsPanelController.Tab? Report(string id) => id switch
        {
            "report_money" => ReportsPanelController.Tab.Financial,
            "report_ops" => ReportsPanelController.Tab.Operational,
            "capacity" => ReportsPanelController.Tab.Inventory,
            "item_listing" => ReportsPanelController.Tab.ItemListing,
            _ => null,
        };

        private static string ToolTab(string id) => id switch
        {
            "dev_console" => "dev", "dev_settings" => "settings", "hal" => "hal", "balance" => "balance", _ => null,
        };

        private TopBarUI TopBar()
        {
            if (_topBar == null && Time.unscaledTime >= _nextTopBarFind)
            {
                _topBar = Object.FindAnyObjectByType<TopBarUI>();
                _nextTopBarFind = Time.unscaledTime + 2f;   // never a per-frame scene search
            }
            return _topBar;
        }

        public void Open(string id)
        {
            int slot = Slot(id);
            if (slot >= 0) { UIKeyBindingManager.Instance?.ToggleUI(slot); return; }
            var rep = Report(id);
            if (rep.HasValue) { _menu?.OpenReport(rep.Value); return; }
            var tab = ToolTab(id);
            if (tab != null) { ToolsWindowController.Instance?.ToggleTab(tab); return; }
            switch (id)
            {
                case "pallet_builder": ToolsWindowController.Instance?.TogglePalletBuilder(); break;
                case "item_creator": TopBar()?.ItemCreatorPanel?.Toggle(); break;
                case "aod": TopBar()?.AODPanel?.Toggle(); break;
                case "objectives": DailyObjectivesHud.Toggle(); break;
                case "skills": SkillTreeUI.Toggle(); break;
                case "treats": TreatsUI.Toggle(); break;
                case "awards": AwardsUI.Toggle(); break;
                case "vending": VendingUI.Toggle(); break;
                case "maintenance": MaintenanceUI.Toggle(false); break;
                case "repair": MaintenanceUI.Toggle(true); break;
                case "pests": PestUI.Toggle(); break;
                case "dumpster": WasteUI.Toggle(); break;
                case "survey": SurveyUI.Toggle(); break;
                case "warehouse_material": _toggleWarehouseMaterial?.Invoke(); break;
                default: Debug.LogWarning($"[HudActionsRuntime] No window for HUD action '{id}'."); break;
            }
        }

        public bool IsOpen(string id)
        {
            int slot = Slot(id);
            if (slot >= 0) return UIKeyBindingManager.Instance != null && UIKeyBindingManager.Instance.IsPanelOpen(slot);
            var rep = Report(id);
            if (rep.HasValue) return _menu != null && _menu.IsReportOpen(rep.Value);
            var tools = ToolsWindowController.Instance;
            var tab = ToolTab(id);
            if (tab != null) return tools != null && tools.IsOpen && tools.ActiveTab == tab;
            switch (id)
            {
                case "pallet_builder": return tools != null && tools.IsOpen && tools.ActiveTab == "pallet";
                case "item_creator": return TopBar()?.ItemCreatorPanel?.IsOpen ?? false;
                case "aod": return TopBar()?.AODPanel?.IsOpen ?? false;
                case "objectives": return DailyObjectivesHud.IsShown;
                case "skills": return SkillTreeUI.Shown;
                case "treats": return TreatsUI.Shown;
                case "awards": return AwardsUI.Shown;
                case "vending": return VendingUI.Shown;
                case "maintenance": return MaintenanceUI.ShownAs(false);
                case "repair": return MaintenanceUI.ShownAs(true);
                case "pests": return PestUI.Shown;
                case "dumpster": return WasteUI.Shown;
                case "survey": return SurveyUI.Shown;
                case "warehouse_material": return _warehouseMaterialOpen?.Invoke() ?? false;
            }
            return false;
        }

        public int Badge(string id)
        {
            switch (id)
            {
                case "contracts":
                    return ServiceLocator.TryGet(out OrderArrivalService arrivals) && arrivals != null
                        ? arrivals.AvailableOffers.Count(o => o != null) : 0;
                case "scheduler":
                    return ServiceLocator.TryGet(out DockScheduleService schedule) && schedule != null
                        ? schedule.UnscheduledGroups().Count : 0;
                case "skills":
                    return SkillTreeUI.Waiting();
                case "survey":
                    return SurveyService.WantsAttention ? 1 : 0;
                case "work_queue":
                    return TopBar()?.WorkQueuePanel?.LiveWorkCount() ?? 0;   // same rows as the window, minus Loaded / cancelled / no stock
            }
            return 0;
        }
    }
}
