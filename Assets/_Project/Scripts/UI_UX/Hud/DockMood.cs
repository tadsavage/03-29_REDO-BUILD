using System;
using System.Collections.Generic;
using System.Linq;
using GameCore.Economy;
using GameCore.Events;
using GameCore.Events.Payloads;
using GameCore.Inventory;
using GameCore.Services;
using UnityEngine;
using UnityEngine.UIElements;

namespace GameCore.Hud
{
    /// <summary>
    /// The living side dock (Mr Savage, 2026-12-24): money trouble makes it glow and burn, an unhappy crew makes it smoke, a big payday pours
    /// coins, a crew that has recovered gets rain and a rainbow. This half reads the game twice a second and decides; the other half
    /// (DockMood.Show.cs) moves and draws, and DockMood.Hover.cs explains it when the mouse rests on it. Rules and numbers: <see cref="DockMoodRules"/>. Pure decoration: it never takes the mouse and never
    /// changes the game. Runs on unscaled time, so it also moves while paused.
    /// </summary>
    public sealed partial class DockMood
    {
        public enum Level { Full, Calm, Off }
        const string Pref = "Hud.LivelyDock";
        public static Level Setting
        {
            get => (Level)Mathf.Clamp(PlayerPrefs.GetInt(Pref, 0), 0, 2);
            set { PlayerPrefs.SetInt(Pref, (int)value); PlayerPrefs.Save(); }
        }

        public static DockMood Current { get; private set; }
        /// <summary>The money box in the top bar: coins fly there, and it glows when the dock is on fire.</summary>
        public static VisualElement MoneyBox;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void ResetStatics() { Current = null; MoneyBox = null; }

        readonly SideDock _dock;
        readonly DockFxLayer _back, _inStrip, _front;
        readonly VisualElement _root;
        readonly PaydayCounter _payday = new PaydayCounter();
        EventManager _events;

        // what the game says
        int _heat, _smoke, _perfect; float _morale = -1f; long _minute = -1, _badSince = -1;
        // for looking at a level without playing up to it
        int? _testCash; float? _testMorale; int _testPerfect = -1;

        static float Now => Time.unscaledTime;
        bool Calm => Setting == Level.Calm;

        public DockMood(SideDock dock, VisualElement documentRoot)
        {
            Current?.Dispose();
            Current = this; _dock = dock; _root = documentRoot;
            _back = new DockFxLayer("DockFxBack", PaintBack); _inStrip = new DockFxLayer("DockFxStrip", PaintStrip); _front = new DockFxLayer("DockFxFront", PaintFront);
            _inStrip.style.overflow = Overflow.Hidden; _inStrip.style.borderTopRightRadius = _inStrip.style.borderBottomRightRadius = 14;
            documentRoot.Insert(documentRoot.IndexOf(dock.Root), _back);
            documentRoot.Insert(documentRoot.IndexOf(dock.Root) + 1, _front);
            dock.Strip.Insert(0, _inStrip);
            _front.schedule.Execute(Step).Every(16);
            _front.schedule.Execute(Sense).Every(500);
            _front.schedule.Execute(Hover).Every(100);
        }

        void Dispose()
        {
            _events?.Unsubscribe<TransactionData>(GameEvents.Economy.OnTransactionApplied, OnMoney);
            _events = null; CloseTip();
            _back.RemoveFromHierarchy(); _inStrip.RemoveFromHierarchy(); _front.RemoveFromHierarchy(); _reels?.RemoveFromHierarchy();
            if (Current == this) Current = null;
        }

        /// <summary>Pretends for a while (Dev / tests in Play): cash and morale to show, null = the real ones again.</summary>
        public void Pretend(int? cash, float? morale, int perfectOrders = -1) { _testCash = cash; _testMorale = morale; _testPerfect = perfectOrders; Sense(); }

        void OnMoney(string _, TransactionData t)
        {
            if (Current == this && t.Amount > 0 && DockMoodRules.IsPayday(t.Reason)) _payday.Add(t.Amount, Now);
        }

        internal static bool HalIsPlaying()
        {
            var bot = GameCore.Diagnostics.PlaytestBot.Instance;
            return bot != null && bot.Running && !bot.ObserveOnly;
        }

        void Sense()
        {
            if (_events != EventManager.Instance)
            {
                _events?.Unsubscribe<TransactionData>(GameEvents.Economy.OnTransactionApplied, OnMoney);
                _events = EventManager.Instance;
                _events?.Subscribe<TransactionData>(GameEvents.Economy.OnTransactionApplied, OnMoney);
            }
            ServiceLocator.TryGet<SimulationTimeService>(out var clock); ServiceLocator.TryGet<MoneyService>(out var money);
            bool on = Setting != Level.Off && clock != null && money != null && _front.panel != null && !HalIsPlaying();
            if (!on) { _heat = _smoke = _perfect = 0; _morale = -1f; _minute = _badSince = -1; _payday.Clear(); StopShow(); return; }

            long minute = clock.Day * 1440L + clock.Hour * 60 + clock.Minute;
            // Another save was loaded (or the game has just begun): take the new state as it is, without steam, rain or coins.
            bool jumped = _minute < 0 || minute < _minute || minute - _minute > 240;
            _minute = minute;
            if (jumped) { _payday.Clear(); _badSince = -1; }

            int heat = DockMoodRules.Heat(_cash = _testCash ?? money.CurrentCapital, jumped ? 0 : _heat);
            if (!jumped && heat < _heat) Steam();
            _heat = heat;

            var crew = HudWidget.Crew();
            _morale = _testMorale ?? (crew.Count == 0 ? -1f : crew.Average(e => e.Record.morale));
            int smoke = DockMoodRules.Smoke(_morale, jumped ? 0 : _smoke);
            if (smoke > 0) { if (_badSince < 0) _badSince = minute; }
            else
            {
                // Out of a real bad spell (not because everybody left): the weather turns.
                if (!jumped && _smoke > 0 && _morale >= 0f && _badSince >= 0 && (_testMorale.HasValue || minute - _badSince >= DockMoodRules.BadSpellMinutes)) RainThenRainbow();
                _badSince = -1;
            }
            _smoke = smoke;

            _perfect = 0;
            if (_testPerfect >= 0) _perfect = _testPerfect;
            else if (!Calm && DockMoodRules.IsNight(clock.Hour) && ServiceLocator.TryGet<OrderService>(out var orders) && orders != null)
                _perfect = DockMoodRules.PerfectOrders(orders.OrderHistory, orders.ActiveOrders, DockMoodRules.NightOfDay(clock.Day, clock.Hour));
            _perfect = Mathf.Min(_perfect, DockMoodRules.MaxFireflies);

            int paid = _payday.Take(Now);
            if (DockMoodRules.Jackpot(paid) > 0) Jackpot(paid);
        }
    }
}
