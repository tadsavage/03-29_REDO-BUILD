using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>Turns the avatar and moves the camera between the whole body (zoom 0) and the face (zoom 1). The mouse arrives through the screen
/// (AvatarCreatorUI), the keys are read here: A / D turn, F jumps between body and face. Works while the game is paused.</summary>
public class AvatarCameraController : MonoBehaviour
{
    [SerializeField] private Camera _camera;
    [Tooltip("What turns: the avatar stands on it.")]
    [SerializeField] private Transform _turntable;
    [Tooltip("Hangs on the turntable, so the badge always shows the face.")]
    [SerializeField] private Camera _badgeCamera;
    [SerializeField] private Volume _volume;

    [Header("Whole body / face")]
    [SerializeField] private float _farDistance = 6.6f;
    [SerializeField] private float _nearDistance = 1.55f;
    [SerializeField] private float _farAim = 1.02f;
    [SerializeField] private float _farFocal = 110f, _nearFocal = 42f;
    [SerializeField] private float _degreesPerPixel = 0.45f, _keyDegreesPerSecond = 130f;

    private float _zoom, _wantedZoom, _yaw, _wantedYaw, _face = 1.66f, _wantedFace = 1.66f;
    private DepthOfField _blur;

    /// <summary>0 = whole body, 1 = face.</summary>
    public float Zoom { get => _wantedZoom; set { _wantedZoom = Mathf.Clamp01(value); ZoomChanged?.Invoke(_wantedZoom); } }
    public bool OnFace => _wantedZoom > 0.5f;
    public event System.Action<float> ZoomChanged;

    /// <summary>Keys do nothing while this says so (a name is being typed, a window is open).</summary>
    public System.Func<bool> KeysBlocked;

    public Camera BadgeCamera => _badgeCamera;

    private void Awake()
    {
        if (_volume != null && _volume.profile.TryGet(out _blur)) _blur.active = true;   // .profile = a copy of our own
        Snap();
    }

    public void Drag(float pixels) => _wantedYaw -= pixels * _degreesPerPixel;
    public void Turn(float degrees) => _wantedYaw += degrees;
    public void ToggleFace() => Zoom = OnFace ? 0f : 1f;

    /// <summary>The face is higher up on a tall manager.</summary>
    public void SetHeight(float cm) => _wantedFace = 1.655f * (cm / 100f / AvatarAppearanceController.RestHeight);

    public void Snap() { _zoom = _wantedZoom; _yaw = _wantedYaw; _face = _wantedFace; Place(); }

    private void Update()
    {
        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
        var keys = Keyboard.current;
        if (keys != null && (KeysBlocked == null || !KeysBlocked()))
        {
            if (keys.aKey.isPressed) Turn(_keyDegreesPerSecond * dt);
            if (keys.dKey.isPressed) Turn(-_keyDegreesPerSecond * dt);
            if (keys.fKey.wasPressedThisFrame) ToggleFace();
        }
        float k = 1f - Mathf.Exp(-9f * dt);
        _zoom = Mathf.Lerp(_zoom, _wantedZoom, k);
        _yaw = Mathf.Lerp(_yaw, _wantedYaw, 1f - Mathf.Exp(-16f * dt));
        _face = Mathf.Lerp(_face, _wantedFace, k);
        Place();
    }

    private void Place()
    {
        if (_turntable != null) _turntable.localRotation = Quaternion.Euler(0f, 180f + _yaw, 0f);
        float floor = _turntable != null ? _turntable.localPosition.y : 0f;
        float tall = Mathf.Max(1f, _face / 1.655f), far = _farDistance * tall;           // a tall manager keeps their head in the picture
        float distance = far * Mathf.Pow(_nearDistance / far, _zoom);                     // even steps feel even
        if (_camera != null)
        {
            var aim = new Vector3(0f, Mathf.Lerp(_farAim * tall, floor + _face - 0.04f, Mathf.Clamp01((far - distance) / (far - _nearDistance))), 0f);
            _camera.transform.localPosition = aim + new Vector3(0f, 0.12f * (1f - _zoom), -distance);
            _camera.transform.localRotation = Quaternion.LookRotation(aim - _camera.transform.localPosition);
        }
        if (_badgeCamera != null) _badgeCamera.transform.localPosition = new Vector3(0f, _face - 0.07f, 1.5f);
        if (_blur == null) return;
        _blur.focusDistance.Override(distance);
        _blur.focalLength.Override(Mathf.Lerp(_farFocal, _nearFocal, _zoom));
    }
}
