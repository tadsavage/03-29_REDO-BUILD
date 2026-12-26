using UnityEngine;
using UnityEngine.InputSystem;

namespace GameCore.FirstPersonPrototype
{
    public sealed class FirstPersonLook : MonoBehaviour
    {
        [SerializeField] private Transform eyes;
        [SerializeField] private float sensitivity = 0.12f;
        [SerializeField] private float smoothing = 20f;
        [SerializeField] private float pitchLimit = 85f;

        private Vector2 smoothedDelta;
        private float pitch;

        public void SetEyes(Transform value) => eyes = value;

        private void OnDisable() => smoothedDelta = Vector2.zero;

        private void Update()
        {
            if (eyes == null || Mouse.current == null || !Application.isFocused ||
                Cursor.lockState != CursorLockMode.Locked) return;

            Vector2 delta = Mouse.current.delta.ReadValue() * sensitivity;
            smoothedDelta = Vector2.Lerp(smoothedDelta, delta, 1f - Mathf.Exp(-smoothing * Time.unscaledDeltaTime));
            pitch = Mathf.Clamp(pitch - smoothedDelta.y, -pitchLimit, pitchLimit);
            transform.Rotate(0f, smoothedDelta.x, 0f);
            eyes.localRotation = Quaternion.Euler(pitch, 0f, 0f);
        }
    }
}
