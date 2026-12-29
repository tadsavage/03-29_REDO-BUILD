using GameCore.Economy;
using GameCore.Inventory;
using UnityEngine;
using UnityEngine.InputSystem;
using System.Collections.Generic;

public class PalletBuilder : MonoBehaviour
{
    [Header("Product Config")]
    public GameObject casePrefab;
    [Range(0.1f, 3.0f)] public float maxTotalHeight = 1.0f;

    [Header("Optimizer Link")]
    [Tooltip("SKU whose CaseLength/Width/Height drive PalletOptimizer.OptimizeLoad — see the " +
             "'Auto-Compute Ti/Hi' button in the Pallet Builder inspector. Optional: leave null " +
             "to keep using the manual Ti/Hi override below untouched.")]
    public SkuData linkedSku;

    [Header("Optimizer Results (Read Only)")]
    [SerializeField] private string optimizerPatternDescription;
    [SerializeField] private float optimizerUtilizationPercent;
    [SerializeField] private float optimizerTotalHeightMeters;
    [SerializeField] private float optimizerTargetHeightMeters;

    [Header("Pallet Config")]
    // Real 40"x48" GMA pallet with a 0.165m deck height — world X axis = 48" (long), world Z axis = 40" (short).
    // X = 1.2192m (48"), H = 0.165m, Z = 1.016m (40"). Matches PalletOptimizer and SkuData.PltHeight.
    public Vector3 palletDimensions = new Vector3(1.2192f, 0.165f, 1.016f); // W(48"), H, L(40")

    [Header("Spacing Settings")]
    [Tooltip("Minimum horizontal distance between cases.")]
    [Range(0.01f, 0.2f)] public float spaceBetweenCases = 0.05f;
    [Tooltip("Fixed vertical gap between layers.")]
    [Range(0.0f, 0.25f)] public float verticalGap = 0.0f;

    [Header("Case Overrides")]
    public Vector3 caseDimensions = new Vector3(0.5f, 0.25f, 0.24f); // W, H, L

    [Header("Aesthetic Settings")]
    [Tooltip("Random Y rotation variation for a realistic look. Each case gets at least 1° of tilt (up " +
             "to this value) rather than a range centered on 0 — a range including 0 kept producing " +
             "cases that landed dead straight, which read as too perfectly stacked. Set to 0 to disable entirely.")]
    [Range(0f, 10f)] public float crookedCase = 5.0f;
    [Tooltip("Small random left/right/front/back position slide per case, in meters — independent of " +
             "the rotation jitter above, purely a placement offset. Set to 0 to disable entirely.")]
    [Range(0f, 0.03f)] public float positionJitter = 0.015f;

    [Header("Overrides (Manual Ti-Hi)")]
    public bool useTiHiOverride = false;
    public int manualTi = 6;
    public int manualHi = 3;

    [Header("Results (Read Only)")]
    [SerializeField] private int casesPerLayer;
    [SerializeField] private int layers;
    [SerializeField] private int totalCases;
    public int CurrentLoadCost { get; private set; }

    /// <summary>Number of cases currently built on this pallet (used by inventory tracking).</summary>
    public int TotalCases => totalCases;

    [System.Serializable]
    public struct BuildSettings
    {
        public int caseDataID;
        public int linkedSkuID; // Added to restore linkedSku
        public float maxHeight;
        public float spaceBetween;
        public float vertGap;
        public float crooked;
        public float posJitter;
        public bool useOverride;
        public Vector3 caseDimensions; // Added for persistence
        public int manualTi;
        public int manualHi;
        public int totalLoadCost;
    }

    private MoneyService _moneyService;
    private PlacedObject _placedObject;

    // Saved once when GhostCases() first ghosts this pallet's cases (cargo, unreceived) so
    // RestoreCaseMaterial() can put the real material back once the pallet is actually received.
    // Only the first case's material is kept — every case on a pallet uses the same case prefab/material.
    private Material _originalCaseMaterial;
    public Material OriginalCaseMaterial => _originalCaseMaterial;

