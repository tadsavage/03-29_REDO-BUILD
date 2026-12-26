using UnityEngine;

namespace WoWControls
{
    /// <summary>The movement arithmetic, free of scene objects so it can be tested.</summary>
    public static class WoWMoveRules
    {
        /// <summary>Forward (y) and strafe (x), each -1 to 1, after auto-run, both mouse buttons and A / D turning into strafe keys.</summary>
        public static Vector2 Direction(in CharacterCommand c, bool autoRunning)
        {
            float forward = c.Forward + (c.MouseForward || autoRunning ? 1f : 0f);
            float strafe = c.Strafe + (c.Steering ? c.Turn : 0f);
            return new Vector2(Mathf.Clamp(strafe, -1f, 1f), Mathf.Clamp(forward, -1f, 1f));
        }

        /// <summary>Speed in the character's own space. A diagonal is never faster than straight ahead; anything backwards is slowed.</summary>
        public static Vector3 LocalVelocity(Vector2 direction, float runSpeed, bool walking, float walkMultiplier, float backpedalMultiplier)
        {
            direction = Vector2.ClampMagnitude(direction, 1f);
            float speed = runSpeed * (walking ? walkMultiplier : 1f) * (direction.y < 0f ? backpedalMultiplier : 1f);
            return new Vector3(direction.x, 0f, direction.y) * speed;
        }

        /// <summary>Degrees to turn this frame: A / D, but not while the mouse steers.</summary>
        public static float TurnStep(in CharacterCommand c, float degreesPerSecond, float dt)
            => c.Steering ? 0f : Mathf.Clamp(c.Turn, -1f, 1f) * degreesPerSecond * dt;

        public static bool AutoRun(in CharacterCommand c, bool running)
        {
            if (c.ToggleAutoRun) running = !running;
            return running && !c.CancelAutoRun;
        }

        public static float JumpVelocity(float height, float gravity) => Mathf.Sqrt(2f * Mathf.Max(0f, height) * Mathf.Max(0f, gravity));

        /// <summary>Smoothing that comes out the same at any frame rate.</summary>
        public static float Damp(float sharpness, float dt) => 1f - Mathf.Exp(-sharpness * dt);

        /// <summary>Wheel clicks: the Input System reports 1 or 120 a click, depending on platform and settings.</summary>
        public static float WheelClicks(float scroll) => Mathf.Abs(scroll) >= 30f ? scroll / 120f : scroll;
    }
}
