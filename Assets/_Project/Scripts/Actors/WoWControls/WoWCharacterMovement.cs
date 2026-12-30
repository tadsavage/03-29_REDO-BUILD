using UnityEngine;

namespace WoWControls
{
    /// <summary>Moves a CharacterController by <see cref="CharacterCommand"/>s. It never looks at a key or a camera: give it any
    /// <see cref="ICharacterInput"/> (player or AI), or call <see cref="Step"/> yourself with this component disabled.</summary>
    [RequireComponent(typeof(CharacterController))]
    public class WoWCharacterMovement : MonoBehaviour, ICharacterMotor
    {
        [Header("Speed")]
        [Tooltip("Running forward or sideways, metres a second.")]
        [SerializeField, Min(0f)] private float baseRunSpeed = 7f;
        [SerializeField, Range(0f, 1f)] private float walkMultiplier = 0.357f;
        [SerializeField, Range(0f, 1f)] private float backpedalMultiplier = 0.5f;

        [Header("Turning")]
        [Tooltip("A / D without the right mouse button, degrees a second.")]
        [SerializeField, Min(0f)] private float turnSpeed = 45f;

        [Header("Jump")]
        [SerializeField, Min(0f)] private float jumpHeight = 1.6f;
        [SerializeField, Min(0f)] private float gravity = 20f;
        [SerializeField, Min(0f)] private float maxFallSpeed = 50f;
        [Tooltip("Pushes down while grounded, so the character stays on stairs and slopes on the way down.")]
        [SerializeField, Min(0f)] private float groundStick = 5f;
        [Tooltip("Running down stairs, the next step may be this far below and the character still counts as on the ground.")]
        [SerializeField, Min(0f)] private float stepDown = 0.35f;

        [Header("Time")]
        [Tooltip("Keep moving while Time.timeScale is 0.")]
        [SerializeField] private bool useUnscaledTime;

        [Header("State")]
        [SerializeField] private bool isWalking;
        [SerializeField] private bool isAutoRunning;

        private CharacterController _controller;
        private Vector3 _horizontal;     // world space; frozen while in the air
        private float _vertical;
        private bool _grounded;

        /// <summary>Who drives this character. Found on this object when not set.</summary>
        public ICharacterInput InputSource { get; set; }
        public bool IsWalking { get => isWalking; set => isWalking = value; }
        /// <summary>Metres a second.</summary>
        public void SetSpeeds(float walk, float run) { baseRunSpeed = run; walkMultiplier = run > 0f ? walk / run : 1f; }
        /// <summary>Tunes jump height (m) and gravity (m/s²).</summary>
        public void SetJump(float height, float g) { jumpHeight = Mathf.Max(0f, height); gravity = Mathf.Max(0.1f, g); }
        public bool IsAutoRunning { get => isAutoRunning; set => isAutoRunning = value; }
        public bool UseUnscaledTime { get => useUnscaledTime; set => useUnscaledTime = value; }
        public bool IsGrounded => _grounded;
        public bool IsMovingByKeyboard { get; private set; }
        public float Yaw => transform.eulerAngles.y;
        /// <summary>For animation: metres a second in world space.</summary>
        public Vector3 Velocity => _horizontal + Vector3.up * _vertical;

        private void Awake() => _controller = GetComponent<CharacterController>();
        private void OnEnable() => InputSource ??= GetComponent<ICharacterInput>();

        private void Update()
        {
            if (InputSource == null) return;
            Step(InputSource.ReadCharacter(), Mathf.Min(useUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime, 0.1f));
        }

        /// <summary>One step of movement.</summary>
        public void Step(in CharacterCommand command, float dt)
        {
            if (command.ToggleWalk) isWalking = !isWalking;
            isAutoRunning = WoWMoveRules.AutoRun(command, isAutoRunning);
            IsMovingByKeyboard = command.Forward != 0f || command.Strafe != 0f || command.Turn != 0f || isAutoRunning;
            if (dt <= 0f) return;

            // The character may look round in the air; only the direction of travel is fixed there.
            float yaw = command.Steering ? command.SteerYaw : Yaw + WoWMoveRules.TurnStep(command, turnSpeed, dt);
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);

            if (_grounded)
            {
                var local = WoWMoveRules.LocalVelocity(WoWMoveRules.Direction(command, isAutoRunning), baseRunSpeed, isWalking && !command.Run, walkMultiplier, backpedalMultiplier);
                _horizontal = transform.rotation * local;       // at take-off this is the snapshot that lasts until landing
                _vertical = -groundStick;
                if (command.Jump) { _vertical = WoWMoveRules.JumpVelocity(jumpHeight, gravity); _grounded = false; }
            }

            bool wasGrounded = _grounded;
            float before = _vertical;
            if (!wasGrounded) _vertical = Mathf.Max(_vertical - gravity * dt, -maxFallSpeed);
            float rise = wasGrounded ? _vertical : (before + _vertical) * 0.5f;     // the average, so jumps are as high at 20 fps as at 200
            var hit = _controller.Move((_horizontal + Vector3.up * rise) * dt);

            _grounded = _vertical <= 0f && (_controller.isGrounded || (wasGrounded && SnapDown()));
            if (wasGrounded && !_grounded) _vertical = 0f;                              // walked off an edge: fall from rest, keep the speed
            if ((hit & CollisionFlags.Above) != 0 && _vertical > 0f) _vertical = 0f;    // bumped the head
        }

        /// <summary>Down onto a step just below; back up again when there is none, because then it is a real edge.</summary>
        private bool SnapDown()
        {
            float from = transform.position.y;
            _controller.Move(Vector3.down * stepDown);
            if (_controller.isGrounded) return true;
            _controller.Move(Vector3.up * (from - transform.position.y));
            return false;
        }

        /// <summary>Puts the character somewhere else, standing still.</summary>
        public void Teleport(Vector3 position, float yaw)
        {
            _controller.enabled = false;
            transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            _controller.enabled = true;
            _horizontal = Vector3.zero;
            _vertical = 0f;
            _grounded = false;
        }
    }
}
