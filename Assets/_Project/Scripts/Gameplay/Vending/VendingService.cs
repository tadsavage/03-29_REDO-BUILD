using System.Collections.Generic;
using System.Linq;
using GameCore.Economy;
using GameCore.Services;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// The vending machines in the running game (2026-12-24). Every placed machine sells to people on their break (<see cref="BreakActivity"/>, Vending part),
/// is filled by a van the player orders (<see cref="VendingDelivery"/>, window <see cref="VendingUI"/>) and moves how people feel by what is in it.
/// Machines carry their own state, so moving one keeps its stock; the grid cell is only written down for the save.
/// </summary>
public class VendingService : MonoBehaviour
{
    private const float Range = 40f, SoldAfter = 60f;   // a machine out of the world this long (real seconds) was sold, not just picked up to move
    private static readonly HashSet<int> Ids = new() { 80, 81, 976 };

    private sealed class Entry { public VendingMachine machine; public VendingMachineState state; public float gone; }

    private static VendingService s_instance;
    private static readonly List<Entry> s_entries = new();
    private static List<VendingMachineState> s_saved = new();
    private static readonly Dictionary<string, VendingTaste> s_tastes = new();
    private static float s_next, s_savedUntil;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { s_instance = null; s_entries.Clear(); s_saved = new(); s_tastes.Clear(); s_next = s_savedUntil = 0f; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        if (s_instance != null) return;
        var go = new GameObject("VendingService");
        DontDestroyOnLoad(go);
        s_instance = go.AddComponent<VendingService>();
        go.AddComponent<VendingDelivery>();
        SceneManager.sceneLoaded += s_instance.SceneLoaded;
    }

    private void OnDestroy() { SceneManager.sceneLoaded -= SceneLoaded; if (s_instance == this) s_instance = null; }
    private void SceneLoaded(Scene s, LoadSceneMode m) => Restore(null);

    /// <summary>Not while HAL is running the place.</summary>
    public static bool Active => EmployeeFeelings.Active;
    public static IEnumerable<VendingMachine> Machines => s_entries.Where(e => Live(e.machine)).Select(e => e.machine);
    private static bool Live(VendingMachine m) => m != null && m.isActiveAndEnabled && m.State != null;

    // ── save ──────────────────────────────────────────────────────────────────────────────────────────────

    public static VendingState Capture()
    {
        var save = new VendingState { tastes = s_tastes.Values.ToList() };
        foreach (var m in Machines) { var c = m.Cell; m.State.x = c.x; m.State.y = c.y; save.machines.Add(m.State); }
        save.machines.AddRange(s_saved);   // read, but its machine is not standing yet
        return save;
    }

    public static void Restore(VendingState saved)
    {
        VendingDelivery.Cancel();
        foreach (var e in s_entries) if (e.machine != null) e.machine.State = null;
        s_entries.Clear(); s_tastes.Clear();
        s_saved = saved?.machines != null ? saved.machines.Where(VendingRules.Clean).ToList() : new List<VendingMachineState>();
        if (saved?.tastes != null) foreach (var t in saved.tastes) if (t != null && !string.IsNullOrEmpty(t.guid)) s_tastes[t.guid] = t;
        s_next = Time.unscaledTime + 0.5f;         // the old world is still being taken down in this frame
        s_savedUntil = Time.unscaledTime + 15f;
    }

    // ── keeping track ─────────────────────────────────────────────────────────────────────────────────────

    private void Update()
    {
        if (Time.unscaledTime < s_next) return;
        s_next = Time.unscaledTime + 1f;
        foreach (var o in PlacedObjectRegistry.GetSnapshot())
        {
            if (o == null || o.data == null || !Ids.Contains(o.data.id) || !o.isActiveAndEnabled) continue;
            var m = o.GetComponent<VendingMachine>();
            if (m == null) m = o.gameObject.AddComponent<VendingMachine>();
            if (m.State != null) continue;
            var cell = m.Cell;
            int i = s_saved.FindIndex(s => s.x == cell.x && s.y == cell.y);
            m.State = i >= 0 ? s_saved[i] : VendingRules.Starter();
            if (i >= 0) s_saved.RemoveAt(i);
            s_entries.Add(new Entry { machine = m, state = m.State });
        }
        if (s_saved.Count > 0 && Time.unscaledTime > s_savedUntil) s_saved.Clear();

        for (int i = s_entries.Count - 1; i >= 0; i--)
        {
            var e = s_entries[i];
            if (Live(e.machine)) { e.gone = 0f; VendingRules.NewDay(e.state, GameWeek.Today); AutoOrder(e.machine); continue; }
            if ((e.gone += 1f) >= SoldAfter) Refund(e.state);
            if (e.machine == null) { Refund(e.state); s_entries.RemoveAt(i); }
        }
    }

