using System.Collections.Generic;
using GameCore.Actors;
using GameCore.Economy;
using GameCore.Labor;
using GameCore.Services;
using UnityEngine;
using UnityEngine.AI;
using Doing = TugDogRules.Doing;

/// <summary>
/// Furgy guards Uncle Tug's warehouse (2026-12-27): trots round the yard, sniffs, sits, sleeps by the guard shack, barks at trucks and strangers, runs to
/// the boss when the player jumps in. No collider, no agent, no obstacle: nobody ever has to walk round or stop for a dog, and nothing can hit one.
/// Loose parts moved by code. Model: Art/Tools/furgy.py, sounds: Art/Tools/furgy_bark.py. Not saved: after a load Furgy starts at the shack.
/// </summary>
public class TugDog : MonoBehaviour
{
    private const float Scale = 0.85f;
    public Doing Now { get; private set; }
    public Vector3 Goal { get; private set; }

    private Transform _body, _head, _jaw, _tail, _earL, _earR;
    private readonly Transform[] _legs = new Transform[4];
    private Vector3 _bodyRest;
    private AudioSource _audio;
    private AudioClip[] _barks; private AudioClip _yip;

    private readonly List<Vector3> _way = new();
    private readonly Dictionary<Transform, Vector3> _seen = new();
    private float _speed, _step, _until, _lastBark = -99, _lastGreet = -999, _look, _lie, _sit, _bark, _nextWoof, _wag;
    private Vector3 _facing = Vector3.back;
    private bool _bossWasHere, _homeward;
    private float _dodged = -99;

    public static GameObject Create()
    {
        var model = Resources.Load<GameObject>("Campaign/Look/Furgy");
        if (model == null) { Debug.LogWarning("[TugDog] Resources/Campaign/Look/Furgy is missing: run Art/Tools/furgy.py in Blender."); return null; }
        var go = new GameObject("Furgy") { layer = 2 };
        CoolingUnit.NotFloor(go);
        var m = Instantiate(model, go.transform);
        m.transform.localPosition = Vector3.zero;
        foreach (var t in m.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = 2;
        var mat = Resources.Load<Material>("Campaign/Look/Furgy");
        foreach (var r in m.GetComponentsInChildren<MeshRenderer>()) r.sharedMaterial = mat;
        go.transform.localScale = Vector3.one * Scale;
        var dog = go.AddComponent<TugDog>();
        dog.Find(m.transform);
        go.transform.position = dog.Ground(Home, out var at) ? at : Home;
        return go;
    }

    public static Vector3 Home => At(TugWarehousePlan.DogBed);
    private static Vector3 At(Vector2 c) => new(TugLook.X(c.x), 0.05f, TugLook.X(c.y));

    private void Find(Transform root)
    {
        Transform Part(string n) { foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name == n) return t; return null; }
        _body = Part("Body");
        if (_body == null) { _body = root; root.localPosition = new Vector3(0, 0.272f, 0); }   // a model with one root loses that root's name
        _bodyRest = _body.localPosition;
        _head = Part("Head"); _jaw = Part("Jaw"); _tail = Part("Tail"); _earL = Part("EarL"); _earR = Part("EarR");
        if (_head != null) foreach (var p in new[] { _jaw, _earL, _earR }) if (p != null) p.SetParent(_head, true);   // the model has them on the body
        _legs[0] = Part("LegFL"); _legs[1] = Part("LegFR"); _legs[2] = Part("LegBL"); _legs[3] = Part("LegBR");
        _audio = gameObject.AddComponent<AudioSource>();
        _audio.spatialBlend = 1; _audio.minDistance = 7; _audio.maxDistance = 55; _audio.rolloffMode = AudioRolloffMode.Linear; _audio.playOnAwake = false;
        _barks = new[] { Resources.Load<AudioClip>("Campaign/Look/Bark1"), Resources.Load<AudioClip>("Campaign/Look/Bark2"), Resources.Load<AudioClip>("Campaign/Look/Bark3") };
        _yip = Resources.Load<AudioClip>("Campaign/Look/Yip");
        Do(Doing.Sit);
    }

