using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Cars that drive the neighborhood's street grid for a bit of life. Pure scenery:
/// no colliders, no NavMesh, nothing in the sim knows about them. Cars keep right, face along the
/// road (nose = the car model's +Z, so they always point down the road), slow down as they come to a
/// junction, then turn or carry straight on. Only one car crosses a junction at a time (the others wait
/// at the line), and they slow for the car ahead. They run on unscaled time so the game speed buttons
/// do not make them race or freeze. Every car (driving or parked) gets its own body colour.
/// The road lines are written by NeighborhoodBuilder (Tools > Neighborhood > Build Neighborhood).
/// </summary>
public class NeighborhoodTraffic : MonoBehaviour
{
    [Tooltip("x = 1 for a road along world X, 0 for one along Z; y = its centre (z or x); z..w = from..to along it.")]
    [SerializeField] private Vector4[] roadLines = new Vector4[0];
    [SerializeField] private Transform[] cars = new Transform[0];
    [Tooltip("Used to add cars up to Car Count. Same prefab the builder uses for the first cars.")]
    [SerializeField] private GameObject carPrefab;
    [Tooltip("A white-bodied car material (Vehicle_White_01). Each car gets its own copy tinted a different colour.")]
    [SerializeField] private Material bodyMaterial;
    [SerializeField] private int carCount = 22;
    [Tooltip("Cars only use junctions within this distance of the warehouse, so they stay near the player.")]
    [SerializeField] private float keepWithin = 230f;
    [SerializeField] private float laneOffset = 1.6f;
    [SerializeField] private float cruiseSpeed = 10f;
    [Tooltip("Speed through a junction (turning); a car on the way in slows down to about this.")]
    [SerializeField] private float turnSpeed = 4.5f;
    [Tooltip("Start slowing for a junction this far before it.")]
    [SerializeField] private float slowDistance = 24f;
    [SerializeField] private float turnRadius = 7f;
    [SerializeField] private float followGap = 9f;
    [SerializeField] private float roadY = 0.02f;
    [Tooltip("Extra yaw if the car model's nose is not its +Z axis.")]
    [SerializeField] private float modelYawOffset = 0f;

    public void Configure(Vector4[] lines, Transform[] carList)
    {
        roadLines = lines;
        cars = carList;
    }

    static readonly Color[] Palette =
    {
        new Color(0.80f, 0.10f, 0.10f), new Color(0.12f, 0.30f, 0.75f), new Color(0.95f, 0.78f, 0.10f),
        new Color(0.10f, 0.55f, 0.25f), new Color(0.95f, 0.45f, 0.08f), new Color(0.50f, 0.15f, 0.65f),
        new Color(0.10f, 0.65f, 0.75f), new Color(0.92f, 0.92f, 0.92f), new Color(0.55f, 0.57f, 0.60f),
        new Color(0.12f, 0.12f, 0.14f), new Color(0.85f, 0.35f, 0.55f), new Color(0.45f, 0.30f, 0.18f),
        new Color(0.55f, 0.75f, 0.20f), new Color(0.05f, 0.18f, 0.40f), new Color(0.70f, 0.05f, 0.30f),
        new Color(0.98f, 0.60f, 0.55f), new Color(0.35f, 0.85f, 0.65f), new Color(0.40f, 0.55f, 0.95f),
        new Color(0.78f, 0.62f, 0.30f), new Color(0.30f, 0.10f, 0.12f), new Color(0.70f, 0.85f, 0.95f),
        new Color(0.95f, 0.90f, 0.45f), new Color(0.20f, 0.40f, 0.30f), new Color(0.65f, 0.40f, 0.85f),
    };

    // ── Road graph ───────────────────────────────────────────────────────────
    private readonly List<Vector3> _nodes = new List<Vector3>();
    private readonly List<List<int>> _links = new List<List<int>>();
    private readonly Dictionary<int, Car> _junctionHolder = new Dictionary<int, Car>();

