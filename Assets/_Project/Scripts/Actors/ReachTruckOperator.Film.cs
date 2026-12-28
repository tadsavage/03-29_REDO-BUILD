using System.Collections;
using UnityEngine;

namespace GameCore.Actors
{
    // The film a driver cut off rides along on the truck until a trash can is close (2026-12-24). The work task is closed before any of this starts.
    public partial class ReachTruckOperator
    {
        private const int MaxFilm = 3;
        private const float TossGameMinutes = 8f, ThrowRange = 5f;
        private const int BadCanMinutes = 120;
        private int _film;
        private TrashBin _badCan;        // could not be reached: left alone for a while
        private long _badUntil;
        private GameObject _filmBall;

        private void AddFilm()
        {
            if (!LitterService.Active) return;
            if (_film >= MaxFilm) LitterService.Drop(TrashKind.Plastic, transform.position - transform.forward * 1.5f);   // the oldest falls off
            else _film++;
            ShowFilm();
        }

        private void ShowFilm()
        {
            if (_filmBall == null && _film > 0)
            {
                _filmBall = FilmBall(transform);
                _filmBall.transform.position = _operatorSlot.OperatorAnchor.position + transform.right * 0.55f + Vector3.up * 0.75f;
            }
            if (_filmBall == null) return;
            _filmBall.SetActive(_film > 0);
            _filmBall.transform.localScale = Vector3.one * (0.8f + 0.25f * _film);
        }

        private static GameObject FilmBall(Transform parent)
        {
            var go = new GameObject("Film", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.GetComponent<MeshFilter>().sharedMesh = Resources.Load<Mesh>("Sanitation/LitterFilm");
            go.GetComponent<MeshRenderer>().sharedMaterial = Resources.Load<Material>("Sanitation/Sanitation");
            return go;
        }

        /// <summary>Past a trash can within reach, and in it goes from the seat. One try.</summary>
        private IEnumerator TossFilm()
        {
            var who = _operatorSlot != null ? _operatorSlot.CurrentOperator : null;
            if (_film == 0 || who == null || !LitterService.Active || FindCarriedPallet() != null) yield break;
            var can = TrashBin.NearestCan(transform.position, LitterRules.CanRange);
            if (can != null && can == _badCan && GameWeek.NowMinute < _badUntil) can = null;
            if (can == null)
            {
                float chance = LitterRules.FloorChance(who.Record.morale, TraitEffects.Litter(who.Record));
                for (int i = _film; i > 0; i--)
                    if (Random.value < chance) { LitterService.Drop(TrashKind.Plastic, transform.position - transform.forward * 1.5f); _film--; }
                ShowFilm();
                yield break;
            }

            float until = Time.time + TossGameMinutes / GameClock.MinutesPerSecond;
            Vector3 to = transform.position - can.transform.position; to.y = 0f;
            if (to.magnitude > ThrowRange - 1f)
                yield return RtLeg(can.transform.position + to.normalized * 2f, "trash can", _ => { }, () => can == null || can.Full || Time.time > until);
            if (can == null || can.Full || _operatorSlot.CurrentOperator != who) yield break;
            if (Vector3.Distance(can.transform.position, transform.position) > ThrowRange) { _badCan = can; _badUntil = GameWeek.NowMinute + BadCanMinutes; yield break; }

            var ball = FilmBall(null);
            Destroy(ball, 3f);   // also when the job is torn down halfway
            Vector3 from = who.transform.position + Vector3.up * 1.2f, into = can.transform.position + Vector3.up * 0.9f;
            for (float s = 0f; s < 0.9f && can != null && who != null; s += Time.deltaTime)
            {
                float k = Mathf.Clamp01((s - 0.3f) / 0.6f);
                var aim = into;
                WrapArms.For(who).Point(true, () => aim - from + Vector3.up);
                ball.transform.position = Vector3.Lerp(from, into, k) + Vector3.up * (Mathf.Sin(k * Mathf.PI) * 1.1f);
                yield return null;
            }
            Destroy(ball);
            if (can == null) yield break;
            _film -= can.Take(TrashKind.Plastic, _film);
            ShowFilm();
        }
    }
}
