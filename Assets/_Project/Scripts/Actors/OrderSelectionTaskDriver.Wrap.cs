using System.Collections;
using System.Linq;
using UnityEngine;

namespace GameCore.Actors
{
    // Picking done: twice round the pallets with the film, right where the jack stands (2026-12-24).
    public partial class OrderSelectionTaskDriver
    {
        private const float WrapPace = 3.4f, WrapSideOff = 0.95f, WrapCornerCut = 0.7f;   // two laps: 3 to 4 s a pallet

        private IEnumerator WrapPallets()
        {
            float WrapWalkSpeed = WrapPace * SkillEffects.Up((_identity ??= GetComponent<EmployeeIdentity>())?.Record, "sel.wrap_star", 0.25f);
            var todo = _pallets.Where(p => p != null && p.TotalCases > 0 && !p.Wrapped).ToList();
            if (_jack == null || todo.Count == 0) yield break;
            if (_ejectedFromJack || _flatBatteryStop) { foreach (var p in todo) p.Wrapped = true; yield break; }

            Transform me = transform, jack = _jack.transform;
            if (!_offJack)
            {
                yield return StepOut(jack.position + jack.right);
                _offJack = true;
                if (_jack == null) yield break;
            }
            float front = float.MinValue, rear = float.MaxValue;
            void GoRound(Transform t)
            {
                float z = jack.InverseTransformPoint(t.position).z;
                front = Mathf.Max(front, z + 1.0f); rear = Mathf.Min(rear, z - 0.95f);
            }
            foreach (var p in _pallets) if (p != null) GoRound(p.transform);   // also one that has its film already
            if (_spareChep != null) GoRound(_spareChep.transform);
            var loop = WrapShape.Loop(WrapSideOff, front, rear, WrapCornerCut);   // jack space, so it holds if the jack is nudged
            int points = loop.Count;
            Vector3 Point(int i) => jack.TransformPoint(loop[i % points]);
            bool Ok() => _jack != null && !ReturnsRequested && !_ejectedFromJack;

            int first = 0;
            for (int i = 1; i < points; i++) if (PlanarDist(Point(i), me.position) < PlanarDist(Point(first), me.position)) first = i;
            yield return WrapActing.Walk(me, Point(first), WrapWalkSpeed, Ok);

            var film = todo.Select(p => PalletWrap.Put(p.gameObject)).ToArray();
            var start = todo.Select(p => TurnOf(p, me)).ToArray();
            var last = (float[])start.Clone();
            var gone = new float[todo.Count];
            float laps = 0f;
            WrapActing.Walking(me, true);
            for (int leg = 1; leg <= points * 2 && Ok(); )
            {
                // whole legs may fit in one frame at high game speed
                float far = WrapWalkSpeed * Time.deltaTime;
                while (leg <= points * 2)
                {
                    float d0 = PlanarDist(Point(first + leg), me.position);
                    if (d0 > far) { WrapActing.Step(me, Point(first + leg), far / Mathf.Max(Time.deltaTime, 1e-5f)); break; }
                    var at = Point(first + leg); at.y = me.position.y; me.position = at;
                    far -= d0; leg++;
                }
                WrapActing.Hustle(me, WrapWalkSpeed);
                laps = 0f;
                Vector3 near = Vector3.zero; float best = float.MaxValue;
                for (int i = 0; i < todo.Count; i++)
                {
                    if (todo[i] == null) continue;
                    float turn = TurnOf(todo[i], me);
                    gone[i] = Mathf.Max(gone[i], gone[i] + Mathf.DeltaAngle(last[i] * 360f, turn * 360f) / 360f);
                    last[i] = turn;
                    if (film[i] != null) film[i].SetGrow(Mathf.Min(gone[i], 1.99f), start[i], 1f);
                    todo[i].MarkWrapping();
                    laps = Mathf.Max(laps, gone[i]);
                    float d = PlanarDist(todo[i].transform.position, me.position);
                    if (d < best) { best = d; near = todo[i].transform.position; }
                }
                // the hand with the roll, low on the first lap and high on the second
                Vector3 to = near + Vector3.up * Mathf.Lerp(0.5f, 1.5f, laps * 0.5f) - (me.position + Vector3.up * 1.35f);
                WrapArms.For(this).Point(false, () => to);
                yield return null;
            }
            WrapActing.Walking(me, false);
            for (int i = 0; i < todo.Count; i++)
            {
                if (todo[i] == null) continue;
                todo[i].Wrapped = true;
                if (film[i] != null) film[i].SetGrow(2f, 0f, 1f);
            }
        }

        private static float TurnOf(OutboundPalletBuilder p, Transform who) => WrapShape.Turn(p.transform.InverseTransformPoint(who.position));
    }
}
