using System.Collections.Generic;
using GameCore.Hud;
using TMPro;
using UnityEngine;
using Random = UnityEngine.Random;

/// <summary>Pranks on a supervisor (somebody sneaks up with a sign or a whoopee cushion), and a supervisor pulling two people apart. Not saved.</summary>
public static partial class SupervisorTrouble
{
    private enum PrankStep { Sneak, Do, After }
    private sealed class PrankScene { public CrewStage.Part who, boss; public EmployeeIdentity e, b; public Prank kind; public PrankStep step; public long since; public float at; public bool caught; public GameObject cushion; }
    private sealed class Sign { public EmployeeIdentity boss; public SignOnBack go; public long until; public float nextLaugh; }

    private static PrankScene s_prank;
    private static readonly List<Sign> s_signs = new();
    private static AudioClip s_fart;

    private static void ClearPranks()
    {
        if (s_prank?.cushion != null) Object.Destroy(s_prank.cushion);
        s_prank = null;
        foreach (var s in s_signs) if (s.go != null) Object.Destroy(s.go.gameObject);
        s_signs.Clear();
    }

    private static bool HasSign(EmployeeIdentity b) => s_signs.Exists(s => s.boss == b);

    public static string Describe(EmployeeIdentity e) => e != null && s_signs.Count > 0 && HasSign(e) ? "Has no idea what is on their back" : null;

    /// <summary>False = not now: somebody is busy, too far apart, or another prank is on.</summary>
    public static bool TryPrank(EmployeeIdentity e, EmployeeIdentity b, Prank kind)
    {
        if (s_prank != null || e == null || b == null || HasSign(b) || SupervisorTalks.IsBoss(b) || SupervisorTalks.IsWanted(e) || !CrewStage.Available(e) || !CrewStage.Available(b) || !BreakService.IsBetweenJobs(e)) return false;
        if ((e.transform.position - b.transform.position).magnitude > 45f) return false;
        var spot = CrewStage.Reachable(e, Behind(b), 1.5f);
        if (spot == null) return false;
        var p = new CrewStage.Part { e = e, spot = spot.Value, look = () => b != null ? b.transform.position : spot.Value, minutes = 30, patience = 0, what = "Up to something" };
        if (!CrewStage.Join(p)) return false;
        s_prank = new PrankScene { e = e, b = b, who = p, kind = kind, since = GameWeek.NowMinute };
        Say(e, Pick(TroubleLines.Sneaking), 3.5f);
        return true;
    }

    private static Vector3 Behind(EmployeeIdentity b) => b.transform.position - b.transform.forward * 0.95f;

    /// <summary>Twice a second from HrService.</summary>
    public static void Tick(long now)
    {
        TickPrank(now);
        for (int i = s_signs.Count - 1; i >= 0; i--) TickSign(s_signs[i], now, i);
    }

