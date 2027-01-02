using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>The cold gear one worker has on. It is put over the running avatar (the everyday pieces under it are switched off), so animation, held things
/// and scenes go on undisturbed. Sits on the "ModularAvatar" or "FixedAvatar" object: a rebuilt avatar starts without it and is dressed again half a second later.</summary>
public class ColdWardrobe : MonoBehaviour
{
    public GearClimate Worn { get; private set; }
    public float neededAt;                                  // Time.time when what is worn was last needed
    readonly List<GameObject> _gear = new(), _off = new();
    readonly List<(SkinnedMeshRenderer hair, Mesh mesh)> _hair = new();
    (SkinnedMeshRenderer r, Mesh mesh, Transform[] bones, Transform root, Bounds bounds) _body;   // a staff model's everyday body, as it was

    public IEnumerable<string> Pieces => _gear.Where(g => g != null).Select(g => g.name);

    /// <summary>Which pieces this person wears there: always the same ones for the same seed. Empty when the library has no gear.</summary>
    public static List<IAvatarPart> Choose(AvatarPartLibrary lib, string gender, GearClimate climate, System.Random rng, EmployeeRole? role,
                                           IReadOnlyDictionary<string, string> overrides, string everydayFeet)
    {
        var list = new List<IAvatarPart>();
        IAvatarPart Get(string slot, System.Func<IAvatarPart, bool> only = null)
        {
            var pool = lib.VariantsFor(gender, slot).Where(p => (p.WornIn & climate) != 0 && (role == null || p.AllowsRole(role.Value))).ToList();
            float roll = (float)rng.NextDouble();
            var own = overrides == null ? null : pool.FirstOrDefault(p => overrides.Values.Contains(p.ObjectName));   // the player picked it for this person
            if (own != null) return own;
            if (only != null && pool.Any(only)) pool = pool.Where(only).ToList();
            return ModularAvatarAssembler.ByWeight(pool, roll, role, gender);
        }
        bool Roll(float chance) => rng.NextDouble() < chance;
        void Add(IAvatarPart p) { if (p != null) list.Add(p); }

        bool freezer = climate == GearClimate.Freezer;
        bool guard = role == EmployeeRole.Security;
        var top = Get("torso", p => ColdGearRules.IsGuards(p.Variant) == guard);
        if (top == null) return list;
        list.Add(top);
        string colour = ColdGearRules.Colour(top.Variant);
        bool match = Roll(ColdGearRules.SameColour) || ColdGearRules.IsBibOver(top.Variant);
        Add(Get("legs", guard ? p => ColdGearRules.Colour(p.Variant) == "Navy" : freezer && match ? p => ColdGearRules.Colour(p.Variant) == colour : null));

        bool boots = Roll(ColdGearRules.CoolerBoots), gloves = Roll(ColdGearRules.CoolerGloves), cap = Roll(ColdGearRules.CoolerHat), scarf = Roll(ColdGearRules.FreezerScarf);
        var feet = Get("feet"); var hands = Get("hands"); var hat = Get("hat"); var neck = Get("neck");
        if (freezer || boots || ColdGearRules.NeedsShoes(everydayFeet)) Add(feet);
        Add(freezer || gloves ? hands : lib.VariantsFor(gender, "hands").FirstOrDefault(ModularAvatarAssembler.IsBodyDefault));
        if (freezer || cap) Add(hat);
        if (freezer && scarf && !ColdGearRules.IsMask(hat?.Variant)) Add(neck);
        return list;
    }