    private class Car
    {
        public Transform t;
        public float baseY;
        public int from, to;                    // current edge: node from -> node to
        public readonly List<Vector3> pts = new List<Vector3>(); // path of the current piece
        public bool turning;
        public bool straightThrough;
        public float dist;                      // distance travelled along pts
        public float len;                       // cached length of pts
        public float speed;
        public float waited;                    // seconds held at a junction line
        public int holding = -1;                // junction node this car is crossing
        public Car blockedBy;                   // the car this one is waiting behind (tie-break)
    }
    private readonly List<Car> _cars = new List<Car>();

    private void Start()
    {
        BuildGraph();
        if (_nodes.Count < 2) { enabled = false; return; }

        // Make up the numbers with clones of the first car.
        var list = new List<Transform>();
        foreach (var t in cars) if (t != null) list.Add(t);
        Transform template = list.Count > 0 ? list[0] : null;
        GameObject source = carPrefab != null ? carPrefab : (template != null ? template.gameObject : null);
        while (list.Count < carCount && source != null)
        {
            var g = Instantiate(source, template != null ? template.parent : transform);
            g.name = "TrafficCar_" + list.Count;
            list.Add(g.transform);
        }

        var rng = new System.Random(7);
        var used = new HashSet<long>();
        var order = new List<Color>(Palette);
        for (int i = order.Count - 1; i > 0; i--) { int j = rng.Next(i + 1); (order[i], order[j]) = (order[j], order[i]); }

        int n = 0;
        foreach (var t in list)
        {
            if (t == null) continue;
            Car c = null;
            for (int tries = 0; tries < 400 && c == null; tries++)
            {
                int a = rng.Next(_nodes.Count);
                if (_links[a].Count == 0) continue;
                int b = _links[a][rng.Next(_links[a].Count)];
                // Two cars never start on the same stretch of road.
                if (!used.Add(((long)a << 32) | (uint)b)) continue;
                c = new Car { t = t, from = a, to = b, speed = cruiseSpeed };
            }
            if (c == null) { if (t != template) Destroy(t.gameObject); continue; }
            c.baseY = t.position.y - roadY;     // keep the builder's ground offset for the model
            foreach (var col in t.GetComponentsInChildren<Collider>(true)) col.enabled = false;
            Tint(t, order[n % order.Count]); n++;
            StartStraight(c, LaneStart(c.from, c.to) + Dir(c.from, c.to) * (float)(rng.NextDouble() * 20.0));
            c.t.rotation = Quaternion.LookRotation(Dir(c.from, c.to), Vector3.up) * Quaternion.Euler(0f, modelYawOffset, 0f);
            _cars.Add(c);
        }

        TintParkedCars(rng);
    }

