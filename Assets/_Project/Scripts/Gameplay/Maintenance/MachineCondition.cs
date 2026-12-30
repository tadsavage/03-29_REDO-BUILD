using GameCore.Inventory;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using Random = UnityEngine.Random;

/// <summary>
/// The health of one machine (2026-12-24): damage 0 to 100, what state it is in, smoke and squeaks when it is nearly gone. Added and ticked by
/// <see cref="EquipmentBattery"/>, which also saves it (behind the battery in PlacedObject.customData). Numbers: <see cref="MaintenanceRules"/>.
/// </summary>
public class MachineCondition : MonoBehaviour
{
    private const float StrandedSeconds = 5f;
    private static readonly List<MachineCondition> s_all = new();
    public static IReadOnlyList<MachineCondition> All => s_all;
    public static MachineCondition Of(Component c) => c != null ? c.GetComponentInParent<MachineCondition>() : null;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => s_all.Clear();
    private void OnEnable() { if (!s_all.Contains(this)) s_all.Add(this); }
    private void OnDisable() => s_all.Remove(this);

    public EquipmentBattery Battery { get; private set; }
    public float Damage { get; private set; }
    public MachineState State { get; private set; }
    /// <summary>Everything except working: no new work, nobody but the mechanic gets on.</summary>
    public bool OutOfService => State != MachineState.Working && AccidentService.Active;
    /// <summary>Out of service, and not left standing loaded without a driver: that one may be boarded, or its pallet would never land.</summary>
    public bool Refuses => OutOfService && !_stranded;
    public bool Crawls => OutOfService && State is (MachineState.Finishing or MachineState.Limping) && Damage >= MaintenanceRules.Broken;   // one that only goes in for its PM drives as usual
    /// <summary>Out of service and standing still for good, until a mechanic comes.</summary>
    public bool Stopped => OutOfService && State != MachineState.Finishing;
    /// <summary>Stands dead on the floor, maybe for hours: people and machines have to plan their way round it.</summary>
    public bool InTheWay => OutOfService && State is (MachineState.Broken or MachineState.OutsideOrdered or MachineState.FixedOnSite);
    /// <summary>The parts of the job under way are paid for. Saved at once: a load in the middle of the work must not charge them again.</summary>
    public bool Paid { get => _paid; set { if (_paid != value) _dirty = true; _paid = value; } }
    public long LastPm, OutsideDue;
    public EmployeeIdentity Mechanic;
    public MachineKind Kind => Battery == null ? MachineKind.PalletJack
        : Battery.KindName switch { "REACH TRUCK" => MachineKind.ReachTruck, "DOCK STOCKER" => MachineKind.DockStocker, _ => MachineKind.PalletJack };

    /// <summary>The forks snapped off in a crash. Gone until it is repaired; saved.</summary>
    public bool ForksOff { get; private set; }
    private GameObject _fallen;

    public void SnapForks(GameObject lying)
    {
        ForksOff = true; _dirty = true; _fallen = lying;
        ShowForks();
    }

    private void ShowForks()
    {
        foreach (Transform t in GetComponentsInChildren<Transform>(true))
            if (t.name == "Forks")
                foreach (var r in t.GetComponentsInChildren<Renderer>(true))
                    if (r.GetComponentInParent<PalletMasterLink>() == null) r.forceRenderingOff = ForksOff;
        if (!ForksOff && _fallen != null) Destroy(_fallen);
    }

    private void OnDestroy() { if (_fallen != null) Destroy(_fallen); }

    private bool _stranded, _dirty, _paid;
    private float _strandedFor, _squeakIn;
    private ParticleSystem _smoke, _ash;

    public static MachineCondition Attach(EquipmentBattery b)
    {
        var c = b.GetComponent<MachineCondition>();
        if (c == null) c = b.gameObject.AddComponent<MachineCondition>();
        c.Battery = b;
        if (b.GetComponent<MachineGrime>() == null) b.gameObject.AddComponent<MachineGrime>();
        return c;
    }

    // ── state ─────────────────────────────────────────────────────────────────────────────────────────────

    public void AddDamage(float points) => SetDamage(Damage + points);

    private void SetDamage(float to)
    {
        if (State != MachineState.Working) return;   // on its way to a mechanic already
        float was = Damage;
        Damage = Mathf.Clamp(to, 0f, MaintenanceRules.Broken);
        if (Mathf.FloorToInt(was) != Mathf.FloorToInt(Damage)) _dirty = true;
        if (Damage < MaintenanceRules.Broken) return;
        Paid = false;   // a PM paid for but never done does not pay for a repair
        SetState(MaintenanceRules.OnBroken(InUse, Battery != null && Battery.CarryingPallet));
    }

