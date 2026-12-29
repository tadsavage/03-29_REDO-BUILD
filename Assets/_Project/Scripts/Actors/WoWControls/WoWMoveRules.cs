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

        /// <summary>The camera counts as cut off when it can go back less than this ...</summary>
        public const float CutOff = 2f;
        /// <summary>... and stays down until it can go back this far on the pitch the player chose.</summary>
        public const float FreeAgain = 3.5f;
        /// <summary>As flat as a ducking camera goes: a little below the character's head.</summary>
        public const float FlattestDuck = -12f;

        /// <summary>The pitch for a camera <paramref name="length"/> metres back. Normally the one the player chose; when something low overhead cuts
        /// that arm off close to the character, the nearest flatter one that is clear. A wall cuts all of them off: then nothing changes.</summary>
        /// <param name="ducked">It was flatter already in the frame before.</param>
        /// <param name="free">How far back the camera can go at a pitch.</param>
        public static float ClearPitch(float wanted, float length, bool ducked, System.Func<float, float> free, out float distance)
        {
            float first = distance = free(wanted), best = wanted;
            if (first >= Mathf.Min(length, ducked ? FreeAgain : CutOff) - 0.02f) return wanted;
            for (float pitch = wanted - 3f; pitch >= FlattestDuck; pitch -= 3f)
            {
                float at = free(pitch);
                if (at <= distance + 0.01f) continue;
                distance = at;
                best = pitch;
                if (at >= length * 0.97f) break;
            }
            if (distance >= Mathf.Min(length, first + 0.5f)) return best;
            distance = first;
            return wanted;
        }

        /// <summary>Smoothing that comes out the same at any frame rate.</summary>
        public static float Damp(float sharpness, float dt) => 1f - Mathf.Exp(-sharpness * dt);

        /// <summary>Wheel clicks: the Input System reports 1 or 120 a click, depending on platform and settings.</summary>
        public static float WheelClicks(float scroll) => Mathf.Abs(scroll) >= 30f ? scroll / 120f : scroll;
    }
}
