using System;
using System.Collections.Generic;
using UnityEngine;
using GameCore.Services;
using GameCore.Events;

namespace GameCore.Economy
{
    /// <summary>
    /// Back Office: specialist staff the player pays for by the hour, each unlocking a convenience.
    /// First specialist: the BUYER, who buys everything an order is short of at the press of "Order for me"
    /// (see <see cref="GameCore.Inventory.OrderBuyPlanner"/> and BuyerAutopilotOverlay).
    ///
    /// LEVELS: 0 = nobody, 1 = Buyer I (cheaper, makes mistakes now and then), 2 = Buyer II (never slips; the level
    /// where "better deals" will live). One Buyer at a time: switching level replaces the current one.
    ///
    /// PAY: a Buyer is an admin-type role, paid like the player's Admins: the average hourly wage of the Active Admin
    /// employees, or <see cref="DefaultAdminRate"/> (middle of the $20-$40 admin hiring range) when there are none.
    /// Buyer II earns <see cref="LevelTwoPayMultiple"/> x that. Billed every game hour under Wages > Hourly Wages for as
    /// long as the role is filled.
    ///
    /// Persisted in SaveData.backOfficeHires as "Buyer:N" (empty in older saves). Later this becomes a real hire
    /// through the Hiring Board with an avatar in an office; the service is the seam.
    /// </summary>
    public class BackOfficeService : IService
    {
        /// <summary>Admin candidates are generated at $20-$40/hr (EmployeeGenerator.WageTable "ADMIN"); this is the middle.</summary>
        public const int DefaultAdminRate = 30;
        public const float LevelTwoPayMultiple = 1.5f;
        /// <summary>Chance per shortage line that a Buyer I slips (orders one pallet too few).</summary>
        public const float LevelOneMistakeChance = 0.2f;

        /// <summary>Office hours: 9 to 5, with lunch in the break room from noon to 1 (unpaid).</summary>
        public const int WorkStartHour = 9, LunchHour = 12, WorkEndHour = 17;

        private static readonly string[] FirstNames = { "Jane", "Maria", "Priya", "Chloe", "Dana", "Rosa", "Leah", "Tessa", "Nadia", "Grace" };
        private static readonly string[] LastNames = { "Doe", "Park", "Okafor", "Bennett", "Rossi", "Nguyen", "Haddad", "Larsen", "Quinn", "Moreau" };

        private int _buyerLevel;
        private string _buyerName = "";
        /// <summary>The current Buyer's name (kept when she is swapped between levels, new when hired from nobody).</summary>
        public string BuyerName => string.IsNullOrEmpty(_buyerName) ? "Your" : _buyerName;
        private MoneyService _money;
        private EventManager _events;

        /// <summary>Raised whenever the Buyer changes (or a save is loaded).</summary>
        public event Action OnChanged;

        public void Initialize()
        {
            _events = EventManager.Instance;
            ServiceLocator.TryGet(out _money);
            _events?.Subscribe<int>(GameEvents.Time.OnHourChanged, OnHourChanged);
        }

        public void Shutdown()
        {
            _events?.Unsubscribe<int>(GameEvents.Time.OnHourChanged, OnHourChanged);
        }

        /// <summary>0 = no Buyer, 1 = Buyer I, 2 = Buyer II.</summary>
        public int BuyerLevel => _buyerLevel;
        public bool HasBuyer => _buyerLevel > 0;

        public void SetBuyerLevel(int level)
        {
            level = Mathf.Clamp(level, 0, 2);
            if (level == _buyerLevel) return;
            if (level > 0 && string.IsNullOrEmpty(_buyerName))
                _buyerName = FirstNames[UnityEngine.Random.Range(0, FirstNames.Length)] + " " + LastNames[UnityEngine.Random.Range(0, LastNames.Length)];
            if (level == 0) _buyerName = "";
            _buyerLevel = level;
            OnChanged?.Invoke();
        }

        /// <summary>Monday to Friday (GameWeek day 0 = Sunday).</summary>
        public static bool IsWorkday(int day) { int d = GameWeek.DayOfWeek(day); return d >= 1 && d <= 5; }

        /// <summary>True when the clock says she is on the clock (9-17).</summary>
        public static bool OnShift(int hour) => hour >= WorkStartHour && hour < WorkEndHour;

