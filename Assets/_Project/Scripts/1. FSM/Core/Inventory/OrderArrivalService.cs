using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using GameCore.Economy;   // SimulationTimeService lives here, not in GameCore.Services
using GameCore.Events;
using GameCore.Services;

namespace GameCore.Inventory
{
    /// <summary>
    /// Turns signed contracts into arriving customer orders — the thing that replaces the Dev
    /// Console's "Create Test Order" button in a real build.
    ///
    /// LIVE. Registered and initialized last in GameContext.Awake() (it resolves the other services
    /// out of the locator), and Export/Import are called from PlacementSystem's save path. Both
    /// prerequisites listed at the bottom of this comment have been met.
    ///
    /// DESIGN
    ///
    /// Hooks OnHourChanged rather than OnDayChanged so orders can land at a contract's cutoff HOUR.
    /// Orders appearing at midnight give the player no deadline to feel; orders landing at 17:00 for
    /// delivery two days out create the daily rhythm the loop design asks for. OnDayChanged is still
    /// the right hook for E1's fine sweep — that genuinely is a midnight roll-up.
    ///
    /// Arrival does NOT need any downstream change: OrderService.ReceiveOrder already files each
    /// order's WorkTask as Open, awaiting the player's release through the Work Queue. Orders simply
    /// start appearing there on their own.
    ///
    /// The Dev Console button stays useful and should NOT be removed — it remains the only way to
    /// force a specific test batch on demand.
    ///
    /// TWO PREREQUISITES, both now met — recorded because both are load-bearing and easy to undo:
    ///
    /// 1. TERMINAL ORDERS ARE RETIRED. OrderService.Archive moves Shipped/Cancelled orders out of
    ///    _activeOrders the instant they go terminal. Before that they accumulated forever (67 in one
    ///    observed session, nearly all finished) and every one was re-scanned by the Work Queue four
    ///    times a second. Cosmetic while orders arrived by hand; compounding once they arrive daily.
    ///
    /// 2. ARRIVAL STATE PERSISTS. Export()/Import() are called from PlacementSystem alongside
    ///    orderService.Import(save.orders). Without it SignedContract.LastGeneratedDay resets and a
    ///    save/load either duplicates a day's orders or silently skips one.
    /// </summary>
    public class OrderArrivalService : IService
    {
        /// <summary>How long a contract lost to a missed pickup stays off the board. Flat and simple
        /// on purpose — reputation, length of service and demand are meant to drive this eventually,
        /// and a tunable curve now would just be a placeholder pretending to be a system.</summary>
        public const int ContractLossCooldownDays = 30;

        /// <summary>Bulk offers rolled onto the board each day.</summary>
        public const int BulkOffersPerDayMin = 1;
        public const int BulkOffersPerDayMax = 3;

        // ── Business hours for new customer requests ─────────────────────────
        //
        // Nobody phones in a bulk order at 03:00. Offers used to roll at the midnight day-change,
        // which meant a full board of same-day rushes was waiting the moment the day flipped —
        // deadlines already burning through the night shift, and the player's first act each morning
        // was triage on work that arrived while nothing was open.
        //
        // Now the board clears at midnight and REFILLS during the working day, once, at a random hour
        // inside this window. A same-day bulk rush is still possible (that was the point of it), but
        // it arrives with a working day in front of it rather than behind it.

        /// <summary>Longest gap between deliveries any OrderFrequency can express — Weekly's 7 days.
        /// Bounds the forward scan in TryGetNextArrival. Deliberately its own constant rather than
        /// reusing ScheduleHorizonDays — tying the scan to that would make a shorter booking horizon
        /// (see below, now 1 day) quietly break weekly accounts' "next drop" display, which genuinely
        /// needs to look a full cadence ahead regardless of how far out trailers get pre-booked.</summary>
        private const int LongestCadenceDays = 7;

        /// <summary>Earliest hour a new customer request can land. Inclusive.</summary>
        public const int OfferWindowOpenHour = 8;

        /// <summary>Latest hour a new customer request can land. Inclusive — an offer may arrive AT
        /// 18:00, never after it.</summary>
        public const int OfferWindowCloseHour = 18;

        /// <summary>
        /// How far ahead the Schedule tab is kept populated with recurring accounts' trailers.
        ///
        /// A standing account's appointments are a KNOWN QUANTITY — the contract already says which
        /// days it delivers and at what hour — so making the player discover each one the morning it
        /// lands is busywork. Was 7 (a full week out); Tad's call 2026-09-21 — a week-out grid was
        /// more than needed and made the Schedule tab harder to read than it needed to be. 1 day still
        /// gives enough lead to see tomorrow coming without cluttering the board with a week of
        /// far-future placeholders. A Weekly account's OWN cadence display (TryGetNextArrival, "next
        /// drop in N days") is unaffected — that reads LongestCadenceDays, not this.
        ///
        /// Bulk deliberately gets NO pre-booking. A bulk order doesn't exist until the player accepts
        /// it, so there's nothing to book ahead — placing it is the decision.
        /// </summary>
        public const int ScheduleHorizonDays = 1;

        /// <summary>
        /// How far ahead of its scheduled slot a recurring order's real composition (SKUs and
        /// quantities) is rolled and exposed to the player — Tad's ask: "all orders in the system,
        /// whether they're for another day or not, should have a quantity if it's expected to
        /// arrive within 48 hours or less."
        ///
        /// The order still carries the SAME DueDay it always would have (the scheduled slot's day),
        /// it's just materialized into a real OrderData up to this many hours early instead of
        /// exactly at the contract's cutoff hour on the day itself — so the Accounts tab and its
        /// ORDER DETAILS pane have real cases/pallets to show, not a placeholder, the moment a
        /// player is within planning range of it.
        /// </summary>
        public const int GenerateAheadHours = 48;

        private readonly List<SignedContract> _signed = new();
        private readonly List<ContractData> _catalog = new();

        /// <summary>ContractIds already announced in the Systems Log's "new offer" fanfare (see
        /// AnnounceNewOffer) — Bulk offers are added here the moment they're rolled, and Recurring
        /// contracts are added here the moment reputation unlocks them into AvailableOffers. Seeded
        /// with every already-available offer at Initialize so a fresh/loaded game doesn't fire the
        /// fanfare for every contract that was already sitting on the board.</summary>
        private readonly HashSet<string> _announcedContractIds = new();

        /// <summary>
        /// Day each RUNTIME-generated offer was rolled, keyed by ContractId.
        ///
        /// Two jobs. It's the "is this offer stale?" clock — the daily roll clears bulk offers the
        /// player didn't take — and it's the marker for which catalog entries came from
        /// ContractData.CreateRuntime rather than from an authored asset, which is what Export has to
        /// write out (an authored offer needs no snapshot; it's still in the ContractRegistry on load).
        ///
        /// Kept beside the catalog rather than as a field on ContractData because a ScriptableObject
        /// created at runtime is the wrong place for bookkeeping about the board it sits on.
        /// </summary>
        private readonly Dictionary<string, int> _generatedOfferDay = new();
        private readonly HashSet<string> _warnedMissingContract = new();

        private EventManager _eventManager;
        private OrderService _orderService;
        private InventoryService _inventoryService;
        private SimulationTimeService _timeService;
        private DockScheduleService _dockSchedule;
        private CustomerRegistry _customers;

        /// <summary>Every contract the player has signed and not cancelled.</summary>
        public IReadOnlyList<SignedContract> Signed => _signed;

        /// <summary>Contract offers available to sign, in registry order.</summary>
        public IReadOnlyList<ContractData> Catalog => _catalog;

        /// <summary>
        /// Offers the player can actually take right now — what the New Contracts tab lists.
        ///
        /// Excludes anything currently signed, and anything inside its post-loss cooldown. The
        /// cooldown check deliberately looks at the signed record even though loss clears Active:
        /// without it, an account lost for missing its pickup would be back on the board the very
        /// next frame, which is the opposite of a consequence.
        /// </summary>
        public IEnumerable<ContractData> AvailableOffers =>
            _catalog.Where(c => c != null
                             && !_signed.Any(s => s.ContractId == c.ContractId && s.Active)
                             && !IsInLossCooldown(c.ContractId)
                             && !IsInWalkAwayCooldown(c.ContractId)
                             && CurrentReputation >= c.ReputationRequired);

        /// <summary>
        /// The player's standing, or 0 if the reputation service isn't running.
        ///
        /// Resolved lazily rather than cached at Initialize: OrderArrivalService is constructed
        /// before ReputationService in GameContext, and a field captured at init would be null
        /// forever — which would silently read as reputation 0 and lock every gated customer out of
        /// the game permanently.
        /// </summary>
        private int CurrentReputation
        {
            get
            {
                if (_reputation == null) ServiceLocator.TryGet(out _reputation);
                return _reputation?.Score ?? 0;
            }
        }
        private ReputationService _reputation;

        /// <summary>
        /// Customers who would deal with you if you were better regarded — shown greyed on the
        /// Customers tab rather than hidden, for the same reason locked vendors are: a door you can
        /// see is a goal, a door you can't is just a smaller game.
        /// </summary>
        public IEnumerable<ContractData> ReputationLockedOffers =>
            _catalog.Where(c => c != null
                             && !_signed.Any(s => s.ContractId == c.ContractId && s.Active)
                             && !IsInLossCooldown(c.ContractId)
                             && CurrentReputation < c.ReputationRequired);

        /// <summary>True while this contract is barred after being lost to a missed pickup. Reads the
        /// most recent record for the id, since a contract can be signed, lost, re-taken and lost
        /// again over a long game.</summary>
        public bool IsInLossCooldown(string contractId)
        {
            var lost = _signed.LastOrDefault(s => s.ContractId == contractId && s.Lost);
            if (lost == null) return false;
            int today = _timeService?.Day ?? 0;
            return today - lost.LostOnDay < ContractLossCooldownDays;
        }

        /// <summary>Days left before a lost contract can be signed again, or 0 if it isn't barred.
        /// The New Contracts tab shows this so a missing customer is explained rather than just
        /// absent.</summary>
        public int LossCooldownDaysRemaining(string contractId)
        {
            var lost = _signed.LastOrDefault(s => s.ContractId == contractId && s.Lost);
            if (lost == null) return 0;
            int today = _timeService?.Day ?? 0;
            return Mathf.Max(0, ContractLossCooldownDays - (today - lost.LostOnDay));
        }

