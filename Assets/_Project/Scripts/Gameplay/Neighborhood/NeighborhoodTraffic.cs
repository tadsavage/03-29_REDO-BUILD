using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A handful of cars that drive the neighborhood's street grid for a bit of life. Pure scenery:
/// no colliders, no NavMesh, nothing in the sim knows about them. Cars keep right, turn at
/// junctions (never into a dead end, so they stay off the guard shack driveway), slow down for the
/// car ahead, and run on unscaled time so the game speed buttons do not make them race or freeze.
/// The road lines are written by NeighborhoodBuilder (Tools > Neighborhood > Build Neighborhood).
/// </summary>
public class NeighborhoodTraffic : MonoBehaviour
{
    [Tooltip("x = 1 for a road along world X, 0 for one along Z; y = its centre (z or x); z..w = from..to along it.")]
    [SerializeField] private Vector4[] roadLines = new Vector4[0];
    [SerializeField] private Transform[] cars = new Transform[0];
    [Tooltip("Cars only use junctions within this distance of the warehouse, so they stay near the player.")]
    [SerializeField] private float keepWithin = 230f;
    [SerializeField] private float laneOffset = 1.6f;
    [SerializeField] private float cruiseSpeed = 10f;
    [SerializeField] private float turnSpeed = 5f;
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

    // ── Road graph ───────────────────────────────────────────────────────────
    private readonly List<Vector3> _nodes = new List<Vector3>();
    private readonly List<List<int>> _links = new List<List<int>>();

    private class Car
    {
        public Transform t;
        public float baseY;
        public int from, to;                    // current edge: node from -> node to
        public readonly List<Vector3> pts = new List<Vector3>(); // path of the current piece
        public bool turning;
        public float dist;                      // distance travelled along pts
        public float speed;
        public Car blockedBy;                   // the car this one is waiting behind (tie-break at junctions)
    }
    private readonly List<Car> _cars = new List<Car>();

    private void Start()
    {
        BuildGraph();
        if (_nodes.Count < 2) { enabled = false; return; }

        // Spread the cars over different edges near the warehouse.
        var rng = new System.Random(7);
        var used = new HashSet<long>();
        foreach (var t in cars)
        {
            if (t == null) continue;
            Car c = null;
            for (int tries = 0; tries < 200 && c == null; tries++)
            {
                int a = rng.Next(_nodes.Count);
                if (_links[a].Count == 0) continue;
                int b = _links[a][rng.Next(_links[a].Count)];
                if (!used.Add(((long)a << 32) | (uint)b)) continue;
                c = new Car { t = t, from = a, to = b, speed = cruiseSpeed };
            }
            if (c == null) continue;
            c.baseY = t.position.y - roadY;     // keep the builder's ground offset for the model
            foreach (var col in t.GetComponentsInChildren<Collider>(true)) col.enabled = false;
            StartStraight(c, LaneStart(c.from, c.to) + Dir(c.from, c.to) * (float)(rng.NextDouble() * 20.0));
            _cars.Add(c);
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
        c.turning = false; c.dist = 0f;
    }

    private void StartTurn(Car c)
    {
        int b = c.to, a = c.from;
        int next = PickNext(a, b);
        Vector3 d1 = Dir(a, b), d2 = Dir(b, next);
        Vector3 p0 = _nodes[b] + Right(d1) * laneOffset - d1 * turnRadius;
        Vector3 p2 = _nodes[b] + Right(d2) * laneOffset + d2 * turnRadius;
        c.pts.Clear();
        if (Vector3.Dot(d1, d2) > 0.9f)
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
        c.from = b; c.to = next; c.turning = true; c.dist = 0f;
    }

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
            float target = c.turning ? turnSpeed : cruiseSpeed;
            c.blockedBy = CarAhead(c);
            if (c.blockedBy != null) target = 0f;
            c.speed = Mathf.MoveTowards(c.speed, target, (target < c.speed ? 12f : 3f) * dt);
            c.dist += c.speed * dt;

            float len = Length(c.pts);
            if (c.dist >= len)
            {
                float extra = c.dist - len;
                if (c.turning) StartStraight(c, c.pts[c.pts.Count - 1]);
                else StartTurn(c);
                c.dist = extra;
            }

            Vector3 p = Sample(c.pts, c.dist, out Vector3 tan);
            p.y = roadY + c.baseY;
            c.t.position = p;
            if (tan.sqrMagnitude > 0.001f)
            {
                var want = Quaternion.LookRotation(tan, Vector3.up) * Quaternion.Euler(0f, modelYawOffset, 0f);
                c.t.rotation = Quaternion.Slerp(c.t.rotation, want, 1f - Mathf.Exp(-10f * dt));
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
