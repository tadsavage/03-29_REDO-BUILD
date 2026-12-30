using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace WoWControls
{
    /// <summary>Reads mouse and keyboard and nothing else. Every key can be changed in the Inspector.
    /// Runs before the camera (-10) and the motor (0).</summary>
    [DefaultExecutionOrder(-20)]
    public class WoWPlayerInput : MonoBehaviour, ICharacterInput, ICameraInput
    {
        [Tooltip("Gives the direction the character faces while the right mouse button is held.")]
        [SerializeField] private WoWCameraController cameraController;

        [Header("Keys")]
        [SerializeField] private InputAction forward = Key("<Keyboard>/w");
        [SerializeField] private InputAction back = Key("<Keyboard>/s");
        [SerializeField] private InputAction turnLeft = Key("<Keyboard>/a");
        [SerializeField] private InputAction turnRight = Key("<Keyboard>/d");
        [SerializeField] private InputAction strafeLeft = Key("<Keyboard>/q");
        [SerializeField] private InputAction strafeRight = Key("<Keyboard>/e");
        [SerializeField] private InputAction jump = Key("<Keyboard>/space");
        [Tooltip("Held = run. The left one only: holding the right one for 8 seconds opens a Windows dialog.")]
        [SerializeField] private InputAction run = Key("<Keyboard>/leftShift");
        [SerializeField] private InputAction toggleWalk = Key("<Keyboard>/numpadDivide");
        [SerializeField] private InputAction toggleAutoRun = Key("<Keyboard>/numLock");

        [Header("Mouse")]
        [SerializeField] private InputAction freeLook = Key("<Mouse>/leftButton");
        [SerializeField] private InputAction steer = Key("<Mouse>/rightButton");
        [SerializeField] private InputAction look = new(type: InputActionType.Value, binding: "<Mouse>/delta");
        [SerializeField] private InputAction zoom = new(type: InputActionType.Value, binding: "<Mouse>/scroll/y");

        [Tooltip("The left button turns the camera only after the mouse moved this far (or was held a moment), so a short click can still select things. 0 = at once.")]
        [SerializeField, Min(0f)] private float clickPixels;
        [SerializeField, Min(0f)] private float clickSeconds = 0.25f;

        /// <summary>Optional: true while the pointer is over UI. A mouse button pressed there never turns the camera.</summary>
        public Func<bool> PointerBlocked;
        /// <summary>Optional: true while building/drag-placing/drag-deleting. Stops left/right mouse drag from rotating the camera.</summary>
        public Func<bool> RotateBlocked;
        /// <summary>Optional: true while the player types or a menu has the keyboard. Lets go of the mouse too.</summary>
        public Func<bool> KeyboardBlocked;

        public WoWCameraController CameraController { get => cameraController; set => cameraController = value; }

        public float ClickPixels { get => clickPixels; set => clickPixels = value; }
        /// <summary>The left button was let go this frame without having turned the camera.</summary>
        public bool Clicked { get; private set; }

        private bool _looking, _steering, _pressed;
        private float _moved, _heldFor;

        private static InputAction Key(string path) => new(type: InputActionType.Button, binding: path);

        private InputAction[] All => new[] { forward, back, turnLeft, turnRight, strafeLeft, strafeRight, jump, run, toggleWalk, toggleAutoRun, freeLook, steer, look, zoom };

        private void OnEnable() { foreach (var a in All) a.Enable(); }
        private void OnDisable() { foreach (var a in All) a.Disable(); LetGo(); }
        private void OnApplicationFocus(bool focused) { if (!focused) LetGo(); }
        private void LetGo() => _looking = _steering = _pressed = Clicked = false;

        private void Update()
        {
            Clicked = false;
            if (KeyboardBlocked != null && KeyboardBlocked()) { LetGo(); return; }

            bool noRotate = OverUI() || (RotateBlocked != null && RotateBlocked());
            // A hold counts from a press on the world until the release, wherever the pointer went in between.
            _steering = steer.IsPressed() && (_steering || (steer.WasPressedThisFrame() && !noRotate));
            if (freeLook.WasPressedThisFrame() && !noRotate) { _pressed = true; _moved = _heldFor = 0f; }
            if (noRotate) { _looking = _steering = _pressed = false; }
            if (_pressed && freeLook.IsPressed())
            {
                _moved += look.ReadValue<Vector2>().magnitude;
                _heldFor += Time.unscaledDeltaTime;
                if (_steering || _moved >= clickPixels || _heldFor >= clickSeconds) _looking = true;
            }
            else
            {
                Clicked = _pressed && !_looking;
                _pressed = _looking = false;
            }
        }

        private bool OverUI() => PointerBlocked != null && PointerBlocked();

        private float Wheel()
        {
            float clicks = WoWMoveRules.WheelClicks(zoom.ReadValue<float>());
            return clicks != 0f && !_looking && !_steering && OverUI() ? 0f : clicks;
        }

        public CameraCommand ReadCamera() => new()
        {
            FreeLook = _looking,
            Steer = _steering,
            Look = look.ReadValue<Vector2>(),
            Zoom = Wheel(),
        };

        public CharacterCommand ReadCharacter()
        {
            var c = new CharacterCommand
            {
                Steering = _steering && cameraController != null,
                SteerYaw = cameraController != null ? cameraController.Yaw : 0f,
                MouseForward = _looking && _steering,
            };
            if (KeyboardBlocked != null && KeyboardBlocked()) return c;
            c.Forward = Axis(forward, back);
            c.Turn = Axis(turnRight, turnLeft);
            c.Strafe = Axis(strafeRight, strafeLeft);
            c.Run = run.IsPressed();
            c.Jump = jump.WasPressedThisFrame();
            c.ToggleWalk = toggleWalk.WasPressedThisFrame();
            c.ToggleAutoRun = toggleAutoRun.WasPressedThisFrame();
            c.CancelAutoRun = forward.WasPressedThisFrame() || back.WasPressedThisFrame();
            return c;
        }

        private static float Axis(InputAction plus, InputAction minus) => (plus.IsPressed() ? 1f : 0f) - (minus.IsPressed() ? 1f : 0f);
    }
}
