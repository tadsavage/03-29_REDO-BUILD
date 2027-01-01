using System.Collections.Generic;
using GameCore.Building.Roof;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// Wall-mounted interactive fire sprinkler test control box (2027-01-01).
/// Automatically mounts onto the inside face of an interior warehouse wall (with a red riser conduit pipe
/// running up to the ceiling pipes). In V mode, walk up and press [F] to trigger or stop a live sprinkler test.
/// </summary>
public class SprinklerTestPanel : MonoBehaviour
{
    public static SprinklerTestPanel Instance { get; private set; }
    public static readonly List<SprinklerTestPanel> All = new();

    public const float InteractRange = 2.6f;

    private GameObject _box;
    private Transform _button;
    private Renderer _beacon;
    private Material _boxMat, _trimMat, _btnMat, _beaconMat, _collarMat, _labelMat;
    private Texture2D _labelTex;
    private AudioSource _audio;
    private AudioClip _onClip, _offClip;
    private PlacedObject _hostWall;
    private Vector3 _btnRestLocal;
    private bool _active;
    private float _btnPress;
    private float _nextMountCheck;
    private int _roofVersion = -1;

    public bool Active => _active;
    public Vector3 ButtonPoint => _button != null ? _button.position : transform.position;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
        All.Clear();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        Ensure();
    }

    private static void OnSceneLoaded(Scene s, LoadSceneMode m) => Ensure();

    private static void Ensure()
    {
        if (Instance != null) return;
        if (SceneLookup.Grid == null) return;
        var go = new GameObject("SprinklerTestPanel");
        DontDestroyOnLoad(go);
        Instance = go.AddComponent<SprinklerTestPanel>();
    }

    private void OnEnable() => All.Add(this);
    private void OnDisable() => All.Remove(this);

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
        if (_active) FireSprinklerSystem.SetTestAll(false);
        if (_box != null) Destroy(_box);
        if (_boxMat != null) Destroy(_boxMat);
        if (_trimMat != null) Destroy(_trimMat);
        if (_btnMat != null) Destroy(_btnMat);
        if (_beaconMat != null) Destroy(_beaconMat);
        if (_collarMat != null) Destroy(_collarMat);
        if (_labelMat != null) Destroy(_labelMat);
        if (_labelTex != null) Destroy(_labelTex);
    }

    public bool CanInteract(Vector3 bossPos)
    {
        if (_box == null || !_box.activeInHierarchy) return false;
        Vector3 delta = ButtonPoint - bossPos;
        if (Mathf.Abs(delta.y) > 2.2f) return false;
        delta.y = 0f;
        return delta.sqrMagnitude <= InteractRange * InteractRange;
    }

    public void Toggle()
    {
        _active = !_active;
        _btnPress = 1f;
        FireSprinklerSystem.SetTestAll(_active);
        PlayFeedback(_active);
    }

    private void Update()
    {
        var roof = RoofService.Instance;
        if (roof == null || !roof.Built || roof.Grid == null) return;

        if (_hostWall == null || _roofVersion != roof.Version)
        {
            if (Time.unscaledTime >= _nextMountCheck)
            {
                _nextMountCheck = Time.unscaledTime + 1.0f;
                _roofVersion = roof.Version;
                TryMountOnWall(roof);
            }
        }

        if (_box == null) return;

        // Keep button synced if wall is lowered/hidden
        bool show = _hostWall != null && _hostWall.gameObject.activeInHierarchy;
        if (_box.activeSelf != show) _box.SetActive(show);
        if (!show) return;

        // Tactile push-in animation
        float targetPress = _active ? 0.45f : 0f;
        _btnPress = Mathf.MoveTowards(_btnPress, targetPress, Time.unscaledDeltaTime * 5.0f);
        if (_button != null)
            _button.localPosition = _btnRestLocal + Vector3.back * (_btnPress * 0.032f);

        // Beacon lamp pulse: calm green on standby, flashing bright red/amber while testing
        if (_beaconMat != null)
        {
            Color col;
            if (_active)
            {
                float flash = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 8.5f);
                col = Color.Lerp(new Color(0.55f, 0.06f, 0.04f), new Color(1.0f, 0.25f, 0.08f), flash);
            }
            else
            {
                col = new Color(0.18f, 0.72f, 0.28f);
            }
            SetColorAndEmission(_beaconMat, col, _active ? col * 1.4f : col * 0.45f);
        }
    }

    private void TryMountOnWall(RoofService roof)
    {
        var grid = roof.Grid;
        PlacedObject bestWall = null;
        Vector3 bestPos = Vector3.zero;
        Vector3 bestInward = Vector3.forward;
        float bestScore = float.MaxValue;

        foreach (var po in PlacedObjectRegistry.All)
        {
            if (po == null || po.data == null || po.data.category != "Walls") continue;
            if (po.data.objName != "Wall") continue; // solid plain wall segment only (no doors/windows)

            // Check both sides of the wall (local +Z and -Z) for an indoor roofed cell
            var t = po.transform;
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 inward = t.forward * side;
                Vector3 sample = t.position + inward * grid.CellSize;
                var cell = grid.WorldToCell(sample);
                if (!roof.HasRoofAt(cell)) continue;
                // Prefer walls slightly away from doors/racks with good open floor access
                bool occupied = false;
                var list = grid.GetObjectsInCell(cell);
                if (list != null)
                {
                    foreach (var e in list)
                        if (!e.isBuffer && e.data != null && e.data.category == "Racking") { occupied = true; break; }
                }
                if (occupied) continue;

                // Score favors walls close to the south/front half so the player spots it right away
                float score = Mathf.Abs(po.gridY) * 0.4f + (po.gridX * 0.15f);
                if (score < bestScore)
                {
                    bestScore = score;
                    bestWall = po;
                    // Flush against interior wall face (0.175 m off center line), chest height (1.38 m above floor)
                    float floorY = SecondFloor.GroundTop;
                    bestPos = new Vector3(t.position.x, floorY + 1.38f, t.position.z) + inward * 0.19f;
                    bestInward = inward;
                }
            }
        }

        if (bestWall == null) return;

        _hostWall = bestWall;
        if (_box == null) BuildMesh();

        // Orient box so its +Z faces outward from the wall (into the room)
        _box.transform.SetPositionAndRotation(bestPos, Quaternion.LookRotation(bestInward, Vector3.up));
        _box.SetActive(true);

        // Stretch red riser conduit from box top straight up to ceiling deck height
        var pipe = _box.transform.Find("RiserPipe");
        if (pipe != null)
        {
            float topY = roof.DeckWorldY - 0.50f;
            float rise = Mathf.Max(1.0f, topY - (bestPos.y + 0.28f));
            pipe.localPosition = new Vector3(0f, 0.28f + rise * 0.5f, -0.025f);
            pipe.localScale = new Vector3(0.055f, rise, 0.055f);
        }
    }

    private void BuildMesh()
    {
        var sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        _boxMat = MakeMat(sh, new Color(0.68f, 0.13f, 0.11f), 0.35f, 0.2f);
        _trimMat = MakeMat(sh, new Color(0.20f, 0.22f, 0.24f), 0.40f, 0.45f);
        _collarMat = MakeMat(sh, new Color(0.86f, 0.68f, 0.16f), 0.32f, 0.1f);
        _btnMat = MakeMat(sh, new Color(0.92f, 0.16f, 0.12f), 0.72f, 0.05f);
        _beaconMat = MakeMat(sh, new Color(0.18f, 0.72f, 0.28f), 0.80f, 0.1f);
        _beaconMat.EnableKeyword("_EMISSION");

        _box = new GameObject("SprinklerTestBox");
        _box.transform.SetParent(transform, false);

        // Main red steel cabinet
        Part("Cabinet", PrimitiveType.Cube, _box.transform, Vector3.zero, new Vector3(0.42f, 0.56f, 0.11f), _boxMat);
        // Dark trim bezel on front face
        Part("Bezel", PrimitiveType.Cube, _box.transform, new Vector3(0f, 0f, 0.055f), new Vector3(0.36f, 0.50f, 0.02f), _trimMat);
        // Yellow safety collar around the test button
        Part("Collar", PrimitiveType.Cube, _box.transform, new Vector3(0f, -0.065f, 0.07f), new Vector3(0.20f, 0.20f, 0.022f), _collarMat);

        // Raised red TEST push-button (moves inward on press)
        var btn = Part("Button", PrimitiveType.Cube, _box.transform, new Vector3(0f, -0.065f, 0.095f), new Vector3(0.145f, 0.145f, 0.048f), _btnMat);
        _button = btn.transform;
        _btnRestLocal = _button.localPosition;

        // Status beacon lamp at top of cabinet
        var beaconGo = Part("Beacon", PrimitiveType.Sphere, _box.transform, new Vector3(0f, 0.195f, 0.078f), new Vector3(0.078f, 0.078f, 0.06f), _beaconMat);
        _beacon = beaconGo.GetComponent<Renderer>();

        // Sign label plate ("SPRINKLER / TEST")
        _labelTex = BuildLabelTexture();
        _labelMat = new Material(sh) { name = "SprinklerLabelMat" };
        if (_labelMat.HasProperty("_BaseMap")) _labelMat.SetTexture("_BaseMap", _labelTex);
        else _labelMat.mainTexture = _labelTex;
        if (_labelMat.HasProperty("_Smoothness")) _labelMat.SetFloat("_Smoothness", 0.25f);
        var lbl = GameObject.CreatePrimitive(PrimitiveType.Quad);
        DestroyImmediate(lbl.GetComponent<Collider>());
        lbl.name = "Label";
        lbl.transform.SetParent(_box.transform, false);
        lbl.transform.localPosition = new Vector3(0f, 0.095f, 0.070f);
        lbl.transform.localRotation = Quaternion.Euler(0f, 180f, 0f); // face +Z outward
        lbl.transform.localScale = new Vector3(0.32f, 0.105f, 1f);
        var lr = lbl.GetComponent<MeshRenderer>();
        lr.sharedMaterial = _labelMat;
        lr.shadowCastingMode = ShadowCastingMode.Off;

        // Crisp 3D lettering right over the label plate
        var txtGo = new GameObject("LabelText");
        txtGo.transform.SetParent(_box.transform, false);
        txtGo.transform.localPosition = new Vector3(0f, 0.088f, 0.074f);
        txtGo.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        var tm = txtGo.AddComponent<TextMesh>();
        tm.text = "SPRINKLER\nTEST";
        tm.fontSize = 48;
        tm.characterSize = 0.0085f;
        tm.alignment = TextAlignment.Center;
        tm.anchor = TextAnchor.MiddleCenter;
        tm.fontStyle = FontStyle.Bold;
        tm.color = new Color(0.12f, 0.12f, 0.12f);

        // Red riser conduit pipe connecting cabinet up to the ceiling sprinkler pipe
        Part("RiserPipe", PrimitiveType.Cube, _box.transform, new Vector3(0f, 2.5f, -0.025f), new Vector3(0.055f, 4.4f, 0.055f), _boxMat);
    }

    private static GameObject Part(string name, PrimitiveType type, Transform parent, Vector3 pos, Vector3 scale, Material mat)
    {
        var go = GameObject.CreatePrimitive(type);
        DestroyImmediate(go.GetComponent<Collider>());
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = scale;
        var mr = go.GetComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = ShadowCastingMode.Off;
        return go;
    }

    private static Material MakeMat(Shader sh, Color col, float smoothness, float metallic)
    {
        var m = new Material(sh);
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
        else m.color = col;
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
        return m;
    }

    private static void SetColorAndEmission(Material m, Color col, Color em)
    {
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
        else m.color = col;
        if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", em);
    }

    private static Texture2D BuildLabelTexture()
    {
        const int w = 256, h = 84;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        var bg = new Color32(236, 232, 220, 255);
        var border = new Color32(34, 34, 34, 255);
        var red = new Color32(172, 28, 24, 255);
        var px = new Color32[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                bool edge = x < 4 || x >= w - 4 || y < 4 || y >= h - 4;
                bool stripe = y >= h - 22 && !edge;
                px[y * w + x] = edge ? border : (stripe ? red : bg);
            }
        tex.SetPixels32(px);
        tex.Apply(false);
        return tex;
    }

    private void PlayFeedback(bool on)
    {
        if (_audio == null)
        {
            _audio = gameObject.AddComponent<AudioSource>();
            _audio.spatialBlend = 0f;
            _audio.playOnAwake = false;
            _audio.ignoreListenerPause = true;
            _onClip = BuildBeepClip(true);
            _offClip = BuildBeepClip(false);
        }
        _audio.PlayOneShot(on ? _onClip : _offClip, 0.45f);
    }

    private static AudioClip BuildBeepClip(bool on)
    {
        const int rate = 22050;
        int len = (int)(rate * (on ? 0.28f : 0.16f));
        var data = new float[len];
        float f = on ? 920f : 420f;
        for (int i = 0; i < len; i++)
        {
            float t = i / (float)rate;
            float env = Mathf.Clamp01(t / 0.01f) * Mathf.Clamp01((len / (float)rate - t) / 0.04f);
            float bell = Mathf.Sin(2f * Mathf.PI * f * t) + 0.35f * Mathf.Sin(2f * Mathf.PI * f * 2.02f * t);
            data[i] = bell * env * 0.45f;
        }
        var clip = AudioClip.Create("SprinklerButton", len, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }
}