    private static void TickPrank(long now)
    {
        var s = s_prank;
        if (s == null) return;
        if (s.e == null || s.b == null || s.who.Over || (s.boss != null && s.boss.Over && s.step < PrankStep.After)) { EndPrank(); return; }
        switch (s.step)
        {
            case PrankStep.Sneak:
                if (now - s.since > 20 || SupervisorTalks.IsBoss(s.b)) { EndPrank(); return; }
                float d = Vector3.Distance(s.e.transform.position, s.b.transform.position);
                if (s.boss == null)
                {
                    if (d < 7f)
                    {
                        // The supervisor stops to look at something for a moment, back turned.
                        Vector3 here = s.b.transform.position, ahead = here + (here - s.e.transform.position).normalized * 4f;
                        var p = new CrewStage.Part { e = s.b, spot = here, look = () => ahead, clips = new[] { "Talking" }, minutes = 12, patience = 1, what = "On the floor" };
                        if (CrewStage.Join(p)) { s.boss = p; CrewStage.StandStill(s.b); }
                    }
                    if (Vector3.Distance(s.who.spot, Behind(s.b)) > 2.5f) CrewStage.MoveTo(s.who, CrewStage.Reachable(s.e, Behind(s.b), 1.5f) ?? s.b.transform.position);
                    return;
                }
                if (!s.boss.There) return;
                Vector3 back = s.b.transform.position + (s.e.transform.position - s.b.transform.position).normalized * 0.95f;
                if (d > 2f) { if (s.who.There) CrewStage.MoveTo(s.who, CrewStage.Reachable(s.e, back, 1f) ?? back); return; }
                if (!s.who.There) return;
                s.step = PrankStep.Do; s.at = Time.time + 2.2f;
                Clip(s.e, "Searching Files High", 2.2f);
                return;

            case PrankStep.Do:
                if (Time.time < s.at) return;
                s.caught = Random.value < TroubleRules.CaughtChance(SupervisorService.TraitsOf(s.b.Record));
                if (s.caught) Caught(s); else if (s.kind == Prank.Sign) PutSign(s, now); else Cushion(s);
                s.step = PrankStep.After; s.at = Time.time + 5f;
                return;

            default:
                if (Time.time >= s.at) EndPrank();
                return;
        }
    }

    private static void EndPrank()
    {
        var s = s_prank; s_prank = null;
        if (s == null) return;
        if (s.cushion != null) Object.Destroy(s.cushion);
        CrewStage.Leave(s.who);
        CrewStage.Leave(s.boss, false);
        if (s.boss != null && s.b != null) s.b.GetComponent<AiNavigation>()?.CancelSeekPosition();   // HrService picks the rounds up again
    }

    private static void Caught(PrankScene s)
    {
        string n = First(s.e.Record);
        if (s.boss != null) s.boss.look = () => s.e != null ? s.e.transform.position : s.b.transform.position;
        Say(s.b, Pick(TroubleLines.Caught), 4f); Clip(s.b, "Standing Arguing", 4f);
        SupervisorRules.Change(SupervisorService.Opinion(s.e.Record, s.b.Record), 0f, 6f);
        TroubleRules.AddGrudge(SupervisorService.Opinion(s.e.Record, s.b.Record), -TroubleRules.PrankRelief * 0.5f);
        HrService.Like(s.e.Record, 2f);          // the crew approves
        HrService.File(s.e, Infraction.Slacking, $"Caught behind {s.b.Record.employeeName} with {(s.kind == Prank.Sign ? "a sign and a roll of tape" : "a whoopee cushion")}.", s.b.Record.employeeName);
        SystemsLogWindow.LogWarning($"Supervisor {s.b.Record.employeeName} caught {s.e.Record.employeeName} in the middle of a prank.");
        Say(s.e, Pick(TroubleLines.CaughtOut), 4.5f);
    }

    private static void Worked(PrankScene s, float bossMorale)
    {
        TroubleRules.AddGrudge(SupervisorService.Opinion(s.e.Record, s.b.Record), -TroubleRules.PrankRelief);
        EmployeeFeelings.Add(s.e, Feeling.Fun, 6f);
        HrService.Like(s.e.Record, 2f);
        if (bossMorale != 0f) EmployeeMorale.Change(s.b, bossMorale, "a prank");
    }

    private static void Clip(EmployeeIdentity e, string name, float seconds)
    {
        var c = MoodClipLibrary.Exact(name);
        if (c != null) MoodClipPlayer.For(e).Play(c, seconds);
    }

    /// <summary>Everybody free to laugh laughs; up to <paramref name="speak"/> of them say something.</summary>
    private static int Laugh(EmployeeIdentity at, EmployeeIdentity not, float meters, float fun, string[] lines, int speak)
    {
        int n = 0;
        foreach (var o in SupervisorService.Around(at, meters))
        {
            if (o == not || !HrService.Sees(o, at, meters)) continue;
            EmployeeFeelings.Add(o, Feeling.Fun, fun);
            var body = o.GetComponent<EmployeeBodyLanguage>();
            if (body != null && body.CanReact() && !CrewStage.IsHeld(o)) Clip(o, "Laughing", Random.Range(2.5f, 4f));
            if (n++ < speak) Say(o, string.Format(Pick(lines), First(at.Record)), 4f);
        }
        return n;
    }