        /// <summary>Contracts barred right now, for the panel to list as "lost — back in N days".</summary>
        public IEnumerable<ContractData> LostOffers =>
            _catalog.Where(c => c != null && IsInLossCooldown(c.ContractId));

        // ── Negotiation ──────────────────────────────────────────────────────

        /// <summary>Day each customer will talk to us again, keyed by ContractId.</summary>
        private readonly Dictionary<string, int> _walkedAwayUntilDay = new();

        public bool IsInWalkAwayCooldown(string contractId) => WalkAwayDaysRemaining(contractId) > 0;

        public int WalkAwayDaysRemaining(string contractId)
        {
            if (!_walkedAwayUntilDay.TryGetValue(contractId, out int until)) return 0;
            int today = _timeService?.Day ?? 0;
            return Mathf.Max(0, until - today);
        }

        /// <summary>Bars the customer from the table for <paramref name="days"/> days: a full cooldown when THEY lose
        /// patience and walk out, a short one when the player simply says no thanks.</summary>
        public void RecordWalkAway(string contractId, int days = NegotiationService.WalkAwayCooldownDays)
        {
            if (string.IsNullOrEmpty(contractId)) return;
            _walkedAwayUntilDay[contractId] = (_timeService?.Day ?? 0) + Mathf.Max(1, days);
        }

        /// <summary>0-1 view of how this customer feels about us. 0.5 = never worked together; otherwise the
        /// satisfaction of the most recent account record (a cancelled account still remembers).</summary>
        public float RelationshipFor(string contractId)
        {
            var last = _signed.LastOrDefault(s => s.ContractId == contractId);
            return last == null ? 0.5f : Mathf.Clamp01(last.SatisfactionPercent / 100f);
        }

        /// <summary>Live negotiations by ContractId. Held here (not in the panel) so closing and reopening the window
        /// can't be used to reset a customer's patience.</summary>
        private readonly Dictionary<string, NegotiationSession> _negotiations = new();

        public NegotiationSession GetOrBeginNegotiation(ContractData contract)
        {
            if (contract == null) return null;
            if (!_negotiations.TryGetValue(contract.ContractId, out var s) || s.Finished)
            {
                s = BeginNegotiation(contract);
                _negotiations[contract.ContractId] = s;
            }
            return s;
        }

        public void EndNegotiation(string contractId) => _negotiations.Remove(contractId);

        /// <summary>Opens a negotiation with this customer using the player's current standing.</summary>
        public NegotiationSession BeginNegotiation(ContractData contract)
        {
            int difficulty = PlayerPrefs.GetInt("Difficulty", 1);
            return NegotiationService.Begin(contract, CurrentReputation, RelationshipFor(contract.ContractId), difficulty,
                                            _signed.Any(s => s.ContractId == contract.ContractId));
        }

        /// <summary>How many days ahead this account's orders are raised. Legacy accounts (no negotiated terms)
        /// use the contract's own lead time, minimum one day.</summary>
        private static int NoticeDaysFor(SignedContract signed, ContractData contract)
            => signed != null && signed.Terms != null ? Mathf.Max(1, signed.Terms.AdvanceNoticeDays)
                                                      : Mathf.Max(1, contract != null ? contract.LeadTimeDays : 1);

        /// <summary>Advance-notice days for a running account, for UI that needs to say when an order will be raised.</summary>
        public int NoticeDaysForContract(string contractId) => NoticeDaysFor(GetSigned(contractId), GetContract(contractId));

        /// <summary>The negotiated terms of a running account, or null (legacy account / unknown contract).</summary>
        public ContractTerms TermsFor(string contractId) => GetSigned(contractId)?.Terms;

        /// <summary>Average cost per case and cases per pallet across the catalog, for the negotiation
        /// spreadsheet's revenue estimate.</summary>
        public void AverageSkuEconomics(out float avgCostPerCase, out float avgCasesPerPallet)
        {
            avgCostPerCase = 20f; avgCasesPerPallet = 40f;
            if (_inventoryService == null) return;
            float cost = 0f, cases = 0f; int n = 0;
            foreach (var s in _inventoryService.AllSkus.Grocery())
            {
                if (s == null || s.SellValue <= 0f) continue;
                cost += s.BuyValue; cases += Mathf.Max(1, s.Ti * s.Hi); n++;
            }
            if (n > 0) { avgCostPerCase = cost / n; avgCasesPerPallet = cases / n; }
        }

        public bool IsSigned(string contractId) =>
            _signed.Any(s => s.ContractId == contractId && s.Active);

        /// <summary>The signed record for a contract, or null if it was never taken.</summary>
        public SignedContract GetSigned(string contractId) =>
            _signed.FirstOrDefault(s => s.ContractId == contractId && s.Active);

        /// <summary>The catalog asset behind a signed record. A destroyed runtime ContractData
        /// (e.g. an orphaned bulk offer that didn't survive a domain reload — see the 2026-09-21
        /// crash this guard fixes) is treated as absent rather than thrown on, same as a genuinely
        /// missing one.</summary>
        public ContractData GetContract(string contractId) =>
            _catalog.FirstOrDefault(c => c != null && c.ContractId == contractId);

        /// <summary>
        /// Standing accounts actually sending work — signed, active, and NOT a spent one-off.
        ///
        /// This distinction is the whole reason the method exists. A delivered one-off stays Active
        /// forever by design (that's what keeps the Sign button off its card), so a plain
        /// Signed.Count(s =&gt; s.Active) counts it as a running account. The panel footer did exactly
        /// that and reported three accounts running when two were.
        ///
        /// Keyed on IsBulk (which also covers the retired wholesale ordinal, see ContractData) rather
        /// than IsOneTime alone: the legacy wholesale asset predates Frequency and still carries its
        /// Daily default, so IsOneTime alone wouldn't exclude it — IsBulk does, unconditionally.
        /// </summary>
        public IEnumerable<SignedContract> RunningAccounts => _signed.Where(s =>
        {
            if (!s.Active) return false;
            var c = GetContract(s.ContractId);
            return c != null && !c.IsOneTime && !c.IsBulk;
        });

        /// <summary>Day/hour a recurring contract next drops orders. A contract that has already run
        /// today rolls to tomorrow. Meaningless for a bulk order, which returns false.</summary>
        public bool TryGetNextArrival(string contractId, out int day, out int hour)
        {
            day = 0; hour = 0;
            var contract = GetContract(contractId);
            var signed = GetSigned(contractId);
            if (contract == null || signed == null || contract.IsBulk) return false;

            int today = _timeService?.Day ?? 0;
            hour = contract.CutoffHour;

            // Walks forward through DeliversOn rather than reproducing the cadence rules inline. The
            // old one-liner ("already ran today? then tomorrow") was right for Daily and silently
            // wrong for Weekly — it promised the Accounts tab a drop tomorrow when the real one was
            // six days out. Sharing the predicate means the date shown here, the day the order
            // actually generates, and the day its trailer is pre-booked can't disagree.
            //
            // Bounded by the longest cadence OrderFrequency can express, NOT by ScheduleHorizonDays.
            // They're both 7 today, which is exactly why this is worth being explicit about: bounding
            // the scan by the booking horizon happened to work only because a weekly drop is never
            // more than 7 days out, and lowering the horizon later would silently start reporting
            // "no next arrival" for every weekly account. The two numbers mean different things.
            for (int d = today; d <= today + LongestCadenceDays; d++)
            {
                if (!DeliversOn(contract, signed, d)) continue;
                if (signed.LastGeneratedDay >= d) continue; // that day's drop has already happened
                day = d;
                return true;
            }
            return false;
        }

        /// <summary>Contract offers available to sign. Hand in the authored ContractData assets —
        /// same pattern as CustomerRegistry being handed to OrderGenerator.</summary>
        public void SetCatalog(IEnumerable<ContractData> contracts)
        {
            _catalog.Clear();
            if (contracts != null) _catalog.AddRange(contracts.Where(c => c != null));
        }

        /// <summary>
        /// Puts one more offer on the board. This is the hook contract ARRIVAL will use — offers are
        /// meant to show up over time at a rate driven by reputation and difficulty, rather than the
        /// catalog being a fixed shelf loaded once at startup.
        ///
        /// Rejects a duplicate ContractId rather than shadowing the existing one, because ContractId
        /// is what SignedContract and OrderData both key on — two entries under one id would make
        /// GetContract's answer depend on list order.
        /// </summary>
        public bool AddOffer(ContractData contract)
        {
            if (contract == null) return false;
            if (_catalog.Any(c => c != null && c.ContractId == contract.ContractId)) return false;
            _catalog.Add(contract);
            return true;
        }

        public void Initialize()
        {
            _eventManager = EventManager.Instance;
            if (_eventManager == null)
            {
                Debug.LogError("[OrderArrivalService] EventManager not found.");
                return;
            }

            ServiceLocator.TryGet(out _orderService);
            ServiceLocator.TryGet(out _inventoryService);
            ServiceLocator.TryGet(out _timeService);
            if (_orderService == null || _inventoryService == null || _timeService == null)
            {
                Debug.LogError("[OrderArrivalService] OrderService/InventoryService/SimulationTimeService not found.");
                return;
            }

            // Optional dependencies — neither is fatal. Without the dock schedule the loss sweep can't
            // tell a booked order from a stranded one, so it stands down rather than guessing and
            // wrongly killing every account. Without the roster no bulk offers roll.
            ServiceLocator.TryGet(out _dockSchedule);
            _customers = CustomerRegistry.Load();

            // Self-load the catalog so no caller has to remember to. SetCatalog still exists for
            // tests and for handing in a different list.
            if (_catalog.Count == 0)
            {
                var registry = ContractRegistry.Load();
                if (registry != null) SetCatalog(registry.contracts);
            }

            // Seed with whatever's already available (fresh game or a loaded save) so the "new offer"
            // fanfare only fires for contracts that show up AFTER this point, not every recurring
            // contract that was sitting on the board from the start.
            foreach (var c in AvailableOffers)
                if (c != null) _announcedContractIds.Add(c.ContractId);

            _eventManager.Subscribe<int>(GameEvents.Time.OnHourChanged, OnHourChanged);
            _eventManager.Subscribe<int>(GameEvents.Time.OnDayChanged, OnDayChanged);

            // Recurring contracts never "roll in" the way Bulk offers do — they're all present from
            // load, just reputation-gated. This is their only "new offer" moment: a contract crossing
            // from ReputationLockedOffers into AvailableOffers when the player's standing improves.
            ReputationService.OnReputationChanged -= OnReputationChangedForNewOffers;
            ReputationService.OnReputationChanged += OnReputationChangedForNewOffers;

            // Detach-then-attach: these are STATIC events, so a service instance leaked by a domain
            // reload would otherwise keep a live handler on a dead _signed list. This doesn't unhook
            // that leaked instance's own handler, but it does stop THIS one double-counting if
            // Initialize is ever called twice.
            OrderService.OnOrderShipped -= HandleOrderShipped;
            OrderService.OnOrderShipped += HandleOrderShipped;
            OrderService.OnOrderFined -= HandleOrderFined;
            OrderService.OnOrderFined += HandleOrderFined;
        }