    private struct CasePlacement
    {
        public Vector3 position;
        public float rotation;
    }

    private List<CasePlacement> _bestLayerPattern = new List<CasePlacement>();


    private void Awake()
    {
        _placedObject = GetComponent<PlacedObject>();
    }

    private void Start()
    {
        _moneyService = FindAnyObjectByType<GameContext>()?.MoneyService;

        // Load state if not already loaded by external system (e.g. PlacementSystem.SpawnFromSave)
        if (_placedObject != null && !string.IsNullOrEmpty(_placedObject.customData) && transform.Find("PalletLoad") == null)
        {
            LoadBuildState();
        }
    }

    public void SaveBuildState()
    {
        if (_placedObject == null) return;

        BuildSettings settings = new BuildSettings
        {
            caseDataID = (casePrefab != null) ? GetCaseID(casePrefab) : -1,
            linkedSkuID = (linkedSku != null) ? GetSkuID(linkedSku) : -1,
            maxHeight = maxTotalHeight,
            spaceBetween = spaceBetweenCases,
            vertGap = verticalGap,
            crooked = crookedCase,
            posJitter = positionJitter,
            useOverride = useTiHiOverride,
            caseDimensions = caseDimensions,
            manualTi = manualTi,
            manualHi = manualHi,
            totalLoadCost = CurrentLoadCost
        };

        _placedObject.customData = JsonUtility.ToJson(settings);
    }

    private int GetSkuID(SkuData sku)
    {
        // SKUs in this project typically use their ItemNumber as ID
        return sku != null ? sku.ItemNumber : -1;
    }

    private int GetCaseID(GameObject prefab)
    {
        var registry = FindRegistry();
        if (registry == null) return -1;
        foreach (var so in registry.buttonSOs)
        {
            if (so != null && so.prefab == prefab) return so.id;
        }
        return -1;
    }

    private ObjDataRegistry FindRegistry()
    {
        var buildMenu = FindAnyObjectByType<BuildMenuUI>();
        if (buildMenu != null && buildMenu.registry != null) return buildMenu.registry;

        // Fallback: Search Assets/Resources or just Find any registry in scene
        var allRegistries = Resources.FindObjectsOfTypeAll<ObjDataRegistry>();
        if (allRegistries.Length > 0) return allRegistries[0];

        return null;
    }

    public void LoadBuildState()
    {
        if (_placedObject == null) 
        {
            Debug.LogWarning("PalletBuilder: Cannot load state, _placedObject is null.");
            return;
        }
        
        if (string.IsNullOrEmpty(_placedObject.customData))
        {
            return;
        }

        try
        {
            BuildSettings settings = JsonUtility.FromJson<BuildSettings>(_placedObject.customData);
            
            maxTotalHeight = settings.maxHeight;
            spaceBetweenCases = settings.spaceBetween;
            verticalGap = settings.vertGap;
            crookedCase = settings.crooked;
            positionJitter = settings.posJitter;
            useTiHiOverride = settings.useOverride;
            caseDimensions = settings.caseDimensions;
            manualTi = settings.manualTi;
            manualHi = settings.manualHi;
            CurrentLoadCost = settings.totalLoadCost;

            var registry = FindRegistry();
            if (settings.caseDataID != -1 && registry != null)
            {
                var so = registry.GetByID(settings.caseDataID);
                if (so != null) casePrefab = so.prefab;
            }

            // Restore linkedSku from ID
            if (settings.linkedSkuID != -1)
            {
                var skus = Resources.LoadAll<SkuData>("Resource_SOs/SKUs");
                foreach (var sku in skus)
                {
                    if (sku.ItemNumber == settings.linkedSkuID)
                    {
                        linkedSku = sku;
                        // CRITICAL: If casePrefab is still null (likely because it's not a buildable building SO),
                        // restore it from the SKU's prefab so Build() can instantiate it.
                        if (casePrefab == null) casePrefab = sku.Prefab;
                        break;
                    }
                }
            }

            Build(deductMoney: false);
        }
        catch (System.Exception e)
        {
            Debug.LogError($"PalletBuilder: Failed to load build state: {e.Message}");
        }
    }

