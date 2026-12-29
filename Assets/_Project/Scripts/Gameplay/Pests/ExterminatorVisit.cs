using System.Collections;
using System.Collections.Generic;
using System.Linq;
using GameCore.Hud;
using UnityEngine;
using Random = UnityEngine.Random;

/// <summary>
/// The exterminator's visit (2026-12-24): his van drives in, he walks to the nests in a yellow suit, mask and spray tank, sprays, and the rats come
/// running out. Who he catches is decided by <see cref="PestRules.Caught"/>. Paid when he is sent. Not saved: after a load he is simply gone.
/// Without a road or a way on foot the rats are caught without the show.
/// </summary>
public class ExterminatorVisit : MonoBehaviour
{
    private const float GiveUpSeconds = 240f, WalkSpeed = 2.2f;
    private static ExterminatorVisit s_instance;
    private EmployeeCar _car;
    private GameObject _man;
    private readonly HashSet<int> _marked = new();
    private float _chance, _began;
    private bool _waiting, _running;
    private readonly List<Material> _made = new();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => s_instance = null;

    public static bool Running => s_instance != null && s_instance._running;

    public static void Begin(float chance)
    {
        if (s_instance == null)
        {
            var go = new GameObject("ExterminatorVisit");
            DontDestroyOnLoad(go);
            s_instance = go.AddComponent<ExterminatorVisit>();
        }
        s_instance._running = s_instance._waiting = true;
        s_instance._chance = chance;
        s_instance._began = Time.time;
        SystemsLogWindow.Log("The exterminator is on the way.");
    }

    public static void Cancel()
    {
        if (s_instance == null) return;
        s_instance.CleanUp();
        if (s_instance._car != null) Destroy(s_instance._car.gameObject);
        s_instance._car = null;
        s_instance._running = s_instance._waiting = false;
    }

    private void CleanUp()
    {
        StopAllCoroutines();
        if (_man != null) Destroy(_man);
        _man = null;
        foreach (var m in _made) if (m != null) Destroy(m);
        _made.Clear();
    }

    private void Update()
    {
        if (!_running) return;
        if (Time.time - _began > GiveUpSeconds) { Cancel(); Quietly(); return; }
        if (!_waiting) { if (_car == null) { CleanUp(); _running = false; } return; }
        var prefab = Resources.Load<GameObject>(VendingDelivery.PrefabPath);
        var goal = Stops().Select(s => s.at).Cast<Vector3?>().FirstOrDefault() ?? PestService.AnyStock();
        if (prefab == null || !EmployeeCarService.HasYard || goal == null)
        {
            Debug.LogWarning($"[Exterminator] No van visit (van {prefab != null}, road {EmployeeCarService.HasYard}, goal {goal != null}): the rats are caught without it.");
            _running = _waiting = false; Quietly(); return;
        }
        _car = EmployeeCarService.TryDispatchAmbulance(prefab, goal.Value, OnScene, "Exterminator Van");
        if (_car == null) return;   // road at the gate not clear: ask again
        _waiting = false;
        Dress(_car);
        HudAlerts.Raise("exterminator", HudAlertLevel.Warning, "The exterminator is here", "Watch him work.", goal, 25f);
    }

    /// <summary>No show: the rats are caught anyway.</summary>
    private void Quietly()
    {
        var caught = PestRules.Caught(PestService.State, _chance, () => Random.value);
        foreach (var id in caught) PestService.Killed(id);
        Report(caught.Count);
    }

    private static void Report(int caught) => SystemsLogWindow.Log(caught == 0 ? "The exterminator found no rats."
        : $"The exterminator caught {caught} {(caught == 1 ? "rat" : "rats")}. {(PestService.Count == 0 ? "None left." : $"{PestService.Count} still loose.")}");

