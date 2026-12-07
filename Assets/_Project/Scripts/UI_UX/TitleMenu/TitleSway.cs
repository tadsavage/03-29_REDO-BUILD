using UnityEngine;

namespace GameCore.TitleMenu
{
    /// <summary>
    /// Gentle wind sway (palms, fronds, hanging signs): a sine plus Perlin gusts about two local axes.
    /// Rotation is applied on top of the rest pose captured at Start.
    /// </summary>
    public class TitleSway : MonoBehaviour
    {
        public float amplitude = 2f;        // degrees
        public float frequency = 0.25f;     // Hz
        public float gustAmplitude = 1.5f;  // degrees of extra Perlin wander
        public Vector3 axisA = Vector3.forward;
        public Vector3 axisB = Vector3.right;
        public float seed;

        private Quaternion _rest;

        private void Start()
        {
            _rest = transform.localRotation;
            if (seed == 0f) seed = Random.Range(0f, 100f);
        }

        private void Update()
        {
            float t = Time.unscaledTime;
            float a = Mathf.Sin((t * frequency + seed) * Mathf.PI * 2f) * amplitude
                      + (Mathf.PerlinNoise(seed, t * 0.3f) - 0.5f) * 2f * gustAmplitude;
            float b = Mathf.Sin((t * frequency * 0.63f + seed * 1.7f) * Mathf.PI * 2f) * amplitude * 0.4f
                      + (Mathf.PerlinNoise(t * 0.25f, seed + 3f) - 0.5f) * gustAmplitude;
            transform.localRotation = _rest * Quaternion.AngleAxis(a, axisA) * Quaternion.AngleAxis(b, axisB);
        }
    }
}
