using UnityEngine;

/// <summary>
/// What makes the ambulance an ambulance (Mr Savage, 2026-12-22): the strobing lamps over the cab, the siren, wheels that turn, and the
/// crew and stretcher it brings. Driving is <see cref="EmployeeCar.EmergencyRun"/>; who it is sent for is <see cref="AmbulanceService"/>.
/// The strobe and siren run on real time, so 3x game speed does not make them frantic; both stop while the game is paused.
/// </summary>
public class AmbulanceVehicle : MonoBehaviour
{
    [Header("Lamps")]
    [SerializeField] private Renderer leftLamp;
    [SerializeField] private Renderer rightLamp;
    [SerializeField] private Light leftLight;
    [SerializeField] private Light rightLight;
    [SerializeField, ColorUsage(false, true)] private Color leftGlow = new Color(9f, 0.35f, 0.2f);
    [SerializeField, ColorUsage(false, true)] private Color rightGlow = new Color(0.03f, 0.22f, 9f);
    [SerializeField] private float lightIntensity = 14f;
    [Tooltip("Seconds for one round: a double flash on the left, then a double flash on the right.")]
    [SerializeField] private float strobeRound = 0.8f;

    [Header("Siren")]
    [SerializeField] private AudioSource siren;
    [SerializeField, Range(0f, 1f)] private float sirenVolume = 0.35f;

    [Header("Wheels")]
    [SerializeField] private Transform[] wheels;
    [SerializeField] private float wheelRadius = 0.383f;

    [Header("Crew")]
    [SerializeField] private GameObject[] paramedics;
    [SerializeField] private GameObject stretcher;

    public bool Strobe = true, Siren = true;
    public GameObject[] Paramedics => paramedics;
    public GameObject Stretcher => stretcher;
    /// <summary>On the road behind the back doors.</summary>
    public Vector3 BackDoors => transform.position - transform.forward * 2.6f;

    private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
    private MaterialPropertyBlock _mpb;
    private EmployeeCar _car;
    private float _t, _volume;

    private void Awake() { _car = GetComponent<EmployeeCar>(); _mpb = new MaterialPropertyBlock(); }

    private void Update()
    {
        bool running = Time.timeScale > 0f;
        float dt = running ? Time.unscaledDeltaTime : 0f;
        _t = (_t + dt) % strobeRound;
        Lamp(leftLamp, leftLight, leftGlow, Strobe && Flash(_t / strobeRound));
        Lamp(rightLamp, rightLight, rightGlow, Strobe && Flash((_t / strobeRound + 0.5f) % 1f));

        if (siren != null)
        {
            _volume = Mathf.MoveTowards(_volume, Siren ? 1f : 0f, dt * 2f);   // winds down over half a second
            siren.volume = _volume * sirenVolume * AudioManager.GameVolumeLevel;
            bool play = running && _volume > 0f;
            if (play && !siren.isPlaying) siren.Play();
            else if (!play && siren.isPlaying) siren.Pause();
        }

        if (_car != null && wheels != null && _car.Speed > 0.01f)
        {
            float deg = _car.Speed * Time.deltaTime / Mathf.Max(0.05f, wheelRadius) * Mathf.Rad2Deg;
            foreach (var w in wheels) if (w != null) w.Rotate(transform.right, deg, Space.World);
        }
    }

    /// <summary>Two short flashes at the start of the lamp's half of the round (x = 0..1).</summary>
    public static bool Flash(float x) => x < 0.11f || x >= 0.19f && x < 0.30f;

    private void Lamp(Renderer r, Light l, Color glow, bool on)
    {
        if (r != null) { _mpb.SetColor(EmissionId, on ? glow : Color.black); r.SetPropertyBlock(_mpb); }
        if (l != null) l.intensity = on ? lightIntensity : 0f;
    }
}
