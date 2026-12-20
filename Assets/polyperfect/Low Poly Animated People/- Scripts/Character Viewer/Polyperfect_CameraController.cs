using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace Polyperfect.People
{
    public class Polyperfect_CameraController : MonoBehaviour
    {
        public Transform target, podium;
        public float panSpeed;
        public float zoomSpeed;
        public Vector2 ZoomDistanceMinMax;
        Vector2 clickedPosition, mousePos;
        public float threshold = 0.2f;
        public float zoomAmount = 0;

        Camera mainCam;
        bool canControl, pressedLastFrame;

        // Use this for initialization
        void Start()
        {
            mainCam = Camera.main;
        }

        // Update is called once per frame
        void Update()
        {
            var mouse = Mouse.current;
            mousePos = mouse != null ? mouse.position.ReadValue() : Vector2.zero;

            if (mouse != null && mouse.leftButton.wasPressedThisFrame)
            {
                clickedPosition = mousePos;
            }

            if (mouse != null && mouse.leftButton.wasPressedThisFrame)
            {
                canControl = true;
            }

            if (mouse != null && mouse.leftButton.wasReleasedThisFrame)
            {
                canControl = false;
            }

            if (!EventSystem.current.IsPointerOverGameObject())
            {
                // One wheel notch is 120 scroll units; x0.1 per notch matches the old "Mouse ScrollWheel" axis.
                float wheel = mouse != null ? mouse.scroll.y.ReadValue() / 120f * 0.1f : 0f;
                mainCam.fieldOfView += -wheel * zoomSpeed;
                mainCam.fieldOfView = Mathf.Clamp(mainCam.fieldOfView, ZoomDistanceMinMax.x, ZoomDistanceMinMax.y);
            }

            else
            {
                canControl = false;
            }

            if (canControl)
            {
                var dragDirection = clickedPosition - mousePos;

                if (dragDirection.magnitude > threshold)
                    if (mousePos.x > clickedPosition.x)
                        podium.RotateAround(target.position, -target.transform.up, Time.deltaTime * dragDirection.magnitude);
                    else
                        podium.RotateAround(target.position, target.transform.up, Time.deltaTime * dragDirection.magnitude);
            }
        }
    }
}