        /// <summary>
        /// DEV ONLY — resets the contract board to a fresh start: every signed account (running, lost
        /// and delivered alike) is dropped, every runtime-generated bulk offer is discarded, and the
        /// authored offer catalog is reloaded from the ContractRegistry.
        ///
        /// The authored catalog is RELOADED rather than left empty because it isn't state — it's the
        /// shelf offers are drawn from, populated once at Initialize and never rebuilt. Clearing it
        /// outright would leave standing-order offers permanently gone until the Editor restarted,
        /// which is a broken game rather than a clean one.
        ///
        /// Deliberately does NOT touch orders already on the floor. Cancelling one account doesn't
        /// (see Cancel), and freight that's mid-pick has pallets, tasks, staging lanes and a docked
        /// trailer behind it — quietly voiding all that from a contracts wipe would leave the
        /// warehouse holding goods no order claims. Clear those from the Work Queue instead.
        ///
        /// Returns the number of signed records dropped.
        /// </summary>
        public int ClearAllContracts()
        {
            int dropped = _signed.Count;
            _signed.Clear();

            // Only the generated ones — an authored asset removed here would be gone until restart.
            foreach (string id in _generatedOfferDay.Keys.ToList())
                _catalog.RemoveAll(c => c != null && c.ContractId == id);
            _generatedOfferDay.Clear();

            var registry = ContractRegistry.Load();
            if (registry != null) SetCatalog(registry.contracts);

            Debug.LogWarning($"[OrderArrivalService] DEV: contract board wiped — {dropped} signed record(s) " +
                             $"dropped, generated offers discarded, {_catalog.Count} authored offer(s) restored. " +
                             $"Orders already on the floor are untouched.");
            return dropped;
        }

        public void Shutdown()
        {
            _eventManager?.Unsubscribe<int>(GameEvents.Time.OnHourChanged, OnHourChanged);
            _eventManager?.Unsubscribe<int>(GameEvents.Time.OnDayChanged, OnDayChanged);
            OrderService.OnOrderShipped -= HandleOrderShipped;
            OrderService.OnOrderFined -= HandleOrderFined;
            ReputationService.OnReputationChanged -= OnReputationChangedForNewOffers;
        }

        /// <summary>Fires the Systems Log fanfare for a freshly-arrived customer offer — Bulk offers
        /// call this right after rolling; <see cref="OnReputationChangedForNewOffers"/> calls it for a
        /// Recurring contract newly unlocked by reputation. No-ops for a contract already announced,
        /// so a reputation change that doesn't actually reveal anything new stays silent.</summary>
        private void AnnounceNewOffer(ContractData offer)
        {
            if (offer == null || !_announcedContractIds.Add(offer.ContractId)) return;

            string customerName = offer.Customer != null ? offer.Customer.CompanyName : "A new customer";
            SystemsLogWindow.Celebrate($"{LogLinks.Contract(offer.ContractId, customerName)} just posted a {offer.Title}!", "NewCustomer");
            OnOfferPosted?.Invoke(offer);
        }

        /// <summary>Lets a caller that adds an offer by hand (the dev TEST CUSTOMER button) post it through the same path the daily
        /// roll uses: Systems Log fanfare plus <see cref="OnOfferPosted"/>. Safe to call twice; a posted id is announced once.</summary>
        public void AnnounceOffer(ContractData offer) => AnnounceNewOffer(offer);

        /// <summary>Raised once per freshly posted offer (a rolled Bulk offer, or a Recurring contract newly unlocked by
        /// reputation) - never on a save restore. The HUD's OrderFlowWidget flies a tile down into the bottom bar for it.
        /// Nothing here assumes a UI exists.</summary>
        public static event System.Action<ContractData> OnOfferPosted;

        /// <summary>Reputation crossing a contract's threshold is the only "arrival" moment a Recurring
        /// contract ever gets — diffs AvailableOffers against what's already been announced rather than
        /// tracking locked/unlocked state directly, so this stays correct regardless of how many
        /// contracts share a threshold or how big a single reputation jump is.</summary>
        private void OnReputationChangedForNewOffers(int newScore, int delta, string reason)
        {
            foreach (var offer in AvailableOffers)
                AnnounceNewOffer(offer);
        }

        // ── Performance bookkeeping ──────────────────────────────────────────

        private void HandleOrderShipped(OrderData order)
        {
            var signed = FindSignedFor(order);
            if (signed == null) return;
            signed.OrdersDelivered++;
            // ShippedRevenue, not TotalRevenue: an order that shipped short only earned what actually
            // went on the truck. Reading the property rather than re-summing the line items also keeps
            // the SAME-DAY RUSH double in the account's earned-to-date — hand-summing here was already
            // a second copy of ShipOrder's arithmetic, and the bonus is exactly the kind of change
            // that makes two copies quietly disagree.
            signed.RevenueEarned += order.ShippedRevenue;

            // EVERY ORDER OUT ON TIME NUDGES SATISFACTION BACK UP — Tad's ask, and the half that makes
            // the number a relationship rather than a ratchet. Deliberately much smaller than the
            // penalty (see RewardSatisfaction): a lapse should take many good days to work off, so an
            // account you've been mistreating stays visibly damaged for a while.
            //
            // "On time" is HasBeenFined being clear. That flag is set by whichever deadline actually
            // governed this order — the end of a recurring trailer's booked block, or a bulk order's
            // due day — so this one test is correct for both without knowing which applied.
            if (!order.HasBeenFined) RewardSatisfaction(order.ContractId);
        }

        private void HandleOrderFined(OrderData order, int fine)
        {
            var signed = FindSignedFor(order);
            if (signed == null) return;
            signed.OrdersLate++;
            signed.LateFeesPaid += fine;
        }

        /// <summary>Flat penalty applied each time a trailer for this contract is booked or moved away
        /// from the customer's own requested hour — see DockScheduleService.MissedRequestedSlot, the
        /// sole caller. Small and flat on purpose, same reasoning as ContractLossCooldownDays: a tunable
        /// curve now would be a placeholder pretending to be a system.</summary>
        public const float SatisfactionPenaltyPerMiss = 5f;

        /// <summary>
        /// Satisfaction earned back for one order delivered on time.
        ///
        /// A FIFTH of the penalty, on purpose. Reputation should be slow to rebuild and quick to lose:
        /// at 1 point a shipment it takes five clean deliveries to undo a single missed slot, so a
        /// customer you've let down stays visibly unhappy long enough for the player to feel it, while
        /// a well-run account still drifts back to 100 over a normal week's work rather than being
        /// permanently marked by one bad afternoon.
        /// </summary>
        public const float SatisfactionRewardPerOnTimeOrder = 1f;

        /// <summary>Docks a small, flat amount of customer satisfaction for a signed contract. Silently
        /// no-ops for a contract that isn't (or is no longer) signed — a Dev Console order or a lost
        /// contract has nothing left to penalize.</summary>
        public void PenalizeSatisfaction(string contractId)
            => PenalizeSatisfaction(contractId, SatisfactionPenaltyPerMiss);

        /// <summary>
        /// Same hit at an explicit size, for offences that aren't "you moved my slot".
        ///
        /// Cancelling an order the customer already placed is categorically worse than shifting when
        /// their trailer turns up — one is an inconvenience, the other is a refusal to supply — so it
        /// can't share the per-miss constant. See CancelledOrderSatisfactionPenalty.
        /// </summary>
        public void PenalizeSatisfaction(string contractId, float amount)
        {
            var signed = GetSigned(contractId);
            if (signed == null) return;
            signed.SatisfactionPercent = Mathf.Max(0f, signed.SatisfactionPercent - Mathf.Abs(amount));
        }

        /// <summary>Satisfaction lost when the player cancels an order outright. Deliberately several
        /// times SatisfactionPenaltyPerMiss: refusing to supply is not a scheduling inconvenience.
        /// Placeholder magnitude, like the rest of the balance numbers.</summary>
        public const float CancelledOrderSatisfactionPenalty = 25f;

        /// <summary>Nudges customer satisfaction back up for an order that made its deadline. Capped at
        /// 100 — a perfect account can't bank credit against future lateness, which would let a player
        /// buy their way out of a bad week with a good one. Same silent no-op as PenalizeSatisfaction
        /// for an order with no live contract behind it.</summary>
        public void RewardSatisfaction(string contractId)
        {
            var signed = GetSigned(contractId);
            if (signed == null) return;
            signed.SatisfactionPercent = Mathf.Min(100f, signed.SatisfactionPercent + SatisfactionRewardPerOnTimeOrder);
        }

        /// <summary>Resolves a finished order back to the contract that produced it. Matches on the
        /// stamped ContractId only — never falls back to CustomerId, because one customer may hold
        /// several contracts and a wrong attribution is worse than none. Dev Console orders carry no
        /// ContractId and are correctly credited to nothing.</summary>
        private SignedContract FindSignedFor(OrderData order)
            => order == null || string.IsNullOrEmpty(order.ContractId)
             ? null
             : _signed.FirstOrDefault(s => s.ContractId == order.ContractId);

