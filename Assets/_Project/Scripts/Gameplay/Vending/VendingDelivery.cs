using System.Collections;
using System.Collections.Generic;
using System.Linq;
using GameCore.Hud;
using UnityEngine;

/// <summary>
/// The vending guy's visit (2026-12-24): the van drives in through the gate, he wheels boxes to every machine with an order that is due, opens it and fills
/// slot by slot while idle people nearby come and watch, cheer or groan, then he drives off. Paid when ordered. Not saved: an order still open after a load
/// starts a new trip, and slots already filled are not filled twice. When the trip cannot happen the machines are filled without it.
/// </summary>
public class VendingDelivery : MonoBehaviour
{
    public const string PrefabPath = "Vending/VendingVan";
    private const int NoWayMinutes = 120, TripMinutes = 150;   // game minutes: road never clear / trip never finished
    private const float WalkSpeed = 1.9f, WatchRange = 28f;

    private static VendingDelivery s_instance;
    private EmployeeCar _car;
    private GameObject _crew;
    private readonly List<CrewStage.Part> _watchers = new();
    private VendingMachine _open;
    private long _since;
    private float _next;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => s_instance = null;

    private void Awake() => s_instance = this;

    public static bool Running => s_instance != null && s_instance._car != null;
    public static Transform Van => Running ? s_instance._car.transform : null;

    /// <summary>A load or another scene: everything of the visit is gone.</summary>
    public static void Cancel()
    {
        if (s_instance == null) return;
        s_instance.CleanUp();
        if (s_instance._car != null) Destroy(s_instance._car.gameObject);
        s_instance._car = null;
    }

    private void CleanUp()
    {
        if (_crew != null) Destroy(_crew);
        _crew = null;
        if (_open != null) _open.Open(false);
        _open = null;
        foreach (var w in _watchers) CrewStage.Leave(w);
        _watchers.Clear();
    }

    private static List<VendingMachine> Due(long now) => VendingService.Machines.Where(m => m.State.ordered && m.State.due <= now).ToList();

    private void Update()
    {
        if (Time.time < _next || GameWeek.Service() == null || ShiftDutyService.Loading) return;
        _next = Time.time + 0.5f;
        long now = GameWeek.NowMinute;
        if (_car != null)
        {
            if (now - _since > TripMinutes && Due(now).Count > 0)
            {
                Debug.LogWarning("[VendingDelivery] The visit did not finish - the machines are filled without it.");
                Cancel();
                FillQuietly(Due(now));
            }
            return;
        }
        if (_crew != null || _watchers.Count > 0) CleanUp();   // the van was taken away under him
        var due = Due(now);
        if (due.Count == 0) return;
        var prefab = Resources.Load<GameObject>(PrefabPath);
        if (!VendingService.Active || prefab == null || !EmployeeCarService.HasYard || now - due.Min(m => m.State.due) > NoWayMinutes) { FillQuietly(due); return; }
        _car = EmployeeCarService.TryDispatchAmbulance(prefab, due[0].Front(0), OnScene, "Vending Van");
        if (_car == null) return;   // road at the gate not clear: ask again
        _since = now;
        StartCoroutine(Spotted(_car.transform, due[0]));
    }

    private static void FillQuietly(List<VendingMachine> due)
    {
        foreach (var m in due)
        {
            for (int i = 0; i < VendingRules.Slots; i++) VendingRules.Fill(m.State, i);
            VendingRules.CloseOrder(m.State);
        }
        if (due.Count > 0) SystemsLogWindow.Log($"The vending guy filled {(due.Count == 1 ? "the machine" : $"{due.Count} machines")}.");
    }

    // ── the crew sees him coming ──────────────────────────────────────────────────────────────────────────

    private static List<EmployeeIdentity> Near(Vector3 at, float range) => EmployeeRegistry.Instance == null ? new List<EmployeeIdentity>()
        : EmployeeRegistry.Instance.All.Where(e => CrewStage.Available(e) && (e.transform.position - at).magnitude < range)
            .OrderBy(e => (e.transform.position - at).sqrMagnitude).ToList();

    private IEnumerator Spotted(Transform van, VendingMachine m)
    {
        SystemsLogWindow.Log("The vending van is at the gate.");
        yield return new WaitForSeconds(2f);
        if (van == null || m == null) yield break;
        HudAlerts.Raise("vending-van", HudAlertLevel.Warning, "The vending guy is here", "The crew saw the van. Expect a crowd at the machine.", m.Face, 25f);
        int n = 0;
        foreach (var e in Near(m.Face, 60f).Take(3))
        {
            if (e == null) continue;
            WorldSpeechBubbles.Show(e.transform, VendingLines.Pick(VendingSay.VanComing), 4f);
            var bubble = e.GetComponentInChildren<EmoteBubble>();
            if (bubble != null && bubble.isActiveAndEnabled) bubble.Play(EmoteLibrary.Get("emote_exclamations"), 2.5f);
            if (n++ == 0 && BreakService.IsBetweenJobs(e)) { var c = MoodClipLibrary.Named("Cheering"); if (c != null) MoodClipPlayer.For(e).Play(c, 2.2f); }
            yield return new WaitForSeconds(1.3f);
        }
    }

