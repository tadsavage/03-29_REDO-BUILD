using System;
using System.Collections.Generic;
using UnityEngine;

namespace GameCore.Hud
{
    public enum HudAlertLevel { Warning, Danger, Good }

    public sealed class HudAlert
    {
        public string Key, Title, Detail;
        public HudAlertLevel Level;
        public Action Click;        // what a click does instead of flying there (open a window)
        public string ClickHint;
        public Vector3? Where;      // where the camera flies when the card is clicked; null = nowhere to go
        public bool OneShot;       // a one-off event (a fine): stays until dismissed or its life runs out
        public float RaisedAt;     // unscaled seconds
        public float ExpiresAt;    // one-shots only; 0 = never
        public bool Dismissed;     // a dismissed state alert stays hidden while its condition holds
        internal bool Seen;        // kept by the current sweep
    }

    /// <summary>
    /// The alert list behind the bell (HUD phase 2, 2026-12-21). Pure data: the rules that decide what is worth an alert are the static
    /// helpers here (tested by HudAlertsTests), the scene checks live in <see cref="HudAlertsRuntime"/>, the look in <see cref="HudAlertBell"/>.
    /// Two kinds: STATE alerts (a truck waiting for a door, an order at risk, cash low...) are re-kept every sweep and vanish once their condition
    /// clears; ONE-SHOT alerts (a fine, a stuck machine) stay until dismissed or their life runs out. Alerts never pause or move anything.
    /// </summary>
    public static class HudAlerts
    {
        public const int AtRiskMinutes = 60, HeldMinutes = 30, CashFloor = 15000;

        static readonly Dictionary<string, HudAlert> _all = new Dictionary<string, HudAlert>();
        static readonly List<HudAlert> _active = new List<HudAlert>();
        static bool _dirty = true;

        public static event Action Changed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { _all.Clear(); _active.Clear(); _dirty = true; Changed = null; }

        public static void ResetForTests() => ResetStatics();

        // ── rules ────────────────────────────────────────────────────────────

        /// <summary>An outbound order not finished within an hour of its deadline (or past it).</summary>
        public static bool OrderAtRisk(int nowAbs, int deadlineAbs, bool done) => !done && nowAbs >= deadlineAbs - AtRiskMinutes;

        /// <summary>A loaded trailer still standing at its door half an hour after its deadline.</summary>
        public static bool TrailerHeld(int nowAbs, int deadlineAbs, bool loaded, bool docked) => loaded && docked && nowAbs >= deadlineAbs + HeldMinutes;

        public static bool CashLow(long capital) => capital < CashFloor;

        // ── list ─────────────────────────────────────────────────────────────

        /// <summary>Visible alerts, newest first.</summary>
        public static IReadOnlyList<HudAlert> Active
        {
            get
            {
                if (_dirty)
                {
                    _active.Clear();
                    foreach (var a in _all.Values) if (!a.Dismissed) _active.Add(a);
                    _active.Sort((x, y) => y.RaisedAt.CompareTo(x.RaisedAt));
                    _dirty = false;
                }
                return _active;
            }
        }

        public static int DangerCount { get { int n = 0; foreach (var a in Active) if (a.Level == HudAlertLevel.Danger) n++; return n; } }

        static void Touch() { _dirty = true; Changed?.Invoke(); }

        /// <summary>A one-off event. Raising the same key again refreshes its text and brings it back if it was dismissed.</summary>
        public static void Raise(string key, HudAlertLevel level, string title, string detail, Vector3? where, float lifeSeconds, float now)
        {
            if (string.IsNullOrEmpty(key)) return;
            _all[key] = new HudAlert
            {
                Key = key, Level = level, Title = title, Detail = detail, Where = where, OneShot = true,
                RaisedAt = now, ExpiresAt = lifeSeconds > 0f ? now + lifeSeconds : 0f,
            };
            Touch();
        }

        public static void Raise(string key, HudAlertLevel level, string title, string detail, Vector3? where, float lifeSeconds = 0f)
            => Raise(key, level, title, detail, where, lifeSeconds, Time.unscaledTime);

        static bool _sweeping;

        /// <summary>Start of a state check: every state alert not kept before <see cref="EndSweep"/> is removed.</summary>
        public static void BeginSweep()
        {
            _sweeping = true;
            foreach (var a in _all.Values) a.Seen = false;
        }

        /// <summary>A state condition holds: create the alert, or keep (and update) the one already there. A dismissed one stays hidden.</summary>
        public static void Keep(string key, HudAlertLevel level, string title, string detail, Vector3? where, Action click = null, string clickHint = null)
        {
            if (string.IsNullOrEmpty(key)) return;
            if (_all.TryGetValue(key, out var a) && !a.OneShot)
            {
                a.Seen = true;
                bool changed = a.Level != level || a.Title != title || a.Detail != detail;
                a.Level = level; a.Title = title; a.Detail = detail; a.Where = where; a.Click = click; a.ClickHint = clickHint;
                if (changed && !a.Dismissed) Touch();
                return;
            }
            _all[key] = new HudAlert { Key = key, Level = level, Title = title, Detail = detail, Where = where, Click = click, ClickHint = clickHint, RaisedAt = Time.unscaledTime, Seen = true };
            Touch();
        }

        public static void EndSweep()
        {
            if (!_sweeping) return;
            _sweeping = false;
            List<string> gone = null;
            foreach (var kv in _all)
                if (!kv.Value.OneShot && !kv.Value.Seen) (gone ??= new List<string>()).Add(kv.Key);
            if (gone == null) return;
            foreach (var k in gone) _all.Remove(k);
            Touch();
        }

        /// <summary>Removes one-shots whose life is over.</summary>
        public static void Expire(float now)
        {
            List<string> gone = null;
            foreach (var kv in _all)
                if (kv.Value.OneShot && kv.Value.ExpiresAt > 0f && now >= kv.Value.ExpiresAt) (gone ??= new List<string>()).Add(kv.Key);
            if (gone == null) return;
            foreach (var k in gone) _all.Remove(k);
            Touch();
        }

        /// <summary>The X on a card. A one-shot goes for good; a state alert hides until its condition clears and comes back.</summary>
        public static void Dismiss(string key)
        {
            if (!_all.TryGetValue(key, out var a)) return;
            if (a.OneShot) _all.Remove(key); else a.Dismissed = true;
            Touch();
        }

        /// <summary>A new scene (load / new game / main menu): nothing carries over.</summary>
        public static void Clear() { _all.Clear(); Touch(); }
    }
}