    /// <summary>One stop per nest (and one for rats without a nest).</summary>
    private static List<(Vector3 at, List<int> rats)> Stops()
    {
        var stops = new List<(Vector3 at, List<int> rats)>();
        foreach (var g in PestService.State.rats.GroupBy(r => r.nest ?? ""))
        {
            var at = PestService.NestOf(g.First()) ?? PestService.AnyStock();
            if (at != null) stops.Add((at.Value, g.Select(r => r.id).ToList()));
        }
        return stops;
    }

    // ── on foot (run by the van, standing at the building) ────────────────────────────────────────────────

    private IEnumerator OnScene(EmployeeCar car)
    {
        yield return new WaitForSeconds(0.7f);
        var van = car.GetComponent<VendingVan>();
        _man = Instantiate(van.vendor, van.BackDoors, car.transform.rotation * Quaternion.Euler(0f, 180f, 0f));
        foreach (var c in _man.GetComponentsInChildren<Behaviour>(true)) if (!(c is Animator)) c.enabled = false;
        foreach (var c in _man.GetComponentsInChildren<Collider>(true)) c.enabled = false;
        var anim = _man.GetComponentInChildren<Animator>();
        anim.applyRootMotion = false; anim.cullingMode = AnimatorCullingMode.AlwaysAnimate; DuckUnder.Attach(anim);
        Suit(anim);

        _marked.Clear();
        foreach (var id in PestRules.Caught(PestService.State, _chance, () => Random.value)) _marked.Add(id);
        int caught = 0;
        Vector3 from = van.BackDoors;
        var stops = Stops();
        while (stops.Count > 0 && _man != null)
        {
            var stop = stops.OrderBy(s => (s.at - from).sqrMagnitude).First();
            stops.Remove(stop);
            var way = AmbulanceService.Way(from, stop.at);
            if (way == null)
            {
                foreach (var id in stop.rats) if (_marked.Contains(id)) { PestService.Killed(id); caught++; }
                continue;
            }
            yield return Walk(way, anim);
            if (_man == null) yield break;
            from = _man.transform.position;
            yield return Spray(stop.at, anim);
            foreach (var id in stop.rats)
            {
                var rat = PestService.State.rats.Find(r => r.id == id);
                if (rat == null) continue;
                var body = PestService.Flush(rat, stop.at);
                bool gets = _marked.Contains(id);
                if (gets) caught++;
                if (body == null) { if (gets) PestService.Killed(id); continue; }
                if (gets) body.Die();
                yield return new WaitForSeconds(0.25f);
            }
            yield return new WaitForSeconds(1.6f);
        }
        if (_man == null) yield break;
        WorldSpeechBubbles.Show(_man.transform, caught > 0 ? Lines[Random.Range(0, Lines.Length)] : "Clean as a whistle. Suspicious.", 4f);
        Report(caught);
        var back = AmbulanceService.Way(_man.transform.position, van.BackDoors);
        if (back != null) yield return Walk(back, anim);
        if (_man != null) Destroy(_man);
        _man = null;
        yield return new WaitForSeconds(0.8f);
    }

    private static readonly string[] Lines =
    {
        "Got 'em. Well, got SOME of 'em.", "That one had a family. Had.", "You could saddle that one.", "Stop leaving them snacks and we'll talk.",
        "They were organised in there. Little forklift and everything.", "Another day, another tail.",
    };

    private IEnumerator Walk(List<Vector3> way, Animator anim)
    {
        float total = (way.Count - 1) * 0.25f;
        for (float s = 0f; s < total - 0.9f; )
        {
            if (_man == null) yield break;
            s = Mathf.Min(total, s + WalkSpeed * Time.deltaTime);
            Vector3 p = AmbulanceService.At(way, s), dir = AmbulanceService.At(way, s + 0.5f) - AmbulanceService.At(way, s - 0.3f); dir.y = 0f;
            _man.transform.position = p;
            if (dir.sqrMagnitude > 0.001f) _man.transform.rotation = Quaternion.RotateTowards(_man.transform.rotation, Quaternion.LookRotation(dir), 300f * Time.deltaTime);
            anim.SetBool("isWalking", Time.deltaTime > 0f);
            yield return null;
        }
        anim.SetBool("isWalking", false);
    }

