using UnityEngine;
using UnityEngine.InputSystem;

namespace GameCore.FirstPersonPrototype
{
    [RequireComponent(typeof(CharacterController))]
    public sealed class FirstPersonController : MonoBehaviour
    {
        [SerializeField] private float walkSpeed = 3.5f;
        [SerializeField] private float sprintSpeed = 6f;
        [SerializeField] private float gravity = -20f;

        private CharacterController controller;
        private float verticalSpeed;

        private void Awake() => controller = GetComponent<CharacterController>();

        private void OnDisable() => verticalSpeed = 0f;

        private void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null || !Application.isFocused) return;

            float x = (keyboard.dKey.isPressed ? 1f : 0f) - (keyboard.aKey.isPressed ? 1f : 0f);
            float z = (keyboard.wKey.isPressed ? 1f : 0f) - (keyboard.sKey.isPressed ? 1f : 0f);
            Move(new Vector2(x, z), keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed, Time.deltaTime);
        }

        private void Move(Vector2 input, bool sprint, float deltaTime)
        {
            Vector3 direction = Vector3.ClampMagnitude(transform.right * input.x + transform.forward * input.y, 1f);
            float speed = sprint ? sprintSpeed : walkSpeed;

            if (controller.isGrounded && verticalSpeed < 0f) verticalSpeed = -2f;
            verticalSpeed += gravity * deltaTime;
            controller.Move((direction * speed + Vector3.up * verticalSpeed) * deltaTime);
        }
    }
}