    private void Gather(VendingMachine m)
    {
        foreach (var e in Near(m.Face, WatchRange))
        {
            if (_watchers.Count >= VendingRules.MaxWatchers) break;
            if (!BreakService.IsBetweenJobs(e)) continue;
            int i = _watchers.Count;
            float side = (i % 2 == 0 ? 1f : -1f) * (0.45f + 0.27f * (i / 2));
            var spot = CrewStage.Reachable(e, m.Watch(side, 2.3f + 0.35f * (i % 3)), 0.8f);
            if (spot == null) continue;
            var part = new CrewStage.Part { e = e, spot = spot.Value, look = () => m != null ? m.Face : e.transform.position + e.transform.forward, clips = new[] { "Talking", "Clapping" },
                lines = VendingLines.Of(Mood(m) >= 1f ? VendingSay.WatchGood : VendingSay.WatchJunk), what = "Watching the vending guy", minutes = 60, lineGap = 8f };
            if (CrewStage.Join(part)) _watchers.Add(part);
        }
    }

    /// <summary>What the crowd thinks of what goes in: the average of the slots that change, -1 (junk) to 3 (good).</summary>
    private static float Mood(VendingMachine m)
    {
        float sum = 0f; int n = 0;
        for (int i = 0; i < m.State.slots.Length; i++)
        {
            var p = VendingRules.Find(m.State.ordered ? m.State.want[i] : m.State.slots[i].product);
            if (p == null) continue;
            sum += VendingRules.Enjoy(p, false, 0); n++;
        }
        return n > 0 ? sum / n : 0f;
    }

    // ── on foot (run by the van, standing at the building) ────────────────────────────────────────────────

    private IEnumerator OnScene(EmployeeCar car)
    {
        yield return new WaitForSeconds(0.7f);
        var van = car.GetComponent<VendingVan>();
        _crew = new GameObject("VendingCrew");
        var man = Instantiate(van.vendor, van.BackDoors, car.transform.rotation * Quaternion.Euler(0f, 180f, 0f), _crew.transform);
        foreach (var c in man.GetComponentsInChildren<Behaviour>(true)) if (!(c is Animator)) c.enabled = false;   // the pack's own wander script and agent
        foreach (var c in man.GetComponentsInChildren<Collider>(true)) c.enabled = false;
        var anim = man.GetComponentInChildren<Animator>();
        anim.applyRootMotion = false; anim.cullingMode = AnimatorCullingMode.AlwaysAnimate; DuckUnder.Attach(anim);
        var hands = man.AddComponent<VendorHands>();
        var cart = Instantiate(van.trolley, _crew.transform).transform;
        var bar = cart.Find("Grip");
        hands.grip = bar != null ? bar : cart;

        Vector3 from = van.BackDoors;
        var done = new HashSet<VendingMachine>();
        while (_crew != null)
        {
            var m = Due(GameWeek.NowMinute).FirstOrDefault(x => !done.Contains(x));
            if (m == null) break;
            done.Add(m);
            var way = AmbulanceService.Way(from, m.Front(0));
            if (way == null) { Debug.LogWarning("[VendingDelivery] No way on foot to a vending machine - filled without the visit."); FillQuietly(new List<VendingMachine> { m }); continue; }
            Gather(m);
            yield return Push(way, man.transform, anim, cart);
            if (_crew == null) yield break;
            from = man.transform.position;
            if (m == null || !m.isActiveAndEnabled || m.State == null || !m.State.ordered) continue;
            yield return Restock(m, man.transform, anim, cart, hands);
        }
        if (_crew == null) yield break;
        var back = AmbulanceService.Way(man.transform.position, van.BackDoors);
        if (back != null) yield return Push(back, man.transform, anim, cart);
        CleanUp();
        yield return new WaitForSeconds(0.8f);
    }

    /// <summary>He walks the way with the hand truck in front of him.</summary>
    private IEnumerator Push(List<Vector3> way, Transform man, Animator anim, Transform cart)
    {
        float total = (way.Count - 1) * 0.25f;
        for (float s = 0f; s < total; )
        {
            if (_crew == null) yield break;
            s = Mathf.Min(total, s + WalkSpeed * Time.deltaTime);
            Vector3 p = AmbulanceService.At(way, s), dir = AmbulanceService.At(way, s + 0.5f) - AmbulanceService.At(way, s - 0.3f); dir.y = 0f;
            man.position = p;
            if (dir.sqrMagnitude > 0.001f) man.rotation = Quaternion.RotateTowards(man.rotation, Quaternion.LookRotation(dir), 260f * Time.deltaTime);
            cart.SetPositionAndRotation(man.position + man.forward * 0.62f, man.rotation);
            anim.SetBool("isWalking", Time.deltaTime > 0f);
            yield return null;
        }
        anim.SetBool("isWalking", false);
    }

