using System.Collections.Generic;
using GameCore.Economy;
using GameCore.Inventory;
using UnityEngine;

namespace GameCore.Hud
{
    /// <summary>Every number and decision behind the living side dock (2026-12-24): when it heats up, smokes, pours coins or gets a rainbow.
    /// No scene, no drawing, so it is tested on its own. The show is <see cref="DockMood"/>.</summary>
    public static class DockMoodRules
    {
        /// <summary>Cash limits for heat 1 (dull red), 2 (orange, sparks) and 3 (flames).</summary>
        public static readonly int[] HeatBelow = { 40000, 25000, HudAlerts.CashFloor };
        /// <summary>Crew morale limits for smoke 1 (thin) and 2 (dark, embers).</summary>
        public static readonly float[] SmokeBelow = { 45f, 25f };
        /// <summary>Order money landing together: coins, bulbs, reels.</summary>
        public static readonly int[] JackpotFrom = { 20000, 35000, 50000 };

        public const float HappyFrom = 75f, CozyFrom = 60f;
        /// <summary>A level is only left again this far past its limit, so it does not flicker on the line.</summary>
        public const int CashMargin = 2000; public const float MoraleMargin = 3f;
        /// <summary>Order money this close together (real seconds) is one payday: goods and handling are booked one after the other.</summary>
        public const float PaydayGap = 1.5f;
        /// <summary>Morale has to have been low this long (game minutes) before getting out of it earns the rain and the rainbow.</summary>
        public const int BadSpellMinutes = 60;
        public const float WispEvery = 125f, FiremanEvery = 240f;
        public const int NightFrom = 20, NightTo = 5, MaxFireflies = 24;

        public static int Heat(int cash, int was)
        {
            int level = 0;
            for (int i = 0; i < HeatBelow.Length; i++) if (cash < HeatBelow[i] + (was > i ? CashMargin : 0)) level = i + 1;
            return level;
        }

        /// <param name="morale">Crew average, negative with no crew.</param>
        public static int Smoke(float morale, int was)
        {
            if (morale < 0f) return 0;
            int level = 0;
            for (int i = 0; i < SmokeBelow.Length; i++) if (morale < SmokeBelow[i] + (was > i ? MoraleMargin : 0f)) level = i + 1;
            return level;
        }

        public static int Jackpot(int amount)
        {
            int tier = 0;
            foreach (int from in JackpotFrom) if (amount >= from) tier++;
            return tier;
        }

        /// <summary>Only money earned with orders rains coins: no refunds, loans, dev money or loaded saves.</summary>
        public static bool IsPayday(string reason) => reason == FinanceCategory.CasePick || reason == FinanceCategory.Handling;

        public static bool IsNight(int hour) => hour >= NightFrom || hour < NightTo;
        /// <summary>The day a night belongs to: after midnight it is still the evening before.</summary>
        public static int NightOfDay(int day, int hour) => hour < NightTo ? day - 1 : day;

        /// <summary>How many orders went out that day, or 0 if even one was late or a late one is still waiting.</summary>
        public static int PerfectOrders(IEnumerable<OrderData> history, IEnumerable<OrderData> active, int day)
        {
            int n = 0;
            if (active != null) foreach (var o in active) if (o != null && o.HasBeenFined) return 0;
            if (history == null) return 0;
            foreach (var o in history)
            {
                if (o == null || o.ClosedDayNumber != day || o.Status != OrderData.OrderStatus.Shipped) continue;
                if (o.HasBeenFined) return 0;
                n++;
            }
            return n;
        }
    }

    /// <summary>Adds up order money that lands together and hands it over once, when it has gone quiet.</summary>
    public sealed class PaydayCounter
    {
        int _sum; float _last;
        public void Add(int amount, float now) { if (amount <= 0) return; _sum += amount; _last = now; }
        public void Clear() => _sum = 0;
        public int Take(float now)
        {
            if (_sum == 0 || now - _last < DockMoodRules.PaydayGap) return 0;
            int s = _sum; _sum = 0; return s;
        }
    }
}
