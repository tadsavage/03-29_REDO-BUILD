using GameCore.Economy;
using GameCore.Services;
using UnityEngine;

/// <summary>
/// The break room's wall clock tells the warehouse's game time (Tad, 2026-12-14): hour, minute and second hands turn about the clock's
/// centre. The hands are separate meshes whose own pivot is not the centre, so each one is turned about a baked axis through the centre
/// instead of about itself. Tools > Break Room > Bake Clock Hands measures the clock in the editor (the model meshes are not readable in a
/// build) and fills the serialized fields.
/// </summary>
public class BreakRoomClock : MonoBehaviour
{
    [System.Serializable]
    public class Hand
    {
        public Transform transform;
        [Tooltip("Where the hand points as modelled, in degrees clockwise from 12 o'clock.")] public float restAngle;
        [HideInInspector] public Vector3 restPos;
        [HideInInspector] public Quaternion restRot = Quaternion.identity;
        [HideInInspector] public Vector3 center;   // the clock centre in this hand's parent space
        [HideInInspector] public Vector3 axis = Vector3.forward;   // the clock face's normal in this hand's parent space (looking along it, 12 is up)
    }

    public Hand hours = new Hand(), minutes = new Hand(), seconds = new Hand();
    [SerializeField, HideInInspector] private bool _baked;

    private SimulationTimeService _clock;
    private float _nextLookup;

    public bool Baked => _baked;
    public void MarkBaked() { _baked = true; }

    private void OnEnable()
    {
        // The rest pose is what the prefab ships with: remember it once so a re-enable never drifts.
        Capture(hours); Capture(minutes); Capture(seconds);
    }

    private static void Capture(Hand h)
    {
        if (h == null || h.transform == null) return;
        h.restPos = h.transform.localPosition;
        h.restRot = h.transform.localRotation;
    }

    private void LateUpdate()
    {
        if (!_baked) return;
        if (_clock == null)
        {
            if (Time.unscaledTime < _nextLookup) return;
            _nextLookup = Time.unscaledTime + 1f;
            ServiceLocator.TryGet(out _clock);
            if (_clock == null) return;
        }

        float frac = Mathf.Clamp01(_clock.FractionOfMinute);
        float min = _clock.Minute + frac;
        float hr = (_clock.Hour % 12) + min / 60f;
        Turn(hours, hr * 30f);
        Turn(minutes, min * 6f);
        Turn(seconds, frac * 360f);
    }

    private static void Turn(Hand h, float clockwiseDegrees)
    {
        if (h == null || h.transform == null) return;
        // Positive angles about the face normal go anticlockwise as the viewer sees it, so a clockwise turn is negative.
        var d = Quaternion.AngleAxis(-(clockwiseDegrees - h.restAngle), h.axis);
        h.transform.localRotation = d * h.restRot;
        h.transform.localPosition = h.center + d * (h.restPos - h.center);
    }
}
