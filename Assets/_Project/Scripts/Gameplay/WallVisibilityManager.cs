using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class WallVisibilityManager : MonoBehaviour
{
    public static WallVisibilityManager Instance { get; private set; }

    [Header("Visibility Settings")]
    [Tooltip("The height of the foundation/floor surface.")]
    [Range(0f, 1.5f)]
    [SerializeField] private float foundationHeight = 1.06f;

    [Tooltip("The amount of wall that stays visible above the foundation in 'Cut' mode.")]
    [SerializeField] private float cutHeight = 1.25f;

    [Tooltip("How long the slide animation takes (seconds).")]
    [SerializeField] private float slideDuration = 2.0f;

    [Header("Audio")]
    [Tooltip("The sound played while walls are sliding.")]
    [SerializeField] private AudioClip slideSound;
    private AudioSource _audioSource;

    [Header("Material Settings")]
    [Tooltip("The transparent material used when walls are lowered.")]
    [SerializeField] private Material loweredMaterial;

    [Tooltip("The normal material used when walls are raised.")]
    [SerializeField] private Material raisedMaterial;

    [Header("Layer Configuration")]
    [Tooltip("The layer assigned to your main wall objects.")]
    [SerializeField] private LayerMask wallLayer;

    [Tooltip("Include layers (Props/Decor) for objects sitting on top of walls that should vanish.")]
    [SerializeField] private LayerMask overlappingDecorLayers;

    private List<WallData> _trackedWalls = new();
    private List<Renderer> _dynamicallyFoundDecor = new();
    // Renderers of WallMountedDecor items hidden because their wall was lowered below them.
    private readonly List<Renderer> _hiddenMountedDecor = new();
    private Dictionary<Renderer, Material[]> _ghostedLightOriginalMaterials = new();
    private WallVisibilityMode _currentMode = WallVisibilityMode.Full;
    private Coroutine _activeSlideCoroutine;

    // Full  = walls at their normal top height (solid mesh).
    // Mid   = walls dropped halfway toward their resting spot (transparent).
    // Lowered = walls dropped all the way to their resting spot (transparent).
    public enum WallVisibilityMode { Full, Mid, Lowered }

    private class WallData
    {
        public Transform transform;
        public List<Renderer> renderers;
        // Renderers that were switched off when the wall was first tracked (e.g. the ShippingDoor's
        // debug TruckPivot / TruckNavPoint spheres). Raising the walls must never switch these on.
        public HashSet<Renderer> originallyHidden = new();
        public List<Material[]> originalMaterials;
        public Vector3 originalPosition;
        public float originalWorldTopY;
        public Collider mainCollider;
        public bool isInitialized = false;
    }

    private void Awake()
    {
        if (Instance == null) Instance = this;
        else Destroy(gameObject);

        // Ensure AudioSource exists on the manager's GameObject
        _audioSource = GetComponent<AudioSource>();
        if (_audioSource == null)
        {
            _audioSource = gameObject.AddComponent<AudioSource>();
            _audioSource.playOnAwake = false;
            _audioSource.loop = true;
            _audioSource.spatialBlend = 0f; // 2D sound for global feedback
        }
    }

    private void Start() => RefreshWallList();

    public void RefreshWallList()
    {
        RoomDropIn.FinishAll();   // a room still falling in must not be recorded mid-air
        _trackedWalls.RemoveAll(w => w.transform == null);

        GameObject[] allObjects = Object.FindObjectsByType<GameObject>();
        foreach (GameObject obj in allObjects)
        {
            if (((1 << obj.layer) & wallLayer.value) != 0)
            {
                if (obj.transform.parent != null && ((1 << obj.transform.parent.gameObject.layer) & wallLayer.value) != 0)
                    continue;

                if (obj.GetComponentInParent<PlacedObject>() is { level: 1 }) continue;   // upstairs walls get shorter instead (FloorView)

                WallData existing = _trackedWalls.Find(w => w.transform == obj.transform);
                if (existing == null)
                {
                    Renderer[] rends = obj.GetComponentsInChildren<Renderer>(true);
                    if (rends.Length == 0) continue;

                    Collider col = obj.GetComponent<Collider>() ?? obj.GetComponentInChildren<Collider>();
                    WallData data = new WallData { transform = obj.transform, renderers = new List<Renderer>(rends), mainCollider = col };
                    InitializeOriginalState(data);
                    _trackedWalls.Add(data);
                }
            }
        }
    }

    private void InitializeOriginalState(WallData wall)
    {
        if (wall.isInitialized) return;
        wall.originalPosition = wall.transform.position;
        wall.originalMaterials = new List<Material[]>();

        foreach (var r in wall.renderers)
        {
            if (r == null) continue;

            wall.originalMaterials.Add(r.sharedMaterials);
            if (!r.enabled || !r.gameObject.activeInHierarchy) wall.originallyHidden.Add(r);
        }
        wall.originalWorldTopY = VisibleTopY(wall.renderers, wall.transform.position.y);
        wall.isInitialized = true;
    }

    /// <summary>Top of what can be seen. The ShippingDoor's invisible TruckPivot spheres stick out 25 cm above its wall; counting them
    /// lowered every door 25 cm further than the walls beside it (Mr Savage, 2026-12-22).</summary>
    public static float VisibleTopY(List<Renderer> renderers, float fallback)
    {
        float top = float.MinValue;
        foreach (var r in renderers)
            if (r != null && r.enabled && r.gameObject.activeInHierarchy) top = Mathf.Max(top, r.bounds.max.y);
        return top > float.MinValue ? top : fallback;
    }

    /// <summary>A wall that got lower or higher (a deck came or went over its room): where its top is when it stands up.</summary>
    public void Remeasure(Transform piece)
    {
        var wall = _trackedWalls.Find(w => w.transform == piece);
        if (wall == null) return;
        foreach (var r in wall.renderers) if (r != null) { if (r.enabled) wall.originallyHidden.Remove(r); else wall.originallyHidden.Add(r); }
        wall.originalWorldTopY = VisibleTopY(wall.renderers, piece.position.y) + wall.originalPosition.y - piece.position.y;
    }

    public void SetVisibilityMode(WallVisibilityMode mode)
    {
        if (_currentMode == mode) return;
        _currentMode = mode;
        RoomService.FitHeights();   // what stands on an outside wall above the deck goes before the walls sink
        RefreshWallList();

        // No walls placed yet — there's nothing to slide, so skip the coroutine entirely
        // rather than let it play slideSound for a no-op transition.
        if (_trackedWalls.Count == 0) return;

        if (_activeSlideCoroutine != null) StopCoroutine(_activeSlideCoroutine);
        _activeSlideCoroutine = StartCoroutine(SlideWallsRoutine());
    }

    public WallVisibilityMode CurrentMode => _currentMode;

    /// <summary>Walls just built while the others are down: they follow, once they have finished falling into place.</summary>
    public void FitNewWalls()
    {
        if (_currentMode == WallVisibilityMode.Full) return;
        StopCoroutine(nameof(FitWhenLanded));
        StartCoroutine(nameof(FitWhenLanded));
    }

    private IEnumerator FitWhenLanded()
    {
        do yield return null; while (RoomDropIn.Playing);
        if (_currentMode == WallVisibilityMode.Full) yield break;
        RefreshWallList();
        if (_activeSlideCoroutine != null) StopCoroutine(_activeSlideCoroutine);
        _activeSlideCoroutine = StartCoroutine(SlideWallsRoutine());
    }

    // Three-stage stepping: Full → Mid → Lowered (down) and back (up). Clamped at the ends,
    // so it takes two "down" clicks to go all the way down and two "up" to come all the way up.
    public void StepDown() => SetVisibilityMode((WallVisibilityMode)Mathf.Min((int)_currentMode + 1, (int)WallVisibilityMode.Lowered));
    public void StepUp()   => SetVisibilityMode((WallVisibilityMode)Mathf.Max((int)_currentMode - 1, (int)WallVisibilityMode.Full));

    // The height most wall segments share (rounded to kill float-precision near-misses). Segments
    // like ShippingDoor carry a taller bounds box than a plain wall panel and would otherwise skew
    // the Mid-mode target — see the comment in SlideWallsRoutine.
    private float GetMostCommonTopY()
    {
        var counts = new Dictionary<float, int>();
        float best = foundationHeight + cutHeight;
        int bestCount = 0;

        foreach (var wall in _trackedWalls)
        {
            if (wall.transform == null) continue;
            float key = Mathf.Round(wall.originalWorldTopY * 1000f) / 1000f;
            counts.TryGetValue(key, out int c);
            c++;
            counts[key] = c;
            if (c > bestCount) { bestCount = c; best = key; }
        }
        return best;
    }

    private IEnumerator SlideWallsRoutine()
    {
        if (_audioSource != null && slideSound != null)
        {
            _audioSource.clip = slideSound;
            _audioSource.Play();
        }

        Dictionary<WallData, Vector3> startPositions = new Dictionary<WallData, Vector3>();
        Dictionary<WallData, Vector3> endPositions = new Dictionary<WallData, Vector3>();
        float targetTopY = foundationHeight + cutHeight;

        // Mid must also converge on ONE shared absolute height, the same way Lowered converges on
        // targetTopY. Segments like ShippingDoor carry a taller bounds (door track/header) than a
        // plain wall panel, so a per-wall PROPORTIONAL halfway point (old: loweredDelta * 0.5f) put
        // taller segments at a lower absolute Y than their neighbours at Mid — a visible notch in the
        // top line even though Lowered (which targets an absolute Y regardless of origin) looked flush.
        // Use the most common wall top height as the reference "full" height so outliers snap level.
        float referenceTopY = GetMostCommonTopY();
        float midTargetTopY = Mathf.Lerp(referenceTopY, targetTopY, 0.5f);

        // Wall-mounted items are judged again on every move: show them all, then hide the ones the new wall top no longer covers.
        foreach (var r in _hiddenMountedDecor) if (r != null) r.enabled = true;
        _hiddenMountedDecor.Clear();
        var endTopY = new Dictionary<Transform, float>();

        foreach (var wall in _trackedWalls)
        {
            if (wall.transform == null) continue;
            startPositions[wall] = wall.transform.position;

            // Full drop distance (negative) needed for this wall to reach its resting spot.
            float loweredDelta = (wall.originalWorldTopY > targetTopY) ? targetTopY - wall.originalWorldTopY : 0f;
            float midDelta = (wall.originalWorldTopY > midTargetTopY) ? midTargetTopY - wall.originalWorldTopY : 0f;

            float appliedDelta = _currentMode switch
            {
                WallVisibilityMode.Mid => midDelta,
                WallVisibilityMode.Lowered => loweredDelta,
                _ => 0f
            };

            Vector3 targetPos = new Vector3(wall.originalPosition.x, wall.originalPosition.y + appliedDelta, wall.originalPosition.z);
            endPositions[wall] = targetPos;
            endTopY[wall.transform] = wall.originalWorldTopY + appliedDelta;

            if (_currentMode == WallVisibilityMode.Full)
            {
                foreach (var r in wall.renderers)
                    if (r != null && !wall.originallyHidden.Contains(r)) r.enabled = true;
                SetWallMaterials(wall, false);
                foreach (var decor in _dynamicallyFoundDecor) if (decor != null) decor.enabled = true;
                RestoreGhostedLights();
            }
            else if (_currentMode == WallVisibilityMode.Mid)
            {
                // Mid is solid too — restore the normal material (covers raising back up from Lowered).
                SetWallMaterials(wall, false);
            }
        }

        float elapsed = 0f;
        while (elapsed < slideDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.SmoothStep(0f, 1f, elapsed / slideDuration);

            foreach (var wall in _trackedWalls)
            {
                if (wall.transform == null) continue;
                wall.transform.position = Vector3.Lerp(startPositions[wall], endPositions[wall], t);
            }
            yield return null;
        }

        // Colliders must follow the final transforms before the decor scans below read their bounds.
        foreach (var wall in _trackedWalls)
            if (wall.transform != null) wall.transform.position = endPositions[wall];
        Physics.SyncTransforms();

        foreach (var wall in _trackedWalls)
        {
            if (wall.transform == null) continue;
            wall.transform.position = endPositions[wall];

            // Only the fully Lowered stage uses the transparent material; Mid stays solid.
            if (_currentMode == WallVisibilityMode.Lowered)
            {
                SetWallMaterials(wall, true);
                if (wall.mainCollider != null)
                    HideFloatingObjectsAbove(wall.mainCollider);
            }
        }

        // Light fixtures (e.g. Round Light) are placed freely anywhere in the room —
        // ignorePlacementRules means they aren't tied to any wall's footprint or collider,
        // so find them directly by component instead of relying on a physics scan.
        if (_currentMode == WallVisibilityMode.Lowered)
            GhostAllLightFixtures();

        if (_currentMode != WallVisibilityMode.Full)
            HideMountedDecorAbove(endTopY);

        if (_currentMode == WallVisibilityMode.Full) _dynamicallyFoundDecor.Clear();
        if (_audioSource != null) _audioSource.Stop();
        _activeSlideCoroutine = null;
    }

    private void SetWallMaterials(WallData wall, bool useLowered)
    {
        if (wall == null || wall.renderers == null) return;

        for (int i = 0; i < wall.renderers.Count; i++)
        {
            Renderer r = wall.renderers[i];
            if (r == null) continue;

            if (useLowered && loweredMaterial != null)
            {
                Material[] mats = new Material[r.sharedMaterials.Length];
                for (int j = 0; j < mats.Length; j++) mats[j] = loweredMaterial;
                r.sharedMaterials = mats;
            }
            else
            {
                if (i < wall.originalMaterials.Count)
                {
                    r.sharedMaterials = wall.originalMaterials[i];
                }
                else if (raisedMaterial != null)
                {
                    Material[] mats = new Material[r.sharedMaterials.Length];
                    for (int j = 0; j < mats.Length; j++) mats[j] = raisedMaterial;
                    r.sharedMaterials = mats;
                }
            }
        }
    }

    // Things hung on a lowered wall (WallMountedDecor) that would now stick up above its top are hidden;
    // the next move shows them again first. Runs once per toggle, not per frame.
    private void HideMountedDecorAbove(Dictionary<Transform, float> wallTopY)
    {
        var decor = Object.FindObjectsByType<WallMountedDecor>();
        var sticksUp = new HashSet<(Transform, int)>();
        foreach (var d in decor)
        {
            if (d.wall == null || !wallTopY.TryGetValue(d.wall, out float top)) continue;
            foreach (var r in d.GetComponentsInChildren<Renderer>(false))
                if (r.enabled && r.bounds.max.y > top + 0.02f) { sticksUp.Add((d.wall, d.group)); break; }
        }
        if (sticksUp.Count == 0) return;
        foreach (var d in decor)
        {
            if (d.wall == null || !sticksUp.Contains((d.wall, d.group))) continue;
            foreach (var r in d.GetComponentsInChildren<Renderer>(false))
            {
                if (!r.enabled) continue;
                r.enabled = false;
                _hiddenMountedDecor.Add(r);
            }
        }
    }

    private void HideFloatingObjectsAbove(Collider wallCollider)
    {
        Bounds b = wallCollider.bounds;
        Vector3 scanCenter = new Vector3(b.center.x, b.max.y + 2.5f, b.center.z);
        Vector3 scanHalfExtents = new Vector3(b.extents.x * 0.95f, 2.5f, b.extents.z * 0.95f);
        // Never scan other WALLS: every lowered wall is a decor candidate too, and a neighbour's
        // collider bounds can still be stale (Physics hasn't synced the slide yet), which made one
        // wall "hide" a corner's renderer and left a gap in the lowered wall line.
        Collider[] hits = Physics.OverlapBox(scanCenter, scanHalfExtents, wallCollider.transform.rotation, overlappingDecorLayers & ~wallLayer.value);

        foreach (var hit in hits)
        {
            if (hit.gameObject == wallCollider.gameObject || hit.transform.IsChildOf(wallCollider.transform)) continue;
            // A wall never hides the building it belongs to (e.g. the break room's room-sized click trigger).
            if (wallCollider.transform.IsChildOf(hit.transform)) continue;
            // A rack stands on the floor, however close to the wall: its upper levels used to vanish and left their labels in the air (2026-12-27).
            var placed = hit.GetComponentInParent<PlacedObject>();
            if (placed != null && placed.data != null && placed.data.category == "Racking") continue;
            Renderer r = hit.GetComponent<Renderer>() ?? hit.GetComponentInChildren<Renderer>();
            if (r == null || !r.enabled || IsLightFixtureRenderer(r)) continue;

            r.enabled = false;
            _dynamicallyFoundDecor.Add(r);
        }
    }

    // Finds every non-Directional Light in the scene and ghosts its housing mesh
    // renderer(s) with the same transparent material used on lowered walls. Runs once
    // per Lowered transition rather than per-wall, since fixtures like Round Light
    // (ignorePlacementRules = true) can be placed anywhere in the room.
    private void GhostAllLightFixtures()
    {
        Light[] sceneLights = Object.FindObjectsByType<Light>(FindObjectsInactive.Include);
        foreach (var sceneLight in sceneLights)
        {
            if (sceneLight == null || sceneLight.type == LightType.Directional) continue;

            Transform housingParent = sceneLight.transform.parent;
            if (housingParent == null) continue;
            // Only light fixtures the player PLACED (they sit on a PlacedObject). Street lights in the neighbourhood are
            // Lights too, and their parent is the whole town group: ghosting "everything under the light's parent" turned
            // the entire neighbourhood transparent when the walls were fully lowered (Mr Savage, 2026-12-20).
            var placed = sceneLight.GetComponentInParent<PlacedObject>();
            if (placed == null || !housingParent.IsChildOf(placed.transform)) continue;

            Renderer[] housingRenderers = housingParent.GetComponentsInChildren<Renderer>(true);
            foreach (var r in housingRenderers)
            {
                if (r != null && r.transform != sceneLight.transform)
                    GhostLightRenderer(r);
            }
        }
    }

    // Applies the same transparent material used on lowered walls to a light fixture's
    // renderer, remembering its original materials so RestoreGhostedLights() can revert it.
    private void GhostLightRenderer(Renderer r)
    {
        if (r == null || loweredMaterial == null || _ghostedLightOriginalMaterials.ContainsKey(r)) return;

        _ghostedLightOriginalMaterials[r] = r.sharedMaterials;
        Material[] mats = new Material[r.sharedMaterials.Length];
        for (int i = 0; i < mats.Length; i++) mats[i] = loweredMaterial;
        r.sharedMaterials = mats;
    }

    // Restores the original materials on every light fixture renderer that was ghosted
    // while walls were lowered.
    private void RestoreGhostedLights()
    {
        foreach (var kvp in _ghostedLightOriginalMaterials)
        {
            if (kvp.Key != null) kvp.Key.sharedMaterials = kvp.Value;
        }
        _ghostedLightOriginalMaterials.Clear();
    }

    // True if this renderer belongs to a light fixture's housing (sibling of, parent of,
    // or child of a Light component) — used by the per-wall decor scan to skip fixtures
    // so GhostAllLightFixtures() is the single source of truth for ghosting them.
    private static bool IsLightFixtureRenderer(Renderer candidate)
    {
        if (candidate == null) return false;

        Light[] sceneLights = Object.FindObjectsByType<Light>(FindObjectsInactive.Include);
        Transform rendererTransform = candidate.transform;

        foreach (var sceneLight in sceneLights)
        {
            if (sceneLight == null) continue;

            Transform lightTransform = sceneLight.transform;
            if (rendererTransform == lightTransform
                || rendererTransform.IsChildOf(lightTransform)
                || lightTransform.IsChildOf(rendererTransform)
                || (rendererTransform.parent != null && rendererTransform.parent == lightTransform.parent))
            {
                return true;
            }
        }

        return false;
    }

    public LayerMask GetDynamicPlacementMask(LayerMask defaultBaseMask) => _currentMode == WallVisibilityMode.Full ? defaultBaseMask : (defaultBaseMask & ~wallLayer);
}