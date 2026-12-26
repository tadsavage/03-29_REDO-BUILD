using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.EventSystems;
using UnityEngine.UIElements;

public class RaycastController : MonoBehaviour
{
    public bool AllowPlacementEvents { get; set; } = false;

    [SerializeField] private Camera _camera;
    [SerializeField] private LayerMask _groundMask;
    [SerializeField] private PlacementGrid _grid;

    [Header("Walls Bypass Configuration")]
    [Tooltip("Select the exact same Walls layer you created here so the raycaster can safely ignore it.")]
    [SerializeField] private LayerMask _wallLayer;

    [Header("Debug")]
    [SerializeField] private LineRenderer _line;
    [SerializeField] private bool _visualizeRay = true;

    [Header("Object Ray Debug")]
    [SerializeField] private bool _debugObjectRay = true;
    [SerializeField] private Color _objectRayColor = Color.cyan;
    [SerializeField] private Color _objectHitColor = Color.magenta;

    [Header("Cell Ray Debug")]
    [SerializeField] private bool _debugCellRay = true;
    [SerializeField] private Color _cellRayColor = Color.yellow;
    [SerializeField] private Color _cellHitColor = Color.green;

    public bool HasHit { get; private set; }
    public Vector3 HitPoint { get; private set; }
    public Vector2Int HitCell { get; private set; }
    public GameObject HitObject { get; private set; }
    public Vector3 RawHitPoint { get; private set; }
    // Exposed so other systems (e.g. the hover tooltip) can run their own supplementary
    // RaycastAll along the SAME ray/mask without duplicating the wall-visibility mask logic.
    public Ray CurrentRay { get; private set; }
    public LayerMask CurrentObjectMask { get; private set; }

    private bool _isPointerOverUI;
    public bool IsPointerOverUI => _isPointerOverUI;

    private Vector2Int _lastHitCell;
    private bool _enabled;

    public void EnableRay() => _enabled = true;

    public void DisableRay()
    {
        _enabled = false;

        if (_line != null)
            _line.enabled = false;

        HasHit = false;
        HitObject = null;
    }

    private void Awake()
    {
        if (_camera == null)
            _camera = Camera.main;

        if (_line != null)
            _line.enabled = false;
    }

    // Cached for the IsPointerOverBuildMenu check — the most reliable way to know
    // if the cursor is anywhere over the bottom bar (including empty space between buttons).
    private BuildMenuUI _buildMenuUI;

    private void Start()
    {
        _buildMenuUI = FindAnyObjectByType<BuildMenuUI>();

        // Unity wraps UXML in a TemplateContainer child of rootVisualElement.
        // Both root and TemplateContainer must be Ignore — otherwise PanelRaycaster
        // hits the full-screen TemplateContainer and blocks all game-world raycasts.
        //
        // EXCEPTION: BuildMenuUI.CacheElements() deliberately flips the bottom bars
        // (BuildBar/PlayBar/ReportsBar/ModeTabs) to PickingMode.Position during its own
        // OnEnable/Initialize so clicks on the bar are caught instead of falling through
        // to the world. Since Unity runs every object's Awake/OnEnable before any Start,
        // that override has already happened by the time this Start() runs — so blindly
        // forcing every child back to Ignore here used to silently undo it, letting clicks
        // on the bottom bar pass straight through into placement/delete raycasts. Skip
        // BuildMenuUI's own UIDocument entirely — it's solely responsible for its own
        // children's picking modes, so this generic reset has no business touching them.
        // (A "skip whatever's already Position" heuristic was tried first, but that also
        // preserves any OTHER element's accidental un-authored default — UI Toolkit's
        // VisualElement default IS Position — which left an unrelated always-on dev-tool
        // backdrop (ToolsWindowController's "tools-overlay") stuck blocking world clicks
        // whenever this Start() happened to run before its own Start() set it Ignore.)
        var buildMenuDoc = _buildMenuUI != null ? _buildMenuUI.GetComponent<UIDocument>() : null;
        foreach (var doc in FindObjectsByType<UIDocument>())
        {
            if (doc == buildMenuDoc) continue;
            if (doc.rootVisualElement == null) continue;
            doc.rootVisualElement.pickingMode = PickingMode.Ignore;
            foreach (var child in doc.rootVisualElement.Children())
                child.pickingMode = PickingMode.Ignore;
        }
    }

    // TEMP-PROFILE (2026-10-23)
    private static readonly Unity.Profiling.ProfilerMarker _mRcUi = new("RC.PointerOverUI");
    private static readonly Unity.Profiling.ProfilerMarker _mRcObj = new("RC.ObjectRaycast");
    private static readonly Unity.Profiling.ProfilerMarker _mRcGround = new("RC.GroundRaycast");