    /// <summary>A one-piece staff model: the everyday body makes way for the same gear, together with this model's own head and hands,
    /// cut off beforehand in Blender (Art/ColdGear/source/staff.py). False = this model has no such pieces.</summary>
    public bool WearStaff(GearClimate climate, AvatarPartLibrary lib, EmployeeRecord rec, GameObject model)
    {
        TakeOff();
        Worn = climate; neededAt = Time.time;
        if (climate == GearClimate.None || rec == null) return true;
        var everyday = GetComponentsInChildren<SkinnedMeshRenderer>(true).FirstOrDefault(r => ColdGearRules.StaffKey(r.name) != null);
        if (everyday == null || model == null) return false;
        bool female = everyday.name.StartsWith("woman_");
        string gender = female ? "female" : "male", key = ColdGearRules.StaffKey(everyday.name), G = female ? "Female" : "Male";
        var own = Resources.Load<GameObject>($"ColdGear/{G}_Staff");
        if (own == null) return false;

        var rng = new System.Random(ModularAvatarAssembler.StableSeed(rec.employeeGuid + climate));
        var parts = Choose(lib, gender, climate, rng, rec.role, rec.AvatarOverridesDict(), null);
        parts.RemoveAll(p => ModularAvatarAssembler.IsBodyDefault(p) || (p.Slot == "hat" && ColdGearRules.KeepsOwnHat(key, climate)));
        if (!parts.Any(p => p.Slot == "torso") || !parts.Any(p => p.Slot == "legs")) return false;
        var bones = new Dictionary<string, Transform>();
        foreach (var t in GetComponentsInChildren<Transform>(true)) bones.TryAdd(t.name, t);

        void On(SkinnedMeshRenderer r)
        {
            if (r == null) return;
            EmployeeSpawner.UseFixedBounds(r);
            r.sharedMaterials = everyday.sharedMaterials;     // the same palette picture, and whatever the model itself has
            r.gameObject.layer = everyday.gameObject.layer; r.shadowCastingMode = everyday.shadowCastingMode; r.receiveShadows = everyday.receiveShadows; r.renderingLayerMask = everyday.renderingLayerMask;
            _gear.Add(r.gameObject);
        }
        SkinnedMeshRenderer Cut(string piece) => ModularAvatarAssembler.PutOnOwn(own, $"{G}_Staff{key}_{piece}", gender, model, transform, bones);

        // The everyday body stays on and draws the head: the Animator only knows the renderers it started with. With that one off it takes the person for
        // off screen and leaves them standing in a T-pose.
        var hat = parts.FirstOrDefault(p => p.Slot == "hat")?.Variant;
        var head = Cut(ColdGearRules.IsMask(hat) ? "Face" : hat != null ? "HeadKnit" : "Head");
        if (head == null) return false;
        _body = (everyday, everyday.sharedMesh, everyday.bones, everyday.rootBone, everyday.localBounds);
        everyday.sharedMesh = head.sharedMesh; everyday.bones = head.bones; everyday.rootBone = head.rootBone;
        EmployeeSpawner.UseFixedBounds(everyday);
        Destroy(head.gameObject);

        foreach (var p in parts) On(ModularAvatarAssembler.PutOn(lib, gender, p, transform, bones, model));
        if (ColdGearRules.KeepsOwnHat(key, climate)) On(Cut("Hat"));
        if (!parts.Any(p => p.Slot == "hands")) On(Cut("Hands"));
        return true;
    }

    public void Wear(GearClimate climate, AvatarPartLibrary lib, EmployeeRecord rec)
    {
        TakeOff();
        Worn = climate; neededAt = Time.time;
        if (climate == GearClimate.None || rec == null) return;
        string gender = rec.gender == EmployeeGender.Female ? "female" : "male";
        var worn = new List<(string slot, Renderer r)>();
        foreach (var r in GetComponentsInChildren<Renderer>(true))
            if (ModularAvatarAssembler.SlotOf(r.name) is { } slot) worn.Add((slot, r));
        string feet = worn.FirstOrDefault(w => w.slot == "feet").r?.name;
        var rng = new System.Random(ModularAvatarAssembler.StableSeed(rec.employeeGuid + climate));
        Wear(Choose(lib, gender, climate, rng, rec.role, rec.AvatarOverridesDict(), feet), lib, gender, worn);
    }

    void Wear(List<IAvatarPart> parts, AvatarPartLibrary lib, string gender, List<(string slot, Renderer r)> worn)
    {
        if (parts.Count == 0) return;
        var bones = new Dictionary<string, Transform>();
        foreach (var t in GetComponentsInChildren<Transform>(true)) bones.TryAdd(t.name, t);
        var like = worn.FirstOrDefault(w => w.slot == "head").r;
        var off = new HashSet<string> { "torso", "body", "arms", "vest", "waist", "neck" };
        bool mask = false, knit = false;
        foreach (var p in parts)
        {
            var smr = ModularAvatarAssembler.PutOn(lib, gender, p, transform, bones);
            if (smr == null) continue;
            EmployeeSpawner.UseFixedBounds(smr);
            if (like != null) { smr.gameObject.layer = like.gameObject.layer; smr.shadowCastingMode = like.shadowCastingMode; smr.receiveShadows = like.receiveShadows; smr.renderingLayerMask = like.renderingLayerMask; }
            _gear.Add(smr.gameObject);
            off.Add(p.Slot);
            mask |= ColdGearRules.IsMask(p.Variant); knit |= ColdGearRules.IsKnitCap(p.Variant);
        }
        if (mask) off.UnionWith(new[] { "hair", "facialhair", "glasses", "face" });
        TuckTrousers(worn, off);
        foreach (var (slot, r) in worn)
        {
            if (off.Contains(slot)) { if (r.gameObject.activeSelf) { r.gameObject.SetActive(false); _off.Add(r.gameObject); } }
            else if (knit && slot == "hair" && r is SkinnedMeshRenderer hair && hair.sharedMesh != null)
            {
                _hair.Add((hair, hair.sharedMesh));
                hair.sharedMesh = ModularAvatarAssembler.HairUnderKnit(hair.sharedMesh);
            }
        }
    }

