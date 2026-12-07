using UnityEngine;

namespace GameCore.TitleMenu
{
    /// <summary>
    /// Hand-written easing curves for the title screen (camera moves, button highlight bar, panel slides).
    /// Every function takes t in 0..1 and returns the eased 0..1 value (Back / Elastic overshoot past 1).
    /// </summary>
    public static class TitleEase
    {
        public static float Linear(float t) => t;

        public static float InQuad(float t) => t * t;
        public static float OutQuad(float t) => 1f - (1f - t) * (1f - t);

        public static float InCubic(float t) => t * t * t;
        public static float OutCubic(float t) { float u = 1f - t; return 1f - u * u * u; }
        public static float InOutCubic(float t) =>
            t < 0.5f ? 4f * t * t * t : 1f - Mathf.Pow(-2f * t + 2f, 3f) * 0.5f;

        public static float OutQuart(float t) { float u = 1f - t; return 1f - u * u * u * u; }
        public static float InOutQuint(float t) =>
            t < 0.5f ? 16f * t * t * t * t * t : 1f - Mathf.Pow(-2f * t + 2f, 5f) * 0.5f;

        public static float InOutSine(float t) => -(Mathf.Cos(Mathf.PI * t) - 1f) * 0.5f;

        public static float OutExpo(float t) => t >= 1f ? 1f : 1f - Mathf.Pow(2f, -10f * t);

        /// <summary>Overshoots slightly past 1, then settles (the button text "nudge").</summary>
        public static float OutBack(float t)
        {
            const float c1 = 1.70158f, c3 = c1 + 1f;
            float u = t - 1f;
            return 1f + c3 * u * u * u + c1 * u * u;
        }

        /// <summary>Frame-rate independent exponential smoothing factor: lerp by this each frame.</summary>
        public static float Damp(float sharpness, float dt) => 1f - Mathf.Exp(-sharpness * dt);
    }
}
