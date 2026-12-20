using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Polyperfect.Common
{
    public class Common_KillSwitch : MonoBehaviour
    {

        Animator anim;

        // Use this for initialization
        void Start()
        {

            anim = GetComponent<Animator>();

        }

        // Update is called once per frame
        void Update()
        {
            if (Keyboard.current != null && Keyboard.current.digit1Key.wasPressedThisFrame)
                anim.SetBool("isDead", true);

        }
    }
}
