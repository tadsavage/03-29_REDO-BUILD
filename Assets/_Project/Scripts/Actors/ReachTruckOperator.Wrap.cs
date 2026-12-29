using System.Collections;
using UnityEngine;
using UnityEngine.AI;

namespace GameCore.Actors
{
    // In front of a pick slot, pallet still on the forks: off the truck, one big cut down the film, back on (2026-12-24).
    public partial class ReachTruckOperator
    {
        private const float CutPace = 3f, CutStandOff = 1.15f, CutSeconds = 1.25f;
        private EmployeeIdentity _offForCut;   // off the seat, but still this truck's driver

        private IEnumerator CutWrap(Transform pallet)
        {
            if (pallet == null) yield break;
            if (!PalletWrap.Has(pallet.gameObject)) { PalletWrap.NoteCut(pallet.gameObject); yield break; }
            var who = _operatorSlot != null ? _operatorSlot.CurrentOperator : null;
            if (who == null) { PalletWrap.Cut(pallet.gameObject, transform.position); yield break; }

            float quick = SkillEffects.Up(who.Record, "reach.snip_snip", 0.25f), CutWalkSpeed = CutPace * quick;
            Transform t = who.transform;
            bool Mine() => who != null && pallet != null && _operatorSlot.CurrentOperator == who;
            float floor = transform.position.y;
            Vector3 side = transform.right;
            if (!Standable(pallet.position + side * CutStandOff, ref floor) && Standable(pallet.position - side * CutStandOff, ref floor)) side = -side;
            Vector3 seat = _operatorSlot.OperatorAnchor.position;
            Vector3 down = seat + side * 1.15f; down.y = floor;

            _offForCut = who;
            _operatorSlot.StepOff();
            t.rotation = Quaternion.LookRotation(Flat(t.forward));
            yield return Hop(t, down, Mine);
            yield return WrapActing.Walk(t, pallet.position + side * CutStandOff, CutWalkSpeed, Mine);
            if (Mine()) yield return WrapActing.Face(t, pallet.position - t.position, Mine);

            bool cut = false;
            for (float s = 0f; s < CutSeconds && Mine(); s += Time.deltaTime * quick)
            {
                // up high, one long sweep down to the bottom of the load, then let go
                float lift = s < 0.35f ? Mathf.Lerp(-30f, 68f, Mathf.SmoothStep(0f, 1f, s / 0.35f)) : Mathf.Lerp(68f, -58f, Mathf.SmoothStep(0f, 1f, (s - 0.35f) / 0.65f));
                WrapArms.For(who).Point(true, () => Quaternion.AngleAxis(-lift, t.right) * t.forward);
                if (!cut && s > 0.65f) { cut = true; PalletWrap.Cut(pallet.gameObject, t.position); AddFilm(); }
                yield return null;
            }
            if (!cut && pallet != null) { PalletWrap.Cut(pallet.gameObject, transform.position); AddFilm(); }

            if (Mine()) yield return WrapActing.Walk(t, down, CutWalkSpeed, Mine);
            if (Mine()) yield return Hop(t, _operatorSlot.OperatorAnchor.position, Mine);
            BackInSeat();
        }

        /// <summary>Also called when a job is torn down while the driver stands beside the truck.</summary>
        private void BackInSeat()
        {
            var who = _offForCut;
            _offForCut = null;
            if (who != null && _operatorSlot != null && _operatorSlot.CurrentOperator == who) { WrapActing.Walking(who.transform, false); _operatorSlot.StepOn(); }
        }

        private static IEnumerator Hop(Transform who, Vector3 to, System.Func<bool> ok)
        {
            Vector3 from = who.position;
            for (float k = 0f; k < 1f && ok(); )
            {
                k = Mathf.Min(1f, k + Time.deltaTime / 0.3f);
                who.position = Vector3.Lerp(from, to, k);
                yield return null;
            }
        }

        private static bool Standable(Vector3 at, ref float floor)
        {
            at.y = floor;
            if (!NavMesh.SamplePosition(at, out var hit, 0.6f, NavMesh.AllAreas)) return false;
            if (new Vector2(hit.position.x - at.x, hit.position.z - at.z).magnitude > 0.25f) return false;
            floor = hit.position.y;
            return true;
        }
    }
}
