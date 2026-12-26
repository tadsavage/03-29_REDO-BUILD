using UnityEngine;
using UnityEngine.InputSystem;

namespace GameCore.FirstPersonPrototype
{
    public sealed class PrototypeOverheadCamera : MonoBehaviour
    {
        [SerializeField] private float panSpeed = 8f;
        [SerializeField] private float turnSpeed = 80f;
        [SerializeField] private float zoomSpeed = 2f;

        private void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null || !Application.isFocused) return;

            float x = (keyboard.dKey.isPressed ? 1f : 0f) - (keyboard.aKey.isPressed ? 1f : 0f);
            float z = (keyboard.wKey.isPressed ? 1f : 0f) - (keyboard.sKey.isPressed ? 1f : 0f);
            Vector3 forward = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
            Vector3 right = Vector3.ProjectOnPlane(transform.right, Vector3.up).normalized;
            float speed = keyboard.shiftKey.isPressed ? panSpeed * 3f : panSpeed;
            transform.position += Vector3.ClampMagnitude(right * x + forward * z, 1f) * (speed * Time.unscaledDeltaTime);

            float turn = (keyboard.eKey.isPressed ? 1f : 0f) - (keyboard.qKey.isPressed ? 1f : 0f);
            transform.RotateAround(transform.position + transform.forward * 10f, Vector3.up, turn * turnSpeed * Time.unscaledDeltaTime);

            if (Mouse.current != null)
            {
                float scroll = Mouse.current.scroll.ReadValue().y;
                if (scroll != 0f)
                {
                    Vector3 next = transform.position + transform.forward * (Mathf.Sign(scroll) * zoomSpeed);
                    if (next.y >= 3f && next.y <= 35f) transform.position = next;
                }
            }
        }
    }
}