    /// <summary>A job in hand, or on its way to its parking spot: it gets there first, so it does not die in the middle of an aisle.</summary>
    private bool InUse => Battery != null && (Battery.IsBusy || Battery.OnOwnTrip);

    public void SetState(MachineState s)
    {
        if (State == s) return;
        State = s; _dirty = true; _stranded = false; _strandedFor = 0f;
    }

    /// <summary>As good as new, but maybe still standing in the shop.</summary>
    public void Mend() { Damage = 0f; Paid = false; OutsideDue = 0; LastPm = GameWeek.NowMinute; _dirty = true; if (ForksOff) { ForksOff = false; ShowForks(); } }

    public void Fixed()
    {
        Mend(); Mechanic = null;
        SetState(MachineState.Working);
    }

    /// <summary>Called by the battery every frame, after it knows whether the machine moved.</summary>
    public void Tick(bool moving, float minutes)
    {
        if (!AccidentService.Active) { Smoke(false); return; }
        if (moving && minutes > 0f) SetDamage(MaintenanceRules.Wear(Damage, minutes));
        if (State == MachineState.Finishing)
        {
            bool busy = InUse, loaded = Battery.CarryingPallet;
            if (!busy && !loaded) SetState(MachineState.Broken);
            else if (!busy) { _strandedFor += Time.deltaTime; if (_strandedFor > StrandedSeconds) _stranded = true; }
            else if (!_stranded) _strandedFor = 0f;
        }
        if (InTheWay && Battery.Slot != null && Battery.Slot.IsOccupied && Battery.Slot.CurrentOperator != Mechanic) Battery.StepOffBroken();   // also after a load
        bool worn = Damage >= MaintenanceRules.Red;
        Smoke(Damage >= MaintenanceRules.Amber && State is not (MachineState.InBay or MachineState.FixedOnSite));
        if (!worn || !moving) return;
        _squeakIn -= Time.deltaTime;
        if (_squeakIn > 0f) return;
        _squeakIn = Random.Range(5f, 11f);
        var clip = Resources.Load<AudioClip>("Maintenance/Squeak");
        if (clip != null) AudioSource.PlayClipAtPoint(clip, transform.position, 0.5f);
    }

    public bool TakeDirty() { bool d = _dirty; _dirty = false; return d; }

    public string Words() => !OutOfService
        ? Damage >= MaintenanceRules.Red ? "About to break" : Damage >= MaintenanceRules.Amber ? "Worn" : "Good"
        : State switch
        {
            MachineState.Finishing => "Broken - finishing its job",
            MachineState.Limping => Damage >= MaintenanceRules.Broken ? "Limping to the shop" : "Going in for its PM",
            MachineState.InBay => "In the shop",
            MachineState.FixedOnSite => "Being fixed right here",
            MachineState.OutsideOrdered => "Broken - outside mechanic is coming",
            _ => "Broken - needs a mechanic"
        };

    // ── saving ────────────────────────────────────────────────────────────────────────────────────────────

    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    public string Save() => $";dmg={Damage.ToString("0.0", Inv)};st={(int)State};pm={LastPm};due={OutsideDue};paid={(Paid ? 1 : 0)}{(ForksOff ? ";forks=1" : "")}";

    /// <summary>No text at all = just bought. Text without damage = saved before there was a shop.</summary>
    public void Load(string customData)
    {
        Damage = 0f; State = MachineState.Working; LastPm = GameWeek.NowMinute; OutsideDue = 0; Paid = false; Mechanic = null; _dirty = true;
        if (ForksOff) { ForksOff = false; ShowForks(); }
        if (string.IsNullOrEmpty(customData)) return;
        bool have = false;
        foreach (var seg in customData.Split(';'))
        {
            int eq = seg.IndexOf('=');
            if (eq < 0) continue;
            string v = seg.Substring(eq + 1);
            switch (seg.Substring(0, eq))
            {
                case "dmg": if (float.TryParse(v, NumberStyles.Float, Inv, out float d)) { Damage = Mathf.Clamp(d, 0f, MaintenanceRules.Broken); have = true; } break;
                case "st": if (int.TryParse(v, out int s)) State = MaintenanceRules.AfterLoad((MachineState)s); break;
                case "pm": if (long.TryParse(v, out long pm)) LastPm = pm; break;
                case "due": if (long.TryParse(v, out long due)) OutsideDue = due; break;
                case "paid": Paid = v == "1"; break;
                case "forks": ForksOff = v == "1"; break;
            }
        }
        if (!have) Damage = MaintenanceRules.StartDamage(Random.value);
        if (State == MachineState.Broken && Damage < MaintenanceRules.Broken && !ForksOff) State = MachineState.Working;   // it was only in for a PM
        if (ForksOff) ShowForks();
    }

