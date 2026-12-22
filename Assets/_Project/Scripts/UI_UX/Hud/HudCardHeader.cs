using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace GameCore.Hud
{
    /// <summary>The title bar a side-dock card wears while it FLOATS over the game: the same icon, title and live status line as its frame in
    /// the dock, a button for the full window and one that sends the card back to the strip. Shown only while floating.</summary>
    public sealed class HudCardHeader : VisualElement
    {
        readonly HudSideInfo _info; readonly Label _status;
        /// <summary>Extra buttons go in here, left of the standard ones.</summary>
        public readonly VisualElement Tools;
        /// <summary>The header's own buttons (a press on them must not drag the card).</summary>
        public readonly VisualElement[] Buttons;

        public HudCardHeader(HudSideInfo info, Func<DockableHudCard> card)
        {
            _info = info;
            pickingMode = PickingMode.Position;
            var sheet = Resources.Load<StyleSheet>("UI/SideDock");
            if (sheet != null) styleSheets.Add(sheet);
            AddToClassList("sd-header"); style.height = SideDock.HeaderHeight;

            var icon = new VisualElement { pickingMode = PickingMode.Ignore }; icon.AddToClassList("sd-header-icon"); info.SetIcon(icon);
            var title = new Label(info.Title.ToUpperInvariant()) { pickingMode = PickingMode.Ignore }; title.AddToClassList("sd-title");
            _status = new Label { pickingMode = PickingMode.Ignore }; _status.AddToClassList("sd-status");
            Tools = new VisualElement { pickingMode = PickingMode.Ignore }; Tools.style.flexDirection = FlexDirection.Row; Tools.style.flexShrink = 0;
            Add(icon); Add(title); Add(_status); Add(Tools);

            var buttons = new List<VisualElement>();
            if (info.OpenFull != null) buttons.Add(SideDock.IconButton(HudGlyph.Kind.Expand, info.OpenFullTip ?? "Open the full window", info.OpenFull));
            buttons.Add(SideDock.IconButton(HudGlyph.Kind.DoubleLeft, "Send back to the side strip", () => { HudFx.Sound("UIClick"); card()?.SendToSide(); }));
            foreach (var b in buttons) Add(b);
            Buttons = buttons.ToArray();
            schedule.Execute(Refresh).Every(500);
        }

        public bool Shown { set { style.display = value ? DisplayStyle.Flex : DisplayStyle.None; if (value) Refresh(); } }

        void Refresh()
        {
            if (_info.Status == null || style.display == DisplayStyle.None) return;
            HudTabStatus st;
            try { st = _info.Status(); } catch (Exception) { return; }   // no game loaded yet
            if (_status.text != (st.Line ?? "")) _status.text = st.Line ?? "";
            _status.style.color = st.Alert ? new Color(1f, 0.62f, 0.55f) : new Color(0.66f, 0.78f, 0.90f);
        }
    }
}