        /// <summary>True when she is at her desk right now: on shift and not at lunch (12:00-13:00).</summary>
        public bool AtDesk()
        {
            if (_buyerLevel <= 0) return false;
            if (!ServiceLocator.TryGet(out SimulationTimeService t) || t == null) return false;
            return OnShift(t.Hour) && t.Hour != LunchHour && IsWorkday(t.Day);
        }

        /// <summary>Plain-words state for the UI: "At her desk", "At lunch", "Off until 9:00", or "Not hired".</summary>
        public string StatusText()
        {
            if (_buyerLevel <= 0) return "Not hired";
            if (!ServiceLocator.TryGet(out SimulationTimeService t) || t == null) return "Hired";
            if (!IsWorkday(t.Day)) return "Off until Monday 9:00";
            if (t.Hour == LunchHour) return "At lunch until 13:00";
            if (OnShift(t.Hour)) return "At her desk";
            return t.Hour < WorkStartHour ? "Off until 9:00" : "Gone home, back at 9:00";
        }

        /// <summary>Dollars per game hour a Buyer of this level costs right now.</summary>
        public int BuyerRate(int level)
        {
            if (level <= 0) return 0;
            int baseRate = AdminRate(out _);
            return level >= 2 ? Mathf.Max(1, Mathf.RoundToInt(baseRate * LevelTwoPayMultiple)) : baseRate;
        }

        /// <summary>True when the base rate is the average of real Admin employees, false when it is the default.</summary>
        public bool RateFromAdmins(out int adminCount)
        {
            AdminRate(out adminCount);
            return adminCount > 0;
        }

        public static string BuyerTitle(int level) => level switch { 1 => "Buyer I", 2 => "Buyer II", _ => "Buyer" };

        public static string BuyerBlurb(int level) => level switch
        {
            1 => "Trained to purchase goods. Adds an ORDER FOR ME button to the Scheduler: the Buyer works out everything an order " +
                 "is short of and places the purchase orders. Still learning: she sometimes finds a deal, but 35% of the deals she finds are bad ones, and now and then she gets a run in her stockings and orders a pallet too few.",
            2 => "Everything Buyer I does, without the slips. Orders exactly what the order needs, every time. Finds good deals more often (up to 50% off) and only 10% of her deals are bad.",
            _ => "",
        };

        private static int AdminRate(out int adminCount)
        {
            adminCount = 0;
            float sum = 0f;
            if (EmployeeRegistry.Instance != null)
            {
                foreach (var identity in EmployeeRegistry.Instance.All)
                {
                    if (identity == null || identity.SystemManaged) continue;
                    var r = identity.Record;
                    if (r == null || r.status != EmploymentStatus.Active || r.role != EmployeeRole.Admin) continue;
                    sum += r.hourlyWage;
                    adminCount++;
                }
            }
            return adminCount > 0 ? Mathf.Max(1, Mathf.RoundToInt(sum / adminCount)) : DefaultAdminRate;
        }

        private void OnHourChanged(string eventId, int newHour)
        {
            if (_buyerLevel <= 0) return;
            if (!OnShift(newHour) || newHour == LunchHour) return;
            if (ServiceLocator.TryGet(out SimulationTimeService clk) && clk != null && !IsWorkday(clk.Day)) return;   // paid 9-5, lunch is unpaid
            if (_money == null) ServiceLocator.TryGet(out _money);
            if (_money == null) return;
            int wage = BuyerRate(_buyerLevel);
            if (wage <= 0) return;
            var (top, detail) = FinanceCategory.ForWageGLLine(EmployeeRole.Admin);   // Wages > Hourly Wages
            _money.RemoveCapital(wage, top, detail);
            _money.RecordWageSpend(wage);
        }

        // ── persistence ─────────────────────────────────────────────────────────

        public List<string> Export()
        {
            var list = new List<string>();
            if (_buyerLevel > 0) list.Add("Buyer:" + _buyerLevel + ":" + _buyerName);
            return list;
        }

        public void Import(List<string> hires)
        {
            _buyerLevel = 0; _buyerName = "";
            if (hires != null)
                foreach (var s in hires)
                {
                    if (string.IsNullOrEmpty(s) || !s.StartsWith("Buyer:")) continue;
                    var parts = s.Split(new[] { ':' }, 3);
                    if (int.TryParse(parts[1], out int lv)) _buyerLevel = Mathf.Clamp(lv, 0, 2);
                    if (parts.Length > 2) _buyerName = parts[2];
                }
            OnChanged?.Invoke();
        }
    }
}