    /// <summary>
    /// Computes Ti (cases per layer) and Hi (layers) from linkedSku's real case dimensions via
    /// PalletOptimizer, targeting whichever rack tier (1m/1.8m) that case height belongs to, and
    /// applies the result as a manual Ti/Hi override so Build() renders exactly that layout. Does
    /// NOT write back to linkedSku itself — see PalletBuilderEditor's "Submit to Master Record"
    /// button for that (a separate, explicit step so previewing a layout never silently mutates
    /// the SKU's committed data).
    /// </summary>
    public PalletOptimizer.PalletResult ComputeOptimalTiHi()
    {
        if (linkedSku == null)
        {
            Debug.LogWarning("PalletBuilder: no linkedSku assigned, cannot auto-compute Ti/Hi.");
            return default;
        }

        optimizerTargetHeightMeters = PalletOptimizer.DetermineTargetPalletHeight(linkedSku.CaseHeight);
        var result = PalletOptimizer.OptimizeLoad(
            linkedSku.CaseLength * 100f,
            linkedSku.CaseWidth * 100f,
            linkedSku.CaseHeight * 100f,
            optimizerTargetHeightMeters);

        useTiHiOverride = true;
        manualTi = result.CasesPerLayer;
        manualHi = result.Layers;
        optimizerPatternDescription = result.LayerPatternDescription;
        optimizerUtilizationPercent = result.VolumeUtilization;
        optimizerTotalHeightMeters = result.TotalHeightMeters;
        return result;
    }

    [ContextMenu("Build Pallet")]
    public void Build() => Build(true);

