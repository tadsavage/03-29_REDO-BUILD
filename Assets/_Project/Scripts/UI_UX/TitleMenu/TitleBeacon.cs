using UnityEngine;

namespace GameCore.TitleMenu
{
    /// <summary>
    /// Pulsing amber beacon: drives a Light's intensity and the emission of a renderer, and turns an optional
    /// reflector so the glow sweeps round like a real forklift strobe.
    /// </summary>
    public class TitleBeacon : MonoBehaviour
    {
        public Light beaconLight;
        public Renderer lens;
        public Transform reflector;
        public Color color = new Color(1f, 0.55f, 0.08f);
        public float minIntensity = 0.2f;
        public float maxIntensity = 3.5f;
        public float pulsesPerSecond = 1.1f;
        public float emissionBoost = 6f;
        public float reflectorDegreesPerSecond = 300f;

        private MaterialPropertyBlock _mpb;
        private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
        private static readonly int BaseId = Shader.PropertyToID("_BaseColor");

        private void Update()
        {
            float t = Time.unscaledTime * pulsesPerSecond;
            // Sharp attack, soft fall: a beacon flash rather than a sine glow.
            float phase = t - Mathf.Floor(t);
            float k = phase < 0.15f ? phase / 0.15f : Mathf.Exp(-(phase - 0.15f) * 6f);
            if (beaconLight != null) beaconLight.intensity = Mathf.Lerp(minIntensity, maxIntensity, k);
            if (lens != null)
            {
                _mpb ??= new MaterialPropertyBlock();
                lens.GetPropertyBlock(_mpb);
                _mpb.SetColor(EmissionId, color * Mathf.Lerp(0.4f, emissionBoost, k));
                _mpb.SetColor(BaseId, color);
                lens.SetPropertyBlock(_mpb);
            }
            if (reflector != null) reflector.Rotate(Vector3.up, reflectorDegreesPerSecond * Time.unscaledDeltaTime, Space.Self);
        }
    }
}
