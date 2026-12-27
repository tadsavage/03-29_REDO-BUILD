using System.Collections.Generic;
using System.Linq;
using GameCore.Economy;
using GameCore.Hud;
using GameCore.Inventory;
using GameCore.Services;
using UnityEngine;
using UnityEngine.SceneManagement;
using Random = UnityEngine.Random;

/// <summary>
/// The rats in the running game (2026-12-24). Rot or filth brings one; they double every night, run about after dark, nest in stock pallets by day and
/// gnaw them until they are ruined. The list of rats is the truth and is saved; the <see cref="RatBehavior"/>s on the floor are only its bodies.
/// Numbers: <see cref="PestRules"/>. The exterminator: <see cref="ExterminatorVisit"/>, window <see cref="PestUI"/>. Off in HAL blocks.
/// </summary>
public class PestService : MonoBehaviour
{
    private static PestService s_instance;
    private static PestState s_state = new();
    private static readonly Dictionary<int, RatBehavior> s_bodies = new();
    private static readonly Dictionary<string, NestFx> s_nestFx = new();
    private static readonly HashSet<string> s_ruined = new();
    private static float s_next;
    private Transform _root;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { s_instance = null; s_state = new(); s_bodies.Clear(); s_nestFx.Clear(); s_ruined.Clear(); s_next = 0f; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        if (s_instance != null) return;
        var go = new GameObject("PestService");
        DontDestroyOnLoad(go);
        s_instance = go.AddComponent<PestService>();
        SceneManager.sceneLoaded += s_instance.SceneLoaded;
    }

    private void OnDestroy() { SceneManager.sceneLoaded -= SceneLoaded; if (s_instance == this) s_instance = null; }
    private void SceneLoaded(Scene s, LoadSceneMode m) => Restore(null);

    public static bool Active => SpoilageService.Active;
    public static PestState State => s_state;
    public static int Count => s_state.rats.Count;
    public static int RuinedCount => s_state.ruined.Count;
    public static bool IsRuined(string palletId) => !string.IsNullOrEmpty(palletId) && s_ruined.Contains(palletId);
    public static long Now => ServiceLocator.TryGet<SimulationTimeService>(out var c) && c != null ? c.Day * 24L + c.Hour : -1;
    private static bool Night => PestRules.IsNight((int)(Now % 24));

    // ── save ──────────────────────────────────────────────────────────────────────────────────────────────

    public static PestState Capture() => s_state;

    public static void Restore(PestState saved)
    {
        ExterminatorVisit.Cancel();
        foreach (var b in s_bodies.Values) if (b != null) Destroy(b.gameObject);
        foreach (var f in s_nestFx.Values) if (f != null) Destroy(f.gameObject);
        s_bodies.Clear(); s_nestFx.Clear(); s_ruined.Clear();
        s_state = saved ?? new PestState();
        s_state.rats ??= new(); s_state.nests ??= new(); s_state.ruined ??= new();
        s_ruined.UnionWith(s_state.ruined);
        s_next = Time.unscaledTime + 1f;   // the old world is still being taken down in this frame
    }

    // ── time ──────────────────────────────────────────────────────────────────────────────────────────────

    private void Update()
    {
        if (Time.unscaledTime < s_next) return;
        s_next = Time.unscaledTime + 1f;
        if (!Active || ShiftDutyService.Loading || !ServiceLocator.TryGet<InventoryService>(out var inv) || inv == null) return;
        long now = Now;
        if (now < 0) return;
        if (s_state.lastHour < 0 || s_state.lastHour > now) s_state.lastHour = now;
        for (long h = System.Math.Max(s_state.lastHour + 1, now - 72); h <= now; h++) Hour(h, inv);   // a skipped night is lived through
        s_state.lastHour = now;
        Bodies(inv);
        Nests();
        if (s_state.nextVisit >= 0 && now >= s_state.nextVisit) Visit(false);
    }

    private void Hour(long hour, InventoryService inv)
    {
        int of = (int)(hour % 24);
        if (s_state.rats.Count == 0) { Arrive(hour, inv); return; }
        if (of == PestRules.BreedHour)
        {
            int before = s_state.rats.Count;
            PestRules.Breed(s_state, hour);
            if (s_state.rats.Count > before) SystemsLogWindow.LogWarning($"The rats bred in the night. There are {s_state.rats.Count} of them now.");
        }
        if (PestRules.IsNight(of)) return;
        if (of == PestRules.NightTo || s_state.rats.Any(r => string.IsNullOrEmpty(r.nest))) PestRules.Settle(s_state, Homes(inv));
        foreach (var id in PestRules.GnawHour(s_state, hour, id => Free(id))) Ruin(id, inv);
    }

