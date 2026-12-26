using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

namespace GameCore.FirstPersonPrototype
{
    public sealed class GodModePrototypeToggle : MonoBehaviour
    {
        [SerializeField] private Camera overheadCamera;
        [SerializeField] private PrototypeOverheadCamera overheadControls;
        [SerializeField] private Camera firstPersonCamera;
        [SerializeField] private FirstPersonController movement;
        [SerializeField] private FirstPersonLook look;
        [SerializeField] private FirstPersonInteract interaction;
        [SerializeField] private float transitionSeconds = 0.6f;

        private bool firstPerson;
        private bool transitioning;
        private Vector3 overheadPosition;
        private Quaternion overheadRotation;
        private float originalTimeScale;
        private AudioListener overheadListener;
        private AudioListener firstPersonListener;
        private bool initialized;

        public void Configure(Camera overhead, PrototypeOverheadCamera overheadInput, Camera firstPersonView,
            FirstPersonController playerMovement, FirstPersonLook playerLook, FirstPersonInteract playerInteraction)
        {
            overheadCamera = overhead;
            overheadControls = overheadInput;
            firstPersonCamera = firstPersonView;
            movement = playerMovement;
            look = playerLook;
            interaction = playerInteraction;
        }

        private void Awake()
        {
            if (overheadCamera == null || overheadControls == null || firstPersonCamera == null ||
                movement == null || look == null || interaction == null)
            {
                Debug.LogError("[FirstPersonPrototype] Camera or controller references are missing.", this);
                enabled = false;
                return;
            }

            originalTimeScale = Time.timeScale;
            initialized = true;
            Time.timeScale = 1f;
            overheadListener = overheadCamera.GetComponent<AudioListener>();
            firstPersonListener = firstPersonCamera.GetComponent<AudioListener>();
            firstPersonCamera.enabled = false;
            if (firstPersonListener != null) firstPersonListener.enabled = false;
            SetFirstPersonControls(false);
            SetCursor(false);
        }

        private void Update()
        {
            if (!transitioning && Application.isFocused && Keyboard.current != null && Keyboard.current.vKey.wasPressedThisFrame)
                StartCoroutine(SwitchMode());
        }

        private IEnumerator SwitchMode()
        {
            transitioning = true;
            overheadControls.enabled = false;
            SetFirstPersonControls(false);
            SetCursor(false);

            Vector3 startPosition;
            Quaternion startRotation;
            Vector3 endPosition;
            Quaternion endRotation;

            if (!firstPerson)
            {
                overheadPosition = overheadCamera.transform.position;
                overheadRotation = overheadCamera.transform.rotation;
                startPosition = overheadPosition;
                startRotation = overheadRotation;
                endPosition = firstPersonCamera.transform.position;
                endRotation = firstPersonCamera.transform.rotation;
            }
            else
            {
                startPosition = firstPersonCamera.transform.position;
                startRotation = firstPersonCamera.transform.rotation;
                endPosition = overheadPosition;
                endRotation = overheadRotation;
                firstPersonCamera.enabled = false;
                if (firstPersonListener != null) firstPersonListener.enabled = false;
                overheadCamera.enabled = true;
                if (overheadListener != null) overheadListener.enabled = true;
            }

            float elapsed = 0f;
            while (elapsed < transitionSeconds)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / transitionSeconds));
                overheadCamera.transform.SetPositionAndRotation(
                    Vector3.Lerp(startPosition, endPosition, t),
                    Quaternion.Slerp(startRotation, endRotation, t));
                yield return null;
            }

            firstPerson = !firstPerson;
            if (firstPerson)
            {
                overheadCamera.enabled = false;
                if (overheadListener != null) overheadListener.enabled = false;
                firstPersonCamera.enabled = true;
                if (firstPersonListener != null) firstPersonListener.enabled = true;
                SetFirstPersonControls(true);
                SetCursor(Application.isFocused);
            }
            else
            {
                overheadCamera.transform.SetPositionAndRotation(overheadPosition, overheadRotation);
                overheadControls.enabled = true;
            }
            transitioning = false;
        }

        private void SetFirstPersonControls(bool value)
        {
            movement.enabled = value;
            look.enabled = value;
            interaction.enabled = value;
        }

        private static void SetCursor(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!transitioning && firstPerson) SetCursor(focused);
        }

        private void OnDestroy()
        {
            SetCursor(false);
            if (initialized) Time.timeScale = originalTimeScale;
        }

        private void OnGUI()
        {
            GUI.Label(new Rect(20f, 15f, 600f, 24f), firstPerson
                ? "V: overhead  |  WASD: walk  |  Shift: sprint  |  Mouse: look  |  E: interact"
                : "V: first person  |  WASD: pan  |  Q/E: rotate  |  Wheel: zoom");
        }
    }
}