    // ── Colours ──────────────────────────────────────────────────────────────
    private void Tint(Transform car, Color colour)
    {
        if (bodyMaterial == null) return;
        foreach (var r in car.GetComponentsInChildren<Renderer>(true))
        {
            var mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                var m = new Material(bodyMaterial);
                m.SetColor("_BaseColor", colour);
                mats[i] = m;
            }
            r.sharedMaterials = mats;
        }
    }

    /// <summary>The parked cars (the builder's props) use the black material: give each its own colour too.</summary>
    private void TintParkedCars(System.Random rng)
    {
        if (bodyMaterial == null) return;
        var driving = new HashSet<Transform>();
        foreach (var c in _cars) driving.Add(c.t);
        foreach (var r in GetComponentsInChildren<MeshRenderer>(true))
        {
            var mats = r.sharedMaterials;
            if (mats.Length != 1 || mats[0] == null || mats[0].name != "Vehicle_Black_01") continue;
            bool isDriving = false;
            for (var p = r.transform; p != null && p != transform; p = p.parent) if (driving.Contains(p)) { isDriving = true; break; }
            if (isDriving) continue;
            var m = new Material(bodyMaterial);
            m.SetColor("_BaseColor", Palette[rng.Next(Palette.Length)]);
            r.sharedMaterial = m;
        }
    }

    private void BuildGraph()
    {
        _nodes.Clear(); _links.Clear();
        var alongX = new List<Vector4>(); var alongZ = new List<Vector4>();
        foreach (var l in roadLines) (l.x > 0.5f ? alongX : alongZ).Add(l);

        // A node wherever an along-X road meets an along-Z road; each line's nodes chained in order.
        var nodeAt = new Dictionary<Vector2Int, int>();
        int NodeFor(Vector3 p)
        {
            var key = new Vector2Int(Mathf.RoundToInt(p.x * 10f), Mathf.RoundToInt(p.z * 10f));
            if (nodeAt.TryGetValue(key, out int id)) return id;
            id = _nodes.Count; _nodes.Add(p); _links.Add(new List<int>()); nodeAt[key] = id;
            return id;
        }
        void Chain(Vector4 line, List<Vector4> crossing, bool isX)
        {
            var onLine = new List<(float along, int id)>();
            foreach (var o in crossing)
            {
                float along = o.y;              // the crossing line's centre is our "along" coordinate
                if (along < line.z - 0.1f || along > line.w + 0.1f) continue;
                if (line.y < o.z - 0.1f || line.y > o.w + 0.1f) continue;
                var p = isX ? new Vector3(along, 0f, line.y) : new Vector3(line.y, 0f, along);
                if (Mathf.Abs(p.x) > keepWithin || Mathf.Abs(p.z) > keepWithin) continue;
                onLine.Add((along, NodeFor(p)));
            }
            onLine.Sort((a, b) => a.along.CompareTo(b.along));
            for (int i = 0; i + 1 < onLine.Count; i++)
            {
                int a = onLine[i].id, b = onLine[i + 1].id;
                if (!_links[a].Contains(b)) _links[a].Add(b);
                if (!_links[b].Contains(a)) _links[b].Add(a);
            }
        }
        foreach (var l in alongX) Chain(l, alongZ, true);
        foreach (var l in alongZ) Chain(l, alongX, false);
    }

    private Vector3 Dir(int a, int b) => (_nodes[b] - _nodes[a]).normalized;
    private Vector3 Right(Vector3 d) => new Vector3(d.z, 0f, -d.x);
    private Vector3 LaneStart(int a, int b) => _nodes[a] + Right(Dir(a, b)) * laneOffset;

    // ── Driving ──────────────────────────────────────────────────────────────
    private void StartStraight(Car c, Vector3 from)
    {
        Vector3 d = Dir(c.from, c.to);
        Vector3 end = _nodes[c.to] + Right(d) * laneOffset - d * turnRadius;
        c.pts.Clear(); c.pts.Add(from); c.pts.Add(end);
        c.turning = false; c.dist = 0f; c.waited = 0f;
        c.len = Length(c.pts);
    }

    private void StartTurn(Car c)
    {
        int b = c.to, a = c.from;
        int next = PickNext(a, b);
        Vector3 d1 = Dir(a, b), d2 = Dir(b, next);
        Vector3 p0 = _nodes[b] + Right(d1) * laneOffset - d1 * turnRadius;
        Vector3 p2 = _nodes[b] + Right(d2) * laneOffset + d2 * turnRadius;
        c.pts.Clear();
        c.straightThrough = Vector3.Dot(d1, d2) > 0.9f;
        if (c.straightThrough)
        {
            c.pts.Add(p0); c.pts.Add(p2);       // straight through the junction
        }
        else
        {
            Vector3 corner = _nodes[b] + Right(d1) * laneOffset + Right(d2) * laneOffset;
            for (int i = 0; i <= 10; i++)
            {
                float t = i / 10f, u = 1f - t;
                c.pts.Add(u * u * p0 + 2f * u * t * corner + t * t * p2);
            }
        }
        c.from = b; c.to = next; c.turning = true; c.dist = 0f; c.waited = 0f;
        c.len = Length(c.pts);
        c.holding = b;
        _junctionHolder[b] = c;
    }

    private void ReleaseJunction(Car c)
    {
        if (c.holding < 0) return;
        if (_junctionHolder.TryGetValue(c.holding, out var h) && h == c) _junctionHolder.Remove(c.holding);
        c.holding = -1;
    }

    private bool JunctionBusyFor(Car c, int node)
        => _junctionHolder.TryGetValue(node, out var h) && h != c && h.t != null;

    private int PickNext(int a, int b)
    {
        var opts = new List<int>();
        foreach (int n in _links[b])
            if (n != a && _links[n].Count > 1) opts.Add(n);       // no U-turns, no dead ends
        if (opts.Count == 0) foreach (int n in _links[b]) if (n != a) opts.Add(n);
        if (opts.Count == 0) return a;
        // Favour going straight a little so cars cruise the long streets.
        Vector3 d = Dir(a, b);
        foreach (int n in opts) if (Vector3.Dot(Dir(b, n), d) > 0.9f && Random.value < 0.35f) return n;
        return opts[Random.Range(0, opts.Count)];
    }

    private static float Length(List<Vector3> pts)
    {
        float s = 0f;
        for (int i = 1; i < pts.Count; i++) s += Vector3.Distance(pts[i - 1], pts[i]);
        return s;
    }

    private static Vector3 Sample(List<Vector3> pts, float dist, out Vector3 tangent)
    {
        for (int i = 1; i < pts.Count; i++)
        {
            float seg = Vector3.Distance(pts[i - 1], pts[i]);
            if (dist <= seg || i == pts.Count - 1)
            {
                tangent = (pts[i] - pts[i - 1]).normalized;
                return Vector3.Lerp(pts[i - 1], pts[i], seg > 0f ? Mathf.Clamp01(dist / seg) : 1f);
            }
            dist -= seg;
        }
        tangent = Vector3.forward;
        return pts[pts.Count - 1];
    }

    private void Update()
    {
        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
        foreach (var c in _cars)
        {
            if (c.t == null) continue;

            float through = c.turning ? (c.straightThrough ? turnSpeed * 1.5f : turnSpeed) : cruiseSpeed;
            float target = through;
            if (!c.turning)
            {
                // Coming up to a junction: ease down to junction speed, and stop at the line if it is occupied.
                float remaining = Mathf.Max(0f, c.len - c.dist);
                float approach = Mathf.Lerp(turnSpeed, cruiseSpeed, Mathf.Clamp01(remaining / slowDistance));
                target = Mathf.Min(target, approach);
                bool busy = JunctionBusyFor(c, c.to) && c.waited < 8f;
                if (busy)
                {
                    target = Mathf.Min(target, remaining * 1.5f);   // brake to a stop on the line
                    if (remaining < 0.6f) c.waited += dt;
                }
            }
            c.blockedBy = CarAhead(c);
            if (c.blockedBy != null) target = 0f;
            c.speed = Mathf.MoveTowards(c.speed, target, (target < c.speed ? 12f : 3f) * dt);
            c.dist += c.speed * dt;

            if (c.dist >= c.len)
            {
                float extra = c.dist - c.len;
                if (c.turning)
                {
                    ReleaseJunction(c);
                    StartStraight(c, c.pts[c.pts.Count - 1]);
                    c.dist = extra;
                }
                else if (JunctionBusyFor(c, c.to) && c.waited < 8f)
                {
                    c.dist = c.len; c.speed = 0f;   // hold at the line until the junction is clear
                    c.waited += dt;
                }
                else
                {
                    StartTurn(c);
                    c.dist = extra;
                }
            }

            Vector3 p = Sample(c.pts, c.dist, out Vector3 tan);
            p.y = roadY + c.baseY;
            c.t.position = p;
            if (tan.sqrMagnitude > 0.001f)
            {
                // The nose follows the road's direction at this point exactly (the curve itself is smooth).
                var want = Quaternion.LookRotation(tan, Vector3.up) * Quaternion.Euler(0f, modelYawOffset, 0f);
                c.t.rotation = Quaternion.Slerp(c.t.rotation, want, 1f - Mathf.Exp(-25f * dt));
            }
        }
    }

    private Car CarAhead(Car me)
    {
        Vector3 fwd = Quaternion.Euler(0f, -modelYawOffset, 0f) * me.t.forward;
        foreach (var o in _cars)
        {
            if (o == me || o.t == null || o.blockedBy == me) continue;   // it already waits for me: I go
            Vector3 d = o.t.position - me.t.position; d.y = 0f;
            float ahead = Vector3.Dot(d, fwd);
            if (ahead <= 0f || ahead > followGap) continue;
            float side = Mathf.Abs(Vector3.Dot(d, new Vector3(fwd.z, 0f, -fwd.x)));
            if (side < 1.6f) return o;
        }
        return null;
    }
}