    private void Arrive(long hour, InventoryService inv)
    {
        int today = (int)(hour / 24);
        int oldRot = SpoilageService.Rotten.Count(r => !s_ruined.Contains(r.PalletId) && today - r.ExpirationDayNumber > SpoilageRules.RatsAfterDays);
        float chance = PestRules.ArrivalChance(oldRot, MessService.All.Count(m => !m.IsSoot), (PestContract)s_state.contract) * (1f - 0.25f * SkillEffects.Best("recv.nose_for_rats", true));
        if (chance <= 0f || Random.value >= chance) return;
        PestRules.Add(s_state, hour);
        SystemsLogWindow.LogWarning(oldRot > 0 ? "The smell of rot brought a rat in." : "The dirt on the floor brought a rat in.");
        HudAlerts.Raise("rat-new", HudAlertLevel.Danger, "A rat got in", "One rat tonight is two tomorrow. Staff > Pest Control.", SomeStock(inv), 40f);
    }

    /// <summary>Stock pallets rats can move into: standing still, nobody's, not spoiled. The ones they are already in come first, then low ones.</summary>
    private static List<string> Homes(InventoryService inv)
    {
        var list = new List<(string id, int rank)>();
        foreach (var r in inv.GetAllPallets())
        {
            if (r == null || r.Quantity <= 0 || r.IsContaminated || !Free(r.PalletId)) continue;
            var link = PalletMasterLink.Find(r.PalletId);
            int rank = s_state.nests.Exists(n => n.pallet == r.PalletId) ? 0 : link.transform.position.y < 1.6f ? 1 : 2;
            list.Add((r.PalletId, rank));
        }
        return list.OrderBy(x => x.rank).ThenBy(x => x.id, System.StringComparer.Ordinal).Select(x => x.id).ToList();
    }

    private static bool Free(string palletId)
    {
        var link = PalletMasterLink.Find(palletId);
        if (link == null || link.GetComponentInParent<TruckController>() != null) return false;
        var freight = link.GetComponent<OutboundPalletBuilder>();
        if (freight != null && !string.IsNullOrEmpty(freight.OrderId)) return false;
        return PalletLifecycleResolver.IsAtRest(link.transform) && !PalletLifecycleResolver.IsReservedByTask(palletId, out _);
    }

    private void Ruin(string palletId, InventoryService inv)
    {
        s_ruined.Add(palletId);
        var link = PalletMasterLink.Find(palletId);
        if (link == null || !SpoilageService.Spoil(link.gameObject)) return;
        var r = inv.GetPallet(palletId);
        var sku = r == null || string.IsNullOrEmpty(r.SkuId) ? null : inv.GetSkuData(r.SkuId);
        string worth = sku != null ? $" ${SpoilageRules.Loss(r, sku):N0} of goods lost." : "";
        SystemsLogWindow.LogWarning("Rats ruined a pallet. Health code: it has to be destroyed." + worth);
        HudAlerts.Raise("rat-ruin", HudAlertLevel.Danger, "Rats ruined a pallet", "It has to go in a dumpster." + worth, link.transform.position, 30f);
    }

    // ── what you see ──────────────────────────────────────────────────────────────────────────────────────

    private void Bodies(InventoryService inv)
    {
        foreach (var id in s_bodies.Where(k => k.Value == null).Select(k => k.Key).ToList()) s_bodies.Remove(id);
        foreach (var id in s_bodies.Keys.Where(id => !s_state.rats.Exists(r => r.id == id)).ToList())
        {
            if (!s_bodies[id].Dying) Destroy(s_bodies[id].gameObject);
            s_bodies.Remove(id);
        }
        bool night = Night, visit = ExterminatorVisit.Running;
        long now = Now;
        foreach (var rat in s_state.rats)
        {
            if (!s_bodies.TryGetValue(rat.id, out var body))
            {
                // By day they are hidden, but a newcomer is seen running for cover, and now and then one peeks out.
                bool show = night || (!visit && (now - rat.born <= 1 || Random.value < 0.004f));
                if (!show) continue;
                body = RatBehavior.Spawn(Near(NestSpot(rat) ?? SomeStock(inv), 2f), rat.id);
                if (body == null) continue;
                s_bodies[rat.id] = body;
            }
            else if (!night && !visit && !body.Homing && !body.Dying) body.GoHome(Near(NestSpot(rat) ?? SomeStock(inv), 0.6f));
            body.transform.localScale = Vector3.one * PestRules.Scale(PestRules.AgeDays(rat, now));
        }
    }

    private static Vector3 Near(Vector3? at, float metres)
    {
        var o = Random.insideUnitCircle * metres;
        var p = at ?? Vector3.zero;
        return new Vector3(p.x + o.x, 1.12f, p.z + o.y);
    }

    private static Vector3? NestSpot(PestRat r)
    {
        var link = string.IsNullOrEmpty(r.nest) ? null : PalletMasterLink.Find(r.nest);
        return link != null ? link.transform.position : (Vector3?)null;
    }