    public void Build(bool deductMoney)
    {
        if (casePrefab == null)
        {
            Debug.LogError("PalletBuilder: Case Prefab is missing!");
            return;
        }

        // 1. Determine Dimensions
        Vector3 palletDim = palletDimensions;
        Vector3 caseDim = caseDimensions;

        // CRITICAL FIX: Prioritize linkedSku dimensions as they are the source of truth
        // for logistics data. Mesh bounds can be unreliable if the prefab is scaled or rotated.
        if (linkedSku != null)
        {
            caseDim = new Vector3(linkedSku.CaseWidth, linkedSku.CaseHeight, linkedSku.CaseLength);
        }

        // 2. Calculate Best Layer Pattern
        CalculateBestLayer(palletDim.x, palletDim.z, caseDim.x, caseDim.z);

        // 3. Determine Ti (Cases Per Layer) and Hi (Layers)
        if (useTiHiOverride)
        {
            layers = manualHi;
            casesPerLayer = manualTi;
        }
        else
        {
            float availableHeight = maxTotalHeight - palletDim.y;
            layers = Mathf.FloorToInt((availableHeight + verticalGap) / (caseDim.y + verticalGap));
            casesPerLayer = _bestLayerPattern.Count;
        }

        if (layers <= 0 || (useTiHiOverride ? false : _bestLayerPattern.Count == 0))
        {
            Debug.LogWarning("PalletBuilder: Invalid dimensions or overrides. Cannot build pallet.");
            return;
        }

        totalCases = casesPerLayer * layers;

        // Money Deduction
        if (deductMoney && _moneyService != null)
        {
            var registry = FindAnyObjectByType<BuildMenuUI>()?.registry;
            int caseCost = 0;
            if (registry != null)
            {
                int id = GetCaseID(casePrefab);
                var so = registry.GetByID(id);
                if (so != null) caseCost = so.cost;
            }

            int totalCost = caseCost * totalCases;
            if (!_moneyService.CanAfford(totalCost))
            {
                UIToast.Show("Not enough capital to build this pallet!");
                return;
            }

            _moneyService.Deduct(totalCost, "Inventory");
            CurrentLoadCost += totalCost;
            AudioManager.Play("UI_Buy");
        }

        // 4. Instantiate
        // Clear ALL existing loads to prevent overlapping if multiple exist
        List<GameObject> toDestroy = new List<GameObject>();
        for (int i = 0; i < transform.childCount; i++)
        {
            Transform child = transform.GetChild(i);
            if (child.name == "PalletLoad")
            {
                toDestroy.Add(child.gameObject);
            }
        }

        foreach (var obj in toDestroy)
        {
#if UNITY_EDITOR
            if (!Application.isPlaying) DestroyImmediate(obj);
            else { obj.transform.SetParent(null); Destroy(obj); }
#else
            obj.transform.SetParent(null);
            Destroy(obj);
#endif
        }
        
        GameObject loadObj = new GameObject("PalletLoad");
        // worldPositionStays MUST be false: the default (true) auto-counter-rotates PalletLoad's local
        // rotation to cancel out whatever rotation this transform already has, so cases silently stayed
        // world-axis-aligned no matter how the pallet itself (or a parent, e.g. the preview rig's pivot)
        // was rotated — the real cause of cases refusing to follow the pallet's orientation.
        loadObj.transform.SetParent(transform, false);
        loadObj.transform.localPosition = Vector3.zero;
        loadObj.transform.localRotation = Quaternion.identity;

        // a gaylord is as big as the pallet: it stands straight
        bool snug = caseDim.x > palletDim.x * .8f && caseDim.z > palletDim.z * .8f;

        for (int h = 0; h < layers; h++)
        {
            // Position the case so its base is at the calculated Y.
            // CRITICAL FIX (2026-07-05): First layer sits directly on pallet deck with NO gap.
            // Higher layers are spaced by verticalGap. This ensures cases sit flush on the pallet
            // in the trailer, preventing jarring snaps when dropped into staging lanes.
            // Since all prefabs have pivots at the bottom, we hardcode the offset to zero and
            // simplify the math. yPos is now simply the height of the pallet deck plus
            // the height of previous layers.
            float yPos = palletDim.y + (h * (caseDim.y + verticalGap));
            
            int count = 0;
            foreach (var placement in _bestLayerPattern)
            {
                if (useTiHiOverride && count >= manualTi) break;

                Vector3 pos = placement.position;
                pos.y = yPos;
                if (positionJitter > 0f && !snug)
                {
                    pos.x += Random.Range(-positionJitter, positionJitter);
                    pos.z += Random.Range(-positionJitter, positionJitter);
                }

                GameObject instance;
#if UNITY_EDITOR
                if (!Application.isPlaying)
                    instance = (GameObject)UnityEditor.PrefabUtility.InstantiatePrefab(casePrefab);
                else
                    instance = Instantiate(casePrefab);
#else
                instance = Instantiate(casePrefab);
#endif
                // casePrefab can be an in-memory, deliberately-inactive template (e.g. ItemCreatorPanel's
                // custom case preview, kept inactive so the source template itself never renders) —
                // Instantiate() copies that inactive state onto every clone, silently making the whole
                // pallet load invisible. Every case placed on a pallet is meant to be visible, so force it.
                instance.SetActive(true);
                instance.transform.SetParent(loadObj.transform);
                instance.transform.localPosition = pos;

                // CRITICAL FIX: The case prefabs have PlacedObject/BuildingData components.
                // When instantiated as part of a pallet, they must NOT register themselves
                // in the global registry or they will appear at (0,0) in the save file.
                var po = instance.GetComponent<PlacedObject>();
                if (po != null) 
                {
                    po.enabled = false; // Immediately unregisters
                    if (Application.isPlaying) Destroy(po); else DestroyImmediate(po);
                }
                var bd = instance.GetComponent<BuildingData>();
                if (bd != null) 
                {
                    if (Application.isPlaying) Destroy(bd); else DestroyImmediate(bd);
                }
                var bh = instance.GetComponent<BuildingHighlighter>();
                if (bh != null)
                {
                    if (Application.isPlaying) Destroy(bh); else DestroyImmediate(bh);
                }

                // Add "Crooked" rotation — at least 1° whenever jitter is enabled at all, rather than a
                // range spanning 0, which kept landing cases dead straight (see field tooltip).
                float randomRot = 0f;
                if (crookedCase > 0f && !snug)
                {
                    float minDeg = Mathf.Min(1f, crookedCase);
                    float magnitude = Random.Range(minDeg, Mathf.Max(minDeg, crookedCase));
                    randomRot = (Random.value < 0.5f ? -1f : 1f) * magnitude;
                }
                instance.transform.localRotation = Quaternion.Euler(0, placement.rotation + randomRot, 0);

                count++;
            }
        }

        if (Application.isPlaying && loadObj.GetComponent<PalletLoadBatcher>() == null)
            loadObj.AddComponent<PalletLoadBatcher>();

        SaveBuildState();

        // Self-correct: useTiHiOverride can request more cases than physically fit — PackLayer's
        // _bestLayerPattern silently caps the instantiation loop above at what's actually
        // achievable without exceeding 100% layer utilization, so manualTi/casesPerLayer/totalCases
        // can end up describing a count that was never really built. Recompute from the ACTUAL
        // case layout (same ground-truth read PalletPersistenceService uses at save time) and snap
        // manualTi/manualHi down to it — otherwise the unachievable requested number keeps
        // resurfacing (save/load, "Submit to Master", future deliveries of this SKU all treat
        // manualTi as ground truth).
        if (useTiHiOverride)
        {
            ComputeTiHiFromLayout(transform, out int actualTi, out int actualHi);
            if (actualHi > 0 && (actualTi != manualTi || actualHi != manualHi))
            {
                manualTi = actualTi;
                manualHi = actualHi;
                casesPerLayer = actualTi;
                layers = actualHi;
                totalCases = actualTi * actualHi;
                linkedSku?.SetTiHi(actualTi, actualHi);
                SaveBuildState();
            }
        }
    }