    public void Tick()
    {
        using (_mRcUi.Auto()) _isPointerOverUI = CheckIfPointerOverUI();

        if (!_enabled || _isPointerOverUI)
        {
            HasHit = false;
            HitObject = null;
            if (_line != null) _line.enabled = false;
            return;
        }

        Ray ray = _camera.ScreenPointToRay(Mouse.current.position.ReadValue());
        WorldClickPick.SyncPhysicsIfPaused();   // a paused game never refreshes collider positions (autoSyncTransforms is off)

        // DYNAMIC FILTER: Get dynamic layer mask filters based on current wall visibility state
        LayerMask dynamicGroundMask = _groundMask;
        LayerMask dynamicObjectMask = Physics.DefaultRaycastLayers;

        if (WallVisibilityManager.Instance != null)
        {
            dynamicGroundMask = WallVisibilityManager.Instance.GetDynamicPlacementMask(_groundMask);
            dynamicObjectMask = WallVisibilityManager.Instance.GetDynamicPlacementMask(Physics.DefaultRaycastLayers);
        }
        else
        {
            dynamicGroundMask = _groundMask & ~_wallLayer;
            dynamicObjectMask = Physics.DefaultRaycastLayers & ~_wallLayer;
        }
        CurrentRay = ray;
        CurrentObjectMask = dynamicObjectMask;

        if (FloorView.Level == 1) { TickUpstairs(ray, dynamicObjectMask); return; }

        // ---------------------------------------------------------
        // 1. Detection Pass
        // ---------------------------------------------------------
        // We use QueryTriggerInteraction.Collide so we can hit pallet box colliders (which are triggers)
        // even when they are inside rack shelves or other obstacles.
        bool objectHit; RaycastHit objHit; using (_mRcObj.Auto()) objectHit = Physics.Raycast(ray, out objHit, 500f, dynamicObjectMask, QueryTriggerInteraction.Collide);
        if (objectHit && JumpInPlayer.IsOwnCollider(objHit.collider))
        {
            objectHit = false;
            float nearest = float.MaxValue;
            foreach (var candidate in Physics.RaycastAll(ray, 500f, dynamicObjectMask, QueryTriggerInteraction.Collide))
            {
                if (JumpInPlayer.IsOwnCollider(candidate.collider) || candidate.distance >= nearest) continue;
                objHit = candidate;
                nearest = candidate.distance;
                objectHit = true;
            }
        }
        bool groundHit; RaycastHit hit; using (_mRcGround.Auto()) groundHit = Physics.Raycast(ray, out hit, 999f, dynamicGroundMask, QueryTriggerInteraction.Ignore);

        HasHit = objectHit || groundHit;

        if (HasHit)
        {
            // ---------------------------------------------------------
            // 2. Position & Grid Mapping
            // ---------------------------------------------------------
            // HitPoint (Visuals): We use the nearest thing hit (object or ground) 
            // to ensure the laser/cursor looks like it's touching the surface.
            RaycastHit primaryHit = objectHit ? objHit : hit;
            RawHitPoint = primaryHit.point;
            HitPoint = primaryHit.point;

            // HitCell (Logic): To prevent "Perspective Jumping", we ALWAYS derive 
            // the grid cell from the ground/floor hit if it exists. 
            //
            // EXPLANATION: If you click the top of a 10m pole, the ray hits the 
            // pole at (0,10,0) but the ground BEHIND it at (10,0,0). If we used 
            // the pole's Y for the cell, the object would "snap" to the ground 10m 
            // away the moment you pick it up (and the ray shoots through). 
            // By always using the ground for cell mapping, the "anchor" remains 
            // stable regardless of whether an object is present or not.
            if (groundHit)
            {
                HitCell = _grid.WorldToCell(hit.point);
            }
            else
            {
                HitCell = _grid.WorldToCell(primaryHit.point);
            }

            // ---------------------------------------------------------
            // 3. Selection Logic (Standard Hit)
            // ---------------------------------------------------------
            GameObject actualHit = objectHit ? objHit.collider.gameObject : hit.collider.gameObject;

            // We no longer "Trace to Top" inside the raycast itself. 
            // Instead, we return the physical object hit. 
            // States (Delete, Move, etc.) can use _grid.GetTopObject(HitCell) 
            // if they wish to redirect selection to the top of a stack.
            // This allows for individual highlighting of items within a stack.
            if (objectHit)
            {
                HitObject = actualHit;
            }
            else if (groundHit)
            {
                // If we only hit the ground, check if there's an object in that cell 
                // to act as a fallback selection.
                GameObject top = _grid.GetTopObject(HitCell);
                HitObject = top != null ? top : actualHit;
            }
            else
            {
                HitObject = actualHit;
            }

            if (AllowPlacementEvents && HitCell != _lastHitCell)
                AudioManager.Play("NewCell");

            _lastHitCell = HitCell;
        }
        else
        {
            HitObject = null;
        }

        if (AllowPlacementEvents)
            DrawRay(ray);

        // ---------------------------------------------------------
        // Debug object ray
        // ---------------------------------------------------------
        if (_debugObjectRay)
        {
            Vector3 start = ray.origin;
            Vector3 end = start + ray.direction * 100f;

            Debug.DrawLine(start, end, _objectRayColor, 0f);

            if (HitObject != null)
                Debug.DrawLine(start, HitObject.transform.position, _objectHitColor, 0f);
        }
    }