    // ── the sign ──────────────────────────────────────────────────────────────────────────────────────────

    private static void PutSign(PrankScene s, long now)
    {
        string text = Pick(TroubleLines.Signs);
        s_signs.Add(new Sign { boss = s.b, go = SignOnBack.Put(s.b, text), until = now + (long)(TroubleRules.SignMinutes * Random.Range(0.6f, 1.2f)), nextLaugh = Time.time + 6f });
        Clip(s.e, "Laughing", 4f);
        Worked(s, 0f);
        string flat = text.Replace('\n', ' ');
        SystemsLogWindow.Log($"Somebody taped a sign on {s.b.Record.employeeName}'s back. It says \"{flat}\".");
        HudAlerts.Raise("sign:" + s.b.Record.employeeGuid, HudAlertLevel.Warning, $"There is a sign on {s.b.Record.employeeName}'s back", $"It says \"{flat}\". Nobody is telling them.", s.b.transform.position, 60f);
    }

    private static void TickSign(Sign s, long now, int i)
    {
        bool gone = s.boss == null || s.go == null || ShiftDutyService.IsOffDuty(s.boss);
        if (!gone && now < s.until)
        {
            if (Time.time < s.nextLaugh) return;
            s.nextLaugh = Time.time + Random.Range(14f, 26f);
            Laugh(s.boss, null, 11f, 0.7f, TroubleLines.SeesSign, 1);
            return;
        }
        if (s.go != null) Object.Destroy(s.go.gameObject);
        s_signs.RemoveAt(i);
        if (s.boss == null || ShiftDutyService.IsHome(s.boss)) return;
        Say(s.boss, Pick(TroubleLines.FindsSign), 5f);
        s.boss.GetComponent<EmployeeBodyLanguage>()?.PlayClip(MoodClipKind.Angry, 4f);
        EmployeeMorale.Change(s.boss, -3f, "wore a sign all day");
        EmployeeFeelings.Add(s.boss, Feeling.Appreciated, -4f);
        SystemsLogWindow.Log($"{s.boss.Record.employeeName} found the sign.");
    }

    // ── the cushion ───────────────────────────────────────────────────────────────────────────────────────