    private static Vector3? SomeStock(InventoryService inv)
    {
        var all = inv.GetAllPallets().Where(r => r != null && r.Quantity > 0).Select(r => PalletMasterLink.Find(r.PalletId)).Where(l => l != null).ToList();
        return all.Count == 0 ? (Vector3?)null : all[Random.Range(0, all.Count)].transform.position;
    }

    private void Nests()
    {
        foreach (var id in s_nestFx.Keys.Where(id => !s_state.nests.Exists(n => n.pallet == id)).ToList())
        {
            if (s_nestFx[id] != null) Destroy(s_nestFx[id].gameObject);
            s_nestFx.Remove(id);
        }
        foreach (var n in s_state.nests)
        {
            if (n.gnawed < 0.1f || (s_nestFx.TryGetValue(n.pallet, out var fx) && fx != null)) continue;
            var link = PalletMasterLink.Find(n.pallet);
            if (link == null) continue;
            if (_root == null) { _root = new GameObject("RatNests").transform; DontDestroyOnLoad(_root.gameObject); }
            s_nestFx[n.pallet] = NestFx.On(link.transform, n.pallet, _root);
        }
    }

    // ── being caught ──────────────────────────────────────────────────────────────────────────────────────

    public static IEnumerable<RatBehavior> Seen => s_bodies.Values;

    /// <summary>Somebody picked this one up and put it outside.</summary>
    public static void Catch(int id)
    {
        if (s_bodies.TryGetValue(id, out var body) && body != null) { Destroy(body.gameObject); s_bodies.Remove(id); }
        Killed(id);
    }

    public static void Killed(int id)
    {
        if (!PestRules.Remove(s_state, id)) return;
        if (s_state.rats.Count == 0) SystemsLogWindow.Log("The last rat is gone.");
    }

    /// <summary>The body for a rat the exterminator has flushed out of <paramref name="at"/>. Null when it cannot be shown.</summary>
    public static RatBehavior Flush(PestRat rat, Vector3 at)
    {
        if (s_bodies.TryGetValue(rat.id, out var body) && body != null) return body;
        body = RatBehavior.Spawn(Near(at, 0.8f), rat.id);
        if (body == null) return null;
        body.transform.localScale = Vector3.one * PestRules.Scale(PestRules.AgeDays(rat, Now));
        return s_bodies[rat.id] = body;
    }

    public static Vector3? NestOf(PestRat r) => NestSpot(r);
    public static Vector3? AnyStock() => ServiceLocator.TryGet<InventoryService>(out var inv) && inv != null ? SomeStock(inv) : null;

    // ── the exterminator ──────────────────────────────────────────────────────────────────────────────────

    public static void SetContract(PestContract c)
    {
        if ((PestContract)s_state.contract == c) return;
        s_state.contract = (int)c;
        s_state.nextVisit = Now < 0 ? -1 : PestRules.NextVisit(Now, c);
        SystemsLogWindow.Log(c == PestContract.Never ? "Pest control contract cancelled." : $"Pest control contract: {c.ToString().ToLowerInvariant()} visits, ${PestRules.VisitCost:N0} each.");
    }

    public static string WhyNotCall()
    {
        if (!Active) return "Not while HAL is running the place.";
        if (ExterminatorVisit.Running) return "He is here.";
        if (!ServiceLocator.TryGet(out MoneyService money) || money == null || !money.CanAfford(PestRules.CallCost)) return "You can't afford it.";
        return null;
    }

    /// <summary>A visit: booked by the contract, or called by phone.</summary>
    public static void Visit(bool called)
    {
        var contract = (PestContract)s_state.contract;
        if (ExterminatorVisit.Running) return;
        if (!called) s_state.nextVisit = PestRules.NextVisit(Now, contract);
        int cost = called ? PestRules.CallCost : PestRules.VisitCost;
        if (!ServiceLocator.TryGet(out MoneyService money) || money == null || !money.CanAfford(cost))
        {
            SystemsLogWindow.LogWarning("The exterminator did not come: you can't pay him.");
            return;
        }
        money.Deduct(cost, FinanceCategory.ContractLabor);
        ExterminatorVisit.Begin(called ? PestRules.CatchChance(PestContract.Never) : PestRules.CatchChance(contract));
    }

    // ── alerts (called by SpoilageService.KeepAlerts every second) ────────────────────────────────────────

    public static void KeepAlerts()
    {
        if (s_state.rats.Count == 0) return;
        var rat = s_state.rats[0];
        HudAlerts.Keep("rats", s_state.rats.Count > 4 ? HudAlertLevel.Danger : HudAlertLevel.Warning, s_state.rats.Count == 1 ? "There is a rat in the building" : $"Rats in the building: {s_state.rats.Count}",
            "They breed at night.", NestSpot(rat), PestUI.Open, "Click for pest control");
    }
}
