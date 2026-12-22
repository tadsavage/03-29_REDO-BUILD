using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace GameCore.Hud
{
    /// <summary>
    /// Layout A of the HUD (Mr Savage, 2026-12-20): the department dock. One big labelled button per <see cref="HudCatalog"/>
    /// department along the bottom, a card tray above the active one. Pressing a department shows its cards and opens its
    /// first window (unless one of its windows is already up); pressing it again closes them. BUILD raises
    /// <see cref="DepartmentChanged"/> and hosts the build bar in <see cref="BuildSlot"/> instead of cards.
    /// Draws only: every open / is-open / badge question goes through <see cref="IHudActions"/>.
    /// Styles: Resources/UI/HudDock.uss.
    /// </summary>
    public sealed class DepartmentDockLayout
    {
        private sealed class DeptView { public HudDepartment Dept; public VisualElement Button, Icon; public Label Label, Badge; }
        private sealed class CardView { public HudAction Action; public VisualElement Card; public Label Badge; }

        private readonly IHudActions _actions;
        private readonly VisualElement _dock, _row, _tray, _cards, _buildSlot;
        private readonly Label _trayTitle;
        private readonly List<DeptView> _depts = new List<DeptView>();
        private readonly List<CardView> _cardViews = new List<CardView>();
        private bool _hadOpenWindow;
        private float _pressedAt;
        private bool _devVisible;
        private readonly List<VisualElement> _seps = new List<VisualElement>();
        private int _density = -1;

        /// <summary>Button sizes, roomiest first (reference px). The one place the dock's width comes from.</summary>
        private struct Size { public float Dept, Build, Gap, SepGap, Icon, Label; }
        private static readonly Size[] Sizes =
        {
            new Size { Dept = 104, Build = 116, Gap = 3, SepGap = 8, Icon = 64, Label = 16 },
            new Size { Dept = 90,  Build = 98,  Gap = 2, SepGap = 5, Icon = 60, Label = 14.5f },
            new Size { Dept = 76,  Build = 80,  Gap = 2, SepGap = 4, Icon = 52, Label = 12 },
        };
        private const float SepWidth = 3f, RowEdges = 2f * (12f + 3f);   // .hud-dock-sep width; .hud-dock-row padding + border

        public static int Densities => Sizes.Length;

        /// <summary>How wide the dock is at a density (0 = roomiest), with or without the DEV button.</summary>
        public static float WidthAt(int density, bool dev)
        {
            var z = Sizes[density];
            float w = RowEdges;
            foreach (var d in HudCatalog.Departments)
            {
                if (d.DevOnly && !dev) continue;
                w += (d.Id == "build" ? z.Build : z.Dept) + 2f * z.Gap;
                if (d.Id == "build" || d.DevOnly) w += SepWidth + 2f * z.SepGap;
            }
            return w;
        }

        public void SetDensity(int density)
        {
            density = Mathf.Clamp(density, 0, Sizes.Length - 1);
            if (density == _density) return;
            _density = density;
            var z = Sizes[density];
            foreach (var v in _depts)
            {
                v.Button.style.width = v.Dept.Id == "build" ? z.Build : z.Dept;
                v.Button.style.marginLeft = v.Button.style.marginRight = z.Gap;
                v.Icon.style.width = v.Icon.style.height = z.Icon;
                v.Label.style.fontSize = z.Label;
            }
            foreach (var sep in _seps) sep.style.marginLeft = sep.style.marginRight = z.SepGap;
        }
        private float _nextBadgePoll;

        public string ActiveDepartment { get; private set; }
        public VisualElement Root => _dock;
        /// <summary>Where the caller puts the build bar while BUILD is active.</summary>
        public VisualElement BuildSlot => _buildSlot;
        public event Action<string> DepartmentChanged;

        public bool DevVisible
        {
            get => _devVisible;
            set
            {
                _devVisible = value;
                var shown = value ? DisplayStyle.Flex : DisplayStyle.None;
                foreach (var d in _depts)
                {
                    if (!d.Dept.DevOnly) continue;
                    d.Button.style.display = shown;
                    if (d.Button.userData is VisualElement sep) sep.style.display = shown;
                }
                if (!value && ActiveDepartment == "dev") CloseTray();
            }
        }

        public DepartmentDockLayout(VisualElement host, IHudActions actions)
        {
            _actions = actions;
            _dock = new VisualElement { name = "HudDock", pickingMode = PickingMode.Position };
            _dock.AddToClassList("hud-dock");
            var sheet = Resources.Load<StyleSheet>("UI/HudDock");
            if (sheet != null) _dock.styleSheets.Add(sheet);
            else Debug.LogWarning("[DepartmentDockLayout] Resources/UI/HudDock.uss not found - the dock will be unstyled.");

            _tray = new VisualElement { name = "HudDockTray", pickingMode = PickingMode.Position };
            _tray.AddToClassList("hud-dock-tray");
            _tray.AddToClassList("hud-dock-tray--shut");
            _trayTitle = new Label { name = "HudDockTrayTitle", pickingMode = PickingMode.Ignore };
            _trayTitle.AddToClassList("hud-dock-tray-title");
            _cards = new VisualElement { name = "HudDockCards", pickingMode = PickingMode.Ignore };
            _cards.AddToClassList("hud-dock-cards");
            _tray.Add(_trayTitle);
            _tray.Add(_cards);

            _buildSlot = new VisualElement { name = "HudDockBuildSlot", pickingMode = PickingMode.Position };
            _buildSlot.AddToClassList("hud-dock-build-slot");
            _buildSlot.style.display = DisplayStyle.None;

            _row = new VisualElement { name = "HudDockRow", pickingMode = PickingMode.Ignore };
            _row.AddToClassList("hud-dock-row");

            foreach (var d in HudCatalog.Departments)
            {
                if (d.Id == "build" || d.DevOnly)
                {
                    var sep = new VisualElement { pickingMode = PickingMode.Ignore };
                    sep.AddToClassList("hud-dock-sep");
                    _seps.Add(sep);
                    if (d.DevOnly) sep.style.display = DisplayStyle.None;
                    _row.Add(sep);
                    if (d.DevOnly) { var view0 = MakeDept(d); view0.Button.style.display = DisplayStyle.None; view0.Button.userData = sep; continue; }
                }
                MakeDept(d);
            }

            _dock.Add(_tray);
            _dock.Add(_buildSlot);
            _dock.Add(_row);
            host.Add(_dock);
            SetDensity(0);
        }

        private DeptView MakeDept(HudDepartment d)
        {
            var b = new VisualElement { name = "HudDept_" + d.Id, pickingMode = PickingMode.Position, tooltip = $"{d.Label} ({KeyText(d)})" };
            b.AddToClassList("hud-dept");
            if (d.Id == "build") b.AddToClassList("hud-dept--build");
            if (d.DevOnly) b.AddToClassList("hud-dept--dev");

            var key = new Label(KeyText(d)) { pickingMode = PickingMode.Ignore };
            key.AddToClassList("hud-dept-key");
            ReadableFont.Apply(key, true);
            var icon = new VisualElement { pickingMode = PickingMode.Ignore };
            icon.AddToClassList("hud-dept-icon");
            IconSkin.Set(icon, d.IconFolder, d.IconFile);
            var label = new Label(d.Label) { pickingMode = PickingMode.Ignore };
            label.AddToClassList("hud-dept-label");
            ReadableFont.Apply(label, bold: true);
            var badge = MakeBadge();

            b.Add(icon); b.Add(label); b.Add(key); b.Add(badge);
            b.RegisterCallback<ClickEvent>(_ => PressDepartment(d.Id));
            _row.Add(b);

            var view = new DeptView { Dept = d, Button = b, Icon = icon, Label = label, Badge = badge };
            _depts.Add(view);
            return view;
        }

        /// <summary>The rebindable action behind each department key (KeyBindings defaults equal HudCatalog's hotkeys; a test checks it).</summary>
        public static GameAction ActionFor(string deptId) => deptId switch
        {
            "sales" => GameAction.DeptSales, "purchasing" => GameAction.DeptPurchasing, "dock" => GameAction.DeptDock,
            "inventory" => GameAction.DeptInventory, "work" => GameAction.DeptWork, "staff" => GameAction.DeptStaff,
            "reports" => GameAction.DeptReports, "build" => GameAction.BuildMode, _ => GameAction.DevOverlay,
        };

        private static string KeyText(HudDepartment d) => KeyBindings.KeyName(KeyBindings.Get(ActionFor(d.Id)));

        private static Label MakeBadge()
        {
            var badge = new Label { pickingMode = PickingMode.Ignore };
            badge.AddToClassList("hud-badge");
            badge.style.display = DisplayStyle.None;
            ReadableFont.Apply(badge, bold: true);
            return badge;
        }

        private static void SetBadge(Label badge, int count)
        {
            bool show = count > 0;
            string text = count > 99 ? "99+" : count.ToString();
            if (show && badge.style.display == DisplayStyle.None)
            {
                // A badge appearing pops in: starts small, the USS transition springs it to full size.
                badge.AddToClassList("hud-badge--new");
                badge.schedule.Execute(() => badge.RemoveFromClassList("hud-badge--new")).StartingIn(30);
            }
            badge.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
            if (badge.text != text)
            {
                bool changedWhileShown = show && !string.IsNullOrEmpty(badge.text) && badge.parent != null;
                badge.text = text;
                if (changedWhileShown) HudFx.Pop(badge, 1.45f, 300);   // the count changed: pop
            }
        }

        /// <summary>What a department key or a click on its button does.</summary>
        public void PressDepartment(string id)
        {
            var dept = HudCatalog.Find(id);
            if (dept == null || (dept.DevOnly && !_devVisible)) return;

            if (ActiveDepartment == id)
            {
                // Second press: close this department's windows and its tray.
                foreach (var a in dept.Actions) if (_actions.IsOpen(a.Id)) _actions.Open(a.Id);
                HudFx.Sound("UI_Close");
                CloseTray();
                return;
            }

            bool wasBuild = ActiveDepartment == "build";
            if (id != "build") HudFx.Sound("UIClick");   // build mode has its own open / close sound (BuildMenuUI.ApplyHudMode)
            ActiveDepartment = id;
            if (id == "build")
            {
                _tray.AddToClassList("hud-dock-tray--shut");
                _buildSlot.style.display = DisplayStyle.Flex;
                DepartmentChanged?.Invoke(id);
                SyncLit();
                return;
            }
            if (wasBuild) _buildSlot.style.display = DisplayStyle.None;

            FillCards(dept);
            // Flip the tray shut and open again so switching departments reads as a new page.
            _tray.AddToClassList("hud-dock-tray--shut");
            _tray.schedule.Execute(() => { if (ActiveDepartment == id) _tray.RemoveFromClassList("hud-dock-tray--shut"); }).StartingIn(60);

            bool anyOpen = false;
            foreach (var a in dept.Actions) if (_actions.IsOpen(a.Id)) { anyOpen = true; break; }
            if (!anyOpen && !dept.DevOnly && dept.Actions.Count > 0) _actions.Open(dept.Actions[0].Id);
            _hadOpenWindow = false;   // set by Tick once a window of this department is seen open
            _pressedAt = Time.unscaledTime;

            DepartmentChanged?.Invoke(id);
            SyncLit();
        }

        public void CloseTray()
        {
            if (ActiveDepartment == null) return;
            ActiveDepartment = null;
            _tray.AddToClassList("hud-dock-tray--shut");
            _buildSlot.style.display = DisplayStyle.None;
            _hadOpenWindow = false;
            DepartmentChanged?.Invoke(null);
            SyncLit();
        }

        private void FillCards(HudDepartment dept)
        {
            _trayTitle.text = dept.Label;
            ReadableFont.Apply(_trayTitle, bold: true);
            _cards.Clear();
            _cardViews.Clear();
            foreach (var a in dept.Actions)
            {
                var card = new VisualElement { name = "HudCard_" + a.Id, pickingMode = PickingMode.Position };
                card.AddToClassList("hud-card");
                var icon = new VisualElement { pickingMode = PickingMode.Ignore };
                icon.AddToClassList("hud-card-icon");
                IconSkin.Set(icon, a.IconFolder, a.IconFile);
                var title = new Label(a.Label) { pickingMode = PickingMode.Ignore };
                title.AddToClassList("hud-card-title");
                ReadableFont.Apply(title, bold: true);
                card.Add(icon); card.Add(title);
                if (!string.IsNullOrEmpty(a.Subtitle))
                {
                    var sub = new Label(a.Subtitle) { pickingMode = PickingMode.Ignore };
                    sub.AddToClassList("hud-card-sub");
                    ReadableFont.Apply(sub);
                    card.Add(sub);
                }
                var badge = MakeBadge();
                card.Add(badge);
                string id = a.Id;
                card.RegisterCallback<ClickEvent>(_ => { HudFx.Sound("UIClick"); HudFx.Pop(card, 1.08f, 200); _actions.Open(id); SyncLit(); });
                _cards.Add(card);
                _cardViews.Add(new CardView { Action = a, Card = card, Badge = badge });
            }
            _nextBadgePoll = 0f;
        }

        /// <summary>Call about four times a second: lit states follow windows closed by Tab, Esc or their own X; badges refresh once a second.</summary>
        public void Tick()
        {
            if (ActiveDepartment != null && ActiveDepartment != "build")
            {
                var dept = HudCatalog.Find(ActiveDepartment);
                bool anyOpen = false;
                if (dept != null) foreach (var a in dept.Actions) if (_actions.IsOpen(a.Id)) { anyOpen = true; break; }
                // Its windows were all closed elsewhere (Tab, the X): fold the tray away too. Dev's tray stays (its tools are toggles).
                // Also fold once the grace after the press is over (a window closed in the same frame it opened was never seen).
                bool settled = _hadOpenWindow || Time.unscaledTime > _pressedAt + 0.75f;
                if (settled && !anyOpen && dept != null && !dept.DevOnly) { CloseTray(); return; }
                if (anyOpen) _hadOpenWindow = true;
            }
            SyncLit();

            if (Time.unscaledTime < _nextBadgePoll) return;
            _nextBadgePoll = Time.unscaledTime + 1f;
            foreach (var d in _depts)
            {
                int sum = 0;
                foreach (var a in d.Dept.Actions) sum += _actions.Badge(a.Id);
                SetBadge(d.Badge, sum);
            }
            foreach (var c in _cardViews) SetBadge(c.Badge, _actions.Badge(c.Action.Id));
        }

        private void SyncLit()
        {
            foreach (var d in _depts)
            {
                bool on = ActiveDepartment == d.Dept.Id;
                if (!on) foreach (var a in d.Dept.Actions) if (!d.Dept.DevOnly && a.Id != "objectives" && _actions.IsOpen(a.Id)) { on = true; break; }
                d.Button.EnableInClassList("hud-dept--on", on);
            }
            foreach (var c in _cardViews) c.Card.EnableInClassList("hud-card--on", _actions.IsOpen(c.Action.Id));
        }
    }
}
