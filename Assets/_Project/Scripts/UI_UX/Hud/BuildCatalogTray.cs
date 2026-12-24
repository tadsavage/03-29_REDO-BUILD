using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace GameCore.Hud
{
    /// <summary>
    /// The build catalogue (HUD phase 3, 2026-12-21): one panel above the dock with the tool row, category chips and a
    /// scrolling grid of item cards. Grouping is <see cref="BuildCatalog"/>; this only draws. Built into the existing
    /// build bar (BottomBarBuildUI), so the dock's build slot, pointer guards and show / hide keep working as before.
    /// </summary>
    public sealed class BuildCatalogTray
    {
        private const string LastPref = "BuildCatalog.Last";

        private readonly VisualElement _chips;
        private readonly ScrollView _grid;
        private readonly Action<ObjDataSO> _pick;
        private readonly Func<int> _capital;
        private readonly Dictionary<string, List<ObjDataSO>> _byGroup = new Dictionary<string, List<ObjDataSO>>();
        private readonly Dictionary<string, Button> _chipButtons = new Dictionary<string, Button>();
        private readonly List<(Button card, int cost)> _cards = new List<(Button, int)>();
        private VisualElement _toolRow;
        private string _current;
        private bool _devVisible;
        private int _lastCapital = int.MinValue;

        public string Current => _current;

        public BuildCatalogTray(VisualElement bar, VisualElement toolRow, Action<ObjDataSO> pick, Func<int> capital)
        {
            _pick = pick;
            _capital = capital;

            var sheet = Resources.Load<StyleSheet>("UI/BuildCatalog");
            if (sheet != null) bar.styleSheets.Add(sheet);
            else Debug.LogWarning("[BuildCatalogTray] Resources/UI/BuildCatalog.uss not found - the catalogue will be unstyled.");
            bar.AddToClassList("bc-bar");

            var top = new VisualElement { name = "BuildCatalogTop", pickingMode = PickingMode.Ignore };
            top.AddToClassList("bc-top");
            if (toolRow != null) { toolRow.RemoveFromHierarchy(); toolRow.AddToClassList("bc-tools"); top.Add(toolRow); _toolRow = toolRow; ReadableFont.ApplyAll(toolRow); }
            var hint = new Label("Right-click to close this menu  ·  Esc to cancel build") { pickingMode = PickingMode.Ignore };
            hint.AddToClassList("bc-hint");
            ReadableFont.Apply(hint);
            top.Add(hint);

            _chips = new VisualElement { name = "BuildCatalogChips", pickingMode = PickingMode.Ignore };
            _chips.AddToClassList("bc-chips");

            _grid = new ScrollView(ScrollViewMode.Vertical) { name = "BuildCatalogGrid" };
            _grid.AddToClassList("bc-grid");
            _grid.contentContainer.AddToClassList("bc-grid-content");
            _grid.horizontalScrollerVisibility = ScrollerVisibility.Hidden;

            bar.Add(top);
            bar.Add(_chips);
            bar.Add(_grid);
        }

        /// <summary>(Re)fills the catalogue from the scene's build lists: (list name, its items).</summary>
        public void SetItems(IEnumerable<(string source, IEnumerable<ObjDataSO> items)> lists)
        {
            _byGroup.Clear();
            foreach (var (source, items) in lists)
            {
                if (items == null) continue;
                foreach (var item in items)
                {
                    if (item == null) continue;
                    string g = BuildCatalog.GroupFor(source, item.objName);
                    if (!_byGroup.TryGetValue(g, out var list)) _byGroup[g] = list = new List<ObjDataSO>();
                    if (!list.Contains(item)) list.Add(item);
                }
            }
            BuildChips();
            ReadableFont.ApplyAll(_toolRow);   // the tool buttons' labels may be filled in after the constructor
            string want = _current ?? PlayerPrefs.GetString(LastPref, "racking");
            Select(IsShown(want) ? want : FirstShown());
        }

        /// <summary>Waypoints are a dev tool: their chip only shows with the dev overlay on.</summary>
        public bool DevVisible
        {
            get => _devVisible;
            set
            {
                if (_devVisible == value) return;
                _devVisible = value;
                foreach (var g in BuildCatalog.Groups)
                    if (g.DevOnly && _chipButtons.TryGetValue(g.Id, out var b))
                        b.style.display = value ? DisplayStyle.Flex : DisplayStyle.None;
                if (!IsShown(_current)) Select(FirstShown());
            }
        }

        /// <summary>Greys out cards the player cannot pay for. Cheap: only redraws when the balance changes.</summary>
        public void Tick()
        {
            int cash = _capital != null ? _capital() : int.MaxValue;
            if (cash == _lastCapital) return;
            _lastCapital = cash;
            foreach (var (card, cost) in _cards) card.EnableInClassList("bc-card--poor", cost > cash);
        }

        private ObjDataSO _pickedItem;

        /// <summary>The card of the item being placed stays lit until another is picked or the build panel closes.</summary>
        private void MarkPicked(Button card)
        {
            _pickedItem = null;
            foreach (var (c, item) in _cardItems) { bool on = c == card; c.EnableInClassList("bc-card--on", on); if (on) _pickedItem = item; }
        }

        /// <summary>An item picked from outside the catalogue (the dock's recent-builds quad): its tab opens with its card lit.</summary>
        public void ShowPicked(ObjDataSO item)
        {
            _pickedItem = item;
            foreach (var g in BuildCatalog.Groups)
                if (IsShown(g.Id) && _byGroup[g.Id].Contains(item)) { Select(g.Id); return; }
        }

        /// <summary>Build panel closed: nothing stays lit, and the catalogue goes back to its first tab.</summary>
        public void ResetHighlights()
        {
            _pickedItem = null;
            foreach (var (c, _) in _cardItems) c.EnableInClassList("bc-card--on", false);
            string first = FirstShown();
            if (first != null) Select(first);
        }

        private readonly List<(Button card, ObjDataSO item)> _cardItems = new List<(Button, ObjDataSO)>();

        public void Select(string id)
        {
            if (id == null) return;
            _current = id;
            PlayerPrefs.SetString(LastPref, id);
            foreach (var kv in _chipButtons) kv.Value.EnableInClassList("bc-chip--on", kv.Key == id);

            _grid.Clear();
            _cards.Clear();
            _cardItems.Clear();
            _lastCapital = int.MinValue;
            if (_byGroup.TryGetValue(id, out var items))
                foreach (var item in items)
                {
                    var card = MakeCard(item);
                    _cardItems.Add((card, item));
                    if (item == _pickedItem) card.AddToClassList("bc-card--on");
                    _grid.Add(card);
                }
            _grid.scrollOffset = Vector2.zero;
            _grid.schedule.Execute(() => _grid.scrollOffset = Vector2.zero);
            Tick();
        }

        private bool IsShown(string id)
        {
            var g = BuildCatalog.Find(id);
            return g != null && _byGroup.ContainsKey(id) && (!g.DevOnly || _devVisible);
        }

        private string FirstShown()
        {
            foreach (var g in BuildCatalog.Groups) if (IsShown(g.Id)) return g.Id;
            return null;
        }

        private void BuildChips()
        {
            _chips.Clear();
            _chipButtons.Clear();
            foreach (var g in BuildCatalog.Groups)
            {
                if (!_byGroup.ContainsKey(g.Id)) continue;   // an empty group gets no chip
                string id = g.Id;
                var chip = new Button(() => { HudFx.Sound("UIClick"); Select(id); }) { text = g.Label, name = "BuildChip_" + id, focusable = false };
                chip.AddToClassList("bc-chip");
                ReadableFont.Apply(chip, true);
                if (g.DevOnly) { chip.AddToClassList("bc-chip--dev"); chip.style.display = _devVisible ? DisplayStyle.Flex : DisplayStyle.None; }
                _chipButtons[id] = chip;
                _chips.Add(chip);
            }
        }

        // An office is drawn by dragging, so its price starts at the smallest size; the office chair is sold with its desk.
        private static int CostOf(ObjDataSO item) =>
            item.id == PlacementStateMachine.BuyerOfficeItem ? RoomRules.Price(RoomType.BuyerOffice, 5, 5)
            : RoomRules.ExtraPrice(item.id) > 0 ? RoomRules.ExtraPrice(item.id) : item.cost;

        private static string NameOf(ObjDataSO item) => item.id == RoomRules.ChairId ? "Office Chair + Desk" : item.objName;

        private Button MakeCard(ObjDataSO item)
        {
            Button card = null;
            card = new Button(() =>
            {
                int cash = _capital != null ? _capital() : int.MaxValue;
                if (CostOf(item) > cash) HudFx.Sound("InvalidPlace");   // still clickable, but it says no
                else { HudFx.Sound("UIClick"); HudFx.Pop(card, 1.12f, 220); }
                MarkPicked(card);
                _pick?.Invoke(item);
            }) { name = "BuildCard", focusable = false, tooltip = NameOf(item) };
            card.AddToClassList("bc-card");

            var icon = new VisualElement { pickingMode = PickingMode.Ignore };
            icon.AddToClassList("bc-card-icon");
            if (item.icon != null) icon.style.backgroundImage = new StyleBackground(item.icon);
            card.Add(icon);

            var name = new Label(NameOf(item)) { pickingMode = PickingMode.Ignore };
            name.AddToClassList("bc-card-name");
            ReadableFont.Apply(name, true);
            card.Add(name);

            var price = new Label(item.cost > 0 ? "$" + item.cost.ToString("N0") : "Free") { pickingMode = PickingMode.Ignore };
            int cost = CostOf(item);
            if (item.id == PlacementStateMachine.BuyerOfficeItem) price.text = "from $" + cost.ToString("N0");
            else if (cost != item.cost) price.text = "$" + cost.ToString("N0");
            price.AddToClassList("bc-card-price");
            ReadableFont.Apply(price, true);
            card.Add(price);

            _cards.Add((card, cost));
            return card;
        }
    }
}
