using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace GameCore.Actors
{
    /// <summary>
    /// ONE-WAY AISLES for pallet jacks (Tad, 2026-11-29: the jam at aisle 2 - a selector drove DOWN aisle 2 against the flow on its way to
    /// bay 03-01 and butted into everybody coming the right way). Every aisle's bays count up in its travel direction (the chevron direction,
    /// <see cref="PlacedObject.rackTravelDir"/>) and a jack only ever drives an aisle that way. The pick sequence already follows that
    /// (OrderPickPath.SequenceKey), but the way BETWEEN stops was the plain shortest NavMesh path, which cuts straight through whichever aisle
    /// is nearest, in either direction.
    ///
    /// <see cref="TryDetour"/> checks the direct path of a leg: if it runs against an aisle for more than a few metres it looks for a point just
    /// outside the LOW end of an aisle (where the bays start) such that from -> point -> goal runs with the flow everywhere, and returns the
    /// cheapest such point. The caller drives to it first. Lanes are derived from the racks themselves (travel direction + aisle facing), so a
    /// new aisle the player builds is picked up on the next refresh; no authored data.
    /// </summary>
    public static class AisleFlow
    {
        private sealed class Lane
        {
            public int Aisle;
            public Vector2 Dir, Perp;
            public float PerpAt, Min, Max;
        }

        private static readonly List<Lane> s_lanes = new List<Lane>();
        private static float s_builtAt = -999f;
        private static int s_builtCount = -1;

        private const float LaneHalfWidth = 2.0f;     // half the clear gap between two rack rows (4.0 m)
        private const float RackHalfDepth = 0.65f;    // rack centre -> its pick face
        private const float EndPad = 0.66f;           // half a bay beyond the first / last rack
        private const float EntryBackOff = 2.4f;      // how far outside the low end the entry point sits
        private const float RefreshSeconds = 20f;
        private const float WrongWayMeters = 3f;      // against the flow for this long = a wrong-way route
        private const float InsideMargin = 1.0f;
        private const float MaxExtraMeters = 90f;     // a detour longer than direct + this is not worth it

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { s_lanes.Clear(); s_builtAt = -999f; s_builtCount = -1; }

        /// <summary>Read-only description of the lanes (for diagnostics).</summary>
        public static string Describe()
        {
            EnsureBuilt();
            var sb = new System.Text.StringBuilder();
            foreach (var l in s_lanes)
            {
                Vector2 a = l.Dir * l.Min + l.Perp * l.PerpAt, b = l.Dir * l.Max + l.Perp * l.PerpAt;
                sb.AppendLine($"aisle {l.Aisle}: low end ({a.x:0.0},{a.y:0.0}) -> high end ({b.x:0.0},{b.y:0.0}), flow ({l.Dir.x:0.00},{l.Dir.y:0.00})");
            }
            return sb.ToString();
        }

        private static void EnsureBuilt()
        {
            int count = 0;
            foreach (var _ in LocationRegistry.All) count++;
            if (s_builtCount == count && Time.unscaledTime - s_builtAt < RefreshSeconds && Time.unscaledTime >= s_builtAt) return;
            s_builtCount = count; s_builtAt = Time.unscaledTime;
            s_lanes.Clear();

            // aisle -> (lane point, travel direction) per rack slot
            var pts = new Dictionary<int, List<Vector2>>();
            var dirs = new Dictionary<int, Vector2>();
            foreach (var loc in LocationRegistry.All)
            {
                if (loc == null || string.IsNullOrEmpty(loc.Address)) continue;
                var parts = loc.Address.Split('-');
                if (parts.Length < 3 || !int.TryParse(parts[0], out int aisle)) continue;
                var po = loc.GetComponentInParent<PlacedObject>();
                if (po == null) continue;
                var face = new Vector2(po.rackAisleFacing.x, po.rackAisleFacing.z);
                var trav = new Vector2(po.rackTravelDir.x, po.rackTravelDir.z);
                if (face.sqrMagnitude < 0.0001f || trav.sqrMagnitude < 0.0001f) continue;
                Vector3 p = loc.transform.position;
                Vector2 lanePt = new Vector2(p.x, p.z) + face.normalized * (RackHalfDepth + LaneHalfWidth);
                if (!pts.TryGetValue(aisle, out var list)) { list = new List<Vector2>(); pts[aisle] = list; dirs[aisle] = trav.normalized; }
                list.Add(lanePt);
            }

            foreach (var kv in pts)
            {
                Vector2 dir = dirs[kv.Key]; Vector2 perp = new Vector2(-dir.y, dir.x);
                // Split into lanes by sideways offset (an aisle name can cover racks that face different lanes).
                var offs = new List<(float perp, float along)>();
                foreach (var pt in kv.Value) offs.Add((Vector2.Dot(pt, perp), Vector2.Dot(pt, dir)));
                offs.Sort((a, b) => a.perp.CompareTo(b.perp));
                int i = 0;
                while (i < offs.Count)
                {
                    int j = i; float sum = offs[i].perp; float mn = offs[i].along, mx = offs[i].along;
                    while (j + 1 < offs.Count && offs[j + 1].perp - offs[j].perp < 1.0f)
                    {
                        j++; sum += offs[j].perp; mn = Mathf.Min(mn, offs[j].along); mx = Mathf.Max(mx, offs[j].along);
                    }
                    s_lanes.Add(new Lane { Aisle = kv.Key, Dir = dir, Perp = perp, PerpAt = sum / (j - i + 1), Min = mn - EndPad, Max = mx + EndPad });
                    i = j + 1;
                }
            }
            // The circuit order: lowest aisle number first.
            s_lanes.Sort((a, b) => a.Aisle != b.Aisle ? a.Aisle.CompareTo(b.Aisle) : a.PerpAt.CompareTo(b.PerpAt));
        }

        /// <summary>Index (circuit order) of the lane a point is inside, or -1. When two lanes overlap (one aisle continuing another in a
        /// line) the one whose middle is nearest the point wins.</summary>
        private static int LaneAt(Vector2 p, float margin)
        {
            int best = -1; float bestD = float.MaxValue;
            for (int k = 0; k < s_lanes.Count; k++)
            {
                var l = s_lanes[k];
                if (!Inside(l, p, margin)) continue;
                float d = Mathf.Abs(Vector2.Dot(p, l.Dir) - (l.Min + l.Max) * 0.5f);
                if (d < bestD) { bestD = d; best = k; }
            }
            return best;
        }

        /// <summary>True when the point is inside an aisle's lane (between two rack rows). Jacks never back up there: the aisles are one-way
        /// (Tad, 2026-12-04: enter at the low-bay end, keep moving forward, never reverse or turn round in an aisle).</summary>
        public static bool IsInAisle(Vector3 p)
        {
            EnsureBuilt();
            return s_lanes.Count > 0 && LaneAt(new Vector2(p.x, p.z), 0.3f) >= 0;
        }

        /// <summary>For the porter's rounds: how many lanes there are, which one a point is in (-1 = none), and a lane's two ends.</summary>
        public static int Count { get { EnsureBuilt(); return s_lanes.Count; } }
        public static int AisleAt(Vector3 p) { EnsureBuilt(); return LaneAt(new Vector2(p.x, p.z), 0.3f); }
        public static (Vector3 low, Vector3 high) Ends(int lane, float y)
        {
            var l = s_lanes[lane]; var a = LanePoint(l, l.Min + 1f); var b = LanePoint(l, l.Max - 1f);
            return (new Vector3(a.x, y, a.y), new Vector3(b.x, y, b.y));
        }

        private static Vector2 LanePoint(Lane l, float along) => l.Dir * along + l.Perp * l.PerpAt;

        /// <summary>
        /// THE CIRCUIT (Tad, 2026-11-29). Every way into the racks starts at the LOW-bay end of the LOWEST-numbered aisle and follows the aisles
        /// in ascending order, each one low bay to high bay, whatever the number of aisles - even through aisles with nothing to pick. A leg whose
        /// goal is in aisle t therefore drives: (leave the aisle it is in by that aisle's HIGH end) -> in at the low end of aisle 1 (or of the
        /// next aisle after the one it is in) -> out at its high end -> in at the next ... -> in at the low end of aisle t -> the goal. A goal
        /// outside every aisle (staging, parking, chep stack) just leaves the aisle it is in by the high end. Fills <paramref name="waypoints"/>
        /// with the points to drive to first; false = no waypoints needed (already in the right aisle, or both ends outside the racks).
        /// </summary>
        public static bool TryRoute(Transform machine, Vector3 from, Vector3 to, List<Vector3> waypoints, out string why)
        {
            why = null; waypoints.Clear();
            if (machine == null) return false;
            var agent = machine.GetComponent<NavMeshAgent>();
            if (agent == null) return false;
            EnsureBuilt();
            if (s_lanes.Count == 0) return false;

            int t = LaneAt(new Vector2(to.x, to.z), 0.3f);
            int p = LaneAt(new Vector2(from.x, from.z), 0.6f);
            if (t >= 0 && p == t) return false;
            if (t < 0 && p < 0) return false;

            // Each stop is (lane, high end?). The end points used to sit EntryBackOff past the rack end, which is the wall or a foundation edge on some
            // layouts: the snapped point hugged the wall, a jack drove all the way to it, sat there, then turned a sharp 90 degrees (Tad, 2026-11-30),
            // and one such point (bay 02-01) was cut off from the aisle (PathPartial, 5 m short, 25 stalls in block 14).
            var raw = new List<(Lane lane, bool high)>();
            if (p >= 0) raw.Add((s_lanes[p], true));
            if (t >= 0)
            {
                int first = (p >= 0 && p < t) ? p + 1 : 0;
                for (int i = first; i < t; i++)
                {
                    raw.Add((s_lanes[i], false));
                    raw.Add((s_lanes[i], true));
                }
                raw.Add((s_lanes[t], false));
            }

            var f = new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = NavMesh.AllAreas };
            Vector3 last = from;
            var stops = new List<Vector3>();
            foreach (var r in raw)
            {
                if (!TryEndPoint(f, from.y, last, r.lane, r.high, out Vector3 hitPos))
                {
                    Debug.Log($"[AisleFlow] '{machine.name}': the {(r.high ? "high" : "low")}-end point of aisle {r.lane.Aisle} is not reachable from {last:F1} - skipped (the leg may enter that aisle by the shorter way).");
                    continue;
                }
                if ((hitPos - last).sqrMagnitude < 1f) continue;
                stops.Add(hitPos); last = hitPos;
            }
            RoundCorners(f, from, stops, waypoints);
            if (waypoints.Count == 0) return false;
            why = t >= 0
                ? $"the goal is in aisle {s_lanes[t].Aisle}: following the one-way circuit ({waypoints.Count} waypoint(s), in at the low end of aisle {s_lanes[p >= 0 && p < t ? p + 1 : 0].Aisle})"
                : $"the goal is outside the racks: leaving aisle {s_lanes[p].Aisle} by its high end first";
            return true;
        }


        private const float WallClearance = 1.2f;     // an end point is kept at least this far from the edge of the mesh (walls, foundation edge)
        private const float CornerRadius = 2.5f;      // corners of the circuit are eased over about this distance
        private const float MinCornerDeg = 35f;

        /// <summary>The point at one end of a lane: starts EntryBackOff past the rack end and moves back toward the aisle until it is on the
        /// mesh, reachable from <paramref name="last"/> and off the wall. False = no usable point.</summary>
        private static bool TryEndPoint(NavMeshQueryFilter f, float y, Vector3 last, Lane l, bool high, out Vector3 pos)
        {
            pos = default;
            float baseAlong = high ? l.Max : l.Min;
            float sign = high ? 1f : -1f;
            Vector3 fallback = default; bool haveFallback = false;
            for (float back = EntryBackOff; back >= 0.5f; back -= 0.6f)
            {
                Vector2 q = LanePoint(l, baseAlong + sign * back);
                if (!NavMesh.SamplePosition(new Vector3(q.x, y, q.y), out var hit, 1.0f, f)) continue;
                Vector3 c = hit.position;
                if (NavMesh.FindClosestEdge(c, out var edge, f) && edge.distance < WallClearance)
                {
                    Vector3 away = edge.normal; away.y = 0f;
                    if (away.sqrMagnitude > 0.0001f && NavMesh.SamplePosition(c + away.normalized * (WallClearance - edge.distance), out var moved, 0.6f, f)) c = moved.position;
                }
                if (!haveFallback) { fallback = c; haveFallback = true; }
                var path = new NavMeshPath();
                if (NavMesh.CalculatePath(last, c, f, path) && path.status == NavMeshPathStatus.PathComplete) { pos = c; return true; }
            }
            // Nothing reachable: SKIP this stop (block 19, 2026-12-01: the old fallback sent the jack at an unreachable point 3 m past the aisle end;
            // each such leg stalled 15 scaled s = 5 game min, two in a row = the selector's 10-game-minute no-progress watchdog, OG3200 handed off).
            // The caller moves on to the next stop (or the plain goal), so a cut-off end point costs nothing.
            _ = fallback; _ = haveFallback;
            return false;
        }

        /// <summary>Copies <paramref name="stops"/> into <paramref name="outPts"/>, replacing every sharp corner by three points on a curve
        /// (start of the turn, apex of the arc, end of the turn) so a jack eases round it instead of driving into the corner and turning on the spot.</summary>
        private static void RoundCorners(NavMeshQueryFilter f, Vector3 from, List<Vector3> stops, List<Vector3> outPts)
        {
            Vector3 prev = from;
            for (int k = 0; k < stops.Count; k++)
            {
                Vector3 c = stops[k];
                if (k + 1 < stops.Count)
                {
                    Vector3 din = c - prev; din.y = 0f; float lin = din.magnitude;
                    Vector3 dout = stops[k + 1] - c; dout.y = 0f; float lout = dout.magnitude;
                    if (lin > 0.5f && lout > 0.5f && Vector3.Angle(din, dout) >= MinCornerDeg)
                    {
                        float r = Mathf.Min(CornerRadius, 0.4f * Mathf.Min(lin, lout));
                        Vector3 a = c - din / lin * r, b = c + dout / lout * r, m = 0.25f * a + 0.5f * c + 0.25f * b;
                        bool ok = true; var arc = new Vector3[3];
                        var pts = new[] { a, m, b };
                        for (int i = 0; i < 3 && ok; i++)
                        {
                            if (NavMesh.SamplePosition(pts[i], out var h, 0.8f, f)) arc[i] = h.position; else ok = false;
                        }
                        if (ok) { foreach (var v in arc) outPts.Add(v); prev = arc[2]; continue; }
                    }
                }
                outPts.Add(c); prev = c;
            }
        }

        private static bool Inside(Lane l, Vector2 p, float margin)
        {
            float along = Vector2.Dot(p, l.Dir), side = Vector2.Dot(p, l.Perp) - l.PerpAt;
            return Mathf.Abs(side) <= LaneHalfWidth + margin && along >= l.Min - margin && along <= l.Max + margin;
        }

        private static float Length(Vector3[] c)
        {
            float len = 0f;
            for (int i = 1; i < c.Length; i++) len += Vector3.Distance(c[i - 1], c[i]);
            return len;
        }

        /// <summary>True when the path runs against an aisle's flow for more than a few metres (aisles the leg starts inside are exempt).</summary>
        private static bool RunsAgainstFlow(Vector3[] corners, Vector3 from, out int aisle)
        {
            aisle = -1;
            var against = new float[s_lanes.Count];
            for (int s = 1; s < corners.Length; s++)
            {
                Vector2 a = new Vector2(corners[s - 1].x, corners[s - 1].z), b = new Vector2(corners[s].x, corners[s].z);
                float len = Vector2.Distance(a, b);
                if (len < 0.1f) continue;
                Vector2 d = (b - a) / len;
                for (float t = 0.25f; t < len; t += 0.5f)
                {
                    Vector2 p = a + d * t;
                    for (int k = 0; k < s_lanes.Count; k++)
                    {
                        var l = s_lanes[k];
                        if (Vector2.Dot(d, l.Dir) < -0.4f && Inside(l, p, 0f)) against[k] += 0.5f;
                    }
                }
            }
            Vector2 f2 = new Vector2(from.x, from.z);
            for (int k = 0; k < s_lanes.Count; k++)
            {
                if (against[k] < WrongWayMeters) continue;
                if (Inside(s_lanes[k], f2, InsideMargin + 0.5f)) continue;   // already in this aisle: leave it alone
                aisle = s_lanes[k].Aisle;
                return true;
            }
            return false;
        }

        private static bool TryPath(NavMeshQueryFilter f, Vector3 a, Vector3 b, out Vector3[] corners)
        {
            corners = null;
            var path = new NavMeshPath();
            if (!NavMesh.CalculatePath(a, b, f, path) || path.status != NavMeshPathStatus.PathComplete || path.corners.Length < 2) return false;
            corners = path.corners;
            return true;
        }

        /// <summary>
        /// If the direct route from <paramref name="from"/> to <paramref name="to"/> runs against an aisle's flow, returns a point (just outside
        /// the low end of an aisle) to drive to FIRST, such that both halves run with the flow. False = drive straight to the goal.
        /// </summary>
        public static bool TryDetour(Transform machine, Vector3 from, Vector3 to, out Vector3 via, out string why)
        {
            via = default; why = null;
            if (machine == null) return false;
            var agent = machine.GetComponent<NavMeshAgent>();
            if (agent == null) return false;
            EnsureBuilt();
            if (s_lanes.Count == 0) return false;

            var f = new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = NavMesh.AllAreas };
            if (!NavMesh.SamplePosition(from, out var fromHit, 2f, f) || !NavMesh.SamplePosition(to, out var toHit, 8f, f)) return false;
            if (!TryPath(f, fromHit.position, toHit.position, out var direct)) return false;
            if (!RunsAgainstFlow(direct, from, out int badAisle)) return false;

            float directLen = Length(direct);
            float bestCost = directLen + MaxExtraMeters;
            bool found = false; Vector3 best = default; int bestAisle = -1;
            foreach (var l in s_lanes)
            {
                Vector2 e2 = l.Dir * (l.Min - EntryBackOff) + l.Perp * l.PerpAt;
                if (!NavMesh.SamplePosition(new Vector3(e2.x, fromHit.position.y, e2.y), out var eHit, 2.5f, f)) continue;
                if (!TryPath(f, fromHit.position, eHit.position, out var p1) || RunsAgainstFlow(p1, from, out _)) continue;
                if (!TryPath(f, eHit.position, toHit.position, out var p2) || RunsAgainstFlow(p2, eHit.position, out _)) continue;
                float cost = Length(p1) + Length(p2);
                if (cost < bestCost) { bestCost = cost; best = eHit.position; found = true; bestAisle = l.Aisle; }
            }
            if (!found) return false;
            via = best;
            why = $"the direct route runs against aisle {badAisle}; going in by the low end of aisle {bestAisle} first ({directLen:0} m direct, {bestCost:0} m round)";
            return true;
        }
    }
}