    // ── smoke and ashes, off the battery ──────────────────────────────────────────────────────────────────

    /// <summary>The lid of the battery, on the machine itself.</summary>
    public static Vector3 BatteryLid(MachineKind k) => k switch
    {
        MachineKind.ReachTruck => new Vector3(0f, 1.35f, -0.3f),
        MachineKind.DockStocker => new Vector3(0f, 1.3f, -0.3f),
        _ => new Vector3(0f, 0.95f, 0.75f)
    };

    private void Smoke(bool on)
    {
        if (!on)
        {
            foreach (var p in new[] { _smoke, _ash }) if (p != null && p.isEmitting) p.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            return;
        }
        if (_smoke == null)
        {
            _smoke = Puffs("MachineSmoke", 90, new Vector2(1.8f, 3.2f), new Vector2(0.45f, 0.8f), new Vector2(0.2f, 0.4f), new Color(0.22f, 0.21f, 0.2f, 0.85f), new Color(0.62f, 0.6f, 0.57f, 0.85f), 1.6f, -0.06f);
            _ash = Puffs("MachineAsh", 60, new Vector2(1.2f, 2.6f), new Vector2(0.4f, 1.0f), new Vector2(0.05f, 0.1f), Color.white, Color.white, 2.5f, 0.02f);
            if (_smoke == null || _ash == null) return;
            var grow = _smoke.sizeOverLifetime; grow.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 2.6f));
            var glow = _ash.colorOverLifetime;   // flakes leave glowing and go out on the way up
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(new Color(1f, 0.45f, 0.1f), 0f), new GradientColorKey(new Color(1f, 0.35f, 0.08f), 0.18f), new GradientColorKey(new Color(0.12f, 0.11f, 0.1f), 0.4f), new GradientColorKey(new Color(0.12f, 0.11f, 0.1f), 1f) },
                      new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
            glow.color = g;
        }
        float rate = MaintenanceRules.SmokeRate(Damage);
        foreach (var (p, r) in new[] { (_smoke, rate), (_ash, rate * 0.9f) })
        {
            var e = p.emission; e.enabled = true; e.rateOverTime = r;
            if (!p.isEmitting) p.Play();
        }
    }

    private static Texture2D s_puff;
    /// <summary>A lumpy puff with a clear edge, lighter on top: soft dark smoke was only a smudge on the picture.</summary>
    private static Texture2D Puff()
    {
        if (s_puff != null) return s_puff;
        const int n = 64;
        s_puff = new Texture2D(n, n, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
        {
            var at = new Vector2(x - 31.5f, y - 31.5f);
            float rim = 0.8f + 0.09f * Mathf.Abs(Mathf.Sin(Mathf.Atan2(at.y, at.x) * 3.5f)), light = Mathf.Lerp(0.72f, 1f, 0.5f + (at.y - at.x * 0.4f) / 50f);
            s_puff.SetPixel(x, y, new Color(light, light, light, Mathf.Clamp01((rim - at.magnitude / 31.5f) * 6f)));
        }
        s_puff.Apply(true);
        return s_puff;
    }

    private ParticleSystem Puffs(string name, int most, Vector2 life, Vector2 speed, Vector2 size, Color dark, Color light, float bright, float gravity)
    {
        var p = DustPuff.Make(name, transform);
        if (p == null) return null;
        p.transform.localPosition = BatteryLid(Kind);
        var main = p.main;
        main.useUnscaledTime = false; main.loop = true; main.maxParticles = most;
        main.startLifetime = new ParticleSystem.MinMaxCurve(life.x, life.y);
        main.startSpeed = new ParticleSystem.MinMaxCurve(speed.x, speed.y);
        main.startSize = new ParticleSystem.MinMaxCurve(size.x, size.y);
        main.startColor = new ParticleSystem.MinMaxGradient(dark, light);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, 2f * Mathf.PI);
        main.gravityModifier = gravity;
        var mat = p.GetComponent<ParticleSystemRenderer>().sharedMaterial;   // its own
        mat.SetTexture("_BaseMap", Puff()); mat.SetColor("_BaseColor", new Color(bright, bright, bright, 1f));
        var shape = p.shape; shape.shapeType = ParticleSystemShapeType.Cone; shape.angle = 14f; shape.radius = 0.22f; shape.rotation = new Vector3(-90f, 0f, 0f);
        var n = p.noise; n.enabled = true; n.strength = 0.3f; n.frequency = 0.7f;
        return p;
    }
}