    /// <summary>The machine was sold with an order open: the goods are paid back, the visit is not.</summary>
    private static void Refund(VendingMachineState s)
    {
        if (!s.ordered) return;
        int left = 0;
        for (int i = 0; i < s.want.Length; i++) left += s.qty[i] * (VendingRules.Find(s.want[i])?.Cost ?? 0);
        VendingRules.CloseOrder(s);
        if (left <= 0 || !ServiceLocator.TryGet(out MoneyService money) || money == null) return;
        money.ReverseDeduct(left, FinanceCategory.VendingStock);
        SystemsLogWindow.Log($"The vending machine is gone. ${left:N0} for its order was paid back.");
    }

    // ── buying ────────────────────────────────────────────────────────────────────────────────────────────

    public static VendingTaste TasteOf(EmployeeRecord r)
    {
        if (!s_tastes.TryGetValue(r.employeeGuid, out var t)) s_tastes[r.employeeGuid] = t = new VendingTaste { guid = r.employeeGuid };
        VendingRules.NewDay(t, GameWeek.Today);
        return t;
    }

    /// <summary>Which machine somebody walks to on a break; null = not hungry, or none they can reach. An empty one only when there is no other,
    /// and only once a day (to complain about it).</summary>
    public static VendingMachine Pick(EmployeeIdentity e)
    {
        if (!Active || e == null || e.Record == null || string.IsNullOrEmpty(e.Record.employeeGuid)) return null;
        var taste = TasteOf(e.Record);
        int fav = VendingRules.Favourite(taste.guid);
        VendingMachine empty = null;
        foreach (var m in Machines.OrderBy(m => (m.Front(0) - e.transform.position).sqrMagnitude))
        {
            if ((m.Front(0) - e.transform.position).magnitude > Range) break;
            if (!m.Ready || m.Serviced || m.Line.Count >= VendingRules.MaxLine) continue;
            if (m.State.Stock == 0) { empty ??= m; continue; }
            if (CrewStage.Reachable(e, m.Front(0)) == null) continue;
            return Random.value < VendingRules.BuyChance(m.State, taste, fav) ? m : null;
        }
        return empty != null && taste.emptyDay != GameWeek.Today && CrewStage.Reachable(e, empty.Front(0)) != null ? empty : null;
    }

    public struct Sale { public int slot; public VendingProduct product; public bool favourite, sameAgain; public float feel; }

    /// <summary>They pay and one item leaves its slot. False = nothing left.</summary>
    public static bool Sell(VendingMachine m, EmployeeIdentity e, out Sale sale)
    {
        sale = default;
        if (!Active || m == null || m.State == null || e == null || e.Record == null) return false;
        var t = TasteOf(e.Record);
        int fav = VendingRules.Favourite(t.guid), slot = VendingRules.PickSlot(m.State, t, fav, Random.value);
        if (slot < 0) return false;
        var p = VendingRules.Find(m.State.slots[slot].product);
        int repeats = VendingRules.RepeatsOf(t, p.Id);
        sale = new Sale { slot = slot, product = p, favourite = p.Id == fav, sameAgain = repeats >= 2, feel = VendingRules.Enjoy(p, p.Id == fav, repeats) };
        m.State.slots[slot].count--;
        VendingRules.NewDay(m.State, GameWeek.Today);
        m.State.soldToday++; m.State.profitToday += p.Profit; m.State.profitTotal += p.Profit;
        VendingRules.Bought(t, p.Id);
        if (ServiceLocator.TryGet(out MoneyService money) && money != null) money.AddCapital(p.Price, FinanceCategory.Vending);
        LitterService.Discard(e, TrashKind.Garbage);   // the wrapper or the can
        return true;
    }