    private static void Cushion(PrankScene s)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        go.name = "WhoopeeCushion";
        Object.Destroy(go.GetComponent<Collider>());
        go.transform.position = s.b.transform.position - s.b.transform.forward * 0.35f + Vector3.up * 0.05f;
        go.transform.localScale = new Vector3(0.34f, 0.09f, 0.34f);
        var r = go.GetComponent<Renderer>(); r.material.color = new Color(0.86f, 0.25f, 0.33f);
        s.cushion = go;
        var src = go.AddComponent<AudioSource>();
        src.clip = Fart(); src.spatialBlend = 0.8f; src.minDistance = 9f; src.maxDistance = 60f; src.pitch = Random.Range(0.85f, 1.15f); src.Play();
        Clip(s.b, "Surprised", 3f); Clip(s.e, "Laughing", 4.5f);
        Say(s.b, Pick(TroubleLines.CushionBoss), 4.5f);
        int n = Laugh(s.b, s.e, 14f, 3f, TroubleLines.CushionLaugh, 1);
        Worked(s, -3f);
        SystemsLogWindow.Log($"Somebody got {s.b.Record.employeeName} with a whoopee cushion" + (n > 0 ? $", in front of {n} {(n == 1 ? "witness" : "witnesses")}." : ". Nobody saw it. Everybody will hear about it."));
    }

    private static AudioClip Fart()
    {
        if (s_fart != null) return s_fart;
        const int rate = 22050; int n = (int)(rate * 1.1f); var data = new float[n]; var rng = new System.Random(11); float phase = 0f, low = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)n;
            float f = Mathf.Lerp(150f, 72f, t) * (1f + 0.18f * Mathf.Sin(t * 61f) + 0.08f * Mathf.Sin(t * 143f));
            phase += f / rate; phase -= Mathf.Floor(phase);
            low += (((float)rng.NextDouble() * 2f - 1f) - low) * 0.25f;
            float flap = Mathf.Pow(1f - phase, 3f) * 2f - 0.5f;          // lips slapping shut, once a cycle
            float env = Mathf.Clamp01(t * 40f) * Mathf.Clamp01((1f - t) * 6f) * (0.75f + 0.25f * Mathf.Sin(t * 37f));
            data[i] = Mathf.Clamp((flap * 0.75f + low * 0.5f * phase) * env * 0.8f, -1f, 1f);
        }
        s_fart = AudioClip.Create("Whoopee", n, 1, rate, false); s_fart.SetData(data, 0);
        return s_fart;
    }

    // ── pulling two people apart ──────────────────────────────────────────────────────────────────────────

    /// <summary>The nearest free supervisor comes over. Null = nobody can.</summary>
    public static CrewStage.Part CallReferee(EmployeeIdentity near, Vector3 at)
    {
        if (!SupervisorService.Active) return null;
        var b = SupervisorTalks.WhoGoes(near, true);
        if (b == null || (b.transform.position - at).magnitude > 60f) return null;
        Vector3 side = b.transform.position - at; side.y = 0f;
        var spot = CrewStage.Reachable(b, at + (side.sqrMagnitude > 0.1f ? side.normalized : Vector3.right) * 1.5f, 1.5f);
        if (spot == null) return null;
        var p = new CrewStage.Part { e = b, spot = spot.Value, look = () => at, minutes = 25, patience = 1, what = "Breaking up a fight" };
        return CrewStage.Join(p) ? p : null;
    }

    public static void RefereeSpeaks(EmployeeIdentity b)
    {
        var l = SupervisorService.TraitsOf(b.Record);
        bool hot = SupervisorRules.Has(l, LeadPair.Temper, false), weak = SupervisorRules.Has(l, LeadPair.Backbone, false);
        Say(b, Pick(hot ? TroubleLines.BreakUpHot : weak ? TroubleLines.BreakUpWeak : TroubleLines.BreakUpCalm), 4.5f);
        Clip(b, hot ? "Yelling" : "Standing Arguing", 5f);
    }

    /// <summary>True = it is over and nobody got hurt. False = they go on, and the supervisor may catch one.</summary>
    public static bool StopsFight(EmployeeIdentity b, EmployeeIdentity one, EmployeeIdentity two, bool fists)
    {
        var l = SupervisorService.TraitsOf(b.Record);
        string n = b.Record.employeeName, a = one.Record.employeeName, c = two.Record.employeeName;
        bool hot = SupervisorRules.Has(l, LeadPair.Temper, false);
        if (Random.value < TroubleRules.StopFightChance(l))
        {
            foreach (var e in new[] { one, two }) SupervisorRules.Change(SupervisorService.Opinion(e.Record, b.Record), hot ? -1f : 3f, hot ? 8f : 2f);
            foreach (var o in SupervisorService.Around(b, 14f)) if (o != one && o != two) SupervisorRules.Change(SupervisorService.Opinion(o.Record, b.Record), 3f, 0f);
            EmployeeCareer.Note(b.Record, $"Broke up a fight between {a} and {c}", 1);
            if (fists)
            {
                HrService.File(one, Infraction.Fighting, $"Fist fight with {c}. {n} pulled them apart.", n);
                HrService.File(two, Infraction.Fighting, $"Fist fight with {a}. {n} pulled them apart.", n);
            }
            SystemsLogWindow.Log($"Supervisor {n} pulled {a} and {c} apart. Nobody got hurt.");
            TraitLife.BrokeUpFight(b.Record);
            return true;
        }
        SystemsLogWindow.LogWarning($"Supervisor {n} tried to stop {a} and {c}. They did not even look up.");
        if (fists && Random.value < TroubleRules.CatchesOneChance)
        {
            Say(b, Pick(TroubleLines.CatchesOne), 4.5f); Clip(b, "Receiving An Uppercut", 3f);
            EmployeeMorale.Change(b, -6f, "caught a punch");
            EmployeeFeelings.Add(b, Feeling.Safe, -12f);
            EmployeeCareer.Note(b.Record, $"Caught a punch between {a} and {c}", 2);
        }
        return false;
    }
}

