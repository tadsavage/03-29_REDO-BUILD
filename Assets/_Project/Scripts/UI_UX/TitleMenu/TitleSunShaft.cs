using UnityEngine;

namespace GameCore.TitleMenu
{
    /// <summary>
    /// A fake volumetric light shaft: a quad stretched along the sun's direction that turns about its own long axis to
    /// face the camera (a cylindrical billboard), with a slow Perlin shimmer. Sits on a Quad (local XY, visible from -Z).
    /// </summary>
    [RequireComponent(typeof(MeshRenderer))]
    public class TitleSunShaft : MonoBehaviour
    {
        public Vector3 origin;              // world start point (in the door / window opening)
        public Vector3 direction = Vector3.forward;
        public float length = 12f;
        public float width = 1f;
        public Color color = new Color(1f, 0.72f, 0.42f, 0.12f);
        public float shimmer = 0.35f;
        public float seed;

        private MeshRenderer _mr;
        private MaterialPropertyBlock _mpb;
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        private void Awake() => _mr = GetComponent<MeshRenderer>();

        private void LateUpdate()
        {
            var cam = Camera.main;
            if (cam == null) return;
            Vector3 axis = direction.normalized;
            Vector3 mid = origin + axis * (length * 0.5f);
            Vector3 toCam = cam.transform.position - mid;
            Vector3 face = toCam - Vector3.Dot(toCam, axis) * axis;   // camera direction, perpendicular to the shaft
            if (face.sqrMagnitude < 1e-4f) face = Vector3.Cross(axis, Vector3.up);
            // Quad's visible side is -Z, so +Z points away from the camera.
            transform.SetPositionAndRotation(mid, Quaternion.LookRotation(-face.normalized, -axis));
            transform.localScale = new Vector3(width, length, 1f);

            if (_mr == null) return;
            _mpb ??= new MaterialPropertyBlock();
            float k = 1f + (Mathf.PerlinNoise(seed, Time.unscaledTime * 0.18f) - 0.5f) * 2f * shimmer;
            var c = color; c.a *= Mathf.Max(0f, k);
            _mr.GetPropertyBlock(_mpb);
            _mpb.SetColor(BaseColorId, c);
            _mr.SetPropertyBlock(_mpb);
        }
    }
}
