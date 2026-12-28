using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace GameCore.Actors
{
    /// <summary>
    /// THE ONLY WAY A MACHINE TRAVELS (2026-11-20 rework: "strip everything, start from a clean slate").
    ///
    /// A plain NavMeshAgent leg: the agent plans the route on the one baked NavMeshSurface and steers round other agents (all machines
    /// avoidancePriority 50). No planner, no lanes, no sensor, no right of way, no holding lines. The transform is moved by copying the
    /// agent's position (the agent keeps updatePosition = false so it never fights the machine's Rigidbody; see AiNavigation.Awake).
    /// Scripted choreography (fork-in, lane drop, reverse-in) stays in the callers and is NOT done here.
    ///
    /// Contract: <c>onDone(true)</c> = arrived within <c>arrive</c>, <c>onDone(false)</c> = could not (no path, timed out, machine gone).
    /// The agent is left DISABLED afterwards (the machine is scripted again), AiNavigation is left as it was found.
    /// </summary>
    public static class MheTravel
    {
        /// <summary>Everyone equal for now (Tad, 2026-11-20); change this one number to experiment.</summary>
        public const int AvoidancePriority = 50;
        public const float DefaultArrive = 0.4f;
        /// <summary>A steered machine's centre stays this far from racks / walls (half the 1.27 m chassis + ~0.5 m).</summary>
        /// <summary>A scripted slide further than this off the machine's own forward AND backward axis turns the machine to face the way it goes first.</summary>
        private const float SlideAxisDeg = 25f;
        private const float RackClearance = 1.15f;
        private const float NarrowGapClearance = 0.55f;
        /// <summary>Within this distance of the leg's goal the rack clamp is off (the caller's precise drive finishes the approach).</summary>
        private const float GoalNoClampMeters = 1.5f;
        /// <summary>A stalled leg that is this close to its goal counts as arrived (the caller's precise drive does the last bit).</summary>
        private const float NearGoalAccept = 1.2f;
        /// <summary>Real seconds, but only those the game is running: a pause used to use them up and every machine gave its job back (2026-12-27).</summary>
        public const float TimeoutReal = 180f;
        private const float TurnDegPerSec = 140f;
        private const int MaxReasserts = 12;
        /// <summary>Stall watchdog (game seconds): a leg that moved less than StallMoveMeters in StallSeconds re-rolls its avoidance priority and
        /// re-issues the destination; after StallGiveUpRounds such rounds in a row the leg fails cleanly instead of sitting out the timeout.</summary>
        private const float StallSeconds = 5f, StallMoveMeters = 0.3f;
        private const int StallGiveUpRounds = 3;
        /// <summary>Lane keep-clear zones (<see cref="MheLaneZone"/>): longest a machine waits outside one (game seconds), and how far ahead it looks.</summary>
        public const float ZoneWaitMax = 60f;
        private const float ZoneLookAhead = 2.2f;
        /// <summary>A straight scripted move stops this far (outline gap, m) short of another machine and waits at most <see cref="StraightWaitMax"/>.</summary>
        // Waits are SCALED seconds (Time.time): 1 s = 20 game seconds, so the old 45 s = 15 game minutes and 30 s = 10 game minutes, which
        // equals or beats the selector's 10-game-minute no-progress watchdog (blocks 16-17: "made no progress" in the parking bays while two
        // jacks held each other behind MheClipGuard). Kept well under it (2026-11-30): 18 s = 6 game minutes, 15 s = 5 game minutes.
        private const float StraightClearance = 0.3f, StraightWaitMax = 18f;
        /// <summary>Longest a turn on the spot may take (game seconds) before it is given up (a turn the clip guard keeps undoing).</summary>
        private const float TurnWaitMax = 15f;

        // ── PALLET JACKS IN THE AISLES (Tad, 2026-11-29, HAL block 10) ───────────────────────────────────────────
        // A 1.22 m jack has a 1.25 m AVOIDANCE radius in its prefab (a 2.5 m disc), the aisle walkway is 3.25 m and a parked jack's standing box takes
        // 1.5 m of it, so a moving jack could never pass a parked one (5 cm to spare), neighbours' avoidance then slewed its body 40-60 degrees off its
        // path (the heading followed the avoidance velocity), a stalled jack re-rolled its avoidance priority and shoved the machine in front of it
        // (agent velocity 4.1 m/s against a 1.6 desired), and the machine copied the agent's position with no limit, so it was dragged through racks and
        // other machines ("bumper cars"). Each fix has its own switch (public static, so execute_code can flip one for a comparison). All jacks only.
        /// <summary>Avoidance radius for a jack's legs (m). The prefab's 1.25 is restored when the leg ends.</summary>
        public static bool ShrinkJackRadius = true;
        public static float JackAvoidanceRadius = 0.9f;
        /// <summary>Face the PATH (the next corner), not the avoidance-deflected velocity, once the two differ by more than JackFacePathDeg.</summary>
        public static bool JackFaceThePath = true;
        public static float JackFacePathDeg = 20f;
        /// <summary>A jack never moves further in one frame than JackStepCapFactor x its own speed: another agent's shove cannot fling it.</summary>
        public static bool JackStepCap = true;
        public static float JackStepCapFactor = 1.5f;
        /// <summary>A jack does not step into another machine: a step that closes the outline gap to under JackClearance (or touches) waits this frame.
        /// OFF BY DEFAULT: measured in a smoke test on the block-10 quicksave (2026-11-29, 3x, real crew): ON gave 23 stalls in ~165 game minutes
        /// (the agent at full speed, the machine held), OFF gave 1 in ~118. A jack's outline is ~4 m long and the avoidance keeps queued jacks only
        /// ~2.5 m apart, so every follower was held on every step. A usable version needs a hard floor (touching/overlapping only), a "moving away
        /// is always allowed" exception and a clearance below the passing gap (0.9 m radius leaves only ~0.3 m between outlines).</summary>
        public static bool JackKeepClear = false;
        public static float JackClearance = 0.3f;
        /// <summary>No random avoidance-priority re-roll on a stalled jack (it made the stalled one the pusher): it keeps its stable PriorityFor.</summary>
        public static bool JackStablePriority = true;

        /// <summary>Per-machine avoidance priority: a stable value in 44..56 from the object's identity hash. With every machine at 50 three agents
        /// meeting at one spot yield equally and lock into a symmetric standoff (the jack triangle, 2026-11-22); distinct priorities let one go.</summary>
        public static int PriorityFor(Component c)
        {
            if (c == null) return AvoidancePriority;
            return 44 + (int)(unchecked((uint)System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(c.gameObject) * 2654435761u) % 13u);
        }

        /// <summary>One running leg: who drives, and the machine's own settings to put back when it ends.</summary>
        private sealed class Run { public Component Driver; public bool NavWas, Ended; public float Speed, Stopping, Radius; }
        private static readonly Dictionary<Transform, Run> s_active = new Dictionary<Transform, Run>();
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { s_active.Clear(); s_heldBy.Clear(); s_lastHeld.Clear(); s_obstacleCache = System.Array.Empty<NavMeshObstacle>(); s_obstacleCacheAt = -10f; }

        /// <summary>Waiting machine -> (the standing machine it was last held up by, scaled game time). Unlike <see cref="s_heldBy"/> this is NOT cleared
        /// when a leg ends, so it survives the pause between a failed leg and its retry. Block 27 (2026-12-03): a jack queued behind another
        /// jack that was WORKING a bay (selector off picking) gave the leg up three times and the 10-game-minute watchdog handed the order away.</summary>
        private static readonly Dictionary<Transform, (Transform blocker, float at)> s_lastHeld = new Dictionary<Transform, (Transform, float)>();

        /// <summary>True when <paramref name="waiter"/> was held up by a standing machine within the last <paramref name="withinScaledSeconds"/> (scaled s).</summary>
        public static bool RecentlyHeldBy(Transform waiter, float withinScaledSeconds, out Transform blocker)
        {
            blocker = null;
            if (waiter == null || !s_lastHeld.TryGetValue(waiter, out var h)) return false;
            if (h.blocker == null || Time.time - h.at > withinScaledSeconds) return false;
            blocker = h.blocker;
            return true;
        }

        // ── Who is holding whom up (2026-11-27) ──────────────────────────────────────────────────────────────
        // Block 1101: a dock stocker's battery trip along the dock apron stalled 65 times, 11 m short, beside a second dock stocker parked in its
        // door pocket (standing box 1.4 x 3.2 m on a ~4.6 m apron). The parked one has a "make way" rule, but DockStockerHome.SomeoneWaitingOn
        // was a stub (false) since the traffic rework, so it never moved. A stalled leg now records the standing machine in front of it here.
        /// <summary>Standing machine -> (the machine stalled behind it, real time it was first seen holding it up).</summary>
        private static readonly Dictionary<Transform, (Transform waiter, float since)> s_heldBy = new Dictionary<Transform, (Transform, float)>();
        private const float HeldByLook = 4.5f;

        /// <summary>True when a stalled travel leg has been held up by <paramref name="who"/> (standing in its way) for at least
        /// <paramref name="minHeldReal"/> real seconds.</summary>
        public static bool IsHoldingUp(Component who, float minHeldReal)
        {
            if (who == null || !s_heldBy.TryGetValue(who.transform, out var h)) return false;
            if (h.waiter == null || !s_active.ContainsKey(h.waiter)) { s_heldBy.Remove(who.transform); return false; }
            return Time.realtimeSinceStartup - h.since >= minHeldReal;
        }

        private static void ClearHeldBy(Transform waiter)
        {
            if (s_heldBy.Count == 0) return;
            List<Transform> drop = null;
            foreach (var kv in s_heldBy) if (kv.Value.waiter == waiter || kv.Key == null) (drop ??= new List<Transform>()).Add(kv.Key);
            if (drop != null) foreach (var k in drop) s_heldBy.Remove(k);
        }

        /// <summary>The nearest STANDING machine (its non-carving standing obstacle is on) ahead of a stalled machine, within HeldByLook m.</summary>
        private static void NoteHeldBy(Transform machine, NavMeshAgent agent)
        {
            Vector3 p = machine.position;
            Vector3 dir = agent.steeringTarget - p; dir.y = 0f;
            if (dir.sqrMagnitude < 0.01f) dir = machine.forward;
            dir.y = 0f; dir.Normalize();
            Transform best = null; float bestD = float.MaxValue;
            foreach (var o in UnityEngine.Object.FindObjectsByType<NavMeshObstacle>())
            {
                if (o == null || !o.enabled || o.carving || o.transform.IsChildOf(machine)) continue;
                var owner = o.GetComponentInParent<EquipmentBattery>();
                if (owner == null || owner.transform == machine) continue;
                Vector3 to = o.transform.TransformPoint(o.center) - p; to.y = 0f;
                float d = to.magnitude;
                if (d > HeldByLook) continue;
                if (d > 1.5f && Vector3.Dot(to / d, dir) < 0f) continue;   // behind it: not in the way
                if (d < bestD) { bestD = d; best = owner.transform; }
            }
            if (best == null) return;
            s_lastHeld[machine] = (best, Time.time);
            if (!s_heldBy.TryGetValue(best, out var h) || h.waiter != machine)
            {
                s_heldBy[best] = (machine, Time.realtimeSinceStartup);
                Debug.Log($"[MheTravel] '{machine.name}' is held up by '{best.name}' standing {bestD:0.0} m ahead - asking it to make way.");
            }
        }

        // ── OPEN-SIDE DETOUR (Tad, 2026-12-03, screenshot) ───────────────────────────────────────────────────
        // A reach truck's leg tried to pass a standing pallet jack on the side between the jack and a rack, where there is not room for it.
        // The leg's path comes from the NavMesh, which knows nothing of a standing machine (its obstacle is non-carving, on purpose), and the
        // agent's local avoidance only nudges round the box: it never asks whether the gap on that side is wide enough. This asks.
        /// <summary>Switch for the open-side detour (public so execute_code can flip it for a comparison).</summary>
        public static bool OpenSideDetour = true;
        private const float DetourLookAhead = 7f, DetourSideMargin = 0.25f, DetourMaxReal = 12f;
        private static NavMeshObstacle[] s_obstacleCache = System.Array.Empty<NavMeshObstacle>();
        private static float s_obstacleCacheAt = -10f;

        /// <summary>If a STANDING machine ahead leaves too little room on the side the path takes (the mesh has no spot there for this machine's
        /// width) but room on the other side, queue two waypoints that take the machine round the open side. One detour per standing machine per leg.</summary>
        private static bool TryOpenSideDetour(Transform machine, NavMeshAgent agent, bool jack, NavMeshQueryFilter filter,
                                               HashSet<Transform> done, Queue<Vector3> outPts)
        {
            if (!OpenSideDetour || !agent.hasPath) return false;
            Vector3 p = machine.position;
            Vector3 dir = agent.steeringTarget - p; dir.y = 0f;
            if (dir.sqrMagnitude < 0.04f) return false;
            dir.Normalize();
            Vector3 n = Vector3.Cross(Vector3.up, dir);   // to the machine's right
            float half = (jack ? 1.0f : 1.5f) * 0.5f + DetourSideMargin;

            if (Time.unscaledTime - s_obstacleCacheAt > 1f)
            {
                s_obstacleCacheAt = Time.unscaledTime;
                s_obstacleCache = UnityEngine.Object.FindObjectsByType<NavMeshObstacle>();
            }
            foreach (var o in s_obstacleCache)
            {
                if (o == null || !o.enabled || o.carving || o.shape != NavMeshObstacleShape.Box || o.transform.IsChildOf(machine)) continue;
                var owner = o.GetComponentInParent<EquipmentBattery>();
                if (owner == null || owner.transform == machine || done.Contains(owner.transform)) continue;

                Vector3 c = o.transform.TransformPoint(o.center); c.y = p.y;
                Vector3 to = c - p;
                float f = Vector3.Dot(to, dir), l = Vector3.Dot(to, n);
                Vector3 sc = o.transform.lossyScale;
                Vector3 ax = o.transform.right; ax.y = 0f; Vector3 az = o.transform.forward; az.y = 0f;
                ax.Normalize(); az.Normalize();
                float hx = o.size.x * 0.5f * Mathf.Abs(sc.x), hz = o.size.z * 0.5f * Mathf.Abs(sc.z);
                float extN = Mathf.Abs(Vector3.Dot(ax, n)) * hx + Mathf.Abs(Vector3.Dot(az, n)) * hz;
                float extD = Mathf.Abs(Vector3.Dot(ax, dir)) * hx + Mathf.Abs(Vector3.Dot(az, dir)) * hz;
                if (f < -extD || f - extD > DetourLookAhead) continue;      // behind us, or too far ahead to matter yet
                if (Mathf.Abs(l) > extN + half + 0.3f) continue;            // the path already clears it by a wide margin

                // Where this machine's CENTRE would pass on each side of the box, level with the box's middle.
                Vector3 right = c + n * (extN + half + 0.05f), left = c - n * (extN + half + 0.05f);
                bool rightOk = StandsOnMesh(right, filter), leftOk = StandsOnMesh(left, filter);
                // The path passes on the side AWAY from the box centre (l > 0 = box on the right = path on its left).
                bool pathOnLeft = l > 0f;
                bool pathSideOk = pathOnLeft ? leftOk : rightOk;
                bool otherSideOk = pathOnLeft ? rightOk : leftOk;
                if (pathSideOk || !otherSideOk) continue;   // room where it already goes, or nowhere better: leave it to the avoidance

                Vector3 side = pathOnLeft ? n : -n;          // toward the open side
                float off = extN + half + 0.05f;
                Vector3 w1 = c + side * off - dir * (extD + 0.6f);
                Vector3 w2 = c + side * off + dir * (extD + 0.6f);
                if (!StandsOnMesh(w1, filter, 0.5f) || !StandsOnMesh(w2, filter, 0.5f)) continue;
                outPts.Clear();
                outPts.Enqueue(SnapToMesh(w1, p.y, filter));
                outPts.Enqueue(SnapToMesh(w2, p.y, filter));
                done.Add(owner.transform);
                Debug.Log($"[MheTravel] '{machine.name}' would have to squeeze past '{owner.name}' with no room on that side - taking the open side instead.");
                return true;
            }
            return false;
        }

        private static bool StandsOnMesh(Vector3 pt, NavMeshQueryFilter filter, float tol = 0.25f)
        {
            if (!NavMesh.SamplePosition(pt, out var h, tol, filter)) return false;
            return new Vector2(h.position.x - pt.x, h.position.z - pt.z).magnitude <= tol;
        }

        private static Vector3 SnapToMesh(Vector3 pt, float y, NavMeshQueryFilter filter)
        {
            if (NavMesh.SamplePosition(pt, out var h, 0.6f, filter)) return new Vector3(h.position.x, y, h.position.z);
            return new Vector3(pt.x, y, pt.z);
        }

        /// <summary>True while a <see cref="Leg"/> owns this machine's agent: anything that parks / idles / disables the agent must wait.</summary>
        public static bool IsTravelling(Component c) => c != null && s_active.ContainsKey(c.transform);

        /// <summary>Whoever stops its own driving coroutine by force (StopCoroutine, StopAllCoroutines, switched off) MUST call this right after:
        /// Unity then never runs the leg's own cleanup, so the machine counted as "travelling" until its next leg ended and kept that leg's settings
        /// (2026-12-27: 19 false "two legs at once" in block 46, and a selector waiting 3 s for a drive that no longer existed). Only ends a leg that
        /// <paramref name="driver"/> itself started. True = there was one.</summary>
        public static bool ForceEnd(Component machine, Component driver)
        {
            if (machine == null || !s_active.TryGetValue(machine.transform, out var run) || !ReferenceEquals(run.Driver, driver)) return false;
            Release(machine.transform, run);
            return true;
        }

        /// <summary>The end of a leg: flag down, the machine's own settings back. Does nothing for a leg that a newer one took the machine from.</summary>
        private static void Release(Transform machine, Run run)
        {
            if (run.Ended) return;
            run.Ended = true;
            if (!s_active.TryGetValue(machine, out var now) || now != run) return;
            s_active.Remove(machine);
            ClearHeldBy(machine);
            if (machine == null) return;
            var agent = machine.GetComponent<NavMeshAgent>();
            var nav = machine.GetComponent<AiNavigation>();
            if (agent != null)
            {
                agent.speed = run.Speed;
                agent.stoppingDistance = run.Stopping;
                agent.radius = run.Radius;
                if (agent.enabled && agent.isOnNavMesh) { agent.isStopped = true; agent.ResetPath(); }
                agent.enabled = false;
            }
            if (nav != null) { nav.DriverOwnsMovement = false; nav.enabled = run.NavWas; }
        }

        /// <param name="driver">The component whose coroutine this leg runs in; needed for <see cref="ForceEnd"/>.</param>
        public static IEnumerator Leg(Transform machine, Vector3 target, string phase, Action<bool> onDone, float arrive = DefaultArrive, Func<bool> abort = null, Component driver = null)
        {
            if (machine == null) { onDone?.Invoke(false); yield break; }
            var agent = machine.GetComponent<NavMeshAgent>();
            var nav = machine.GetComponent<AiNavigation>();
            if (agent == null)
            {
                Debug.LogError($"[MheTravel] '{machine.name}' {phase}: no NavMeshAgent on this machine.");
                onDone?.Invoke(false);
                yield break;
            }

            // Right after a load the walkable floor is still being built: a leg started then failed at once ("not on the NavMesh") and the resumed
            // putaway was cancelled (2026-12-27). Wait for the floor.
            var floor = new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = NavMesh.AllAreas };
            for (float waited = 0f; machine != null && !NavMeshManager.IsReady && waited < 20f; waited += Time.unscaledDeltaTime)
            {
                if (NavMesh.SamplePosition(machine.position, out _, 2f, floor)) break;
                if (abort != null && abort()) { onDone?.Invoke(false); yield break; }
                yield return null;
            }
            if (machine == null) { onDone?.Invoke(false); yield break; }

            // Two legs steering one agent re-issue each other's destinations every few metres and the machine shuttles back and forth (block 45:
            // a battery trip and a pick run on one jack, OG3500). Each caller must end its leg before another starts; this says when one did not.
            if (s_active.TryGetValue(machine, out var other))
                Debug.LogWarning($"[MheTravel] '{machine.name}' {phase}: another travel leg is already driving this machine - two legs at once.");
            // With two legs the machine wears the other one's settings: its own ones are what that leg noted down.
            var run = other != null
                ? new Run { Driver = driver, NavWas = other.NavWas, Speed = other.Speed, Stopping = other.Stopping, Radius = other.Radius }
                : new Run { Driver = driver, NavWas = nav != null && nav.enabled, Speed = agent.speed, Stopping = agent.stoppingDistance, Radius = agent.radius };
            s_active[machine] = run;
            if (nav != null) { nav.CancelSeekPosition(); nav.DriverOwnsMovement = true; nav.enabled = false; }
            agent.updatePosition = false;
            agent.updateRotation = false;
            agent.avoidancePriority = PriorityFor(machine);
            agent.areaMask = NavMesh.AllAreas;
            // Prefab stoppingDistance is 0.8-1.0 m: the agent halted that far short of every goal while the leg wanted 0.4 m, so legs
            // "stalled 0.9 m short" and failed (2026-11-22). The leg judges arrival itself.
            agent.stoppingDistance = 0f;
            // Pallet jack: a narrower avoidance disc so it can pass a parked jack in a 4 m aisle (see the switches above). Restored in the finally.
            var jackSlot = machine.GetComponent<MHEOperatorSlot>();
            bool jack = jackSlot != null && jackSlot.IsPalletJack;
            if (jack && ShrinkJackRadius) agent.radius = Mathf.Min(run.Radius, JackAvoidanceRadius);
            MheStandingObstacle.Suspend(machine);
            agent.enabled = true;

            bool ok = false;
            try
            {
                // Always re-seat the agent on the machine: while it was off the machine was moved by scripts / other legs, and a re-enabled
                // agent keeps its OLD internal position (isOnNavMesh is true there), which made every path from it PathInvalid (2026-11-20).
                // A lane mouth another machine is working is closed: wait (standing still) until it is free. Goal-in-zone only; a path
                // that runs into a zone is held below, in the loop.
                float zoneWaitFrom = Time.time;
                bool zoneLogged = false;
                while (machine != null && MheLaneZone.IsInsideForeign(new Vector3(target.x, machine.position.y, target.z), machine)
                       && Time.time - zoneWaitFrom < ZoneWaitMax && !run.Ended && !(abort != null && abort()))
                {
                    if (!zoneLogged) { zoneLogged = true; Debug.Log($"[MheTravel] '{machine.name}' {phase}: goal is in a lane mouth another machine is working - waiting."); }
                    yield return null;
                }
                if (machine == null || run.Ended) { onDone?.Invoke(false); yield break; }

                agent.Warp(machine.position);
                if (!agent.isOnNavMesh)
                {
                    Debug.LogWarning($"[MheTravel] '{machine.name}' {phase}: not on the NavMesh at {machine.position}.");
                }
                else
                {
                    float y = machine.position.y;
                    Vector3 goal = new Vector3(target.x, y, target.z);
                    // Snap to the mesh of THIS agent's type (the plain overload samples agent type 0 = Rat, whose mesh differs from the MHE one:
                    // a goal on the Rat mesh is off the MHE mesh and SetDestination gave PathInvalid, 2026-11-20).
                    var filter = new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = agent.areaMask };
                    // Rack aisles and lane slots have no MHE mesh: the leg ends at the nearest mesh point (the aisle mouth) and the caller's own
                    // precise drive covers the rest, as every old leg did.
                    Vector3 requested = goal;
                    if (NavMesh.SamplePosition(goal, out var hit, 8f, filter)) goal = hit.position;
                    // DIAGNOSTIC (2026-11-26): MHEBoundary kept dragging a jack back from a spot outside the building. Which leg sends it there?
                    if (!MHEBoundary.IsInside(goal))
                        Debug.LogWarning($"[MheTravel] '{machine.name}' {phase}: GOAL OUTSIDE BUILDING - asked for {requested}, snapped to {goal} ({Vector3.Distance(requested, goal):0.0} m), from {machine.position}.");
                    agent.isStopped = false;
                    agent.ResetPath();
                    if (!agent.SetDestination(goal))
                    {
                        Debug.LogWarning($"[MheTravel] '{machine.name}' {phase}: no path to {goal}.");
                    }
                    else
                    {
                        float ran = 0f;   // real seconds this leg has run, pauses left out
                        int reasserts = 0;
                        Vector3 stallPos = machine.position; float stallAt = Time.time; int stallRounds = 0;
                        // NARROW GAP (block 37, 5-door layout): the 1.15 m wall clamp below pushed a jack back out of a 1.3 m gap between a cone and a wall
                        // as fast as the agent moved it in, so it stood pinned for the whole leg (path complete, velocity wanted, no movement). After the
                        // first stall round the clamp relaxes to the mesh's own edge margin (0.55 m); the NavMesh already keeps the agent off the wall.
                        float clampClearance = RackClearance;
                        float zoneHoldSince = -1f, zoneIgnoreUntil = 0f;
                        var pathWatch = new PathWatchState();   // DIAGNOSTIC (2026-12-05, block 41): why do legs stand / flip direction?
                        // OPEN-SIDE DETOUR (Tad, 2026-12-03): where the destination the agent is steering at now (the goal, or a detour point).
                        Vector3 steerGoal = goal;
                        var detourPts = new Queue<Vector3>();
                        float detourSince = 0f, nextDetourScan = 0f;
                        var detoured = new HashSet<Transform>();
                        while (machine != null && ran < TimeoutReal)
                        {
                            yield return null;
                            if (machine == null || run.Ended) break;
                            if (abort != null && abort()) break;
                            if (Time.timeScale <= 0f) continue;   // paused: nothing moves and no path is worked out, so nothing is late either
                            ran += Time.unscaledDeltaTime;
                            // The agent itself got there. A long frame (low fps / fast game speed: a reach truck covers 1-2 m a frame) can step
                            // the agent from outside the arrive radius straight onto the goal, where it consumes its path (hasPath false). The
                            // "lost" check below read that as a cleared path, re-seated the agent one frame BEHIND the machine and re-issued the
                            // destination, until the re-assert limit failed the leg 0.7-2.4 m short (block 74: 134 failures). Arrival is judged
                            // on the agent first, and the machine follows it.
                            if (agent.enabled && agent.isOnNavMesh && !agent.pathPending)
                            {
                                Vector3 an = agent.nextPosition;
                                if (new Vector2(an.x - goal.x, an.z - goal.z).magnitude <= arrive)
                                {
                                    machine.position = new Vector3(an.x, machine.position.y, an.z);
                                    ok = true;
                                    break;
                                }
                            }
                            // Other code sometimes switches this machine's agent off, or clears its path, in the middle of a leg (drive-mode
                            // switches, parking, watchdogs). Put it back and re-issue the destination instead of giving the leg up.
                            bool lost = !agent.enabled || !agent.isOnNavMesh
                                        || (!agent.pathPending && (agent.pathStatus == NavMeshPathStatus.PathInvalid || !agent.hasPath));
                            if (lost)
                            {
                                if (++reasserts > MaxReasserts) break;
                                MheStandingObstacle.Suspend(machine);
                                agent.enabled = true;
                                agent.updatePosition = false;
                                agent.updateRotation = false;
                                agent.Warp(machine.position);
                                agent.isStopped = false;
                                agent.SetDestination(steerGoal);
                                continue;
                            }
                            WatchPath(machine, agent, goal, phase, pathWatch);
                            if (agent.pathPending) continue;

                            // Stop short of a lane mouth another machine is working and wait for it to clear (a machine already inside keeps moving,
                            // so it can drive out). Uses the steering target, which stays valid while the agent is stopped.
                            if (Time.time >= zoneIgnoreUntil)
                            {
                                bool hold = false;
                                Vector3 toward = agent.steeringTarget - machine.position; toward.y = 0f;
                                if (toward.sqrMagnitude > 0.01f && !MheLaneZone.IsInsideForeign(machine.position, machine))
                                    hold = MheLaneZone.IsInsideForeign(machine.position + toward.normalized * ZoneLookAhead, machine);
                                if (hold)
                                {
                                    if (zoneHoldSince < 0f) zoneHoldSince = Time.time;
                                    if (Time.time - zoneHoldSince > ZoneWaitMax) { zoneIgnoreUntil = Time.time + 20f; zoneHoldSince = -1f; }
                                    else
                                    {
                                        agent.isStopped = true;
                                        agent.velocity = Vector3.zero;
                                        stallAt = Time.time; stallPos = machine.position; stallRounds = 0;
                                        continue;
                                    }
                                }
                                else zoneHoldSince = -1f;
                            }
                            if (agent.isStopped) agent.isStopped = false;

                            // A standing machine ahead whose gap to a rack / wall is too tight for this machine on the side the path takes:
                            // go round the OPEN side instead (two points: level with the standing machine's near end, then its far end).
                            if (detourPts.Count == 0 && ran >= nextDetourScan)
                            {
                                nextDetourScan = ran + 0.3f;
                                if (TryOpenSideDetour(machine, agent, jack, filter, detoured, detourPts))
                                {
                                    detourSince = ran;
                                    steerGoal = detourPts.Dequeue();
                                    agent.SetDestination(steerGoal);
                                }
                            }
                            if (steerGoal != goal)
                            {
                                bool reached = new Vector2(machine.position.x - steerGoal.x, machine.position.z - steerGoal.z).magnitude < 0.8f;
                                if (reached || ran - detourSince > DetourMaxReal)
                                {
                                    steerGoal = (reached && detourPts.Count > 0) ? detourPts.Dequeue() : goal;
                                    if (steerGoal == goal) detourPts.Clear();
                                    detourSince = ran;
                                    agent.SetDestination(steerGoal);
                                }
                            }

                            float mult = EquipmentBattery.SpeedMultiplierFor(machine);
                            agent.speed = run.Speed * mult;
                            Vector3 next = agent.nextPosition;
                            Vector3 pos = machine.position;
                            Vector3 stepTo = new Vector3(next.x, pos.y, next.z);
                            if (jack)
                            {
                                // Another agent's avoidance can shove this agent far faster than its own speed (4.1 m/s measured against a 1.6 desired):
                                // the machine copies the agent, so it was flung through racks and other machines. Cap the step to the jack's own pace.
                                if (JackStepCap)
                                {
                                    float maxStep = Mathf.Max(agent.speed, 0.5f) * JackStepCapFactor * Time.deltaTime;
                                    Vector3 d = stepTo - pos; d.y = 0f;
                                    if (d.magnitude > maxStep) stepTo = pos + d.normalized * maxStep;
                                }
                                // Machines never drive through other machines (Tad's rule): a step that closes on another machine's outline waits.
                                if (JackKeepClear && jackSlot != null &&
                                    MachineClearance.VehicleSpacingBlocked(jackSlot, stepTo, machine.rotation, JackClearance, out _))
                                    stepTo = pos;
                                if ((stepTo - new Vector3(next.x, pos.y, next.z)).sqrMagnitude > 1e-6f)
                                    agent.nextPosition = new Vector3(stepTo.x, next.y, stepTo.z);   // the agent stays with the machine, it does not keep pushing
                            }
                            machine.position = stepTo;
                            // Keep the centre RackClearance off racks / walls (agents hug rack legs). Near the goal the caller's own precise
                            // drive takes over, so a goal close to a rack is not fought.
                            if (new Vector2(machine.position.x - goal.x, machine.position.z - goal.z).sqrMagnitude > GoalNoClampMeters * GoalNoClampMeters)
                            {
                                Vector3 pushed = MachineClearance.KeepOffSolids(machine.position, clampClearance);
                                if ((pushed - machine.position).sqrMagnitude > 1e-6f)
                                {
                                    machine.position = pushed;
                                    agent.nextPosition = pushed;
                                }
                            }
                            Vector3 want = agent.desiredVelocity; want.y = 0f;
                            if (jack && JackFaceThePath && want.sqrMagnitude > 0.01f)
                            {
                                // The avoidance velocity swings 40-60 degrees off the path when neighbours crowd a jack in an aisle, and the body followed
                                // it ("spun round"); a 4 m body slewed across a 4 m aisle blocks everyone. Face the path.
                                Vector3 steer = agent.steeringTarget - machine.position; steer.y = 0f;
                                if (steer.sqrMagnitude > 0.01f && Vector3.Angle(want, steer) > JackFacePathDeg) want = steer;
                            }
                            if (want.sqrMagnitude > 0.01f)
                                machine.rotation = Quaternion.RotateTowards(machine.rotation, Quaternion.LookRotation(want),
                                                                            TurnDegPerSec * mult * Time.deltaTime);

                            float left = new Vector2(machine.position.x - goal.x, machine.position.z - goal.z).magnitude;
                            if (left <= arrive || (steerGoal == goal && agent.remainingDistance <= arrive)) { ok = true; break; }
                            if (agent.pathStatus == NavMeshPathStatus.PathPartial && !agent.hasPath) break;

                            // Stall watchdog (game time, so a paused game never trips it).
                            if ((machine.position - stallPos).sqrMagnitude > StallMoveMeters * StallMoveMeters) { stallPos = machine.position; stallAt = Time.time; stallRounds = 0; ClearHeldBy(machine); }
                            else if (Time.time - stallAt >= StallSeconds)
                            {
                                stallAt = Time.time;
                                if (jack && clampClearance > NarrowGapClearance)
                                {
                                    clampClearance = NarrowGapClearance;
                                    Debug.Log($"[MheTravel] '{machine.name}' {phase}: stalled {StallSeconds:0} s with the wall clamp on - relaxing it to {NarrowGapClearance:0.00} m and trying again (narrow gap).");
                                }
                                NoteHeldBy(machine, agent);   // a standing machine in the way is asked to make way (EquipmentBattery make-way rule)
                                if (++stallRounds >= StallGiveUpRounds)
                                {
                                    // Stopped within a metre of the goal (block 80: a jack 0.9 m from its bay anchor, path complete, never moved):
                                    // the caller's own precise drive finishes the approach anyway, so this is an arrival, not a failure.
                                    if (left <= NearGoalAccept)
                                    {
                                        Debug.Log($"[MheTravel] '{machine.name}' {phase}: stalled {left:0.0} m short of {goal} - close enough, accepted as arrived. {Surroundings(machine, agent)}");
                                        ok = true;
                                        break;
                                    }
                                    Debug.LogWarning($"[MheTravel] '{machine.name}' {phase}: stalled {StallSeconds * StallGiveUpRounds:0} s, {left:0.0} m short of {goal} - giving the leg up. {PathState(agent)} {Surroundings(machine, agent)}");
                                    break;
                                }
                                // A jack keeps its stable priority: the random re-roll made the stalled one the pusher that shoved the jack in front.
                                agent.avoidancePriority = jack && JackStablePriority
                                    ? PriorityFor(machine)
                                    : Mathf.Clamp(PriorityFor(machine) + UnityEngine.Random.Range(-6, 7), 1, 99);
                                agent.ResetPath();
                                agent.SetDestination(steerGoal);
                            }
                        }
                        if (!ok && machine != null && !run.Ended && !(abort != null && abort())/* broken off on purpose is not a fault */)
                        {
                            var diag = new NavMeshPath();
                            var filt = new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = NavMesh.AllAreas };
                            bool startOn = NavMesh.SamplePosition(machine.position, out var sh, 1.5f, filt);
                            NavMesh.CalculatePath(startOn ? sh.position : machine.position, goal, filt, diag);
                            Debug.LogWarning($"[MheTravel] '{machine.name}' {phase}: did not arrive (status {agent.pathStatus}) from {machine.position} to {goal}; " +
                                             $"start on mesh: {startOn}, a static query says {diag.status}, agent.CalculatePath says {(agent.enabled && agent.isOnNavMesh ? AgentCalc(agent, goal) : "n/a")}, agent pos {agent.nextPosition}, destination {agent.destination}, agent on mesh: {agent.isOnNavMesh} enabled: {agent.enabled}.");
                        }
                    }
                }
            }
            finally
            {
                Release(machine, run);
            }
            onDone?.Invoke(ok);
        }

        private sealed class PathWatchState
        {
            public float Len = -1f, NextCheck, NoPathSince = -1f;
            public bool NoPathLogged;
            public Vector3 Head, Pos;
        }
        private static int s_pathLogs;
        private const int PathLogCap = 300;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetPathLogs() { s_pathLogs = 0; }

        private static string PathState(NavMeshAgent agent)
        {
            if (agent == null || !agent.enabled || !agent.isOnNavMesh) return "[path: agent off]";
            return $"[path: hasPath {agent.hasPath}, pending {agent.pathPending}, status {agent.pathStatus}, corners {agent.path.corners.Length}, steering {agent.steeringTarget:F1}]";
        }

        private static float PathLength(NavMeshAgent agent)
        {
            var c = agent.path.corners; float len = 0f;
            for (int i = 1; i < c.Length; i++) len += Vector3.Distance(c[i - 1], c[i]);
            return len;
        }

        /// <summary>DIAGNOSTIC (2026-12-05, block 41 / 5-door layout): reach trucks stood 15 s with a complete path and wanted speed, 55-66 m short of
        /// their goal, and a probe truck turned back mid-leg (46 m left, 8 m away). Logs (capped, see PathLogCap) (1) a leg with NO path for over
        /// 2 real seconds and (2) a path FLIP: the route got 12+ m longer than the distance driven explains, or its heading reversed. Each line names
        /// the carving obstacles near the truck (the dynamic suspects) and the machines around it.</summary>
        private static void WatchPath(Transform machine, NavMeshAgent agent, Vector3 goal, string phase, PathWatchState w)
        {
            if (s_pathLogs >= PathLogCap || machine == null || agent == null || !agent.enabled || !agent.isOnNavMesh) return;
            float now = Time.unscaledTime;
            bool noPath = agent.pathPending || !agent.hasPath;
            if (noPath)
            {
                if (w.NoPathSince < 0f) w.NoPathSince = now;
                else if (!w.NoPathLogged && now - w.NoPathSince > 2f)
                {
                    w.NoPathLogged = true; s_pathLogs++;
                    Debug.Log($"[MheTravel] PATH-WATCH '{machine.name}' {phase}: no path for {now - w.NoPathSince:0.0} real s at {machine.position:F1}, goal {goal:F1}, {PathState(agent)}. {NearCarvers(machine.position)} {DescribeNeighbours(machine)}");
                }
                return;
            }
            w.NoPathSince = -1f; w.NoPathLogged = false;
            if (now < w.NextCheck) return;
            w.NextCheck = now + 0.5f;
            float len = PathLength(agent);
            Vector3 head = agent.steeringTarget - machine.position; head.y = 0f;
            if (w.Len >= 0f)
            {
                float moved = Vector3.Distance(machine.position, w.Pos);
                float jump = len - (w.Len - moved);
                bool reversed = head.sqrMagnitude > 1f && w.Head.sqrMagnitude > 1f && Vector3.Dot(head.normalized, w.Head.normalized) < -0.3f;
                if (jump > 12f || reversed)
                {
                    s_pathLogs++;
                    Vector3 flat = goal - machine.position; flat.y = 0f;
                    Debug.Log($"[MheTravel] PATH-WATCH '{machine.name}' {phase}: PATH FLIP at {machine.position:F1}: route {w.Len:0.0} m -> {len:0.0} m after driving {moved:0.0} m (+{jump:0.0} m), " +
                                     $"heading {(reversed ? "REVERSED" : "same way")}, straight to goal {flat.magnitude:0.0} m, steering {agent.steeringTarget:F1}. {NearCarvers(machine.position)} {DescribeNeighbours(machine)}");
                }
            }
            w.Len = len; w.Head = head; w.Pos = machine.position;
        }

        /// <summary>Carving obstacles within 7 m, counted by name (events only: the full scan is not cheap).</summary>
        private static string NearCarvers(Vector3 at)
        {
            var counts = new Dictionary<string, int>();
            foreach (var ob in UnityEngine.Object.FindObjectsByType<NavMeshObstacle>())
            {
                if (ob == null || !ob.enabled || !ob.carving) continue;
                Vector3 d = ob.transform.position - at; d.y = 0f;
                if (d.magnitude > 7f) continue;
                string n = ob.name.Replace("(Clone)", "");
                counts[n] = counts.TryGetValue(n, out int c) ? c + 1 : 1;
            }
            if (counts.Count == 0) return "carving within 7 m: none.";
            var sb = new System.Text.StringBuilder("carving within 7 m:");
            foreach (var kv in counts) sb.Append($" {kv.Key} x{kv.Value}");
            return sb.Append('.').ToString();
        }

        /// <summary>DIAGNOSTIC (2026-12-04, block 39): every other machine within 8 m of this one - where it is, whether it is working, held,
        /// and whether its agent is on - so a "made no progress" handoff says who was in the way.</summary>
        public static string DescribeNeighbours(Transform machine)
        {
            var sb = new System.Text.StringBuilder();
            if (machine == null) return "";
            sb.Append($"at {machine.position:F1} facing {machine.eulerAngles.y:0} deg, in aisle: {AisleFlow.IsInAisle(machine.position)}; machines within 8 m:");
            int n = 0;
            var all = EquipmentBattery.All;
            for (int i = 0; i < all.Count; i++)
            {
                var b = all[i];
                if (b == null || b.transform == machine) continue;
                Vector3 d = b.BodyCentre - machine.position; d.y = 0f;
                if (d.magnitude > 8f) continue;
                bool held = s_lastHeld.TryGetValue(b.transform, out _);
                sb.Append($" [{(b.Slot != null && b.Slot.IsPalletJack ? "jack" : "other")} {d.magnitude:0.0} m at {b.BodyCentre:F1}, yaw {b.transform.eulerAngles.y:0}, busy {b.IsBusy}, travelling {IsTravelling(b.transform)}, holding-up-someone {IsHoldingUp(b.transform, 1f)}]");
                if (++n >= 6) break;
            }
            if (n == 0) sb.Append(" none");
            return sb.ToString();
        }

        /// <summary>What is around a stalled machine: its agent's own state, other agents and obstacles within 4 m (so the next stall says WHY).</summary>
        private static string Surroundings(Transform machine, NavMeshAgent agent)
        {
            var sb = new System.Text.StringBuilder();
            try
            {
                sb.Append($"[vel {agent.velocity.magnitude:0.00}, want {agent.desiredVelocity.magnitude:0.00}, stopped {agent.isStopped}, prio {agent.avoidancePriority}, r {agent.radius:0.00}] near:");
                Vector3 p = machine.position;
                int n = 0;
                foreach (var a in UnityEngine.Object.FindObjectsByType<NavMeshAgent>())
                {
                    if (a == null || a == agent || n >= 6) continue;
                    float d = new Vector2(a.transform.position.x - p.x, a.transform.position.z - p.z).magnitude;
                    if (d > 4f) continue;
                    sb.Append($" agent {a.name}({(a.enabled ? "on" : "off")}) {d:0.0}m r{a.radius:0.00};"); n++;
                }
                foreach (var o in UnityEngine.Object.FindObjectsByType<NavMeshObstacle>())
                {
                    if (o == null || !o.enabled || n >= 10 || o.transform.IsChildOf(machine)) continue;
                    Vector3 c = o.transform.TransformPoint(o.center);
                    float d = new Vector2(c.x - p.x, c.z - p.z).magnitude;
                    if (d > 3f || o.carving) continue;   // carving obstacles are already in the mesh; list the ones agents merely avoid
                    sb.Append($" obstacle {o.name} {d:0.0}m {o.size.x:0.0}x{o.size.z:0.0};"); n++;
                }
                if (n == 0) sb.Append(" nothing");
            }
            catch (System.Exception e) { sb.Append(" (diagnostic failed: " + e.Message + ")"); }
            return sb.ToString();
        }

        private static string AgentCalc(NavMeshAgent a, Vector3 g) { var p = new NavMeshPath(); bool r = a.CalculatePath(g, p); return r + "/" + p.status; }

        /// <summary>Turn on the spot to face <paramref name="dir"/> (flat). No collision test: a turn in place is the caller's choice.</summary>
        public static IEnumerator Turn(Transform machine, Vector3 dir, float degPerSec = TurnDegPerSec)
        {
            dir.y = 0f;
            if (machine == null || dir.sqrMagnitude < 0.0001f) yield break;
            Quaternion want = Quaternion.LookRotation(dir.normalized);
            // MheClipGuard undoes a turn that would swing the outline into another machine, so a blocked turn makes no progress: give it
            // a limit (game seconds) and leave the machine as it stands rather than snapping it into the other machine.
            float startedAt = Time.time;
            // JACK YIELD (2026-12-03, block 29: Kenneth's turn at the lane 1A pivot was held by another jack within 0.25 m for 15 s, then the
            // jack stood until the watchdog fired). A pallet jack whose turn has been blocked by another machine for a few seconds backs
            // (or drives) 1 m straight along its own axis, away from that machine, then tries the turn again. The wait is staggered per
            // machine so two jacks blocking each other do not both back off in the same frame. At most twice per turn.
            var turnSlot = machine.GetComponent<MHEOperatorSlot>();
            bool isJack = turnSlot != null && turnSlot.IsPalletJack;
            float yieldAfter = 3f + (Mathf.Abs((int)(machine.position.x * 100f + machine.position.z * 37f)) & 3) * 0.75f;
            int yields = 0;
            float stuckSince = -1f;
            while (machine != null && Quaternion.Angle(machine.rotation, want) > 0.5f)
            {
                if (Time.time - startedAt > TurnWaitMax)
                {
                    Debug.LogWarning($"[MheTravel] '{machine.name}': turn did not finish in {TurnWaitMax:0} s (blocked) - leaving it as it stands.");
                    yield break;
                }
                Quaternion before = machine.rotation;
                machine.rotation = Quaternion.RotateTowards(machine.rotation, want, degPerSec * EquipmentBattery.SpeedMultiplierFor(machine) * Time.deltaTime);
                yield return null;
                if (machine == null) yield break;
                // MheClipGuard (LateUpdate) put the rotation back if the swing would clip another machine: no change = blocked.
                bool noProgress = isJack && Quaternion.Angle(machine.rotation, before) < 0.01f && Quaternion.Angle(machine.rotation, want) > 0.5f;
                if (!noProgress) { stuckSince = -1f; continue; }
                if (stuckSince < 0f) stuckSince = Time.time;
                if (yields >= 2 || Time.time - stuckSince < yieldAfter) continue;
                if (AisleFlow.IsInAisle(machine.position)) continue;   // one-way aisles: a jack never moves backwards in one, it waits
                Quaternion step = Quaternion.RotateTowards(machine.rotation, want, 5f);
                if (!MachineClearance.VehicleSpacingBlocked(turnSlot, machine.position, step, MheClipGuard.Clearance, out var blockedBy) || blockedBy == null) { stuckSince = Time.time; continue; }
                Vector3 away = machine.position - blockedBy.transform.position; away.y = 0f;
                Vector3 axis = machine.forward; axis.y = 0f; axis.Normalize();
                Vector3 dirOut = Vector3.Dot(axis, away) >= 0f ? axis : -axis;
                Debug.Log($"[MheTravel] '{machine.name}': its turn is held by '{blockedBy.name}' - moving 1 m out of the way, then turning again.");
                yields++;
                yield return Straight(machine, machine.position + dirOut * 1.0f, 1.2f);
                stuckSince = -1f;
                startedAt = Time.time;
                if (machine == null) yield break;
            }
            if (machine != null) machine.rotation = want;
        }

        /// <summary>Straight line to <paramref name="target"/> (flat), keeping the heading. For short scripted moves (reverse into a lane).</summary>
        public static IEnumerator Straight(Transform machine, Vector3 target, float speed)
        {
            if (machine == null) yield break;
            // Never slide into another machine (Tad's rule): a step that would close within StraightClearance of one without moving away
            // waits instead. Backing out of a lane with something behind it therefore stops, it does not drive through.
            var slot = machine.GetComponent<MHEOperatorSlot>();
            float blockedSince = -1f;
            int yieldsDone = 0;
            // NO SIDEWAYS SLIDING (Tad, 2026-11-22: reach trucks glided across the floor "as if on ice"): a slide that is neither forwards nor
            // backwards for the machine (more than SlideAxisDeg off both) first turns the machine to face the way it is going, drives, then
            // turns back to the heading it had, so the caller's pose contract still holds. Straight along the machine's own axis (reversing
            // out of a lane, forks-first moves) is untouched.
            Quaternion headingBefore = machine.rotation;
            bool turnedToTravel = false;
            {
                Vector3 first = new Vector3(target.x - machine.position.x, 0f, target.z - machine.position.z);
                if (first.magnitude > 0.6f)
                {
                    Vector3 fwd = machine.forward; fwd.y = 0f;
                    float a = Vector3.Angle(fwd, first);
                    if (a > SlideAxisDeg && 180f - a > SlideAxisDeg)
                    {
                        turnedToTravel = true;
                        yield return Turn(machine, first);
                    }
                }
            }
            while (machine != null)
            {
                Vector3 flat = new Vector3(target.x, machine.position.y, target.z);
                if ((flat - machine.position).magnitude <= 0.03f) { machine.position = flat; break; }
                Vector3 next = Vector3.MoveTowards(machine.position, flat, speed * EquipmentBattery.SpeedMultiplierFor(machine) * Time.deltaTime);
                if (slot != null && MachineClearance.VehicleSpacingBlocked(slot, next, machine.rotation, StraightClearance, out var blocker))
                {
                    if (blockedSince < 0f) blockedSince = Time.time;
                    // JACK YIELD, straight moves (2026-12-03, block 30: two jacks held each other in the low end of aisle 2, one waited the full
                    // 18 s and then stood until the watchdog fired). A jack blocked for a few seconds (staggered per machine so the pair does
                    // not both back off in one frame) moves up to 1.5 m the other way along its own axis, away from the blocker, then tries
                    // again. At most twice per move; a move that is still blocked after that gives up as before.
                    if (slot.IsPalletJack && blocker != null && yieldsDone < 2 && !AisleFlow.IsInAisle(machine.position) &&
                        Time.time - blockedSince > 3f + (Mathf.Abs((int)(machine.position.x * 100f + machine.position.z * 37f)) & 3) * 0.75f)
                    {
                        Vector3 ax = machine.forward; ax.y = 0f; ax.Normalize();
                        Vector3 away = machine.position - blocker.transform.position; away.y = 0f;
                        Vector3 outDir = Vector3.Dot(ax, away) >= 0f ? ax : -ax;
                        Vector3 goal = machine.position + outDir * 1.5f;
                        Debug.Log($"[MheTravel] '{machine.name}': its straight move is held by '{blocker.name}' - backing 1.5 m out of the way, then going on.");
                        yieldsDone++;
                        float yStart = Time.time;
                        while (machine != null && Time.time - yStart < 6f)
                        {
                            Vector3 yFlat = new Vector3(goal.x, machine.position.y, goal.z);
                            if ((yFlat - machine.position).magnitude <= 0.03f) break;
                            Vector3 yNext = Vector3.MoveTowards(machine.position, yFlat, 1.2f * EquipmentBattery.SpeedMultiplierFor(machine) * Time.deltaTime);
                            if (MachineClearance.VehicleSpacingBlocked(slot, yNext, machine.rotation, StraightClearance, out _)) break;
                            machine.position = yNext;
                            yield return null;
                        }
                        blockedSince = Time.time;
                        yield return new WaitForSeconds(0.5f);   // let the other machine through before trying again
                        continue;
                    }
                    if (Time.time - blockedSince > StraightWaitMax)
                    {
                        Debug.LogWarning($"[MheTravel] '{machine.name}': straight move blocked by '{(blocker != null ? blocker.name : "a machine")}' for {StraightWaitMax:0} s - stopping where it stands.");
                        yield break;
                    }
                    yield return null;
                    continue;
                }
                blockedSince = -1f;
                machine.position = next;
                yield return null;
            }
            if (turnedToTravel && machine != null)
                yield return Turn(machine, headingBefore * Vector3.forward);
        }
    }
}
