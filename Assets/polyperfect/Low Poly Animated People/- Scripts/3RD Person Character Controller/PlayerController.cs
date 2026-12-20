using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Polyperfect.People
{
    [RequireComponent(typeof(Rigidbody))]
    public class PlayerController : MonoBehaviour
    {
        public float walkSpeed, runSpeed, rotateSpeed, jumpForce, walkAnimationSpeed, runAnimatonSpeed;

        public Animator animator;
        public Rigidbody rigidbody;

        Vector3 offset;

        public float distToGround;

        public bool isGrounded;

        // Start is called before the first frame update
        void Start()
        {
            rigidbody = GetComponent<Rigidbody>();
            animator = GetComponent<Animator>();

            distToGround = GetComponent<Collider>().bounds.extents.y;
        }

        // -1 / 0 / +1 from a pair of keys (same result as the old GetAxisRaw).
        static float KeyAxis(Keyboard kb, Key pos1, Key pos2, Key neg1, Key neg2)
        {
            if (kb == null) return 0f;
            float v = 0f;
            if (kb[pos1].isPressed || kb[pos2].isPressed) v += 1f;
            if (kb[neg1].isPressed || kb[neg2].isPressed) v -= 1f;
            return v;
        }

        // Update is called once per frame
        void Update()
        {
            isGrounded = Grounded();
            var kb = Keyboard.current;

            //Allow the player to move left and right
            float horizontalMove = KeyAxis(kb, Key.D, Key.RightArrow, Key.A, Key.LeftArrow);
            //Allow the player to move forward and back
            float vertical = KeyAxis(kb, Key.W, Key.UpArrow, Key.S, Key.DownArrow);

            float speed = walkSpeed;
            float animSpeed = walkAnimationSpeed;

            if (kb != null && kb.leftShiftKey.isPressed)
            {
                vertical *= 2f;
                speed = runSpeed;
                animSpeed = runAnimatonSpeed;
            }

            var translation = transform.forward * (vertical * Time.deltaTime);
            translation += transform.right * (horizontalMove * Time.deltaTime);
            translation *= speed;
            translation = rigidbody.position + translation;

            if (kb != null && kb.spaceKey.wasPressedThisFrame && isGrounded)
            {
                rigidbody.AddForce(Vector3.up * jumpForce, ForceMode.Impulse);
            }

            // Mouse.delta is pixels; x0.1 matches the old Input Manager "Mouse X" axis.
            float mouseX = Mouse.current != null ? Mouse.current.delta.x.ReadValue() * 0.1f : 0f;
            float horizontal = mouseX * Time.deltaTime;
            Quaternion rotation = transform.rotation * Quaternion.Euler(0, horizontal * rotateSpeed, 0);

            animator.SetFloat("Vertical", vertical, 0.1f, Time.deltaTime);
            animator.SetFloat("Horizontal", horizontalMove, 0.1f, Time.deltaTime);

            animator.SetFloat("WalkSpeed", animSpeed);

            rigidbody.MovePosition(translation);
            rigidbody.MoveRotation(rotation);
        }

        bool Grounded()
        {
            return Physics.Raycast(transform.position, -Vector3.up, distToGround, 9);
        }
    }
}
