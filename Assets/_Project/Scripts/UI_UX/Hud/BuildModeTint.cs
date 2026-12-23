using UnityEngine;
using UnityEngine.UIElements;

namespace GameCore.Hud
{
    /// <summary>
    /// Build mode's blueprint look (HUD phase 3, 2026-12-21): a faint blue wash with a grid over the world, faded in over
    /// ~0.25 s. Its own UIDocument at the lowest sorting order, so every HUD element and world label draws above it, and it
    /// never takes a click (picking Ignore).
    /// </summary>
    public sealed class BuildModeTint
    {
        public const int SortingOrder = -100;
        private const string ObjectName = "BuildModeTint";

        private readonly VisualElement _wash;
        private bool _on;

        private BuildModeTint(VisualElement wash) { _wash = wash; }

        /// <summary>Makes the tint layer. Null if there is no panel to draw on.</summary>
        public static BuildModeTint Create(PanelSettings panel)
        {
            if (panel == null) return null;
            var old = GameObject.Find(ObjectName);
            if (old != null) Object.Destroy(old);

            // Built inactive, configured, then switched on: enabling a UIDocument first and configuring it after makes
            // UI Toolkit assert in RepaintPanels (see CLAUDE.md, second UIDocument for an overlay layer).
            var go = new GameObject(ObjectName);
            go.SetActive(false);
            Object.DontDestroyOnLoad(go);
            var doc = go.AddComponent<UIDocument>();
            doc.panelSettings = panel;
            doc.sortingOrder = SortingOrder;
            go.SetActive(true);

            var root = doc.rootVisualElement;
            root.pickingMode = PickingMode.Ignore;
            var wash = new VisualElement { name = "BuildModeTintWash", pickingMode = PickingMode.Ignore };
            wash.style.position = Position.Absolute;
            wash.style.left = 0; wash.style.right = 0; wash.style.top = 0; wash.style.bottom = 0;
            wash.style.backgroundColor = new Color(0.04f, 0.23f, 0.48f, 0.25f);   // was 0.20 (Mr Savage, 2026-12-22: 25% stronger)
            wash.style.backgroundImage = new StyleBackground(GridTexture());
            wash.style.backgroundRepeat = new BackgroundRepeat(Repeat.Repeat, Repeat.Repeat);
            wash.style.backgroundSize = new BackgroundSize(new Length(48, LengthUnit.Pixel), new Length(48, LengthUnit.Pixel));
            wash.style.opacity = 0f;
            wash.style.display = DisplayStyle.None;
            wash.style.transitionProperty = new System.Collections.Generic.List<StylePropertyName> { new StylePropertyName("opacity") };
            wash.style.transitionDuration = new System.Collections.Generic.List<TimeValue> { new TimeValue(0.25f, TimeUnit.Second) };
            root.Add(wash);
            return new BuildModeTint(wash);
        }

        public bool IsOn => _on;

        public void Show(bool on)
        {
            if (_wash == null || on == _on) return;
            _on = on;
            if (on)
            {
                _wash.style.display = DisplayStyle.Flex;
                _wash.schedule.Execute(() => { if (_on) _wash.style.opacity = 1f; }).StartingIn(16);
            }
            else
            {
                _wash.style.opacity = 0f;
                _wash.schedule.Execute(() => { if (!_on) _wash.style.display = DisplayStyle.None; }).StartingIn(300);
            }
        }

        /// <summary>One 48 px grid cell: a faint line on its top and left edges.</summary>
        private static Texture2D GridTexture()
        {
            const int n = 48;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear, name = "BuildGrid" };
            var clear = new Color(0, 0, 0, 0);
            var line = new Color(0.55f, 0.80f, 1f, 0.22f);
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                    px[y * n + x] = (x == 0 || y == 0) ? line : clear;
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }
    }
}
