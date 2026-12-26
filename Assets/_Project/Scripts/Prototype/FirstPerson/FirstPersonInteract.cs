using UnityEngine;
using UnityEngine.InputSystem;

namespace GameCore.FirstPersonPrototype
{
    public sealed class FirstPersonInteract : MonoBehaviour
    {
        [SerializeField] private Camera viewCamera;
        [SerializeField] private float distance = 3f;

        private PrototypeInteractable target;
        private string message;
        private float messageUntil;

        public void SetCamera(Camera value) => viewCamera = value;

        private void OnDisable()
        {
            target = null;
            message = null;
        }

        private void Update()
        {
            target = null;
            if (viewCamera == null || !Application.isFocused) return;

            Ray ray = new Ray(viewCamera.transform.position, viewCamera.transform.forward);
            if (Physics.Raycast(ray, out RaycastHit hit, distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                target = hit.collider.GetComponentInParent<PrototypeInteractable>();

            if (target != null && Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame)
            {
                target.Interact();
                message = "Interacted with " + target.DisplayName;
                messageUntil = Time.unscaledTime + 2f;
            }
        }

        private void OnGUI()
        {
            GUI.Label(new Rect(Screen.width / 2f - 4f, Screen.height / 2f - 12f, 20f, 24f), "+");
            if (target != null)
                GUI.Label(new Rect(Screen.width / 2f - 80f, Screen.height / 2f + 20f, 300f, 24f), "E: Interact with " + target.DisplayName);
            if (message != null && Time.unscaledTime < messageUntil)
                GUI.Label(new Rect(20f, 65f, 400f, 24f), message);
        }
    }
}