    private IEnumerator Restock(VendingMachine m, Transform man, Animator anim, Transform cart, VendorHands hands)
    {
        _open = m;
        hands.grip = null;
        Vector3 stand = m.Front(0) - m.Out * 0.12f, park = m.Front(0) + Vector3.Cross(Vector3.up, m.Out) * 0.95f;
        Vector3 cartFrom = cart.position; Quaternion cartRot = cart.rotation;
        float mood = Mood(m);
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.8f)
        {
            if (_crew == null || m == null) yield break;
            cart.SetPositionAndRotation(Vector3.Lerp(cartFrom, park, t), Quaternion.Slerp(cartRot, Quaternion.LookRotation(-m.Out), t));
            AmbulanceService.Walk(man, anim, stand, m.Face);
            yield return null;
        }
        // whoever is buying right now finishes; the rest of the line steps aside
        for (float t = 0f; t < 10f && m != null && m.Line.Count > 0; t += Time.deltaTime)
        {
            if (_crew == null) yield break;
            if (m.Line.Count > 1) m.Line.RemoveRange(1, m.Line.Count - 1);
            AmbulanceService.Walk(man, anim, park, m.Face);
            yield return null;
        }
        if (_crew == null || m == null) yield break;
        m.Open(true);
        WorldSpeechBubbles.Show(man, VendingLines.Pick(VendingSay.Vendor), 4f);
        yield return Hold(1.2f, m, man, anim, stand);
        var boxes = cart.Cast<Transform>().Where(c => c.name.StartsWith("Box")).ToList();
        int filled = 0;
        for (int i = 0; i < VendingRules.Slots; i++)
        {
            if (_crew == null || m == null || m.State == null || !m.State.ordered) yield break;
            if (m.State.qty[i] <= 0) continue;
            hands.reach = cart.position + Vector3.up * 0.75f;
            yield return Hold(0.55f, m, man, anim, stand);
            if (_crew == null || m == null || m.State == null || !m.State.ordered) yield break;
            var held = VendingArt.Item(VendingRules.Find(m.State.want[i]), _crew.transform);
            held.localScale = Vector3.one * 1.6f;
            hands.reach = m.SlotPoint(i);
            for (float t = 0f; t < 0.75f; t += Time.deltaTime)
            {
                if (_crew == null || m == null) yield break;
                AmbulanceService.Walk(man, anim, stand, m.Face);
                held.SetPositionAndRotation(Vector3.Lerp(cart.position + Vector3.up * 0.8f, m.SlotPoint(i), Mathf.SmoothStep(0f, 1f, t / 0.65f)), Quaternion.LookRotation(m.Out));
                yield return null;
            }
            Destroy(held.gameObject);
            if (m.State == null || !m.State.ordered) yield break;
            VendingRules.Fill(m.State, i);
            m.Filled(i);
            if (++filled % 2 == 0 && boxes.Count > 0) { boxes[boxes.Count - 1].gameObject.SetActive(false); boxes.RemoveAt(boxes.Count - 1); }
        }
        hands.reach = null;
        m.Open(false); _open = null;
        VendingRules.CloseOrder(m.State);
        SystemsLogWindow.Log("The vending guy filled a machine.");
        Verdict(mood);
        yield return Hold(3f, m, man, anim, stand);
        foreach (var w in _watchers) CrewStage.Leave(w);
        _watchers.Clear();
        if (hands != null) { var bar = cart != null ? cart.Find("Grip") : null; hands.grip = bar; }
    }

    private IEnumerator Hold(float seconds, VendingMachine m, Transform man, Animator anim, Vector3 stand)
    {
        for (float t = 0f; t < seconds; t += Time.deltaTime)
        {
            if (_crew == null || m == null) yield break;
            AmbulanceService.Walk(man, anim, stand, m.Face);
            yield return null;
        }
    }

    /// <summary>The crowd cheers or boos, and feels it a little.</summary>
    private void Verdict(float mood)
    {
        bool good = mood >= 1f;
        foreach (var w in _watchers)
        {
            if (w.Over || !w.There) continue;
            w.clips = good ? new[] { "Cheering", "Clapping" } : new[] { "Angry", "Yelling" };
            w.lines = VendingLines.Of(good ? VendingSay.WatchGood : VendingSay.WatchJunk);
            var clips = MoodClipPlayer.For(w.e);
            var c = MoodClipLibrary.Named(w.clips[Random.Range(0, 2)]);
            if (c != null) clips.Play(c, 2.8f);
            VendingService.Feel(w.e, good ? 1f : -1f);
        }
    }
}
