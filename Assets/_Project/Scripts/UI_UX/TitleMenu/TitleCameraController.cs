using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace GameCore.TitleMenu
{
    /// <summary>
    /// Title-screen camera. It rests on a "focal" pose (an anchor Transform; the anchor's rotation is already turned so the
    /// subject sits in the right two thirds of the screen and the left third stays clear for the menu), "breathes" with
    /// Perlin noise on position and rotation, leans a little toward the mouse, and glides between focal poses with an
    /// eased Lerp / Slerp when a sub-menu opens. Runs on unscaled time.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class TitleCameraController : MonoBehaviour
    {
        [System.Serializable]
        public class Focal
        {
            public string id;
            public Transform anchor;
            [Tooltip("Field of view at this pose.")]
            public float fov = 42f;
            [Tooltip("Depth-of-field focus distance (metres) at this pose: the subject stays sharp.")]
            public float focusDistance = 12f;
        }

        public List<Focal> focals = new List<Focal>();
        public string startFocal = "home";

        [Header("Moves")]
        [Tooltip("Seconds for a full move between two focal points (scaled by distance, clamped).")]
        public float moveDuration = 1.8f;
        public float minMoveDuration = 0.9f;

        [Header("Breathing")]
        public float breathePosition = 0.06f;   // metres
        public float breatheRotation = 0.45f;   // degrees
        public float breatheSpeed = 0.11f;      // noise scroll rate

        [Header("Mouse lean")]
        public float mouseLeanDegrees = 0.8f;
        public float mouseLeanSharpness = 2.5f;

        [Header("Depth of field (optional)")]
        [Tooltip("Volume whose Depth Of Field focus follows the focal point.")]
        public Volume postVolume;

        public string CurrentFocal { get; private set; }
        public bool IsMoving => _t < 1f;

        private Camera _cam;
        private Vector3 _fromPos, _toPos;
        private Quaternion _fromRot, _toRot;
        private float _fromFov, _toFov;
        private float _fromFocus, _toFocus;
        private DepthOfField _dof;
        private float _t = 1f, _duration = 1f;
        private Vector2 _lean;
        private float _seed;

        private void Awake()
        {
            _cam = GetComponent<Camera>();
            _seed = Random.Range(0f, 50f);
            var f = Find(startFocal) ?? (focals.Count > 0 ? focals[0] : null);
            if (f != null && f.anchor != null)
            {
                CurrentFocal = f.id;
                _fromPos = _toPos = f.anchor.position;
                _fromRot = _toRot = f.anchor.rotation;
                _fromFov = _toFov = f.fov;
                _fromFocus = _toFocus = f.focusDistance;
            }
            else
            {
                _fromPos = _toPos = transform.position;
                _fromRot = _toRot = transform.rotation;
                _fromFov = _toFov = _cam.fieldOfView;
                _fromFocus = _toFocus = 12f;
            }
            if (postVolume != null && postVolume.profile != null) postVolume.profile.TryGet(out _dof);
            _t = 1f;
            Apply(0f);
        }

        private Focal Find(string id)
        {
            foreach (var f in focals) if (f != null && f.id == id) return f;
            return null;
        }

        /// <summary>Glides to the named focal point. Unknown ids are ignored.</summary>
        public void FocusOn(string id)
        {
            var f = Find(id);
            if (f == null || f.anchor == null || id == CurrentFocal) return;

            // Start from wherever the camera is right now (mid-move included) so moves chain smoothly.
            float e = TitleEase.InOutCubic(Mathf.Clamp01(_t));
            _fromPos = Vector3.Lerp(_fromPos, _toPos, e);
            _fromRot = Quaternion.Slerp(_fromRot, _toRot, e);
            _fromFov = Mathf.Lerp(_fromFov, _toFov, e);
            _fromFocus = Mathf.Lerp(_fromFocus, _toFocus, e);

            _toPos = f.anchor.position;
            _toRot = f.anchor.rotation;
            _toFov = f.fov;
            _toFocus = f.focusDistance;

            float dist = Vector3.Distance(_fromPos, _toPos);
            float ang = Quaternion.Angle(_fromRot, _toRot);
            _duration = Mathf.Clamp(moveDuration * Mathf.Max(dist / 12f, ang / 70f), minMoveDuration, moveDuration * 1.4f);
            _t = 0f;
            CurrentFocal = id;
        }

        private void LateUpdate()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            if (_t < 1f) _t = Mathf.Min(1f, _t + dt / Mathf.Max(0.01f, _duration));

            // Mouse lean: a degree or so toward the pointer, smoothed.
            Vector2 target = Vector2.zero;
            var m = Mouse.current;
            if (m != null && Screen.width > 0 && Screen.height > 0)
            {
                Vector2 p = m.position.ReadValue();
                target = new Vector2(p.x / Screen.width - 0.5f, p.y / Screen.height - 0.5f) * 2f;
                target = Vector2.ClampMagnitude(target, 1f);
            }
            _lean = Vector2.Lerp(_lean, target, TitleEase.Damp(mouseLeanSharpness, dt));
            Apply(dt);
        }

        private void Apply(float dt)
        {
            float e = TitleEase.InOutCubic(_t);
            Vector3 pos = Vector3.Lerp(_fromPos, _toPos, e);
            Quaternion rot = Quaternion.Slerp(_fromRot, _toRot, e);
            float fov = Mathf.Lerp(_fromFov, _toFov, e);

            // Breathing: low-frequency Perlin on each axis, centred on 0.
            float s = Time.unscaledTime * breatheSpeed;
            Vector3 n = new Vector3(Noise(s, 0f), Noise(s, 13.7f), Noise(s, 29.1f));
            Vector3 r = new Vector3(Noise(s * 0.8f, 47.3f), Noise(s * 0.8f, 61.9f), Noise(s * 0.6f, 83.2f) * 0.35f);

            pos += rot * (n * breathePosition);
            rot = rot * Quaternion.Euler(r.x * breatheRotation - _lean.y * mouseLeanDegrees,
                                         r.y * breatheRotation + _lean.x * mouseLeanDegrees,
                                         r.z * breatheRotation);
            transform.SetPositionAndRotation(pos, rot);
            if (_cam != null) _cam.fieldOfView = fov;
            if (_dof != null) _dof.focusDistance.value = Mathf.Lerp(_fromFocus, _toFocus, e);
        }

        private float Noise(float t, float offset) => (Mathf.PerlinNoise(t + _seed, offset + _seed * 0.37f) - 0.5f) * 2f;
    }
}