    /// <summary>The trousers now showing go inside the footwear now showing (either may be gear).</summary>
    void TuckTrousers(List<(string slot, Renderer r)> worn, HashSet<string> off)
    {
        var shown = _gear.Select(g => g.GetComponent<SkinnedMeshRenderer>())
            .Concat(worn.Where(w => !off.Contains(w.slot) && w.r.gameObject.activeSelf).Select(w => w.r as SkinnedMeshRenderer))
            .Where(r => r != null && r.sharedMesh != null).ToList();
        var feet = shown.FirstOrDefault(r => ModularAvatarAssembler.SlotOf(r.name) == "feet" && !r.name.Contains("Stockings"));
        if (feet == null) return;
        foreach (var legs in shown.Where(r => ModularAvatarAssembler.SlotOf(r.name) == "legs"))
        {
            var mesh = ModularAvatarAssembler.LegsInFootwear(legs.sharedMesh, feet.sharedMesh);
            if (mesh == legs.sharedMesh) continue;
            _hair.Add((legs, legs.sharedMesh));   // put back in TakeOff, like the hair under a cap
            legs.sharedMesh = mesh;
        }
    }

    void TakeOff()
    {
        foreach (var g in _gear) if (g != null) Destroy(g);
        foreach (var g in _off) if (g != null) g.SetActive(true);
        foreach (var (hair, mesh) in _hair) if (hair != null) hair.sharedMesh = mesh;
        if (_body.r != null) { _body.r.sharedMesh = _body.mesh; _body.r.bones = _body.bones; _body.r.rootBone = _body.root; _body.r.localBounds = _body.bounds; }
        _gear.Clear(); _off.Clear(); _hair.Clear(); _body = default;
    }
}

/// <summary>Twice a second: is somebody in a cooled room, and do they have the right clothes on? Off in HAL blocks.</summary>
public class ColdWardrobeService : MonoBehaviour
{
    static ColdWardrobeService s_instance;
    float _tick; EmployeeSpawner _spawner;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void ResetStatics() => s_instance = null;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (s_instance != null) return;
        var go = new GameObject("ColdWardrobe"); DontDestroyOnLoad(go);
        s_instance = go.AddComponent<ColdWardrobeService>();
    }

    /// <summary>What the room this person stands in asks for.</summary>
    public static GearClimate Needed(Vector3 at, GearClimate worn) =>
        CoolingService.Active && at.y < 4f && CoolingService.RoomAt(at) is { } room ? ColdGearRules.For(room.temp, worn) : GearClimate.None;

    void Update()
    {
        if ((_tick -= Time.unscaledDeltaTime) > 0f) return;
        _tick = 0.5f;
        var registry = EmployeeRegistry.Instance;
        if (registry == null) return;
        foreach (var e in registry.All.ToList()) if (e != null && e.Record != null) Check(e);
    }

    void Check(EmployeeIdentity e)
    {
        var avatar = e.transform.Find("ModularAvatar");
        bool staff = avatar == null;                        // a one-piece model (guards, office, cleaners ...)
        if (staff) avatar = e.transform.Find("FixedAvatar");
        if (avatar == null) return;
        avatar.TryGetComponent<ColdWardrobe>(out var w);
        var worn = w != null ? w.Worn : GearClimate.None;
        var needed = Needed(e.transform.position, worn);
        if (needed == worn) { if (w != null) w.neededAt = Time.time; return; }
        if (w != null && ColdGearRules.Next(worn, needed, GameClock.ToMinutes(Time.time - w.neededAt)) == worn) return;
        if (Hidden(avatar)) return;                         // at home or in a car: whoever hid them switches the same pieces on again
        var lib = ModularAvatarAssembler.LoadLibrary();
        if (lib == null) return;
        if (w == null) w = avatar.gameObject.AddComponent<ColdWardrobe>();
        if (!staff) w.Wear(needed, lib, e.Record);
        else
        {
            if (_spawner == null) _spawner = FindAnyObjectByType<EmployeeSpawner>();
            if (_spawner == null) return;
            w.WearStaff(needed, lib, e.Record, _spawner.FixedModelFor(e.Record));
        }
        if (EmployeeHighlighter.HasInstance) EmployeeHighlighter.Instance.LookChanged(e);
    }

    static bool Hidden(Transform avatar)
    {
        foreach (var r in avatar.GetComponentsInChildren<SkinnedMeshRenderer>()) if (r.enabled) return false;
        return true;
    }
}
