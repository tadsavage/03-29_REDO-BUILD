using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace WoWControls
{
    /// <summary>Spring-arm camera round a character. Turns in Update, before the character moves, so steering has no lag; takes its place in
    /// LateUpdate, after the character moved.</summary>
    [DefaultExecutionOrder(-10)]
    public class WoWCameraController : MonoBehaviour
    {
        [Header("Target")]
        [SerializeField] private Transform target;
        [Tooltip("Above the target's feet: chest or head height.")]
        [SerializeField] private float pivotHeight = 1.6f;

        [Header("Orbit")]
        [Tooltip("Degrees for one pixel of mouse movement.")]
        [SerializeField, Min(0f)] private float lookSensitivity = 0.12f;
        [SerializeField] private bool invertY;
        [SerializeField, Range(-89f, 0f)] private float minPitch = -70f;
        [SerializeField, Range(0f, 89f)] private float maxPitch = 85f;

        [Header("Zoom")]
        [Tooltip("0 = first person.")]
        [SerializeField, Min(0f)] private float minDistance;
        [SerializeField, Min(0f)] private float maxDistance = 40f;
        [SerializeField, Min(0f)] private float startDistance = 8f;
        [SerializeField, Min(0f)] private float zoomPerClick = 1.5f;
        [SerializeField, Min(0.1f)] private float zoomSharpness = 12f;
        [Tooltip("The character is not drawn when the camera is closer than this.")]
        [SerializeField, Min(0f)] private float hideBodyBelow = 0.6f;

        [Header("Collision")]
        [SerializeField] private LayerMask obstacles = Physics.DefaultRaycastLayers;
        [SerializeField, Min(0.01f)] private float collisionRadius = 0.2f;
        [Tooltip("How fast the camera goes back out when the way is clear. It always comes in at once.")]
        [SerializeField, Min(0.1f)] private float returnSharpness = 6f;

        [Tooltip("How fast the camera ducks behind the character when something low (a rack beam, a door frame) cuts it off, and comes back up.")]
        [SerializeField, Min(0.1f)] private float duckSharpness = 9f;

        [Header("Smart follow")]
        [Tooltip("Swing in behind the character while they move by keyboard and no mouse button is held.")]
        public bool smartCameraFollow = true;
        [SerializeField, Min(0.1f)] private float followSharpness = 5f;

        [Header("Time")]
        [Tooltip("Keep working while Time.timeScale is 0.")]
        [SerializeField] private bool useUnscaledTime = true;

        private readonly RaycastHit[] _hits = new RaycastHit[32];
        private ICharacterMotor _motor;
        private Renderer[] _body;
        private bool _bodyHidden;
        /// <summary>The body's renderers while they are not drawn (first person), else null. A mirror draws them anyway.</summary>
        public Renderer[] HiddenBody => _bodyHidden ? _body : null;
        private float _yaw, _pitch = 15f, _wanted, _zoom, _distance;
        private bool _held, _skipLook, _warpAgain, _squeezed, _ducked;
        private float _duck;                         // degrees the camera is flatter than the player asked for
        private System.Func<float, float> _freeAt;   // for WoWMoveRules.ClearPitch, made once
        private Vector3 _pivot;
        private Vector2 _cursorAt;
        private CursorLockMode _lockBefore;
        private bool _visibleBefore;

        /// <summary>Who turns this camera. Found on this object, then on the target, when not set.</summary>
        public ICameraInput InputSource { get; set; }
        /// <summary>World yaw in degrees.</summary>
        public float Yaw => _yaw;
        public float Pitch => _pitch;
        /// <summary>From the pivot to where the camera is now.</summary>
        public float Distance => _distance;
        public Transform Target => target;
        /// <summary>How far back the player has zoomed, whether or not something is in the way.</summary>
        public float WantedDistance => _wanted;
        public float PivotHeight { get => pivotHeight; set => pivotHeight = value; }
        /// <summary>Metres the character's head is down now (ducking): what the camera looks at goes down with it.</summary>
        public float PivotDrop { get; set; }
        /// <summary>A mouse button is turning the camera now.</summary>
        public bool IsTurning => _held;

        private void OnEnable()
        {
            _wanted = _zoom = _distance = Mathf.Clamp(startDistance, minDistance, maxDistance);
            if (target != null) SetTarget(target);
        }

        private void OnDisable()
        {
            ReleaseCursor();
            HideBody(false);
        }

        private void OnApplicationFocus(bool focused) { if (!focused) ReleaseCursor(); }

        /// <summary>Follow this character, starting behind them.</summary>
        /// <param name="body">What is drawn of them, hidden in first person; the target's own children when not given.</param>
        public void SetTarget(Transform newTarget, GameObject body = null)
        {
            HideBody(false);
            target = newTarget;
            _motor = target != null ? target.GetComponent<ICharacterMotor>() : null;
            _body = body != null ? body.GetComponentsInChildren<Renderer>(true) : target != null ? target.GetComponentsInChildren<Renderer>(true) : null;
            if (target == null) return;
            InputSource ??= GetComponent<ICameraInput>() ?? target.GetComponent<ICameraInput>();
            _yaw = target.eulerAngles.y;
        }

        /// <summary>Puts the camera somewhere on its orbit at once.</summary>
        public void Place(float yaw, float pitch, float distance)
        {
            _yaw = Mathf.Repeat(yaw, 360f);
            _pitch = Mathf.Clamp(pitch, minPitch, maxPitch);
            _wanted = _zoom = _distance = Mathf.Clamp(distance, minDistance, maxDistance);
            _duck = 0f;
            _ducked = false;
        }

        private float Delta => Mathf.Min(useUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime, 0.1f);

        private void Update()
        {
            if (_warpAgain) { _warpAgain = false; Mouse.current?.WarpCursorPosition(_cursorAt); }     // some platforms centre the cursor a frame after unlocking
            if (target == null || InputSource == null) return;
            var command = InputSource.ReadCamera();
            bool held = command.FreeLook || command.Steer;
            if (held) HoldCursor(); else ReleaseCursor();
            if (held && !_skipLook)
            {
                _yaw = Mathf.Repeat(_yaw + command.Look.x * lookSensitivity, 360f);
                _pitch = Mathf.Clamp(_pitch + command.Look.y * lookSensitivity * (invertY ? 1f : -1f), minPitch, maxPitch);
            }
            _skipLook = false;
            _wanted = Mathf.Clamp(_wanted - command.Zoom * zoomPerClick, minDistance, maxDistance);
        }

        private void LateUpdate()
        {
            if (target == null) return;
            float dt = Delta;
            if (smartCameraFollow && !_held && _motor != null && _motor.IsMovingByKeyboard)
                _yaw = Mathf.Repeat(Mathf.LerpAngle(_yaw, _motor.Yaw, WoWMoveRules.Damp(followSharpness, dt)), 360f);

            _zoom = Mathf.Lerp(_zoom, _wanted, WoWMoveRules.Damp(zoomSharpness, dt));
            if (Mathf.Abs(_zoom - _wanted) < 0.01f) _zoom = _wanted;

            Vector3 pivot = _pivot = target.position + Vector3.up * (pivotHeight - PivotDrop);
            // Under something low the camera ducks as well, or it would be pushed into the character's head (2026-12-28).
            _freeAt ??= pitch => FreeDistance(_pivot, Quaternion.Euler(pitch, _yaw, 0f) * Vector3.back, _zoom);
            float clear = WoWMoveRules.ClearPitch(_pitch, _zoom, _ducked, _freeAt, out float free);
            _ducked = clear < _pitch;
            _duck = Mathf.Lerp(_duck, _pitch - clear, WoWMoveRules.Damp(duckSharpness, dt));
            if (!_ducked && _duck < 0.05f) _duck = 0f;
            var rotation = Quaternion.Euler(_pitch - _duck, _yaw, 0f);
            // In at once, or it would look through the wall; out again gently. Plain zooming is already smooth and is not slowed twice.
            if (free < _zoom) _squeezed = true;
            _distance = !_squeezed || free <= _distance ? free : Mathf.Min(free, Mathf.Lerp(_distance, free, WoWMoveRules.Damp(returnSharpness, dt)) + 0.001f);
            if (_distance >= _zoom - 0.01f) _squeezed = false;
            transform.SetPositionAndRotation(pivot + rotation * Vector3.back * _distance, rotation);
            HideBody(_distance < hideBodyBelow);
        }

        /// <summary>How far the camera can go back before it touches something that is not the character.</summary>
        private float FreeDistance(Vector3 pivot, Vector3 back, float wanted)
        {
            if (wanted <= 0f) return 0f;
            var physics = target.gameObject.scene.GetPhysicsScene();      // the character may live in a physics scene of their own
            float free = wanted;
            int n = physics.SphereCast(pivot, collisionRadius, back, _hits, wanted, obstacles, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
                if (_hits[i].distance > 0f && !IsOwn(_hits[i].collider)) free = Mathf.Min(free, _hits[i].distance);
            // The ball says nothing useful about what it already touches at the start: a thin ray does.
            n = physics.Raycast(pivot, back, _hits, wanted + collisionRadius, obstacles, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
                if (!IsOwn(_hits[i].collider)) free = Mathf.Min(free, Mathf.Max(0f, _hits[i].distance - collisionRadius));
            return free;
        }

        /// <summary>Optional extra root ignored by camera collision (e.g. the reach truck cage while driving it).</summary>
        public Transform ExtraIgnore { get; set; }

        private bool IsOwn(Collider c) => c.transform.IsChildOf(target) || (ExtraIgnore != null && c.transform.IsChildOf(ExtraIgnore));

        private void HideBody(bool hide)
        {
            if (_body == null || hide == _bodyHidden) return;
            _bodyHidden = hide;
            foreach (var r in _body) if (r != null) r.forceRenderingOff = hide;
        }

        private void HoldCursor()
        {
            if (_held) return;
            _held = true;
            _skipLook = true;      // locking moves the cursor: that is not the player's hand
            _cursorAt = Mouse.current != null ? Mouse.current.position.ReadValue() : Vector2.zero;
            _lockBefore = Cursor.lockState;
            _visibleBefore = Cursor.visible;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        private void ReleaseCursor()
        {
            if (!_held) return;
            _held = false;
            Cursor.lockState = _lockBefore;
            Cursor.visible = _visibleBefore;
            Mouse.current?.WarpCursorPosition(_cursorAt);
            _warpAgain = true;
        }
    }
}