        // ── Signing ──────────────────────────────────────────────────────────

        public bool Sign(string contractId, ContractTerms terms = null)
        {
            if (_signed.Any(s => s.ContractId == contractId && s.Active)) return false;
            // A contract inside its post-loss cooldown is off the board in AvailableOffers, but the
            // check belongs here too: the panel can rebuild from a stale list, and this is the call
            // that actually creates the account.
            if (IsInLossCooldown(contractId))
            {
                Debug.Log($"[OrderArrivalService] Refused to sign '{contractId}' — lost, " +
                          $"{LossCooldownDaysRemaining(contractId)} day(s) of cooldown left.");
                return false;
            }
            var contract = _catalog.FirstOrDefault(c => c != null && c.ContractId == contractId);
            if (contract == null) return false;

            int signDay = _timeService?.Day ?? 0;
            var signed = new SignedContract
            {
                ContractId = contractId,
                SignedOnDay = signDay,
                // Recurring accounts always carry terms: negotiated ones as agreed, a plain sign gets Standard.
                Terms = contract.IsBulk ? null : (terms != null ? terms.Clone() : TermCatalog.StandardTerms()),
                // A RECURRING ACCOUNT NEVER DELIVERS ON THE DAY IT WAS SIGNED. Stamping the signing
                // day as already-generated is what enforces it: OnHourChanged skips any contract whose
                // LastGeneratedDay is >= today, so the first orders can't land before tomorrow, and
                // DeliversOn applies the same rule to the pre-booked schedule.
                //
                // The old behaviour let a contract signed before its cutoff hour deliver immediately.
                // That is fine on paper and awful in practice: sign at 22:00 with a 16:00–18:00 slot
                // and the account opens with freight that is already hours late through no fault of
                // the player. A new customer's first pickup is tomorrow — same as a real account
                // being set up.
                LastGeneratedDay = signDay
            };
            _signed.Add(signed);

            // Signing IS the delivery commitment — the order lands immediately rather than waiting
            // for a cutoff hour. Stays ACTIVE deliberately, even though it will never generate again:
            // Active means "this contract is taken" — it's what IsSigned reports, which is both what
            // greys the card out and what stops a second signing. Clearing it here (the original
            // mistake, back when this was a separate wholesale-only path) made a delivered one-off
            // read as never-signed: the card kept its Sign button and every click produced another
            // full trailer. What stops it re-firing is the IsOneTime/IsBulk skip in OnHourChanged,
            // not this flag.
            if (contract.IsBulk)
            {
                int today = _timeService?.Day ?? 0;
                signed.LastGeneratedDay = today;
                GenerateBulk(contract, today);
                return true;
            }

            // Fills in this account's whole week of trailers immediately, not just its first. Without
            // any pre-booking a recurring account's slot didn't appear on the Schedule tab until its
            // first order actually generated at the contract's cutoff hour — which could be a full day
            // away (see the "never back-fill" comment above) and read as broken to a player who'd just
            // signed. Booking only the first fixed that one case and still left the rest of the week
            // blank, which is the half that actually matters: the player signs a second account
            // against a grid that looks empty and only discovers the collision a week later.
            MaintainRecurringSchedule();

            // Generate the FIRST delivery's real order/line items synchronously, right now — not on
            // whatever OnHourChanged tick happens to fire next. Per Tad: the player needs to know what
            // a brand-new account ordered immediately so shortages can be covered before that trailer's
            // appointment block even opens. This only moves the ORDER DATA earlier; the appointment
            // itself (booked just above by MaintainRecurringSchedule) still targets the correct first
            // delivery day untouched — tomorrow for Daily, a week out for Weekly (see DeliversOn) — so
            // the account still never delivers on its own signing day.
            //
            // Same "generate a future day's order before that day arrives" pattern OnHourChanged's own
            // horizon sweep already relies on (see its doc comment) — this just guarantees day one of
            // it happens at sign time instead of waiting for the next hour tick, rather than being a new
            // kind of early generation.
            // NEGOTIATED NOTICE WINDOW (Tad, 2026-10-11): a new account starts delivering TOMORROW, and the player
            // sees every order inside the notice window straight away - with 2 days' notice that is tomorrow's and
            // the day after's. After this, one more day is raised at the cutoff hour each day (OnHourChanged).
            GenerateNoticeWindow(contract, signed, signDay, atSigning: true, newHour: 0);

            Debug.Log($"[OrderArrivalService] Signed {contractId} ({contract.Customer?.CompanyName}) — " +
                      $"{contract.FrequencyLabel}, ~{contract.EstimatedCasesPerDay} cases/day, " +
                      $"ships in the {DockScheduleService.BlockLabel(DockScheduleService.BlockForHour(contract.CutoffHour))} slot.");
            return true;
        }

        /// <summary>
        /// Keeps every running account's trailers booked <see cref="ScheduleHorizonDays"/> days ahead.
        ///
        /// THE DEADLINE FOR A RECURRING ORDER IS THE END OF ITS BOOKED BLOCK, not a day — which only
        /// works if the block genuinely exists before the order does. That's this method's real job:
        /// it makes the appointment the promise, so an order can be judged against a two-hour window
        /// the moment it lands (DockScheduleService.SweepElapsedAppointments) instead of waiting for a
        /// midnight roll-up that would be far too coarse to mean anything.
        ///
        /// Books EMPTY appointments. When the order arrives, HandleOrderArrived's "join a trailer the
        /// player has already booked" branch finds the one for that customer+contract and attaches the
        /// order to it — no double-booking, and no difference between a slot booked here and one the
        /// player placed by hand. The player can still move it, subject to the recurring move rule
        /// (earlier, same day only — see DockScheduleService.TryMoveToDoor).
        ///
        /// Idempotent, and cheap enough to call on every day roll and every signing: it skips any day
        /// that already has an appointment for that contract, so re-running it books nothing new.
        /// Stale bookings need no cleanup here — an elapsed appointment with nothing loaded is
        /// released by SweepElapsedAppointments, and cancelling an account stops it being extended.
        /// </summary>
        public void MaintainRecurringSchedule()
        {
            if (_dockSchedule == null || _timeService == null) return;

            // Old pre-booking ghosts (empty, drawn on the grid) from before holds existed are cleared here.
            _dockSchedule.RemoveEmptyOutboundBookings();
            if (_dockSchedule.CapacityPerBlock <= 0) return; // no outbound door yet — nothing to hold against

            int today = _timeService.Day;

            foreach (var signed in _signed.ToList())
            {
                if (!signed.Active) continue;
                var contract = GetContract(signed.ContractId);
                if (contract == null || contract.Customer == null) continue;
                if (contract.IsBulk || contract.IsOneTime) continue;

                int horizon = Mathf.Max(ScheduleHorizonDays, NoticeDaysFor(signed, contract));
                for (int day = today; day <= today + horizon; day++)
                {
                    if (!DeliversOn(contract, signed, day)) continue;
                    if (_dockSchedule.HasAppointmentFor(signed.ContractId, day)) continue;

                    // A capacity hold: the trailer takes its door and block now, but stays off the Scheduler grid
                    // until its order lands (DockAppointment.IsHold). A full day is skipped, not the end of the horizon.
                    if (_dockSchedule.TryAutoPlace(day, contract.CutoffHour, day, AppointmentKind.Outbound,
                            contract.Customer.CustomerId, contract.Customer.CompanyName,
                            signed.ContractId, out var hold) && hold != null)
                        hold.IsHold = true;
                }
            }
        }

        /// <summary>
        /// Does this contract send work on the given day? Daily is every day after the signing day;
        /// Weekly repeats a week at a time from it.
        ///
        /// NEVER THE SIGNING DAY ITSELF — the strict `day &lt;= SignedOnDay` test, not `&lt;`. A new
        /// account's first pickup is tomorrow at the earliest, so signing at 22:00 can't open the
        /// relationship with freight that's already missed its window. This is the schedule-side half
        /// of the rule; the arrival-side half is Sign() stamping LastGeneratedDay with the signing day.
        /// Both are needed: one stops the pre-booking, the other stops the order.
        ///
        /// Anchored on SignedOnDay rather than on an absolute calendar so a weekly account signed on
        /// day 3 delivers on 10, 17, 24 — a week from the handshake, which is the thing the player
        /// agreed to — instead of snapping to some global week boundary they never chose. Deliberately
        /// NOT anchored on LastGeneratedDay any more: that field now always holds the signing day right
        /// after signing, so using it would have re-derived the same anchor by a longer route while
        /// quietly shifting the whole series every time an order generated.
        /// </summary>
        private static bool DeliversOn(ContractData contract, SignedContract signed, int day)
        {
            if (day <= signed.SignedOnDay) return false;
            if (contract.Frequency != OrderFrequency.Weekly) return true;

            return (day - signed.SignedOnDay) % 7 == 0;
        }

        /// <summary>
        /// Ends a contract because the player never booked a door for its freight. Distinct from
        /// <see cref="Cancel"/>, which is the player's own decision and carries no cooldown.
        ///
        /// Returns the customer name for the toast, or null if there was nothing to lose — a
        /// hand-made Dev Console order carries no ContractId, and an order can outlive a contract
        /// the player already cancelled.
        /// </summary>
        public string LoseContract(string contractId, int day)
        {
            if (string.IsNullOrEmpty(contractId)) return null;

            var signed = _signed.FirstOrDefault(s => s.ContractId == contractId && s.Active);
            if (signed == null) return null;

            signed.Active = false;
            signed.Lost = true;
            signed.LostOnDay = day;

            var contract = GetContract(contractId);
            string who = contract?.Customer?.CompanyName ?? contractId;
            Debug.Log($"[OrderArrivalService] LOST {contractId} ({who}) on day {day} — freight was never " +
                      $"booked a door. Barred for {ContractLossCooldownDays} day(s).");
            return who;
        }

        public bool Cancel(string contractId)
        {
            var s = _signed.FirstOrDefault(x => x.ContractId == contractId && x.Active);
            if (s == null) return false;
            s.Active = false;
            return true;
        }

        // ── Arrival ──────────────────────────────────────────────────────────

