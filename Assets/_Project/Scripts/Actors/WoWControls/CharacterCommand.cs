namespace WoWControls
{
    /// <summary>What a character is asked to do this frame. The player's keys and an AI agent fill in the same thing.</summary>
    public struct CharacterCommand
    {
        /// <summary>1 = forward, -1 = backpedal.</summary>
        public float Forward;
        /// <summary>1 = right, -1 = left (Q / E).</summary>
        public float Strafe;
        /// <summary>1 = right, -1 = left (A / D). Turns the character, or strafes while <see cref="Steering"/>.</summary>
        public float Turn;
        /// <summary>The character faces <see cref="SteerYaw"/> at once (right mouse button; for AI: "look this way").</summary>
        public bool Steering;
        /// <summary>World yaw in degrees, used while <see cref="Steering"/>.</summary>
        public float SteerYaw;
        /// <summary>Both mouse buttons: run forward.</summary>
        public bool MouseForward;
        /// <summary>Run while held, also when walking is the normal pace.</summary>
        public bool Run;

        // One-frame presses.
        public bool Jump;
        public bool ToggleWalk;
        public bool ToggleAutoRun;
        /// <summary>Forward or back was pressed just now.</summary>
        public bool CancelAutoRun;
    }

    /// <summary>What the camera is asked to do this frame.</summary>
    public struct CameraCommand
    {
        /// <summary>Left button: turn the camera only.</summary>
        public bool FreeLook;
        /// <summary>Right button: turn the camera and the character with it.</summary>
        public bool Steer;
        /// <summary>Mouse movement in pixels since the last frame.</summary>
        public UnityEngine.Vector2 Look;
        /// <summary>Wheel clicks, positive = zoom in.</summary>
        public float Zoom;
    }

    /// <summary>Anything that can drive <see cref="WoWCharacterMovement"/>: the player or an AI agent. Read once a frame.</summary>
    public interface ICharacterInput { CharacterCommand ReadCharacter(); }

    /// <summary>Anything that can drive <see cref="WoWCameraController"/>. Read once a frame.</summary>
    public interface ICameraInput { CameraCommand ReadCamera(); }

    /// <summary>What the camera needs to know about whoever it follows.</summary>
    public interface ICharacterMotor
    {
        /// <summary>Which way the character faces, world degrees.</summary>
        float Yaw { get; }
        /// <summary>Moving or turning by something other than the mouse.</summary>
        bool IsMovingByKeyboard { get; }
    }
}
