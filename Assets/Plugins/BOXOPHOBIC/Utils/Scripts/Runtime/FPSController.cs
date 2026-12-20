//Stripped down version from https://sharpcoderblog.com/blog/unity-3d-fps-controller

using UnityEngine;
using UnityEngine.InputSystem;

namespace Boxophobic.Utility
{
    [RequireComponent(typeof(UnityEngine.CharacterController))]
    public class FPSController : MonoBehaviour
    {
        public float walkingSpeed = 2.0f;
        public float lookSpeed = 2.0f;
        public float lookXLimit = 45.0f;

        [Space(10)]
        public GameObject playerCamera;

        UnityEngine.CharacterController characterController;
        float rotationX = 0;

        void Start()
        {
            characterController = GetComponent<UnityEngine.CharacterController>();

            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        // -1 / 0 / +1 from a pair of keys (the old Input Manager axis, read from the Input System).
        static float KeyAxis(Keyboard kb, Key pos1, Key pos2, Key neg1, Key neg2)
        {
            if (kb == null) return 0f;
            float v = 0f;
            if (kb[pos1].isPressed || kb[pos2].isPressed) v += 1f;
            if (kb[neg1].isPressed || kb[neg2].isPressed) v -= 1f;
            return v;
        }

        void Update()
        {
            var runSpeed = 1.0f;
            var kb = Keyboard.current;
            var mouse = Mouse.current;

            if (kb != null && kb.leftShiftKey.isPressed)
            {
                runSpeed = 3.0f;
            }

            Vector3 forward = transform.TransformDirection(Vector3.forward);
            Vector3 right = transform.TransformDirection(Vector3.right);
            float vertical = KeyAxis(kb, Key.W, Key.UpArrow, Key.S, Key.DownArrow);
            float horizontal = KeyAxis(kb, Key.D, Key.RightArrow, Key.A, Key.LeftArrow);
            Vector3 moveDirection = (forward * walkingSpeed * runSpeed * vertical) + (right * walkingSpeed * runSpeed * horizontal);

            if (characterController.isGrounded == false)
            {
                moveDirection += Physics.gravity;
            }

            characterController.Move(moveDirection * Time.deltaTime);

            // Mouse.delta is pixels; x0.1 matches the old Input Manager "Mouse X/Y" axes.
            float mouseX = mouse != null ? mouse.delta.x.ReadValue() * 0.1f : 0f;
            float mouseY = mouse != null ? mouse.delta.y.ReadValue() * 0.1f : 0f;

            rotationX += -mouseY * lookSpeed;
            rotationX = Mathf.Clamp(rotationX, -lookXLimit, lookXLimit);
            playerCamera.transform.localRotation = Quaternion.Euler(rotationX, 0, 0);
            transform.rotation *= Quaternion.Euler(0, mouseX * lookSpeed, 0);

        }
    }
}