        private void OnHourChanged(string eventId, int newHour)
        {
            if (_orderService == null || _timeService == null) return;
            int today = _timeService.Day;

            TryRollOffersThisHour(today, newHour);

            foreach (var signed in _signed)
            {
                if (!signed.Active) continue;

                var contract = _catalog.FirstOrDefault(c => c != null && c.ContractId == signed.ContractId);
                if (contract == null)
                {
                    // A signed runtime bulk deal delivered everything at signing and never generates
                    // again, so a missing catalog entry (expired offer, older save) is harmless.
                    if (signed.ContractId.StartsWith("BULK_", System.StringComparison.Ordinal)) continue;

                    // Warn once per contract, not once per hour per contract.
                    if (_warnedMissingContract.Add(signed.ContractId))
                        Debug.LogWarning($"[OrderArrivalService] Signed contract '{signed.ContractId}' has no " +
                                         $"matching asset in the catalog — skipping. (Asset renamed or removed?)");
                    continue;
                }
                // A one-off delivered everything it owed at signing. It stays in _signed (and so stays
                // marked taken in the modal) but must never produce a second trailer. IsBulk is still
                // tested alongside IsOneTime because the authored legacy wholesale asset (now folded
                // into IsBulk) predates Frequency and carries its Daily default — dropping this check
                // would restart it, firing a daily order forever.
                if (contract.IsOneTime || contract.IsBulk) continue;

                // Build the complete planning horizon, not only the very next 48-hour slot. The Schedule
                // tab already reserves one recurring trailer per delivery day through ScheduleHorizonDays,
                // and players need the real item quantities for every one of those pending shipments in
                // order to pick them ahead of schedule. Generating every not-yet-generated delivery slot
                // here makes the order manifest and its pre-booked trailer a one-to-one plan.
                //
                // `LastGeneratedDay` is safe as the single watermark because we always walk forward.
                // Daily contracts generate consecutive days; weekly contracts find their single matching
                // day in the same horizon. Skip today's slot after its requested cutoff—if it was not
                // generated while current, it is a missed delivery rather than work that should appear
                // retroactively on the planning board.
                GenerateNoticeWindow(contract, signed, today, atSigning: false, newHour: newHour);
            }
        }

        // ── Day roll: refresh the bulk board, then judge missed pickups ──────

        private void OnDayChanged(string eventId, int newDay)
        {
            // Order matters. The loss sweep judges YESTERDAY's failures, so it runs against the board
            // as it stood; anything that touches the offer list first would be harmless today but only
            // by accident.
            SweepMissedPickups(newDay);

            // Midnight only CLEARS the board — the day's fresh offers now arrive during business hours
            // (TryRollOffersThisHour), so the New Contracts tab is genuinely empty overnight and fills
            // as the working day goes on.
            ExpireStaleBulkOffers(newDay);
            PickTodaysOfferHour(newDay);

            // Extends the booked week by one more day, so the horizon stays ScheduleHorizonDays out
            // rather than draining away as days pass. Runs LAST: an account lost by the sweep above
            // is no longer Active and must not get tomorrow's trailer booked for it.
            MaintainRecurringSchedule();
        }

        /// <summary>Day <see cref="_offerHourToday"/> was rolled for. -1 = not picked yet this
        /// session, which is also the state after a load — see PickTodaysOfferHour.</summary>
        private int _offerHourDay = -1;
        private int _offerHourToday = OfferWindowOpenHour;

        /// <summary>
        /// Chooses the hour inside the business-hours window at which today's customer requests come
        /// in. One hour per day rather than one per offer: a handful of calls arriving together reads
        /// as "the morning's post", where scattering them across the day would have the board quietly
        /// growing behind the player's back while they're looking at it.
        ///
        /// Not persisted. On a load, PickTodaysOfferHour hasn't run for the restored day, so it's
        /// re-rolled — which is why TryRollOffersThisHour tests `hour &gt;= _offerHourToday` rather than
        /// equality, and why it also checks whether today's offers already exist. Between them, a save
        /// loaded at 16:00 whose offers already arrived gets no second batch, and one loaded at 16:00
        /// that re-rolls a 10:00 slot catches up immediately instead of silently skipping the day.
        /// </summary>
        private void PickTodaysOfferHour(int day)
        {
            _offerHourDay = day;
            _offerHourToday = new System.Random(day).Next(OfferWindowOpenHour, OfferWindowCloseHour + 1);
        }

        /// <summary>
        /// Rolls the day's bulk offers if the working day has reached the hour they're due and they
        /// haven't already arrived.
        ///
        /// "Already arrived" is derived from _generatedOfferDay rather than tracked in a flag of its
        /// own, so it survives a save/load for free — an offer rolled today is still stamped today
        /// after a reload, and no extra save field has to be kept in step. A day that legitimately
        /// rolls nothing (no eligible SKUs) simply retries on the next hour tick inside the window,
        /// which is the behaviour you want anyway.
        /// </summary>
        private void TryRollOffersThisHour(int today, int hour)
        {
            if (hour < OfferWindowOpenHour || hour > OfferWindowCloseHour) return;
            if (_offerHourDay != today) PickTodaysOfferHour(today);
            if (hour < _offerHourToday) return;
            if (_generatedOfferDay.Values.Any(d => d == today)) return;

            RollDailyBulkOffers(today);
        }

        /// <summary>
        /// Ends every account whose freight sat past its deadline without a dock appointment, and
        /// cancels the stranded orders.
        ///
        /// This is what makes the Schedule tab load-bearing even though recurring orders auto-place a
        /// door on arrival (DockScheduleService.TryAutoPlace): "unscheduled" here means a bulk order
        /// still waiting on the player to place it, a recurring order the dock was genuinely full for
        /// before the due day, or a trailer the player deliberately unbooked and never rebooked — either
        /// way, nobody promised this freight a truck.
        ///
        /// The contract is lost either way, but the ORDERS are only cleared where that's safe.
        /// OrderService.CanCancelOrder refuses anything physically committed — a part-picked or staged
        /// order has real pallets sitting in a lane, and cancelling it would orphan them. Those are
        /// left on the board for the player to ship late or call off themselves. Freight nobody has
        /// touched is cancelled, so it stops drawing late fees for a customer who isn't coming.
        /// </summary>
        private void SweepMissedPickups(int newDay)
        {
            if (_orderService == null) return;
            // No schedule service means no way to tell booked freight from stranded freight. Standing
            // down is the only safe answer — guessing would lose every contract in the game.
            if (_dockSchedule == null) return;

            // Materialised before touching anything: cancelling mutates the active list.
            var missed = _orderService.ActiveOrders
                .Where(o => o != null
                         && o.DueDay < newDay
                         && o.Status != OrderData.OrderStatus.Shipped
                         && o.Status != OrderData.OrderStatus.Cancelled
                         && o.Status != OrderData.OrderStatus.Loading
                         && o.Status != OrderData.OrderStatus.Loaded
                         // Booked once = booked. A LATE order's appointment has already elapsed and been cleared by the time
                         // this runs, which read as "never booked a truck" and cost the account (2026-10-17 playtest: the
                         // only starter customer was lost over one late order). Late orders still pay their late fee.
                         && o.AssignedDoorNumber <= 0
                         && _dockSchedule.FindForOrder(o.OrderId) == null)
                .ToList();
            if (missed.Count == 0) return;

            // One toast per CONTRACT, not per order — a standing account with three stranded orders
            // is one loss, and three identical toasts would read as three separate failures.
            var lostAlready = new HashSet<string>();
            foreach (var order in missed)
            {
                if (string.IsNullOrEmpty(order.ContractId)) continue;   // Dev Console order — nothing to lose
                if (!lostAlready.Add(order.ContractId)) continue;

                string who = LoseContract(order.ContractId, newDay);
                if (who != null)
                    UIToast.Show($"Customer {who} contract loss due to pickup not being setup timely");
            }

            int cancelled = _orderService.CancelOrders(missed.Select(o => o.OrderId).ToList());

            Debug.Log($"[OrderArrivalService] Missed-pickup sweep on day {newDay}: {missed.Count} stranded " +
                      $"order(s), {cancelled} cancelled ({missed.Count - cancelled} left standing — already " +
                      $"picked or staged), {lostAlready.Count} contract(s) lost.");
        }

