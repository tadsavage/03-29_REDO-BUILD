using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

/// <summary>The avatar creator: pedestal, warehouse, cameras and screen in one prefab. From the title menu it is the scene AvatarCreator. During a game it is put
/// over the running warehouse instead: NOT as a second scene, because many services start afresh on every scene load, whatever the mode (2026-12-26).
/// While it is open the game's cameras, lights and screens are off and the clock stands still; closing puts back exactly what was there.</summary>
[DefaultExecutionOrder(-300)]
public class AvatarCreatorStage : MonoBehaviour
{
    public const string SceneName = "AvatarCreator";
    private const string PrefabPath = "AvatarCreator/AvatarCreatorStage";
    private static readonly Vector3 FarAway = new(0f, -2000f, 0f);

    [Header("Air and ambient light")]
    [SerializeField] private Color _sky = new(0.42f, 0.47f, 0.56f);
    [SerializeField] private Color _equator = new(0.30f, 0.34f, 0.41f);
    [SerializeField] private Color _ground = new(0.17f, 0.18f, 0.21f);
    [SerializeField] private Color _haze = new(0.24f, 0.29f, 0.37f);
    [SerializeField] private float _hazeFrom = 8.5f, _hazeTo = 34f;

    private static AvatarCreatorStage s_open;
    private static bool s_opening;

    private readonly List<Behaviour> _off = new();
    private readonly List<(VisualElement root, StyleFloat opacity)> _hidden = new();
    private System.Action _restoreAir;
    private float _clock = 1f;

    /// <summary>Open over a running game (not from the title menu).</summary>
    public static bool InGame => s_open != null;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { s_open = null; s_opening = false; }

    public static void OpenFromMenu() { Time.timeScale = 1f; SceneManager.LoadScene(SceneName); }

    public static void OpenInGame()
    {
        if (s_open != null) return;
        var prefab = Resources.Load<GameObject>(PrefabPath);
        if (prefab == null) { Debug.LogWarning($"[AvatarCreator] Resources/{PrefabPath} is missing: run Tools > Avatar Creator > Build Scene."); return; }
        s_opening = true;
        try { Instantiate(prefab, FarAway, Quaternion.identity); }
        finally { s_opening = false; }
    }

    public void Close()
    {
        if (s_open == this) Destroy(gameObject);
        else GameCore.TitleMenu.TitleMenuScene.Load();
    }

    private void Awake()
    {
        if (s_opening) { s_open = this; HideGame(); }
        ApplyAir();
        RenderPipelineManager.beginContextRendering += KeepAir;
    }

    /// <summary>The game's sky and day clock write their own colours every frame: ours go last, right before drawing.</summary>
    private void KeepAir(ScriptableRenderContext _, List<Camera> __) => SetAir();

    private void OnDestroy()
    {
        RenderPipelineManager.beginContextRendering -= KeepAir;
        if (s_open != this) return;
        s_open = null;
        UIModalGuard.Pop(this);
        _restoreAir?.Invoke();
        foreach (var b in _off) if (b != null) b.enabled = true;
        foreach (var (root, opacity) in _hidden) root.style.opacity = opacity;
        Time.timeScale = _clock;
    }

    private void HideGame()
    {
        _clock = Time.timeScale;
        Time.timeScale = 0f;
        UIModalGuard.PushBlocking(this);
        TurnOff(FindObjectsByType<Camera>(FindObjectsInactive.Exclude), c => c.targetTexture == null);
        TurnOff(FindObjectsByType<FreeLookCamera>(FindObjectsInactive.Exclude));
        TurnOff(FindObjectsByType<Light>(FindObjectsInactive.Exclude));
        TurnOff(FindObjectsByType<AudioListener>(FindObjectsInactive.Exclude));
        TurnOff(FindObjectsByType<Canvas>(FindObjectsInactive.Exclude));
        // Without the game's full-screen passes, which make this scene much darker. Per camera: swapping the pipeline in a running game has crashed Unity.
        foreach (var cam in GetComponentsInChildren<Camera>(true)) cam.GetUniversalAdditionalCameraData().SetRenderer(EmployeePhotoBooth.PortraitRendererIndex());
        foreach (var doc in FindObjectsByType<UIDocument>(FindObjectsInactive.Exclude))
        {
            var root = doc.rootVisualElement;
            if (doc.transform.IsChildOf(transform) || root == null) continue;
            _hidden.Add((root, root.style.opacity));
            root.style.opacity = 0f;      // still there and still laid out: nothing in the game hears of it
        }
    }

    private void TurnOff<T>(T[] all, System.Func<T, bool> which = null) where T : Behaviour
    {
        foreach (var b in all)
        {
            if (!b.enabled || b.transform.IsChildOf(transform) || (which != null && !which(b))) continue;
            b.enabled = false;
            _off.Add(b);
        }
    }

    private void ApplyAir()
    {
        var mode = RenderSettings.ambientMode; var sky = RenderSettings.ambientSkyColor; var equator = RenderSettings.ambientEquatorColor; var ground = RenderSettings.ambientGroundColor;
        var probe = RenderSettings.ambientProbe; float intensity = RenderSettings.ambientIntensity;
        bool fog = RenderSettings.fog; var fogMode = RenderSettings.fogMode; var fogColor = RenderSettings.fogColor;
        float from = RenderSettings.fogStartDistance, to = RenderSettings.fogEndDistance;
        _restoreAir = () =>
        {
            RenderSettings.ambientMode = mode; RenderSettings.ambientSkyColor = sky; RenderSettings.ambientEquatorColor = equator; RenderSettings.ambientGroundColor = ground;
            RenderSettings.ambientIntensity = intensity; RenderSettings.ambientProbe = probe;
            RenderSettings.fog = fog; RenderSettings.fogMode = fogMode; RenderSettings.fogColor = fogColor;
            RenderSettings.fogStartDistance = from; RenderSettings.fogEndDistance = to;
        };
        SetAir();
    }

    private void SetAir()
    {
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = _sky; RenderSettings.ambientEquatorColor = _equator; RenderSettings.ambientGroundColor = _ground;
        RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Linear; RenderSettings.fogColor = _haze;
        RenderSettings.fogStartDistance = _hazeFrom; RenderSettings.fogEndDistance = _hazeTo;
    }
}