    // ── deciding ─────────────────────────────────────────────────────────────────────────────────────────

    /// <summary>For tests in Play too.</summary>
    public void Do(Doing d)
    {
        Now = d; _until = Time.time + TugDogRules.Lasts(d, Random.value); _way.Clear();
        if (d == Doing.Walk && !GoTo(At(TugWarehousePlan.DogSpots[Random.Range(0, TugWarehousePlan.DogSpots.Length)]))) Now = Doing.Sniff;
        if (d == Doing.Nap) { _homeward = Flat(Home - transform.position) > 1.5f && GoTo(Home); }
        if (d == Doing.Bark) { _lastBark = Time.unscaledTime; _nextWoof = Time.time; }
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f || _body == null) return;
        Watch();
        Boss();
        if (_way.Count > 0) Walk(dt);
        else
        {
            _speed = Mathf.MoveTowards(_speed, 0, 6 * dt);
            if (_homeward) { _homeward = false; _until = Time.time + TugDogRules.Lasts(Doing.Nap, Random.value); }
            if (Now is Doing.Walk or Doing.Dodge || Time.time >= _until) Decide();
        }
        if (Now == Doing.Bark && Time.time >= _nextWoof) Woof();
        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(_facing), 1 - Mathf.Exp(-7 * dt));
        Pose(dt);
    }

    private void Decide()
    {
        int hour = ServiceLocator.TryGet<SimulationTimeService>(out var time) ? time.Hour : 12;
        Do(Now is Doing.Walk or Doing.Dodge or Doing.Greet ? TugDogRules.Next(hour, Random.value) : hour is >= 21 or < 6 ? Doing.Nap : Doing.Walk);
    }

    // Trucks, vans and cars: out of the way first, then an opinion about it. The crew's own cars are friends, at night too.
    private void Watch()
    {
        if (Time.time < _look) return;
        float gone = Mathf.Max(0.2f, Time.time - _look + 0.2f); _look = Time.time + 0.2f;
        foreach (var t in TrailerLoadController.TrucksThisFrame()) if (t != null && See(t.transform, gone, 9.5f, 3f, true)) return;
        foreach (var c in EmployeeCar.All) if (c != null && See(c.transform, gone, 2.4f, 2.4f, c.GetComponent<AmbulanceVehicle>() != null || c.GetComponent<VendingVan>() != null)) return;
    }

    private bool See(Transform t, float seconds, float back, float front, bool stranger)
    {
        bool known = _seen.TryGetValue(t, out var was); _seen[t] = t.position;
        if (_seen.Count > 40) _seen.Clear();
        Vector3 v = known ? (t.position - was) / seconds : Vector3.zero; v.y = 0; bool moving = v.magnitude > 0.4f;
        Vector3 to = transform.position - t.position; to.y = 0;
        Vector3 f = t.forward; f.y = 0; f.Normalize();
        float distance = TugDogRules.Off(to, f, back, front, v).magnitude;
        if (TugDogRules.MustDodge(distance, moving) && (Now != Doing.Dodge || distance < 2.5f && Time.time - _dodged > 0.6f))   // it may have turned meanwhile
        {
            Vector3 aside = TugDogRules.Aside(to, f), road = transform.position - aside * Vector3.Dot(to, aside);
            bool stay = TugDogRules.StayPut(to, f, back, front);
            foreach (float far in new[] { TugDogRules.DodgeRange + 2, TugDogRules.DodgeRange - 1, 3.2f, -TugDogRules.DodgeRange - 2 })
                if ((far > 0 || !stay) && GoTo(road + aside * far, true)) { Now = Doing.Dodge; _dodged = Time.time; return true; }
            if (stay) { Do(Doing.Sit); return true; }   // between it and a wall: sit tight until it has gone by
        }
        if (stranger && Now is not (Doing.Dodge or Doing.Greet or Doing.Bark) && TugDogRules.MayBark(Time.unscaledTime, _lastBark, distance, moving))
        { Do(Doing.Bark); _facing = -to.normalized; return true; }
        return false;
    }

    private void Boss()
    {
        bool here = JumpInPlayer.IsActive;
        if (!here) { _bossWasHere = false; return; }
        Vector3 boss = JumpInPlayer.Feet; float d = Flat(boss - transform.position);
        if (!_bossWasHere) { _bossWasHere = true; _lastGreet = Mathf.Min(_lastGreet, Time.unscaledTime - TugDogRules.GreetAgain); }
        if (Now == Doing.Greet)
        {
            Vector3 to = boss - transform.position; to.y = 0; if (_way.Count == 0 && to.sqrMagnitude > 0.05f) _facing = to.normalized;
            if (_way.Count > 0 && Flat(boss - Goal) > 2f) Near(boss);      // the boss walks on
            if (_way.Count > 0) _until = Time.time + TugDogRules.Lasts(Doing.Greet, 0);
        }
        else if (Now != Doing.Dodge && Mathf.Abs(boss.y - transform.position.y) < 1.6f && TugDogRules.MayGreet(Time.unscaledTime, _lastGreet, d) && Near(boss))
        {
            Now = Doing.Greet; _lastGreet = Time.unscaledTime; _until = Time.time + TugDogRules.Lasts(Doing.Greet, 0);
            if (_yip != null) _audio.PlayOneShot(_yip, AudioManager.GameVolumeLevel);
        }
    }

    private bool Near(Vector3 boss) { Vector3 from = transform.position - boss; from.y = 0; return GoTo(boss + (from.sqrMagnitude > 0.01f ? from.normalized : Vector3.forward) * 1.3f); }

    // ── getting about ────────────────────────────────────────────────────────────────────────────────────

    private static int s_human = -1;
    private static NavMeshQueryFilter Feet
    {
        get
        {
            if (s_human == -1) for (int i = 0; i < NavMesh.GetSettingsCount(); i++) { int id = NavMesh.GetSettingsByIndex(i).agentTypeID; if (NavMesh.GetSettingsNameFromID(id) == "Human") s_human = id; }
            return new NavMeshQueryFilter { agentTypeID = s_human, areaMask = NavMesh.AllAreas };
        }
    }

    private bool Ground(Vector3 at, out Vector3 on) { bool ok = NavMesh.SamplePosition(at, out var hit, 2.5f, Feet) && Mathf.Abs(hit.position.y - at.y) < 1.4f; on = ok ? hit.position : at; return ok; }

    /// <summary><paramref name="straight"/>: only if the way is not a detour (round the building, in front of the truck).</summary>
    private bool GoTo(Vector3 to, bool straight = false)
    {
        var path = new NavMeshPath();
        if (!Ground(transform.position, out var from) || !Ground(to, out var end) || !NavMesh.CalculatePath(from, end, Feet, path) || path.status != NavMeshPathStatus.PathComplete || path.corners.Length < 2) return false;
        if (straight)
        {
            if (Flat(end - to) > 1f) return false;
            float way = 0; for (int i = 1; i < path.corners.Length; i++) way += Vector3.Distance(path.corners[i - 1], path.corners[i]);
            if (way > Vector3.Distance(from, end) * 1.3f + 0.5f) return false;
        }
        _way.Clear(); _way.AddRange(path.corners); _way.RemoveAt(0); Goal = end;
        return true;
    }

    private void Walk(float dt)
    {
        float want = Now is Doing.Greet or Doing.Dodge ? TugDogRules.Run : TugDogRules.Trot;
        _speed = Mathf.MoveTowards(_speed, want, 8 * dt);
        float left = _speed * dt; _step += left;
        while (left > 0 && _way.Count > 0)
        {
            Vector3 to = _way[0] - transform.position; float d = to.magnitude;
            Vector3 flat = new(to.x, 0, to.z); if (flat.sqrMagnitude > 0.0004f) _facing = flat.normalized;
            if (d <= left) { transform.position = _way[0]; _way.RemoveAt(0); left -= d; } else { transform.position += to * (left / d); left = 0; }
        }
    }

    private static float Flat(Vector3 v) => new Vector2(v.x, v.z).magnitude;

    // ── looks and noise ──────────────────────────────────────────────────────────────────────────────────

    private void Woof()
    {
        _nextWoof = Time.time + Random.Range(0.45f, 0.75f); _bark = 1;
        var clip = _barks[Random.Range(0, _barks.Length)];
        _audio.pitch = Random.Range(0.95f, 1.08f);
        if (clip != null) _audio.PlayOneShot(clip, AudioManager.GameVolumeLevel);
    }

    private void Pose(float dt)
    {
        bool still = _way.Count == 0;
        _lie = Mathf.MoveTowards(_lie, still && Now == Doing.Nap ? 1 : 0, dt * 1.6f);
        _sit = Mathf.MoveTowards(_sit, still && Now == Doing.Sit ? 1 : 0, dt * 2.2f);
        _bark = Mathf.MoveTowards(_bark, 0, dt * 4.5f);
        float lie = Mathf.SmoothStep(0, 1, _lie), sit = Mathf.SmoothStep(0, 1, _sit), go = Mathf.Clamp01(_speed / TugDogRules.Trot), t = Time.time;
        bool glad = Now == Doing.Greet;
        float swing = Mathf.Sin(_step * 11f) * Mathf.Lerp(0, _speed > 2.5f ? 42 : 30, go);
        float breath = Mathf.Sin(t * Mathf.Lerp(4, 1.7f, lie)) * Mathf.Lerp(0.004f, 0.009f, lie);
        float hop = Mathf.Abs(Mathf.Sin(_step * 11f)) * 0.022f * go + (glad && still ? Mathf.Abs(Mathf.Sin(t * 9)) * 0.07f : 0) + _bark * 0.035f;

        _body.localPosition = _bodyRest + new Vector3(0, hop + breath - 0.155f * lie - 0.075f * sit, 0);
        _body.localRotation = Quaternion.Euler(-30 * sit - 7 * _bark, glad && still ? Mathf.Sin(t * 14) * 9 : Mathf.Sin(_step * 5.5f) * 3 * go, 0);
        void Leg(int i, float s, float lying, float sitting) { if (_legs[i] != null) _legs[i].localRotation = Quaternion.Euler(s * (1 - lie) * (1 - sit) + lying * lie + sitting * sit, 0, 0); }
        Leg(0, swing, -82, 30); Leg(1, -swing, -82, 30); Leg(2, -swing, 84, -52); Leg(3, swing, 84, -52);   // asleep like a rug, hind legs out behind

        bool sniff = still && Now == Doing.Sniff;
        float nose = sniff ? 42 + Mathf.Sin(t * 7) * 5 : 0;
        if (_head != null) _head.localRotation = Quaternion.Slerp(_head.localRotation, Quaternion.Euler(nose + 20 * lie + 26 * sit - 22 * _bark + Mathf.Sin(_step * 11f) * 2 * go, sniff ? Mathf.Sin(t * 1.9f) * 24 : Now == Doing.Sit ? Mathf.Sin(t * 0.6f) * 32 : 0, glad ? Mathf.Sin(t * 5) * 9 : 0), 1 - Mathf.Exp(-14 * dt));
        bool pant = glad || Now == Doing.Sit || _speed > 2.5f;
        if (_jaw != null) _jaw.localRotation = Quaternion.Euler(_bark * 26 + (pant ? 9 + Mathf.Sin(t * 15) * 3 : 0), 0, 0);
        _wag += dt * (glad ? 24 : Now is Doing.Nap ? 0 : Now == Doing.Bark ? 5 : 11);
        if (_tail != null) _tail.localRotation = Quaternion.Euler(lie * 35, Mathf.Sin(_wag) * (glad ? 48 : 22) * (1 - lie), 0);
        float ear = lie * 38 + Mathf.Clamp01(_speed / TugDogRules.Run) * 30 - _bark * 14 + Mathf.Sin(_step * 11f) * 5 * go;
        if (_earL != null) _earL.localRotation = Quaternion.Euler(-ear, 0, 0);
        if (_earR != null) _earR.localRotation = Quaternion.Euler(-ear, 0, 0);
    }
}