        /// <summary>
        /// Rolls the day's 1–3 fresh bulk offers. Called from TryRollOffersThisHour during business
        /// hours, NOT at the day roll — new customer requests arrive while somebody's answering the
        /// phone.
        ///
        /// Expiry is the day roll's job (ExpireStaleBulkOffers, called from OnDayChanged) and no
        /// longer happens here. That split is deliberate: the board must be swept the moment the day
        /// turns, or yesterday's dead offers would sit there until whatever hour today's batch happens
        /// to land — and "already rolled today" is derived from _generatedOfferDay, which expiry
        /// mutates, so doing both in one call would have made that test depend on call order.
        /// </summary>
        private void RollDailyBulkOffers(int today)
        {
            if (_customers == null) _customers = CustomerRegistry.Load();
            if (_customers == null || _customers.customers.Count == 0) return;
            if (_inventoryService == null) return;

            // Full pallets are the entire point, so a SKU with no committed Ti/Hi can't express one.
            var eligible = _inventoryService.AllSkus
                .Where(s => s != null && s.BuyValue > 0f && s.Ti > 0 && s.Hi > 0)
                .ToList();
            if (eligible.Count == 0)
            {
                Debug.LogWarning("[OrderArrivalService] No SKUs with committed Ti/Hi and a buy price — " +
                                 "no bulk offers rolled.");
                return;
            }

            var rand = new System.Random();
            int count = rand.Next(BulkOffersPerDayMin, BulkOffersPerDayMax + 1);

            for (int i = 0; i < count; i++)
            {
                var customer = _customers.customers[rand.Next(_customers.customers.Count)];
                if (customer == null) continue;

                // Day and index in the id so a customer can appear twice on one board, and so an offer
                // is traceable back to the day it was rolled when reading a log after the fact.
                string contractId = $"BULK_{customer.CustomerId}_D{today}_{i}";
                if (_catalog.Any(c => c != null && c.ContractId == contractId)) continue;
                // Don't offer to someone the player just lost — the cooldown would refuse the signing
                // anyway, and a card that can't be clicked is worse than no card.
                if (IsInLossCooldown(contractId)) continue;

                // THE DEADLINE — the latest day this freight may ship, rolled fresh per offer and
                // shown under the ACCEPT button on the card. Range is SAME DAY (0) through 72 hours
                // (3): Next's upper bound is exclusive, so Next(0, 4) gives 0-3.
                //
                // A 0 here is a genuine rush, not a degenerate case. The player must pick, stage,
                // load and close it out before midnight, and in exchange it pays double (see
                // OrderData.SameDayRushRevenueMultiplier). Miss any deadline and the customer's
                // satisfaction takes a hit; leave the freight unbooked past it and they refuse the
                // load entirely — SweepMissedPickups cancels the order and loses the account.
                int deadlineDays = rand.Next(0, 4);

                var offer = ContractData.CreateRuntime(
                    contractId, customer,
                    deadlineDays <= 0
                        ? "Contract pays Cost of Goods plus 10%, Double if the load ships on the same " +
                          "day it was ordered!!!"
                        : $"{customer.CompanyName} wants a full-pallet drop. Cost of goods plus 10%.",
                    ContractKind.Bulk,
                    palletCount: 1,
                    ordersPerDayMin: 1, ordersPerDayMax: 1,
                    lineItemsMin: 1, lineItemsMax: 3,
                    casesPerLineMin: 1, casesPerLineMax: 1,
                    cutoffHour: 17,
                    leadTimeDays: deadlineDays,
                    payRateMultiplier: 1f,
                    lateFeePercent: 0.25f,
                    frequency: OrderFrequency.OneTime,
                    bulkLinesMin: 1, bulkLinesMax: 3,
                    bulkPalletsPerLineMin: 1, bulkPalletsPerLineMax: 10);

                // Rolled ONCE here, at offer creation — not at Accept. This is what the ACCEPT OFFER
                // tooltip shows and exactly what GenerateBulk builds the real order from, so the
                // player never sees a preview that Accept then contradicts.
                offer.SetBulkPreviewLines(RollBulkPreview(offer, rand));

                if (!AddOffer(offer)) continue;
                _generatedOfferDay[contractId] = today;
                AnnounceNewOffer(offer);
            }

            Debug.Log($"[OrderArrivalService] Rolled {count} bulk offer(s) for day {today}.");
        }

        /// <summary>Drops generated offers older than today that nobody took. Signed ones stay in the
        /// catalog — a SignedContract resolves its terms through GetContract, so removing the asset
        /// out from under it would orphan the order it produced.</summary>
        private void ExpireStaleBulkOffers(int today)
        {
            var stale = _generatedOfferDay
                .Where(kv => kv.Value < today && !_signed.Any(s => s.ContractId == kv.Key))
                .Select(kv => kv.Key)
                .ToList();

            foreach (string id in stale)
            {
                _catalog.RemoveAll(c => c != null && c.ContractId == id);
                _generatedOfferDay.Remove(id);
            }
            // Nothing should vanish silently: say so when offers lapse unanswered at midnight.
            if (stale.Count > 0)
                SystemsLogWindow.LogGuard($"{stale.Count} bulk offer(s) expired unanswered at midnight. New offers arrive each day - take one the same day.");
        }

        /// <summary>
        /// Rolls the concrete SKU/quantity lines for a bulk offer: 1–3 lines, each a whole number of
        /// FULL PALLETS of a SKU plus whatever part case the customer happened to ask for on top.
        ///
        /// That remainder is the interesting half. 620 cases of a 60-per-pallet SKU is ten pallets and
        /// twenty loose cases — ten PalletPick tasks for a Reach Truck and one ordinary case pick for
        /// a selector, both staged into the same lane and loaded onto the same trailer. Rounding it up
        /// to eleven pallets would have been simpler and would have deleted the mechanic.
        ///
        /// Called ONCE, at offer creation (RollDailyBulkOffers) — not at Accept. The result is stored
        /// on the offer (ContractData.BulkPreviewLines) so the ACCEPT OFFER tooltip and the real order
        /// GenerateBulk builds always agree.
        /// </summary>
        /// <summary>Public wrapper for external callers that create a Bulk ContractData outside
        /// RollDailyBulkOffers (currently just ToolsWindowController's dev "TEST CUSTOMER" button) —
        /// rolls and stores the offer's preview lines so its ACCEPT OFFER tooltip and eventual
        /// GenerateBulk agree, same as the normal daily roll. No-op for a non-bulk contract.</summary>
        public void RollAndSetBulkPreview(ContractData contract)
        {
            if (contract == null || !contract.IsBulk) return;
            contract.SetBulkPreviewLines(RollBulkPreview(contract, new System.Random()));
        }

        private List<BulkPreviewLine> RollBulkPreview(ContractData contract, System.Random rand)
        {
            var eligible = _inventoryService.AllSkus
                .Where(s => s != null && s.BuyValue > 0f && s.Ti > 0 && s.Hi > 0)
                .ToList();
            eligible = CommodityDemand.ForOrder(_inventoryService, eligible, rand, bulk: true, out _);   // one offer = one commodity
            if (eligible.Count == 0) return new List<BulkPreviewLine>();

            int lineCount = Mathf.Min(eligible.Count,
                rand.Next(contract.BulkLinesMin, contract.BulkLinesMax + 1));
            var chosen = eligible.OrderBy(_ => rand.Next()).Take(lineCount).ToList();

            var lines = new List<BulkPreviewLine>();
            foreach (var sku in chosen)
            {
                int fullPallet = sku.Ti * sku.Hi;
                int pallets = rand.Next(contract.BulkPalletsPerLineMin, contract.BulkPalletsPerLineMax + 1);
                // A remainder about a third of the time — always a real part case, never a second full
                // pallet's worth, so the split into "pallet picks plus one case pick" stays honest.
                int remainder = rand.Next(0, 3) == 0 ? rand.Next(1, fullPallet) : 0;
                int qty = pallets * fullPallet + remainder;
                lines.Add(new BulkPreviewLine { SkuId = sku.SkuId, Quantity = qty });
            }

            // Never offer more than ONE trailer can carry (12 floor positions, 2.5 m roof). Trimming is
            // in whole pallets, so a wholesale deal stays full pallets.
            var fitted = TrailerCapacity.TrimToFit(lines
                .Select(l => (sku: _inventoryService.GetSkuData(l.SkuId), cases: l.Quantity)));
            if (fitted.Count > 0)
            {
                lines = fitted.Select(f => new BulkPreviewLine { SkuId = f.sku.SkuId, Quantity = f.cases }).ToList();
            }

            // ...and never more than the floor can pick in MaxPickPrepHours (trimmed a whole pallet at a time).
            var probe = new OrderData(contract.Customer != null ? contract.Customer.CustomerId : "", "", "", 0, 0, 0);
            foreach (var l in lines) probe.LineItems.Add(new OrderLineItem(l.SkuId, l.Quantity, 0, 0));
            CapToPickHours(probe, wholePallets: true);
            var capped = probe.LineItems.ToDictionary(li => li.SkuId, li => li.QuantityNeeded);
            lines = lines.Where(l => capped.ContainsKey(l.SkuId)).Select(l => new BulkPreviewLine { SkuId = l.SkuId, Quantity = capped[l.SkuId] }).ToList();
            return lines;
        }

        /// <summary>Longest an order may take the current crew to pick (OrderPickEstimate), Tad 2026-11-01: orders must fit one
        /// trailer AND be manageable. Block 29 rolled 400-730 case orders that no crew could pick before their slot.</summary>
        public const float MaxPickPrepHours = 6f;
        public const float MaxPickPrepHoursLarge = 12f;

        private enum OrderSizeTier { Small, Medium, Large }

        /// <summary>Chance per delivery day that a recurring account sends a SECOND order (its own order number and trailer).
        /// Tad, 2026-11-05: "ramp it up by around 25-30 percent frequency".</summary>
        private const int SecondOrderChancePercent = 46;

        /// <summary>Shaves the order's biggest line until its pick estimate is under <see cref="MaxPickPrepHours"/>: by about a tenth,
        /// or by one full pallet when <paramref name="wholePallets"/> (bulk stays full pallets). A line is dropped only when it
        /// empties and others remain.</summary>
        private void CapToPickHours(OrderData order, bool wholePallets, float maxHours = MaxPickPrepHours)
        {
            for (int guard = 0; guard < 2000 && order.LineItems.Count > 0 && OrderPickEstimate.For(order).Hours > maxHours; guard++)
            {
                var li = order.LineItems.OrderByDescending(l => l.QuantityNeeded).First();
                int step = Mathf.Max(1, Mathf.CeilToInt(li.QuantityNeeded * 0.1f));
                if (wholePallets)
                {
                    var sku = _inventoryService.GetSkuData(li.SkuId);
                    int full = sku != null ? sku.Ti * sku.Hi : 0;
                    if (full > 0) step = li.QuantityNeeded % full != 0 ? li.QuantityNeeded % full : full;
                }
                if (li.QuantityNeeded - step > 0) li.QuantityNeeded -= step;
                else if (order.LineItems.Count > 1) order.LineItems.Remove(li);
                else break;
            }
        }

