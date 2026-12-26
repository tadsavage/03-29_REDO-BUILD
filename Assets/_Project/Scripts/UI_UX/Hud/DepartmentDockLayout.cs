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
        private readonly VisualElement _dock, _row, _tray, _cards, _buildSlot, _buildClip, _buildTab;
        private readonly Label _trayTitle;
        private readonly List<DeptView> _depts = new List<DeptView>();
        private readonly List<CardView> _cardViews = new List<CardView>();
        private bool _hadOpenWindow;
        private float _pressedAt;
        private bool _devVisible;
        private readonly List<VisualElement> _seps = new List<VisualElement>();
        private int _density = -1;

        /// <summary>Button sizes, roomiest first (reference px). The one place the dock's width comes from.</summary>
        private struct Size { public float Dept, Build, Quad, Gap, SepGap, Icon, Label; }
        private static readonly Size[] Sizes =
        {
            new Size { Dept = 104, Build = 116, Quad = 104, Gap = 3, SepGap = 8, Icon = 64, Label = 16 },
            new Size { Dept = 90,  Build = 98,  Quad = 90,  Gap = 2, SepGap = 5, Icon = 60, Label = 14.5f },
            new Size { Dept = 76,  Build = 80,  Quad = 72,  Gap = 2, SepGap = 4, Icon = 52, Label = 12 },
        };
        private const int QuadCount = 3;
        private const float SepWidth = 3f, RowEdges = 2f * (12f + 3f);   // .hud-dock-sep width; .hud-dock-row padding + border

        public static int Densities => Sizes.Length;

        /// <summary>How wide the dock is at a density (0 = roomiest), with or without the DEV button.</summary>
        public static float WidthAt(int density, bool dev)
        {
            var z = Sizes[density];
            float w = RowEdges + QuadCount * (z.Quad + 2f * z.Gap);   // the quads beside BUILD
            if (s_floorShown) w += z.Quad * 0.5f + 2f * z.Gap;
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
            foreach (var quad in _quads)
            {
                quad.style.width = z.Quad;
                quad.style.marginLeft = quad.style.marginRight = z.Gap;
            }
            _floorTool.style.width = z.Quad * 0.5f;
            _floorTool.style.marginLeft = _floorTool.style.marginRight = z.Gap;
            foreach (var sep in _seps) sep.style.marginLeft = sep.style.marginRight = z.SepGap;
        }
        private float _nextBadgePoll;

        private readonly VisualElement[] _recentCells = new VisualElement[RecentBuilds.Count];
        private readonly VisualElement[] _recentIcons = new VisualElement[RecentBuilds.Count];
        private readonly ObjDataSO[] _recentItems = new ObjDataSO[RecentBuilds.Count];

        /// <summary>A filled quarter of the recent-builds quad was clicked.</summary>
        public event Action<ObjDataSO> RecentPicked;

        private readonly List<VisualElement> _quads = new List<VisualElement>();   // recent builds, then the two tool quads
        private readonly Dictionary<string, VisualElement> _toolCells = new Dictionary<string, VisualElement>();

        /// <summary>A tool quarter was clicked: move, delete, undo, redo, raise, lower, roof or corgi (the dev tools).</summary>
        public event Action<string> ToolPicked;

        public string ActiveDepartment { get; private set; }
        public VisualElement Root => _dock;
        /// <summary>Where the caller puts the build bar while BUILD is active.</summary>
        public VisualElement BuildSlot => _buildClip;
        /// <summary>What stays in sight while the build panel is tucked away.</summary>
        public VisualElement BuildTab => _buildTab;
        /// <summary>BUILD was pressed while its panel was tucked away: bring it back instead of closing it.</summary>
        public event Action BuildRaised;
        private bool _buildTucked;
        private int _tuckRun;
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

            _buildSlot = new VisualElement { name = "HudDockBuildSlot", pickingMode = PickingMode.Ignore };
            _buildSlot.AddToClassList("hud-dock-build-slot");
            _buildSlot.style.display = DisplayStyle.None;
            CloseBuildOnRightClick(_buildSlot);
            // The panel stands in a window whose lower edge is the top of the dock: made shorter, the panel sinks behind the dock.
            _buildClip = new VisualElement { name = "HudDockBuildClip", pickingMode = PickingMode.Ignore };
            _buildClip.AddToClassList("hud-dock-build-clip");
            _buildTab = new VisualElement { name = "HudDockBuildTab", pickingMode = PickingMode.Ignore };
            _buildTab.AddToClassList("hud-dock-build-tab");
            _buildTab.AddToClassList("hud-dock-build-tab--away");
            var up = new HudGlyph(HudGlyph.Kind.Right, 16f, new Color(1f, 0.79f, 0.16f));
            up.style.rotate = new Rotate(-90f);
            var tabText = new Label("Build menu") { pickingMode = PickingMode.Ignore };
            ReadableFont.Apply(tabText, bold: true);
            _buildTab.Add(up); _buildTab.Add(tabText);
            _buildTab.RegisterCallback<ClickEvent>(_ => BuildRaised?.Invoke());
            _buildSlot.Add(_buildClip);
            _buildSlot.Add(_buildTab);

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
                if (d.Id != "build") continue;
                _quads.Add(MakeRecentQuad());
                _quads.Add(MakeToolQuad("HudEditTools",
                    ("move", "Move an object"), ("delete", "Delete objects"), ("undo", "Undo"), ("redo", "Redo")));
                _quads.Add(MakeToolQuad("HudViewTools",
                    ("raise", "Raise walls"), ("lower", "Lower walls"), ("roof", null), ("corgi", "Dev tools and dev settings")));
                foreach (var quad in _quads) _row.Add(quad);
                _row.Add(_floorTool = MakeFloorTool());
            }

            _dock.Add(_tray);
            _dock.Add(_buildSlot);
            _dock.Add(_row);
            host.Add(_dock);
            SetDensity(0);
        }

        /// <summary>A right-click anywhere on the build menu, buttons included, is the same as pressing BUILD again
        /// (Mr Savage, 2026-12-23). Caught on the way down, so what is under the cursor never sees it. It closes on release:
        /// closing on the press would leave the release to land on the world behind the menu.</summary>
        private void CloseBuildOnRightClick(VisualElement menu)
        {
            const float maxMove = 8f;   // a right-drag (turning the camera) is not a click
            Vector2 down = default;
            bool armed = false;
            menu.RegisterCallback<PointerDownEvent>(e =>
            {
                if (e.button != (int)MouseButton.RightMouse) return;
                down = e.position; armed = true;
                e.StopImmediatePropagation();
            }, TrickleDown.TrickleDown);
            menu.RegisterCallback<PointerUpEvent>(e =>
            {
                if (e.button != (int)MouseButton.RightMouse) return;
                bool click = armed && ((Vector2)e.position - down).sqrMagnitude <= maxMove * maxMove;
                armed = false;
                e.StopImmediatePropagation();
                if (click && ActiveDepartment == "build") PressDepartment("build");
            }, TrickleDown.TrickleDown);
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

        /// <summary>Four quarter buttons: the last four items placed, newest top left, then right, then the row below.</summary>
        private VisualElement MakeRecentQuad()
        {
            var quad = new VisualElement { name = "HudRecentBuilds", pickingMode = PickingMode.Position };
            quad.AddToClassList("hud-recent");
            for (int i = 0; i < RecentBuilds.Count; i++)
            {
                int slot = i;
                var cell = new VisualElement { name = "HudRecent_" + i, pickingMode = PickingMode.Position };
                cell.AddToClassList("hud-recent-cell");
                cell.AddToClassList("hud-recent-cell--empty");
                var icon = new VisualElement { pickingMode = PickingMode.Ignore };
                icon.AddToClassList("hud-recent-icon");
                cell.Add(icon);
                cell.RegisterCallback<ClickEvent>(_ => { if (_recentItems[slot] != null) RecentPicked?.Invoke(_recentItems[slot]); });
                // Built on each hover: the item in a quarter changes as the list rotates.
                RuntimeTooltip.AttachRich(cell, () => RecentTip(_recentItems[slot]));
                quad.Add(cell);
                _recentCells[i] = cell;
                _recentIcons[i] = icon;
            }
            return quad;
        }

        /// <summary>Four tools in the same quarters as the recent quad. What they do is up to the caller (<see cref="ToolPicked"/>).</summary>
        private VisualElement MakeToolQuad(string name, params (string id, string tip)[] tools)
        {
            var quad = new VisualElement { name = name, pickingMode = PickingMode.Position };
            quad.AddToClassList("hud-recent");
            foreach (var (id, tip) in tools)
            {
                var cell = new VisualElement { name = "HudTool_" + id, pickingMode = PickingMode.Position };
                cell.AddToClassList("hud-recent-cell");
                var icon = new VisualElement { pickingMode = PickingMode.Ignore };
                icon.AddToClassList("hud-recent-icon");
                var tex = IconSkin.Tool(id);
                if (tex != null) icon.style.backgroundImage = new StyleBackground(tex);
                cell.Add(icon);
                cell.RegisterCallback<ClickEvent>(_ => { HudFx.Sound("UIClick"); HudFx.Pop(cell, 1.15f, 200); ToolPicked?.Invoke(id); });
                if (id == "roof") RuntimeTooltip.AttachRich(cell, () => _roofTip = TipLabel(RoofTip(_roofMode)));
                else RuntimeTooltip.Attach(cell, tip);
                quad.Add(cell);
                _toolCells[id] = cell;
            }
            return quad;
        }

        private static bool s_floorShown;
        private VisualElement _floorTool;

        /// <summary>One tall button that switches between the ground floor and the second floor. Only there once a second floor is.</summary>
        private VisualElement MakeFloorTool()
        {
            var column = MakeToolQuad("HudFloorTool", ("floor", "Ground floor / 2nd floor"));
            column.style.width = Sizes[0].Quad * 0.5f;
            column.style.display = DisplayStyle.None;
            column[0].style.width = column[0].style.height = Length.Percent(100);
            s_floorShown = false;
            return column;
        }

        /// <summary>Which floor is looked at: -1 = there is no second floor, so no button.</summary>
        public void SetFloor(int level)
        {
            s_floorShown = level >= 0;
            _floorTool.style.display = s_floorShown ? DisplayStyle.Flex : DisplayStyle.None;
            SetToolLit("floor", level == 1);
            var tex = IconSkin.Tool(level == 1 ? "floor2" : "floor");
            if (tex != null) _toolCells["floor"][0].style.backgroundImage = new StyleBackground(tex);
        }

        /// <summary>Lights a tool quarter while its mode or setting is on.</summary>
        public void SetToolLit(string id, bool on)
        {
            if (_toolCells.TryGetValue(id, out var cell)) cell.EnableInClassList("hud-tool--on", on);
        }

        private int _roofMode = -1;
        private Label _roofTip;   // on screen while the mouse rests on ROOF: follows the presses

        /// <summary>The ROOF quarter's tint and tooltip (RoofService.RoofMode; -1 = no roof here).</summary>
        public void SetRoofMode(int mode)
        {
            if (mode == _roofMode) return;
            _roofMode = mode;
            if (_toolCells.TryGetValue("roof", out var cell)) TintRoof(cell, mode);
            if (_roofTip != null) _roofTip.text = RoofTip(mode);
        }

        /// <summary>Red = always off, green = regular, light blue = always on (Mr Savage). Colours: HudDock.uss / BuildCatalog.uss.</summary>
        public static void TintRoof(VisualElement button, int mode)
        {
            button.EnableInClassList("roof-mode--off", mode == 0);
            button.EnableInClassList("roof-mode--regular", mode == 1);
            button.EnableInClassList("roof-mode--always", mode == 2);
        }

        public static string RoofTip(int mode) =>
            mode == 2 ? "Roof: always on" : mode == 0 ? "Roof: always off" : "Roof: regular (fades when you zoom in)";

        private static VisualElement RecentTip(ObjDataSO item) =>
            TipLabel(item != null ? item.objName : "Recent builds: items you place show up here");

        private static Label TipLabel(string text)
        {
            var label = new Label(text) { pickingMode = PickingMode.Ignore };
            label.style.color = new Color(0.81f, 0.89f, 0.94f);
            label.style.fontSize = 16;
            ReadableFont.Apply(label, bold: true);
            return label;
        }

        /// <summary>Fills the quad, newest first; quarters past the end of the list are dimmed.</summary>
        public void SetRecent(IReadOnlyList<ObjDataSO> items)
        {
            for (int i = 0; i < RecentBuilds.Count; i++)
            {
                var item = i < items.Count ? items[i] : null;
                bool changed = item != _recentItems[i];
                _recentItems[i] = item;
                _recentIcons[i].style.backgroundImage = item != null && item.icon != null ? new StyleBackground(item.icon) : new StyleBackground(StyleKeyword.None);
                _recentCells[i].EnableInClassList("hud-recent-cell--empty", item == null);
                if (changed && item != null) HudFx.Pop(_recentCells[i], 1.15f, 220);
            }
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
        public void PressDepartment(string id) => Press(id, false);

        /// <summary>The corgi (Mr Savage, 2026-12-23): the Dev cards and the Dev Console, without needing the dev overlay. Again = closes them.</summary>
        public void PressCorgi() => Press("dev", true);

        private void Press(string id, bool viaCorgi)
        {
            var dept = HudCatalog.Find(id);
            if (dept == null || (dept.DevOnly && !_devVisible && !viaCorgi)) return;

            if (ActiveDepartment == id)
            {
                if (id == "build" && _buildTucked) { BuildRaised?.Invoke(); return; }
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
                ShowBuildPanelNow();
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
            if (!anyOpen && (!dept.DevOnly || viaCorgi) && dept.Actions.Count > 0) _actions.Open(dept.Actions[0].Id);
            _hadOpenWindow = false;   // set by Tick once a window of this department is seen open
            _pressedAt = Time.unscaledTime;

            DepartmentChanged?.Invoke(id);
            SyncLit();
        }

        private void ShowBuildPanelNow()
        {
            _tuckRun++;
            _buildTucked = false;
            _buildClip.style.height = StyleKeyword.Null;
            _buildTab.AddToClassList("hud-dock-build-tab--away");
            _buildTab.pickingMode = PickingMode.Ignore;
        }

        /// <summary>Slides the build panel down behind the dock, or back up. Can be turned round halfway.</summary>
        public void TuckBuild(bool tuck)
        {
            if (_buildTucked == tuck) return;
            if (_buildSlot.panel == null || _buildSlot.resolvedStyle.display == DisplayStyle.None) { ShowBuildPanelNow(); return; }
            _buildTucked = tuck;
            int run = ++_tuckRun;
            float from = _buildClip.layout.height, full = 0f;
            foreach (var c in _buildClip.Children()) full = Mathf.Max(full, c.layout.yMax + c.resolvedStyle.marginBottom);
            float to = tuck ? 0f : full;
            _buildTab.EnableInClassList("hud-dock-build-tab--away", !tuck);
            _buildTab.pickingMode = tuck ? PickingMode.Position : PickingMode.Ignore;
            _buildClip.style.height = from;
            _buildClip.experimental.animation.Start(0f, 1f, tuck ? 240 : 280, (e, t) =>
            {
                if (run != _tuckRun) return;
                float k = tuck ? t * t * (3f - 2f * t) : 1f - (1f - t) * (1f - t) * (1f - t);
                e.style.height = Mathf.Lerp(from, to, k);
            }).OnCompleted(() => { if (run == _tuckRun) _buildClip.style.height = tuck ? new StyleLength(0f) : new StyleLength(StyleKeyword.Null); });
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
            FitCards();
        }

        /// <summary>Keeps the card row on screen: over the middle of the dock where there is room, else moved in from the edge (the dock
        /// itself goes left when the message log is docked beside it); narrower cards when the whole row does not fit.</summary>
        private void FitCards()
        {
            if (_cardViews.Count == 0 || _dock.panel == null) return;
            Rect screen = _dock.panel.visualTree.worldBound, dock = _dock.worldBound;
            if (float.IsNaN(dock.width) || dock.width < 1f || screen.width < 1f) return;
            CardRowFit.Fit(_cardViews.Count, dock.xMin, dock.width, SideDock.StripWidth + 8f, screen.width - 8f, out float card, out float left);
            foreach (var c in _cardViews) c.Card.style.width = card;
            _tray.style.alignSelf = Align.FlexStart;
            _tray.style.left = left - dock.xMin;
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
            FitCards();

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
            SetToolLit("corgi", ActiveDepartment == "dev");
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