    /// <summary>
    /// Ghosts every case on this pallet (all renderers/submesh slots under the "PalletLoad" child
    /// Build() creates — NOT the pallet base itself) to <paramref name="ghostMaterial"/>. Saves the
    /// first case's original material as <see cref="OriginalCaseMaterial"/> the first time this runs,
    /// so <see cref="RestoreCaseMaterial"/> can put it back once the pallet is actually received.
    /// </summary>
    public void GhostCases(Material ghostMaterial)
    {
        if (ghostMaterial == null) return;

        var loadObj = transform.Find("PalletLoad");
        if (loadObj == null) return;

        var renderers = loadObj.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0) return;

        if (_originalCaseMaterial == null && renderers[0].sharedMaterials.Length > 0)
            _originalCaseMaterial = renderers[0].sharedMaterials[0];

        foreach (var r in renderers)
        {
            var ghosts = new Material[r.sharedMaterials.Length];
            for (int m = 0; m < ghosts.Length; m++) ghosts[m] = ghostMaterial;
            r.sharedMaterials = ghosts;
        }
    }

    /// <summary>Restores every case's material to what they were on the original prefab. Called once
    /// this pallet is actually received (see ReceiverReceivingWorkflow). No-op if casePrefab
    /// is missing or PalletLoad not found.</summary>
    public void RestoreCaseMaterial()
    {
        var loadObj = transform.Find("PalletLoad");
        if (loadObj == null || casePrefab == null) return;

        // Cache the prefab's renderer layout once to avoid repeated GetComponents calls.
        Renderer[] prefabRenderers = casePrefab.GetComponentsInChildren<Renderer>(true);
        
        // Iterate through each case instance (direct child of PalletLoad).
        foreach (Transform caseInstance in loadObj)
        {
            // Each instance was created from the prefab, so its GetComponentsInChildren order
            // will match the prefab's order.
            Renderer[] instanceRenderers = caseInstance.GetComponentsInChildren<Renderer>(true);
            
            // Map materials from prefab to instance by renderer index. This correctly restores
            // multi-renderer cases (e.g. child objects for Tape, Labels, etc.) and
            // multi-material submesh slots.
            for (int i = 0; i < instanceRenderers.Length && i < prefabRenderers.Length; i++)
            {
                instanceRenderers[i].sharedMaterials = prefabRenderers[i].sharedMaterials;
            }
        }
        
        // Clear the sentinel so ReceiverReceivingWorkflow doesn't try to restore again.
        _originalCaseMaterial = null;
    }

    public void ToggleUI()
    {
        if (!Application.isPlaying) return;
        ToolsWindowController.Instance?.OpenForPallet(this);
    }

    public void CloseUI()
    {
        ToolsWindowController.Instance?.Hide();
    }

    /// <summary>Computes the ACTUAL Ti (cases per layer) / Hi (layer count) from a pallet's real,
    /// physical case layout — grouping cases under "PalletLoad" by Y position. This is the ground
    /// truth: what's physically stacked on the dock, not whatever a SkuData asset or a stale
    /// manualTi/manualHi field claims. Shared by the dev panel's live display and
    /// PalletPersistenceService's save-time capture so the two can never drift apart.</summary>
    public static void ComputeTiHiFromLayout(Transform palletRoot, out int ti, out int hi)
    {
        ti = 0; hi = 0;
        var loadObj = palletRoot.Find("PalletLoad");
        if (loadObj == null || loadObj.childCount == 0) return;

        var casesByLayer = new Dictionary<float, int>();
        float firstLayerY = float.NaN;
        foreach (Transform caseTransform in loadObj)
        {
            float layerY = Mathf.Round(caseTransform.localPosition.y * 100f) / 100f;
            if (float.IsNaN(firstLayerY)) firstLayerY = layerY;
            if (!casesByLayer.ContainsKey(layerY)) casesByLayer[layerY] = 0;
            casesByLayer[layerY]++;
        }
        hi = casesByLayer.Count;
        if (hi > 0) ti = casesByLayer[firstLayerY];
    }

    private void OnMouseDown()
    {
        // Only allow bringing up the Pallet Builder UI if the state machine is in IdleState
        var fsm = FindAnyObjectByType<PlacementStateMachine>();
        if (fsm != null && !(fsm.CurrentState is IdleState)) return;

        // Require Ctrl + Left Click — Shift+Click is reserved for Slot Assignment.
        bool ctrlHeld = Keyboard.current != null
            && (Keyboard.current.leftCtrlKey.isPressed || Keyboard.current.rightCtrlKey.isPressed);
        if (!ctrlHeld) return;

        Debug.Log($"[PalletBuilder] Selected: {gameObject.name} (SKU: {(linkedSku != null ? linkedSku.ItemNumber.ToString() : "none")})");
        ToggleUI();
    }

    /// <summary>Delegates to <see cref="PalletOptimizer.PackLayer"/> — the same search used by the
    /// Editor's Ti/Hi calculator — so what actually renders here always matches what that tool
    /// recommends. See PalletOptimizer for the packing strategy (recursive guillotine split,
    /// maximizing surface coverage rather than favoring a fixed orientation).</summary>
    private void CalculateBestLayer(float pW, float pL, float cW, float cL)
    {
        _bestLayerPattern.Clear();

        var result = PalletOptimizer.PackLayer(pW, pL, cW, cL, spaceBetweenCases);

        // PackLayer returns slots anchored to one corner of the pW x pL region; re-center them
        // around the pallet's own origin to match every other position in this class.
        float halfW = pW / 2f;
        float halfL = pL / 2f;
        foreach (var slot in result.Slots)
        {
            _bestLayerPattern.Add(new CasePlacement
            {
                position = new Vector3(slot.x - halfW, 0, slot.z - halfL),
                rotation = slot.rotationDegrees
            });
        }
    }
}