    private readonly RaycastHit[] _upstairsHits = new RaycastHit[64];

    /// <summary>Looking at the second floor: the square is where the ray meets the deck, and only what is upstairs can be hit.</summary>
    private void TickUpstairs(Ray ray, LayerMask mask)
    {
        HitObject = null;
        HasHit = FloorView.DeckHit(ray, out float deck, out var cell) && SceneLookup.Upper.IsInsideGrid(cell);
        if (!HasHit) return;
        HitCell = cell;
        HitPoint = RawHitPoint = ray.GetPoint(deck);

        float nearest = float.MaxValue;
        int n = Physics.RaycastNonAlloc(ray, _upstairsHits, 500f, mask, QueryTriggerInteraction.Collide);
        for (int i = 0; i < n; i++)
        {
            var h = _upstairsHits[i];
            if (h.distance >= nearest || !FloorView.OfUpstairs(h.collider)) continue;
            nearest = h.distance;
            HitObject = h.collider.gameObject;
            RawHitPoint = h.point;
        }
        if (HitObject == null) HitObject = SceneLookup.Upper.GetTopObject(cell);
        if (AllowPlacementEvents && HitCell != _lastHitCell) AudioManager.Play("NewCell");
        _lastHitCell = HitCell;
        if (AllowPlacementEvents) DrawRay(ray);
    }

    private bool CheckIfPointerOverUI()
    {
        // A world-blocking modal (pause menu, its settings, Save/Load) owns the whole screen: nothing in the world is hoverable or clickable.
        if (UIModalGuard.IsBlockingWorld) return true;

        // Most reliable: the build menu tracks PointerEnter/Leave on the bar element itself.
        if (_buildMenuUI != null && _buildMenuUI.IsPointerOverBuildMenu) return true;

        // Direct bounds check for the Tools Window — more reliable than panel.Pick()
        // for dynamically-built scroll content (dev settings toggles etc.)
        if (ToolsWindowController.Instance != null &&
            ToolsWindowController.Instance.IsPointerOverWindow()) return true;

        // UI Toolkit panel.Pick() for other floating panels
        if (UIInputGuard.IsPointerOverUIToolkit()) return true;

        // Legacy UGUI fallback
        if (EventSystem.current == null) return false;
        var results = new System.Collections.Generic.List<UnityEngine.EventSystems.RaycastResult>();
        var eventData = new UnityEngine.EventSystems.PointerEventData(EventSystem.current);
        eventData.position = Mouse.current.position.ReadValue();
        EventSystem.current.RaycastAll(eventData, results);
        if (results.Count == 0) return false;
        return results[0].module is UnityEngine.UI.GraphicRaycaster;
    }

    private void DrawRay(Ray ray)
    {
        if (!_visualizeRay || _line == null)
            return;

        if (!HasHit)
        {
            _line.enabled = false;
            return;
        }

        _line.enabled = true;
        _line.positionCount = 2;

        Vector3 start = _camera.transform.position - _camera.transform.up * 0.01f;

        _line.SetPosition(0, start);
        _line.SetPosition(1, HitPoint);
    }

    public GameObject RaycastCellCenter(Vector2Int cell)
    {
        Vector3 world = _grid.GetCellCenter(cell) + Vector3.up * 5f;
        Ray ray = new Ray(world, Vector3.down);

        const float distance = 10f;

        if (_debugCellRay)
            Debug.DrawLine(world, world + Vector3.down * distance, _cellRayColor, 0f);

        // Optional layer filter matching for down-facing tile sweeps
        LayerMask dynamicCellMask = Physics.DefaultRaycastLayers;
        if (WallVisibilityManager.Instance != null)
        {
            dynamicCellMask = WallVisibilityManager.Instance.GetDynamicPlacementMask(Physics.DefaultRaycastLayers);
        }

        if (Physics.Raycast(ray, out RaycastHit hit, distance, dynamicCellMask))
        {
            if (_debugCellRay)
            {
                Debug.DrawLine(world, hit.point, _cellHitColor, 0f);
                DebugDrawSphere(hit.point, 0.1f, _cellHitColor);
            }

            return hit.collider.gameObject;
        }

        return null;
    }

    private void DebugDrawSphere(Vector3 pos, float radius, Color color)
    {
        Debug.DrawLine(pos + Vector3.up * radius, pos - Vector3.up * radius, color, 0f);
        Debug.DrawLine(pos + Vector3.right * radius, pos - Vector3.right * radius, color, 0f);
        Debug.DrawLine(pos + Vector3.forward * radius, pos - Vector3.forward * radius, color, 0f);
    }

    public void ResetHitData()
    {
        HasHit = false;
        HitObject = null;
        HitCell = Vector2Int.zero;
        _lastHitCell = new Vector2Int(999, 999);
    }
}
