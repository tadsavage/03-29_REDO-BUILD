using System;
using System.Collections.Generic;
using System.Linq;
using GameCore.Economy;
using GameCore.Services;
using UnityEngine;
using UnityEngine.UIElements;

namespace GameCore.Hud
{
    /// <summary>
    /// Base of the live HUD widgets (doors, shifts, morale; 2026-12-22). One card, three looks: inside the side dock's frame (the dock draws
    /// the header), floating over the game with its own header, or a compact tile in the bottom bar. A widget only fills
    /// <see cref="Build"/> per place and <see cref="Refresh"/> twice a second; moving, docking and saving is <see cref="DockableHudCard"/>'s job.
    /// </summary>
    public abstract class HudWidget
    {
        public static readonly Color Ink = new Color(0.93f, 0.96f, 1f), Dim = new Color(0.62f, 0.72f, 0.82f), Red = new Color(0.90f, 0.27f, 0.23f),
            Amber = new Color(1f, 0.70f, 0.20f), Green = new Color(0.36f, 0.82f, 0.46f), Blue = new Color(0.33f, 0.66f, 0.96f), Slate = new Color(0.27f, 0.36f, 0.47f);

        protected readonly VisualElement Card;
        protected VisualElement Body;
        protected HudPlace Place { get; private set; }
        public DockableHudCard Dock { get; private set; }

        readonly HudCardHeader _header;
        readonly HudSideInfo _info;

        /// <summary>Compact size in the bottom bar.</summary>
        protected abstract float TrayWidth { get; }
        protected const float TrayHeight = 102f, FloatWidth = SideDock.FrameWidth;

        protected abstract void Build(HudPlace place);
        protected abstract void Refresh();
        /// <summary>Reads the game (also while the widget is hidden: the tab's number comes from it).</summary>
        protected abstract void Collect();
        protected abstract HudTabStatus Status();

        protected HudWidget(string prefKey, HudSideInfo info, Func<VisualElement> floatRoot, Vector2 defaultFloat)
        {
            _info = info;
            info.DefaultSide = true;
            info.Status = Status;
            Card = new VisualElement { name = "Widget_" + info.Title, pickingMode = PickingMode.Position };
            var sheet = Resources.Load<StyleSheet>("UI/SideDock");
            if (sheet != null) Card.styleSheets.Add(sheet);
            Card.AddToClassList("hw-card");

            _header = new HudCardHeader(info, () => Dock);
            Card.Add(_header);
            Body = new VisualElement { pickingMode = PickingMode.Ignore }; Body.AddToClassList("hw-body");
            Card.Add(Body);

            Dock = new DockableHudCard(Card, Card, floatRoot, prefKey, DockableHudCard.ZoneLeft, false, defaultFloat, null, true, _header.Buttons)
            { Side = info, ApplyPlace = Apply };
            Card.schedule.Execute(Tick).Every(500);
        }

        public void Restore() { if (!Dock.Restore()) Card.schedule.Execute(() => Dock.Restore()).ExecuteLater(250); }

        void Apply(HudPlace place)
        {
            Place = place;
            Card.EnableInClassList("hw-card--floating", place == HudPlace.Floating);
            Card.EnableInClassList("hw-card--tray", place == HudPlace.Tray);
            _header.Shown = place == HudPlace.Floating;
            if (place == HudPlace.Floating) { Card.style.width = FloatWidth; Card.style.height = _info.Wanted; }
            else if (place == HudPlace.Tray)
            {
                Card.style.width = TrayWidth; Card.style.height = TrayHeight;
                Card.style.marginLeft = Card.style.marginRight = 6;
            }
            Body.Clear();
            Build(place);
            Update();
        }

        void Tick()
        {
            if (Card.panel == null || !ServiceLocator.TryGet<SimulationTimeService>(out var clock) || clock == null) return;
            Update();
        }

        void Update()
        {
            try
            {
                Collect();
                if (!Dock_OnScreen()) return;
                if (Place == HudPlace.Floating) Card.style.height = _info.Wanted;
                Refresh();
            }
            catch (Exception e) { Debug.Log($"[HudWidget] {_info.Title}: {e.Message}"); }
        }

        bool Dock_OnScreen() => Dock == null || Dock.OnScreen;

        // ── small builders ───────────────────────────────────────────────────

        protected static VisualElement Box(string cls = null, VisualElement parent = null)
        {
            var e = new VisualElement { pickingMode = PickingMode.Ignore };
            if (cls != null) foreach (var c in cls.Split(' ')) e.AddToClassList(c);
            parent?.Add(e);
            return e;
        }

        protected static Label Text(VisualElement parent, float size, Color color, bool bold = false, string text = "")
        {
            var l = new Label(text) { pickingMode = PickingMode.Ignore };
            l.AddToClassList("hw-text"); if (bold) l.AddToClassList("hw-bold");
            l.style.fontSize = size; l.style.color = color;
            parent?.Add(l);
            return l;
        }

        /// <summary>A rounded bar; returns the fill (set its width in percent, it glides).</summary>
        protected static VisualElement Bar(VisualElement parent, float height = 8f)
        {
            var bar = Box("hw-bar", parent); bar.style.height = height;
            return Box("hw-bar-fill", bar);
        }

        protected static void SetBar(VisualElement fill, float t, Color c) { fill.style.width = Length.Percent(Mathf.Clamp01(t) * 100f); fill.style.backgroundColor = c; }

        protected static void SetText(Label l, string s) { if (l.text != s) l.text = s; }

        // ── the crew ─────────────────────────────────────────────────────────

        /// <summary>Everyone the player employs and can roster (not the guard, truck drivers or anyone let go).</summary>
        protected static List<EmployeeIdentity> Crew()
        {
            var reg = EmployeeRegistry.Instance;
            return reg == null ? new List<EmployeeIdentity>() : reg.All.Where(e => e != null && e.Record != null && !e.SystemManaged
                && e.Record.role != EmployeeRole.TruckDriver && e.Record.role != EmployeeRole.Security && e.Record.status == EmploymentStatus.Active).ToList();
        }

        static FreeLookCamera s_cam;
        /// <summary>Glides the camera to a spot (only ever from a click).</summary>
        public static void FlyTo(Vector3 where, float distance = 22f)
        {
            if (s_cam == null) s_cam = UnityEngine.Object.FindAnyObjectByType<FreeLookCamera>();
            if (s_cam != null) s_cam.ZoomOnto(where, distance, 0.8f);
        }
    }
}
