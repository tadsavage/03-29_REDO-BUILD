using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Rot turns people's stomachs (2026-12-23): anyone at work close to a rotten pallet, or driving one, goes green in the face, complains, and
/// loses morale bit by bit (<see cref="SpoilageRules"/> has the numbers, with a limit per day). The colour goes again a few seconds after
/// they get away. Drawn with property blocks, so their materials are never touched.
/// </summary>
public class Nausea : MonoBehaviour
{
    private class Sick { public float Until, Owed, NextWords; public bool Green; public readonly List<Renderer> Tinted = new(); }

    private static readonly Dictionary<EmployeeIdentity, Sick> s_sick = new();
    private static readonly Dictionary<string, float> s_lostToday = new();
    private static int s_day = -1;
    private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
    private static readonly Color Green = new(0.50f, 0.85f, 0.30f);
    private static MaterialPropertyBlock s_block;
    private float _last;

    private static readonly string[] Lines =
    {
        "Oh god. What died in here?", "I can TASTE it.", "That's not cheese any more. It never was cheese.", "I'm gonna hurl.", "Is it... moving?",
        "Who ordered all this crap?", "My ex's cooking smelled better.", "I don't get paid enough for this shit.", "It winked at me. The slime winked at me.",
        "Somebody call a priest.", "First in, first out, my ass.", "I skipped lunch. Best decision all week.", "This smells like the break room fridge.", "Breathe through the mouth. No. NO. Worse.",
    };
    private static readonly string[] HaulLines =
    {
        "It's on my boots. It's ON MY BOOTS.", "Goodbye, you stinking bastard.", "I need a shower. And therapy.", "Burn the forks.", "Out you go. Don't write.",
    };

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { s_sick.Clear(); s_lostToday.Clear(); s_day = -1; s_block = null; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        var go = new GameObject("Nausea");
        DontDestroyOnLoad(go);
        go.AddComponent<Nausea>();
    }

    private void Update()
    {
        if (Time.time - _last < 0.5f && Time.time >= _last) return;
        float minutes = GameClock.ToMinutes(Mathf.Clamp(Time.time - _last, 0f, 2f));
        _last = Time.time;
        var smells = SpoilageService.Smells;
        if ((smells.Count == 0 && s_sick.Count == 0) || EmployeeRegistry.Instance == null) return;
        if (s_day != SpoilageService.Today) { s_day = SpoilageService.Today; s_lostToday.Clear(); }

        const float reach = SpoilageRules.SmellMeters * SpoilageRules.SmellMeters;
        if (smells.Count > 0)
            foreach (var e in EmployeeRegistry.Instance.All)
            {
                if (e == null || e.Record == null || e.SystemManaged) continue;
                int n = 0;
                Vector3 p = e.transform.position;
                foreach (var s in smells) { float dx = s.x - p.x, dz = s.z - p.z; if (dx * dx + dz * dz < reach) n++; }
                if (n == 0 || !ShiftDutyService.IsOnProperty(e)) continue;
                if (HrService.OnTheClock(e)) TraitLife.NearRot(e.Record);
                float weak = TraitEffects.Stomach(e.Record);
                if (weak > 0f) Smells(e, Mathf.Min(3, n) * weak, minutes);
            }

        List<EmployeeIdentity> well = null;
        foreach (var kv in s_sick)
            if (kv.Key == null || Time.time > kv.Value.Until) (well ??= new List<EmployeeIdentity>()).Add(kv.Key);
        if (well != null) foreach (var e in well) { Clear(s_sick[e]); s_sick.Remove(e); }
    }

    private static Sick Of(EmployeeIdentity e)
    {
        if (!s_sick.TryGetValue(e, out var s)) s_sick[e] = s = new Sick { NextWords = Time.time + Random.Range(0.5f, 5f) };
        s.Until = Time.time + 6f;
        if (!s.Green) Tint(e, s);
        return s;
    }

    private static void Smells(EmployeeIdentity e, float strength, float minutes)
    {
        var s = Of(e);
        s.Owed += strength * minutes * SpoilageRules.MoralePerMinute;
        if (s.Owed >= 1f) { Lose(e, s.Owed); s.Owed = 0f; }
        if (Time.time < s.NextWords) return;
        s.NextWords = Time.time + Random.Range(20f, 45f);
        WorldSpeechBubbles.Show(e.transform, Lines[Random.Range(0, Lines.Length)], 4f);
    }

    private static void Lose(EmployeeIdentity e, float amount)
    {
        string id = e.Record.employeeGuid;
        s_lostToday.TryGetValue(id, out float lost);
        amount = Mathf.Min(amount, SpoilageRules.MoraleMaxPerDay - lost);
        if (amount <= 0f) return;
        s_lostToday[id] = lost + amount;
        EmployeeMorale.Change(e.Record, -amount, "the smell of rot");
        EmployeeFeelings.Add(e.Record, Feeling.Safe, -amount);
    }

    /// <summary>The driver who threw one out: the worst job in the building.</summary>
    public static void Hauled(EmployeeIdentity e)
    {
        if (e == null || e.Record == null || TraitEffects.Stomach(e.Record) <= 0f) return;
        Of(e).NextWords = Time.time + 20f;
        Lose(e, SpoilageRules.HaulerMorale);
        WorldSpeechBubbles.Show(e.transform, HaulLines[Random.Range(0, HaulLines.Length)], 4f);
    }

    private static void Tint(EmployeeIdentity e, Sick s)
    {
        s_block ??= new MaterialPropertyBlock();
        s.Green = true;
        foreach (var r in e.GetComponentsInChildren<Renderer>())
        {
            if (!(r is SkinnedMeshRenderer) && !(r is MeshRenderer) || !r.enabled || r.name.Contains("Shadow")) continue;
            var mats = r.sharedMaterials;
            bool any = false;
            for (int i = 0; i < mats.Length; i++)
            {
                if (mats[i] == null || !mats[i].HasProperty(BaseColor)) continue;
                Color c = mats[i].GetColor(BaseColor);
                s_block.Clear();
                s_block.SetColor(BaseColor, new Color(c.r * Green.r, c.g * Green.g, c.b * Green.b, c.a));
                r.SetPropertyBlock(s_block, i);
                any = true;
            }
            if (any) s.Tinted.Add(r);
        }
    }

    private static void Clear(Sick s)
    {
        foreach (var r in s.Tinted)
        {
            if (r == null) continue;
            for (int i = 0; i < r.sharedMaterials.Length; i++) r.SetPropertyBlock(null, i);
        }
        s.Tinted.Clear(); s.Green = false;
    }
}
