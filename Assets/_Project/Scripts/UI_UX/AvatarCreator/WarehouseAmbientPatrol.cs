using System;
using UnityEngine;

/// <summary>Life behind the pedestal: each one crosses from left to right, waits off-screen, comes back, waits, and so on for ever.</summary>
public class WarehouseAmbientPatrol : MonoBehaviour
{
    [Serializable]
    public class Walker
    {
        [Tooltip("What moves. Empty = a crew member is made from the avatar parts.")]
        public Transform body;
        public string gender = "male";
        public int seed = 1;
        public float lane = 7f;             // metres behind the pedestal
        public float speed = 1.3f;          // metres per second
        public float startAfter;            // seconds before the first crossing
    }

    [SerializeField] private Walker[] _walkers = Array.Empty<Walker>();
    [Tooltip("Metres left and right of the middle where nobody can see them any more.")]
    [SerializeField] private float _offScreen = 11f;
    [SerializeField] private float _waitSeconds = 10f;
    [SerializeField] private RuntimeAnimatorController _walkAnimator;

    private static readonly int SpeedParam = Animator.StringToHash("Speed");
    private float _time;

    private void Start()
    {
        foreach (var w in _walkers)
        {
            if (w.body == null) w.body = MakeWorker(w);
            if (w.body != null) Place(w);
        }
    }

    private void Update()
    {
        _time += Mathf.Min(Time.unscaledDeltaTime, 0.1f);
        foreach (var w in _walkers) if (w.body != null) Place(w);
    }

    private void Place(Walker w)
    {
        At(_time - w.startAfter, _offScreen, w.speed, _waitSeconds, out float x, out bool right, out bool moving);
        w.body.localPosition = new Vector3(x, 0f, w.lane);
        w.body.localRotation = Quaternion.Euler(0f, right ? 90f : -90f, 0f);
        if (w.body.gameObject.activeSelf != moving) w.body.gameObject.SetActive(moving);
    }

    /// <summary>Where someone is after so many seconds. Before their turn they wait on the left.</summary>
    public static void At(float seconds, float offScreen, float speed, float wait, out float x, out bool right, out bool moving)
    {
        float cross = 2f * offScreen / Mathf.Max(0.01f, speed), leg = cross + wait;
        right = true; moving = false; x = -offScreen;
        if (seconds < 0f) return;
        float t = Mathf.Repeat(seconds, 2f * leg);
        right = t < leg;
        if (!right) t -= leg;
        moving = t < cross;
        float k = Mathf.Clamp01(t / cross);
        x = Mathf.Lerp(right ? -offScreen : offScreen, right ? offScreen : -offScreen, k);
    }

    private Transform MakeWorker(Walker w)
    {
        var lib = ModularAvatarAssembler.LoadLibrary();
        var body = lib != null ? ModularAvatarAssembler.Build(lib, w.gender, w.seed, EmployeeRole.OrderSelector) : null;
        if (body == null) return null;
        body.name = "PatrolWorker";
        body.transform.SetParent(transform, false);
        var animator = body.GetComponent<Animator>();
        if (animator != null && _walkAnimator != null)
        {
            animator.runtimeAnimatorController = _walkAnimator;
            animator.applyRootMotion = false;
            animator.updateMode = AnimatorUpdateMode.UnscaledTime;
            animator.keepAnimatorStateOnDisable = true;
            animator.Rebind();
            animator.SetFloat("StepDirection", 1f);
            animator.SetFloat(SpeedParam, w.speed);
            animator.Update(0.4f);
        }
        return body.transform;
    }
}
