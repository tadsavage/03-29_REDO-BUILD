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

    private bool _stranded, _dirty, _paid;
    private float _strandedFor, _squeakIn;
    private ParticleSystem _smoke;

    public static MachineCondition Attach(EquipmentBattery b)
    {
        var c = b.GetComponent<MachineCondition>();
        if (c == null) c = b.gameObject.AddComponent<MachineCondition>();
        c.Battery = b;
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
    public void Mend() { Damage = 0f; Paid = false; OutsideDue = 0; LastPm = GameWeek.NowMinute; _dirty = true; }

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
        Smoke(worn && State is not (MachineState.InBay or MachineState.FixedOnSite));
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

    public string Save() => $";dmg={Damage.ToString("0.0", Inv)};st={(int)State};pm={LastPm};due={OutsideDue};paid={(Paid ? 1 : 0)}";

    /// <summary>No text at all = just bought. Text without damage = saved before there was a shop.</summary>
    public void Load(string customData)
    {
        Damage = 0f; State = MachineState.Working; LastPm = GameWeek.NowMinute; OutsideDue = 0; Paid = false; Mechanic = null; _dirty = true;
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
            }
        }
        if (!have) Damage = MaintenanceRules.StartDamage(Random.value);
        if (State == MachineState.Broken && Damage < MaintenanceRules.Broken) State = MachineState.Working;   // it was only in for a PM
    }

    // ── smoke ─────────────────────────────────────────────────────────────────────────────────────────────

    private void Smoke(bool on)
    {
        if (!on) { if (_smoke != null && _smoke.isEmitting) _smoke.Stop(true, ParticleSystemStopBehavior.StopEmitting); return; }
        if (_smoke == null)
        {
            _smoke = DustPuff.Make("MachineSmoke", transform);
            if (_smoke == null) return;
            _smoke.transform.localPosition = new Vector3(0f, 1.4f, 0f);
            var main = _smoke.main;
            main.useUnscaledTime = false; main.loop = true; main.maxParticles = 60;
            main.startLifetime = new ParticleSystem.MinMaxCurve(2f, 3.6f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.15f, 0.4f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.7f, 1.3f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.75f, 0.74f, 0.72f, 1f), new Color(0.95f, 0.94f, 0.92f, 1f));   // dark smoke was lost against the black masts
            main.gravityModifier = -0.06f;
            var shape = _smoke.shape; shape.shapeType = ParticleSystemShapeType.Box; shape.scale = new Vector3(1f, 0.2f, 1f); shape.rotation = Vector3.zero;
            _smoke.GetComponent<ParticleSystemRenderer>().sharedMaterial.SetColor("_BaseColor", new Color(1.6f, 1.6f, 1.6f, 1f));   // its own material
            var n = _smoke.noise; n.enabled = true; n.strength = 0.25f; n.frequency = 0.6f;
        }
        var e = _smoke.emission; e.enabled = true; e.rateOverTime = Damage >= MaintenanceRules.Broken ? 16f : 6f;
        if (!_smoke.isEmitting) _smoke.Play();
    }
}