        /// <summary>
        /// Turns a bulk offer's rolled preview (ContractData.BulkPreviewLines) into a real OrderData.
        ///
        /// PRICING is cost of goods plus a 10% surcharge, deliberately ignoring both the SKU's SellValue
        /// and the contract's PayRateMultiplier: bulk is a low-margin volume deal priced off what the
        /// goods cost, which is what makes it a different decision from a standing account.
        /// </summary>
        private void GenerateBulk(ContractData contract, int today)
        {
            var customer = contract.Customer;
            if (customer == null)
            {
                Debug.LogWarning($"[OrderArrivalService] Contract '{contract.ContractId}' has no customer assigned.");
                return;
            }

            // Normally already rolled at offer creation (RollDailyBulkOffers). Falls back to rolling
            // now only for an offer that somehow reached Accept with no preview — an authored bulk
            // ContractData asset predating this, or a preview roll that came up empty because no
            // eligible SKUs existed at the time.
            var lines = contract.BulkPreviewLines;
            if (lines == null || lines.Count == 0)
                lines = RollBulkPreview(contract, new System.Random());
            if (lines.Count == 0)
            {
                Debug.LogWarning("[OrderArrivalService] No SKUs with committed Ti/Hi — bulk order not generated.");
                return;
            }

            // DueDay = today + the deadline the offer advertised. today + 0 is a SAME-DAY RUSH: the
            // order is born already due, so OrderData.IsSameDayRush is true and ShipOrder pays double
            // if the player closes it out before the day rolls. It is NOT overdue on arrival —
            // IsOverdue is strictly currentDay > DueDay — so no fine is charged the moment it lands.
            var order = new OrderData(
                customer.CustomerId,
                customer.CompanyName,
                $"{customer.CompanyName} Distribution Center",
                today,
                today + contract.LeadTimeDays,
                _timeService.Minute)
            {
                ContractId = contract.ContractId,
                LateFeePercent = contract.LateFeePercent,
                IsBulk = true
            };

            int totalCases = 0;
            int totalPallets = 0;
            foreach (var line in lines)
            {
                var sku = _inventoryService.GetSkuData(line.SkuId);
                if (sku == null)
                {
                    Debug.LogWarning($"[OrderArrivalService] Bulk offer '{contract.ContractId}' previewed " +
                                     $"SKU '{line.SkuId}', which no longer resolves — line skipped.");
                    continue;
                }

                totalCases += line.Quantity;
                totalPallets += sku.Ti > 0 && sku.Hi > 0 ? line.Quantity / (sku.Ti * sku.Hi) : 0;

                order.LineItems.Add(new OrderLineItem(
                    sku.SkuId,
                    line.Quantity,
                    Mathf.RoundToInt(sku.BuyValue),
                    Mathf.RoundToInt(sku.BuyValue * BulkSurchargeMultiplier)));
            }

            _orderService.ReceiveOrder(order);
            Debug.Log($"[OrderArrivalService] BULK accepted — {customer.CompanyName}: {totalCases} case(s) " +
                      $"across {order.LineItems.Count} line(s) (~{totalPallets} full pallet(s)), " +
                      $"must ship by day {order.DueDay}" +
                      (order.IsSameDayRush ? " — SAME-DAY RUSH, pays double if it makes the truck." : "."));
        }

        /// <summary>Cost of goods plus a 10% surcharge — the whole of bulk pricing.</summary>
        public const float BulkSurchargeMultiplier = 1.10f;

        /// <summary>Chance, per delivery day, that a customer on an account with real notice rules leaves their order
        /// until the last minute. Deterministic per contract+day so a save/load can't re-roll it.</summary>
        private const int ShortNoticeChancePercent = 12;

        private static bool RollsSecondOrder(string contractId, int deliveryDay)
        {
            int h = 101;
            foreach (char c in contractId ?? "") h = h * 37 + c;
            h = h * 37 + deliveryDay * 104729;
            return Mathf.Abs(h % 100) < SecondOrderChancePercent;
        }

        private static bool IsLateOrderer(string contractId, int deliveryDay)
        {
            int h = 17;
            foreach (char c in contractId ?? "") h = h * 31 + c;
            h = h * 31 + deliveryDay * 7919;
            return Mathf.Abs(h) % 100 < ShortNoticeChancePercent;
        }

        /// <summary>
        /// Raises every order inside this account's advance-notice window that hasn't been raised yet.
        ///
        /// An order for delivery day D is raised NoticeDays before D, at the contract's cutoff hour - so with 2 days'
        /// notice the player always sees tomorrow's and the day after's orders. At signing the whole window is raised at
        /// once (the account starts delivering tomorrow). Occasionally a customer leaves one until the last minute: it is
        /// raised only the day before and carries the negotiated short-notice fee.
        ///
        /// LastGeneratedDay is the watermark, in DELIVERY-day terms; the loop walks forward and stops at a late orderer so
        /// the watermark never skips a day.
        /// </summary>
        private void GenerateNoticeWindow(ContractData contract, SignedContract signed, int today, bool atSigning, int newHour)
        {
            int notice = NoticeDaysFor(signed, contract);
            int windowEnd = atSigning ? today + notice : today + notice - (newHour >= contract.CutoffHour ? 0 : 1);

            for (int d = today + 1; d <= windowEnd; d++)
            {
                if (!DeliversOn(contract, signed, d)) continue;
                if (signed.LastGeneratedDay >= d) continue;

                bool shortNotice = false;
                if (!atSigning && signed.Terms != null && notice > 1 && IsLateOrderer(signed.ContractId, d))
                {
                    if (d - today > 1) break;   // they haven't got round to it yet
                    shortNotice = true;          // it's now the day before - their order turns up late
                }

                signed.LastGeneratedDay = d;
                GenerateFor(contract, d, signed, shortNotice);
                // Occasionally a second, separate order for the same day (its own order number; DockScheduleService gives every
                // order its own trailer). Deterministic per contract+day so a save/load can't re-roll it.
                // Tad, 2026-12-05: order frequency x2 for the 5-door layout (was 1 + 28% = ~1.28/day, now 2 + 56% = ~2.56/day).
                GenerateFor(contract, d, signed, false);
                GenerateFor(contract, d, signed, false);   // Tad, 2026-12-05: a further +35% orders (~2.56 -> ~3.46 per contract per day)
                if (RollsSecondOrder(signed.ContractId, d)) GenerateFor(contract, d, signed, false);
            }
        }

        private void GenerateFor(ContractData contract, int deliveryDay, SignedContract signed, bool shortNotice)
        {
            int today = _timeService.Day;
            var terms = signed != null ? signed.Terms : null;
            var customer = contract.Customer;
            if (customer == null)
            {
                Debug.LogWarning($"[OrderArrivalService] Contract '{contract.ContractId}' has no customer assigned.");
                return;
            }

            var eligible = _inventoryService.AllSkus.Where(s => s != null && s.SellValue > 0f).ToList();
            if (eligible.Count == 0)
            {
                Debug.LogWarning("[OrderArrivalService] No sellable SKUs — no orders generated.");
                return;
            }

            var rand = new System.Random();
            eligible = CommodityDemand.ForOrder(_inventoryService, eligible, rand, bulk: false, out var commodity);   // one order = one commodity

            // One accepted order = one order number (Tad). Its size comes from the tier roll below.

            var order = new OrderData(
                customer.CustomerId,
                customer.CompanyName,
                $"{customer.CompanyName} Distribution Center",
                today,
                deliveryDay,
                _timeService.Minute)
            {
                ContractId = contract.ContractId,
                LateFeePercent = terms != null ? terms.LateFeePercent : contract.LateFeePercent,
                PickFeePerCase = terms != null ? terms.PickFeePerCase : 0f,
                PalletFee = terms != null ? terms.PalletFee : 0,
                ShortNoticeFee = shortNotice && terms != null ? terms.ShortNoticeFee : 0
            };

            // ORDER SIZE TIERS (Tad, 2026-11-05): "very random - one to two pallets, to massive 20 pallet loads of case pick,
            // middle of the road 12 pallets of pallet picks with two or three pallets of case pick". Sized in PALLETS, not lines:
            //   Small  35%  1-2 pallets, all case pick
            //   Medium 45%  ~12 pallets: 9-10 full-pallet picks + 2-3 case-pick pallets
            //   Large  20%  14-20 pallets, mostly case pick (1-3 full pallets)
            // The contract's own LineItems/CasesPerLine ranges are no longer used for recurring orders.
            void AddLine(SkuData sku, int qty)
            {
                if (qty <= 0) return;
                var existingLine = order.LineItems.FirstOrDefault(li => li.SkuId == sku.SkuId);
                if (existingLine != null) { existingLine.QuantityNeeded += qty; return; }
                order.LineItems.Add(new OrderLineItem(
                    sku.SkuId,
                    qty,
                    Mathf.RoundToInt(sku.BuyValue),
                    // Negotiated accounts bill cost-plus (cost x (1 + markup)); legacy accounts keep list price x pay rate.
                    terms != null ? Mathf.RoundToInt(sku.BuyValue * (1f + terms.MarkupPercent))
                                  : Mathf.RoundToInt(sku.SellValue * contract.PayRateMultiplier)));
            }
            int FullCases(SkuData sku) => sku.Ti > 0 && sku.Hi > 0 ? sku.Ti * sku.Hi : 0;
            var palletable = eligible.Where(sk => FullCases(sk) > 0).ToList();
            if (palletable.Count == 0) palletable = eligible;

            int tierRoll = CommodityRules.SmallOrdersOnly(commodity) ? 0 : rand.Next(100);
            OrderSizeTier tier = tierRoll < 35 ? OrderSizeTier.Small : tierRoll < 80 ? OrderSizeTier.Medium : OrderSizeTier.Large;
            int fullPallets, casePickPallets;
            switch (tier)
            {
                case OrderSizeTier.Small:  fullPallets = 0;                 casePickPallets = rand.Next(1, 3);   break;
                case OrderSizeTier.Medium: fullPallets = rand.Next(9, 11);  casePickPallets = rand.Next(2, 4);   break;
                default:                   fullPallets = rand.Next(1, 4);   casePickPallets = rand.Next(13, 18); break;
            }

            // Whole pallets: one SKU each (a full Ti x Hi), different SKUs where possible.
            var fullPool = palletable.Where(sk => FullCases(sk) > 0).OrderBy(_ => rand.Next()).ToList();
            for (int i = 0; i < fullPallets && fullPool.Count > 0; i++)
                AddLine(fullPool[i % fullPool.Count], FullCases(fullPool[i % fullPool.Count]));

            // Case pick: mixed lines of 5-25% of a pallet each until the planned case-pick pallets are filled (the pallet plan
            // counts each case as 1/(Ti x Hi) of a pallet - OrderService.PlanLoosePallets).
            float filled = 0f;
            var casePool = palletable.OrderBy(_ => rand.Next()).ToList();
            for (int guard = 0, k = 0; filled < casePickPallets - 0.05f && guard < 400 && casePool.Count > 0; guard++, k++)
            {
                var sku = casePool[k % casePool.Count];
                int full = FullCases(sku);
                int qty = full > 0 ? Mathf.Max(1, Mathf.RoundToInt(full * (0.05f + (float)rand.NextDouble() * 0.20f)))
                                   : rand.Next(Mathf.Max(1, contract.CasesPerLineMin), Mathf.Max(2, contract.CasesPerLineMax + 1));
                if (full > 0) qty = Mathf.Min(qty, full - 1);   // a case-pick line is never a whole pallet
                if (qty <= 0) continue;
                AddLine(sku, qty);
                filled += full > 0 ? qty / (float)full : 0.1f;
            }

            // One order = one trailer. Trim the lines until the whole order fits a single trailer, so a
            // customer never asks for more than the dock can ship in one go. Measured the way the order is
            // really built (mixed case-picked pallets take a floor spot each), with room for the part-built
            // last pallet of every selector that may work it. With PLANNED pallets (OrderService.PlanLoosePallets) the pallet count
            // is exact, so no slack is held back any more.
            var fittedLines = TrailerCapacity.TrimOrderToFit(order.LineItems
                .Select(li => (sku: _inventoryService.GetSkuData(li.SkuId), cases: li.QuantityNeeded)),
                0);
            if (fittedLines.Count > 0)
            {
                var keep = new Dictionary<string, int>();
                foreach (var f in fittedLines) keep[f.sku.SkuId] = f.cases;
                order.LineItems.RemoveAll(li => !keep.ContainsKey(li.SkuId));
                foreach (var li in order.LineItems) li.QuantityNeeded = keep[li.SkuId];
            }
            // Large loads are allowed to take longer to pick (they are booked with more lead) - Tad: relax the cap for big orders.
            CapToPickHours(order, wholePallets: false, tier == OrderSizeTier.Large ? MaxPickPrepHoursLarge : MaxPickPrepHours);

            _orderService.ReceiveOrder(order);
            Debug.Log($"[OrderArrivalService] {customer.CompanyName}: 1 order raised on day {today} " +
                      $"({tier}: {fullPallets} full pallet(s) + ~{casePickPallets} case-pick pallet(s), {order.LineItems.Count} line(s)), " +
                      $"due day {deliveryDay}" + (shortNotice ? " - SHORT NOTICE, fee applies." : "."));
        }