/// <summary>A sheet of paper taped to somebody's back. Follows the upper body.</summary>
public class SignOnBack : MonoBehaviour
{
    private const float Depth = 0.2f;
    private Transform _who, _chest, _hips;

    public static SignOnBack Put(EmployeeIdentity e, string text)
    {
        var go = new GameObject("SignOnBack");
        var s = go.AddComponent<SignOnBack>();
        s._who = e.transform;
        Animator best = null;
        foreach (var a in e.GetComponentsInChildren<Animator>())
        {
            if (!a.isHuman || !a.isActiveAndEnabled) continue;
            bool drawn = false;
            foreach (var r in a.GetComponentsInChildren<SkinnedMeshRenderer>()) if (r.enabled) { drawn = true; break; }
            if (drawn || best == null) best = a;
        }
        if (best != null)
        {
            s._chest = best.GetBoneTransform(HumanBodyBones.UpperChest) ?? best.GetBoneTransform(HumanBodyBones.Chest) ?? best.GetBoneTransform(HumanBodyBones.Spine);
            s._hips = best.GetBoneTransform(HumanBodyBones.Hips);
        }
        var paper = GameObject.CreatePrimitive(PrimitiveType.Quad);
        Destroy(paper.GetComponent<Collider>());
        paper.transform.SetParent(go.transform, false);
        paper.transform.localScale = new Vector3(0.40f, 0.32f, 1f);
        paper.GetComponent<Renderer>().material.color = new Color(1f, 0.97f, 0.80f);
        var label = new GameObject("Text");
        label.transform.SetParent(go.transform, false);
        label.transform.localPosition = new Vector3(0f, 0f, -0.006f);
        var t = label.AddComponent<TextMeshPro>();
        t.text = text; t.alignment = TextAlignmentOptions.Center; t.fontStyle = FontStyles.Bold;
        t.color = new Color(0.72f, 0.08f, 0.08f);
        t.rectTransform.sizeDelta = new Vector2(0.385f, 0.3f);
        t.enableAutoSizing = true; t.fontSizeMin = 0.1f; t.fontSizeMax = 2.2f;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        s.LateUpdate();
        return s;
    }

    private void LateUpdate()
    {
        if (_who == null) { Destroy(gameObject); return; }
        Vector3 up = Vector3.up, at = _who.position + Vector3.up * 1.3f, forward = _who.forward;
        if (_chest != null && _hips != null)
        {
            at = _chest.position;
            Vector3 body = _chest.position - _hips.position;
            if (body.sqrMagnitude > 0.01f && body.y > 0f) up = body.normalized;
        }
        forward = Vector3.ProjectOnPlane(forward, up).normalized;
        transform.SetPositionAndRotation(at - forward * Depth, Quaternion.LookRotation(forward, up) * Quaternion.Euler(0f, 0f, -5f));
        bool seen = _who.gameObject.activeInHierarchy;
        foreach (Transform c in transform) if (c.gameObject.activeSelf != seen) c.gameObject.SetActive(seen);
    }
}
