using System.Collections.Generic;
using GameCore.Economy;
using GameCore.Inventory;
using GameCore.Services;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Rot (2026-12-23). Once a second: every stock pallet without a code date gets one (that also covers saves from before code dates: their
/// stock starts counting on the day of loading), and pallets past their date turn. Rotten = the record's IsContaminated, which is saved.
/// Only pallets standing still turn: what is on forks, claimed by a job or already an order's freight is left alone.
/// Rotten pallets get their stink from <see cref="RotFx"/>, are thrown out through <see cref="WasteService"/>, and draw rats (<see cref="PestService"/>).
/// Off in HAL blocks: nothing is dated, turns or is refused there.
/// </summary>
public class SpoilageService : MonoBehaviour
{
    private static SpoilageService s_instance;
    private static readonly List<PalletMasterRecord> s_rotten = new();
    private static readonly List<Vector3> s_smells = new();
    private static int s_tonight;
    private static Vector3 s_tonightAt, s_where;
    private float _next;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { s_instance = null; Clear(); }

    private static void Clear() { s_rotten.Clear(); s_smells.Clear(); s_tonight = 0; s_warming = 0; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        if (s_instance != null) return;
        var go = new GameObject("SpoilageService");
        DontDestroyOnLoad(go);
        s_instance = go.AddComponent<SpoilageService>();
        SceneManager.sceneLoaded += s_instance.SceneLoaded;
    }

    private void OnDestroy() { SceneManager.sceneLoaded -= SceneLoaded; if (s_instance == this) s_instance = null; }
    private void SceneLoaded(Scene s, LoadSceneMode m) { Clear(); }

    public static bool Active => AccidentService.Active;

    /// <summary>Every rotten pallet in the building, and where they stink (the ones on forks included).</summary>
    public static IReadOnlyList<PalletMasterRecord> Rotten => s_rotten;
    public static IReadOnlyList<Vector3> Smells => s_smells;

    public static int Today => ServiceLocator.TryGet<SimulationTimeService>(out var clock) && clock != null ? clock.Day : 0;

    /// <summary>Not stock any more: nobody may pick, restock or ship from it.</summary>
    public static bool IsRotten(string palletId) =>
        !string.IsNullOrEmpty(palletId) && Active && ServiceLocator.TryGet<InventoryService>(out var inv) && inv != null && IsRotten(inv.GetPallet(palletId));

    public static bool IsRotten(PalletMasterRecord r) => r != null && r.IsContaminated && Active;

    public static bool IsRotten(GameObject pallet)
    {
        var link = pallet != null ? pallet.GetComponent<PalletMasterLink>() : null;
        return link != null && IsRotten(link.PalletId);
    }

    /// <summary>Rats chewed it until it was ruined: same as rotten. False when it is not a stock pallet.</summary>
    public static bool Spoil(GameObject pallet)
    {
        var link = pallet != null ? pallet.GetComponent<PalletMasterLink>() : null;
        if (link == null || !Active || !ServiceLocator.TryGet<InventoryService>(out var inv) || inv == null) return false;
        var r = inv.GetPallet(link.PalletId);
        if (r == null) return false;
        r.ExpirationDayNumber = Mathf.Max(0, Today - 1);
        inv.MarkSpoiled(r);
        if (s_instance != null) s_instance._next = 0f;
        return true;
    }

    private void Update()
    {
        if (Time.unscaledTime < _next) return;
        _next = Time.unscaledTime + 1f;
        if (!Active) { if (s_rotten.Count > 0) Clear(); return; }
        if (ServiceLocator.TryGet<InventoryService>(out var inv) && inv != null) Sweep(inv);
    }

    private void Sweep(InventoryService inv)
    {
        int today = Today, turned = 0;
        s_rotten.Clear(); s_smells.Clear(); s_tonight = 0;
        foreach (var r in inv.GetAllPallets())
        {
            if (r == null || r.Quantity <= 0) continue;
            if (!r.IsContaminated)
            {
                if (r.ExpirationDayNumber < 0)
                {
                    var sku = string.IsNullOrEmpty(r.SkuId) ? null : inv.GetSkuData(r.SkuId);
                    if (sku == null) continue;   // empty pallets are not food
                    var (least, most) = CommodityRules.Life(sku.Commodity);
                    r.ExpirationDayNumber = SpoilageRules.LastGoodDay(today, Random.Range(least, most + 1));
                    continue;
                }
                int left = SpoilageRules.DaysLeft(r.ExpirationDayNumber, today);
                if (left > 1) continue;
                var soon = PalletMasterLink.Find(r.PalletId);
                if (soon == null) continue;
                var freight = soon.GetComponent<OutboundPalletBuilder>();
                if (freight != null && !string.IsNullOrEmpty(freight.OrderId)) continue;
                if (left == 1) { if (s_tonight++ == 0) s_tonightAt = soon.transform.position; continue; }
                if (soon.GetComponentInParent<TruckController>() != null || !PalletLifecycleResolver.IsAtRest(soon.transform) ||
                    PalletLifecycleResolver.IsReservedByTask(r.PalletId, out _)) continue;
                inv.MarkSpoiled(r);
                turned++;
            }
            var link = PalletMasterLink.Find(r.PalletId);
            if (link == null) continue;
            s_rotten.Add(r);
            s_where = link.transform.position;
            if (!IsFrozen(r)) s_smells.Add(link.transform.position);      // frozen does not stink
            RotFx.On(link.gameObject, r.PalletId);
        }
        if (turned > 0)
        {
            SystemsLogWindow.LogWarning(turned == 1 ? "A pallet went bad. It has to go in a dumpster." : $"{turned} pallets went bad. They have to go in a dumpster.");
        }
    }

    // ── produce and its temperature zone (ColdChain) ──────────────────────────────────────────────────────

    private static int s_warming;            // produce pallets out of their zone right now and still good
    private static float s_leastLeft;
    private static Vector3 s_warmingAt;

    /// <summary>Called by the cooling clock. Time outside adds up wherever the pallet is, except on a truck (they are refrigerated).</summary>
    public static void CheckColdChain(float hours)
    {
        s_warming = 0; s_leastLeft = ColdChain.Limit;
        if (!Active || !ServiceLocator.TryGet<InventoryService>(out var inv) || inv == null) return;
        int rotted = 0, froze = 0;
        foreach (var r in inv.GetAllPallets())
        {
            if (r == null || r.Quantity <= 0 || r.IsContaminated || string.IsNullOrEmpty(r.SkuId)) continue;
            var sku = inv.GetSkuData(r.SkuId);
            if (sku == null || !ColdChain.Needs(sku.Commodity)) continue;
            var link = PalletMasterLink.Find(r.PalletId);
            if (link == null || link.GetComponentInParent<TruckController>() != null) continue;
            float temp = CoolingService.TempAt(link.transform.position), warm = r.WarmHours, cold = r.ColdHours;
            ColdChain.Count(temp, hours, ref warm, ref cold);
            r.WarmHours = warm; r.ColdHours = cold;
            if (!ColdChain.Rots(warm) && !ColdChain.Freezes(cold))
            {
                int side = ColdChain.Side(temp);
                if (side == 0) continue;
                float left = ColdChain.Limit - (side > 0 ? warm : cold);
                if (s_warming++ == 0 || left < s_leastLeft) { s_leastLeft = left; s_warmingAt = link.transform.position; }
                continue;
            }
            // one on the forks or already an order's freight turns once it stands free
            var freight = link.GetComponent<OutboundPalletBuilder>();
            if (freight != null && !string.IsNullOrEmpty(freight.OrderId)) continue;
            if (!PalletLifecycleResolver.IsAtRest(link.transform) || PalletLifecycleResolver.IsReservedByTask(r.PalletId, out _)) continue;
            if (ColdChain.Frozen(warm, cold)) froze++; else rotted++;
            inv.MarkSpoiled(r);
        }
        if (rotted > 0) SystemsLogWindow.LogWarning($"{(rotted == 1 ? "A pallet of produce" : rotted + " pallets of produce")} got too warm and rotted. Keep produce at {ColdChain.Range}.");
        if (froze > 0) SystemsLogWindow.LogWarning($"{(froze == 1 ? "A pallet of produce" : froze + " pallets of produce")} froze. Freezer rot. Keep produce at {ColdChain.Range}.");
        if (rotted + froze > 0 && s_instance != null) s_instance._next = 0f;
    }

    /// <summary>Lost to the cold, not to age or heat.</summary>
    public static bool IsFrozen(PalletMasterRecord r) => IsRotten(r) && ColdChain.Frozen(r.WarmHours, r.ColdHours);

    // ── alerts (called by HudAlertsRuntime every second) ──────────────────────────────────────────────────

    public static void KeepAlerts()
    {
        if (!Active) return;
        PestService.KeepAlerts();
        if (s_warming > 0)
            GameCore.Hud.HudAlerts.Keep("cold-chain", GameCore.Hud.HudAlertLevel.Warning, s_warming == 1 ? "A produce pallet is out of temperature" : $"{s_warming} produce pallets are out of temperature",
                $"Get it to {ColdChain.Range} (a cooled room). The first is lost in {Mathf.Max(0f, s_leastLeft):0.#} game h.", s_warmingAt);
        if (s_rotten.Count > 0)
            GameCore.Hud.HudAlerts.Keep("rot", GameCore.Hud.HudAlertLevel.Danger, s_rotten.Count == 1 ? "A pallet has gone bad" : $"{s_rotten.Count} pallets have gone bad",
                WasteService.Door == 0 ? "They can only go in a dumpster." : "Click a rotten pallet to send it to the dumpster.", s_where,
                WasteService.Door == 0 ? WasteUI.Open : null, WasteService.Door == 0 ? "Click to call the waste company" : null);
        if (s_tonight > 0)
            GameCore.Hud.HudAlerts.Keep("rot-soon", GameCore.Hud.HudAlertLevel.Warning, s_tonight == 1 ? "A pallet rots tonight" : $"{s_tonight} pallets rot tonight",
                "Ship it before midnight.", s_tonightAt);
    }
}