    private IEnumerator Spray(Vector3 at, Animator anim)
    {
        WorldSpeechBubbles.Show(_man.transform, "Come out, you little freeloaders.", 3f);
        var ps = DustPuff.Make("Spray", null);
        if (ps != null)
        {
            var main = ps.main;
            main.useUnscaledTime = false; main.maxParticles = 160;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2.4f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.3f, 1.4f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.25f, 0.6f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.85f, 0.92f, 0.75f, 0.45f), new Color(0.95f, 0.95f, 0.9f, 0.3f));
        }
        for (float t = 0f; t < 2.2f; t += Time.deltaTime)
        {
            if (_man == null) break;
            var to = at - _man.transform.position; to.y = 0f;
            if (to.sqrMagnitude > 0.01f) _man.transform.rotation = Quaternion.RotateTowards(_man.transform.rotation, Quaternion.LookRotation(to), 300f * Time.deltaTime);
            if (ps != null && Time.deltaTime > 0f)
            {
                ps.transform.position = Vector3.Lerp(_man.transform.position + Vector3.up * 0.9f + _man.transform.forward * 0.5f, at + Vector3.up * 0.3f, Mathf.PingPong(t, 1f));
                ps.Emit(2);
            }
            yield return null;
        }
        if (ps != null) Destroy(ps.gameObject, 3f);
    }

    // ── his kit (all made from simple shapes) ─────────────────────────────────────────────────────────────

    private static readonly Color SuitYellow = new(1f, 0.86f, 0.18f), Dark = new(0.12f, 0.13f, 0.14f), Tank = new(0.9f, 0.34f, 0.06f), Lens = new(0.35f, 0.75f, 0.85f);

    private void Suit(Animator a)
    {
        var block = new MaterialPropertyBlock();
        block.SetColor("_BaseColor", SuitYellow);
        foreach (var r in _man.GetComponentsInChildren<Renderer>(true)) r.SetPropertyBlock(block);
        if (!a.isHuman) return;
        var f = _man.transform;
        var head = a.GetBoneTransform(HumanBodyBones.Head);
        var chest = a.GetBoneTransform(HumanBodyBones.Chest) ?? a.GetBoneTransform(HumanBodyBones.Spine);
        var hand = a.GetBoneTransform(HumanBodyBones.RightHand);
        if (head != null)
        {
            var h = head.position + Vector3.up * 0.1f;
            Part(PrimitiveType.Sphere, head, h + Vector3.up * 0.03f - f.forward * 0.02f, f.rotation, new Vector3(0.34f, 0.34f, 0.32f), SuitYellow);   // hood
            Part(PrimitiveType.Sphere, head, h + f.forward * 0.14f - Vector3.up * 0.05f, f.rotation, new Vector3(0.17f, 0.13f, 0.12f), Dark);        // mask
            foreach (var side in new[] { -1f, 1f })
            {
                Part(PrimitiveType.Sphere, head, h + f.forward * 0.15f + f.right * (0.06f * side) + Vector3.up * 0.045f, f.rotation, new Vector3(0.085f, 0.07f, 0.05f), Lens);
                Part(PrimitiveType.Cylinder, head, h + f.forward * 0.17f + f.right * (0.09f * side) - Vector3.up * 0.07f, f.rotation * Quaternion.Euler(90f, 0f, 0f), new Vector3(0.07f, 0.025f, 0.07f), Dark);
            }
        }
        if (chest != null)
        {
            var back = chest.position - f.forward * 0.24f;
            Part(PrimitiveType.Capsule, chest, back, f.rotation, new Vector3(0.24f, 0.28f, 0.24f), Tank);
            Part(PrimitiveType.Cylinder, chest, back + Vector3.up * 0.3f, f.rotation, new Vector3(0.09f, 0.03f, 0.09f), Dark);
        }
        if (hand != null)
            Part(PrimitiveType.Cylinder, hand, hand.position + f.forward * 0.25f, f.rotation * Quaternion.Euler(90f, 0f, 0f), new Vector3(0.035f, 0.32f, 0.035f), Dark);   // spray wand
    }

    private GameObject Part(PrimitiveType type, Transform bone, Vector3 at, Quaternion rot, Vector3 size, Color color)
    {
        var go = GameObject.CreatePrimitive(type);
        Destroy(go.GetComponent<Collider>());
        go.transform.SetPositionAndRotation(at, rot);
        go.transform.localScale = size;
        go.transform.SetParent(bone, true);
        var m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        m.SetColor("_BaseColor", color); m.SetFloat("_Smoothness", 0.35f);
        _made.Add(m);
        go.GetComponent<Renderer>().sharedMaterial = m;
        return go;
    }

    private void Sign(Transform van, float side)
    {
        var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        var go = new GameObject("Sign");
        go.transform.SetPositionAndRotation(van.TransformPoint(new Vector3(0.9f * side, 1.55f, -0.75f)), van.rotation * Quaternion.Euler(0f, -90f * side, 0f));
        go.transform.SetParent(van, true);
        var text = go.AddComponent<TextMesh>();
        text.font = font; text.text = "RAT\nPATROL"; text.fontStyle = FontStyle.Bold;
        text.fontSize = 90; text.characterSize = 0.045f; text.lineSpacing = 0.85f;
        text.anchor = TextAnchor.MiddleCenter; text.alignment = TextAlignment.Center; text.color = Color.white;
        // The font's own shader draws through the van; the sprite shader is hidden behind things. The glyphs come out dark.
        var mat = new Material(Shader.Find("Sprites/Default")) { mainTexture = font.material.mainTexture };
        _made.Add(mat);
        go.GetComponent<MeshRenderer>().sharedMaterial = mat;
    }

    /// <summary>The vending van painted poison green, its sign swapped for ours, with a big dead rat on the roof, belly up.</summary>
    private void Dress(EmployeeCar car)
    {
        var renderers = car.GetComponentsInChildren<Renderer>();
        var hidden = new Material(Shader.Find("Sprites/Default")) { color = Color.clear };
        _made.Add(hidden);
        foreach (var r in renderers)
        {
            var mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                if (mats[i] == null) continue;
                string n = mats[i].name;
                if (n.StartsWith("Van_Teal") || n.StartsWith("Van_White") || n.StartsWith("Van_Red")) mats[i] = hidden;   // the snack sign
                else if (n.StartsWith("Van_Body")) _made.Add(mats[i] = new Material(mats[i]) { color = new Color(0.36f, 0.62f, 0.12f) });
            }
            r.sharedMaterials = mats;
        }
        foreach (var side in new[] { -1f, 1f }) Sign(car.transform, side);
        var prefab = RatBehavior.Prefab();
        if (prefab == null || renderers.Length == 0) return;
        var box = renderers[0].bounds;
        foreach (var r in renderers) box.Encapsulate(r.bounds);
        var holder = new GameObject("RoofRat");
        holder.SetActive(false);   // so none of the rat's own scripts wake
        var rat = Instantiate(prefab, holder.transform);
        foreach (var c in rat.GetComponentsInChildren<MonoBehaviour>(true)) DestroyImmediate(c);
        foreach (var c in rat.GetComponentsInChildren<UnityEngine.AI.NavMeshAgent>(true)) DestroyImmediate(c);
        foreach (var c in rat.GetComponentsInChildren<Animator>(true)) DestroyImmediate(c);
        foreach (var c in rat.GetComponentsInChildren<Collider>(true)) DestroyImmediate(c);
        rat.transform.localPosition = Vector3.zero;
        rat.transform.localRotation = Quaternion.identity;
        rat.transform.localScale = Vector3.one * 7f;
        holder.transform.SetParent(car.transform, false);
        holder.transform.SetPositionAndRotation(new Vector3(box.center.x, box.max.y + 0.5f, box.center.z), car.transform.rotation * Quaternion.Euler(0f, 0f, 180f));
        holder.SetActive(true);
    }
}