    /// <summary>Changes how they feel, within what vending may do in a day. Returns the part that counted.</summary>
    public static float Feel(EmployeeIdentity e, float change)
    {
        if (!Active || e == null || e.Record == null) return 0f;
        float v = VendingRules.Capped(TasteOf(e.Record), change);
        if (Mathf.Approximately(v, 0f)) return 0f;
        EmployeeFeelings.Add(e, Feeling.Fun, v);
        EmployeeFeelings.Add(e, Feeling.Appreciated, v * VendingRules.AppreciatedShare);
        EmployeeMorale.Float(e, $"{v:+0;-0} fun", v > 0f ? EmployeeMorale.UpColor : EmployeeMorale.DownColor);
        return v;
    }

    public static void FoundEmpty(EmployeeIdentity e)
    {
        var t = TasteOf(e.Record);
        if (t.emptyDay == GameWeek.Today) return;
        t.emptyDay = GameWeek.Today;
        Feel(e, VendingRules.EmptyHit);
    }

    // ── ordering ──────────────────────────────────────────────────────────────────────────────────────────

    /// <summary>Goods + the visit. A van that is already coming for another machine makes no second visit.</summary>
    public static int Cost(VendingMachine m, int[] want) => VendingRules.StockCost(m.State, want) + (SharedVisit(m) ? 0 : VendingRules.VisitFee);
    public static bool SharedVisit(VendingMachine m) => !VendingDelivery.Running && Machines.Any(o => o != m && o.State.ordered);

    public static string WhyNot(VendingMachine m, int[] want)
    {
        if (!Active) return "Not while HAL is running the place.";
        if (!Live(m)) return "That machine is gone.";
        if (m.State.ordered) return "An order is on its way.";
        if (VendingRules.StockCost(m.State, want) <= 0) return "It is full already.";
        if (!ServiceLocator.TryGet(out MoneyService money) || money == null || !money.CanAfford(Cost(m, want))) return "You can't afford it.";
        return null;
    }

    public static bool Order(VendingMachine m, int[] want)
    {
        if (WhyNot(m, want) != null || !ServiceLocator.TryGet(out MoneyService money)) return false;
        int cost = Cost(m, want);
        long due = GameWeek.NowMinute + Random.Range(VendingRules.MinDelivery, VendingRules.MaxDelivery + 1);
        if (SharedVisit(m)) due = Machines.Where(o => o != m && o.State.ordered).Min(o => o.State.due);
        money.Deduct(cost, FinanceCategory.VendingStock);
        VendingRules.PlaceOrder(m.State, want, due);
        SystemsLogWindow.Log($"Vending order placed, ${cost:N0}. The van comes around {GameWeek.Clock((int)(due % 1440))}.");
        return true;
    }

    private static void AutoOrder(VendingMachine m)
    {
        if (!m.State.auto || m.State.ordered || m.State.Stock > VendingRules.LowStock) return;
        var same = VendingRules.Current(m.State);
        if (WhyNot(m, same) == null) Order(m, same);
    }

    // ── what the crew thinks (for the window) ─────────────────────────────────────────────────────────────

    private static IEnumerable<EmployeeRecord> Crew => EmployeeRegistry.Instance == null ? Enumerable.Empty<EmployeeRecord>()
        : EmployeeRegistry.Instance.All.Where(e => e != null && e.Record != null && !e.SystemManaged && BreakService.IsFloorRole(e.Record.role)).Select(e => e.Record);

    /// <summary>The favourites most people have that no machine sells, most wanted first.</summary>
    public static List<(VendingProduct product, int people)> Wishes()
    {
        var sold = new HashSet<int>(Machines.SelectMany(m => m.State.slots.Where(s => s.count > 0).Select(s => s.product)));
        return Crew.GroupBy(r => VendingRules.Favourite(r.employeeGuid)).Where(g => !sold.Contains(g.Key))
            .Select(g => (VendingRules.Find(g.Key), g.Count())).OrderByDescending(g => g.Item2).ThenBy(g => g.Item1.Id).ToList();
    }

    public static int FansOf(int product) => Crew.Count(r => VendingRules.Favourite(r.employeeGuid) == product);

    /// <summary>Average of today's effect on those who bought something or found it empty; null = nobody yet.</summary>
    public static float? MoodToday()
    {
        var t = s_tastes.Values.Where(x => x.day == GameWeek.Today && (x.bought > 0 || x.emptyDay == GameWeek.Today)).ToList();
        return t.Count == 0 ? (float?)null : t.Average(x => x.points);
    }
}