        // ── Persistence ──────────────────────────────────────────────────────

        public List<ContractSnapshot> Export()
        {
            var list = ExportSigned();
            foreach (var kv in _walkedAwayUntilDay)
                list.Add(new ContractSnapshot { contractId = kv.Key, walkAwayOnly = true, walkedAwayOnDay = kv.Value, satisfactionPercent = -1f });
            return list;
        }

        private List<ContractSnapshot> ExportSigned() => _signed.Select(s => new ContractSnapshot
        {
            contractId = s.ContractId,
            signedOnDay = s.SignedOnDay,
            lastGeneratedDay = s.LastGeneratedDay,
            active = s.Active,
            ordersDelivered = s.OrdersDelivered,
            ordersLate = s.OrdersLate,
            revenueEarned = s.RevenueEarned,
            lateFeesPaid = s.LateFeesPaid,
            satisfactionPercent = s.SatisfactionPercent,
            lost = s.Lost,
            lostOnDay = s.LostOnDay,
            hasTerms = s.Terms != null,
            termMarkup = s.Terms?.MarkupPercent ?? 0f,
            termPickFee = s.Terms?.PickFeePerCase ?? 0f,
            termLateFee = s.Terms?.LateFeePercent ?? 0f,
            termPalletFee = s.Terms?.PalletFee ?? 0,
            termNotice = s.Terms?.AdvanceNoticeDays ?? 0,
            termShortNoticeFee = s.Terms?.ShortNoticeFee ?? 0
        }).ToList();

        public void Import(List<ContractSnapshot> entries)
        {
            _signed.Clear();
            _walkedAwayUntilDay.Clear();
            if (entries == null) return;

            foreach (var snap in entries)
            {
                if (snap == null || string.IsNullOrEmpty(snap.contractId)) continue;
                if (snap.walkAwayOnly) { _walkedAwayUntilDay[snap.contractId] = snap.walkedAwayOnDay; continue; }
                _signed.Add(new SignedContract
                {
                    ContractId = snap.contractId,
                    SignedOnDay = snap.signedOnDay,
                    LastGeneratedDay = snap.lastGeneratedDay,
                    Active = snap.active,
                    OrdersDelivered = snap.ordersDelivered,
                    OrdersLate = snap.ordersLate,
                    RevenueEarned = snap.revenueEarned,
                    LateFeesPaid = snap.lateFeesPaid,
                    SatisfactionPercent = snap.satisfactionPercent >= 0f ? snap.satisfactionPercent : 100f,
                    Lost = snap.lost,
                    LostOnDay = snap.lostOnDay,
                    Terms = snap.hasTerms ? new ContractTerms
                    {
                        MarkupPercent = snap.termMarkup,
                        PickFeePerCase = snap.termPickFee,
                        LateFeePercent = snap.termLateFee,
                        PalletFee = snap.termPalletFee,
                        AdvanceNoticeDays = Mathf.Max(1, snap.termNotice),
                        ShortNoticeFee = snap.termShortNoticeFee
                    } : null
                });
            }

            if (_signed.Count > 0)
                Debug.Log($"[OrderArrivalService] Restored {_signed.Count} signed contract(s).");

            // Tops the booked week back up after a load. Appointments persist too, so this normally
            // books nothing — but a save taken mid-week, or one written before pre-booking existed,
            // would otherwise come back with a short or empty horizon and no way to refill it until
            // the next midnight. Idempotent by HasAppointmentFor, so running it here is free.
            MaintainRecurringSchedule();
        }

        // ── Generated-offer persistence ──────────────────────────────────────
        //
        // Separate from the signed-contract export above because these are two different things:
        // ContractSnapshot records a DECISION the player made, this records the BOARD they were
        // looking at. An authored offer needs no snapshot — it's still in the ContractRegistry after a
        // load — so only runtime offers are written, which is exactly what _generatedOfferDay tracks.

        public List<GeneratedOfferSnapshot> ExportGeneratedOffers()
        {
            var list = new List<GeneratedOfferSnapshot>();
            foreach (var kv in _generatedOfferDay)
            {
                var c = _catalog.FirstOrDefault(x => x != null && x.ContractId == kv.Key);
                if (c == null) continue;

                list.Add(new GeneratedOfferSnapshot
                {
                    contractId = c.ContractId,
                    customerId = c.Customer != null ? c.Customer.CustomerId : null,
                    pitch = c.Pitch,
                    kind = (int)c.Kind,
                    frequency = (int)c.Frequency,
                    palletCount = c.PalletCount,
                    ordersPerDayMin = c.OrdersPerDayMin,
                    ordersPerDayMax = c.OrdersPerDayMax,
                    lineItemsMin = c.LineItemsMin,
                    lineItemsMax = c.LineItemsMax,
                    casesPerLineMin = c.CasesPerLineMin,
                    casesPerLineMax = c.CasesPerLineMax,
                    bulkLinesMin = c.BulkLinesMin,
                    bulkLinesMax = c.BulkLinesMax,
                    bulkPalletsPerLineMin = c.BulkPalletsPerLineMin,
                    bulkPalletsPerLineMax = c.BulkPalletsPerLineMax,
                    cutoffHour = c.CutoffHour,
                    leadTimeDays = c.LeadTimeDays,
                    payRateMultiplier = c.PayRateMultiplier,
                    lateFeePercent = c.LateFeePercent,
                    createdOnDay = kv.Value,
                    bulkPreviewLines = c.BulkPreviewLines.Select(l => new BulkPreviewLine { SkuId = l.SkuId, Quantity = l.Quantity }).ToList()
                });
            }
            return list;
        }

        /// <summary>
        /// Rebuilds runtime offers from a save. Call AFTER <see cref="Import"/> and after
        /// <see cref="SetCatalog"/> — it adds to the catalog rather than replacing it, since the
        /// authored offers are already in there.
        ///
        /// A snapshot whose customer no longer resolves is skipped with a warning rather than rebuilt
        /// customer-less: every downstream consumer reads contract.Customer, and a null one would
        /// produce an offer card with no name that generates nothing when signed.
        /// </summary>
        public void ImportGeneratedOffers(List<GeneratedOfferSnapshot> entries)
        {
            _generatedOfferDay.Clear();
            if (entries == null || entries.Count == 0) return;

            if (_customers == null) _customers = CustomerRegistry.Load();

            int restored = 0;
            foreach (var s in entries)
            {
                if (s == null || string.IsNullOrEmpty(s.contractId)) continue;
                if (_catalog.Any(c => c != null && c.ContractId == s.contractId)) continue;

                var customer = _customers != null ? _customers.GetById(s.customerId) : null;
                if (customer == null)
                {
                    Debug.LogWarning($"[OrderArrivalService] Generated offer '{s.contractId}' names customer " +
                                     $"'{s.customerId}', which is no longer in the registry — skipping.");
                    continue;
                }

                var offer = ContractData.CreateRuntime(
                    s.contractId, customer, s.pitch, (ContractKind)s.kind,
                    s.palletCount,
                    s.ordersPerDayMin, s.ordersPerDayMax,
                    s.lineItemsMin, s.lineItemsMax,
                    s.casesPerLineMin, s.casesPerLineMax,
                    s.cutoffHour, s.leadTimeDays,
                    s.payRateMultiplier, s.lateFeePercent,
                    (OrderFrequency)s.frequency,
                    s.bulkLinesMin, s.bulkLinesMax,
                    s.bulkPalletsPerLineMin, s.bulkPalletsPerLineMax);
                offer.SetBulkPreviewLines(s.bulkPreviewLines?.Select(l => new BulkPreviewLine { SkuId = l.SkuId, Quantity = l.Quantity }).ToList());

                if (!AddOffer(offer)) continue;
                _generatedOfferDay[s.contractId] = s.createdOnDay;
                restored++;
            }

            if (restored > 0)
                Debug.Log($"[OrderArrivalService] Restored {restored} generated offer(s).");
        }
    }
}
